using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class LevelFlowController : IAsyncDisposable, IDisposable
    {
        private readonly ILevelDataProvider _dataProvider;
        private readonly IGameplayFactory _gameplayFactory;
        private readonly ISaveService _saveService;
        private readonly IAnalyticsService _analytics;
        private readonly IMessageBus _messageBus;
        private readonly IInventoryService _inventoryService;
        private readonly Dictionary<string, int> _attemptBoosters = new Dictionary<string, int>(StringComparer.Ordinal);

        private int _operationVersion;
        private bool _isTransitioning;
        private bool _isBoosterInFlight;
        private bool _isReviving;
        private int _reviveCountInAttempt;
        private int _failCountPrior;
        private bool _hasPendingLose;
        private LevelOutcome _pendingLoseOutcome;
        private bool _captureDeferredOutcome;
        private bool _hasDeferredOutcome;
        private LevelOutcome _deferredOutcome;

        public LevelFlowState State { get; private set; } = LevelFlowState.Idle;
        public LevelDescriptor CurrentDescriptor { get; private set; }
        public int CurrentLevelIndex { get; private set; }
        public ILevelSession CurrentSession { get; private set; }

        public event Action<LevelFlowState> StateChanged;
        public event Action<LevelDescriptor, LevelOutcome> ReviveOffered;
        public event Action<LevelDescriptor, LevelOutcome> LevelFinished;
        public event Action ComingSoonReached;

        public LevelFlowController(
            ILevelDataProvider dataProvider,
            IGameplayFactory gameplayFactory,
            ISaveService saveService,
            IAnalyticsService analytics,
            IMessageBus messageBus,
            IInventoryService inventoryService = null)
        {
            _dataProvider = dataProvider;
            _gameplayFactory = gameplayFactory;
            _saveService = saveService;
            _analytics = analytics;
            _messageBus = messageBus;
            _inventoryService = inventoryService;
        }

        public UniTask StartCurrentLevelAsync(CancellationToken ct)
        {
            return StartLevelByIndexAsync(_saveService.State.currentLevelIndex, ct);
        }

        public async UniTask StartLevelByIndexAsync(int index, CancellationToken ct)
        {
            int version = ++_operationVersion;
            _isTransitioning = true;
            _isBoosterInFlight = false;
            _isReviving = false;
            _hasPendingLose = false;
            _captureDeferredOutcome = false;
            _hasDeferredOutcome = false;

            ILevelSession pendingSession = null;
            try
            {
                await DisposeCurrentSessionAsync();
                if (_operationVersion != version)
                {
                    return;
                }

                SetState(LevelFlowState.Loading);
                if (_operationVersion != version)
                {
                    return;
                }

                LevelManifest manifest = await _dataProvider.GetManifestAsync(ct);
                if (_operationVersion != version)
                {
                    return;
                }

                LevelDescriptor descriptor = LevelIndexResolver.Resolve(manifest, index, out bool isComingSoon);
                if (isComingSoon || descriptor == null)
                {
                    CurrentDescriptor = null;
                    CurrentLevelIndex = index;
                    SetState(LevelFlowState.ComingSoon);
                    if (_operationVersion == version)
                    {
                        ComingSoonReached?.Invoke();
                    }

                    return;
                }

                string levelJson = await _dataProvider.LoadLevelJsonAsync(descriptor.id, ct);
                if (_operationVersion != version)
                {
                    return;
                }

                pendingSession = await _gameplayFactory.CreateSessionAsync(descriptor, ct);
                if (_operationVersion != version)
                {
                    if (pendingSession != null)
                    {
                        await pendingSession.DisposeAsync();
                        pendingSession = null;
                    }

                    return;
                }

                LevelStatEntry stat = GetOrCreateLevelStat(descriptor.id);
                _failCountPrior = stat.fails;
                stat.attempts++;
                int attemptNumber = stat.attempts;

                _attemptBoosters.Clear();
                _reviveCountInAttempt = 0;
                _hasPendingLose = false;

                CurrentDescriptor = descriptor;
                CurrentLevelIndex = index;

                TrackLevelStart(descriptor.id, index, attemptNumber);

                await pendingSession.LoadAsync(new LevelContext(descriptor, levelJson, attemptNumber), ct);
                if (_operationVersion != version)
                {
                    await pendingSession.DisposeAsync();
                    pendingSession = null;
                    return;
                }

                ILevelSession session = pendingSession;
                pendingSession = null;
                CurrentSession = session;
                session.Completed += OnSessionCompleted;

                _captureDeferredOutcome = true;
                try
                {
                    session.StartLevel();
                }
                finally
                {
                    if (_operationVersion == version)
                    {
                        _captureDeferredOutcome = false;
                    }
                }
            }
            catch
            {
                if (pendingSession != null)
                {
                    await pendingSession.DisposeAsync();
                }

                if (_operationVersion == version)
                {
                    _hasDeferredOutcome = false;
                    await DisposeCurrentSessionAsync();
                    if (_operationVersion == version)
                    {
                        SetState(LevelFlowState.Idle);
                    }
                }

                throw;
            }
            finally
            {
                if (_operationVersion == version)
                {
                    _isTransitioning = false;
                }
            }

            if (_operationVersion != version)
            {
                return;
            }

            SetState(LevelFlowState.Playing);
            DispatchDeferredOutcomeIfPending(version);
        }

        public void Pause()
        {
            if (State != LevelFlowState.Playing)
            {
                return;
            }

            CurrentSession.Pause();
            SetState(LevelFlowState.Paused);
        }

        public void Resume()
        {
            if (State != LevelFlowState.Paused)
            {
                return;
            }

            CurrentSession.Resume();
            SetState(LevelFlowState.Playing);
        }

        public async UniTask RestartAsync(CancellationToken ct)
        {
            if (_isTransitioning || CurrentSession == null || CurrentDescriptor == null || State == LevelFlowState.Loading)
            {
                return;
            }

            int version = ++_operationVersion;
            _isTransitioning = true;
            _isBoosterInFlight = false;
            _isReviving = false;
            _hasPendingLose = false;
            _captureDeferredOutcome = false;
            _hasDeferredOutcome = false;

            try
            {
                _attemptBoosters.Clear();
                _reviveCountInAttempt = 0;

                LevelStatEntry stat = GetOrCreateLevelStat(CurrentDescriptor.id);
                _failCountPrior = stat.fails;
                stat.attempts++;

                TrackLevelStart(CurrentDescriptor.id, CurrentLevelIndex, stat.attempts);

                ILevelSession session = CurrentSession;
                SetState(LevelFlowState.Loading);
                if (_operationVersion != version)
                {
                    return;
                }

                _captureDeferredOutcome = true;
                try
                {
                    await session.RestartAsync(ct);
                }
                finally
                {
                    if (_operationVersion == version)
                    {
                        _captureDeferredOutcome = false;
                    }
                }
            }
            catch
            {
                if (_operationVersion == version)
                {
                    _hasDeferredOutcome = false;
                    SetState(LevelFlowState.Idle);
                }

                throw;
            }
            finally
            {
                if (_operationVersion == version)
                {
                    _isTransitioning = false;
                }
            }

            if (_operationVersion != version)
            {
                return;
            }

            SetState(LevelFlowState.Playing);
            DispatchDeferredOutcomeIfPending(version);
        }

        public async UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct)
        {
            if (_isBoosterInFlight || State != LevelFlowState.Playing || CurrentSession is not IBoosterHandler handler)
            {
                return false;
            }

            if (!handler.CanUseBooster(boosterId))
            {
                return false;
            }

            if (_inventoryService != null && _inventoryService.GetCount(boosterId) <= 0)
            {
                return false;
            }

            int version = _operationVersion;
            _isBoosterInFlight = true;
            try
            {
                bool applied = await handler.TryUseBoosterAsync(boosterId, ct);
                if (!applied || _operationVersion != version)
                {
                    return false;
                }

                if (_inventoryService != null && !_inventoryService.TryConsume(boosterId, 1, "booster_use"))
                {
                    return false;
                }

                _attemptBoosters.TryGetValue(boosterId, out int currentCount);
                int newCount = currentCount + 1;
                _attemptBoosters[boosterId] = newCount;

                _analytics.Track("booster_used", new Dictionary<string, object>
                {
                    { "level_id", CurrentDescriptor.id },
                    { "booster_id", boosterId },
                    { "count_in_attempt", newCount }
                });

                return true;
            }
            finally
            {
                if (_operationVersion == version)
                {
                    _isBoosterInFlight = false;
                }
            }
        }

        public async UniTask<bool> AcceptReviveAsync(string source, CancellationToken ct)
        {
            if (_isReviving
                || State != LevelFlowState.AwaitingRevive
                || !_hasPendingLose
                || CurrentSession is not IRevivable revivable)
            {
                return false;
            }

            int version = _operationVersion;
            LevelOutcome pendingOutcome = _pendingLoseOutcome;
            _isReviving = true;
            bool revived;
            try
            {
                revived = await revivable.TryReviveAsync(new ReviveContext(source, _reviveCountInAttempt + 1), ct);
            }
            finally
            {
                if (_operationVersion == version)
                {
                    _isReviving = false;
                }
            }

            if (_operationVersion != version)
            {
                return false;
            }

            if (revived)
            {
                _reviveCountInAttempt++;
                _hasPendingLose = false;
                SetState(LevelFlowState.Playing);
                return true;
            }

            await CommitLoseAsync(pendingOutcome);
            return false;
        }

        public async UniTask DeclineReviveAsync(CancellationToken ct)
        {
            if (_isReviving || State != LevelFlowState.AwaitingRevive || !_hasPendingLose)
            {
                return;
            }

            await CommitLoseAsync(_pendingLoseOutcome);
        }

        public void Dispose()
        {
            _operationVersion++;
            _isTransitioning = false;
            _isBoosterInFlight = false;
            _isReviving = false;
            _hasPendingLose = false;
            _captureDeferredOutcome = false;
            _hasDeferredOutcome = false;

            ILevelSession session = DetachCurrentSession();
            SetState(LevelFlowState.Idle);

            if (session != null)
            {
                session.DisposeAsync().AsTask().AsUniTask().Forget();
            }
        }

        public async ValueTask DisposeAsync()
        {
            _operationVersion++;
            _isTransitioning = false;
            _isBoosterInFlight = false;
            _isReviving = false;
            _hasPendingLose = false;
            _captureDeferredOutcome = false;
            _hasDeferredOutcome = false;

            await DisposeCurrentSessionAsync();
            SetState(LevelFlowState.Idle);
        }

        private void DispatchDeferredOutcomeIfPending(int version)
        {
            if (_operationVersion != version || !_hasDeferredOutcome)
            {
                return;
            }

            LevelOutcome deferred = _deferredOutcome;
            _hasDeferredOutcome = false;
            OnSessionCompleted(deferred);
        }

        private void OnSessionCompleted(LevelOutcome outcome)
        {
            if (_captureDeferredOutcome && State == LevelFlowState.Loading)
            {
                if (!_hasDeferredOutcome)
                {
                    _deferredOutcome = outcome;
                    _hasDeferredOutcome = true;
                }

                return;
            }

            if (State != LevelFlowState.Playing)
            {
                return;
            }

            if (outcome.IsWin)
            {
                CommitWinAndSaveAsync(outcome).Forget();
                return;
            }

            if (CurrentSession is IRevivable revivable && revivable.CanRevive)
            {
                LevelDescriptor descriptor = CurrentDescriptor;
                int version = _operationVersion;
                _hasPendingLose = true;
                _pendingLoseOutcome = outcome;
                SetState(LevelFlowState.AwaitingRevive);
                if (_operationVersion == version && State == LevelFlowState.AwaitingRevive && _hasPendingLose && !_isReviving)
                {
                    ReviveOffered?.Invoke(descriptor, outcome);
                }

                return;
            }

            CommitLoseAndSaveAsync(outcome).Forget();
        }

        private async UniTaskVoid CommitWinAndSaveAsync(LevelOutcome outcome)
        {
            try
            {
                await CommitWinAsync(outcome);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private async UniTaskVoid CommitLoseAndSaveAsync(LevelOutcome outcome)
        {
            try
            {
                await CommitLoseAsync(outcome);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }

        private async UniTask CommitWinAsync(LevelOutcome outcome)
        {
            LevelDescriptor descriptor = CurrentDescriptor;
            int levelIndex = CurrentLevelIndex;
            int failCountPrior = _failCountPrior;

            LevelStatEntry stat = GetOrCreateLevelStat(descriptor.id);
            stat.wins++;
            if (stat.bestDurationSeconds <= 0f || outcome.DurationSeconds < stat.bestDurationSeconds)
            {
                stat.bestDurationSeconds = outcome.DurationSeconds;
            }

            if (levelIndex + 1 > _saveService.State.currentLevelIndex)
            {
                _saveService.State.currentLevelIndex = levelIndex + 1;
            }

            _analytics.Track("level_complete", new Dictionary<string, object>
            {
                { "level_id", descriptor.id },
                { "level_index", levelIndex },
                { "duration_sec", outcome.DurationSeconds },
                { "fail_count_prior", failCountPrior },
                { "boosters_json", SerializeBoosters(outcome) }
            });

            try
            {
                SetState(LevelFlowState.Completed);
                _messageBus.Publish(new LevelCompletedMessage(
                    descriptor.id,
                    levelIndex,
                    outcome,
                    failCountPrior));
                LevelFinished?.Invoke(descriptor, outcome);
            }
            finally
            {
                await _saveService.SaveAsync(SaveReason.LevelWin, CancellationToken.None);
            }
        }

        private async UniTask CommitLoseAsync(LevelOutcome outcome)
        {
            _hasPendingLose = false;
            LevelDescriptor descriptor = CurrentDescriptor;
            int levelIndex = CurrentLevelIndex;
            int failCountPrior = _failCountPrior;

            LevelStatEntry stat = GetOrCreateLevelStat(descriptor.id);
            stat.fails++;

            _analytics.Track("level_fail", new Dictionary<string, object>
            {
                { "level_id", descriptor.id },
                { "level_index", levelIndex },
                { "duration_sec", outcome.DurationSeconds },
                { "fail_count_total", stat.fails },
                { "boosters_json", SerializeBoosters(outcome) }
            });

            try
            {
                SetState(LevelFlowState.Completed);
                _messageBus.Publish(new LevelCompletedMessage(
                    descriptor.id,
                    levelIndex,
                    outcome,
                    failCountPrior));
                LevelFinished?.Invoke(descriptor, outcome);
            }
            finally
            {
                await _saveService.SaveAsync(SaveReason.LevelLose, CancellationToken.None);
            }
        }

        private ILevelSession DetachCurrentSession()
        {
            ILevelSession session = CurrentSession;
            if (session == null)
            {
                return null;
            }

            CurrentSession = null;
            session.Completed -= OnSessionCompleted;
            return session;
        }

        private async UniTask DisposeCurrentSessionAsync()
        {
            ILevelSession session = DetachCurrentSession();
            if (session == null)
            {
                return;
            }

            await session.DisposeAsync();
        }

        private LevelStatEntry GetOrCreateLevelStat(string levelId)
        {
            if (!_saveService.State.levelStats.TryGetValue(levelId, out LevelStatEntry stat))
            {
                stat = new LevelStatEntry();
                _saveService.State.levelStats[levelId] = stat;
            }

            return stat;
        }

        private void TrackLevelStart(string levelId, int levelIndex, int attemptNumber)
        {
            _analytics.Track("level_start", new Dictionary<string, object>
            {
                { "level_id", levelId },
                { "level_index", levelIndex },
                { "attempt_number", attemptNumber }
            });
        }

        private string SerializeBoosters(LevelOutcome outcome)
        {
            if (_attemptBoosters.Count > 0)
            {
                return JsonConvert.SerializeObject(_attemptBoosters);
            }

            if (outcome.BoostersUsed != null && outcome.BoostersUsed.Count > 0)
            {
                return JsonConvert.SerializeObject(outcome.BoostersUsed);
            }

            return "{}";
        }

        private void SetState(LevelFlowState newState)
        {
            if (State == newState)
            {
                return;
            }

            State = newState;
            StateChanged?.Invoke(newState);
        }
    }
}

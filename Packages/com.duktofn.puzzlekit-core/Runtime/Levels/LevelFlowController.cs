using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;

namespace PuzzleKit.Core
{
    public sealed class LevelFlowController : IAsyncDisposable
    {
        private readonly ILevelDataProvider _dataProvider;
        private readonly IGameplayFactory _gameplayFactory;
        private readonly ISaveService _saveService;
        private readonly IAnalyticsService _analytics;
        private readonly IMessageBus _messageBus;
        private readonly IInventoryService _inventoryService;
        private readonly Dictionary<string, int> _attemptBoosters = new Dictionary<string, int>(StringComparer.Ordinal);

        private int _reviveCountInAttempt;
        private int _failCountPrior;
        private bool _hasPendingLose;
        private LevelOutcome _pendingLoseOutcome;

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
            await DisposeCurrentSessionAsync();
            SetState(LevelFlowState.Loading);

            LevelManifest manifest = await _dataProvider.GetManifestAsync(ct);
            LevelDescriptor descriptor = LevelIndexResolver.Resolve(manifest, index, out bool isComingSoon);
            if (isComingSoon || descriptor == null)
            {
                CurrentDescriptor = null;
                CurrentLevelIndex = index;
                SetState(LevelFlowState.ComingSoon);
                ComingSoonReached?.Invoke();
                return;
            }

            string levelJson = await _dataProvider.LoadLevelJsonAsync(descriptor.id, ct);
            ILevelSession session = await _gameplayFactory.CreateSessionAsync(descriptor, ct);

            LevelStatEntry stat = GetOrCreateLevelStat(descriptor.id);
            _failCountPrior = stat.fails;
            stat.attempts++;
            int attemptNumber = stat.attempts;

            _attemptBoosters.Clear();
            _reviveCountInAttempt = 0;
            _hasPendingLose = false;

            CurrentDescriptor = descriptor;
            CurrentLevelIndex = index;
            CurrentSession = session;
            session.Completed += OnSessionCompleted;

            TrackLevelStart(descriptor.id, index, attemptNumber);

            await session.LoadAsync(new LevelContext(descriptor, levelJson, attemptNumber), ct);
            session.StartLevel();
            SetState(LevelFlowState.Playing);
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
            if (CurrentSession == null || CurrentDescriptor == null)
            {
                return;
            }

            _attemptBoosters.Clear();
            _reviveCountInAttempt = 0;
            _hasPendingLose = false;

            LevelStatEntry stat = GetOrCreateLevelStat(CurrentDescriptor.id);
            _failCountPrior = stat.fails;
            stat.attempts++;

            TrackLevelStart(CurrentDescriptor.id, CurrentLevelIndex, stat.attempts);

            SetState(LevelFlowState.Loading);
            await CurrentSession.RestartAsync(ct);
            SetState(LevelFlowState.Playing);
        }

        public async UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct)
        {
            if (State != LevelFlowState.Playing || CurrentSession is not IBoosterHandler handler)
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

            bool applied = await handler.TryUseBoosterAsync(boosterId, ct);
            if (!applied)
            {
                return false;
            }

            if (_inventoryService != null)
            {
                _inventoryService.TryConsume(boosterId, 1, "booster_use");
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

        public async UniTask<bool> AcceptReviveAsync(string source, CancellationToken ct)
        {
            if (State != LevelFlowState.AwaitingRevive
                || !_hasPendingLose
                || CurrentSession is not IRevivable revivable)
            {
                return false;
            }

            _reviveCountInAttempt++;
            bool revived = await revivable.TryReviveAsync(new ReviveContext(source, _reviveCountInAttempt), ct);
            if (revived)
            {
                _hasPendingLose = false;
                SetState(LevelFlowState.Playing);
                return true;
            }

            await CommitLoseAsync(_pendingLoseOutcome, ct);
            return false;
        }

        public async UniTask DeclineReviveAsync(CancellationToken ct)
        {
            if (State != LevelFlowState.AwaitingRevive || !_hasPendingLose)
            {
                return;
            }

            await CommitLoseAsync(_pendingLoseOutcome, ct);
        }

        public async ValueTask DisposeAsync()
        {
            await DisposeCurrentSessionAsync();
            SetState(LevelFlowState.Idle);
        }

        private void OnSessionCompleted(LevelOutcome outcome)
        {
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
                _hasPendingLose = true;
                _pendingLoseOutcome = outcome;
                SetState(LevelFlowState.AwaitingRevive);
                ReviveOffered?.Invoke(CurrentDescriptor, outcome);
                return;
            }

            CommitLoseAndSaveAsync(outcome).Forget();
        }

        private async UniTaskVoid CommitWinAndSaveAsync(LevelOutcome outcome)
        {
            try
            {
                await CommitWinAsync(outcome, CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
            }
        }

        private async UniTaskVoid CommitLoseAndSaveAsync(LevelOutcome outcome)
        {
            try
            {
                await CommitLoseAsync(outcome, CancellationToken.None);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception)
            {
            }
        }

        private async UniTask CommitWinAsync(LevelOutcome outcome, CancellationToken ct)
        {
            LevelStatEntry stat = GetOrCreateLevelStat(CurrentDescriptor.id);
            stat.wins++;
            if (stat.bestDurationSeconds <= 0f || outcome.DurationSeconds < stat.bestDurationSeconds)
            {
                stat.bestDurationSeconds = outcome.DurationSeconds;
            }

            if (CurrentLevelIndex + 1 > _saveService.State.currentLevelIndex)
            {
                _saveService.State.currentLevelIndex = CurrentLevelIndex + 1;
            }

            _analytics.Track("level_complete", new Dictionary<string, object>
            {
                { "level_id", CurrentDescriptor.id },
                { "level_index", CurrentLevelIndex },
                { "duration_sec", outcome.DurationSeconds },
                { "fail_count_prior", _failCountPrior },
                { "boosters_json", SerializeBoosters(outcome) }
            });

            _messageBus.Publish(new LevelCompletedMessage(
                CurrentDescriptor.id,
                CurrentLevelIndex,
                outcome,
                _failCountPrior));

            SetState(LevelFlowState.Completed);
            LevelFinished?.Invoke(CurrentDescriptor, outcome);

            await _saveService.SaveAsync(SaveReason.LevelWin, ct);
        }

        private async UniTask CommitLoseAsync(LevelOutcome outcome, CancellationToken ct)
        {
            _hasPendingLose = false;

            LevelStatEntry stat = GetOrCreateLevelStat(CurrentDescriptor.id);
            stat.fails++;

            _analytics.Track("level_fail", new Dictionary<string, object>
            {
                { "level_id", CurrentDescriptor.id },
                { "level_index", CurrentLevelIndex },
                { "duration_sec", outcome.DurationSeconds },
                { "fail_count_total", stat.fails },
                { "boosters_json", SerializeBoosters(outcome) }
            });

            _messageBus.Publish(new LevelCompletedMessage(
                CurrentDescriptor.id,
                CurrentLevelIndex,
                outcome,
                _failCountPrior));

            SetState(LevelFlowState.Completed);
            LevelFinished?.Invoke(CurrentDescriptor, outcome);

            await _saveService.SaveAsync(SaveReason.LevelLose, ct);
        }

        private async UniTask DisposeCurrentSessionAsync()
        {
            if (CurrentSession == null)
            {
                return;
            }

            ILevelSession session = CurrentSession;
            CurrentSession = null;
            session.Completed -= OnSessionCompleted;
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

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using UnityEngine;

namespace PuzzleKit.Demo3D
{
    public sealed class Demo3DLevelSession : ILevelSession, IRevivable, IBoosterHandler
    {
        public const string UndoBoosterId = "undo";
        public const string ExtraStackBoosterId = "extra_stack";

        private const int ReviveExtraMoves = 3;
        private const int MaxRevivesPerAttempt = 1;

        private readonly Demo3DBoardView _boardView;
        private readonly Dictionary<string, int> _boostersUsed = new Dictionary<string, int>(StringComparer.Ordinal);

        private string _levelJson;
        private bool _isPlaying;
        private bool _isPaused;
        private bool _isCompleted;
        private int _revivesUsed;
        private float _startTime;

        public StackSortBoardLogic Board { get; private set; }
        public bool CanRevive => _revivesUsed < MaxRevivesPerAttempt && Board != null && Board.IsLost;

        public event Action<LevelOutcome> Completed;
        public event Action BoardChanged;

        public Demo3DLevelSession(Demo3DBoardView boardView = null)
        {
            _boardView = boardView;
        }

        public UniTask LoadAsync(LevelContext context, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            _levelJson = context.LevelJson;
            BuildBoardFromJson(_levelJson);
            return UniTask.CompletedTask;
        }

        public void StartLevel()
        {
            _isPlaying = true;
            _isPaused = false;
            _isCompleted = false;
            _startTime = Time.realtimeSinceStartup;
            if (_boardView != null)
            {
                _boardView.Bind(Board);
            }

            EvaluateCompletion();
        }

        public void Pause()
        {
            _isPaused = true;
        }

        public void Resume()
        {
            _isPaused = false;
        }

        public UniTask RestartAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            BuildBoardFromJson(_levelJson);
            StartLevel();
            return UniTask.CompletedTask;
        }

        public bool TryPlayerMove(int fromIndex, int toIndex)
        {
            if (!_isPlaying || _isPaused || _isCompleted || Board == null)
            {
                return false;
            }

            if (!Board.TryMove(fromIndex, toIndex))
            {
                return false;
            }

            NotifyBoardChanged();
            EvaluateCompletion();
            return true;
        }

        public bool CanUseBooster(string boosterId)
        {
            if (!_isPlaying || _isPaused || _isCompleted || Board == null)
            {
                return false;
            }

            if (string.Equals(boosterId, UndoBoosterId, StringComparison.Ordinal))
            {
                return Board.MovesUsed > 0;
            }

            if (string.Equals(boosterId, ExtraStackBoosterId, StringComparison.Ordinal))
            {
                return !Board.IsWon && !Board.IsLost;
            }

            return false;
        }

        public UniTask<bool> TryUseBoosterAsync(string boosterId, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (!CanUseBooster(boosterId))
            {
                return UniTask.FromResult(false);
            }

            if (string.Equals(boosterId, UndoBoosterId, StringComparison.Ordinal))
            {
                if (!Board.TryUndo())
                {
                    return UniTask.FromResult(false);
                }

                RecordBoosterUse(boosterId);
                NotifyBoardChanged();
                return UniTask.FromResult(true);
            }

            if (string.Equals(boosterId, ExtraStackBoosterId, StringComparison.Ordinal))
            {
                if (!Board.TryAddExtraStack())
                {
                    return UniTask.FromResult(false);
                }

                RecordBoosterUse(boosterId);
                if (_boardView != null)
                {
                    _boardView.Bind(Board);
                }

                BoardChanged?.Invoke();
                return UniTask.FromResult(true);
            }

            return UniTask.FromResult(false);
        }

        public UniTask<bool> TryReviveAsync(ReviveContext context, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            if (!CanRevive)
            {
                return UniTask.FromResult(false);
            }

            _revivesUsed++;
            bool addedStack = false;
            if (!Board.HasAnyLegalMove())
            {
                addedStack = Board.TryAddExtraStack();
            }

            Board.GrantExtraMoves(ReviveExtraMoves);
            _isCompleted = false;
            _isPlaying = true;
            _isPaused = false;
            if (addedStack && _boardView != null)
            {
                _boardView.Bind(Board);
                BoardChanged?.Invoke();
            }
            else
            {
                NotifyBoardChanged();
            }

            return UniTask.FromResult(true);
        }

        public ValueTask DisposeAsync()
        {
            _isPlaying = false;
            if (_boardView != null)
            {
                _boardView.Clear();
            }

            Board = null;
            return default;
        }

        private void BuildBoardFromJson(string json)
        {
            StackSortLevelData data = JsonUtility.FromJson<StackSortLevelData>(json);
            Board = new StackSortBoardLogic(data);
            _boostersUsed.Clear();
            _revivesUsed = 0;
            _isCompleted = false;
        }

        private void NotifyBoardChanged()
        {
            if (_boardView != null)
            {
                _boardView.Refresh();
            }

            BoardChanged?.Invoke();
        }

        private void EvaluateCompletion()
        {
            if (!Board.IsWon && !Board.IsLost)
            {
                return;
            }

            _isCompleted = true;
            _isPlaying = false;
            float duration = Mathf.Max(0f, Time.realtimeSinceStartup - _startTime);
            Dictionary<string, int> boostersSnapshot = _boostersUsed.Count > 0
                ? new Dictionary<string, int>(_boostersUsed, StringComparer.Ordinal)
                : null;
            Completed?.Invoke(new LevelOutcome(Board.IsWon, Board.MovesUsed, duration, boostersSnapshot));
        }

        private void RecordBoosterUse(string boosterId)
        {
            _boostersUsed.TryGetValue(boosterId, out int count);
            _boostersUsed[boosterId] = count + 1;
        }
    }
}

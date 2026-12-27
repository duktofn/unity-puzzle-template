using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using UnityEngine;

namespace PuzzleKit.Demo2D
{
    public sealed class Demo2DLevelSession : ILevelSession, IRevivable, IBoosterHandler
    {
        public const string UndoBoosterId = "undo";
        public const string HintBoosterId = "hint";

        private const int ReviveExtraMoves = 3;
        private const int MaxRevivesPerAttempt = 1;

        private readonly Demo2DBoardView _boardView;
        private readonly Dictionary<string, int> _boostersUsed = new Dictionary<string, int>(StringComparer.Ordinal);

        private string _levelJson;
        private bool _isPlaying;
        private bool _isPaused;
        private bool _isCompleted;
        private int _revivesUsed;
        private float _startTime;

        public LightsOutBoardLogic Board { get; private set; }
        public bool CanRevive => _revivesUsed < MaxRevivesPerAttempt && Board != null && Board.IsLost;

        public event Action<LevelOutcome> Completed;
        public event Action BoardChanged;
        public event Action<int, int> HintSuggested;

        public Demo2DLevelSession(Demo2DBoardView boardView = null)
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

        public bool TryPlayerToggle(int x, int y)
        {
            if (!_isPlaying || _isPaused || _isCompleted || Board == null)
            {
                return false;
            }

            if (!Board.TryToggle(x, y))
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

            if (string.Equals(boosterId, HintBoosterId, StringComparison.Ordinal))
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

            if (string.Equals(boosterId, HintBoosterId, StringComparison.Ordinal))
            {
                if (!Board.TryGetHintCell(out int x, out int y))
                {
                    return UniTask.FromResult(false);
                }

                RecordBoosterUse(boosterId);
                if (_boardView != null)
                {
                    _boardView.HighlightHint(x, y);
                }

                HintSuggested?.Invoke(x, y);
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
            Board.GrantExtraMoves(ReviveExtraMoves);
            _isCompleted = false;
            _isPlaying = true;
            _isPaused = false;
            NotifyBoardChanged();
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
            LightsOutLevelData data = JsonUtility.FromJson<LightsOutLevelData>(json);
            Board = new LightsOutBoardLogic(data);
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

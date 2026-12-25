using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class HomePopupQueue
    {
        private readonly PopupPriorityConfig _priorityConfig;
        private readonly List<QueueEntry> _entries = new List<QueueEntry>();
        private readonly HashSet<string> _queuedIds = new HashSet<string>(StringComparer.Ordinal);
        private int _nextSequence;

        public HomePopupQueue(PopupPriorityConfig priorityConfig = null)
        {
            _priorityConfig = priorityConfig;
        }

        public int PendingCount => _entries.Count;
        public bool IsProcessing { get; private set; }

        public bool Enqueue(string popupId, Func<CancellationToken, UniTask> showAction)
        {
            if (string.IsNullOrEmpty(popupId) || showAction == null || !_queuedIds.Add(popupId))
            {
                return false;
            }

            int priority = _priorityConfig != null ? _priorityConfig.GetPriority(popupId) : int.MaxValue;
            _entries.Add(new QueueEntry(popupId, priority, _nextSequence++, showAction));
            _entries.Sort(CompareEntries);
            return true;
        }

        public async UniTask<bool> ProcessNextAsync(CancellationToken ct)
        {
            if (IsProcessing || _entries.Count == 0)
            {
                return false;
            }

            QueueEntry entry = _entries[0];
            _entries.RemoveAt(0);
            IsProcessing = true;

            try
            {
                await entry.ShowAction(ct);
            }
            finally
            {
                _queuedIds.Remove(entry.PopupId);
                IsProcessing = false;
            }

            return true;
        }

        public async UniTask ProcessAllAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested && _entries.Count > 0)
            {
                if (!await ProcessNextAsync(ct))
                {
                    break;
                }
            }
        }

        public void Clear()
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                _queuedIds.Remove(_entries[i].PopupId);
            }

            _entries.Clear();
        }

        private static int CompareEntries(QueueEntry a, QueueEntry b)
        {
            int priorityComparison = a.Priority.CompareTo(b.Priority);
            return priorityComparison != 0 ? priorityComparison : a.Sequence.CompareTo(b.Sequence);
        }

        private readonly struct QueueEntry
        {
            public readonly string PopupId;
            public readonly int Priority;
            public readonly int Sequence;
            public readonly Func<CancellationToken, UniTask> ShowAction;

            public QueueEntry(string popupId, int priority, int sequence, Func<CancellationToken, UniTask> showAction)
            {
                PopupId = popupId;
                Priority = priority;
                Sequence = sequence;
                ShowAction = showAction;
            }
        }
    }
}

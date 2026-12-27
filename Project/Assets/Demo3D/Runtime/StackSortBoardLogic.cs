using System;
using System.Collections.Generic;

namespace PuzzleKit.Demo3D
{
    public sealed class StackSortBoardLogic
    {
        private readonly struct MoveRecord
        {
            public readonly int From;
            public readonly int To;

            public MoveRecord(int from, int to)
            {
                From = from;
                To = to;
            }
        }

        private readonly List<List<int>> _stacks;
        private readonly Stack<MoveRecord> _history = new Stack<MoveRecord>();

        public int StackCapacity { get; }
        public int MaxMoves { get; private set; }
        public int MovesUsed { get; private set; }
        public int StackCount => _stacks.Count;
        public bool IsWon => CheckWon();
        public bool IsLost => !IsWon && (MovesUsed >= MaxMoves || !HasAnyLegalMove());

        public StackSortBoardLogic(StackSortLevelData data)
        {
            if (data == null || data.stackCapacity < 2 || data.stacks == null || data.stacks.Count < 2)
            {
                throw new ArgumentException("Invalid Stack Sort level data.");
            }

            StackCapacity = data.stackCapacity;
            MaxMoves = Math.Max(1, data.maxMoves);
            _stacks = new List<List<int>>(data.stacks.Count);

            for (int i = 0; i < data.stacks.Count; i++)
            {
                List<int> source = data.stacks[i]?.blocks;
                List<int> copy = new List<int>(StackCapacity);
                if (source != null)
                {
                    if (source.Count > StackCapacity)
                    {
                        throw new ArgumentException($"Stack {i} exceeds stackCapacity {StackCapacity}.");
                    }

                    for (int j = 0; j < source.Count; j++)
                    {
                        copy.Add(source[j]);
                    }
                }

                _stacks.Add(copy);
            }
        }

        public IReadOnlyList<int> GetStack(int index)
        {
            return _stacks[index];
        }

        public bool HasAnyLegalMove()
        {
            int count = _stacks.Count;
            for (int from = 0; from < count; from++)
            {
                List<int> src = _stacks[from];
                if (src.Count == 0)
                {
                    continue;
                }

                for (int to = 0; to < count; to++)
                {
                    if (from != to && CanTransferBlock(src, _stacks[to]))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool CanMove(int fromIndex, int toIndex)
        {
            if (IsWon || MovesUsed >= MaxMoves || fromIndex == toIndex)
            {
                return false;
            }

            if (fromIndex < 0 || fromIndex >= _stacks.Count || toIndex < 0 || toIndex >= _stacks.Count)
            {
                return false;
            }

            return CanTransferBlock(_stacks[fromIndex], _stacks[toIndex]);
        }

        public bool TryMove(int fromIndex, int toIndex)
        {
            if (!CanMove(fromIndex, toIndex))
            {
                return false;
            }

            List<int> from = _stacks[fromIndex];
            List<int> to = _stacks[toIndex];
            int block = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(block);

            _history.Push(new MoveRecord(fromIndex, toIndex));
            MovesUsed++;
            return true;
        }

        public bool TryUndo()
        {
            if (_history.Count == 0)
            {
                return false;
            }

            MoveRecord last = _history.Pop();
            List<int> to = _stacks[last.To];
            List<int> from = _stacks[last.From];
            int block = to[to.Count - 1];
            to.RemoveAt(to.Count - 1);
            from.Add(block);
            MovesUsed--;
            return true;
        }

        public bool TryAddExtraStack()
        {
            _stacks.Add(new List<int>(StackCapacity));
            return true;
        }

        public void GrantExtraMoves(int amount)
        {
            if (amount > 0)
            {
                MaxMoves += amount;
            }
        }

        private bool CanTransferBlock(List<int> from, List<int> to)
        {
            if (from.Count == 0 || to.Count >= StackCapacity)
            {
                return false;
            }

            return to.Count == 0 || to[to.Count - 1] == from[from.Count - 1];
        }

        private bool CheckWon()
        {
            bool hasAnyBlock = false;
            for (int i = 0; i < _stacks.Count; i++)
            {
                List<int> stack = _stacks[i];
                if (stack.Count == 0)
                {
                    continue;
                }

                hasAnyBlock = true;
                if (stack.Count != StackCapacity)
                {
                    return false;
                }

                int color = stack[0];
                for (int j = 1; j < stack.Count; j++)
                {
                    if (stack[j] != color)
                    {
                        return false;
                    }
                }
            }

            return hasAnyBlock;
        }
    }
}

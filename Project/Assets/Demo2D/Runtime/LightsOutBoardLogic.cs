using System;
using System.Collections.Generic;

namespace PuzzleKit.Demo2D
{
    public sealed class LightsOutBoardLogic
    {
        private const int MaxHintBfsStates = 4096;

        private readonly bool[] _cells;
        private readonly Stack<int> _history = new Stack<int>();
        private int _litCount;

        public int Width { get; }
        public int Height { get; }
        public int MaxMoves { get; private set; }
        public int MovesUsed { get; private set; }
        public bool IsWon => _litCount == 0;
        public bool IsLost => !IsWon && MovesUsed >= MaxMoves;

        public LightsOutBoardLogic(LightsOutLevelData data)
        {
            if (data == null || data.width <= 0 || data.height <= 0 || data.cells == null || data.cells.Length != data.width * data.height)
            {
                throw new ArgumentException("Invalid Lights-Out level data.");
            }

            Width = data.width;
            Height = data.height;
            MaxMoves = Math.Max(1, data.maxMoves);
            _cells = new bool[data.cells.Length];

            for (int i = 0; i < data.cells.Length; i++)
            {
                bool lit = data.cells[i] != 0;
                _cells[i] = lit;
                if (lit)
                {
                    _litCount++;
                }
            }
        }

        public bool GetCell(int x, int y)
        {
            return _cells[y * Width + x];
        }

        public bool TryToggle(int x, int y)
        {
            if (IsWon || IsLost || x < 0 || x >= Width || y < 0 || y >= Height)
            {
                return false;
            }

            ApplyCrossToggle(x, y);
            _history.Push(y * Width + x);
            MovesUsed++;
            return true;
        }

        public bool TryUndo()
        {
            if (_history.Count == 0)
            {
                return false;
            }

            int index = _history.Pop();
            ApplyCrossToggle(index % Width, index / Width);
            MovesUsed--;
            return true;
        }

        public void GrantExtraMoves(int amount)
        {
            if (amount > 0)
            {
                MaxMoves += amount;
            }
        }

        public bool TryGetHintCell(out int x, out int y)
        {
            x = -1;
            y = -1;
            if (IsWon || IsLost)
            {
                return false;
            }

            int cellCount = Width * Height;
            if (cellCount <= 25 && TryFindFirstBfsMove(out int moveIndex))
            {
                x = moveIndex % Width;
                y = moveIndex / Width;
                return true;
            }

            for (int i = 0; i < _cells.Length; i++)
            {
                if (_cells[i])
                {
                    x = i % Width;
                    y = i / Width;
                    return true;
                }
            }

            return false;
        }

        private void ApplyCrossToggle(int x, int y)
        {
            FlipCell(x, y);
            if (x > 0) FlipCell(x - 1, y);
            if (x + 1 < Width) FlipCell(x + 1, y);
            if (y > 0) FlipCell(x, y - 1);
            if (y + 1 < Height) FlipCell(x, y + 1);
        }

        private void FlipCell(int x, int y)
        {
            int index = y * Width + x;
            bool next = !_cells[index];
            _cells[index] = next;
            _litCount += next ? 1 : -1;
        }

        private bool TryFindFirstBfsMove(out int firstMoveIndex)
        {
            firstMoveIndex = -1;
            int cellCount = Width * Height;
            int startMask = 0;
            for (int i = 0; i < cellCount; i++)
            {
                if (_cells[i])
                {
                    startMask |= 1 << i;
                }
            }

            if (startMask == 0)
            {
                return false;
            }

            int[] toggleMasks = BuildToggleMasks(Width, Height);
            Queue<int> queue = new Queue<int>();
            Dictionary<int, int> firstMoveByState = new Dictionary<int, int> { [startMask] = -1 };
            queue.Enqueue(startMask);

            while (queue.Count > 0 && firstMoveByState.Count < MaxHintBfsStates)
            {
                int current = queue.Dequeue();
                int rootMove = firstMoveByState[current];

                for (int i = 0; i < cellCount; i++)
                {
                    int next = current ^ toggleMasks[i];
                    int move = rootMove < 0 ? i : rootMove;
                    if (next == 0)
                    {
                        firstMoveIndex = move;
                        return true;
                    }

                    if (!firstMoveByState.ContainsKey(next))
                    {
                        firstMoveByState[next] = move;
                        queue.Enqueue(next);
                    }
                }
            }

            return false;
        }

        public static int[] BuildToggleMasks(int width, int height)
        {
            int count = width * height;
            int[] masks = new int[count];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;
                    int mask = 1 << index;
                    if (x > 0) mask |= 1 << (index - 1);
                    if (x + 1 < width) mask |= 1 << (index + 1);
                    if (y > 0) mask |= 1 << (index - width);
                    if (y + 1 < height) mask |= 1 << (index + width);
                    masks[index] = mask;
                }
            }

            return masks;
        }
    }
}

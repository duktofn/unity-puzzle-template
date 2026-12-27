using System;
using System.Collections.Generic;

namespace PuzzleKit.Demo2D
{
    public sealed class LightsOutBoardLogic
    {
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

            if (TrySolveMinMoves(out uint solutionMask, out int _) && solutionMask != 0u)
            {
                int cellCount = Width * Height;
                for (int i = 0; i < cellCount; i++)
                {
                    if (((solutionMask >> i) & 1u) != 0u)
                    {
                        x = i % Width;
                        y = i / Width;
                        return true;
                    }
                }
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

        public bool TrySolveMinMoves(out uint solutionMask, out int moveCount)
        {
            int n = Width * Height;
            if (n <= 0 || n > 25)
            {
                solutionMask = 0u;
                moveCount = -1;
                return false;
            }

            if (_litCount == 0)
            {
                solutionMask = 0u;
                moveCount = 0;
                return true;
            }

            Span<uint> rows = stackalloc uint[n];
            Span<int> pivotRowForCol = stackalloc int[n];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int idx = y * Width + x;
                    uint mask = 1u << idx;
                    if (x > 0) mask |= 1u << (idx - 1);
                    if (x + 1 < Width) mask |= 1u << (idx + 1);
                    if (y > 0) mask |= 1u << (idx - Width);
                    if (y + 1 < Height) mask |= 1u << (idx + Width);
                    rows[idx] = mask | (_cells[idx] ? (1u << n) : 0u);
                    pivotRowForCol[idx] = -1;
                }
            }

            int pivotRow = 0;
            for (int col = 0; col < n; col++)
            {
                int found = -1;
                for (int r = pivotRow; r < n; r++)
                {
                    if (((rows[r] >> col) & 1u) != 0u)
                    {
                        found = r;
                        break;
                    }
                }

                if (found < 0)
                {
                    continue;
                }

                uint swapTmp = rows[pivotRow];
                rows[pivotRow] = rows[found];
                rows[found] = swapTmp;
                uint pivotVal = rows[pivotRow];
                for (int r = 0; r < n; r++)
                {
                    if (r != pivotRow && ((rows[r] >> col) & 1u) != 0u)
                    {
                        rows[r] ^= pivotVal;
                    }
                }

                pivotRowForCol[col] = pivotRow++;
            }

            for (int r = pivotRow; r < n; r++)
            {
                if (((rows[r] >> n) & 1u) != 0u)
                {
                    solutionMask = 0u;
                    moveCount = -1;
                    return false;
                }
            }

            uint baseSolution = 0u;
            Span<uint> nullBasis = stackalloc uint[n - pivotRow];
            int freeCount = 0;
            for (int col = 0; col < n; col++)
            {
                int r = pivotRowForCol[col];
                if (r >= 0)
                {
                    if (((rows[r] >> n) & 1u) != 0u)
                    {
                        baseSolution |= 1u << col;
                    }
                }
                else
                {
                    uint basis = 1u << col;
                    for (int p = 0; p < n; p++)
                    {
                        int pr = pivotRowForCol[p];
                        if (pr >= 0 && ((rows[pr] >> col) & 1u) != 0u)
                        {
                            basis |= 1u << p;
                        }
                    }

                    nullBasis[freeCount++] = basis;
                }
            }

            uint bestMask = baseSolution;
            int bestMoves = CountBits(baseSolution);
            int comboCount = 1 << freeCount;
            for (int combo = 1; combo < comboCount; combo++)
            {
                uint candidate = baseSolution;
                for (int b = 0; b < freeCount; b++)
                {
                    if ((combo & (1 << b)) != 0)
                    {
                        candidate ^= nullBasis[b];
                    }
                }

                int moves = CountBits(candidate);
                if (moves < bestMoves)
                {
                    bestMoves = moves;
                    bestMask = candidate;
                }
            }

            solutionMask = bestMask;
            moveCount = bestMoves;
            return true;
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

        private static int CountBits(uint value)
        {
            int count = 0;
            while (value != 0u)
            {
                value &= value - 1u;
                count++;
            }

            return count;
        }
    }
}

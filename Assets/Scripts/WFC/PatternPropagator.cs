using System;
using System.Collections.Generic;

namespace RogueForge
{
    public sealed class PatternPropagator
    {
        private const int DirectionCount = 4;

        private readonly WfcGrid grid;
        private readonly int patternCount;
        private readonly int[][] compatible;
        private readonly int[] support;
        private readonly bool[] alive;

        private readonly Stack<int> pending = new Stack<int>();

        public PatternPropagator(WFCModel model, WfcGrid grid)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            this.grid = grid ??
                throw new ArgumentNullException(nameof(grid));

            if (model.PatternCount != grid.PatternCount)
            {
                throw new ArgumentException(
                    "El modelo y WfcGrid tienen cantidades diferentes de patrones.");
            }

            patternCount = model.PatternCount;

            compatible = new int[patternCount * DirectionCount][];

            int[] initialSupport = new int[patternCount * DirectionCount];

            for (int p = 0; p < patternCount; p++)
            {
                for (int d = 0; d < DirectionCount; d++)
                {
                    IReadOnlyList<int> list = model.GetCompatiblePatterns(p, (WfcDirection)d);

                    int[] copy = new int[list.Count];

                    for (int i = 0; i < copy.Length; i++)
                        copy[i] = list[i];

                    compatible[p * DirectionCount + d] = copy;
                    initialSupport[p * DirectionCount + d] = copy.Length;
                }
            }

            int stride = initialSupport.Length;

            support = new int[grid.CellCount * stride];
            alive = new bool[grid.CellCount * patternCount];

            for (int cell = 0; cell < grid.CellCount; cell++)
            {
                Array.Copy(
                    initialSupport, 0,
                    support, cell * stride,
                    stride);
            }

            for (int i = 0; i < alive.Length; i++)
                alive[i] = true;
        }

        public bool PropagateAll()
        {
            if (grid.HasContradiction)
                return false;

            for (int cell = 0; cell < grid.CellCount; cell++)
                Synchronize(cell);

            for (int cell = 0; cell < grid.CellCount; cell++)
            {
                for (int d = 0; d < DirectionCount; d++)
                {
                    if (GetNeighbor(cell, d) < 0)
                        continue;

                    for (int p = 0; p < patternCount; p++)
                    {
                        if (compatible[p * DirectionCount + d].Length != 0 ||
                            !alive[cell * patternCount + p])
                        {
                            continue;
                        }

                        if (!Remove(cell, p))
                            return false;
                    }
                }
            }

            return ProcessPending();
        }

        public bool PropagateFrom(int cellIndex)
        {
            if (grid.HasContradiction)
                return false;

            Synchronize(cellIndex);

            return ProcessPending();
        }

        private void Synchronize(int cell)
        {
            for (int p = 0; p < patternCount; p++)
            {
                int key = cell * patternCount + p;

                if (alive[key] && !grid.IsPossible(cell, p))
                {
                    alive[key] = false;
                    pending.Push(key);
                }
            }
        }

        private bool Remove(int cell, int pattern)
        {
            int key = cell * patternCount + pattern;

            alive[key] = false;
            pending.Push(key);

            grid.RemovePattern(cell, pattern);

            return !grid.HasContradiction;
        }

        private bool ProcessPending()
        {
            while (pending.Count > 0)
            {
                int key = pending.Pop();

                int cell = key / patternCount;
                int pattern = key % patternCount;

                for (int d = 0; d < DirectionCount; d++)
                {
                    int neighbor = GetNeighbor(cell, d);

                    if (neighbor < 0)
                        continue;

                    int opposite = d ^ 1;

                    foreach (int other in
                             compatible[pattern * DirectionCount + d])
                    {
                        int index =
                            (neighbor * patternCount + other) *
                            DirectionCount + opposite;

                        if (--support[index] == 0 &&
                            alive[neighbor * patternCount + other] &&
                            !Remove(neighbor, other))
                        {
                            return false;
                        }
                    }
                }
            }

            return !grid.HasContradiction;
        }

        private int GetNeighbor(int cell, int direction)
        {
            int x = cell % grid.Width;
            int y = cell / grid.Width;

            switch ((WfcDirection)direction)
            {
                case WfcDirection.Up: y++; break;
                case WfcDirection.Down: y--; break;
                case WfcDirection.Left: x--; break;
                default: x++; break;
            }

            return grid.IsInside(x, y) ? y * grid.Width + x : -1;
        }
    }
}
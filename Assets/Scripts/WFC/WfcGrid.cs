
using System;
using UnityEngine;

namespace RogueForge
{
    public sealed class WfcGrid
    {
        private readonly bool[][] domains;
        private readonly int[] possibleCounts;

        private readonly double[] patternWeights;
        private readonly double[] patternWeightLogWeights;

        private readonly double[] possibleWeightSums;
        private readonly double[] possibleWeightLogSums;

        public int Width { get; }
        public int Height { get; }

        public int CellCount => Width * Height;

        public int PatternCount { get; }

        public bool HasContradiction { get; private set; }

        public WfcGrid(WFCModel model, int outputWidth, int outputHeight)
        {
            if (model == null)
                throw new ArgumentNullException(nameof(model));

            if (model.PatternCount <= 0)
            {
                throw new ArgumentException(
                    "El modelo no contiene patrones"
                );
            }

            if (outputWidth < Pattern.Size ||
                outputHeight < Pattern.Size)
            {
                throw new ArgumentException(
                    "El mapa es demasiado pequeño"
                );
            }

            Width = outputWidth - Pattern.Size + 1;
            Height = outputHeight - Pattern.Size + 1;

            PatternCount = model.PatternCount;

            domains = new bool[CellCount][];
            possibleCounts = new int[CellCount];

            patternWeights = new double[PatternCount];
            patternWeightLogWeights = new double[PatternCount];

            possibleWeightSums = new double[CellCount];
            possibleWeightLogSums = new double[CellCount];

            double totalWeight = 0;
            double totalWeightLogSum = 0;

            for (int p = 0; p < PatternCount; p++)
            {
                double weight = model.GetFrequency(p);

                if (weight <= 0)
                {
                    throw new ArgumentException(
                        $"El patron {p} tiene una frecuencia invalida"
                    );
                }

                patternWeights[p] = weight;

                double weightLog = weight * Math.Log(weight);

                patternWeightLogWeights[p] = weightLog;

                totalWeight += weight;
                totalWeightLogSum += weightLog;
            }

            for (int i = 0; i < CellCount; i++)
            {
                domains[i] = new bool[PatternCount];

                for (int p = 0; p < PatternCount; p++)
                {
                    domains[i][p] = true;
                }

                possibleCounts[i] = PatternCount;

                possibleWeightSums[i] = totalWeight;
                possibleWeightLogSums[i] = totalWeightLogSum;
            }
        }

        public bool IsInside(int x, int y)
        {
            return x >= 0 && x < Width &&
                   y >= 0 && y < Height;
        }

        public int GetCellIndex(int x, int y)
        {
            if (!IsInside(x, y))
            {
                throw new ArgumentOutOfRangeException(
                    "La posicion está fuera de WfcGrid"
                );
            }

            return y * Width + x;
        }

        public bool IsPossible(
            int cellIndex,
            int patternIndex)
        {
            ValidateIndices(cellIndex, patternIndex);

            return domains[cellIndex][patternIndex];
        }

        public int GetPossibleCount(int cellIndex)
        {
            ValidateCellIndex(cellIndex);

            return possibleCounts[cellIndex];
        }

        public double GetPossibleWeightSum(int cellIndex)
        {
            ValidateCellIndex(cellIndex);

            return possibleWeightSums[cellIndex];
        }

        public double GetEntropy(int cellIndex)
        {
            ValidateCellIndex(cellIndex);

            int count = possibleCounts[cellIndex];

            if (count == 0)
                return double.PositiveInfinity;

            if (count == 1)
                return 0;

            double weightSum = possibleWeightSums[cellIndex];

            if (weightSum <= 0)
                return double.PositiveInfinity;

            return Math.Log(weightSum) -
                   possibleWeightLogSums[cellIndex] / weightSum;
        }
        public bool RemovePattern(int cellIndex, int patternIndex)
        {
            ValidateIndices(cellIndex, patternIndex);

            if (HasContradiction)
                return false;

            if (!domains[cellIndex][patternIndex])
                return false;

            domains[cellIndex][patternIndex] = false;

            possibleCounts[cellIndex]--;

            possibleWeightSums[cellIndex] -= patternWeights[patternIndex];

            possibleWeightLogSums[cellIndex] -= patternWeightLogWeights[patternIndex];

            if (possibleCounts[cellIndex] == 0)
            {
                possibleWeightSums[cellIndex] = 0;
                possibleWeightLogSums[cellIndex] = 0;

                HasContradiction = true;
            }

            return true;
        }

        public bool KeepOnlyPattern(int cellIndex, int patternIndex)
        {
            ValidateIndices(cellIndex, patternIndex);

            if (HasContradiction)
                return false;

            if (!domains[cellIndex][patternIndex])
            {
                HasContradiction = true;
                return false;
            }

            for (int p = 0; p < PatternCount; p++)
            {
                if (p == patternIndex)
                    continue;

                RemovePattern(cellIndex, p);

                if (HasContradiction)
                    return false;
            }

            return true;
        }

        public bool TryGetCollapsedPattern(int cellIndex, out int patternIndex)
        {
            ValidateCellIndex(cellIndex);

            patternIndex = -1;

            if (HasContradiction || possibleCounts[cellIndex] != 1)
            {
                return false;
            }

            for (int p = 0; p < PatternCount; p++)
            {
                if (domains[cellIndex][p])
                {
                    patternIndex = p;
                    return true;
                }
            }

            return false;
        }

        private void ValidateCellIndex(int cellIndex)
        {
            if (cellIndex < 0 || cellIndex >= CellCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cellIndex)
                );
            }
        }

        private void ValidateIndices(int cellIndex, int patternIndex)
        {
            ValidateCellIndex(cellIndex);

            if (patternIndex < 0 || patternIndex >= PatternCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(patternIndex)
                );
            }
        }
    }
}

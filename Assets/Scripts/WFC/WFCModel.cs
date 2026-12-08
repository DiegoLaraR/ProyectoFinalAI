using System;
using System.Collections.Generic;

namespace RogueForge
{
    public enum WfcDirection
    {
        Up = 0,
        Down = 1,
        Left = 2,
        Right = 3
    }

    public sealed class WFCModel
    {
        private readonly Pattern[] patterns;

        private readonly int[] frequencies;

        private readonly IReadOnlyList<int>[][] compatiblePatterns;

        public int PatternCount => patterns.Length;

        public int TotalOccurrences { get; private set; }

        private readonly Dictionary<Pattern, int> patternIndices = new Dictionary<Pattern, int>();

        public WFCModel(PatternLibrary library)
        {
            if (library == null)
            {
                throw new ArgumentNullException(nameof(library));
            }

            if (library.UniquePatternCount == 0 ||
                library.TotalOccurrences == 0)
            {
                throw new ArgumentException(
                    "La biblioteca no contiene patrones"
                );
            }

            int count = library.UniquePatternCount;

            patterns = new Pattern[count];
            frequencies = new int[count];

            TotalOccurrences = library.TotalOccurrences;

            for (int i = 0; i < count; i++)
            {
                patterns[i] = library.GetPattern(i);

                frequencies[i] = library.GetFrequency(i);

                patternIndices.Add(patterns[i], i);

                if (frequencies[i] <= 0)
                {
                    throw new InvalidOperationException(
                        $"El patron {i} tiene una frecuencia invalida"
                    );
                }
            }

            compatiblePatterns =
                new IReadOnlyList<int>[count][];

            BuildCompatibility();
        }

        public Pattern GetPattern(int index)
        {
            ValidatePatternIndex(index);

            return patterns[index];
        }

        public int GetFrequency(int index)
        {
            ValidatePatternIndex(index);

            return frequencies[index];
        }

        public IReadOnlyList<int> GetCompatiblePatterns(int patternIndex, WfcDirection direction)
        {
            ValidatePatternIndex(patternIndex);

            int directionIndex = (int)direction;

            if (directionIndex < 0 || directionIndex >= 4)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(direction)
                );
            }

            return compatiblePatterns[patternIndex][directionIndex];
        }

        private void BuildCompatibility()
        {
            int count = PatternCount;

            Dictionary<ulong, List<int>> leftEdges = new();

            Dictionary<ulong, List<int>> rightEdges = new();

            Dictionary<ulong, List<int>> bottomEdges = new();

            Dictionary<ulong, List<int>> topEdges = new();

            ulong[] leftKeys = new ulong[count];
            ulong[] rightKeys = new ulong[count];

            ulong[] bottomKeys = new ulong[count];
            ulong[] topKeys = new ulong[count];

            for (int i = 0; i < count; i++)
            {
                Pattern pattern = patterns[i];

                leftKeys[i] = GetHorizontalOverlapKey(pattern, 0);
                rightKeys[i] = GetHorizontalOverlapKey(pattern, 1);
                bottomKeys[i] = GetVerticalOverlapKey(pattern, 0);
                topKeys[i] = GetVerticalOverlapKey(pattern, 1);

                AddToIndex(leftEdges, leftKeys[i], i);
                AddToIndex(rightEdges, rightKeys[i], i);
                AddToIndex(bottomEdges, bottomKeys[i], i);
                AddToIndex(topEdges, topKeys[i], i);
            }

            for (int i = 0; i < count; i++)
            {
                compatiblePatterns[i] = new IReadOnlyList<int>[4];
                compatiblePatterns[i][(int)WfcDirection.Right] = FindMatches(leftEdges, rightKeys[i]);
                compatiblePatterns[i][(int)WfcDirection.Left] = FindMatches(rightEdges, leftKeys[i]);
                compatiblePatterns[i][(int)WfcDirection.Up] = FindMatches(bottomEdges, topKeys[i]);
                compatiblePatterns[i][(int)WfcDirection.Down] = FindMatches(topEdges, bottomKeys[i]);

            }
        }

        private static ulong GetHorizontalOverlapKey(Pattern pattern, int startX)
        {
            ulong key = 0;
            int shift = 0;

            for (int y = 0; y < Pattern.Size; y++)
            {
                for (int x = startX; x < startX + 2; x++)
                {
                    ulong value = (ulong)pattern.GetCell(x, y);

                    key |= value << shift;

                    shift += 4;
                }
            }

            return key;
        }

        private static ulong GetVerticalOverlapKey(Pattern pattern, int startY)
        {
            ulong key = 0;
            int shift = 0;

            for (int y = startY; y < startY + 2; y++)
            {
                for (int x = 0; x < Pattern.Size; x++)
                {
                    ulong value = (ulong)pattern.GetCell(x, y);

                    key |= value << shift;

                    shift += 4;
                }
            }

            return key;
        }

        private static void AddToIndex(Dictionary<ulong, List<int>> index, ulong key, int patternIndex)
        {
            if (!index.TryGetValue(key, out List<int> list))
            {
                list = new List<int>();

                index.Add(key, list);
            }

            list.Add(patternIndex);
        }

        private static IReadOnlyList<int> FindMatches(Dictionary<ulong, List<int>> index, ulong key)
        {
            if (index.TryGetValue(key, out List<int> matches))
            {
                return Array.AsReadOnly(matches.ToArray());
            }

            return Array.Empty<int>();
        }

        private void ValidatePatternIndex(int index)
        {
            if (index < 0 || index >= PatternCount)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(index)
                );
            }
        }

        public bool ContainsPattern(Pattern pattern)
        {
            return patternIndices.ContainsKey(pattern);
        }
    }
}
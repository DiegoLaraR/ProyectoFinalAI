
using System;
using System.Collections.Generic;

namespace RogueForge
{

    public class PatternLibrary
    {
        private readonly List<Pattern> patterns = new();

        private readonly List<int> frequencies = new();

        private readonly Dictionary<Pattern, int> indices = new();

        public int UniquePatternCount => patterns.Count;

        public int TotalOccurrences { get; private set; }

        internal void AddOccurrence(Pattern pattern)
        {
            if (indices.TryGetValue(pattern, out int index))
            {
                frequencies[index]++;
            }
            else
            {
                index = patterns.Count;

                indices.Add(pattern, index);

                patterns.Add(pattern);
                frequencies.Add(1);
            }

            TotalOccurrences++;
        }

        public Pattern GetPattern(int index)
        {
            return patterns[index];
        }

        public int GetFrequency(int index)
        {
            return frequencies[index];
        }
    }

    public static class PatternExtractor
    {
        public static PatternLibrary Extract(
            params MapData[] sourceMaps)
        {
            if (sourceMaps == null ||
                sourceMaps.Length == 0)
            {
                throw new ArgumentException(
                    "Se necesita al menos un mapa de entrenamiento"
                );
            }

            PatternLibrary library = new PatternLibrary();

            for (int mapIndex = 0;
                 mapIndex < sourceMaps.Length;
                 mapIndex++)
            {
                MapData map = sourceMaps[mapIndex];

                if (map == null || !map.IsInitialized)
                {
                    throw new ArgumentException(
                        $"El mapa de entrenamiento {mapIndex} es nulo o no está inicializado"
                    );
                }

                if (map.Width < Pattern.Size ||
                    map.Height < Pattern.Size)
                {
                    throw new ArgumentException(
                        $"El mapa {mapIndex} es demasiado pequeño para extraer patrones de 3x3."
                    );
                }

                for (int y = 0; y <= map.Height - Pattern.Size; y++)
                {
                    for (int x = 0; x <= map.Width - Pattern.Size; x++)
                    {
                        bool created = Pattern.TryCreate(map, x, y, out Pattern pattern);

                        if (!created)
                        {
                            throw new InvalidOperationException(
                                $"No se pudo extraer el patrón en ({x}, {y}) del mapa {mapIndex}."
                            );
                        }

                        library.AddOccurrence(pattern);
                    }
                }
            }

            return library;
        }
    }
}

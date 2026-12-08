using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    // Mide que tan lejos esta la sala del tesoro desde el inicio
    public static class TreasureAnalysis
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        public static bool TryMeasure(MapData map, out int treasureDistance, out int maxDistance)
        {
            treasureDistance = -1;
            maxDistance = 0;

            if (map == null || !map.IsInitialized || !map.HasStart)
                return false;

            Vector2Int start = map.StartPosition;

            if (!map.IsWalkable(start.x, start.y))
                return false;

            int width = map.Width;
            int[] distances = new int[width * map.Height];

            for (int i = 0; i < distances.Length; i++)
                distances[i] = -1;

            Queue<Vector2Int> queue = new();

            distances[start.y * width + start.x] = 0;
            queue.Enqueue(start);

            bool hasTreasure = false;

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();
                int currentDistance = distances[current.y * width + current.x];

                if (currentDistance > maxDistance)
                    maxDistance = currentDistance;

                if (map.GetCell(current.x, current.y).type == TileType.Treasure)
                {
                    hasTreasure = true;

                    if (treasureDistance < 0 || currentDistance < treasureDistance)
                        treasureDistance = currentDistance;
                }

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = current + direction;

                    if (!map.IsWalkable(next.x, next.y))
                        continue;

                    int nextIndex = next.y * width + next.x;

                    if (distances[nextIndex] >= 0)
                        continue;

                    distances[nextIndex] = currentDistance + 1;
                    queue.Enqueue(next);
                }
            }

            return hasTreasure;
        }

        public static bool IsTreasure(MapData map, Vector2Int position)
        {
            return map != null &&
                   map.TryGetCell(position.x, position.y, out MapCell cell) &&
                   cell.type == TileType.Treasure;
        }
    }
}
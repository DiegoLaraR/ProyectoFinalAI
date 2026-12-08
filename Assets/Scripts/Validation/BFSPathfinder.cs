using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    public static class BFSPathfinder
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        public static bool TryFindPath(MapData map, Vector2Int start, Vector2Int goal, out List<Vector2Int> path)
        {
            path = new List<Vector2Int>();

            if (map == null || !map.IsInitialized)
                return false;

            if (!map.IsInside(start.x, start.y) || !map.IsInside(goal.x, goal.y))
                return false;

            if (!map.IsWalkable(start.x, start.y) || !map.IsWalkable(goal.x, goal.y))
                return false;

            int width = map.Width;
            int totalCells = width * map.Height;

            int startIndex = start.y * width + start.x;
            int goalIndex = goal.y * width + goal.x;

            bool[] visited = new bool[totalCells];

            int[] parent = new int[totalCells];

            for (int i = 0; i < parent.Length; i++)
            {
                parent[i] = -1;
            }

            Queue<int> queue = new();

            visited[startIndex] = true;
            queue.Enqueue(startIndex);

            bool found = false;

            while (queue.Count > 0)
            {
                int currentIndex = queue.Dequeue();

                if (currentIndex == goalIndex)
                {
                    found = true;
                    break;
                }

                int currentX = currentIndex % width;
                int currentY = currentIndex / width;

                Vector2Int current = new(currentX, currentY);

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbor = current + direction;

                    if (!map.IsInside(neighbor.x, neighbor.y))
                        continue;

                    int neighborIndex = neighbor.y * width + neighbor.x;

                    if (visited[neighborIndex])
                        continue;

                    if (!map.IsWalkable(neighbor.x, neighbor.y))
                        continue;

                    visited[neighborIndex] = true;

                    parent[neighborIndex] = currentIndex;

                    queue.Enqueue(neighborIndex);
                }
            }

            if (!found)
                return false;

            int currentPathIndex = goalIndex;

            while (currentPathIndex != startIndex)
            {
                int x = currentPathIndex % width;
                int y = currentPathIndex / width;

                path.Add(new Vector2Int(x, y));

                currentPathIndex = parent[currentPathIndex];
            }

            path.Add(start);

            path.Reverse();

            return true;
        }
        public static HashSet<Vector2Int> GetReachableCells(MapData map, Vector2Int start)
        {
            HashSet<Vector2Int> reachable = new();

            if (map == null || !map.IsInitialized)
                return reachable;

            if (!map.IsWalkable(start.x, start.y))
                return reachable;

            Queue<Vector2Int> queue = new();

            reachable.Add(start);
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbor = current + direction;

                    if (!map.IsInside(neighbor.x, neighbor.y))
                        continue;

                    if (!map.IsWalkable(neighbor.x, neighbor.y))
                        continue;

                    if (!reachable.Add(neighbor))
                        continue;

                    queue.Enqueue(neighbor);
                }
            }

            return reachable;
        }


        public static bool TryFindFarthestReachableCell(MapData map, Vector2Int start, out Vector2Int farthest)
        {
            farthest = start;

            if (map == null || !map.IsInitialized)
                return false;

            if (!map.IsWalkable(start.x, start.y))
                return false;

            int totalCells = map.Width * map.Height;

            int[] distances = new int[totalCells];

            for (int i = 0; i < totalCells; i++)
            {
                distances[i] = -1;
            }

            Queue<int> queue = new();

            int startIndex = start.y * map.Width + start.x;

            distances[startIndex] = 0;

            queue.Enqueue(startIndex);

            int maxDistance = 0;

            while (queue.Count > 0)
            {
                int currentIndex = queue.Dequeue();

                int currentX = currentIndex % map.Width;
                int currentY = currentIndex / map.Width;

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int neighbor = new Vector2Int(currentX, currentY) + direction;

                    if (!map.IsInside(neighbor.x, neighbor.y))
                        continue;

                    if (!map.IsWalkable(neighbor.x, neighbor.y))
                        continue;

                    int neighborIndex = neighbor.y * map.Width + neighbor.x;

                    if (distances[neighborIndex] != -1)
                        continue;

                    distances[neighborIndex] = distances[currentIndex] + 1;

                    queue.Enqueue(neighborIndex);

                    if (distances[neighborIndex] > maxDistance)
                    {
                        maxDistance = distances[neighborIndex];

                        farthest = neighbor;
                    }
                }
            }

            return maxDistance > 0;
        }
    }
}
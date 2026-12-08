using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    public class RoomInfo
    {
        public List<Vector2Int> Cells { get; private set; }

        public Vector2Int Min { get; private set; }
        public Vector2Int Max { get; private set; }

        public bool IsTreasure { get; }

        public int Area => Cells.Count;

        public RoomInfo(Vector2Int firstCell, bool isTreasure = false)
        {
            Cells = new List<Vector2Int>();

            Min = firstCell;
            Max = firstCell;

            IsTreasure = isTreasure;

            AddCell(firstCell);
        }

        public void AddCell(Vector2Int position)
        {
            Cells.Add(position);

            Min = new Vector2Int(Mathf.Min(Min.x, position.x), Mathf.Min(Min.y, position.y));

            Max = new Vector2Int(Mathf.Max(Max.x, position.x), Mathf.Max(Max.y, position.y));
        }
    }

    public static class RoomDetector
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        public static List<RoomInfo> Detect(MapData map)
        {
            return DetectOfType(map, TileType.RoomFloor);
        }

        public static List<RoomInfo> DetectTreasureRooms(MapData map)
        {
            return DetectOfType(map, TileType.Treasure);
        }

        // Habitaciones normales primero y luego las del tesoro
        public static List<RoomInfo> DetectAll(MapData map)
        {
            List<RoomInfo> rooms = Detect(map);

            rooms.AddRange(DetectTreasureRooms(map));

            return rooms;
        }

        private static List<RoomInfo> DetectOfType(MapData map, TileType roomType)
        {
            List<RoomInfo> rooms = new List<RoomInfo>();

            if (map == null || !map.IsInitialized)
                return rooms;

            int width = map.Width;
            int height = map.Height;

            bool isTreasure = roomType == TileType.Treasure;

            bool[] visited = new bool[width * height];

            Queue<Vector2Int> queue = new();

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = y * width + x;

                    if (visited[index])
                        continue;

                    MapCell cell = map.GetCell(x, y);

                    if (cell.type != roomType)
                        continue;

                    RoomInfo room = new(new Vector2Int(x, y), isTreasure);

                    visited[index] = true;

                    queue.Enqueue(new Vector2Int(x, y));

                    while (queue.Count > 0)
                    {
                        Vector2Int current = queue.Dequeue();

                        foreach (Vector2Int direction in Directions)
                        {
                            Vector2Int neighbor = current + direction;

                            if (!map.IsInside(
                                neighbor.x,
                                neighbor.y))
                                continue;

                            int neighborIndex = neighbor.y * width + neighbor.x;

                            if (visited[neighborIndex])
                                continue;

                            MapCell neighborCell = map.GetCell(neighbor.x, neighbor.y);

                            if (neighborCell.type != roomType)
                                continue;

                            visited[neighborIndex] = true;

                            queue.Enqueue(neighbor);

                            room.AddCell(neighbor);
                        }
                    }

                    rooms.Add(room);
                }
            }
            return rooms;
        }
    }
}
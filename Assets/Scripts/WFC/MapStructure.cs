using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    // Reglas que aplican:
    // Una habitacion (normal o del tesoro) esta rodeada por paredes
    // Una habitacion tiene al menos una puerta
    // La sala del tesoro tiene exactamente una puerta
    // No existen paredes sin ninguna celda transitable alrededor
    public static class MapStructure
    {
        private static readonly Vector2Int[] Dir4 =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        public static void Normalize(MapData map, GenerationConfig config)
        {
            if (map == null || !map.IsInitialized || config == null)
                return;

            int w = map.Width;
            int h = map.Height;

            List<RoomInfo> rooms = RoomDetector.DetectAll(map);
            int[] roomId = BuildRoomIds(map, rooms);
            int[] doorCount = new int[rooms.Count];
            bool[] validDoor = new bool[w * h];

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (map.GetCell(x, y).type != TileType.Door)
                        continue;

                    int index = y * w + x;

                    if (!CanEdit(map, config, x, y) ||
                        IsDoorShape(map, x, y))
                    {
                        validDoor[index] = true;
                        CountDoor(roomId, doorCount, w, h, x, y);
                    }
                    else if (!HasRoomNeighbor(map, x, y, true))
                    {
                        map.TrySetCellType(x, y, TileType.CorridorFloor);
                    }
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (map.GetCell(x, y).type != TileType.CorridorFloor ||
                        !CanEdit(map, config, x, y))
                    {
                        continue;
                    }

                    foreach (Vector2Int d in Dir4)
                    {
                        int id = RoomIdAt(roomId, w, h, x + d.x, y + d.y);

                        if (id < 0 || doorCount[id] > 0)
                            continue;

                        if (!map.IsWalkable(x - d.x, y - d.y))
                            continue;

                        if (!map.TrySetCellType(x, y, TileType.Door))
                            break;

                        validDoor[y * w + x] = true;
                        CountDoor(roomId, doorCount, w, h, x, y);

                        break;
                    }
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    TileType type = map.GetCell(x, y).type;

                    if (type != TileType.CorridorFloor && type != TileType.Door)
                    {
                        continue;
                    }

                    if (validDoor[y * w + x] || !HasRoomNeighbor(map, x, y, false) || !CanEdit(map, config, x, y))
                    {
                        continue;
                    }

                    map.TrySetCellType(x, y, TileType.Wall);
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (map.GetCell(x, y).type != TileType.Door || !CanEdit(map, config, x, y))
                    {
                        continue;
                    }

                    if (CountWalkable4(map, x, y) < 2)
                        map.TrySetCellType(x, y, TileType.Wall);
                }
            }

            LimitTreasureDoors(map, config);

            RebuildWalls(map, config);
        }

        // Deja una sola puerta en cada sala del tesoro
        private static void LimitTreasureDoors(MapData map, GenerationConfig config)
        {
            foreach (RoomInfo treasure in RoomDetector.DetectTreasureRooms(map))
            {
                List<Vector2Int> doors = GetRoomDoors(map, treasure);

                if (doors.Count <= 1)
                    continue;

                // Se conserva una puerta que no se pueda editar (bloqueada) si existe
                Vector2Int keep = doors[0];

                foreach (Vector2Int door in doors)
                {
                    if (!CanEdit(map, config, door.x, door.y))
                    {
                        keep = door;
                        break;
                    }
                }

                foreach (Vector2Int door in doors)
                {
                    if (door == keep || !CanEdit(map, config, door.x, door.y))
                        continue;

                    map.TrySetCellType(door.x, door.y, TileType.Wall);
                }
            }
        }

        public static void RebuildWalls(MapData map, GenerationConfig config)
        {
            if (map == null || !map.IsInitialized || config == null)
                return;

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (!CanEdit(map, config, x, y))
                        continue;

                    TileType type = map.GetCell(x, y).type;

                    if (MapData.IsWalkable(type))
                        continue;

                    TileType wanted = HasWalkableNeighbor8(map, x, y) ? TileType.Wall : TileType.Void;

                    if (type != wanted)
                        map.TrySetCellType(x, y, wanted);
                }
            }
        }

        public static void Validate(MapData map, GenerationConfig config, MapValidationResult result)
        {
            if (map == null || !map.IsInitialized || config == null || result == null)
            {
                return;
            }

            int w = map.Width;

            List<RoomInfo> rooms = RoomDetector.DetectAll(map);
            int[] roomId = BuildRoomIds(map, rooms);

            int normalNumber = 0;
            int treasureNumber = 0;

            for (int i = 0; i < rooms.Count; i++)
            {
                RoomInfo room = rooms[i];

                string label = room.IsTreasure
                    ? $"La sala del tesoro {++treasureNumber}"
                    : $"La habitacion {++normalNumber}";

                int openCells = 0;

                foreach (Vector2Int cell in room.Cells)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dy == 0)
                                continue;

                            int nx = cell.x + dx;
                            int ny = cell.y + dy;

                            if (!map.TryGetCell(nx, ny, out MapCell around))
                            {
                                if (!map.GetCell(cell.x, cell.y).isLocked)
                                    openCells++;

                                continue;
                            }

                            if (around.isLocked)
                                continue;

                            bool closed =
                                around.type == TileType.Wall ||
                                around.type == TileType.Door ||
                                (MapData.IsRoomLike(around.type) &&
                                 roomId[ny * w + nx] == i);

                            if (!closed)
                                openCells++;
                        }
                    }
                }

                if (openCells > 0)
                {
                    result.AddError(
                        $"{label} no está rodeada completamente por paredes ({openCells} celdas abiertas)");
                }

                int doorCount = GetRoomDoors(map, room).Count;

                if (doorCount == 0)
                    result.AddError($"{label} no tiene puerta");
                else if (room.IsTreasure && doorCount > 1)
                    result.AddError($"{label} tiene {doorCount} puertas y solo debe tener una");
            }

            int badDoors = 0;
            int floatingWalls = 0;

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    MapCell current = map.GetCell(x, y);

                    if (current.isLocked)
                        continue;

                    if (current.type == TileType.Door)
                    {
                        if (!HasRoomNeighbor(map, x, y, true) || CountWalkable4(map, x, y) < 2)
                        {
                            badDoors++;
                        }
                    }
                    else if (current.type == TileType.Wall)
                    {
                        bool boundary = config.constrainBoundary && (x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1);

                        if (!boundary && !HasWalkableNeighbor8(map, x, y))
                            floatingWalls++;
                    }
                }
            }

            if (badDoors > 0)
            {
                result.AddError($"Existen {badDoors} puertas que no conectan una habitación con otra zona transitable");
            }

            if (floatingWalls > 0)
            {
                result.AddError($"Existen {floatingWalls} paredes sin ninguna zona transitable cerca");
            }
        }

        public static List<Vector2Int> GetRoomDoors(MapData map, RoomInfo room)
        {
            HashSet<Vector2Int> doors = new();

            foreach (Vector2Int cell in room.Cells)
            {
                foreach (Vector2Int d in Dir4)
                {
                    Vector2Int next = cell + d;

                    if (map.TryGetCell(next.x, next.y, out MapCell side) && side.type == TileType.Door)
                        doors.Add(next);
                }
            }

            return new List<Vector2Int>(doors);
        }


        private static bool CanEdit(MapData map, GenerationConfig config, int x, int y)
        {
            if (config.constrainBoundary && (x == 0 || y == 0 || x == map.Width - 1 || y == map.Height - 1))
            {
                return false;
            }

            return !map.GetCell(x, y).isLocked;
        }

        private static bool IsDoorShape(MapData map, int x, int y)
        {
            foreach (Vector2Int d in Dir4)
            {
                if (IsRoomLike(map, x + d.x, y + d.y) && map.IsWalkable(x - d.x, y - d.y))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsRoomLike(MapData map, int x, int y)
        {
            return map.TryGetCell(x, y, out MapCell cell) && MapData.IsRoomLike(cell.type);
        }

        private static bool HasRoomNeighbor(MapData map, int x, int y, bool fourOnly)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    if (fourOnly && dx != 0 && dy != 0)
                        continue;

                    if (IsRoomLike(map, x + dx, y + dy))
                        return true;
                }
            }

            return false;
        }

        private static bool HasWalkableNeighbor8(MapData map, int x, int y)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    if (map.IsWalkable(x + dx, y + dy))
                        return true;
                }
            }

            return false;
        }

        private static int CountWalkable4(MapData map, int x, int y)
        {
            int count = 0;

            foreach (Vector2Int d in Dir4)
            {
                if (map.IsWalkable(x + d.x, y + d.y))
                    count++;
            }

            return count;
        }

        private static int[] BuildRoomIds(MapData map, List<RoomInfo> rooms)
        {
            int[] ids = new int[map.Width * map.Height];

            for (int i = 0; i < ids.Length; i++)
                ids[i] = -1;

            for (int r = 0; r < rooms.Count; r++)
            {
                foreach (Vector2Int cell in rooms[r].Cells)
                    ids[cell.y * map.Width + cell.x] = r;
            }

            return ids;
        }

        private static int RoomIdAt(int[] roomId, int w, int h, int x, int y)
        {
            if (x < 0 || y < 0 || x >= w || y >= h)
                return -1;

            return roomId[y * w + x];
        }

        private static void CountDoor(int[] roomId, int[] doorCount, int w, int h, int x, int y)
        {
            foreach (Vector2Int d in Dir4)
            {
                int id = RoomIdAt(roomId, w, h, x + d.x, y + d.y);

                if (id >= 0)
                    doorCount[id]++;
            }
        }
    }
}
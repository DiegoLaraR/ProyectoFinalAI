using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{

    public enum NeighborOperation
    {
        ExpandRoom,
        ShrinkRoom,
        WidenCorridor,
        NarrowCorridor
    }

    public sealed class NeighborCandidate
    {
        public MapData Map { get; }

        public NeighborOperation Operation { get; }

        public int ChangedCells { get; }

        public NeighborCandidate(
            MapData map,
            NeighborOperation operation,
            int changedCells)
        {
            Map = map;
            Operation = operation;
            ChangedCells = changedCells;
        }
    }

    public sealed partial class NeighborGenerator
    {
        private readonly GenerationConfig config;

        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        private static readonly NeighborOperation[] Operations =
        {
            NeighborOperation.ExpandRoom,
            NeighborOperation.ShrinkRoom,
            NeighborOperation.WidenCorridor,
            NeighborOperation.NarrowCorridor
        };

        public NeighborGenerator(GenerationConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException(
                    "Configuracion invalida: " + error
                );
            }

            this.config = config;
        }

        public List<NeighborCandidate> GenerateNeighbors(MapData current, MapData lockReference, System.Random random, int maxCandidates = 6)
        {
            if (current == null || !current.IsInitialized)
                throw new ArgumentException("El mapa no es valido");

            if (random == null)
                throw new ArgumentNullException(nameof(random));

            List<NeighborCandidate> candidates = new();

            if (maxCandidates < 1)
                return candidates;

            if (current.Width != config.width || current.Height != config.height)
            {
                throw new ArgumentException(
                    "El mapa no coincide con las dimensiones configuradas"
                );
            }

            if (lockReference != null && (!lockReference.IsInitialized || lockReference.Width != current.Width || lockReference.Height != current.Height))
            {
                throw new ArgumentException(
                    "La referencia de bloqueos no tiene dimensiones validas"
                );
            }

            List<RoomInfo> rooms = RoomDetector.Detect(current);
            int[] roomIds = BuildRoomIds(current, rooms);

            List<Vector2Int>[] options =
            {
                CollectExpandCells(current, lockReference, roomIds),
                CollectShrinkCells(current, lockReference, rooms),
                CollectWidenCells(current, lockReference),
                CollectNarrowCells(current, lockReference)
            };

            int maxAttempts = maxCandidates * 4;

            for (int attempt = 0; attempt < maxAttempts && candidates.Count < maxCandidates; attempt++)
            {
                List<int> available = new();

                for (int i = 0; i < options.Length; i++)
                {
                    if (options[i].Count > 0)
                        available.Add(i);
                }

                if (available.Count == 0)
                    break;

                int operationIndex = available[random.Next(available.Count)];
                NeighborOperation operation = Operations[operationIndex];

                List<Vector2Int> cells = options[operationIndex];
                int cellIndex = random.Next(cells.Count);
                Vector2Int cell = cells[cellIndex];
                cells.RemoveAt(cellIndex);

                MapData neighborMap = current.Clone();

                if (!neighborMap.TrySetCellType(cell.x, cell.y, GetResultType(operation)))
                    continue;

                MapStructure.RebuildWalls(neighborMap, config);

                if (operation == NeighborOperation.ShrinkRoom &&
                    RoomDetector.Detect(neighborMap).Count != rooms.Count)
                {
                    continue;
                }

                if (ContainsEquivalentMap(candidates, neighborMap))
                    continue;

                candidates.Add(new NeighborCandidate(
                    neighborMap,
                    operation,
                    CountChangedCells(current, neighborMap)));
            }

            return candidates;
        }

        private static TileType GetResultType(NeighborOperation operation)
        {
            return operation switch
            {
                NeighborOperation.ExpandRoom => TileType.RoomFloor,
                NeighborOperation.ShrinkRoom => TileType.Wall,
                NeighborOperation.WidenCorridor => TileType.CorridorFloor,
                _ => TileType.Wall
            };
        }

        private List<Vector2Int> CollectExpandCells(MapData map, MapData lockReference, int[] roomIds)
        {
            List<Vector2Int> result = new();

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map.GetCell(x, y).type != TileType.Wall)
                        continue;

                    if (!CanModify(map, lockReference, x, y))
                        continue;

                    int ownerRoom = -1;

                    foreach (Vector2Int direction in Directions)
                    {
                        int id = RoomIdAt(map, roomIds, x + direction.x, y + direction.y);

                        if (id >= 0)
                        {
                            ownerRoom = id;
                            break;
                        }
                    }

                    if (ownerRoom < 0)
                        continue;

                    if (ExpandKeepsEnclosure(map, lockReference, roomIds, x, y, ownerRoom))
                        result.Add(new Vector2Int(x, y));
                }
            }

            return result;
        }

        private bool ExpandKeepsEnclosure(MapData map, MapData lockReference, int[] roomIds, int x, int y, int ownerRoom)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    int nx = x + dx;
                    int ny = y + dy;

                    if (!map.TryGetCell(nx, ny, out MapCell around))
                        return false;

                    switch (around.type)
                    {
                        case TileType.RoomFloor:
                            if (roomIds[ny * map.Width + nx] != ownerRoom)
                                return false;
                            break;

                        case TileType.Wall:
                        case TileType.Door:
                            break;

                        case TileType.Void:
                            if (!around.isLocked && !CanModify(map, lockReference, nx, ny))
                                return false;
                            break;

                        default:
                            return false;
                    }
                }
            }

            return true;
        }

        private List<Vector2Int> CollectShrinkCells(MapData map, MapData lockReference, List<RoomInfo> rooms)
        {
            List<Vector2Int> result = new();

            foreach (RoomInfo room in rooms)
            {
                if (room.Area <= config.minRoomArea)
                    continue;

                foreach (Vector2Int cell in room.Cells)
                {
                    if (!CanModify(map, lockReference, cell.x, cell.y))
                        continue;

                    if (HasNeighborOfType4(map, cell.x, cell.y, TileType.Door))
                        continue;

                    result.Add(cell);
                }
            }

            return result;
        }

        // Pared junto a un pasillo, lejos de habitaciones y del perimetro
        private List<Vector2Int> CollectWidenCells(MapData map, MapData lockReference)
        {
            List<Vector2Int> result = new();

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map.GetCell(x, y).type != TileType.Wall)
                        continue;

                    if (!CanModify(map, lockReference, x, y))
                        continue;

                    if (!HasNeighborOfType4(map, x, y, TileType.CorridorFloor))
                        continue;

                    if (HasNeighborOfType8(map, x, y, TileType.RoomFloor) ||
                        HasNeighborOfType8(map, x, y, TileType.Treasure))
                        continue;

                    if (config.constrainBoundary && TouchesBoundary8(x, y))
                        continue;

                    result.Add(new Vector2Int(x, y));
                }
            }

            return result;
        }

        // Pasillo que no esta junto a una puerta
        private List<Vector2Int> CollectNarrowCells(MapData map, MapData lockReference)
        {
            List<Vector2Int> result = new();

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map.GetCell(x, y).type != TileType.CorridorFloor)
                        continue;

                    if (!CanModify(map, lockReference, x, y))
                        continue;

                    if (HasNeighborOfType4(map, x, y, TileType.Door))
                        continue;

                    result.Add(new Vector2Int(x, y));
                }
            }

            return result;
        }

        private bool CanModify(MapData map, MapData lockReference, int x, int y)
        {
            if (!map.IsInside(x, y))
                return false;

            if (config.constrainBoundary &&
                IsBoundary(x, y))
                return false;

            MapCell cell = map.GetCell(x, y);

            if (cell.isLocked)
                return false;

            if (IsLockedInReference(
                lockReference,
                x,
                y))
            {
                return false;
            }

            if (map.HasStart &&
                map.StartPosition == new Vector2Int(x, y))
            {
                return false;
            }

            if (map.HasExit &&
                map.ExitPosition == new Vector2Int(x, y))
            {
                return false;
            }

            return true;
        }

        private bool IsLockedInReference(MapData reference, int x, int y)
        {
            if (reference == null)
                return false;

            return reference.GetCell(x, y).isLocked;
        }

        private bool IsBoundary(int x, int y)
        {
            return x == 0 ||
                   y == 0 ||
                   x == config.width - 1 ||
                   y == config.height - 1;
        }

        private bool TouchesBoundary8(int x, int y)
        {
            return x <= 1 ||
                   y <= 1 ||
                   x >= config.width - 2 ||
                   y >= config.height - 2;
        }

        private static bool HasNeighborOfType4(MapData map, int x, int y, TileType type)
        {
            foreach (Vector2Int direction in Directions)
            {
                if (map.TryGetCell(x + direction.x, y + direction.y, out MapCell cell) && cell.type == type)
                    return true;
            }

            return false;
        }

        private static bool HasNeighborOfType8(MapData map, int x, int y, TileType type)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    if (map.TryGetCell(x + dx, y + dy, out MapCell cell) && cell.type == type)
                        return true;
                }
            }

            return false;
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

        private static int RoomIdAt(MapData map, int[] roomIds, int x, int y)
        {
            if (!map.IsInside(x, y))
                return -1;

            return roomIds[y * map.Width + x];
        }

        private static int CountChangedCells(MapData before, MapData after)
        {
            int changed = 0;

            for (int y = 0; y < before.Height; y++)
            {
                for (int x = 0; x < before.Width; x++)
                {
                    if (before.GetCell(x, y).type != after.GetCell(x, y).type)
                        changed++;
                }
            }

            return changed;
        }

        private static bool ContainsEquivalentMap(List<NeighborCandidate> candidates, MapData map)
        {
            foreach (NeighborCandidate candidate in candidates)
            {
                if (AreTerrainEqual(candidate.Map, map))
                    return true;
            }

            return false;
        }

        private static bool AreTerrainEqual(MapData first, MapData second)
        {
            if (first.Width != second.Width || first.Height != second.Height)
                return false;

            for (int y = 0; y < first.Height; y++)
            {
                for (int x = 0; x < first.Width; x++)
                {
                    if (first.GetCell(x, y).type !=
                        second.GetCell(x, y).type)
                    {
                        return false;
                    }
                }
            }

            return first.StartPosition == second.StartPosition && first.ExitPosition == second.ExitPosition;
        }
    }
}
using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    public sealed class MapRepair
    {
        private const int PlacementAttempts = 300;
        private const int TreasurePlacementAttempts = 400;

        private readonly GenerationConfig config;
        private readonly System.Random random;
        private readonly int width;
        private readonly int height;

        private readonly TileType[] tiles;
        private readonly bool[] locked;
        private readonly bool[] fixedCells;

        private readonly List<List<int>> requiredTreasures = new();

        private readonly List<List<int>> treasureCandidates = new();

        private MapRepair(MapData source, GenerationConfig config, MapData lockReference, System.Random random)
        {
            this.config = config;
            this.random = random;

            width = source.Width;
            height = source.Height;

            tiles = new TileType[width * height];
            locked = new bool[width * height];
            fixedCells = new bool[width * height];

            for (int i = 0; i < tiles.Length; i++)
            {
                int x = i % width;
                int y = i / width;

                tiles[i] = source.GetCell(x, y).type;

                if (lockReference != null && lockReference.GetCell(x, y).isLocked)
                {
                    locked[i] = true;
                    tiles[i] = lockReference.GetCell(x, y).type;
                }

                bool boundary = config.constrainBoundary && (x == 0 || y == 0 || x == width - 1 || y == height - 1);

                if (boundary && !locked[i])
                    tiles[i] = config.boundaryType;

                fixedCells[i] = locked[i] || boundary;
            }
        }

        public static MapData Repair(MapData source, GenerationConfig config, MapData lockReference, System.Random random, int targetRooms)
        {
            MapRepair repair = new(source, config, lockReference, random);

            MapData result = repair.Run(targetRooms);

            if (result != null)
                return result;

            repair = new MapRepair(source, config, lockReference, random);
            repair.ClearUnlocked();

            return repair.Run(targetRooms);
        }

        private MapData Run(int targetRooms)
        {
            CollectTreasureAreas();

            int rooms = SelectRooms(targetRooms);

            if (rooms > config.maxRooms)
                return null;

            if (!PlaceTreasureRooms())
                return null;

            while (rooms < targetRooms && TryAddRoom())
                rooms++;

            if (rooms < config.minRooms)
                return null;

            ApplyStructure(true);
            PruneLooseAreas();
            ClearTreasureEntrances();

            if (!ConnectAll())
                return null;

            if (!ConnectTreasureRooms())
                return null;

            ApplyStructure(false);

            if (FindAreas(t => MapData.IsWalkable(t)).Count > 1)
                return null;

            return Build();
        }

        private void ClearUnlocked()
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!fixedCells[i])
                    tiles[i] = TileType.Void;
            }
        }


        private int SelectRooms(int targetRooms)
        {
            List<List<int>> required = new List<List<int>>();
            List<List<int>> optional = new List<List<int>>();

            foreach (List<int> room in FindAreas(t => t == TileType.RoomFloor))
            {
                bool hasLock = false;

                foreach (int cell in room)
                    hasLock |= locked[cell];

                if (hasLock)
                {
                    required.Add(room);
                    continue;
                }

                optional.Add(room);

                foreach (int cell in room)
                    tiles[cell] = TileType.Wall;
            }

            foreach (List<int> room in required)
            {
                if (!GrowArea(room, TileType.RoomFloor, config.minRoomArea))
                    return config.maxRooms + 1;
            }

            int count = required.Count;

            while (optional.Count > 0 && count < targetRooms)
            {
                int index = random.Next(optional.Count);
                List<int> room = optional[index];
                optional.RemoveAt(index);

                if (room.Count < config.minRoomArea || TouchesRoom(room) || !RingFits(room))
                {
                    continue;
                }

                foreach (int cell in room)
                    tiles[cell] = TileType.RoomFloor;

                count++;
            }

            return count;
        }

        private bool GrowArea(List<int> area, TileType type, int minArea)
        {
            bool[] mine = new bool[tiles.Length];

            foreach (int cell in area)
                mine[cell] = true;

            while (area.Count < minArea)
            {
                List<int> options = new List<int>();

                foreach (int cell in area)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int next = Neighbor(cell, d);

                        if (next < 0 || mine[next] || fixedCells[next])
                            continue;

                        if (!CellFits(next))
                            continue;

                        bool touchesOther = false;
                        int nx = next % width;
                        int ny = next / width;

                        for (int dy = -1; dy <= 1; dy++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int around = At(nx + dx, ny + dy);

                                if (around >= 0 && !mine[around] && MapData.IsRoomLike(tiles[around]))
                                {
                                    touchesOther = true;
                                }
                            }
                        }

                        if (!touchesOther)
                            options.Add(next);
                    }
                }

                if (options.Count == 0)
                    return false;

                int chosen = options[random.Next(options.Count)];

                mine[chosen] = true;
                tiles[chosen] = type;
                area.Add(chosen);
            }

            return true;
        }

        private bool TouchesRoom(List<int> room)
        {
            foreach (int cell in room)
            {
                int x = cell % width;
                int y = cell / width;

                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int next = At(x + dx, y + dy);

                        if (next >= 0 && MapData.IsRoomLike(tiles[next]))
                            return true;
                    }
                }
            }

            return false;
        }

        private bool RingFits(List<int> room)
        {
            foreach (int cell in room)
            {
                if (!CellFits(cell))
                    return false;
            }

            return true;
        }

        private bool CellFits(int cell)
        {
            int x = cell % width;
            int y = cell / width;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    int next = At(x + dx, y + dy);

                    if (next < 0)
                        return false;

                    if (fixedCells[next] && tiles[next] != TileType.Wall &&
                        !MapData.IsRoomLike(tiles[next]) && tiles[next] != TileType.Door)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private bool TryAddRoom()
        {
            int side = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(config.minRoomArea)));

            for (int attempt = 0; attempt < PlacementAttempts; attempt++)
            {
                int w = Math.Max(2, side) + random.Next(3);
                int h = Math.Max(2, side) + random.Next(3);

                if (w > width || h > height)
                    continue;

                int x = random.Next(width - w + 1);
                int y = random.Next(height - h + 1);

                if (CanPlace(x, y, w, h, config.minRoomArea))
                {
                    Place(x, y, w, h, TileType.RoomFloor);
                    return true;
                }
            }

            int smallHeight = (config.minRoomArea + side - 1) / side;

            List<int> positions = new();

            for (int y = 0; y + smallHeight <= height; y++)
            {
                for (int x = 0; x + side <= width; x++)
                {
                    if (CanPlace(x, y, side, smallHeight, config.minRoomArea))
                        positions.Add(y * width + x);
                }
            }

            if (positions.Count == 0)
                return false;

            int position = positions[random.Next(positions.Count)];

            Place(position % width, position / width, side, smallHeight, TileType.RoomFloor);

            return true;
        }

        private bool CanPlace(int left, int bottom, int w, int h, int minArea)
        {
            if (w * h < minArea)
                return false;

            if (left < 1 || bottom < 1 ||
                left + w > width - 1 || bottom + h > height - 1)
            {
                return false;
            }

            for (int y = bottom - 2; y <= bottom + h + 1; y++)
            {
                for (int x = left - 2; x <= left + w + 1; x++)
                {
                    if (x < 0 || y < 0 || x >= width || y >= height)
                        continue;

                    int cell = y * width + x;

                    if (MapData.IsRoomLike(tiles[cell]))
                        return false;

                    bool inside = x >= left && x < left + w && y >= bottom && y < bottom + h;

                    bool ring = !inside && x >= left - 1 && x <= left + w && y >= bottom - 1 && y <= bottom + h;

                    if (inside && fixedCells[cell])
                        return false;

                    if (ring && fixedCells[cell] && tiles[cell] != TileType.Wall)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void Place(int left, int bottom, int w, int h, TileType type)
        {
            for (int y = bottom; y < bottom + h; y++)
            {
                for (int x = left; x < left + w; x++)
                    tiles[y * width + x] = type;
            }
        }


        private void CollectTreasureAreas()
        {
            foreach (List<int> area in FindAreas(t => t == TileType.Treasure))
            {
                bool hasLock = false;

                foreach (int cell in area)
                    hasLock |= locked[cell];

                if (hasLock)
                {
                    requiredTreasures.Add(area);
                    continue;
                }

                treasureCandidates.Add(area);

                foreach (int cell in area)
                    tiles[cell] = TileType.Wall;
            }
        }

        private bool PlaceTreasureRooms()
        {
            foreach (List<int> area in requiredTreasures)
            {
                if (!GrowArea(area, TileType.Treasure, config.minTreasureArea))
                    return false;
            }

            if (requiredTreasures.Count > 0 || !config.requireTreasureRoom)
                return true;

            Vector2 center = RoomCentroid();

            List<int> best = null;
            double bestScore = -1;

            foreach (List<int> candidate in treasureCandidates)
            {
                if (candidate.Count < config.minTreasureArea)
                    continue;

                if (TouchesRoom(candidate) || !RingFits(candidate))
                    continue;

                bool usesFixed = false;

                foreach (int cell in candidate)
                    usesFixed |= fixedCells[cell];

                if (usesFixed)
                    continue;

                double score = Vector2.Distance(AreaCentroid(candidate), center);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best != null)
            {
                foreach (int cell in best)
                    tiles[cell] = TileType.Treasure;

                return true;
            }

            return TryAddTreasureRoom(center);
        }

        private bool TryAddTreasureRoom(Vector2 center)
        {
            int minArea = config.minTreasureArea;

            int bestLeft = -1;
            int bestBottom = -1;
            int bestW = 0;
            int bestH = 0;
            double bestScore = -1;

            for (int attempt = 0; attempt < TreasurePlacementAttempts; attempt++)
            {
                int w = 2 + random.Next(4);
                int h = Math.Max(2, (minArea + w - 1) / w) + random.Next(2);

                if (random.Next(2) == 0)
                {
                    int temp = w;
                    w = h;
                    h = temp;
                }

                if (w + 2 > width || h + 2 > height)
                    continue;

                int x = random.Next(width - w + 1);
                int y = random.Next(height - h + 1);

                if (!CanPlace(x, y, w, h, minArea))
                    continue;

                double score = Vector2.Distance(new Vector2(x + w * 0.5f, y + h * 0.5f), center) + random.NextDouble();

                if (score > bestScore)
                {
                    bestScore = score;
                    bestLeft = x;
                    bestBottom = y;
                    bestW = w;
                    bestH = h;
                }
            }

            if (bestScore < 0)
                return false;

            Place(bestLeft, bestBottom, bestW, bestH, TileType.Treasure);

            return true;
        }

        private void ClearTreasureEntrances()
        {
            for (int i = 0; i < tiles.Length; i++)
            {
                if (fixedCells[i])
                    continue;

                if (tiles[i] != TileType.Door && tiles[i] != TileType.CorridorFloor)
                    continue;

                if (NearTreasure(i))
                    tiles[i] = TileType.Wall;
            }
        }

        private bool ConnectTreasureRooms()
        {
            foreach (List<int> area in FindAreas(t => t == TileType.Treasure))
            {
                if (!CarveTreasureConnection(area))
                    return false;
            }

            return true;
        }

        private bool CarveTreasureConnection(List<int> area)
        {
            bool[] inArea = new bool[tiles.Length];
            int[] parent = new int[tiles.Length];

            for (int i = 0; i < parent.Length; i++)
                parent[i] = -1;

            foreach (int cell in area)
                inArea[cell] = true;

            Queue<int> queue = new Queue<int>();

            List<int> lockedDoors = new();

            foreach (int cell in area)
            {
                for (int d = 0; d < 4; d++)
                {
                    int next = Neighbor(cell, d);

                    if (next >= 0 && !inArea[next] && tiles[next] == TileType.Door && fixedCells[next] && !lockedDoors.Contains(next))
                    {
                        lockedDoors.Add(next);
                    }
                }
            }

            if (lockedDoors.Count > 0)
            {
                foreach (int door in lockedDoors)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int next = Neighbor(door, d);

                        if (next >= 0 && MapData.IsWalkable(tiles[next]) && tiles[next] != TileType.Treasure)
                            return true;
                    }
                }

                foreach (int door in lockedDoors)
                {
                    parent[door] = door;
                    queue.Enqueue(door);
                }
            }
            else
            {
                List<int> doorCandidates = new();

                foreach (int cell in area)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int next = Neighbor(cell, d);

                        if (next < 0 || inArea[next] || fixedCells[next] || parent[next] >= 0)
                            continue;

                        if (MapData.IsWalkable(tiles[next]))
                            continue;

                        parent[next] = cell;
                        doorCandidates.Add(next);
                    }
                }

                Shuffle(doorCandidates);

                foreach (int candidate in doorCandidates)
                    queue.Enqueue(candidate);
            }

            int target = -1;

            while (queue.Count > 0 && target < 0)
            {
                int current = queue.Dequeue();

                for (int d = 0; d < 4; d++)
                {
                    int next = Neighbor(current, d);

                    if (next < 0 || parent[next] >= 0 || inArea[next])
                        continue;

                    if (MapData.IsWalkable(tiles[next]) && tiles[next] != TileType.Treasure)
                    {
                        parent[next] = current;
                        target = next;
                        break;
                    }

                    if (fixedCells[next] || tiles[next] == TileType.Treasure)
                        continue;

                    if (NearTreasure(next))
                        continue;

                    int roomCell = RoomFloorNeighbor4(next);

                    if (roomCell >= 0)
                    {
                        parent[next] = current;
                        parent[roomCell] = next;
                        target = roomCell;
                        break;
                    }

                    if (HasRoomNeighbor(next, false))
                        continue;

                    parent[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (target < 0)
                return false;

            for (int cell = parent[target]; !MapData.IsWalkable(tiles[cell]); cell = parent[cell])
            {
                tiles[cell] = HasRoomLikeNeighbor4(cell) ? TileType.Door : TileType.CorridorFloor;
            }

            return true;
        }

        private Vector2 RoomCentroid()
        {
            double sumX = 0;
            double sumY = 0;
            int count = 0;

            for (int i = 0; i < tiles.Length; i++)
            {
                if (tiles[i] != TileType.RoomFloor)
                    continue;

                sumX += i % width;
                sumY += i / width;
                count++;
            }

            if (count == 0)
                return new Vector2((width - 1) * 0.5f, (height - 1) * 0.5f);

            return new Vector2((float)(sumX / count), (float)(sumY / count));
        }

        private Vector2 AreaCentroid(List<int> area)
        {
            double sumX = 0;
            double sumY = 0;

            foreach (int cell in area)
            {
                sumX += cell % width;
                sumY += cell / width;
            }

            return new Vector2((float)(sumX / area.Count), (float)(sumY / area.Count));
        }

        private bool NearTreasure(int cell)
        {
            int x = cell % width;
            int y = cell / width;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int next = At(x + dx, y + dy);

                    if (next >= 0 && tiles[next] == TileType.Treasure)
                        return true;
                }
            }

            return false;
        }

        private int RoomFloorNeighbor4(int cell)
        {
            for (int d = 0; d < 4; d++)
            {
                int next = Neighbor(cell, d);

                if (next >= 0 && tiles[next] == TileType.RoomFloor)
                    return next;
            }

            return -1;
        }

        private bool HasRoomLikeNeighbor4(int cell)
        {
            for (int d = 0; d < 4; d++)
            {
                int next = Neighbor(cell, d);

                if (next >= 0 && MapData.IsRoomLike(tiles[next]))
                    return true;
            }

            return false;
        }

        private void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);

                (list[i], list[j]) = (list[j], list[i]);
            }
        }


        private void PruneLooseAreas()
        {
            foreach (List<int> area in FindAreas(t => MapData.IsWalkable(t)))
            {
                bool useful = false;

                foreach (int cell in area)
                    useful |= locked[cell] || MapData.IsRoomLike(tiles[cell]);

                if (useful)
                    continue;

                foreach (int cell in area)
                    tiles[cell] = TileType.Wall;
            }
        }

        private void ApplyStructure(bool full)
        {
            MapData map = ToMapData();

            if (full)
                MapStructure.Normalize(map, config);
            else
                MapStructure.RebuildWalls(map, config);

            for (int i = 0; i < tiles.Length; i++)
                tiles[i] = map.GetCell(i % width, i / width).type;
        }

        private bool ConnectAll()
        {
            for (int guard = 0; guard <= tiles.Length; guard++)
            {
                List<List<int>> areas = FindAreas(t => MapData.IsWalkable(t) && t != TileType.Treasure);

                if (areas.Count <= 1)
                    return true;

                bool connected = false;

                for (int source = 0;
                     source < areas.Count && !connected;
                     source++)
                {
                    connected = CarveConnection(areas, source);
                }

                if (!connected)
                    return false;
            }

            return false;
        }

        private bool CarveConnection(List<List<int>> areas, int source)
        {
            int[] areaOf = new int[tiles.Length];
            int[] parent = new int[tiles.Length];

            for (int i = 0; i < tiles.Length; i++)
            {
                areaOf[i] = -1;
                parent[i] = -1;
            }

            for (int a = 0; a < areas.Count; a++)
            {
                foreach (int cell in areas[a])
                    areaOf[cell] = a;
            }

            Queue<int> queue = new Queue<int>();

            foreach (int cell in areas[source])
            {
                parent[cell] = cell;
                queue.Enqueue(cell);
            }

            int target = -1;

            while (queue.Count > 0 && target < 0)
            {
                int current = queue.Dequeue();

                for (int d = 0; d < 4; d++)
                {
                    int next = Neighbor(current, d);

                    if (next < 0 || parent[next] >= 0)
                        continue;

                    if (NearTreasure(next))
                        continue;

                    if (MapData.IsWalkable(tiles[next]))
                    {
                        if (areaOf[next] != source)
                        {
                            parent[next] = current;
                            target = next;
                            break;
                        }

                        continue;
                    }

                    if (fixedCells[next])
                        continue;

                    int foreign = ForeignRoomNeighbor(next, areaOf, source);

                    if (foreign >= 0)
                    {
                        parent[next] = current;
                        parent[foreign] = next;
                        target = foreign;
                        break;
                    }

                    if (HasRoomNeighbor(next, true))
                    {
                        if (tiles[current] != TileType.RoomFloor)
                            continue;

                        parent[next] = current;
                        queue.Enqueue(next);
                        continue;
                    }

                    if (HasRoomNeighbor(next, false))
                        continue;

                    parent[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (target < 0)
                return false;

            for (int cell = parent[target]; !MapData.IsWalkable(tiles[cell]); cell = parent[cell])
            {
                tiles[cell] = HasRoomNeighbor(cell, true) ? TileType.Door : TileType.CorridorFloor;
            }

            return true;
        }

        private int ForeignRoomNeighbor(int cell, int[] areaOf, int source)
        {
            for (int d = 0; d < 4; d++)
            {
                int next = Neighbor(cell, d);

                if (next >= 0 &&
                    tiles[next] == TileType.RoomFloor &&
                    areaOf[next] != source)
                {
                    return next;
                }
            }

            return -1;
        }

        private bool HasRoomNeighbor(int cell, bool fourOnly)
        {
            int x = cell % width;
            int y = cell / width;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                        continue;

                    if (fourOnly && dx != 0 && dy != 0)
                        continue;

                    int next = At(x + dx, y + dy);

                    if (next >= 0 && tiles[next] == TileType.RoomFloor)
                        return true;
                }
            }

            return false;
        }

        private MapData ToMapData()
        {
            MapData map = new(width, height);

            for (int i = 0; i < tiles.Length; i++)
            {
                int x = i % width;
                int y = i / width;

                map.TrySetCellType(x, y, tiles[i]);

                if (locked[i])
                    map.TrySetLocked(x, y, true);
            }

            return map;
        }
        private MapData Build()
        {
            MapData map = ToMapData();
            List<int> roomCells = new();
            List<int> treasureCells = new();

            for (int i = 0; i < tiles.Length; i++)
            {
                if (tiles[i] == TileType.RoomFloor)
                    roomCells.Add(i);
                else if (tiles[i] == TileType.Treasure)
                    treasureCells.Add(i);
            }

            if (roomCells.Count < 2)
                return null;

            int first = roomCells[random.Next(roomCells.Count)];
            int second = FindFarthestRoomCell(first, out int best);

            if (second < 0)
                return null;

            for (int i = 0; i < 6; i++)
            {
                int candidate = FindFarthestRoomCell(second, out int distance);

                if (candidate < 0 || distance <= best)
                    break;

                first = second;
                second = candidate;
                best = distance;
            }

            int start;
            int exit;

            if (treasureCells.Count > 0)
            {
                int[] fromTreasure = Distances(treasureCells);

                start = fromTreasure[first] >= fromTreasure[second] ? first : second;
                exit = start == first ? second : first;

                if (!TreasureFarEnough(start, treasureCells))
                {
                    int farthest = -1;
                    int farthestDistance = -1;

                    foreach (int cell in roomCells)
                    {
                        if (fromTreasure[cell] > farthestDistance)
                        {
                            farthestDistance = fromTreasure[cell];
                            farthest = cell;
                        }
                    }

                    if (farthest >= 0)
                    {
                        int alternativeExit = FindFarthestRoomCell(farthest, out _);

                        if (alternativeExit >= 0)
                        {
                            start = farthest;
                            exit = alternativeExit;
                        }
                    }
                }
            }
            else
            {
                start = random.Next(2) == 0 ? first : second;
                exit = start == first ? second : first;
            }

            if (!map.SetStartPosition(new Vector2Int(start % width, start / width)) ||
                !map.SetExitPosition(new Vector2Int(exit % width, exit / width)))
            {
                return null;
            }

            return map;
        }

        private bool TreasureFarEnough(int start, List<int> treasureCells)
        {
            int[] fromStart = Distances(new List<int> { start });

            int maxDistance = 0;

            for (int i = 0; i < fromStart.Length; i++)
            {
                if (fromStart[i] > maxDistance)
                    maxDistance = fromStart[i];
            }

            int treasureDistance = int.MaxValue;

            foreach (int cell in treasureCells)
            {
                if (fromStart[cell] >= 0 && fromStart[cell] < treasureDistance)
                    treasureDistance = fromStart[cell];
            }

            if (treasureDistance == int.MaxValue || maxDistance == 0)
                return false;

            return (double)treasureDistance / maxDistance >= config.minTreasureDistanceRatio;
        }

        private int[] Distances(List<int> sources)
        {
            int[] distances = new int[tiles.Length];

            for (int i = 0; i < distances.Length; i++)
                distances[i] = -1;

            Queue<int> queue = new();

            foreach (int source in sources)
            {
                distances[source] = 0;
                queue.Enqueue(source);
            }

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();

                for (int d = 0; d < 4; d++)
                {
                    int next = Neighbor(current, d);

                    if (next < 0 || distances[next] >= 0 || !MapData.IsWalkable(tiles[next]))
                        continue;

                    distances[next] = distances[current] + 1;
                    queue.Enqueue(next);
                }
            }

            return distances;
        }

        private int FindFarthestRoomCell(int start, out int distance)
        {
            int[] distances = Distances(new List<int> { start });

            int best = -1;
            distance = 0;

            for (int i = 0; i < distances.Length; i++)
            {
                if (i != start && tiles[i] == TileType.RoomFloor && distances[i] > distance)
                {
                    distance = distances[i];
                    best = i;
                }
            }

            return best;
        }


        private List<List<int>> FindAreas(Func<TileType, bool> matches)
        {
            List<List<int>> areas = new List<List<int>>();
            bool[] visited = new bool[tiles.Length];

            for (int i = 0; i < tiles.Length; i++)
            {
                if (visited[i] || !matches(tiles[i]))
                    continue;

                List<int> area = new();

                visited[i] = true;
                area.Add(i);

                for (int head = 0; head < area.Count; head++)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int next = Neighbor(area[head], d);

                        if (next < 0 || visited[next] || !matches(tiles[next]))
                        {
                            continue;
                        }

                        visited[next] = true;
                        area.Add(next);
                    }
                }

                areas.Add(area);
            }

            return areas;
        }

        private int At(int x, int y)
        {
            if (x < 0 || y < 0 || x >= width || y >= height)
                return -1;

            return y * width + x;
        }

        private int Neighbor(int cell, int direction)
        {
            int x = cell % width;

            return direction switch
            {
                0 => cell + width < tiles.Length ? cell + width : -1,
                1 => cell - width >= 0 ? cell - width : -1,
                2 => x > 0 ? cell - 1 : -1,
                _ => x < width - 1 ? cell + 1 : -1,
            };
        }
    }
}
using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    public static class TrainingMapValidator
    {

        public static bool TryValidateForRuntime(MapData map, int expectedWidth, int expectedHeight, bool constrainBoundary, TileType boundaryType, out string error)
        {
            error = null;

            if (map == null)
            {
                error = "El mapa de entrenamiento es null";
                return false;
            }

            if (map.Width != expectedWidth ||
                map.Height != expectedHeight)
            {
                error = $"Dimensiones incorrectas " +
                        $"Esperadas: {expectedWidth}x{expectedHeight} " +
                        $"Recibidas: {map.Width}x{map.Height}";

                return false;
            }

            if (constrainBoundary && MapData.IsWalkable(boundaryType))
            {
                error = "El terreno del perimetro no puede ser transitable";
                return false;
            }

            int roomFloorCount = 0;
            int corridorFloorCount = 0;
            int walkableCount = 0;

            Vector2Int[] directions =
            {
                Vector2Int.up,
                Vector2Int.down,
                Vector2Int.left,
                Vector2Int.right
            };

            Vector2Int firstWalkable = new(-1, -1);

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    Vector2Int position = new Vector2Int(x, y);

                    MapCell cell = map.GetCell(position.x, position.y);

                    bool isBoundary =
                        x == 0 ||
                        y == 0 ||
                        x == map.Width - 1 ||
                        y == map.Height - 1;

                    if (constrainBoundary &&
                        isBoundary &&
                        cell.type != boundaryType)
                    {
                        error =
                            $"El perímetro debe ser {boundaryType} " +
                            $"Se encontró {cell.type} en ({x}, {y})";

                        return false;
                    }

                    switch (cell.type)
                    {
                        case TileType.Wall:
                        case TileType.Void:
                        case TileType.Treasure:
                            break;

                        case TileType.RoomFloor:
                            roomFloorCount++;
                            break;

                        case TileType.CorridorFloor:
                            corridorFloorCount++;
                            break;

                        case TileType.Door:

                            int walkableNeighbors = 0;

                            foreach (Vector2Int direction in directions)
                            {
                                Vector2Int neighbor = position + direction;

                                if (!map.TryGetCell(
                                    neighbor.x,
                                    neighbor.y,
                                    out MapCell neighborCell))
                                {
                                    continue;
                                }

                                if (MapData.IsWalkable(neighborCell.type))
                                    walkableNeighbors++;
                            }

                            if (walkableNeighbors < 2)
                            {
                                error =
                                    $"La puerta en ({x}, {y}) no tiene al menos dos vecinos transitables";

                                return false;
                            }

                            break;

                        default:
                            error = $"Tipo de terreno desconocido en ({x}, {y})";
                            return false;
                    }

                    if (MapData.IsWalkable(cell.type))
                    {
                        walkableCount++;

                        if (firstWalkable.x < 0)
                            firstWalkable = position;
                    }
                }
            }

            if (roomFloorCount == 0)
            {
                error = "El mapa no contiene habitaciones";
                return false;
            }

            if (corridorFloorCount == 0)
            {
                error = "El mapa no contiene pasillos";
                return false;
            }

            if (walkableCount == 0)
            {
                error = "El mapa no contiene celdas transitables";
                return false;
            }

            // Cada sala del tesoro debe tener una sola puerta
            foreach (RoomInfo treasure in RoomDetector.DetectTreasureRooms(map))
            {
                int doors = MapStructure.GetRoomDoors(map, treasure).Count;

                if (doors != 1)
                {
                    error =
                        $"La sala del tesoro en ({treasure.Min.x}, {treasure.Min.y}) tiene {doors} puertas; debe tener exactamente una";

                    return false;
                }
            }

            HashSet<Vector2Int> visited = new();

            Queue<Vector2Int> queue = new();

            queue.Enqueue(firstWalkable);
            visited.Add(firstWalkable);

            while (queue.Count > 0)
            {
                Vector2Int current = queue.Dequeue();

                foreach (Vector2Int direction in directions)
                {
                    Vector2Int neighbor = current + direction;

                    if (!map.TryGetCell(neighbor.x, neighbor.y, out MapCell neighborCell))
                        continue;

                    if (!MapData.IsWalkable(neighborCell.type))
                        continue;

                    if (visited.Contains(neighbor))
                        continue;

                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }

            if (visited.Count != walkableCount)
            {
                error =
                    $"El mapa tiene celdas transitables desconectadas " +
                    $"Alcanzables: {visited.Count}, totales: {walkableCount}";

                return false;
            }

            return true;
        }
    }
}
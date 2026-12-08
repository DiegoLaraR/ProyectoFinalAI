using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{

    public class MapValidationResult
    {
        private readonly List<string> errors = new();

        private readonly List<RoomInfo> rooms = new();

        private readonly List<Vector2Int> mainPath = new();

        public bool IsValid => errors.Count == 0;

        public IReadOnlyList<string> Errors => errors;

        public void AddError(string message)
        {
            errors.Add(message);
        }

        public void SetRooms(List<RoomInfo> detectedRooms)
        {
            rooms.Clear();
            rooms.AddRange(detectedRooms);
        }

        public void SetMainPath(List<Vector2Int> path)
        {
            mainPath.Clear();

            if (path != null)
                mainPath.AddRange(path);
        }
    }

    public static class MapValidator
    {
        public static MapValidationResult Validate(MapData map, GenerationConfig config, MapData lockReference = null)
        {
            MapValidationResult result = new();

            if (map == null || !map.IsInitialized)
            {
                result.AddError("El mapa no existe o no está inicializado");

                return result;
            }

            if (config == null)
            {
                result.AddError("No se proporciono una configuracion");

                return result;
            }

            if (!config.TryValidate(out string configError))
            {
                result.AddError("Configuracion invalida: " + configError);

                return result;
            }

            if (map.Width != config.width || map.Height != config.height)
            {
                result.AddError("Las dimensiones del mapa no coinciden con la configuración");
            }

            // Habitaciones normales (la sala del tesoro no cuenta en el rango)
            List<RoomInfo> rooms = RoomDetector.Detect(map);

            result.SetRooms(rooms);

            if (rooms.Count < config.minRooms || rooms.Count > config.maxRooms)
            {
                result.AddError(
                    $"Cantidad de habitaciones inválida: {rooms.Count}. Se requieren entre {config.minRooms} y {config.maxRooms}"
                );
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Area < config.minRoomArea)
                {
                    result.AddError($"La habitación {i + 1} tiene {rooms[i].Area} celdas. El minimo es {config.minRoomArea}");
                }
            }

            List<RoomInfo> treasures = RoomDetector.DetectTreasureRooms(map);

            if (config.requireTreasureRoom && treasures.Count == 0)
            {
                result.AddError("No existe una sala del tesoro");
            }

            for (int i = 0; i < treasures.Count; i++)
            {
                if (treasures[i].Area < config.minTreasureArea)
                {
                    result.AddError($"La sala del tesoro {i + 1} tiene {treasures[i].Area} celdas. El minimo es {config.minTreasureArea}");
                }
            }

            // Para comprobar paredes, puertas (una sola en el tesoro) y paredes flotantes
            MapStructure.Validate(map, config, result);

            //comprobar inicio y salida
            bool validStart = map.HasStart && map.IsInside(map.StartPosition.x, map.StartPosition.y) &&
                                map.IsWalkable(map.StartPosition.x, map.StartPosition.y);

            bool validExit = map.HasExit && map.IsInside(map.ExitPosition.x, map.ExitPosition.y) &&
                                map.IsWalkable(map.ExitPosition.x, map.ExitPosition.y);

            if (!map.HasStart)
                result.AddError("No existe una posicion inicial");

            else if (!validStart)
                result.AddError("La posición inicial no es transitable");

            if (!map.HasExit)
                result.AddError("No existe una salida");

            else if (!validExit)
                result.AddError("La salida no es transitable");

            if (validStart && TreasureAnalysis.IsTreasure(map, map.StartPosition))
                result.AddError("El inicio no puede estar dentro de la sala del tesoro");

            if (validExit && TreasureAnalysis.IsTreasure(map, map.ExitPosition))
                result.AddError("La salida no puede estar dentro de la sala del tesoro");

            if (validStart && validExit)
            {
                if (map.StartPosition == map.ExitPosition)
                {
                    result.AddError("El inicio y la salida no pueden coincidir");

                    validStart = false;
                    validExit = false;
                }
            }

            if (validStart)
            {
                HashSet<Vector2Int> reachable = BFSPathfinder.GetReachableCells(map, map.StartPosition);

                if (validExit && !reachable.Contains(map.ExitPosition))
                {
                    result.AddError("No existe un camino entre el inicio y la salida");
                }

                for (int i = 0; i < rooms.Count; i++)
                {
                    bool roomAccessible = true;

                    foreach (Vector2Int cell in rooms[i].Cells)
                    {
                        if (!reachable.Contains(cell))
                        {
                            roomAccessible = false;
                            break;
                        }
                    }

                    if (!roomAccessible)
                    {
                        result.AddError($"La habitación {i + 1} no es completamente accesible desde el inicio");
                    }
                }

                int unreachableCells = 0;

                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        if (!map.IsWalkable(x, y))
                            continue;

                        if (!reachable.Contains(new Vector2Int(x, y)))
                        {
                            unreachableCells++;
                        }
                    }
                }

                if (unreachableCells > 0)
                {
                    result.AddError($"Existen {unreachableCells} celdas transitables inaccesibles desde el inicio");
                }

                if (treasures.Count > 0)
                {
                    ValidateTreasureDistance(map, config, result);
                }

                if (validExit && reachable.Contains(map.ExitPosition))
                {
                    bool pathFound = BFSPathfinder.TryFindPath(map, map.StartPosition, map.ExitPosition, out List<Vector2Int> path);

                    if (pathFound)
                        result.SetMainPath(path);
                }
            }

            if (lockReference != null)
            {
                ValidateLockedCells(
                    map,
                    lockReference,
                    result
                );
            }

            return result;
        }

        private static void ValidateTreasureDistance(MapData map, GenerationConfig config, MapValidationResult result)
        {
            if (!TreasureAnalysis.TryMeasure(map, out int treasureDistance, out int maxDistance) || treasureDistance < 0)
            {
                result.AddError("La sala del tesoro no es alcanzable desde el inicio");
                return;
            }

            if (maxDistance <= 0)
                return;

            float ratio = (float)treasureDistance / maxDistance;

            if (ratio + 0.0001f < config.minTreasureDistanceRatio)
            {
                result.AddError(
                    $"La sala del tesoro esta muy cerca del inicio ({treasureDistance} de {maxDistance} pasos, " +
                    $"{ratio:P0}; minimo {config.minTreasureDistanceRatio:P0})");
            }
        }

        private static void ValidateLockedCells(MapData map, MapData reference, MapValidationResult result)
        {
            if (!reference.IsInitialized)
            {
                result.AddError("El mapa de referencia de bloqueos no está inicializado");

                return;
            }

            if (map.Width != reference.Width || map.Height != reference.Height)
            {
                result.AddError(
                    "El mapa y la referencia de bloqueos tienen dimensiones diferentes."
                );

                return;
            }

            int modifiedLockedCells = 0;

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    MapCell original = reference.GetCell(x, y);

                    if (!original.isLocked)
                        continue;

                    MapCell current = map.GetCell(x, y);

                    if (!current.isLocked || current.type != original.type)
                    {
                        modifiedLockedCells++;
                    }
                }
            }

            if (modifiedLockedCells > 0)
            {
                result.AddError(
                    $"Se modificaron o desbloquearon {modifiedLockedCells} celdas protegidas"
                );
            }
        }
    }
}
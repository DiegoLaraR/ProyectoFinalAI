using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    public sealed class FitnessEvaluator
    {
        // Pesos de la funcion Fitness (suman 1)
        private const double ConnectivityWeight = 0.25;
        private const double RoomCountWeight = 0.25;
        private const double RoomSizeWeight = 0.15;
        private const double CorridorWeight = 0.05;
        private const double ExplorationWeight = 0.10;
        private const double PatternWeight = 0.10;
        private const double TreasureWeight = 0.10;

        public int TargetRoomCount { get; set; }

        private readonly WFCModel model;
        private readonly GenerationConfig config;

        private readonly double targetCorridorRatio;
        private readonly int targetBranchPoints;

        public FitnessEvaluator(WFCModel model, GenerationConfig config, IList<MapData> trainingMaps)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException("Configuracion invalida: " + error);
            }

            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.config = config;

            targetCorridorRatio = CalculateTrainingCorridorRatio(trainingMaps);

            targetBranchPoints = CalculateTrainingBranchTarget(trainingMaps);
        }

        public FitnessBreakdown Evaluate(MapData map, MapData lockReference = null)
        {
            if (map == null || !map.IsInitialized)
            {
                throw new ArgumentException("El mapa no está inicializado");
            }

            FitnessBreakdown result = new();

            // Para comprobar restricciones obligatorias
            ValidateHardConstraints(map, lockReference, result);

            // Detectar habitaciones normales
            List<RoomInfo> rooms = RoomDetector.Detect(map);

            result.SetRooms(rooms);

            // obtener celdas transitables y corredores.
            CountMapTerrain(map, result);

            // Calcular accesibilidad.
            CalculateConnectivity(map, result);

            // Evaluar habitaciones
            result.RoomCountScore = CalculateRoomCountScore(result.RoomCount);

            result.RoomSizeScore = CalculateRoomSizeScore(rooms, result);

            // evaluar pasillos
            result.CorridorScore = CalculateCorridorScore(result);

            result.ExplorationScore = CalculateExplorationScore(map, result);

            // comparar patrones con WFC
            result.PatternConsistencyScore = CalculatePatternConsistency(map, result);

            // que tan lejos queda el tesoro del inicio
            result.TreasureScore = CalculateTreasureScore(map, result);

            // calcular puntuacion total
            result.TotalScore =
                ConnectivityWeight * result.ConnectivityScore +
                RoomCountWeight * result.RoomCountScore +
                RoomSizeWeight * result.RoomSizeScore +
                CorridorWeight * result.CorridorScore +
                ExplorationWeight * result.ExplorationScore +
                PatternWeight * result.PatternConsistencyScore +
                TreasureWeight * result.TreasureScore;

            return result;
        }

        private void ValidateHardConstraints(MapData map, MapData lockReference, FitnessBreakdown result)
        {

            if (map.Width != config.width || map.Height != config.height)
            {
                result.AddHardConstraintError("Las dimensiones del mapa no coinciden");
            }

            if (!map.HasStart || !map.IsWalkable(map.StartPosition.x, map.StartPosition.y))
            {
                result.AddHardConstraintError("El inicio debe existir y ser transitable");
            }

            if (!map.HasExit || !map.IsWalkable(map.ExitPosition.x, map.ExitPosition.y))
            {
                result.AddHardConstraintError("La salida debe existir y ser transitable");
            }

            if (map.HasStart && map.HasExit && map.StartPosition == map.ExitPosition)
            {
                result.AddHardConstraintError("Inicio y salida no pueden coincidir");
            }

            if (map.HasStart && TreasureAnalysis.IsTreasure(map, map.StartPosition))
            {
                result.AddHardConstraintError("El inicio no puede estar en la sala del tesoro");
            }

            if (map.HasExit && TreasureAnalysis.IsTreasure(map, map.ExitPosition))
            {
                result.AddHardConstraintError("La salida no puede estar en la sala del tesoro");
            }

            if (config.constrainBoundary)
            {
                ValidateBoundary(map, result);
            }

            ValidateLockedCells(map, lockReference, result);
        }

        private void ValidateBoundary(MapData map, FitnessBreakdown result)
        {
            for (int x = 0; x < map.Width; x++)
            {
                if (map.GetCell(x, 0).type != config.boundaryType || map.GetCell(x, map.Height - 1).type != config.boundaryType)
                {
                    result.AddHardConstraintError(
                        "Se modifico el perimetro horizontal"
                    );

                    return;
                }
            }

            for (int y = 0; y < map.Height; y++)
            {
                if (map.GetCell(0, y).type != config.boundaryType || map.GetCell(map.Width - 1, y).type != config.boundaryType)
                {
                    result.AddHardConstraintError(
                        "Se modifico el perimetro vertical"
                    );

                    return;
                }
            }
        }

        private void ValidateLockedCells(MapData map, MapData reference, FitnessBreakdown result)
        {
            if (reference == null)
            {
                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        if (map.GetCell(x, y).isLocked)
                        {
                            result.AddHardConstraintError(
                                "Se necesita un mapa de referencia para verificar las celdas bloqueadas"
                            );

                            return;
                        }
                    }
                }

                return;
            }

            if (!reference.IsInitialized || map.Width != reference.Width || map.Height != reference.Height)
            {
                result.AddHardConstraintError(
                    "La referencia de bloqueos tiene dimensiones invalidas"
                );

                return;
            }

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
                        result.AddHardConstraintError(
                            $"Se modifico la celda protegida ({x},{y})"
                        );

                        return;
                    }
                }
            }
        }

        private void CountMapTerrain(MapData map, FitnessBreakdown result)
        {
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    TileType type =
                        map.GetCell(x, y).type;

                    if (MapData.IsWalkable(type))
                    {
                        result.TotalWalkableCells++;
                    }

                    if (type == TileType.RoomFloor)
                    {
                        result.TotalRoomFloorCells++;
                    }

                    if (type == TileType.CorridorFloor)
                    {
                        result.CorridorCells++;
                    }
                }
            }

            if (result.TotalWalkableCells > 0)
            {
                result.ActualCorridorRatio = (double)result.CorridorCells / result.TotalWalkableCells;
            }

            result.TargetCorridorRatio = targetCorridorRatio;
        }

        private void CalculateConnectivity(MapData map, FitnessBreakdown result)
        {
            if (!map.HasStart || !map.IsWalkable(map.StartPosition.x, map.StartPosition.y))
            {
                result.ConnectivityScore = 0;
                return;
            }

            HashSet<Vector2Int> reachable = BFSPathfinder.GetReachableCells(map, map.StartPosition);

            result.ReachableWalkableCells = reachable.Count;

            int accessibleRoomCells = 0;

            foreach (Vector2Int position in reachable)
            {
                if (map.GetCell(
                    position.x,
                    position.y).type == TileType.RoomFloor)
                {
                    accessibleRoomCells++;
                }
            }

            result.ReachableRoomFloorCells = accessibleRoomCells;

            double walkableRatio = result.TotalWalkableCells == 0 ? 0 : (double)result.ReachableWalkableCells / result.TotalWalkableCells;

            double roomRatio = result.TotalRoomFloorCells == 0 ? 0 : (double)result.ReachableRoomFloorCells / result.TotalRoomFloorCells;

            result.ConnectivityScore = 0.70 * walkableRatio + 0.30 * roomRatio;

            foreach (RoomInfo room in result.Rooms)
            {
                bool accessible = true;

                foreach (Vector2Int cell in room.Cells)
                {
                    if (!reachable.Contains(cell))
                    {
                        accessible = false;
                        break;
                    }
                }

                if (accessible)
                {
                    result.AccessibleRooms++;
                }
            }
        }

        private double CalculateRoomCountScore(int roomCount)
        {
            int target = Math.Max(config.minRooms,
                Math.Min(config.maxRooms, TargetRoomCount));

            return 1.0 - (double)Math.Abs(roomCount - target) /
                Math.Max(roomCount, target);
        }

        private double CalculateRoomSizeScore(
            List<RoomInfo> rooms,
            FitnessBreakdown result)
        {
            if (rooms.Count == 0)
                return 0;

            double accumulatedScore = 0;

            foreach (RoomInfo room in rooms)
            {
                double score = Math.Min(1.0, (double)room.Area / config.minRoomArea);

                accumulatedScore += score;

                if (room.Area < config.minRoomArea)
                {
                    result.SmallRoomCount++;
                }
            }

            return accumulatedScore / rooms.Count;
        }


        private double CalculateCorridorScore(FitnessBreakdown result)
        {
            double difference = Math.Abs(result.ActualCorridorRatio - targetCorridorRatio);

            double scale = Math.Max(targetCorridorRatio, 0.01);

            return Math.Exp(-difference / scale);
        }

        // 1 cuando el tesoro es lo mas lejano al inicio, 0 si no existe o no es alcanzable
        private double CalculateTreasureScore(MapData map, FitnessBreakdown result)
        {
            List<RoomInfo> treasures = RoomDetector.DetectTreasureRooms(map);

            result.TreasureRoomCount = treasures.Count;

            if (treasures.Count == 0)
                return config.requireTreasureRoom ? 0 : 1;

            if (!TreasureAnalysis.TryMeasure(map, out int treasureDistance, out int maxDistance) ||
                treasureDistance < 0 || maxDistance <= 0)
            {
                return 0;
            }

            result.TreasureDistance = treasureDistance;
            result.MaxDistanceFromStart = maxDistance;

            return Math.Min(1.0, (double)treasureDistance / maxDistance);
        }

        private double CalculateTrainingCorridorRatio(
            IList<MapData> trainingMaps)
        {
            if (trainingMaps == null ||
                trainingMaps.Count == 0)
            {
                return 0.10;
            }

            long totalWalkable = 0;
            long totalCorridors = 0;

            foreach (MapData map in trainingMaps)
            {
                if (map == null || !map.IsInitialized)
                    continue;

                for (int y = 0; y < map.Height; y++)
                {
                    for (int x = 0; x < map.Width; x++)
                    {
                        TileType type =
                            map.GetCell(x, y).type;

                        if (MapData.IsWalkable(type))
                        {
                            totalWalkable++;
                        }

                        if (type == TileType.CorridorFloor)
                        {
                            totalCorridors++;
                        }
                    }
                }
            }

            if (totalWalkable == 0)
                return 0.10;

            return (double)totalCorridors / totalWalkable;
        }

        private double CalculatePatternConsistency(MapData map, FitnessBreakdown result)
        {
            int size = Pattern.Size;

            if (map.Width < size || map.Height < size)
                return 0;

            for (int y = 0;
                 y <= map.Height - size;
                 y++)
            {
                for (int x = 0;
                     x <= map.Width - size;
                     x++)
                {
                    result.TotalPatternWindows++;

                    if (!Pattern.TryCreate(
                        map,
                        x,
                        y,
                        out Pattern pattern))
                    {
                        continue;
                    }

                    if (model.ContainsPattern(pattern))
                    {
                        result.MatchingPatternWindows++;
                    }
                }
            }

            if (result.TotalPatternWindows == 0)
                return 0;

            return (double)result.MatchingPatternWindows / result.TotalPatternWindows;
        }

        private double CalculateExplorationScore(MapData map, FitnessBreakdown result)
        {
            int branchPoints = CountBranchPoints(map);

            result.BranchPointCount = branchPoints;

            double difference = Math.Abs(branchPoints - targetBranchPoints);

            double scale = Math.Max(1, targetBranchPoints);

            return Math.Exp(-difference / scale);
        }

        private int CountBranchPoints(MapData map)
        {
            Vector2Int[] directions =
            {
                Vector2Int.up,
                Vector2Int.down,
                Vector2Int.left,
                Vector2Int.right
            };

            int branches = 0;

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    TileType type = map.GetCell(x, y).type;

                    if (type != TileType.CorridorFloor &&
                        type != TileType.Door)
                        continue;

                    int neighbors = 0;

                    foreach (Vector2Int direction in directions)
                    {
                        Vector2Int neighbor =
                            new Vector2Int(x, y) + direction;

                        if (map.IsWalkable(neighbor.x, neighbor.y))
                            neighbors++;
                    }

                    if (neighbors >= 3)
                        branches++;
                }
            }

            return branches;
        }

        private int CalculateTrainingBranchTarget(IList<MapData> trainingMaps)
        {
            if (trainingMaps == null || trainingMaps.Count == 0)
                return 1;

            int totalBranches = 0;
            int validMaps = 0;

            foreach (MapData map in trainingMaps)
            {
                if (map == null || !map.IsInitialized)
                    continue;

                totalBranches += CountBranchPoints(map);
                validMaps++;
            }

            if (validMaps == 0)
                return 1;

            return Math.Max(1, (int)Math.Round((double)totalBranches / validMaps));
        }
    }
}
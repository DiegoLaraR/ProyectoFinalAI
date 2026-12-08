using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueForge
{
    public sealed class WFCGenerationResult
    {
        public bool Succeeded { get; }

        public MapData Map { get; }

        public MapData LastCandidateMap { get; }

        public int Attempts { get; }

        public string Error { get; }

        public MapValidationResult Validation { get; }

        public WFCGenerationResult(bool succeeded, MapData map, int attempts, string error, MapValidationResult validation = null, MapData lastCandidateMap = null)
        {
            Succeeded = succeeded;
            Map = map;
            Attempts = attempts;
            Error = error;
            Validation = validation;

            LastCandidateMap = lastCandidateMap ?? map;
        }
    }


    public sealed class WFCGenerator
    {
        private readonly WFCModel model;
        private readonly GenerationConfig config;
        private readonly System.Random random;

        public WFCGenerator(
            WFCModel model,
            GenerationConfig config)
        {
            if (config == null)
                throw new ArgumentNullException(nameof(config));

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException(
                    "Configuracion invalida: " + error
                );
            }

            this.model = model ?? throw new ArgumentNullException(nameof(model));
            this.config = config;

            random = new System.Random(config.randomSeed);
        }

        // Indica si en la ultima generacion los bloqueos se aplicaron despues de WFC
        public bool UsedSoftLocks { get; private set; }

        public WFCGenerationResult Generate(MapData lockReference = null)
        {
            UsedSoftLocks = false;

            if (lockReference != null)
            {
                if (!lockReference.IsInitialized)
                {
                    return Failure("El mapa de referencia no está inicializado", 0);
                }

                if (lockReference.Width != config.width || lockReference.Height != config.height)
                {
                    return Failure("Las dimensiones del mapa de referencia no coinciden con la configuración", 0);
                }
            }

            string lastError = "No se consiguio completar la generacion";

            // Mejor candidato completo (el que tenga menos errores de validacion)
            MapValidationResult bestValidation = null;
            MapData bestCandidateMap = null;
            int bestErrorCount = int.MaxValue;

            // Con celdas bloqueadas, WFC primero intenta respetarlas como restriccion.
            // Si las celdas bloqueadas forman combinaciones 3x3 que no existen en los mapas
            // de entrenamiento (por ejemplo, creadas por la reparacion o pintadas a mano),
            // WFC solo restringe el perimetro y las celdas bloqueadas se estampan al final.
            // MapRepair las conserva igual, por lo que el usuario no pierde sus bloqueos.
            bool enforceLocks = lockReference != null;
            int softLockSwitchAttempt = Math.Max(1, (config.maxWfcAttempts + 1) / 2);

            for (int attempt = 1; attempt <= config.maxWfcAttempts; attempt++)
            {
                if (enforceLocks && attempt > softLockSwitchAttempt)
                {
                    enforceLocks = false;
                    UsedSoftLocks = true;
                }

                WfcGrid grid = new(model, config.width, config.height);

                if (!ApplyInitialConstraints(grid, enforceLocks ? lockReference : null, out string constraintError))
                {
                    if (enforceLocks)
                    {
                        enforceLocks = false;
                        UsedSoftLocks = true;
                        lastError = constraintError;
                        attempt--;
                        continue;
                    }

                    return Failure(constraintError, attempt);
                }

                PatternPropagator propagator = new(model, grid);

                if (!propagator.PropagateAll())
                {
                    if (enforceLocks)
                    {
                        enforceLocks = false;
                        UsedSoftLocks = true;
                        lastError = "Las celdas bloqueadas no son compatibles con la biblioteca de patrones";
                        attempt--;
                        continue;
                    }

                    return Failure("Las restricciones iniciales son incompatibles con la biblioteca de patrones", attempt);
                }

                if (!SolveGrid(grid, propagator, out string solveError))
                {
                    lastError = solveError;
                    continue;
                }

                if (!TryReconstructMap(grid, lockReference, out MapData generatedMap, out string reconstructionError))
                {
                    lastError = reconstructionError;
                    continue;
                }

                if (!TryPlaceStartAndExit(generatedMap, out string positionError))
                {
                    lastError = positionError;

                    if (bestCandidateMap == null)
                        bestCandidateMap = generatedMap;

                    continue;
                }

                MapValidationResult validation = MapValidator.Validate(generatedMap, config, lockReference);

                if (validation.IsValid)
                {
                    return new WFCGenerationResult(
                        true,
                        generatedMap,
                        attempt,
                        string.Empty,
                        validation,
                        generatedMap
                    );
                }

                lastError = "WFC completo la generacion, pero el mapa no supero la validacion";

                if (validation.Errors.Count < bestErrorCount)
                {
                    bestErrorCount = validation.Errors.Count;
                    bestValidation = validation;
                    bestCandidateMap = generatedMap;
                }
            }

            return new WFCGenerationResult(false, null, config.maxWfcAttempts, "Se agotaron los intentos. " + lastError, bestValidation, bestCandidateMap);
        }

        private bool ApplyInitialConstraints(WfcGrid grid, MapData lockReference, out string error)
        {
            error = string.Empty;

            for (int y = 0; y < config.height; y++)
            {
                for (int x = 0; x < config.width; x++)
                {
                    bool constrained = false;
                    TileType requiredType = TileType.Wall;

                    bool isBoundary =
                        x == 0 ||
                        y == 0 ||
                        x == config.width - 1 ||
                        y == config.height - 1;

                    if (config.constrainBoundary && isBoundary)
                    {
                        constrained = true;
                        requiredType = config.boundaryType;
                    }

                    if (lockReference != null)
                    {
                        MapCell referenceCell =
                            lockReference.GetCell(x, y);

                        if (referenceCell.isLocked)
                        {
                            if (constrained &&
                                requiredType != referenceCell.type)
                            {
                                error = $"La celda bloqueada ({x},{y}) contradice el tipo del perimetro";
                                return false;
                            }

                            constrained = true;
                            requiredType = referenceCell.type;
                        }
                    }

                    if (!constrained)
                        continue;

                    if (!ConstrainOutputCell(grid, x, y, requiredType))
                    {
                        error = $"Ningun patron aprendido admite {requiredType} en la celda ({x},{y})";
                        return false;
                    }
                }
            }

            return true;
        }

        private bool ConstrainOutputCell(WfcGrid grid, int outputX, int outputY, TileType requiredType)
        {
            int minPatternX = Math.Max(0, outputX - Pattern.Size + 1);

            int maxPatternX = Math.Min(outputX, grid.Width - 1);

            int minPatternY = Math.Max(0, outputY - Pattern.Size + 1);

            int maxPatternY = Math.Min(outputY, grid.Height - 1);

            for (int py = minPatternY; py <= maxPatternY; py++)
            {
                for (int px = minPatternX; px <= maxPatternX; px++)
                {
                    int cellIndex = grid.GetCellIndex(px, py);

                    int localX = outputX - px;
                    int localY = outputY - py;

                    for (int p = 0; p < model.PatternCount; p++)
                    {
                        if (!grid.IsPossible(cellIndex, p))
                            continue;

                        Pattern pattern = model.GetPattern(p);

                        if (pattern.GetCell(localX, localY) != requiredType)
                        {
                            grid.RemovePattern(cellIndex, p);

                            if (grid.HasContradiction)
                                return false;
                        }
                    }
                }
            }

            return true;
        }

        private bool SolveGrid(WfcGrid grid, PatternPropagator propagator, out string error)
        {
            error = string.Empty;

            while (!grid.HasContradiction)
            {
                if (!TrySelectLowestEntropyCell(grid, out int selectedCell))
                {
                    error = "Contradiccion: una posicion se quedo sin patrones posibles";
                    return false;
                }

                if (selectedCell == -1)
                    return true;

                int selectedPattern = SelectPatternWeighted(grid, selectedCell);

                grid.KeepOnlyPattern(selectedCell, selectedPattern);

                if (grid.HasContradiction)
                {
                    error = "Contradiccion al colapsar una posicion";
                    return false;
                }

                if (!propagator.PropagateFrom(selectedCell))
                {
                    error = "Contradiccion durante la propagacion";
                    return false;
                }
            }

            error = "Contradiccion en la grilla WFC";
            return false;
        }


        private bool TrySelectLowestEntropyCell(WfcGrid grid, out int selectedCell)
        {
            selectedCell = -1;

            double lowestEntropy = double.PositiveInfinity;

            const double epsilon = 0.000000001;
            int tieCount = 0;

            for (int cell = 0; cell < grid.CellCount; cell++)
            {
                int count = grid.GetPossibleCount(cell);

                if (count == 0)
                    return false;

                if (count == 1)
                    continue;

                double entropy = grid.GetEntropy(cell);

                if (entropy < lowestEntropy - epsilon)
                {
                    lowestEntropy = entropy;

                    selectedCell = cell;

                    tieCount = 1;
                }
                else if (Math.Abs(entropy - lowestEntropy) <= epsilon)
                {
                    tieCount++;

                    if (random.Next(tieCount) == 0)
                        selectedCell = cell;
                }
            }

            return true;
        }

        private int SelectPatternWeighted(WfcGrid grid, int cellIndex)
        {
            double totalWeight = grid.GetPossibleWeightSum(cellIndex);

            if (totalWeight <= 0)
            {
                throw new InvalidOperationException(
                    "La posicion no tiene patrones seleccionables"
                );
            }

            double target =
                random.NextDouble() * totalWeight;

            double accumulatedWeight = 0;

            int lastPossiblePattern = -1;

            for (int p = 0; p < model.PatternCount; p++)
            {
                if (!grid.IsPossible(cellIndex, p))
                    continue;

                accumulatedWeight += model.GetFrequency(p);

                lastPossiblePattern = p;

                if (target < accumulatedWeight)
                    return p;
            }

            return lastPossiblePattern;
        }

        private bool TryReconstructMap(WfcGrid grid, MapData lockReference, out MapData generatedMap, out string error)
        {
            generatedMap = null;
            error = string.Empty;

            MapData output = new(config.width, config.height);

            bool[] assigned = new bool[config.width * config.height];

            for (int py = 0; py < grid.Height; py++)
            {
                for (int px = 0; px < grid.Width; px++)
                {
                    int patternPosition = grid.GetCellIndex(px, py);

                    if (!grid.TryGetCollapsedPattern(patternPosition, out int patternIndex))
                    {
                        error = $"La posicion ({px},{py}) no quedo colapsada";
                        return false;
                    }

                    Pattern pattern = model.GetPattern(patternIndex);

                    for (int dy = 0; dy < Pattern.Size; dy++)
                    {
                        for (int dx = 0; dx < Pattern.Size; dx++)
                        {
                            int outputX = px + dx;
                            int outputY = py + dy;

                            if (outputX >= output.Width || outputY >= output.Height)
                                continue;

                            int outputIndex = outputY * output.Width + outputX;

                            TileType type = pattern.GetCell(dx, dy);

                            if (assigned[outputIndex])
                            {
                                if (output.GetCell(outputX, outputY).type != type)
                                {
                                    error = $"Patrones solapados incompatibles en ({outputX},{outputY})";
                                    return false;
                                }

                                continue;
                            }

                            if (!output.TrySetCellType(outputX, outputY, type))
                            {
                                error = $"No se pudo asignar el terreno en ({outputX},{outputY})";
                                return false;
                            }

                            assigned[outputIndex] = true;
                        }
                    }
                }
            }

            for (int i = 0; i < assigned.Length; i++)
            {
                if (!assigned[i])
                {
                    error =
                        $"La celda {i} no recibió ningún patrón.";

                    return false;
                }
            }

            if (lockReference != null)
            {
                for (int y = 0; y < output.Height; y++)
                {
                    for (int x = 0; x < output.Width; x++)
                    {
                        MapCell reference =
                            lockReference.GetCell(x, y);

                        if (!reference.isLocked)
                            continue;

                        // Si WFC no la pudo respetar como restriccion, se estampa directamente
                        if (output.GetCell(x, y).type != reference.type)
                            output.TrySetCellType(x, y, reference.type);

                        output.TrySetLocked(x, y, true);
                    }
                }
            }

            generatedMap = output;

            return true;
        }

        private bool TryPlaceStartAndExit(MapData map, out string error)
        {
            error = string.Empty;

            List<Vector2Int> walkableCells = new();

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map.IsWalkable(x, y))
                    {
                        walkableCells.Add(
                            new Vector2Int(x, y)
                        );
                    }
                }
            }

            if (walkableCells.Count < 2)
            {
                error = "El mapa no tiene suficientes celdas transitables para inicio y salida";
                return false;
            }

            Vector2Int start = walkableCells[random.Next(walkableCells.Count)];

            if (!BFSPathfinder.TryFindFarthestReachableCell(map, start, out Vector2Int exit))
            {
                error = "No se encontro una salida alcanzable desde el inicio";
                return false;
            }

            if (!map.SetStartPosition(start) || !map.SetExitPosition(exit))
            {
                error = "No se pudieron asignar el inicio y la salida";
                return false;
            }

            return true;
        }

        private WFCGenerationResult Failure(string error, int attempts)
        {
            return new WFCGenerationResult(
                false,
                null,
                attempts,
                error
            );
        }
    }
}
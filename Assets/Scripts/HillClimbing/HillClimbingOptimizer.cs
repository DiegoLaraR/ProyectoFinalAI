using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace RogueForge
{
    public sealed class HillClimbingResult
    {
        public MapData BestMap { get; }

        public FitnessBreakdown BestFitness { get; }

        public MapValidationResult FinalValidation { get; }

        public int IterationsExecuted { get; }

        public int GeneratedCandidates { get; }

        public int AcceptedMoves { get; }

        public int RestartsPerformed { get; }

        public int RejectedCandidates { get; }

        public int TargetRoomCount { get; }

        public bool Succeeded => BestMap != null && FinalValidation != null && FinalValidation.IsValid;

        public string Error { get; }

        public IReadOnlyList<double> FitnessHistory { get; }

        public IReadOnlyDictionary<NeighborOperation, int> AcceptedOperations { get; }

        public HillClimbingResult(
            MapData bestMap,
            FitnessBreakdown bestFitness,
            MapValidationResult finalValidation,
            int iterationsExecuted,
            int generatedCandidates,
            int acceptedMoves,
            int restartsPerformed,
            int rejectedCandidates,
            int targetRoomCount,
            string error,
            List<double> fitnessHistory,
            Dictionary<NeighborOperation, int> acceptedOperations)
        {
            BestMap = bestMap?.Clone();

            BestFitness = bestFitness;

            FinalValidation = finalValidation;

            IterationsExecuted = iterationsExecuted;

            GeneratedCandidates = generatedCandidates;

            AcceptedMoves = acceptedMoves;

            RestartsPerformed = restartsPerformed;

            RejectedCandidates = rejectedCandidates;

            TargetRoomCount = targetRoomCount;

            Error = error;

            FitnessHistory = new List<double>(fitnessHistory).AsReadOnly();

            AcceptedOperations = new ReadOnlyDictionary<NeighborOperation, int>(new Dictionary<NeighborOperation, int>(acceptedOperations));
        }
    }

    public sealed class HillClimbingOptimizer
    {
        private readonly FitnessEvaluator fitnessEvaluator;
        private readonly NeighborGenerator neighborGenerator;

        private readonly GenerationConfig generationConfig;
        private readonly HillClimbingConfig optimizationConfig;

        private readonly System.Random random;

        private sealed class EvaluatedNeighbor
        {
            public NeighborCandidate Candidate;
            public FitnessBreakdown Fitness;
        }

        public HillClimbingOptimizer(WFCModel model, GenerationConfig generationConfig, IList<MapData> trainingMaps, HillClimbingConfig optimizationConfig)
        {
            this.generationConfig = generationConfig ??
                throw new ArgumentNullException(nameof(generationConfig));

            this.optimizationConfig = optimizationConfig ??
                throw new ArgumentNullException(nameof(optimizationConfig));

            if (!optimizationConfig.TryValidate(out string error))
            {
                throw new ArgumentException(
                    "Configuracion de Hill Climbing invalida: " + error);
            }

            fitnessEvaluator = new FitnessEvaluator(model, generationConfig, trainingMaps);

            neighborGenerator = new NeighborGenerator(generationConfig);

            random = new System.Random(optimizationConfig.randomSeed);
        }

        public HillClimbingResult Optimize(MapData initialMap, MapData lockReference = null)
        {
            if (initialMap == null || !initialMap.IsInitialized)
                throw new ArgumentException(
                    "El mapa inicial no está inicializado");

            if (initialMap.Width != generationConfig.width || initialMap.Height != generationConfig.height)
            {
                throw new ArgumentException(
                    "El mapa inicial no coincide con la configuracion");
            }

            MapData lockSnapshot = lockReference?.Clone();

            int targetRooms = random.Next(generationConfig.minRooms, generationConfig.maxRooms + 1);

            fitnessEvaluator.TargetRoomCount = targetRooms;

            MapData bestMap = null;
            FitnessBreakdown bestFitness = null;

            List<double> history = new();

            Dictionary<NeighborOperation, int> operations = new();

            int iterations = 0;
            int generated = 0;
            int accepted = 0;
            int restarts = 0;
            int rejected = 0;

            for (int run = 0; run <= optimizationConfig.maxRestarts && iterations < optimizationConfig.maxIterations; run++)
            {
                MapData currentMap = MapRepair.Repair(
                    initialMap,
                    generationConfig,
                    lockSnapshot,
                    random,
                    targetRooms);

                if (currentMap == null || !IsValid(currentMap, lockSnapshot))
                {
                    rejected++;
                    continue;
                }

                if (run > 0)
                    restarts++;

                FitnessBreakdown currentFitness = fitnessEvaluator.Evaluate(currentMap, lockSnapshot);

                if (bestFitness == null || currentFitness.TotalScore > bestFitness.TotalScore)
                {
                    bestMap = currentMap.Clone();
                    bestFitness = currentFitness;
                }

                history.Add(bestFitness.TotalScore);

                int roomCount = currentFitness.RoomCount;
                int stagnation = 0;

                while (iterations < optimizationConfig.maxIterations && stagnation < optimizationConfig.stagnationLimit)
                {
                    iterations++;

                    List<NeighborCandidate> neighbors =
                        neighborGenerator.GenerateNeighbors(
                            currentMap,
                            lockSnapshot,
                            random,
                            optimizationConfig.maxNeighborsPerIteration);

                    List<EvaluatedNeighbor> improving = new();

                    foreach (NeighborCandidate candidate in neighbors)
                    {
                        generated++;

                        FitnessBreakdown fitness = fitnessEvaluator.Evaluate(candidate.Map, lockSnapshot);

                        if (!fitness.HardConstraintsSatisfied || fitness.RoomCount != roomCount)
                        {
                            rejected++;
                            continue;
                        }

                        if (fitness.TotalScore <= currentFitness.TotalScore + optimizationConfig.improvementThreshold)
                        {
                            continue;
                        }

                        improving.Add(new EvaluatedNeighbor
                        {
                            Candidate = candidate,
                            Fitness = fitness
                        });
                    }

                    EvaluatedNeighbor selected = null;

                    while (selected == null && improving.Count > 0)
                    {
                        int index = random.Next(improving.Count);

                        if (IsValid(improving[index].Candidate.Map,
                                lockSnapshot))
                        {
                            selected = improving[index];
                        }
                        else
                        {
                            improving.RemoveAt(index);
                            rejected++;
                        }
                    }

                    if (selected == null)
                    {
                        stagnation++;
                    }
                    else
                    {
                        currentMap = selected.Candidate.Map;
                        currentFitness = selected.Fitness;
                        stagnation = 0;
                        accepted++;

                        NeighborOperation operation = selected.Candidate.Operation;

                        operations.TryGetValue(operation, out int times);
                        operations[operation] = times + 1;

                        if (currentFitness.TotalScore > bestFitness.TotalScore)
                        {
                            bestMap = currentMap.Clone();
                            bestFitness = currentFitness;
                        }
                    }

                    history.Add(bestFitness.TotalScore);
                }
            }

            bool found = bestMap != null;

            if (!found)
            {
                bestMap = initialMap.Clone();
                bestFitness = fitnessEvaluator.Evaluate(bestMap, lockSnapshot);
            }

            MapValidationResult validation = MapValidator.Validate(bestMap, generationConfig, lockSnapshot);

            string finalError = string.Empty;

            if (!validation.IsValid)
            {
                finalError = "No fue posible cumplir las restricciones. Revisar el rango de habitaciones, el área mínima, el tamaño y los bloqueos " + string.Join(" ", validation.Errors);
            }

            return new HillClimbingResult(
                bestMap,
                bestFitness,
                validation,
                iterations,
                generated,
                accepted,
                restarts,
                rejected,
                targetRooms,
                finalError,
                history,
                operations);
        }

        private bool IsValid(MapData map, MapData lockReference)
        {
            return MapValidator.Validate(
                map, generationConfig, lockReference).IsValid;
        }
    }
}
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace RogueForge
{
    public class DungeonGenerationResult
    {
        public WFCGenerationResult WfcResult { get; }
        public HillClimbingResult OptimizationResult { get; }

        public MapData InitialCandidate { get; }
        public MapData FinalMap { get; }

        public bool HasInitialCandidate => InitialCandidate != null;

        public bool WfcSucceeded => WfcResult != null && WfcResult.Succeeded;

        public bool Succeeded => OptimizationResult != null && OptimizationResult.Succeeded;

        public string Error { get; }

        public DungeonGenerationResult(WFCGenerationResult wfcResult, HillClimbingResult optimizationResult, MapData initialCandidate, string error)
        {
            WfcResult = wfcResult;
            OptimizationResult = optimizationResult;

            InitialCandidate = initialCandidate;
            FinalMap = optimizationResult?.BestMap;

            Error = error;
        }
    }

    public class DungeonGenerationPipeline
    {
        private readonly WFCModel model;
        private readonly GenerationConfig generationConfig;
        private readonly IList<MapData> trainingMaps;
        private readonly HillClimbingConfig optimizationConfig;

        private WFCGenerator wfcGenerator;
        private HillClimbingOptimizer optimizer;

        private string configSnapshot;

        public long LastWfcMilliseconds { get; private set; }

        public long LastOptimizationMilliseconds { get; private set; }

        public long LastTotalMilliseconds { get; private set; }

        public DungeonGenerationPipeline(WFCModel model, GenerationConfig generationConfig, IList<MapData> trainingMaps, HillClimbingConfig optimizationConfig)
        {
            this.model = model ?? throw new ArgumentNullException(nameof(model));

            this.generationConfig = generationConfig ?? throw new ArgumentNullException(nameof(generationConfig));

            if (trainingMaps == null || trainingMaps.Count == 0)
                throw new ArgumentException("Se necesitan mapas de entrenamiento");

            this.trainingMaps = trainingMaps;

            this.optimizationConfig = optimizationConfig ?? throw new ArgumentNullException(nameof(optimizationConfig));

            RebuildIfConfigChanged();
        }

        private void RebuildIfConfigChanged()
        {
            string snapshot =
                UnityEngine.JsonUtility.ToJson(generationConfig) +
                UnityEngine.JsonUtility.ToJson(optimizationConfig);

            if (snapshot == configSnapshot)
                return;

            wfcGenerator = new WFCGenerator(model, generationConfig);

            optimizer = new HillClimbingOptimizer(model, generationConfig, trainingMaps, optimizationConfig);

            configSnapshot = snapshot;
        }

        public DungeonGenerationResult GenerateAndOptimize(MapData lockReference = null)
        {
            Stopwatch totalWatch = Stopwatch.StartNew();
            Stopwatch stageWatch = Stopwatch.StartNew();

            LastWfcMilliseconds = 0;
            LastOptimizationMilliseconds = 0;
            LastTotalMilliseconds = 0;

            try
            {
                RebuildIfConfigChanged();
            }
            catch (ArgumentException exception)
            {
                return new DungeonGenerationResult(null, null, null, exception.Message);
            }

            if (lockReference != null && (lockReference.Width != generationConfig.width || lockReference.Height != generationConfig.height))
            {
                if (HasLockedCells(lockReference))
                {
                    return new DungeonGenerationResult(null, null, null, "Desbloquea las celdas antes de cambiar el tamaño del mapa");
                }

                lockReference = null;
            }

            WFCGenerationResult wfcResult = wfcGenerator.Generate(lockReference);

            stageWatch.Stop();
            LastWfcMilliseconds = stageWatch.ElapsedMilliseconds;

            MapData initialCandidate = wfcResult.Map ?? wfcResult.LastCandidateMap;

            if (initialCandidate == null)
            {
                totalWatch.Stop();
                LastTotalMilliseconds = totalWatch.ElapsedMilliseconds;

                string error = string.IsNullOrWhiteSpace(wfcResult.Error) ? "WFC no pudo construir un candidato" : wfcResult.Error;

                return new DungeonGenerationResult(wfcResult, null, null, error);
            }

            stageWatch.Restart();

            HillClimbingResult optimizationResult = optimizer.Optimize(initialCandidate, lockReference);

            stageWatch.Stop();
            LastOptimizationMilliseconds = stageWatch.ElapsedMilliseconds;

            totalWatch.Stop();
            LastTotalMilliseconds = totalWatch.ElapsedMilliseconds;

            UnityEngine.Debug.Log($"[PERF] WFC: {LastWfcMilliseconds} ms " + $"(intentos: {wfcResult.Attempts}) | " + $"Optimización: {LastOptimizationMilliseconds} ms");

            string optimizationError = optimizationResult.Error;

            if (!optimizationResult.Succeeded && string.IsNullOrWhiteSpace(optimizationError))
            {
                optimizationError = "La mejor solucion encontrada no supero la validación final";
            }

            return new DungeonGenerationResult(wfcResult, optimizationResult, initialCandidate.Clone(), optimizationError);
        }

        private static bool HasLockedCells(MapData map)
        {
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (map.GetCell(x, y).isLocked)
                        return true;
                }
            }

            return false;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace RogueForge
{
    //Para que se ejecute antes que todos los demas scripts
    [DefaultExecutionOrder(-100)]
    public class DungeonGenerationManager : MonoBehaviour
    {
        [SerializeField] private TextAsset[] trainingMapAssets = new TextAsset[4];

        private int trainingMapWidth = 40;

        private int trainingMapHeight = 40;

        private bool trainingConstrainBoundary = true;

        private TileType trainingBoundaryType = TileType.Void;


        [Header("Configuracin de la generacion")]

        [SerializeField]
        private GenerationConfig generationConfig = new()
        {
            width = 40,
            height = 40,

            minRooms = 6,
            maxRooms = 8,
            minRoomArea = 9,

            maxWfcAttempts = 20,
            randomSeed = 1234,

            constrainBoundary = true,
            boundaryType = TileType.Void
        };

        [Header("Configuración Hill Climbing")]

        [SerializeField]
        private HillClimbingConfig optimizationConfig = new()
        {
            maxIterations = 200,
            maxNeighborsPerIteration = 6,
            improvementThreshold = 0.0001f,

            // Limite para evitar que se quede en un optimo local
            stagnationLimit = 15,

            maxRestarts = 3,

            randomSeed = 5678
        };

        [SerializeField] private MixedInitiativeEditorController editorController;

        [SerializeField] private TMP_Text statusText;

        private bool generateOnStart = true;

        //Para poder imprimir los logs en la consola
        [SerializeField] private bool logDetailedResults = true;

        private readonly List<MapData> loadedTrainingMaps = new();

        private WFCModel wfcModel;

        private DungeonGenerationPipeline pipeline;

        private MixedInitiativeSession session;

        private DungeonGenerationResult lastResult;

        public bool IsReady { get; private set; }

        public GenerationConfig GenerationConfig => generationConfig;

        public HillClimbingConfig OptimizationConfig => optimizationConfig;

        public float ImportTimeSeconds { get; private set; }

        public float ModelBuildTimeSeconds { get; private set; }

        public float PipelineSetupTimeSeconds { get; private set; }

        public float GenerationTimeSeconds { get; private set; }

        public float TotalInitializationTimeSeconds { get; private set; }


        private IEnumerator Start()
        {
            if (!generateOnStart)
                yield break;

            SetStatus("Preparando RogueForge");

            yield return null;

            InitializeProject();
        }


        public bool InitializeProject()
        {
            if (IsReady)
            {
                return true;
            }

            Stopwatch totalTimer = Stopwatch.StartNew();

            try
            {
                IsReady = false;

                ResetMetrics();

                SetStatus("Validando configuracion");

                if (!ValidateReferences())
                    return false;

                if (!ValidateConfigurations())
                    return false;


                SetStatus("Importando mapas de entrenamiento");

                Stopwatch stageTimer = Stopwatch.StartNew();

                if (!LoadTrainingMaps())
                    return false;

                stageTimer.Stop();

                ImportTimeSeconds =
                    (float)stageTimer.Elapsed.TotalSeconds;

                LogStageTime("Importacion y validacion", ImportTimeSeconds);


                SetStatus("Aprendiendo patrones WFC");

                stageTimer.Restart();

                if (!BuildWFCModel())
                    return false;

                stageTimer.Stop();

                ModelBuildTimeSeconds =
                    (float)stageTimer.Elapsed.TotalSeconds;

                LogStageTime("Construcción del modelo WFC", ModelBuildTimeSeconds);


                SetStatus("Preparando algoritmos de generación");

                stageTimer.Restart();

                BuildPipeline();

                stageTimer.Stop();

                PipelineSetupTimeSeconds =
                    (float)stageTimer.Elapsed.TotalSeconds;

                LogStageTime("Preparación del pipeline", PipelineSetupTimeSeconds);

                SetStatus("Generando y optimizando mazmorra");

                stageTimer.Restart();

                lastResult = pipeline.GenerateAndOptimize();

                stageTimer.Stop();

                GenerationTimeSeconds =
                    (float)stageTimer.Elapsed.TotalSeconds;

                LogStageTime("Generación WFC + Hill Climbing", GenerationTimeSeconds);


                if (lastResult == null)
                {
                    SetStatus(
                        "El pipeline no devolvió un resultado");


                    return false;
                }

                if (logDetailedResults)
                    PrintGenerationResults(lastResult);


                if (!lastResult.Succeeded ||
                    lastResult.FinalMap == null)
                {
                    string error = string.IsNullOrWhiteSpace(
                        lastResult.Error)
                        ? "No se encontró una mazmorra válida"
                        : lastResult.Error;

                    SetStatus("Falló la generacion: " + error);


                    return false;
                }



                SetStatus("Inicializando editor");

                MixedInitiativeSession newSession =new(lastResult.FinalMap, pipeline);

                editorController.Initialize(newSession);

                if (!editorController.IsInitialized)
                {
                    SetStatus(
                        "No se pudo inicializar el editor. " +
                        "Revisar las referencias del Inspector.");

                    Debug.LogError(
                        "MixedInitiativeEditorController no pudo inicializarse.");

                    return false;
                }

                session = newSession;


                IsReady = true;

                SetStatus("RogueForge está listo");


                return true;
            }
            catch (Exception exception)
            {
                SetStatus(
                    "Error de inicialización: " + exception.Message);

                Debug.LogException(exception);

                return false;
            }
            finally
            {
                totalTimer.Stop();

                TotalInitializationTimeSeconds =
                    (float)totalTimer.Elapsed.TotalSeconds;


                Debug.Log(
                    $"TIEMPO TOTAL DE INICIALIZACIÓN: " +
                    $"{TotalInitializationTimeSeconds:F2} segundos.");

            }
        }



        private void ResetMetrics()
        {
            ImportTimeSeconds = 0f;
            ModelBuildTimeSeconds = 0f;
            PipelineSetupTimeSeconds = 0f;
            GenerationTimeSeconds = 0f;
            TotalInitializationTimeSeconds = 0f;
        }



        private bool ValidateReferences()
        {
            if (editorController == null)
            {
                SetStatus(
                    "Falta asignar MixedInitiativeEditorController");

                Debug.LogError(
                    "Asigna RogueForgeEditor en el Inspector");

                return false;
            }

            if (trainingMapAssets == null ||
                trainingMapAssets.Length == 0)
            {
                SetStatus(
                    "Debes asignar al menos un mapa de entrenamiento");

                return false;
            }

            for (int i = 0; i < trainingMapAssets.Length; i++)
            {
                if (trainingMapAssets[i] == null)
                {
                    SetStatus(
                        $"Falta asignar el mapa de entrenamiento {i + 1}");

                    Debug.LogError(
                        $"TrainingMapAssets[{i}] está vacío");

                    return false;
                }
            }

            return true;
        }


        private bool ValidateConfigurations()
        {
            if (generationConfig == null)
            {
                SetStatus(
                    "GenerationConfig no está configurado.");

                return false;
            }

            if (!generationConfig.TryValidate(
                out string generationError))
            {
                SetStatus(
                    "Configuración de generación inválida: " +
                    generationError);

                Debug.LogError(generationError);

                return false;
            }


            if (trainingMapWidth < Pattern.Size ||
                trainingMapHeight < Pattern.Size)
            {
                SetStatus(
                    "Las dimensiones de entrenamiento deben ser " +
                    $"como mínimo {Pattern.Size}x{Pattern.Size}.");

                return false;
            }


            if (trainingConstrainBoundary &&
                MapData.IsWalkable(trainingBoundaryType))
            {
                SetStatus(
                    "El perímetro de entrenamiento debe ser no transitable.");

                return false;
            }


            if (optimizationConfig == null)
            {
                SetStatus(
                    "HillClimbingConfig no está configurado.");

                return false;
            }

            if (!optimizationConfig.TryValidate(
                out string optimizationError))
            {
                SetStatus(
                    "Configuración Hill Climbing inválida: " +
                    optimizationError);

                Debug.LogError(optimizationError);

                return false;
            }

            return true;
        }


        private bool LoadTrainingMaps()
        {
            loadedTrainingMaps.Clear();

            for (int i = 0; i < trainingMapAssets.Length; i++)
            {
                TextAsset asset = trainingMapAssets[i];

                if (!MapTrainingImporter.TryImport(
                    asset,
                    trainingMapWidth,
                    trainingMapHeight,
                    out MapData map,
                    out string importError))
                {
                    SetStatus(
                        $"Error importando {asset.name}: {importError}");

                    Debug.LogError(
                        $"[Importación] {asset.name}: {importError}");

                    return false;
                }


                if (!TrainingMapValidator.TryValidateForRuntime(
                    map,
                    trainingMapWidth,
                    trainingMapHeight,
                    trainingConstrainBoundary,
                    trainingBoundaryType,
                    out string validationError))
                {
                    SetStatus(
                        $"Mapa de entrenamiento inválido: {asset.name}");

                    Debug.LogError(
                        $"[Validación] {asset.name}: {validationError}");

                    return false;
                }


                loadedTrainingMaps.Add(map);

                Debug.Log(
                    $"[OK] {asset.name} importado y validado.");
            }


            Debug.Log(
                $"Mapas de entrenamiento cargados: " +
                $"{loadedTrainingMaps.Count}");

            return loadedTrainingMaps.Count > 0;
        }


        private bool BuildWFCModel()
        {
            if (loadedTrainingMaps.Count == 0)
            {
                SetStatus(
                    "No existen mapas para aprender patrones.");

                return false;
            }

            PatternLibrary library =
                PatternExtractor.Extract(
                    loadedTrainingMaps.ToArray());

            if (library == null ||
                library.UniquePatternCount == 0)
            {
                SetStatus(
                    "No se pudo crear la biblioteca de patrones.");

                Debug.LogError(
                    "PatternExtractor no generó patrones.");

                return false;
            }

            wfcModel = new WFCModel(library);

            Debug.Log(
                $"Modelo WFC construido correctamente. " +
                $"Patrones únicos: {wfcModel.PatternCount}.");

            return true;
        }


        private void BuildPipeline()
        {
            pipeline = new DungeonGenerationPipeline(
                wfcModel,
                generationConfig,
                loadedTrainingMaps,
                optimizationConfig);

            Debug.Log(
                "Pipeline WFC + Hill Climbing preparado.");
        }
        private void PrintGenerationResults(
            DungeonGenerationResult result)
        {
            Debug.Log(
                "========== RESULTADOS DE GENERACIÓN ==========");

            Debug.Log(
                $"WFC encontró solución válida: {result.WfcSucceeded}");

            Debug.Log(
                $"Existe candidato inicial: {result.HasInitialCandidate}");


            if (result.WfcResult != null)
            {
                Debug.Log(
                    $"Intentos WFC: {result.WfcResult.Attempts}");
            }


            if (result.OptimizationResult != null)
            {
                HillClimbingResult optimization =
                    result.OptimizationResult;

                Debug.Log(
                    $"Fitness final: " +
                    $"{optimization.BestFitness.TotalScore:F4}");

                Debug.Log(
                    $"Iteraciones: " +
                    $"{optimization.IterationsExecuted}");

                Debug.Log(
                    $"Movimientos aceptados: " +
                    $"{optimization.AcceptedMoves}");

                Debug.Log(
                    $"Reinicios realizados: " +
                    $"{optimization.RestartsPerformed}");

                Debug.Log(
                    $"Candidatos generados: " +
                    $"{optimization.GeneratedCandidates}");

                Debug.Log(
                    $"Candidatos rechazados: " +
                    $"{optimization.RejectedCandidates}");
            }


            Debug.Log(
                $"Resultado final válido: {result.Succeeded}");

            if (!string.IsNullOrWhiteSpace(result.Error))
            {
                Debug.LogWarning(
                    $"Resultado: {result.Error}");
            }

            Debug.Log(
                "==============================================");
        }

        private void LogStageTime(
            string stage,
            float seconds)
        {
            Debug.Log(
                $"[PERF] {stage}: {seconds:F2} segundos.");
        }


        private void SetStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;

            Debug.Log(
                "[RogueForge Manager] " + message);
        }
    }
}

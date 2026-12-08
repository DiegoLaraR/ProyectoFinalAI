using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueForge
{
    public class GenerationSettingsPanel : MonoBehaviour
    {
        [SerializeField] private DungeonGenerationManager manager;
        [SerializeField] private MixedInitiativeEditorController editorController;

        [SerializeField] private TMP_InputField widthInput;
        [SerializeField] private TMP_InputField heightInput;
        [SerializeField] private TMP_InputField minRoomsInput;
        [SerializeField] private TMP_InputField maxRoomsInput;
        [SerializeField] private TMP_InputField minRoomAreaInput;
        [SerializeField] private TMP_InputField maxWfcAttemptsInput;
        [SerializeField] private TMP_InputField randomSeedInput;

        [SerializeField] private TMP_InputField maxIterationsInput;
        [SerializeField] private TMP_InputField maxNeighborsInput;
        [SerializeField] private TMP_InputField improvementThresholdInput;
        [SerializeField] private TMP_InputField stagnationLimitInput;
        [SerializeField] private TMP_InputField maxRestartsInput;
        [SerializeField] private TMP_InputField optimizationSeedInput;

        [SerializeField] private Button applyButton;
        [SerializeField] private Button resetFieldsButton;
        [SerializeField] private TMP_Text statusText;

        private void Awake()
        {
            if (applyButton != null)
                applyButton.onClick.AddListener(OnApply);

            if (resetFieldsButton != null)
                resetFieldsButton.onClick.AddListener(LoadFromManager);
        }

        private void Start()
        {
            LoadFromManager();
        }

        public void LoadFromManager()
        {
            if (manager == null)
            {
                SetStatus("Falta asignar el DungeonGenerationManager");
                return;
            }

            GenerationConfig gen = manager.GenerationConfig;
            HillClimbingConfig opt = manager.OptimizationConfig;

            if (gen == null || opt == null)
            {
                SetStatus("El manager no tiene configuraciones");
                return;
            }

            SetText(widthInput, gen.width);
            SetText(heightInput, gen.height);
            SetText(minRoomsInput, gen.minRooms);
            SetText(maxRoomsInput, gen.maxRooms);
            SetText(minRoomAreaInput, gen.minRoomArea);
            SetText(maxWfcAttemptsInput, gen.maxWfcAttempts);
            SetText(randomSeedInput, gen.randomSeed);

            SetText(maxIterationsInput, opt.maxIterations);
            SetText(maxNeighborsInput, opt.maxNeighborsPerIteration);

            if (improvementThresholdInput != null)
            {
                improvementThresholdInput.text =
                    opt.improvementThreshold.ToString("0.#####", CultureInfo.InvariantCulture);
            }

            SetText(stagnationLimitInput, opt.stagnationLimit);
            SetText(maxRestartsInput, opt.maxRestarts);
            SetText(optimizationSeedInput, opt.randomSeed);
        }

        private void OnApply()
        {
            if (TryApply())
                SetStatus("Configuracion aplicada. Se usara en la proxima regeneracion");
        }

        private bool TryApply()
        {
            if (manager == null)
            {
                SetStatus("Falta asignar el DungeonGenerationManager");
                return false;
            }

            GenerationConfig gen = manager.GenerationConfig;
            HillClimbingConfig opt = manager.OptimizationConfig;

            if (gen == null || opt == null)
            {
                SetStatus("El manager no tiene configuraciones");
                return false;
            }

            if (!TryReadInt(widthInput, "Width", out int width) ||
                !TryReadInt(heightInput, "Height", out int height) ||
                !TryReadInt(minRoomsInput, "Min Rooms", out int minRooms) ||
                !TryReadInt(maxRoomsInput, "Max Rooms", out int maxRooms) ||
                !TryReadInt(minRoomAreaInput, "Min Room Area", out int minRoomArea) ||
                !TryReadInt(maxWfcAttemptsInput, "Max WFC Attempts", out int maxWFCAttempts) ||
                !TryReadInt(randomSeedInput, "Random Seed", out int seed) ||
                !TryReadInt(maxIterationsInput, "Max Iterations", out int maxIterations) ||
                !TryReadInt(maxNeighborsInput, "Max Neighbors", out int maxNeighbors) ||
                !TryReadFloat(improvementThresholdInput, "Improvement Threshold", out float threshold) ||
                !TryReadInt(stagnationLimitInput, "Stagnation Limit", out int stagnation) ||
                !TryReadInt(maxRestartsInput, "Max Restarts", out int restarts) ||
                !TryReadInt(optimizationSeedInput, "Optimization Seed", out int optSeed))
            {
                return false;
            }

            string genBackup = JsonUtility.ToJson(gen);
            string optBackup = JsonUtility.ToJson(opt);

            gen.width = width;
            gen.height = height;
            gen.minRooms = minRooms;
            gen.maxRooms = maxRooms;
            gen.minRoomArea = minRoomArea;
            gen.maxWfcAttempts = maxWFCAttempts;
            gen.randomSeed = seed;

            opt.maxIterations = maxIterations;
            opt.maxNeighborsPerIteration = maxNeighbors;
            opt.improvementThreshold = threshold;
            opt.stagnationLimit = stagnation;
            opt.maxRestarts = restarts;
            opt.randomSeed = optSeed;

            if (!gen.TryValidate(out string genError))
            {
                JsonUtility.FromJsonOverwrite(genBackup, gen);
                JsonUtility.FromJsonOverwrite(optBackup, opt);

                SetStatus("Generación invalida: " + genError);
                return false;
            }

            if (!opt.TryValidate(out string optError))
            {
                JsonUtility.FromJsonOverwrite(genBackup, gen);
                JsonUtility.FromJsonOverwrite(optBackup, opt);

                SetStatus("Hill Climbing invalido: " + optError);
                return false;
            }

            return true;
        }

        private bool TryReadInt(TMP_InputField field, string label, out int value)
        {
            value = 0;

            if (field == null)
            {
                SetStatus($"Falta asignar el campo {label}");
                return false;
            }

            if (!int.TryParse(field.text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                SetStatus($"{label}: se esperaba un número entero");
                return false;
            }

            return true;
        }

        private bool TryReadFloat(TMP_InputField field, string label, out float value)
        {
            value = 0f;

            if (field == null)
            {
                SetStatus($"Falta asignar el campo {label}");
                return false;
            }

            string text = field.text.Trim().Replace(',', '.');

            if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                SetStatus($"{label}: se esperaba un numero decimal");
                return false;
            }

            return true;
        }

        private static void SetText(TMP_InputField field, int value)
        {
            if (field != null)
                field.text = value.ToString(CultureInfo.InvariantCulture);
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;

            Debug.Log("[GenerationSettings] " + message);
        }

        private void OnDestroy()
        {
            if (applyButton != null)
                applyButton.onClick.RemoveListener(OnApply);


            if (resetFieldsButton != null)
                resetFieldsButton.onClick.RemoveListener(LoadFromManager);
        }
    }
}
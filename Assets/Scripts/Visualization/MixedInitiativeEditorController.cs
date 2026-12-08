using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

namespace RogueForge
{
    public class MixedInitiativeEditorController : MonoBehaviour
    {
        [Header("Referencias principales")]
        [SerializeField] private Camera editorCamera;
        [SerializeField] private Tilemap mapTilemap;
        [SerializeField] private Tilemap overlayTilemap;
        [SerializeField] private TileBase overlayTile;
        [SerializeField] private MapRenderer mapRenderer;

        [Header("Interfaz")]
        [SerializeField] private TMP_Dropdown terrainDropdown;
        [SerializeField] private TMP_Text selectedCellText;
        [SerializeField] private TMP_Text statusText;

        [SerializeField] private Button applyTerrainButton;
        [SerializeField] private Button toggleLockButton;
        [SerializeField] private Button regenerateButton;

        private MixedInitiativeSession session;

        private readonly HashSet<Vector2Int> selectedCells = new();

        private readonly HashSet<Vector2Int> baseSelection = new();

        private bool dragging;
        private bool additive;
        private Vector2Int dragStart;
        private Vector2Int lastDragEnd;

        private int mapWidth;
        private int mapHeight;

        private TileType selectedTileType = TileType.RoomFloor;

        private int lastToggleFrame = -1;
        private int lastRegenerateFrame = -1;

        private static readonly TileType[] AvailableTileTypes =
        {
            TileType.Wall,
            TileType.RoomFloor,
            TileType.CorridorFloor,
            TileType.Door,
            TileType.Void,
            TileType.Treasure
        };

        public bool IsInitialized => session != null;

        private void Awake()
        {
            ConfigureDropdown();

            if (applyTerrainButton != null)
                applyTerrainButton.onClick.AddListener(ApplySelectedTerrain);

            if (toggleLockButton != null)
                toggleLockButton.onClick.AddListener(ToggleSelectedLock);

            if (regenerateButton != null)
                regenerateButton.onClick.AddListener(Regenerate);
        }

        private void Update()
        {
            if (!IsInitialized || Mouse.current == null)
                return;

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;

            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                ClearSelection();
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    return;

                if (!TryGetCellUnderMouse(out Vector2Int start))
                    return;

                dragging = true;
                dragStart = start;
                lastDragEnd = new Vector2Int(-1, -1);

                additive = keyboard != null && (keyboard.ctrlKey.isPressed || keyboard.shiftKey.isPressed);

                baseSelection.Clear();

                if (additive)
                    baseSelection.UnionWith(selectedCells);

                UpdateDragSelection(start);
            }
            else if (dragging && mouse.leftButton.isPressed)
            {
                if (TryGetCellUnderMouse(out Vector2Int current))
                    UpdateDragSelection(current);
            }

            if (dragging && mouse.leftButton.wasReleasedThisFrame)
                dragging = false;
        }

        public void Initialize(MixedInitiativeSession newSession)
        {
            if (newSession == null)
            {
                SetStatus("No se recibio una sesión valida");
                return;
            }

            if (editorCamera == null ||
                mapTilemap == null ||
                overlayTilemap == null ||
                overlayTile == null ||
                mapRenderer == null)
            {
                SetStatus("Faltan referencias del editor en el Inspector");
                return;
            }

            if (mapTilemap == overlayTilemap)
            {
                SetStatus("mapTilemap y overlayTilemap no pueden ser el mismo Tilemap");
                return;
            }

            session = newSession;
            selectedCells.Clear();
            dragging = false;

            RenderCurrentMap();
            UpdateSelectedCellText();

            SetStatus("Editor listo. Selecciona una celda o arrastra para elegir varias.");
        }

        private void ConfigureDropdown()
        {
            if (terrainDropdown == null)
                return;

            terrainDropdown.ClearOptions();

            terrainDropdown.AddOptions(new List<string>
            {
                "Wall",
                "RoomFloor",
                "CorridorFloor",
                "Door",
                "Void",
                "Treasure"
            });

            terrainDropdown.SetValueWithoutNotify(1);
            terrainDropdown.onValueChanged.AddListener(OnTerrainChanged);
        }

        private void OnTerrainChanged(int index)
        {
            if (index < 0 || index >= AvailableTileTypes.Length)
                return;

            selectedTileType = AvailableTileTypes[index];
        }


        private bool TryGetCellUnderMouse(out Vector2Int position)
        {
            position = default;

            Vector2 mousePosition = Mouse.current.position.ReadValue();

            Ray ray = editorCamera.ScreenPointToRay(mousePosition);

            Plane mapPlane = new(Vector3.forward, new Vector3(0f, 0f, mapTilemap.transform.position.z));

            if (!mapPlane.Raycast(ray, out float distance))
                return false;

            Vector3Int cellPosition = mapTilemap.WorldToCell(ray.GetPoint(distance));

            position = new Vector2Int(cellPosition.x, cellPosition.y);

            return position.x >= 0 && position.x < mapWidth &&
                   position.y >= 0 && position.y < mapHeight;
        }

        private void UpdateDragSelection(Vector2Int end)
        {
            if (end == lastDragEnd)
                return;

            lastDragEnd = end;

            selectedCells.Clear();
            selectedCells.UnionWith(baseSelection);

            if (additive && dragStart == end && baseSelection.Contains(dragStart))
            {
                selectedCells.Remove(dragStart);
            }
            else
            {
                int minX = Mathf.Min(dragStart.x, end.x);
                int maxX = Mathf.Max(dragStart.x, end.x);
                int minY = Mathf.Min(dragStart.y, end.y);
                int maxY = Mathf.Max(dragStart.y, end.y);

                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                        selectedCells.Add(new Vector2Int(x, y));
                }
            }

            UpdateSelectedCellText();
            RenderOverlay();
        }

        private void ClearSelection()
        {
            dragging = false;
            selectedCells.Clear();

            UpdateSelectedCellText();
            RenderOverlay();
        }

        private bool TryGetSelection(out List<Vector2Int> cells, out MapData map)
        {
            cells = new List<Vector2Int>();
            map = null;

            if (!IsInitialized || selectedCells.Count == 0)
            {
                SetStatus("Primero selecciona una celda");
                return false;
            }

            map = session.CurrentMap;

            foreach (Vector2Int position in selectedCells)
            {
                if (map.IsInside(position.x, position.y))
                    cells.Add(position);
            }

            if (cells.Count == 0)
            {
                SetStatus("Primero selecciona una celda");
                return false;
            }

            return true;
        }

        public void ApplySelectedTerrain()
        {
            if (!TryGetSelection(out List<Vector2Int> cells, out _))
                return;

            bool success = session.TryEditCells(
                cells,
                selectedTileType,
                out int edited,
                out int skipped,
                out string error);

            if (!success)
            {
                SetStatus(error);
                return;
            }

            RenderCurrentMap();
            UpdateSelectedCellText();

            SetStatus(skipped > 0 ? $"Terreno aplicado a {edited} celda(s). {skipped} omitida(s) por estar bloqueadas o protegidas." : $"Terreno aplicado a {edited} celda(s)");
        }

        public void ToggleSelectedLock()
        {
            if (Time.frameCount == lastToggleFrame)
                return;

            lastToggleFrame = Time.frameCount;

            if (!TryGetSelection(out List<Vector2Int> cells, out MapData map))
                return;

            bool newLockState = false;

            foreach (Vector2Int position in cells)
            {
                if (map.TryGetCell(position.x, position.y, out MapCell cell) && !cell.isLocked)
                {
                    newLockState = true;
                    break;
                }
            }

            bool success = session.TrySetCellsLocked(cells, newLockState, out string error);

            if (!success)
            {
                SetStatus(error);
                return;
            }

            RenderCurrentMap();
            UpdateSelectedCellText();

            SetStatus(newLockState ? $"{cells.Count} celda(s) bloqueada(s)." : $"{cells.Count} celda(s) desbloqueada(s).");
        }

        public void Regenerate()
        {
            if (!IsInitialized)
                return;

            if (Time.frameCount == lastRegenerateFrame)
                return;

            lastRegenerateFrame = Time.frameCount;

            SetStatus("Generando nueva mazmorra");

            bool success = session.TryRegenerate(out string error);

            if (!success)
            {
                string message = string.IsNullOrWhiteSpace(error)
                    ? "No se pudo generar una mazmorra valida"
                    : error;

                SetStatus("No se pudo regenerar: " + message + "\nSe mantiene el mapa anterior.");

                Debug.LogWarning("[RogueForge Editor] Regeneracion fallida: " + message);

                return;
            }

            RenderCurrentMap();
            UpdateSelectedCellText();

            SetStatus(BuildGenerationSummary(session.LastGeneration));
        }

        private static string BuildGenerationSummary(DungeonGenerationResult result)
        {
            HillClimbingResult optimization = result?.OptimizationResult;

            if (optimization == null || optimization.BestFitness == null)
                return "Mazmorra generada.";

            FitnessBreakdown fitness = optimization.BestFitness;

            int wfcAttempts = result.WfcResult != null ? result.WfcResult.Attempts : 0;

            string treasure = fitness.TreasureDistance >= 0
                ? $"Tesoro a {fitness.TreasureDistance}/{fitness.MaxDistanceFromStart} pasos del inicio"
                : "Sin sala del tesoro";

            return
                $"Mazmorra generada. Fitness: {fitness.TotalScore:F3}\n" +
                $"Habitaciones: {fitness.RoomCount} (objetivo {optimization.TargetRoomCount}) | " +
                $"Conectividad: {fitness.ConnectivityScore:F2} | " +
                $"Patrones WFC: {fitness.PatternConsistencyScore:P0} | {treasure}\n" +
                $"Intentos WFC: {wfcAttempts} | Iteraciones HC: {optimization.IterationsExecuted} | " +
                $"Movimientos aceptados: {optimization.AcceptedMoves} | Reinicios: {optimization.RestartsPerformed}";
        }


        private void RenderCurrentMap()
        {
            MapData map = session.CurrentMap;

            mapWidth = map.Width;
            mapHeight = map.Height;

            mapRenderer.Render(map);

            RenderOverlay();
        }

        private void RenderOverlay()
        {
            if (!IsInitialized)
                return;

            MapData map = session.CurrentMap;

            overlayTilemap.ClearAllTiles();

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    Vector2Int position = new Vector2Int(x, y);

                    MapCell cell = map.GetCell(x, y);

                    bool selected = selectedCells.Contains(position);

                    if (!cell.isLocked && !selected)
                        continue;

                    Vector3Int tilePosition = new(x, y, 0);

                    overlayTilemap.SetTile(tilePosition, overlayTile);

                    overlayTilemap.SetTileFlags(tilePosition, TileFlags.None);

                    Color color;

                    if (cell.isLocked && selected)
                        color = new Color(1f, 0.85f, 0.2f, 0.80f);
                    else if (cell.isLocked)
                        color = new Color(1f, 0.55f, 0.1f, 0.65f);
                    else
                        color = new Color(0.1f, 0.85f, 1f, 0.50f);

                    overlayTilemap.SetColor(
                        tilePosition,
                        color);
                }
            }
        }

        private void UpdateSelectedCellText()
        {
            if (selectedCellText == null)
                return;

            if (!IsInitialized || selectedCells.Count == 0)
            {
                selectedCellText.text = "Ninguna celda seleccionada.";

                return;
            }

            MapData map = session.CurrentMap;

            if (selectedCells.Count == 1)
            {
                Vector2Int position = default;

                foreach (Vector2Int p in selectedCells)
                    position = p;

                if (!map.TryGetCell(position.x, position.y, out MapCell cell))
                {
                    selectedCellText.text = "Ninguna celda seleccionada.";

                    return;
                }

                selectedCellText.text =
                    $"Posición: ({position.x}, {position.y})\n" +
                    $"Terreno: {cell.type}\n" +
                    $"Estado: {(cell.isLocked ? "Bloqueada" : "Editable")}";

                return;
            }

            int locked = 0;

            foreach (Vector2Int position in selectedCells)
            {
                if (map.TryGetCell(position.x, position.y, out MapCell cell) && cell.isLocked)
                {
                    locked++;
                }
            }

            selectedCellText.text =
                $"{selectedCells.Count} celdas seleccionadas\n" +
                $"Bloqueadas: {locked}\n" +
                $"Editables: {selectedCells.Count - locked}";
        }

        private void SetStatus(string message)
        {
            if (statusText != null)
                statusText.text = message;
        }

        private void OnDestroy()
        {
            if (applyTerrainButton != null)
                applyTerrainButton.onClick.RemoveListener(
                    ApplySelectedTerrain);

            if (toggleLockButton != null)
                toggleLockButton.onClick.RemoveListener(
                    ToggleSelectedLock);

            if (regenerateButton != null)
                regenerateButton.onClick.RemoveListener(
                    Regenerate);

            if (terrainDropdown != null)
                terrainDropdown.onValueChanged.RemoveListener(
                    OnTerrainChanged);
        }
    }
}
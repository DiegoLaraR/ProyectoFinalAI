using System;
using System.Collections.Generic;

namespace RogueForge
{
    public class MixedInitiativeSession
    {
        private MapData currentMap;
        private MapData lockReference;

        private readonly DungeonGenerationPipeline pipeline;

        public DungeonGenerationResult LastGeneration { get; private set; }

        public MapData CurrentMap => currentMap.Clone();

        public MixedInitiativeSession(MapData initialMap, DungeonGenerationPipeline pipeline)
        {
            if (initialMap == null)
                throw new ArgumentNullException(nameof(initialMap));

            this.pipeline = pipeline ?? throw new ArgumentNullException(nameof(pipeline));

            currentMap = initialMap.Clone();
            lockReference = currentMap.Clone();
        }

        public bool TryEditCells(IReadOnlyList<UnityEngine.Vector2Int> positions, TileType newType, out int edited, out int skipped, out string error)
        {
            edited = 0;
            skipped = 0;
            error = null;

            if (positions == null || positions.Count == 0)
            {
                error = "No hay celdas seleccionadas";
                return false;
            }

            if (!Enum.IsDefined(typeof(TileType), newType))
            {
                error = "El tipo de terreno seleccionado no es valido";
                return false;
            }

            foreach (UnityEngine.Vector2Int position in positions)
            {
                if (!currentMap.TryGetCell(
                        position.x, position.y, out MapCell cell))
                {
                    skipped++;
                    continue;
                }

                if (cell.isLocked)
                {
                    skipped++;
                    continue;
                }

                if (cell.type == newType)
                    continue;

                if (currentMap.TrySetCellType(
                        position.x, position.y, newType))
                {
                    edited++;
                }
                else
                {
                    skipped++;
                }
            }

            if (edited > 0)
                lockReference = currentMap.Clone();

            if (edited == 0 && skipped > 0)
            {
                error = "No se pudo modificar ninguna celda (bloqueadas o protegidas)";
                return false;
            }

            return true;
        }

        public bool TrySetCellsLocked(IReadOnlyList<UnityEngine.Vector2Int> positions, bool isLocked, out string error)
        {
            error = null;

            if (positions == null || positions.Count == 0)
            {
                error = "No hay celdas seleccionadas";
                return false;
            }

            int changed = 0;

            foreach (UnityEngine.Vector2Int position in positions)
            {
                if (!currentMap.TryGetCell(position.x, position.y, out MapCell cell))
                {
                    continue;
                }

                if (cell.isLocked == isLocked)
                    continue;

                if (currentMap.TrySetLocked(position.x, position.y, isLocked))
                {
                    changed++;
                }
            }

            if (changed > 0)
                lockReference = currentMap.Clone();

            return true;
        }

        public bool TryRegenerate(out string error)
        {
            error = null;

            try
            {
                LastGeneration = pipeline.GenerateAndOptimize(lockReference);

                if (LastGeneration == null || !LastGeneration.Succeeded || LastGeneration.FinalMap == null)
                {
                    error = LastGeneration?.Error ?? "No se pudo generar una mazmorra valida";

                    return false;
                }

                currentMap = LastGeneration.FinalMap.Clone();

                lockReference = currentMap.Clone();

                return true;
            }
            catch (Exception exception)
            {
                error = $"Error durante la regeneracion: {exception.Message}";
                return false;
            }
        }

    }
}
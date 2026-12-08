using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RogueForge
{
    public static class MapTrainingImporter
    {
        public static bool TryImport(TextAsset csvFile, int expectedWidth, int expectedHeight, out MapData map, out string error)
        {
            map = null;
            error = string.Empty;

            if (csvFile == null)
            {
                error = "No se proporciono un archivo CSV";
                return false;
            }

            return TryImportText(csvFile.text, expectedWidth, expectedHeight, out map, out error);
        }

        public static bool TryImportText(string csvText, int expectedWidth, int expectedHeight, out MapData map, out string error)
        {
            map = null;
            error = string.Empty;

            if (expectedWidth <= 0 || expectedHeight <= 0)
            {
                error = "Las dimensiones esperadas no son validas";
                return false;
            }

            List<string[]> rows = new();

            using (StringReader reader = new(csvText ?? string.Empty))
            {
                string line;

                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line))
                        continue;

                    string[] fields = line.Split(',');

                    if (fields.Length != expectedWidth)
                    {
                        error =
                            $"Fila {rows.Count + 1}: se esperaban {expectedWidth} columnas, pero se encontraron {fields.Length}";

                        return false;
                    }

                    rows.Add(fields);
                }
            }

            if (rows.Count != expectedHeight)
            {
                error = $"Se esperaban {expectedHeight} filas, pero se encontraron {rows.Count}";

                return false;
            }

            MapData importedMap = new(expectedWidth, expectedHeight);

            for (int row = 0; row < rows.Count; row++)
            {
                for (int x = 0; x < expectedWidth; x++)
                {
                    string value = rows[row][x].Trim().Trim('"').Trim().TrimStart('﻿');

                    if (!TryParseTileType(value, out TileType tileType))
                    {
                        error = $"Fila {row + 1}, columna {x + 1}: terreno desconocido '{value}'";

                        return false;
                    }

                    int mapY = expectedHeight - 1 - row;

                    if (!importedMap.TrySetCellType(x, mapY, tileType))
                    {
                        error = $"No se pudo asignar el terreno en la fila {row + 1}, columna {x + 1}";

                        return false;
                    }
                }
            }

            map = importedMap;

            return true;
        }

        private static bool TryParseTileType(string value, out TileType tileType)
        {
            switch (value)
            {
                case "Void":
                    tileType = TileType.Void;
                    return true;

                case "Wall":
                    tileType = TileType.Wall;
                    return true;

                case "RoomFloor":
                    tileType = TileType.RoomFloor;
                    return true;

                case "CorridorFloor":
                    tileType = TileType.CorridorFloor;
                    return true;

                case "Door":
                    tileType = TileType.Door;
                    return true;

                case "Treasure":
                    tileType = TileType.Treasure;
                    return true;

                default:
                    tileType = default;
                    return false;
            }
        }
    }
}
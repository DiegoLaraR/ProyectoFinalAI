using System;
using UnityEngine;

namespace RogueForge
{
    [Serializable]
    public class GenerationConfig
    {
        public const int PatternSize = 3;

        [Min(5)]
        public int width = 40;

        [Min(5)]
        public int height = 40;

        [Min(1)]
        public int minRooms = 6;

        [Min(1)]
        public int maxRooms = 8;

        [Min(1)]
        public int minRoomArea = 9;

        public bool requireTreasureRoom = true;

        [Min(1)]
        public int minTreasureArea = 9;
        
        [Range(0f, 1f)]
        public float minTreasureDistanceRatio = 0.5f;

        [Min(1)]
        public int maxWfcAttempts = 20;

        public int randomSeed = 1234;

        public bool constrainBoundary = true;

        public TileType boundaryType = TileType.Void;

        public bool TryValidate(out string error)
        {
            if (width < PatternSize ||
                height < PatternSize)
            {
                error = "El mapa debe ser igual o mayor a 3x3";
                return false;
            }

            if (minRooms < 1)
            {
                error = "Debe existir al menos una habitación";
                return false;
            }

            if (maxRooms < minRooms)
            {
                error = "maxRooms no puede ser menor que minRooms";
                return false;
            }

            if (minRoomArea < 1)
            {
                error = "El área mínima debe ser positiva";
                return false;
            }

            if (minTreasureArea < 1)
            {
                error = "El área mínima de la sala del tesoro debe ser positiva";
                return false;
            }

            if (minTreasureDistanceRatio < 0f || minTreasureDistanceRatio > 1f)
            {
                error = "La distancia mínima al tesoro debe estar entre 0 y 1";
                return false;
            }

            if (maxWfcAttempts < 1)
            {
                error = "Debe permitirse al menos un intento WFC";
                return false;
            }

            if (constrainBoundary && MapData.IsWalkable(boundaryType))
            {
                error = "El terreno del perímetro no puede ser transitable";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
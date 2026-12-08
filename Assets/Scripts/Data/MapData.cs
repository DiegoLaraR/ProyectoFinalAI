using System;
using UnityEngine;

namespace RogueForge
{
    public enum TileType
    {
        Wall,
        RoomFloor,
        CorridorFloor,
        Door,
        Void,
        Treasure
    }

    [Serializable]
    public struct MapCell
    {
        public TileType type;
        public bool isLocked;

        public MapCell(TileType type, bool isLocked = false)
        {
            this.type = type;
            this.isLocked = isLocked;
        }
    }

    [Serializable]
    public class MapData
    {
        [SerializeField] private int width = 40;
        [SerializeField] private int height = 40;

        [SerializeField] private MapCell[] cells;

        [SerializeField] private Vector2Int startPosition;
        [SerializeField] private Vector2Int exitPosition;

        [SerializeField] private bool hasStart;
        [SerializeField] private bool hasExit;

        public int Width => width;
        public int Height => height;

        public bool HasStart => hasStart;
        public bool HasExit => hasExit;

        public Vector2Int StartPosition => startPosition;
        public Vector2Int ExitPosition => exitPosition;

        public bool IsInitialized => cells != null && width > 0 && height > 0 && cells.Length == (long)width * height;

        public MapData(int width, int height)
        {
            Initialize(width, height);
        }

        // Para inicializar las celdas con un terreno
        public void Initialize(int newWidth, int newHeight, TileType initialType = TileType.Wall)
        {
            if (newWidth <= 0 || newHeight <= 0)
            {
                throw new ArgumentOutOfRangeException("Las dimensiones tienen que ser positivas");
            }

            long totalCells = (long)newWidth * newHeight;

            if (totalCells > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException("El tamaño del mapa es muy grande");
            }

            width = newWidth;
            height = newHeight;

            cells = new MapCell[(int)totalCells];

            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new MapCell(initialType);
            }

            hasStart = false;
            hasExit = false;
        }

        // Para convertir las coordenadas en indices
        private bool TryGetIndex(int x, int y, out int index)
        {
            index = -1;

            if (!IsInitialized)
                return false;

            if (x < 0 || x >= width ||
                y < 0 || y >= height)
                return false;

            index = y * width + x;

            return true;
        }

        public bool IsInside(int x, int y)
        {
            return TryGetIndex(x, y, out _);
        }

        public bool TryGetCell(int x, int y, out MapCell cell)
        {
            cell = default;

            if (!TryGetIndex(x, y, out int index))
                return false;

            cell = cells[index];

            return true;
        }

        public MapCell GetCell(int x, int y)
        {
            if (!TryGetIndex(x, y, out int index))
            {
                throw new ArgumentOutOfRangeException($"Posicion fuera del mapa: ({x}, {y})");
            }

            return cells[index];
        }

        public bool TrySetCellType(int x, int y, TileType newType)
        {
            if (!TryGetIndex(x, y, out int index))
                return false;

            MapCell cell = cells[index];

            // No se pueden modificar las celdas que estan bloqueadas
            if (cell.isLocked)
                return false;

            Vector2Int position = new(x, y);

            if (hasStart && position == startPosition && !IsWalkable(newType))
                return false;

            if (hasExit && position == exitPosition && !IsWalkable(newType))
                return false;

            cell.type = newType;

            cells[index] = cell;

            return true;
        }

        // Para que se pueda bloquear o desbloquear algunas celdas
        public bool TrySetLocked(int x, int y, bool locked)
        {
            if (!TryGetIndex(x, y, out int index))
                return false;

            MapCell cell = cells[index];

            cell.isLocked = locked;

            cells[index] = cell;

            return true;
        }

        public static bool IsWalkable(TileType type)
        {
            return type == TileType.RoomFloor ||
                   type == TileType.CorridorFloor ||
                   type == TileType.Door ||
                   type == TileType.Treasure;
        }

        // Suelo de una habitacion: normal o del tesoro
        public static bool IsRoomLike(TileType type)
        {
            return type == TileType.RoomFloor || type == TileType.Treasure;
        }

        public bool IsWalkable(int x, int y)
        {
            if (!TryGetCell(x, y, out MapCell cell))
                return false;

            return IsWalkable(cell.type);
        }

        // Coloca la posicion inicial
        public bool SetStartPosition(Vector2Int position)
        {
            if (!IsWalkable(position.x, position.y))
                return false;

            if (hasExit && exitPosition == position)
                return false;

            startPosition = position;
            hasStart = true;

            return true;
        }

        // Coloca la posicion de la salida
        public bool SetExitPosition(Vector2Int position)
        {
            if (!IsWalkable(position.x, position.y))
                return false;

            if (hasStart && startPosition == position)
                return false;

            exitPosition = position;
            hasExit = true;

            return true;
        }

        // Crea una copia del mapa
        public MapData Clone()
        {
            if (!IsInitialized)
            {
                throw new InvalidOperationException("No se puede clonar si no esta inicializado");
            }

            MapData copy = new(width, height);

            Array.Copy(cells, copy.cells, cells.Length);

            copy.startPosition = startPosition;
            copy.exitPosition = exitPosition;

            copy.hasStart = hasStart;
            copy.hasExit = hasExit;

            return copy;
        }
    }
}
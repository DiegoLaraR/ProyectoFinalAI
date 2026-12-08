
using System;
using UnityEngine;

namespace RogueForge
{
    public readonly struct Pattern : IEquatable<Pattern>
    {
        public const int Size = 3;
        public const int CellCount = Size * Size;

        private readonly ulong data;

        private Pattern(ulong packedData)
        {
            data = packedData;
        }

        public TileType GetCell(int x, int y)
        {
            if (x < 0 || x >= Size || y < 0 || y >= Size)
            {
                throw new ArgumentOutOfRangeException(
                    "Las coordenadas deben estar entre 0 y 2."
                );
            }

            int index = y * Size + x;
            int shift = index * 4;

            int value = (int)((data >> shift) & 0xF);

            return (TileType)value;
        }

        
        public static bool TryCreate(
            MapData map,
            int startX,
            int startY,
            out Pattern pattern)
        {
            pattern = default;

            if (map == null || !map.IsInitialized)
                return false;

            if (startX < 0 || startY < 0)
                return false;

            if (startX + Size > map.Width ||
                startY + Size > map.Height)
                return false;

            ulong packedData = 0;

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    TileType type = map.GetCell(
                        startX + x,
                        startY + y
                    ).type;

                    int value = (int)type;

                    // Reservamos cuatro bits por celda.
                    if (value < 0 || value > 15)
                        return false;

                    int index = y * Size + x;
                    int shift = index * 4;

                    packedData |=
                        ((ulong)value << shift);
                }
            }

            pattern = new Pattern(packedData);

            return true;
        }

        // Comprueba si otro patrón puede colocarse
        // a una posición adyacente.
        //
        // neighborOffset indica dónde comienza
        // el patrón vecino respecto al actual.
        //public bool IsCompatibleWith(
        //    Pattern neighbor,
        //    Vector2Int neighborOffset)
        //{
        //    bool horizontal =
        //        neighborOffset.y == 0 &&
        //        (neighborOffset.x == 1 ||
        //         neighborOffset.x == -1);

        //    bool vertical =
        //        neighborOffset.x == 0 &&
        //        (neighborOffset.y == 1 ||
        //         neighborOffset.y == -1);

        //    if (!horizontal && !vertical)
        //        return false;

        //    for (int y = 0; y < Size; y++)
        //    {
        //        for (int x = 0; x < Size; x++)
        //        {
        //            int neighborX = x - neighborOffset.x;
        //            int neighborY = y - neighborOffset.y;

        //            // Solo revisamos las celdas superpuestas.
        //            if (neighborX < 0 ||
        //                neighborX >= Size ||
        //                neighborY < 0 ||
        //                neighborY >= Size)
        //            {
        //                continue;
        //            }

        //            if (GetCell(x, y) !=
        //                neighbor.GetCell(neighborX, neighborY))
        //            {
        //                return false;
        //            }
        //        }
        //    }

        //    return true;
        //}

        public bool Equals(Pattern other)
        {
            return data == other.data;
        }

        public override bool Equals(object obj)
        {
            return obj is Pattern other && Equals(other);
        }

        public override int GetHashCode()
        {
            return data.GetHashCode();
        }

        public static bool operator ==(
            Pattern left,
            Pattern right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(
            Pattern left,
            Pattern right)
        {
            return !left.Equals(right);
        }
    }
}

using UnityEngine;
using UnityEngine.Tilemaps;

namespace RogueForge
{
    [RequireComponent(typeof(Tilemap))]
    public class MapRenderer : MonoBehaviour
    {
        [Header("Tilemap")]
        [SerializeField] private Tilemap targetTilemap;

        [Header("Base Tile")]
        [SerializeField] private TileBase baseTile;

        [Header("Colores del terreno")]

        [SerializeField]
        private Color wallColor = new Color32(65, 73, 88, 255);

        [SerializeField]
        private Color roomFloorColor = new Color32(183, 167, 122, 255);

        [SerializeField]
        private Color corridorFloorColor = new Color32(139, 155, 119, 255);

        [SerializeField]
        private Color doorColor = new Color32(183, 139, 85, 255);

        [SerializeField]
        private Color treasureColor = new Color32(232, 190, 40, 255);

        [SerializeField] private Color startColor = new Color32(55, 196, 106, 255);

        [SerializeField] private Color exitColor = new Color32(225, 92, 100, 255);

        private void Awake()
        {
            if (targetTilemap == null)
            {
                targetTilemap = GetComponent<Tilemap>();
            }
        }

        public bool Render(MapData map)
        {
            if (map == null || !map.IsInitialized)
            {
                return false;
            }

            if (targetTilemap == null)
            {
                return false;
            }

            if (baseTile == null)
            {
                return false;
            }

            targetTilemap.ClearAllTiles();

            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    MapCell cell = map.GetCell(x, y);

                    Vector3Int tilePosition = new(x, y, 0);

                    targetTilemap.SetTile(tilePosition, baseTile);

                    targetTilemap.SetTileFlags(tilePosition, TileFlags.None);

                    targetTilemap.SetColor(tilePosition, GetTileColor(cell.type));
                }
            }

            if (map.HasStart)
            {
                SetPositionColor(map.StartPosition, startColor);
            }

            if (map.HasExit)
            {
                SetPositionColor(map.ExitPosition, exitColor);
            }

            return true;
        }

        private Color GetTileColor(TileType type)
        {
            return type switch
            {
                TileType.Void => Color.white,
                TileType.Wall => wallColor,
                TileType.RoomFloor => roomFloorColor,
                TileType.CorridorFloor => corridorFloorColor,
                TileType.Door => doorColor,
                TileType.Treasure => treasureColor,
                _ => Color.magenta,
            };
        }

        private void SetPositionColor(Vector2Int position, Color color)
        {
            Vector3Int tilePosition = new(position.x, position.y, 0);

            targetTilemap.SetColor(tilePosition, color);
        }
    }
}
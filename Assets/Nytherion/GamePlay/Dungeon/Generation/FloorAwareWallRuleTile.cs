using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Nytherion.GamePlay.Dungeon
{
    [CreateAssetMenu(fileName = "FloorAwareWallRuleTile", menuName = "2D/Tiles/Floor Aware Wall Rule Tile")]
    public class FloorAwareWallRuleTile : RuleTile
    {
        [Header("Default Tile Variants")]
        [Tooltip("Main Tile or Animated Tile for the outer darkness. Default Sprite is used if this is unassigned or unusable.")]
        public TileBase mainDefaultTile;
        [Tooltip("Occasional replacement Tile or Animated Tile assets for the outer darkness. Empty entries, animated tiles without frames, and Floor Aware Wall Rule Tiles are ignored.")]
        public TileBase[] defaultTiles = new TileBase[0];
        [Range(0f, 1f)]
        [Tooltip("Chance of replacing the main default tile with one of Default Tiles. 0.05 means approximately 5% of cells.")]
        public float variantChance = 0.05f;

        [Header("Straight Walls")]
        [Tooltip("Upper wall. The floor is directly below this cell.")]
        public Sprite topWall;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] topWallVariants = new Sprite[0];
        [Tooltip("Lower wall. The floor is directly above this cell.")]
        public Sprite bottomWall;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] bottomWallVariants = new Sprite[0];
        [Tooltip("Left wall. The floor is directly to the right of this cell.")]
        public Sprite leftWall;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] leftWallVariants = new Sprite[0];
        [Tooltip("Right wall. The floor is directly to the left of this cell.")]
        public Sprite rightWall;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] rightWallVariants = new Sprite[0];

        [Header("Outer Corners")]
        [Tooltip("The floor is diagonally down-right, with no floor in the four cardinal cells.")]
        public Sprite outerTopLeft;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] outerTopLeftVariants = new Sprite[0];
        [Tooltip("The floor is diagonally down-left, with no floor in the four cardinal cells.")]
        public Sprite outerTopRight;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] outerTopRightVariants = new Sprite[0];
        [Tooltip("The floor is diagonally up-right, with no floor in the four cardinal cells.")]
        public Sprite outerBottomLeft;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] outerBottomLeftVariants = new Sprite[0];
        [Tooltip("The floor is diagonally up-left, with no floor in the four cardinal cells.")]
        public Sprite outerBottomRight;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] outerBottomRightVariants = new Sprite[0];

        [Header("Inner Corners (named by the adjacent floor directions)")]
        [Tooltip("The floor is directly above and to the left of this cell.")]
        public Sprite innerFloorUpLeft;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] innerFloorUpLeftVariants = new Sprite[0];
        [Tooltip("The floor is directly above and to the right of this cell.")]
        public Sprite innerFloorUpRight;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] innerFloorUpRightVariants = new Sprite[0];
        [Tooltip("The floor is directly below and to the left of this cell.")]
        public Sprite innerFloorDownLeft;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] innerFloorDownLeftVariants = new Sprite[0];
        [Tooltip("The floor is directly below and to the right of this cell.")]
        public Sprite innerFloorDownRight;
        [Tooltip("Random candidates for this wall type. Empty slots are ignored; if none are assigned, the single sprite above is used.")]
        public Sprite[] innerFloorDownRightVariants = new Sprite[0];

        // Runtime bindings belong to each wall Tilemap, allowing one asset to serve multiple maps.
        private readonly Dictionary<Tilemap, Tilemap> floorTilemaps = new Dictionary<Tilemap, Tilemap>();

        public void BindFloorTilemap(Tilemap wallTilemap, Tilemap floorTilemap)
        {
            if (wallTilemap == null || floorTilemap == null) return;
            floorTilemaps[wallTilemap] = floorTilemap;
            wallTilemap.RefreshAllTiles();
        }

        public void UnbindFloorTilemap(Tilemap wallTilemap)
        {
            if (wallTilemap == null) return;
            floorTilemaps.Remove(wallTilemap);
        }

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
        {
            tileData.sprite = m_DefaultSprite;
            tileData.gameObject = m_DefaultGameObject;
            tileData.colliderType = m_DefaultColliderType;
            tileData.flags = TileFlags.LockTransform;
            tileData.transform = Matrix4x4.identity;
            tileData.color = Color.white;

            Sprite sprite = GetVisibleWallSprite(position, tilemap);
            if (sprite != null)
            {
                tileData.sprite = sprite;
                return;
            }

            TileBase defaultTile = GetDefaultTile(position);
            if (defaultTile != null)
            {
                defaultTile.GetTileData(position, tilemap, ref tileData);
                tileData.colliderType = m_DefaultColliderType;
            }
        }

        public override bool GetTileAnimationData(Vector3Int position, ITilemap tilemap, ref TileAnimationData tileAnimationData)
        {
            if (GetVisibleWallSprite(position, tilemap) != null)
                return false;

            TileBase defaultTile = GetDefaultTile(position);
            return defaultTile != null &&
                defaultTile.GetTileAnimationData(position, tilemap, ref tileAnimationData);
        }

        public override bool StartUp(Vector3Int position, ITilemap tilemap, GameObject instantiatedGameObject)
        {
            if (GetVisibleWallSprite(position, tilemap) == null)
            {
                TileBase defaultTile = GetDefaultTile(position);
                if (defaultTile != null)
                    return defaultTile.StartUp(position, tilemap, instantiatedGameObject);
            }

            return base.StartUp(position, tilemap, instantiatedGameObject);
        }

        private TileBase GetDefaultTile(Vector3Int position)
        {
            TileBase mainTile = IsUsableVariant(mainDefaultTile) ? mainDefaultTile : null;
            float roll = (GetPositionHash(position, 0xC6BC2796u) & 0xFFFFFFu) / 16777216f;
            if (roll < Mathf.Clamp01(variantChance))
                return SelectVariant(position, mainTile, defaultTiles);

            return mainTile;
        }

        private Sprite GetVisibleWallSprite(Vector3Int position, ITilemap tilemap)
        {
            Tilemap wallTilemap = tilemap.GetComponent<Tilemap>();
            if (wallTilemap == null ||
                !floorTilemaps.TryGetValue(wallTilemap, out Tilemap floorTilemap) ||
                floorTilemap == null)
            {
                return null;
            }

            return GetWallSprite(position, wallTilemap, floorTilemap);
        }

        private Sprite GetWallSprite(Vector3Int position, Tilemap wallTilemap, Tilemap floorTilemap)
        {
            bool up = HasFloor(position + Vector3Int.up, wallTilemap, floorTilemap);
            bool down = HasFloor(position + Vector3Int.down, wallTilemap, floorTilemap);
            bool left = HasFloor(position + Vector3Int.left, wallTilemap, floorTilemap);
            bool right = HasFloor(position + Vector3Int.right, wallTilemap, floorTilemap);

            // Corners precede straight walls, so two exposed faces use their dedicated sprite.
            if (up && left) return SelectVariant(position, innerFloorUpLeft, innerFloorUpLeftVariants);
            if (up && right) return SelectVariant(position, innerFloorUpRight, innerFloorUpRightVariants);
            if (down && left) return SelectVariant(position, innerFloorDownLeft, innerFloorDownLeftVariants);
            if (down && right) return SelectVariant(position, innerFloorDownRight, innerFloorDownRightVariants);

            if (down) return SelectVariant(position, topWall, topWallVariants);
            if (up) return SelectVariant(position, bottomWall, bottomWallVariants);
            if (right) return SelectVariant(position, leftWall, leftWallVariants);
            if (left) return SelectVariant(position, rightWall, rightWallVariants);

            if (HasFloor(position + Vector3Int.down + Vector3Int.right, wallTilemap, floorTilemap))
                return SelectVariant(position, outerTopLeft, outerTopLeftVariants);
            if (HasFloor(position + Vector3Int.down + Vector3Int.left, wallTilemap, floorTilemap))
                return SelectVariant(position, outerTopRight, outerTopRightVariants);
            if (HasFloor(position + Vector3Int.up + Vector3Int.right, wallTilemap, floorTilemap))
                return SelectVariant(position, outerBottomLeft, outerBottomLeftVariants);
            if (HasFloor(position + Vector3Int.up + Vector3Int.left, wallTilemap, floorTilemap))
                return SelectVariant(position, outerBottomRight, outerBottomRightVariants);

            // No floor in the surrounding eight cells means this is the outer darkness.
            return null;
        }

        private static T SelectVariant<T>(Vector3Int position, T fallback, T[] variants) where T : Object
        {
            if (variants == null || variants.Length == 0)
                return fallback;

            int validCount = 0;
            for (int i = 0; i < variants.Length; i++)
            {
                if (IsUsableVariant(variants[i]))
                    validCount++;
            }

            if (validCount == 0)
                return fallback;

            uint hash = GetPositionHash(position, 0);
            int selected = (int)(hash % (uint)validCount);
            for (int i = 0; i < variants.Length; i++)
            {
                if (!IsUsableVariant(variants[i]))
                    continue;

                if (selected == 0)
                    return variants[i];

                selected--;
            }

            return fallback;
        }

        private static uint GetPositionHash(Vector3Int position, uint seed)
        {
            // A stable coordinate hash keeps refreshes consistent without changing Unity's random state.
            unchecked
            {
                uint hash = (uint)position.x * 0x8DA6B343u;
                hash ^= (uint)position.y * 0xD8163841u;
                hash ^= (uint)position.z * 0xCB1AB31Fu;
                hash ^= seed;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                hash *= 0x846CA68Bu;
                hash ^= hash >> 16;
                return hash;
            }
        }

        private static bool IsUsableVariant(Object variant)
        {
            if (variant == null || variant is FloorAwareWallRuleTile)
                return false;

            if (variant is AnimatedTile animatedTile)
                return animatedTile.m_AnimatedSprites != null && animatedTile.m_AnimatedSprites.Length > 0;

            return true;
        }

        private static bool HasFloor(Vector3Int wallCell, Tilemap wallTilemap, Tilemap floorTilemap)
        {
            Vector3 worldCenter = wallTilemap.GetCellCenterWorld(wallCell);
            return floorTilemap.HasTile(floorTilemap.WorldToCell(worldCenter));
        }
    }
}

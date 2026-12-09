using UnityEngine;
using UnityEngine.Tilemaps;

namespace Nytherion.Data.ScriptableObjects.Dungeon
{
    [CreateAssetMenu(fileName = "FloorSurfaceStyle", menuName = "Procedural Generation/Floor Surface Style")]
    public sealed class FloorSurfaceStyle : ScriptableObject
    {
        [Tooltip("Quiet stone variants. Repeat entries to give a variant more weight.")]
        public TileBase[] baseTiles;
        [Tooltip("Nine-slice paving: bottom-left, bottom, bottom-right, left, center, right, top-left, top, top-right.")]
        public TileBase[] pavingTiles;
        public TileBase[] ornatePavingTiles;
        [Tooltip("Four-by-four stone slab pattern, bottom row first.")]
        public TileBase[] slabTiles;
        [Tooltip("Two-by-two cobblestone pattern, bottom row first.")]
        public TileBase[] cobbleTiles;
        [Tooltip("Two-by-two central mosaic and surrounding small rosettes.")]
        public TileBase[] mosaicCenterTiles;
        public TileBase[] mosaicRosetteTiles;
        public TileBase[] diamondTiles;
        public Color materialTint = new Color(0.94f, 0.96f, 1f, 1f);
        public Color mosaicTint = new Color(0.9f, 0.94f, 1f, 1f);
        public TileBase[] redCarpetTiles;
        public TileBase[] blueCarpetTiles;
        public TileBase[] redCarpetEmblems;
        public TileBase[] blueCarpetEmblems;
        [Tooltip("Nine-slice pool shore and water tiles. Every tile must use a full Grid collider.")]
        public TileBase[] waterTiles;
        [Range(0f, 1f)] public float waterPoolChance = 0.7f;
        public Color ornatePavingTint = new Color(0.92f, 0.95f, 1f, 0.85f);
        public Color redCarpetTint = new Color(0.76f, 0.78f, 0.84f, 1f);
        public Color blueCarpetTint = new Color(0.9f, 0.94f, 1f, 1f);
        public TileBase[] inlayTiles;
        [Tooltip("Small transparent fragments; placed near walls and existing objects.")]
        public TileBase[] debrisTiles;
        public Color pavingTint = new Color(0.94f, 0.96f, 1f, 0.55f);
        public Color inlayTint = new Color(0.87f, 0.91f, 1f, 0.7f);
        public Color debrisTint = new Color(0.76f, 0.80f, 0.88f, 1f);
        [Range(0.7f, 1f)] public float edgeBrightness = 0.92f;
        [Range(0f, 0.3f)] public float debrisDensity = 0.14f;
        public int seed = 713;

        public bool IsUsable => baseTiles != null && baseTiles.Length > 0 &&
            System.Array.Exists(baseTiles, tile => tile != null);
    }
}

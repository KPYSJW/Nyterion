using UnityEngine;
using UnityEngine.Tilemaps;

namespace Nytherion.Data.ScriptableObjects.Dungeon
{
    [CreateAssetMenu(fileName = "Stage3FloorStyle", menuName = "Procedural Generation/Stage 3 Floor Style")]
    public sealed class Stage3FloorStyle : ScriptableObject
    {
        public TileBase baseTile;
        [Tooltip("256 neighbor masks: N, E, S, W, NE, SE, SW, NW. Equivalent masks share one of 47 tiles.")]
        public TileBase[] grassTiles;
        public TileBase[] crackedTiles;
        public TileBase[] smallStoneTiles;
        [Tooltip("Bottom-left, bottom-right, top-left, top-right. Painted as one complete 2x2 cluster.")]
        public TileBase[] largeStoneTiles;
        [Tooltip("Bottom row first. Each dark panel is exactly 3x3 visual cells.")]
        public TileBase[] darkPanelTiles;
        [Tooltip("Complete grass tufts, pots and vine motifs, placed once without forced repetition.")]
        public FloorDecorationPattern[] decorations;
        [Range(0f, 0.1f)] public float decorationDensity = 0.018f;
        [Range(0.4f, 0.8f)] public float grassThreshold = 0.62f;
        [Range(0f, 1f)] public float crackDensity = 0.3f;
        [Range(0f, 0.1f)] public float stoneDensity = 0.025f;
        public int seed = 3173;

        public bool IsUsable => baseTile != null && grassTiles != null && grassTiles.Length == 256 &&
            System.Array.TrueForAll(grassTiles, tile => tile != null);
    }
}

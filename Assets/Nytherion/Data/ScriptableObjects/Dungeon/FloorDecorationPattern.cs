using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Nytherion.Data.ScriptableObjects.Dungeon
{
    [CreateAssetMenu(fileName = "FloorDecoration", menuName = "Procedural Generation/Floor Decoration Pattern")]
    public class FloorDecorationPattern : ScriptableObject
    {
        [Tooltip("Width and height in cells. Examples: 1x1, 2x2, or 1x4.")]
        public Vector2Int size = Vector2Int.one;

        [Tooltip("Fill every cell, starting at the bottom-left and moving right, then up to the next row. A 2x2 pattern uses: bottom-left, bottom-right, top-left, top-right.")]
        public TileBase[] tiles = new TileBase[1];

        public bool IsComplete => size.x > 0 && size.y > 0 &&
            tiles != null && (long)size.x * size.y == tiles.Length &&
            tiles.All(tile => tile != null);
    }
}

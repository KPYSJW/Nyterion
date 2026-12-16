using System.Collections.Generic;
using System.Linq;
using Nytherion.Data.ScriptableObjects.Dungeon;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Nytherion.GamePlay.Dungeon
{
    internal static class Stage3FloorPainter
    {
        public static void Paint(Tilemap floor, Tilemap details, Stage3FloorStyle style,
            IEnumerable<Vector2Int> logicalFloor, IEnumerable<Vector2Int> logicalBlocked, int subdivisions)
        {
            if (style == null || !style.IsUsable || logicalFloor == null || details == null) return;
            HashSet<Vector2Int> cells = Expand(logicalFloor, subdivisions);
            HashSet<Vector2Int> blocked = Expand(logicalBlocked, subdivisions);
            var plan = Stage3FloorLayout.Build(cells, blocked, style.seed,
                style.grassThreshold, style.crackDensity, style.stoneDensity);
            details.ClearAllTiles();
            foreach (Vector2Int cell in cells) Put(floor, cell, style.baseTile);
            foreach (Vector2Int cell in plan.cracks)
                Put(floor, cell, Choose(style.crackedTiles, cell, style.seed));
            foreach (Vector2Int cell in plan.grass)
                Put(floor, cell, style.grassTiles[Stage3FloorLayout.GrassMask(plan.grass, cell)]);
            if (Complete(style.darkPanelTiles, 9))
                foreach (Vector2Int anchor in plan.darkPanels)
                    for (int y = 0; y < 3; y++)
                        for (int x = 0; x < 3; x++)
                            Put(floor, anchor + new Vector2Int(x, y), style.darkPanelTiles[y * 3 + x]);
            if (Complete(style.largeStoneTiles, 4))
                foreach (Vector2Int anchor in plan.largeStones)
                    for (int y = 0; y < 2; y++)
                        for (int x = 0; x < 2; x++)
                            Put(details, anchor + new Vector2Int(x, y), style.largeStoneTiles[y * 2 + x]);
            foreach (Vector2Int cell in plan.smallStones)
                Put(details, cell, Choose(style.smallStoneTiles, cell, style.seed));
            PaintDecorations(details, style, cells, blocked, plan);
        }

        private static void PaintDecorations(Tilemap details, Stage3FloorStyle style,
            HashSet<Vector2Int> floor, HashSet<Vector2Int> blocked, Stage3FloorLayout plan)
        {
            FloorDecorationPattern[] patterns = style.decorations?
                .Where(pattern => pattern != null && pattern.IsComplete).ToArray();
            if (patterns == null || patterns.Length == 0) return;
            var occupied = new HashSet<Vector2Int>(plan.smallStones);
            foreach (Vector2Int anchor in plan.largeStones)
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++) occupied.Add(anchor + new Vector2Int(x, y));
            foreach (Vector2Int anchor in plan.darkPanels)
                for (int y = 0; y < 3; y++)
                    for (int x = 0; x < 3; x++) occupied.Add(anchor + new Vector2Int(x, y));
            var placements = Stage3DecorationLayout.Build(floor, blocked, occupied,
                patterns.Select(pattern => pattern.size.x).ToArray(), patterns.Select(pattern => pattern.size.y).ToArray(),
                style.seed, style.decorationDensity);
            foreach (var placement in placements)
            {
                FloorDecorationPattern pattern = patterns[placement.patternIndex];
                for (int y = 0; y < pattern.size.y; y++)
                    for (int x = 0; x < pattern.size.x; x++)
                        Put(details, placement.anchor + new Vector2Int(x, y), pattern.tiles[y * pattern.size.x + x]);
            }
        }

        private static HashSet<Vector2Int> Expand(IEnumerable<Vector2Int> source, int subdivisions)
        {
            var cells = new HashSet<Vector2Int>();
            if (source == null) return cells;
            foreach (Vector2Int cell in source)
                for (int y = 0; y < subdivisions; y++)
                    for (int x = 0; x < subdivisions; x++)
                        cells.Add(cell * subdivisions + new Vector2Int(x, y));
            return cells;
        }

        private static bool Complete(TileBase[] tiles, int size) => tiles != null && tiles.Length == size &&
            System.Array.TrueForAll(tiles, tile => tile != null);

        private static TileBase Choose(TileBase[] tiles, Vector2Int cell, int seed) =>
            tiles != null && tiles.Length > 0 ? tiles[Stage3FloorLayout.Hash(cell.x, cell.y, (uint)seed) % (uint)tiles.Length] : null;

        private static void Put(Tilemap map, Vector2Int cell, TileBase tile)
        {
            if (tile == null) return;
            Vector3Int target = (Vector3Int)cell;
            map.SetTile(target, tile);
            map.RemoveTileFlags(target, TileFlags.LockTransform | TileFlags.LockColor);
            map.SetTransformMatrix(target, Matrix4x4.identity);
            map.SetColor(target, Color.white);
        }
    }
}

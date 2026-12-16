using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    // Places complete motifs once, on the visual half-cell grid, independently of rendering.
    internal static class Stage3DecorationLayout
    {
        internal readonly struct Placement
        {
            public readonly Vector2Int anchor;
            public readonly int patternIndex;
            public Placement(Vector2Int anchor, int patternIndex)
            {
                this.anchor = anchor;
                this.patternIndex = patternIndex;
            }
        }

        public static List<Placement> Build(HashSet<Vector2Int> floor, HashSet<Vector2Int> blocked,
            HashSet<Vector2Int> occupied, int[] widths, int[] heights, int seed, float density)
        {
            var result = new List<Placement>();
            if (floor == null || floor.Count == 0 || widths == null || heights == null ||
                widths.Length == 0 || widths.Length != heights.Length || density <= 0) return result;
            var reserved = blocked != null ? new HashSet<Vector2Int>(blocked) : new HashSet<Vector2Int>();
            if (occupied != null) reserved.UnionWith(occupied);
            var anchors = new List<Vector2Int>(floor);
            uint salt = unchecked((uint)seed ^ 0x45D9F3Bu);
            anchors.Sort((a, b) => {
                int hash = Stage3FloorLayout.Hash(a.x, a.y, salt).CompareTo(Stage3FloorLayout.Hash(b.x, b.y, salt));
                return hash != 0 ? hash : a.y == b.y ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);
            });
            int desired = Math.Min(floor.Count, (int)Math.Ceiling(floor.Count * Math.Max(0, Math.Min(0.1, density))));
            foreach (Vector2Int anchor in anchors)
            {
                if (result.Count >= desired) break;
                if (reserved.Contains(anchor)) continue;
                int first = (int)((Stage3FloorLayout.Hash(anchor.x / 4, anchor.y / 4, salt) + (uint)result.Count) % (uint)widths.Length);
                for (int attempt = 0; attempt < widths.Length; attempt++)
                {
                    int index = (first + attempt) % widths.Length;
                    int width = widths[index], height = heights[index];
                    if (width <= 0 || height <= 0) continue;
                    bool fits = true;
                    for (int y = 0; y < height && fits; y++)
                        for (int x = 0; x < width; x++)
                        {
                            Vector2Int cell = anchor + new Vector2Int(x, y);
                            if (!floor.Contains(cell) || reserved.Contains(cell) ||
                                !floor.Contains(cell + Vector2Int.up) || !floor.Contains(cell + Vector2Int.down) ||
                                !floor.Contains(cell + Vector2Int.left) || !floor.Contains(cell + Vector2Int.right))
                            { fits = false; break; }
                        }
                    if (!fits) continue;
                    result.Add(new Placement(anchor, index));
                    for (int y = -1; y <= height; y++)
                        for (int x = -1; x <= width; x++) reserved.Add(anchor + new Vector2Int(x, y));
                    break;
                }
            }
            return result;
        }
    }
}

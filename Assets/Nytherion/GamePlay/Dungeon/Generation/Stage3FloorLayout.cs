using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    // A deterministic visual-only plan on the PPU-32 grid. Never changes walkability.
    internal sealed class Stage3FloorLayout
    {
        public readonly HashSet<Vector2Int> grass = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> cracks = new HashSet<Vector2Int>();
        public readonly List<Vector2Int> darkPanels = new List<Vector2Int>();
        public readonly List<Vector2Int> largeStones = new List<Vector2Int>();
        public readonly List<Vector2Int> smallStones = new List<Vector2Int>();

        public static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint value = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u ^ seed;
                value ^= value >> 16; value *= 0x7FEB352Du; value ^= value >> 15;
                return value;
            }
        }

        private static double Noise(Vector2Int cell, double scale, uint seed)
        {
            double x = cell.x / scale, y = cell.y / scale;
            int left = (int)Math.Floor(x), bottom = (int)Math.Floor(y);
            double tx = x - left, ty = y - bottom;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            double a = (Hash(left, bottom, seed) & 0xFFFFFFu) / 16777216.0;
            double b = (Hash(left + 1, bottom, seed) & 0xFFFFFFu) / 16777216.0;
            double c = (Hash(left, bottom + 1, seed) & 0xFFFFFFu) / 16777216.0;
            double d = (Hash(left + 1, bottom + 1, seed) & 0xFFFFFFu) / 16777216.0;
            return (a + (b - a) * tx) * (1 - ty) + (c + (d - c) * tx) * ty;
        }

        public static Stage3FloorLayout Build(HashSet<Vector2Int> floor, HashSet<Vector2Int> blocked,
            int seed, float grassThreshold, float crackDensity, float stoneDensity)
        {
            var result = new Stage3FloorLayout();
            if (floor == null || floor.Count == 0) return result;
            var available = new HashSet<Vector2Int>();
            var ordered = new List<Vector2Int>(floor);
            ordered.Sort((a, b) => a.y == b.y ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            foreach (Vector2Int cell in ordered)
                if ((blocked == null || !blocked.Contains(cell)) &&
                    floor.Contains(cell + Vector2Int.up) && floor.Contains(cell + Vector2Int.down) &&
                    floor.Contains(cell + Vector2Int.left) && floor.Contains(cell + Vector2Int.right)) available.Add(cell);

            var candidates = new HashSet<Vector2Int>();
            uint grassSeed = unchecked((uint)seed ^ 0xA511E9B3u);
            foreach (Vector2Int cell in ordered)
                if (available.Contains(cell) && Noise(cell, 7.0, grassSeed) > grassThreshold) candidates.Add(cell);
            // Unions of complete 2x2 pieces remove isolated pixels and thin spikes,
            // while retaining bends, lobes and islands rather than fixed rectangles.
            foreach (Vector2Int cell in ordered)
                if (Fits(candidates, null, cell, 2, 2)) AddRect(result.grass, cell, 2, 2, 0);
            CleanGrass(result.grass, available);

            var reserved = new HashSet<Vector2Int>(result.grass);
            var anchors = new List<Vector2Int>(available);
            uint panelSeed = unchecked((uint)seed ^ 0x63D83595u);
            anchors.Sort((a, b) => {
                int hash = Hash(a.x, a.y, panelSeed).CompareTo(Hash(b.x, b.y, panelSeed));
                return hash != 0 ? hash : a.y == b.y ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);
            });
            int desiredPanels = Math.Max(1, available.Count / 450);
            foreach (Vector2Int anchor in anchors)
            {
                if (result.darkPanels.Count >= desiredPanels) break;
                if (!Fits(available, reserved, anchor, 3, 3)) continue;
                result.darkPanels.Add(anchor);
                AddRect(reserved, anchor, 3, 3, 2);
            }
            int desiredStoneClusters = available.Count / 700;
            foreach (Vector2Int anchor in anchors)
            {
                if (result.largeStones.Count >= desiredStoneClusters) break;
                if (!Fits(available, reserved, anchor, 2, 2)) continue;
                result.largeStones.Add(anchor);
                AddRect(reserved, anchor, 2, 2, 1);
            }
            foreach (Vector2Int cell in ordered)
            {
                if (!available.Contains(cell) || reserved.Contains(cell)) continue;
                if (Noise(cell, 3.5, unchecked((uint)seed ^ 0x94D049BBu)) > 0.5 &&
                    (Hash(cell.x, cell.y, unchecked((uint)seed ^ 0xB5297A4Du)) & 0xFFFFFFu) / 16777216.0 < crackDensity)
                    result.cracks.Add(cell);
                if (Noise(cell, 4.0, unchecked((uint)seed ^ 0xD1B54A35u)) > 0.42 &&
                    (Hash(cell.x, cell.y, unchecked((uint)seed ^ 0x68E31DA4u)) & 0xFFFFFFu) / 16777216.0 < stoneDensity)
                {
                    result.smallStones.Add(cell);
                    AddRect(reserved, cell, 1, 1, 1);
                }
            }
            return result;
        }

        internal static void CleanGrass(HashSet<Vector2Int> grass, HashSet<Vector2Int> allowed)
        {
            Vector2Int[] directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            // Close small stair-step bites simultaneously, without growing into
            // reserved cells or adding thin protrusions to the outside contour.
            for (int pass = 0; pass < 3; pass++)
            {
                var additions = new List<Vector2Int>();
                foreach (Vector2Int cell in allowed)
                {
                    if (grass.Contains(cell)) continue;
                    int cardinal = 0, neighbors = 0;
                    foreach (Vector2Int d in directions) if (grass.Contains(cell + d)) cardinal++;
                    if (cardinal < 2) continue;
                    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
                        if ((x != 0 || y != 0) && grass.Contains(cell + new Vector2Int(x, y))) neighbors++;
                    if (neighbors < 5) continue;
                    bool supported = false;
                    for (int y = -1; y <= 0; y++) for (int x = -1; x <= 0; x++)
                    {
                        bool full = true;
                        for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                        {
                            Vector2Int part = cell + new Vector2Int(x + dx, y + dy);
                            if (part != cell && !grass.Contains(part)) full = false;
                        }
                        supported |= full;
                    }
                    if (supported) additions.Add(cell);
                }
                if (additions.Count == 0) break;
                grass.UnionWith(additions);
            }
            if (grass.Count == 0) return;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (Vector2Int cell in grass)
            {
                minX = Math.Min(minX, cell.x); minY = Math.Min(minY, cell.y);
                maxX = Math.Max(maxX, cell.x); maxY = Math.Max(maxY, cell.y);
            }
            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            for (int y = minY - 1; y <= maxY + 1; y++) for (int x = minX - 1; x <= maxX + 1; x++)
            {
                var first = new Vector2Int(x, y);
                if (grass.Contains(first) || !visited.Add(first)) continue;
                bool enclosed = true, permitted = true;
                var hole = new List<Vector2Int>();
                queue.Enqueue(first);
                while (queue.Count > 0)
                {
                    Vector2Int cell = queue.Dequeue();
                    hole.Add(cell);
                    if (!allowed.Contains(cell)) permitted = false;
                    if (cell.x < minX || cell.x > maxX || cell.y < minY || cell.y > maxY) enclosed = false;
                    foreach (Vector2Int direction in directions)
                    {
                        Vector2Int next = cell + direction;
                        if (next.x < minX - 1 || next.x > maxX + 1 || next.y < minY - 1 || next.y > maxY + 1 ||
                            grass.Contains(next) || !visited.Add(next)) continue;
                        queue.Enqueue(next);
                    }
                }
                if (enclosed && permitted && hole.Count <= 9) grass.UnionWith(hole);
            }
            // Tiny square islands read as stamped tiles rather than vegetation.
            visited.Clear();
            var remove = new List<Vector2Int>();
            foreach (Vector2Int first in grass)
            {
                if (!visited.Add(first)) continue;
                var component = new List<Vector2Int>();
                queue.Enqueue(first);
                while (queue.Count > 0)
                {
                    Vector2Int cell = queue.Dequeue(); component.Add(cell);
                    foreach (Vector2Int direction in directions)
                    {
                        Vector2Int next = cell + direction;
                        if (grass.Contains(next) && visited.Add(next)) queue.Enqueue(next);
                    }
                }
                if (component.Count < 9) remove.AddRange(component);
            }
            grass.ExceptWith(remove);
        }

        private static bool Fits(HashSet<Vector2Int> allowed, HashSet<Vector2Int> occupied,
            Vector2Int anchor, int width, int height)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var cell = anchor + new Vector2Int(x, y);
                    if (!allowed.Contains(cell) || (occupied != null && occupied.Contains(cell))) return false;
                }
            return true;
        }

        private static void AddRect(HashSet<Vector2Int> cells, Vector2Int anchor, int width, int height, int margin)
        {
            for (int y = -margin; y < height + margin; y++)
                for (int x = -margin; x < width + margin; x++) cells.Add(anchor + new Vector2Int(x, y));
        }

        public static int GrassMask(HashSet<Vector2Int> grass, Vector2Int cell)
        {
            int mask = 0;
            if (grass.Contains(cell + Vector2Int.up)) mask |= 1;
            if (grass.Contains(cell + Vector2Int.right)) mask |= 2;
            if (grass.Contains(cell + Vector2Int.down)) mask |= 4;
            if (grass.Contains(cell + Vector2Int.left)) mask |= 8;
            if ((mask & 3) == 3 && grass.Contains(cell + Vector2Int.up + Vector2Int.right)) mask |= 16;
            if ((mask & 6) == 6 && grass.Contains(cell + Vector2Int.down + Vector2Int.right)) mask |= 32;
            if ((mask & 12) == 12 && grass.Contains(cell + Vector2Int.down + Vector2Int.left)) mask |= 64;
            if ((mask & 9) == 9 && grass.Contains(cell + Vector2Int.up + Vector2Int.left)) mask |= 128;
            return mask;
        }
    }
}

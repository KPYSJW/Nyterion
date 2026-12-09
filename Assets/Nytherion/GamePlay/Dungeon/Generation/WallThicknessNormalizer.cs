using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    internal static class WallThicknessNormalizer
    {
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
        };

        public static HashSet<Vector2Int> Normalize(HashSet<Vector2Int> floor, HashSet<Vector2Int> walls)
        {
            var addedFloor = new HashSet<Vector2Int>();
            if (floor.Count == 0 || walls.Count == 0) return addedFloor;
            walls.ExceptWith(floor);
            while (true)
            {
                var thin = new List<Vector2Int>();
                foreach (var cell in walls) if (!IsSupported(cell, walls)) thin.Add(cell);
                if (thin.Count == 0) return addedFloor;
                thin.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
                foreach (var cell in thin)
                {
                    if (!walls.Contains(cell) || IsSupported(cell, walls)) continue;
                    if (TryThicken(cell, floor, walls)) continue;
                    // A neck between existing floor areas cannot be thickened without narrowing a route.
                    // Open it as connected floor instead; never leave an isolated walkable pixel.
                    if (!TouchesFloor(cell, floor))
                    {
                        foreach (var direction in Directions)
                        {
                            var bridge = cell + direction;
                            if (!TouchesFloor(bridge, floor)) continue;
                            AddFloor(bridge, floor, walls, addedFloor);
                            break;
                        }
                    }
                    AddFloor(cell, floor, walls, addedFloor);
                }
            }
        }

        public static bool IsSupported(Vector2Int cell, HashSet<Vector2Int> walls)
        {
            for (int y = -1; y <= 0; y++)
            for (int x = -1; x <= 0; x++)
            {
                var a = cell + new Vector2Int(x, y);
                if (walls.Contains(a) && walls.Contains(a + new Vector2Int(1, 0)) &&
                    walls.Contains(a + new Vector2Int(0, 1)) && walls.Contains(a + new Vector2Int(1, 1))) return true;
            }
            return false;
        }

        private static bool TryThicken(Vector2Int cell, HashSet<Vector2Int> floor, HashSet<Vector2Int> walls)
        {
            var best = new Vector2Int();
            int bestMissing = int.MaxValue;
            for (int y = -1; y <= 0; y++)
            for (int x = -1; x <= 0; x++)
            {
                var origin = cell + new Vector2Int(x, y);
                int missing = 0;
                bool valid = true;
                for (int dy = 0; dy < 2; dy++)
                for (int dx = 0; dx < 2; dx++)
                {
                    var candidate = origin + new Vector2Int(dx, dy);
                    if (floor.Contains(candidate)) valid = false;
                    if (!walls.Contains(candidate)) missing++;
                }
                if (valid && missing < bestMissing) { best = origin; bestMissing = missing; }
            }
            if (bestMissing == int.MaxValue) return false;
            for (int y = 0; y < 2; y++)
            for (int x = 0; x < 2; x++) walls.Add(best + new Vector2Int(x, y));
            return true;
        }

        private static bool TouchesFloor(Vector2Int cell, HashSet<Vector2Int> floor)
        {
            foreach (var direction in Directions) if (floor.Contains(cell + direction)) return true;
            return false;
        }

        private static void AddFloor(Vector2Int cell, HashSet<Vector2Int> floor, HashSet<Vector2Int> walls,
            HashSet<Vector2Int> added)
        {
            walls.Remove(cell);
            if (floor.Add(cell)) added.Add(cell);
        }
    }
}

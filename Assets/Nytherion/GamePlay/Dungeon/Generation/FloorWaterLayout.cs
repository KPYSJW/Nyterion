using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    internal static class FloorWaterLayout
    {
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
        };

        // Reuse enclosed, already impassable islands. Walkable floor, routes and saved geometry
        // are untouched; water tiles replace their wall visuals and retain full wall collision.
        public static HashSet<Vector2Int> SelectPools(IEnumerable<HashSet<Vector2Int>> rooms,
            int seed, float chance)
        {
            var water = new HashSet<Vector2Int>();
            if (rooms == null || chance <= 0f) return water;
            var roomList = new List<HashSet<Vector2Int>>(rooms);
            var allFloor = new HashSet<Vector2Int>();
            foreach (var room in roomList) if (room != null) allFloor.UnionWith(room);
            foreach (var floor in roomList)
            {
                if (floor == null || floor.Count == 0) continue;
                int left = int.MaxValue, right = int.MinValue, bottom = int.MaxValue, top = int.MinValue;
                foreach (var cell in floor)
                {
                    left = Math.Min(left, cell.x); right = Math.Max(right, cell.x);
                    bottom = Math.Min(bottom, cell.y); top = Math.Max(top, cell.y);
                }
                left--; right++; bottom--; top++;
                var visited = new HashSet<Vector2Int>();
                var queue = new Queue<Vector2Int>();
                for (int y = bottom; y <= top; y++)
                for (int x = left; x <= right; x++)
                {
                    var start = new Vector2Int(x, y);
                    if (floor.Contains(start) || !visited.Add(start)) continue;
                    bool exterior = false;
                    int minX = x, minY = y;
                    var island = new HashSet<Vector2Int>(); queue.Enqueue(start);
                    while (queue.Count > 0)
                    {
                        var cell = queue.Dequeue(); island.Add(cell);
                        minX = Math.Min(minX, cell.x); minY = Math.Min(minY, cell.y);
                        if (cell.x == left || cell.x == right || cell.y == bottom || cell.y == top) exterior = true;
                        foreach (var direction in Directions)
                        {
                            var next = cell + direction;
                            if (next.x < left || next.x > right || next.y < bottom || next.y > top ||
                                floor.Contains(next) || !visited.Add(next)) continue;
                            queue.Enqueue(next);
                        }
                    }
                    if (exterior || island.Count < 16 || island.Count > 192 || island.Overlaps(allFloor)) continue;
                    double roll = (FloorSurfaceLayout.Hash(minX, minY, (uint)seed ^ 0xB5297A4Du) & 0xFFFFFFu) / 16777216.0;
                    if (roll < chance) water.UnionWith(island);
                }
            }
            return water;
        }
    }
}

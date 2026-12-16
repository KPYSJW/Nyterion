using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    // The surface plan never edits the walkable floor. It also supplies stable placement on save/load.
    internal sealed class FloorSurfaceLayout
    {
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
        };
        public readonly Dictionary<Vector2Int, int> wallDistances = new Dictionary<Vector2Int, int>();
        public readonly List<RectInt> panels = new List<RectInt>();
        public readonly Dictionary<Vector2Int, int> panelKinds = new Dictionary<Vector2Int, int>();
        public readonly List<Vector2Int> debris = new List<Vector2Int>();

        public static uint Hash(int x, int y, uint seed)
        {
            unchecked
            {
                uint value = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u ^ seed;
                value ^= value >> 16; value *= 0x7FEB352Du; value ^= value >> 15;
                return value;
            }
        }

        public static int PanelKind(RectInt panel, int seed)
        {
            int choice = (int)(Hash(panel.xMin, panel.yMin, (uint)seed ^ 0x7F4A7C15u) % 12);
            return choice < 2 ? choice : choice < 5 ? 2 : choice < 8 ? 3 : choice < 10 ? 4 : 5;
        }

        public static FloorSurfaceLayout Build(HashSet<Vector2Int> floor, HashSet<Vector2Int> blocked,
            int seed, float debrisDensity)
        {
            var result = new FloorSurfaceLayout();
            if (floor == null || floor.Count == 0) return result;
            blocked = blocked ?? new HashSet<Vector2Int>();
            var ordered = new List<Vector2Int>(floor);
            ordered.Sort((a, b) => a.y == b.y ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var queue = new Queue<Vector2Int>();
            foreach (var cell in ordered)
            foreach (var direction in Directions)
                if (!floor.Contains(cell + direction))
                { result.wallDistances[cell] = 1; queue.Enqueue(cell); break; }
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in Directions)
                {
                    var next = cell + direction;
                    if (!floor.Contains(next) || result.wallDistances.ContainsKey(next)) continue;
                    result.wallDistances[next] = result.wallDistances[cell] + 1; queue.Enqueue(next);
                }
            }
            var occupied = new HashSet<Vector2Int>(blocked);
            var visited = new HashSet<Vector2Int>();
            foreach (var start in ordered)
            {
                if (!visited.Add(start)) continue;
                var room = new List<Vector2Int>(); queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue(); room.Add(cell);
                    foreach (var direction in Directions)
                    {
                        var next = cell + direction;
                        if (floor.Contains(next) && visited.Add(next)) queue.Enqueue(next);
                    }
                }
                room.Sort((a, b) => {
                    int distance = result.wallDistances[b].CompareTo(result.wallDistances[a]);
                    if (distance != 0) return distance;
                    int hash = Hash(a.x, a.y, (uint)seed).CompareTo(Hash(b.x, b.y, (uint)seed));
                    return hash != 0 ? hash : a.y == b.y ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y);
                });
                int desired = room.Count >= 620 ? 4 : room.Count >= 360 ? 3 : room.Count >= 160 ? 2 : 0;
                uint theme = Hash(start.x, start.y, (uint)seed ^ 0xD1B54A35u);
                for (int feature = 0; feature < desired; feature++)
                {
                    int kind = feature == 0 ? new[] { 4, 2, 5, 3 }[theme % 4] :
                        feature == 1 ? (theme % 2 == 0 ? 2 : 3) : (int)((theme >> (feature * 3)) % 6);
                    bool placed = false;
                    for (int sizeAttempt = 0; sizeAttempt < 3 && !placed; sizeAttempt++)
                    foreach (var anchor in room)
                    {
                        uint choice = Hash(anchor.x, anchor.y, (uint)seed ^ (uint)(feature * 7919));
                        int width, height;
                        if (kind == 4)
                        { width = sizeAttempt == 0 ? 8 : 6; height = sizeAttempt == 0 ? 8 : 6; }
                        else if (kind == 5)
                        { width = sizeAttempt == 0 ? 8 : 6; height = sizeAttempt == 0 ? 6 : 4; }
                        else if (kind == 2 || kind == 3)
                        {
                            int shape = (int)(choice % 3);
                            width = shape == 0 ? 4 : shape == 1 ? 7 : 3;
                            height = shape == 0 ? 4 : shape == 1 ? 3 : 7;
                            if (sizeAttempt > 0) { width = Math.Min(width, 5); height = Math.Min(height, 5); }
                        }
                        else { width = sizeAttempt == 0 ? 6 : 4; height = sizeAttempt == 0 ? 5 : 4; }
                        int actualKind = kind;
                        // A tight or obstructed room still gets a small focal patch, rather than no composition.
                        if (sizeAttempt == 2 && (kind == 4 || kind == 5)) { width = 4; height = 4; actualKind = 1; }
                        var panel = new RectInt(anchor.x - width / 2, anchor.y - height / 2, width, height);
                        bool fits = true;
                        for (int y = panel.yMin; y < panel.yMax && fits; y++)
                        for (int x = panel.xMin; x < panel.xMax; x++)
                        {
                            var cell = new Vector2Int(x, y);
                            if (!floor.Contains(cell) || occupied.Contains(cell) || result.wallDistances[cell] < 2)
                            { fits = false; break; }
                        }
                        if (!fits) continue;
                        result.panels.Add(panel);
                        result.panelKinds.Add(new Vector2Int(panel.xMin, panel.yMin), actualKind);
                        for (int y = panel.yMin - 2; y < panel.yMax + 2; y++)
                        for (int x = panel.xMin - 2; x < panel.xMax + 2; x++) occupied.Add(new Vector2Int(x, y));
                        placed = true; break;
                    }
                }
            }
            foreach (var cell in ordered)
            {
                if (occupied.Contains(cell)) continue;
                bool nearObject = false;
                for (int y = -2; y <= 2 && !nearObject; y++)
                for (int x = -2; x <= 2; x++)
                    if (blocked.Contains(new Vector2Int(cell.x + x, cell.y + y))) { nearObject = true; break; }
                if (result.wallDistances[cell] > 2 && !nearObject) continue;
                // Patches of rubble have gaps; uniform random confetti makes floors busy everywhere.
                int patchX = (int)Math.Floor(cell.x / 4.0), patchY = (int)Math.Floor(cell.y / 4.0);
                if (Hash(patchX, patchY, (uint)seed ^ 0xA511E9B3u) % 100 >= 65) continue;
                double roll = (Hash(cell.x, cell.y, (uint)seed ^ 0x63D83595u) & 0xFFFFFFu) / 16777216.0;
                if (roll < debrisDensity) result.debris.Add(cell);
            }
            return result;
        }
    }
}

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    internal static class RoomInteriorCarver
    {
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
        };

        public static bool CanAddWithinExtent(HashSet<Vector2Int> floor, RectInt addition, int maximumExtent)
        {
            int minX = addition.xMin;
            int minY = addition.yMin;
            int maxX = addition.xMax;
            int maxY = addition.yMax;
            foreach (var cell in floor)
            {
                minX = Math.Min(minX, cell.x);
                minY = Math.Min(minY, cell.y);
                maxX = Math.Max(maxX, cell.x + 1);
                maxY = Math.Max(maxY, cell.y + 1);
            }
            return maxX - minX <= maximumExtent && maxY - minY <= maximumExtent;
        }

        // A continuous density field grows one connected floor mass. Two-tile sampling gives
        // stepped contours without introducing isolated one-tile wall pixels.
        public static bool CreateOrganicLayout(HashSet<Vector2Int> floor, int maximumExtent, bool withHoles,
            int passageWidth, int maximumFeatures, float removedFraction, System.Random random,
            int minimumFeatures = 0)
        {
            if (floor == null || floor.Count == 0 || random == null || maximumExtent < 20) return false;
            RectInt original = BoundsOf(floor);
            int cells = Math.Min(34, maximumExtent) / 2;
            int passage = Math.Max(4, Math.Min(6, passageWidth));
            for (int attempt = 0; attempt < 96; attempt++)
            {
                double[,] broadNoise = NoiseGrid(5, random), detailNoise = NoiseGrid(9, random);
                double radiusX = cells * (0.46 + random.NextDouble() * 0.10);
                double radiusY = cells * (0.46 + random.NextDouble() * 0.10);
                double center = (cells - 1) * 0.5;
                var allowed = new HashSet<Vector2Int>();
                for (int y = 0; y < cells; y++)
                for (int x = 0; x < cells; x++)
                {
                    double dx = (x - center) / radiusX, dy = (y - center) / radiusY;
                    double density = 0.85 - dx * dx - dy * dy +
                        SampleNoise(broadNoise, x * 3.5 / (cells - 1), y * 3.5 / (cells - 1)) * 1.65 +
                        SampleNoise(detailNoise, x * 7.5 / (cells - 1), y * 7.5 / (cells - 1)) * 0.35;
                    if (density > 0) allowed.Add(new Vector2Int(x, y));
                }
                var seed = new Vector2Int(cells / 2, cells / 2);
                if (!allowed.Contains(seed)) continue;
                var grown = new HashSet<Vector2Int> { seed };
                var queue = new Queue<Vector2Int>(); queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue();
                    foreach (var direction in Directions)
                    {
                        var next = cell + direction;
                        if (allowed.Contains(next) && grown.Add(next)) queue.Enqueue(next);
                    }
                }
                var layout = new HashSet<Vector2Int>();
                foreach (var cell in grown) AddBlock(layout, cell);
                FillEnclosedPockets(layout);
                CompactOutline(layout, passage);
                FillEnclosedPockets(layout);
                if (layout.Count < Math.Max(240, cells * cells * 4 / 3) || !HasBroadRoutes(layout, passage)) continue;
                if (!HasIrregularOutline(layout)) continue;
                if (withHoles && !GrowOrganicIslands(layout, passage, maximumFeatures, removedFraction, random,
                    minimumFeatures)) continue;
                if (!DivideOpenAreas(layout, passage, random)) continue;
                if (!HasIrregularOutline(layout)) continue;
                if (!HasBroadRoutes(layout, passage)) continue;
                if (LargestOpenSquare(layout, 12, out _).width < 8) continue;
                RectInt extent = BoundsOf(layout);
                int dxWorld = original.xMin + original.width / 2 - extent.xMin - extent.width / 2;
                int dyWorld = original.yMin + original.height / 2 - extent.yMin - extent.height / 2;
                floor.Clear();
                foreach (var cell in layout) floor.Add(new Vector2Int(cell.x + dxWorld, cell.y + dyWorld));
                return true;
            }
            return false;
        }

        private static double[,] NoiseGrid(int size, System.Random random)
        {
            var grid = new double[size, size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++) grid[x, y] = random.NextDouble() * 2 - 1;
            return grid;
        }

        private static double SampleNoise(double[,] grid, double x, double y)
        {
            int ix = (int)x, iy = (int)y;
            double tx = x - ix, ty = y - iy;
            tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
            double bottom = grid[ix, iy] * (1 - tx) + grid[ix + 1, iy] * tx;
            double top = grid[ix, iy + 1] * (1 - tx) + grid[ix + 1, iy + 1] * tx;
            return bottom * (1 - ty) + top * ty;
        }

        private static void AddBlock(HashSet<Vector2Int> floor, Vector2Int cell)
        {
            for (int y = 0; y < 2; y++)
            for (int x = 0; x < 2; x++) floor.Add(new Vector2Int(cell.x * 2 + x, cell.y * 2 + y));
        }

        private static bool HasBroadRoutes(HashSet<Vector2Int> floor, int passage)
        {
            if (!IsConnected(floor)) return false;
            var labels = LabelWideFloor(floor, passage);
            var covered = new HashSet<Vector2Int>();
            int firstLabel = -1;
            foreach (var pair in labels)
            {
                if (firstLabel < 0) firstLabel = pair.Value;
                if (pair.Value != firstLabel) return false;
                for (int y = 0; y < passage; y++)
                for (int x = 0; x < passage; x++) covered.Add(pair.Key + new Vector2Int(x, y));
            }
            return covered.SetEquals(floor);
        }

        private static bool HasIrregularOutline(HashSet<Vector2Int> floor)
        {
            RectInt bounds = BoundsOf(floor);
            int corners = 0, deepMissing = 0;
            foreach (var cell in floor)
            foreach (var direction in Directions)
            {
                var tangent = new Vector2Int(-direction.y, direction.x);
                bool a = floor.Contains(cell + direction), b = floor.Contains(cell + tangent);
                if ((!a && !b) || (a && b && !floor.Contains(cell + direction + tangent))) corners++;
            }
            for (int y = bounds.yMin + 6; y < bounds.yMax - 6; y++)
            for (int x = bounds.xMin + 6; x < bounds.xMax - 6; x++)
                if (!floor.Contains(new Vector2Int(x, y))) deepMissing++;
            return corners >= 28 && deepMissing >= 20;
        }

        private static bool GrowOrganicIslands(HashSet<Vector2Int> floor, int passage, int maximumFeatures,
            float removedFraction, System.Random random, int minimumFeatures = 0)
        {
            if (maximumFeatures <= 0) return false;
            int budget = (int)(floor.Count * Math.Max(0.05f, Math.Min(0.35f, removedFraction)));
            RectInt bounds = BoundsOf(floor);
            int count = minimumFeatures > 0
                ? Next(random, Math.Min(minimumFeatures, maximumFeatures), maximumFeatures)
                : Math.Min(maximumFeatures, random.NextDouble() < 0.35 ? 2 : 1);
            int accepted = 0, removed = 0;
            for (int feature = 0; feature < count; feature++)
            {
                var eligible = new HashSet<Vector2Int>();
                for (int y = bounds.yMin / 2; y <= bounds.yMax / 2; y++)
                for (int x = bounds.xMin / 2; x <= bounds.xMax / 2; x++)
                {
                    var cell = new Vector2Int(x, y);
                    if (HasClearance(floor, new RectInt(x * 2, y * 2, 2, 2), passage, null)) eligible.Add(cell);
                }
                if (eligible.Count < 4) break;
                var seeds = new List<Vector2Int>(eligible);
                bool placed = false;
                // Reserve at least four 2x2 blocks per remaining island in denser layouts.
                int remainingBudget = budget - removed - (minimumFeatures > 0 ? (count - feature - 1) * 16 : 0);
                int preferredSize = Next(random, 5, Math.Min(minimumFeatures > 0 ? 14 : 28,
                    Math.Max(5, remainingBudget / 4)));
                bool elongated = random.NextDouble() < 0.65;
                bool horizontal = random.Next(2) == 0;
                for (int attempt = 0; attempt < 96 && !placed; attempt++)
                {
                    int target = Math.Max(4, preferredSize - attempt / 12);
                    var origin = seeds[random.Next(seeds.Count)];
                    var cells = new HashSet<Vector2Int> { origin };
                    while (cells.Count < target)
                    {
                        var frontier = new List<Vector2Int>();
                        foreach (var cell in cells)
                        foreach (var direction in Directions)
                        {
                            var next = cell + direction;
                            if (eligible.Contains(next) && !cells.Contains(next) && !frontier.Contains(next)) frontier.Add(next);
                        }
                        if (frontier.Count == 0) break;
                        var selected = frontier[random.Next(frontier.Count)];
                        if (elongated)
                        {
                            double best = double.MinValue;
                            foreach (var next in frontier)
                            {
                                int along = Math.Abs(horizontal ? next.x - origin.x : next.y - origin.y);
                                int across = Math.Abs(horizontal ? next.y - origin.y : next.x - origin.x);
                                double score = along * 1.4 - across + random.NextDouble() * 3;
                                if (score > best) { best = score; selected = next; }
                            }
                        }
                        cells.Add(selected);
                    }
                    if (cells.Count < 4) continue;
                    RectInt extent = BoundsOf(cells);
                    if (cells.Count == extent.width * extent.height) continue;
                    var cut = new HashSet<Vector2Int>();
                    foreach (var cell in cells) AddBlock(cut, cell);
                    if (removed + cut.Count > budget) continue;
                    floor.ExceptWith(cut);
                    if (!HasBroadRoutes(floor, passage)) { floor.UnionWith(cut); continue; }
                    removed += cut.Count; accepted++; placed = true;
                }
                if (!placed) break;
            }
            return accepted > 0;
        }

        // Measure empty floor, not room bounds: an organic outline can still hide a huge central arena.
        private static RectInt LargestOpenSquare(HashSet<Vector2Int> floor, int threshold, out int openness)
        {
            RectInt bounds = BoundsOf(floor);
            var sizes = new int[bounds.width + 1, bounds.height + 1];
            var largest = new RectInt(bounds.xMin, bounds.yMin, 0, 0);
            openness = 0;
            for (int y = 1; y <= bounds.height; y++)
            for (int x = 1; x <= bounds.width; x++)
            {
                if (!floor.Contains(new Vector2Int(bounds.xMin + x - 1, bounds.yMin + y - 1))) continue;
                int size = 1 + Math.Min(sizes[x - 1, y - 1], Math.Min(sizes[x - 1, y], sizes[x, y - 1]));
                sizes[x, y] = size;
                openness += Math.Max(0, size - threshold);
                if (size > largest.width)
                    largest = new RectInt(bounds.xMin + x - size, bounds.yMin + y - size, size, size);
            }
            return largest;
        }

        private static List<HashSet<Vector2Int>> InteriorIslands(HashSet<Vector2Int> floor)
        {
            var filled = new HashSet<Vector2Int>(floor);
            FillEnclosedPockets(filled);
            filled.ExceptWith(floor);
            return Components(filled);
        }

        private static bool DivideOpenAreas(HashSet<Vector2Int> floor, int passage, System.Random random)
        {
            int threshold = Math.Max(12, passage * 2 + 2);
            int minimumFloor = Math.Max(280, floor.Count * 3 / 5);
            int islandCount = InteriorIslands(floor).Count;
            for (int feature = 0; feature < 6; feature++)
            {
                RectInt square = LargestOpenSquare(floor, threshold, out int openness);
                if (square.width <= threshold) return true;
                bool accepted = false;
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    var direction = Directions[(attempt + random.Next(4)) % 4];
                    var tangent = new Vector2Int(-direction.y, direction.x);
                    var position = new Vector2Int((square.xMin + square.width / 2) / 2,
                        (square.yMin + square.height / 2) / 2);
                    var cut = new HashSet<Vector2Int>();
                    int thickness = random.NextDouble() < 0.3 ? 3 : 2;
                    // Start inside the empty arena and grow a winding wall back to the exterior.
                    for (int step = 0; step < 24; step++)
                    {
                        bool touchesFloor = false;
                        for (int y = 0; y < thickness; y++)
                        for (int x = 0; x < thickness; x++)
                        {
                            var block = new Vector2Int(position.x + x - thickness / 2, position.y + y - thickness / 2);
                            AddBlock(cut, block);
                            for (int by = 0; by < 2; by++)
                            for (int bx = 0; bx < 2; bx++)
                                if (floor.Contains(new Vector2Int(block.x * 2 + bx, block.y * 2 + by))) touchesFloor = true;
                        }
                        if (!touchesFloor) break;
                        position += direction;
                        if (step > 0 && step % 3 == 0 && random.NextDouble() < 0.6)
                        {
                            int drift = random.Next(2) == 0 ? -1 : 1;
                            position += new Vector2Int(tangent.x * drift, tangent.y * drift);
                        }
                    }
                    var candidate = new HashSet<Vector2Int>(floor);
                    candidate.ExceptWith(cut);
                    if (candidate.Count < minimumFloor || !IsConnected(candidate)) continue;
                    // Remove only unsupported fringe pixels; never discard a separated combat area.
                    candidate.IntersectWith(WideCoverage(candidate, passage));
                    TrimTerminalFloor(candidate);
                    if (candidate.Count < minimumFloor || !HasBroadRoutes(candidate, passage)) continue;
                    var islands = InteriorIslands(candidate);
                    if (islands.Count != islandCount) continue;
                    bool invalidIsland = false;
                    foreach (var island in islands)
                    {
                        RectInt extent = BoundsOf(island);
                        if (island.Count == extent.width * extent.height || !HasThickVoid(island, candidate)) invalidIsland = true;
                    }
                    if (invalidIsland) continue;
                    LargestOpenSquare(candidate, threshold, out int remainingOpenness);
                    if (remainingOpenness >= openness) continue;
                    floor.IntersectWith(candidate);
                    accepted = true;
                    break;
                }
                if (!accepted) return false;
            }
            return LargestOpenSquare(floor, threshold, out _).width <= threshold;
        }

        private static void TrimTerminalFloor(HashSet<Vector2Int> floor)
        {
            var fringe = new HashSet<Vector2Int>(floor);
            fringe.ExceptWith(WideCoverage(floor, 8));
            foreach (var component in Components(fringe))
            {
                floor.ExceptWith(component);
                if (!IsConnected(floor) || !HasThickVoid(component, floor)) floor.UnionWith(component);
            }
        }

        public static void ReserveOrganicPassages(HashSet<Vector2Int> floor, HashSet<Vector2Int> reserved)
        {
            var narrow = new HashSet<Vector2Int>(floor);
            narrow.ExceptWith(WideCoverage(floor, 7));
            foreach (var cell in narrow)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                var neighbor = new Vector2Int(cell.x + x, cell.y + y);
                if (floor.Contains(neighbor)) reserved.Add(neighbor);
            }
        }

        // Broad overlapping lobes make bends and bays without terminal one-tile fingers.
        public static void AddBroadExtensions(HashSet<Vector2Int> floor, int count, int maximumExtent, System.Random random)
        {
            for (int branch = 0; branch < count; branch++)
            {
                var anchors = new List<Vector2Int>(floor);
                for (int attempt = 0; attempt < 160; attempt++)
                {
                    var anchor = anchors[random.Next(anchors.Count)];
                    var direction = Directions[random.Next(Directions.Length)];
                    if (floor.Contains(anchor + direction)) continue;
                    var tangent = new Vector2Int(-direction.y, direction.x);
                    bool broad = true;
                    for (int depth = 0; depth < 4 && broad; depth++)
                    for (int side = -3; side <= 3; side++)
                        if (!floor.Contains(anchor + new Vector2Int(-direction.x * depth + tangent.x * side,
                            -direction.y * depth + tangent.y * side))) { broad = false; break; }
                    if (!broad) continue;
                    int width = Next(random, 8, 14), height = Next(random, 8, 14);
                    int cx = anchor.x + direction.x * (width / 2 - 2);
                    int cy = anchor.y + direction.y * (height / 2 - 2);
                    var addition = new RectInt(cx - width / 2, cy - height / 2, width, height);
                    if (!CanAddWithinExtent(floor, addition, maximumExtent)) continue;
                    int added = 0;
                    for (int y = addition.yMin; y < addition.yMax; y++)
                    for (int x = addition.xMin; x < addition.xMax; x++)
                        if (!floor.Contains(new Vector2Int(x, y))) added++;
                    if (added < 24) continue;
                    for (int y = addition.yMin; y < addition.yMax; y++)
                    for (int x = addition.xMin; x < addition.xMax; x++) floor.Add(new Vector2Int(x, y));
                    break;
                }
            }
        }

        public static void FillEnclosedPockets(HashSet<Vector2Int> floor)
        {
            if (floor.Count == 0) return;
            var bounds = BoundsOf(floor);
            var outside = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            var start = new Vector2Int(bounds.xMin - 1, bounds.yMin - 1);
            outside.Add(start); queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in Directions)
                {
                    var next = cell + direction;
                    if (next.x < bounds.xMin - 1 || next.x > bounds.xMax || next.y < bounds.yMin - 1 || next.y > bounds.yMax ||
                        floor.Contains(next) || !outside.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }
            for (int y = bounds.yMin; y < bounds.yMax; y++)
            for (int x = bounds.xMin; x < bounds.xMax; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!outside.Contains(cell)) floor.Add(cell);
            }
        }

        public static int Carve(HashSet<Vector2Int> floor, HashSet<Vector2Int> protectedTiles,
            int passageWidth, int maximumFeatures, float removedFraction, System.Random random,
            HashSet<Vector2Int> reservedPassages, int minimumFeatures = 0)
        {
            if (floor == null || floor.Count == 0 || random == null || reservedPassages == null) return 0;
            int passage = Math.Max(3, Math.Min(6, passageWidth));
            if (maximumFeatures <= 0 || !IsConnected(floor)) return 0;
            RectInt bounds = BoundsOf(floor);
            if (bounds.width < passage * 2 + 4 || bounds.height < passage * 2 + 4) return 0;
            int limit = (int)(floor.Count * Math.Max(0.05f, Math.Min(0.35f, removedFraction)));
            var original = new HashSet<Vector2Int>(floor);
            var wideLabels = LabelWideFloor(original, passage);
            var removed = new HashSet<Vector2Int>();
            int target = minimumFeatures > 0
                ? Next(random, Math.Min(minimumFeatures, maximumFeatures), maximumFeatures)
                : Math.Min(maximumFeatures, floor.Count >= 350 ? 2 : 1);
            int accepted = 0;
            int sizeTier = random.Next(3);
            for (int feature = 0; feature < target; feature++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 256; attempt++)
                {
                    // Spend a full retry budget on the chosen tier before falling back.
                    int tier = Math.Max(0, (sizeTier + feature) % 3 - attempt / 96);
                    int minimum = minimumFeatures > 0 ? 4 : tier == 2 ? 10 : tier == 1 ? 7 : 4;
                    int maximum = minimumFeatures > 0 ? 8 : tier == 2 ? 18 : tier == 1 ? 11 : 6;
                    int maxWidth = Math.Min(maximum, bounds.width - passage * 2);
                    int maxHeight = Math.Min(maximum, bounds.height - passage * 2);
                    if (maxWidth < minimum || maxHeight < minimum) continue;
                    int width = Next(random, minimum, maxWidth);
                    int height = Next(random, minimum, maxHeight);
                    var candidate = new RectInt(Next(random, bounds.xMin + passage, bounds.xMax - passage - width),
                        Next(random, bounds.yMin + passage, bounds.yMax - passage - height), width, height);
                    if (!TryIsland(floor, candidate, protectedTiles, passage, random, removed, limit, wideLabels)) continue;
                    placed = true;
                    break;
                }
                // A deterministic small-hole search prevents random retries from spending the entire budget outside.
                if (!placed)
                {
                    for (int y = bounds.yMin + passage; y <= bounds.yMax - passage - 4 && !placed; y++)
                    for (int x = bounds.xMin + passage; x <= bounds.xMax - passage - 4; x++)
                        if (TryIsland(floor, new RectInt(x, y, 4, 4), protectedTiles, passage, random, removed, limit, wideLabels))
                        { placed = true; break; }
                }
                if (!placed) break;
                accepted++;
            }
            PruneDeadEnds(floor, protectedTiles, passage);
            foreach (var cell in removed)
            for (int y = -passage; y <= passage; y++)
            for (int x = -passage; x <= passage; x++)
            {
                var neighbor = cell + new Vector2Int(x, y);
                if (floor.Contains(neighbor)) reservedPassages.Add(neighbor);
            }
            return accepted;
        }

        private static bool TryIsland(HashSet<Vector2Int> floor, RectInt candidate, HashSet<Vector2Int> protectedTiles,
            int passage, System.Random random, HashSet<Vector2Int> removed, int limit, Dictionary<Vector2Int, int> wideLabels)
        {
            if (!HasClearance(floor, candidate, passage, protectedTiles)) return false;
            var cells = ShapedIsland(candidate, random);
            if (cells.Count == 0) return false;
            RectInt extent = BoundsOf(cells);
            if (cells.Count == extent.width * extent.height) return false;
            return TryCut(floor, cells, removed, limit, wideLabels, passage);
        }

        // Remove thin outer tails before portals are chosen. Keep the largest broad combat area.
        public static void CompactOutline(HashSet<Vector2Int> floor, int passage)
        {
            if (floor == null || floor.Count == 0) return;
            passage = Math.Max(3, Math.Min(6, passage));
            var labels = LabelWideFloor(floor, passage);
            var counts = new Dictionary<int, int>();
            int largest = -1, largestCount = 0;
            foreach (var pair in labels)
            {
                counts.TryGetValue(pair.Value, out int count);
                counts[pair.Value] = ++count;
                if (count > largestCount) { largestCount = count; largest = pair.Value; }
            }
            var keep = new HashSet<Vector2Int>();
            foreach (var pair in labels)
            {
                if (pair.Value != largest) continue;
                for (int y = 0; y < passage; y++)
                for (int x = 0; x < passage; x++) keep.Add(pair.Key + new Vector2Int(x, y));
            }
            if (keep.Count >= 64)
            {
                floor.IntersectWith(keep);
                // A four-cell-wide terminal finger still has no combat space. Trim it before
                // portal selection, while preserving narrow connectors between useful areas.
                PruneDeadEnds(floor, null, Math.Max(6, passage + 2));
            }
        }

        // Unlike the old wide-route check, this also examines floor pixels outside every broad route.
        public static int PruneDeadEnds(HashSet<Vector2Int> floor, HashSet<Vector2Int> protectedTiles, int passage)
        {
            var narrow = new HashSet<Vector2Int>(floor);
            narrow.ExceptWith(WideCoverage(floor, Math.Max(3, Math.Min(6, passage))));
            int removed = 0;
            foreach (var component in Components(narrow))
            {
                if (protectedTiles != null && component.Overlaps(protectedTiles)) continue;
                floor.ExceptWith(component);
                if (!IsConnected(floor) || !HasThickVoid(component, floor)) { floor.UnionWith(component); continue; }
                removed += component.Count;
            }
            return removed;
        }

        private static bool HasThickVoid(HashSet<Vector2Int> removed, HashSet<Vector2Int> floor)
        {
            foreach (var cell in removed)
            {
                bool supported = false;
                for (int y = -1; y <= 0 && !supported; y++)
                for (int x = -1; x <= 0; x++)
                {
                    var a = cell + new Vector2Int(x, y);
                    if (!floor.Contains(a) && !floor.Contains(a + new Vector2Int(1, 0)) &&
                        !floor.Contains(a + new Vector2Int(0, 1)) && !floor.Contains(a + new Vector2Int(1, 1)))
                    { supported = true; break; }
                }
                if (!supported) return false;
            }
            return true;
        }

        private static HashSet<Vector2Int> WideCoverage(HashSet<Vector2Int> floor, int passage)
        {
            var covered = new HashSet<Vector2Int>();
            foreach (var pair in LabelWideFloor(floor, passage))
            for (int y = 0; y < passage; y++)
            for (int x = 0; x < passage; x++) covered.Add(pair.Key + new Vector2Int(x, y));
            return covered;
        }

        private static List<HashSet<Vector2Int>> Components(HashSet<Vector2Int> cells)
        {
            var unseen = new HashSet<Vector2Int>(cells);
            var result = new List<HashSet<Vector2Int>>();
            var queue = new Queue<Vector2Int>();
            foreach (var start in cells)
            {
                if (!unseen.Remove(start)) continue;
                var component = new HashSet<Vector2Int> { start };
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue();
                    foreach (var direction in Directions)
                    {
                        var next = cell + direction;
                        if (!unseen.Remove(next)) continue;
                        component.Add(next); queue.Enqueue(next);
                    }
                }
                result.Add(component);
            }
            return result;
        }
        private static HashSet<Vector2Int> ShapedIsland(RectInt bounds, System.Random random)
        {
            var cells = new HashSet<Vector2Int>();
            int shape = random.Next(3);
            bool flipX = random.Next(2) == 0;
            bool flipY = random.Next(2) == 0;
            for (int y = 0; y < bounds.height; y++)
            for (int x = 0; x < bounds.width; x++)
            {
                int arm = Math.Max(2, Math.Min(bounds.width, bounds.height) / 3);
                bool notch = x >= arm && y >= arm;
                if (shape == 1 && bounds.height >= arm * 2 + 4) notch = x >= arm && y >= arm && y < bounds.height - arm;
                if (shape == 2 && bounds.width >= 6 && bounds.height >= 6)
                    notch = (x < 2 && y >= bounds.height - 2) || (x >= bounds.width - 2 && y < 2);
                if (notch) continue;
                cells.Add(new Vector2Int(bounds.xMin + (flipX ? bounds.width - 1 - x : x),
                    bounds.yMin + (flipY ? bounds.height - 1 - y : y)));
            }
            return SolidCuts(cells);
        }

        private static RectInt BoundsOf(HashSet<Vector2Int> floor)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            foreach (var cell in floor)
            {
                minX = Math.Min(minX, cell.x); minY = Math.Min(minY, cell.y);
                maxX = Math.Max(maxX, cell.x); maxY = Math.Max(maxY, cell.y);
            }
            return new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }

        private static HashSet<Vector2Int> SolidCuts(HashSet<Vector2Int> cells)
        {
            var solid = new HashSet<Vector2Int>();
            foreach (var cell in cells)
            for (int y = -1; y <= 0; y++)
            for (int x = -1; x <= 0; x++)
            {
                var a = cell + new Vector2Int(x, y);
                var b = a + new Vector2Int(1, 0);
                var c = a + new Vector2Int(0, 1);
                var d = a + new Vector2Int(1, 1);
                if (!cells.Contains(a) || !cells.Contains(b) || !cells.Contains(c) || !cells.Contains(d)) continue;
                solid.Add(a); solid.Add(b); solid.Add(c); solid.Add(d);
            }
            return solid;
        }

        private static bool TryCut(HashSet<Vector2Int> floor, HashSet<Vector2Int> cuts, HashSet<Vector2Int> removed,
            int limit, Dictionary<Vector2Int, int> originalWideLabels, int passage)
        {
            if (cuts.Count == 0 || cuts.Count + removed.Count > limit) return false;
            floor.ExceptWith(cuts);
            if (!IsConnected(floor) || !PreservesWideRoutes(floor, originalWideLabels, passage))
            {
                floor.UnionWith(cuts);
                return false;
            }
            removed.UnionWith(cuts);
            return true;
        }

        private static Dictionary<Vector2Int, int> LabelWideFloor(HashSet<Vector2Int> floor, int passage)
        {
            var anchors = new HashSet<Vector2Int>();
            foreach (var cell in floor)
            {
                bool valid = true;
                for (int y = 0; y < passage && valid; y++)
                for (int x = 0; x < passage; x++)
                    if (!floor.Contains(cell + new Vector2Int(x, y))) { valid = false; break; }
                if (valid) anchors.Add(cell);
            }
            var labels = new Dictionary<Vector2Int, int>();
            var queue = new Queue<Vector2Int>();
            int label = 0;
            foreach (var start in anchors)
            {
                if (labels.ContainsKey(start)) continue;
                labels.Add(start, label++);
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var cell = queue.Dequeue();
                    foreach (var direction in Directions)
                    {
                        var next = cell + direction;
                        if (!anchors.Contains(next) || labels.ContainsKey(next)) continue;
                        labels.Add(next, labels[start]); queue.Enqueue(next);
                    }
                }
            }
            return labels;
        }

        private static bool PreservesWideRoutes(HashSet<Vector2Int> floor, Dictionary<Vector2Int, int> original, int passage)
        {
            var remaining = LabelWideFloor(floor, passage);
            if (remaining.Count == 0) return false;
            var oldToNew = new Dictionary<int, int>();
            foreach (var pair in remaining)
            {
                int old = original[pair.Key];
                if (oldToNew.TryGetValue(old, out int label) && label != pair.Value) return false;
                oldToNew[old] = pair.Value;
            }
            return true;
        }

        private static int Next(System.Random random, int minimum, int maximum)
            => random.Next(minimum, Math.Max(minimum, maximum) + 1);

        private static bool HasClearance(HashSet<Vector2Int> floor, RectInt cut, int passage, HashSet<Vector2Int> protectedTiles)
        {
            for (int y = cut.yMin - passage; y < cut.yMax + passage; y++)
            for (int x = cut.xMin - passage; x < cut.xMax + passage; x++)
                if (!floor.Contains(new Vector2Int(x, y))) return false;
            if (protectedTiles != null)
                for (int y = cut.yMin; y < cut.yMax; y++)
                for (int x = cut.xMin; x < cut.xMax; x++)
                    if (protectedTiles.Contains(new Vector2Int(x, y))) return false;
            return true;
        }

        public static bool IsConnected(HashSet<Vector2Int> floor)
        {
            if (floor == null || floor.Count == 0) return false;
            var enumerator = floor.GetEnumerator();
            enumerator.MoveNext();
            var queue = new Queue<Vector2Int>();
            var visited = new HashSet<Vector2Int> { enumerator.Current };
            queue.Enqueue(enumerator.Current);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var direction in Directions)
                {
                    var next = cell + direction;
                    if (floor.Contains(next) && visited.Add(next)) queue.Enqueue(next);
                }
            }
            return visited.Count == floor.Count;
        }
    }
}

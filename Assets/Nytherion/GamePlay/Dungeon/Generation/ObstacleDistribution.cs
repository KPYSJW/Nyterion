using System;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    // Shared by both obstacle groups so crates and fixed props cover a room together.
    internal sealed class ObstacleDistribution
    {
        private readonly int minX;
        private readonly int minY;
        private readonly int width;
        private readonly int height;
        private readonly int columns;
        private readonly int rows;
        private readonly int[] usableArea;
        private readonly int[] placedCount;
        private readonly List<Vector2Int> placed = new List<Vector2Int>();

        public ObstacleDistribution(IEnumerable<Vector2Int> floor, IEnumerable<Vector2Int> usableCells)
        {
            int left = int.MaxValue, bottom = int.MaxValue;
            int right = int.MinValue, top = int.MinValue;
            foreach (Vector2Int cell in floor)
            {
                left = Math.Min(left, cell.x);
                bottom = Math.Min(bottom, cell.y);
                right = Math.Max(right, cell.x);
                top = Math.Max(top, cell.y);
            }
            bool empty = left == int.MaxValue;
            minX = empty ? 0 : left;
            minY = empty ? 0 : bottom;
            width = empty ? 1 : right - left + 1;
            height = empty ? 1 : top - bottom + 1;
            columns = Math.Max(1, Math.Min(3, width / 6));
            rows = Math.Max(1, Math.Min(3, height / 6));
            usableArea = new int[columns * rows];
            placedCount = new int[columns * rows];
            foreach (Vector2Int cell in usableCells) usableArea[Sector(cell)]++;
        }

        private int Sector(Vector2Int cell)
        {
            int x = Math.Max(0, Math.Min(columns - 1, (cell.x - minX) * columns / width));
            int y = Math.Max(0, Math.Min(rows - 1, (cell.y - minY) * rows / height));
            return y * columns + x;
        }

        private double Density(Vector2Int cell)
        {
            int sector = Sector(cell);
            return (double)placedCount[sector] / Math.Max(1, usableArea[sector]);
        }

        private long NearestDistance(Vector2Int cell)
        {
            long nearest = long.MaxValue;
            foreach (Vector2Int other in placed)
            {
                long dx = (long)cell.x - other.x;
                long dy = (long)cell.y - other.y;
                nearest = Math.Min(nearest, dx * dx + dy * dy);
            }
            return nearest;
        }

        public Vector2Int Choose(IReadOnlyList<Vector2Int> candidates, Func<int, int> randomIndex)
        {
            if (candidates == null || candidates.Count == 0)
                throw new ArgumentException("At least one safe placement candidate is required.", nameof(candidates));

            double lowestDensity = double.MaxValue;
            foreach (Vector2Int candidate in candidates)
                lowestDensity = Math.Min(lowestDensity, Density(candidate));

            long farthestDistance = 0;
            var sparseCandidates = new List<Vector2Int>();
            var distances = new List<long>();
            foreach (Vector2Int candidate in candidates)
            {
                if (Density(candidate) > lowestDensity + 1e-10) continue;
                long distance = NearestDistance(candidate);
                sparseCandidates.Add(candidate);
                distances.Add(distance);
                farthestDistance = Math.Max(farthestDistance, distance);
            }

            // Keep some variation instead of producing the same rigid grid of corner points.
            var choices = new List<Vector2Int>();
            double threshold = farthestDistance * 0.8;
            for (int i = 0; i < sparseCandidates.Count; i++)
                if (distances[i] >= threshold) choices.Add(sparseCandidates[i]);
            return choices[randomIndex(choices.Count)];
        }

        public void Register(Vector2Int position)
        {
            placed.Add(position);
            placedCount[Sector(position)]++;
        }
    }
}

using System;
using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Dungeon;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Nytherion.GamePlay.Dungeon
{
    // Keep gameplay, portal and minimap coordinates on the authored one-unit grid.
    // Only these collider-free visual layers use the finer grid.
    internal sealed class SubdividedDungeonTilemaps : IDisposable
    {
        private const float AuthoringPixelsPerUnit = 16f;
        private readonly List<Layer> layers = new List<Layer>();
        private FloorAwareWallRuleTile wallTile;
        private Tilemap visualWalls;

        internal readonly struct DecorationPlacement
        {
            public readonly Vector3Int anchor;
            public readonly FloorDecorationPattern pattern;

            public DecorationPlacement(Vector3Int anchor, FloorDecorationPattern pattern)
            {
                this.anchor = anchor;
                this.pattern = pattern;
            }
        }

        private sealed class Layer
        {
            public Tilemap source;
            public Tilemap visual;
            public GameObject root;
            public TilemapRenderer renderer;
            public bool rendererWasEnabled;
            public readonly Dictionary<Vector3Int, Matrix4x4> transforms = new Dictionary<Vector3Int, Matrix4x4>();
            public readonly Dictionary<Vector3Int, TileFlags> flags = new Dictionary<Vector3Int, TileFlags>();
        }

        public void Build(Tilemap floor, Tilemap walls, RuleTile rule, int subdivisions,
            Tilemap decorations = null, IEnumerable<DecorationPlacement> placements = null,
            Stage3FloorStyle surfaceStyle = null, IEnumerable<Vector2Int> surfaceFloor = null,
            IEnumerable<Vector2Int> surfaceBlocked = null)
        {
            subdivisions = Mathf.Clamp(subdivisions, 1, 2);
            Layer floorLayer = CreateLayer(floor, subdivisions);
            Layer wallLayer = CreateLayer(walls, subdivisions);
            wallTile = rule as FloorAwareWallRuleTile;
            visualWalls = wallLayer.visual;
            // Re-evaluate edges against half-size floor cells instead of repeating
            // the same full-size corner/wall sprite four times.
            if (wallTile != null)
                wallTile.BindFloorTilemap(visualWalls, floorLayer.visual);
            FinishLayer(floorLayer, subdivisions);
            FinishLayer(wallLayer, subdivisions);
            if (decorations != null)
            {
                Layer decorationLayer = CreateLayer(decorations, subdivisions);
                FinishLayer(decorationLayer, subdivisions);
                PlaceDecorationPatterns(decorationLayer, placements, subdivisions);
                Stage3FloorPainter.Paint(floorLayer.visual, decorationLayer.visual, surfaceStyle,
                    surfaceFloor, surfaceBlocked, subdivisions);
            }
        }

        private static void PlaceDecorationPatterns(Layer layer,
            IEnumerable<DecorationPlacement> placements, int subdivisions)
        {
            // Discard the generic 2x2 fill: decorations keep one complete motif
            // per placement, with the surrounding floor visible through this layer.
            layer.visual.ClearAllTiles();
            var covered = new HashSet<Vector3Int>();
            foreach (DecorationPlacement placement in placements ?? Array.Empty<DecorationPlacement>())
            {
                FloorDecorationPattern pattern = placement.pattern;
                if (pattern == null || !pattern.IsComplete) continue;
                Vector3Int origin = new Vector3Int(
                    placement.anchor.x * subdivisions + pattern.size.x * (subdivisions - 1) / 2,
                    placement.anchor.y * subdivisions + pattern.size.y * (subdivisions - 1) / 2,
                    placement.anchor.z);
                for (int y = 0; y < pattern.size.y; y++)
                    for (int x = 0; x < pattern.size.x; x++)
                    {
                        Vector3Int offset = new Vector3Int(x, y, 0);
                        Vector3Int source = placement.anchor + offset;
                        covered.Add(source);
                        PaintDecorationTile(layer, source, origin + offset,
                            pattern.tiles[y * pattern.size.x + x], subdivisions);
                    }
            }
            // Preserve unrecorded single tiles (for example, a styled detail)
            // without introducing copies or dropping their colors/transforms.
            foreach (var entry in layer.transforms)
                if (!covered.Contains(entry.Key))
                    PaintDecorationTile(layer, entry.Key,
                        new Vector3Int(entry.Key.x * subdivisions, entry.Key.y * subdivisions, entry.Key.z),
                        layer.source.GetTile(entry.Key), subdivisions);
        }

        private static void PaintDecorationTile(Layer layer, Vector3Int source, Vector3Int target,
            TileBase tile, int subdivisions)
        {
            layer.visual.SetTile(target, tile);
            Sprite sprite = layer.visual.GetSprite(target);
            float scale = sprite != null ? sprite.pixelsPerUnit / (AuthoringPixelsPerUnit * subdivisions) : 1f;
            layer.visual.RemoveTileFlags(target, TileFlags.LockTransform | TileFlags.LockColor);
            layer.visual.SetTransformMatrix(target, layer.transforms[source] *
                Matrix4x4.Scale(new Vector3(scale, scale, 1f)));
            layer.visual.SetColor(target, layer.source.GetColor(source));
        }

        public static void SubdivideDecorationSprites(Transform details, int subdivisions,
            FloorDecorationPattern[] sourcePatterns)
        {
            subdivisions = Mathf.Clamp(subdivisions, 1, 2);
            if (subdivisions <= 1 || details.childCount == 0) return;
            var cells = new Dictionary<Vector2Int, List<SpriteRenderer>>();
            var positions = new Dictionary<SpriteRenderer, Vector3>();
            Vector3 origin = details.GetChild(0).localPosition;
            foreach (Transform child in details)
            {
                SpriteRenderer sprite = child.GetComponent<SpriteRenderer>();
                if (sprite == null || sprite.sprite == null || child.childCount != 0) continue;
                Vector3 position = child.localPosition;
                Vector2Int cell = Vector2Int.RoundToInt((Vector2)(position - origin));
                if (!cells.TryGetValue(cell, out var sprites)) cells.Add(cell, sprites = new List<SpriteRenderer>());
                sprites.Add(sprite);
                positions.Add(sprite, position);
            }
            var patterns = new List<FloorDecorationPattern>();
            if (sourcePatterns != null)
                foreach (FloorDecorationPattern pattern in sourcePatterns)
                    if (pattern != null && pattern.IsComplete) patterns.Add(pattern);
            patterns.Sort((a, b) => b.tiles.Length.CompareTo(a.tiles.Length));
            var visited = new HashSet<SpriteRenderer>();
            foreach (var entry in positions)
            {
                if (visited.Contains(entry.Key)) continue;
                Vector2Int first = Vector2Int.RoundToInt((Vector2)(entry.Value - origin));
                Vector2Int anchor = first, size = Vector2Int.one;
                List<SpriteRenderer> group = null;
                foreach (FloorDecorationPattern pattern in patterns)
                {
                    for (int i = 0; i < pattern.tiles.Length && group == null; i++)
                    {
                        Vector2Int candidate = first - new Vector2Int(i % pattern.size.x, i / pattern.size.x);
                        var matches = MatchSpritePattern(pattern, candidate, cells, visited);
                        if (matches == null || !matches.Contains(entry.Key)) continue;
                        anchor = candidate;
                        size = pattern.size;
                        group = matches;
                    }
                    if (group != null) break;
                }
                if (group == null) group = new List<SpriteRenderer> { entry.Key };
                // Shrink the motif's internal spacing around its original center;
                // reuse its sprites once, without creating additional instances.
                Vector2 center = (Vector2)origin + (Vector2)anchor + (Vector2)(size - Vector2Int.one) * 0.5f;
                foreach (SpriteRenderer sprite in group)
                {
                    visited.Add(sprite);
                    Vector3 original = positions[sprite];
                    Vector2 position = center + ((Vector2)original - center) / subdivisions;
                    sprite.transform.localPosition = new Vector3(position.x, position.y, original.z);
                }
            }
        }

        private static List<SpriteRenderer> MatchSpritePattern(FloorDecorationPattern pattern, Vector2Int anchor,
            Dictionary<Vector2Int, List<SpriteRenderer>> cells, HashSet<SpriteRenderer> visited)
        {
            var matches = new List<SpriteRenderer>();
            for (int y = 0; y < pattern.size.y; y++)
                for (int x = 0; x < pattern.size.x; x++)
                {
                    Vector2Int cell = anchor + new Vector2Int(x, y);
                    Tile tile = pattern.tiles[y * pattern.size.x + x] as Tile;
                    if (tile == null || !cells.TryGetValue(cell, out var sprites)) return null;
                    SpriteRenderer match = null;
                    foreach (SpriteRenderer sprite in sprites)
                        if (!visited.Contains(sprite) && sprite.sprite == tile.sprite) { match = sprite; break; }
                    if (match == null) return null;
                    matches.Add(match);
                }
            return matches;
        }

        private Layer CreateLayer(Tilemap source, int subdivisions)
        {
            var layer = new Layer { source = source };
            layers.Add(layer);
            layer.root = new GameObject(source.name + " Subdivided Visual Grid", typeof(Grid));
            layer.root.layer = source.gameObject.layer;
            layer.root.transform.SetParent(source.transform, false);
            Grid grid = layer.root.GetComponent<Grid>();
            Grid sourceGrid = source.GetComponentInParent<Grid>();
            if (sourceGrid != null)
            {
                grid.cellSize = sourceGrid.cellSize / subdivisions;
                grid.cellGap = sourceGrid.cellGap / subdivisions;
                grid.cellLayout = sourceGrid.cellLayout;
                grid.cellSwizzle = sourceGrid.cellSwizzle;
            }
            else
                grid.cellSize = Vector3.one / subdivisions;

            GameObject visualObject = new GameObject(source.name + " Subdivided Visuals", typeof(Tilemap), typeof(TilemapRenderer));
            visualObject.layer = source.gameObject.layer;
            visualObject.transform.SetParent(layer.root.transform, false);
            Tilemap visual = visualObject.GetComponent<Tilemap>();
            layer.visual = visual;
            visual.tileAnchor = source.tileAnchor;
            visual.orientation = source.orientation;
            visual.orientationMatrix = source.orientationMatrix;
            visual.color = source.color;
            visual.animationFrameRate = source.animationFrameRate;
            layer.renderer = source.GetComponent<TilemapRenderer>();
            TilemapRenderer renderer = visualObject.GetComponent<TilemapRenderer>();
            if (layer.renderer != null)
            {
                layer.rendererWasEnabled = layer.renderer.enabled;
                renderer.enabled = layer.rendererWasEnabled;
                renderer.sharedMaterials = layer.renderer.sharedMaterials;
                renderer.sortingLayerID = layer.renderer.sortingLayerID;
                renderer.sortingOrder = layer.renderer.sortingOrder;
                renderer.sortOrder = layer.renderer.sortOrder;
                renderer.mode = layer.renderer.mode;
                renderer.maskInteraction = layer.renderer.maskInteraction;
            }

            var positions = new List<Vector3Int>();
            var tiles = new List<TileBase>();
            foreach (Vector3Int cell in source.cellBounds.allPositionsWithin)
            {
                TileBase tile = source.GetTile(cell);
                if (tile == null) continue;
                layer.transforms.Add(cell, source.GetTransformMatrix(cell));
                layer.flags.Add(cell, source.GetTileFlags(cell));
                for (int y = 0; y < subdivisions; y++)
                    for (int x = 0; x < subdivisions; x++)
                    {
                        positions.Add(new Vector3Int(cell.x * subdivisions + x, cell.y * subdivisions + y, cell.z));
                        tiles.Add(tile);
                    }
            }
            visual.SetTiles(positions.ToArray(), tiles.ToArray());
            return layer;
        }

        private static void FinishLayer(Layer layer, int subdivisions)
        {
            layer.visual.RefreshAllTiles();
            foreach (var entry in layer.transforms)
            {
                Vector3Int cell = entry.Key;
                Sprite sourceSprite = layer.source.GetSprite(cell);
                // The imported PPU changes sprite physics shapes too. Compensate
                // on the hidden logical map to preserve its original collisions.
                float sourceScale = sourceSprite != null ? sourceSprite.pixelsPerUnit / AuthoringPixelsPerUnit : 1f;
                layer.source.RemoveTileFlags(cell, TileFlags.LockTransform);
                layer.source.SetTransformMatrix(cell, entry.Value * Matrix4x4.Scale(new Vector3(sourceScale, sourceScale, 1f)));
                Color color = layer.source.GetColor(cell);
                for (int y = 0; y < subdivisions; y++)
                    for (int x = 0; x < subdivisions; x++)
                    {
                        Vector3Int target = new Vector3Int(cell.x * subdivisions + x, cell.y * subdivisions + y, cell.z);
                        Sprite sprite = layer.visual.GetSprite(target);
                        float scale = sprite != null ? sprite.pixelsPerUnit / (AuthoringPixelsPerUnit * subdivisions) : 1f;
                        Matrix4x4 tileTransform = layer.source.GetTile(cell) is RuleTile
                            ? layer.visual.GetTransformMatrix(target) : entry.Value;
                        layer.visual.RemoveTileFlags(target, TileFlags.LockTransform | TileFlags.LockColor);
                        layer.visual.SetTransformMatrix(target, tileTransform * Matrix4x4.Scale(new Vector3(scale, scale, 1f)));
                        layer.visual.SetColor(target, color);
                    }
            }
            if (layer.renderer != null) layer.renderer.enabled = false;
            var collider = layer.source.GetComponent<TilemapCollider2D>();
            if (collider != null && collider.hasTilemapChanges) collider.ProcessTilemapChanges();
        }

        public void Dispose()
        {
            if (wallTile != null) wallTile.UnbindFloorTilemap(visualWalls);
            foreach (Layer layer in layers)
            {
                if (layer.renderer != null) layer.renderer.enabled = layer.rendererWasEnabled;
                if (layer.source != null)
                    foreach (var entry in layer.transforms)
                    {
                        if (!layer.source.HasTile(entry.Key)) continue;
                        layer.source.RemoveTileFlags(entry.Key, TileFlags.LockTransform);
                        layer.source.SetTransformMatrix(entry.Key, entry.Value);
                        layer.source.SetTileFlags(entry.Key, layer.flags[entry.Key]);
                    }
                if (layer.root == null) continue;
                layer.root.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(layer.root);
                else UnityEngine.Object.DestroyImmediate(layer.root);
            }
            layers.Clear();
            wallTile = null;
            visualWalls = null;
        }
    }
}

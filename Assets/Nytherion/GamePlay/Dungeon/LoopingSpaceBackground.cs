using System;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    [DefaultExecutionOrder(10000)]
    [DisallowMultipleComponent]
    public sealed class LoopingSpaceBackground : MonoBehaviour
    {
        [Serializable]
        public sealed class Layer
        {
            public Sprite sprite;
            public Vector2 scrollSpeed;
            [Range(0f, 1f)] public float cameraParallax = 0.05f;
            public Color tint = Color.white;
            public int sortingOrder = -10000;
        }

        [SerializeField] private Material unlitMaterial;
        [SerializeField, Min(0.1f)] private float spriteScale = 2f;
        [SerializeField] private float worldDepth = 5f;
        [SerializeField] private bool snapToSpritePixels = true;
        [SerializeField] private Layer[] layers;

        private sealed class LayerGrid
        {
            public Transform root;
            public SpriteRenderer[] tiles;
            public Vector2 drift;
            public int columns;
            public int rows;
        }

        private Camera viewCamera;
        private LayerGrid[] grids;

        private void LateUpdate()
        {
            if (viewCamera == null || !viewCamera.isActiveAndEnabled)
                viewCamera = Camera.main;

            if (viewCamera == null || !viewCamera.orthographic || layers == null)
                return;

            if (grids == null || grids.Length != layers.Length)
            {
                ReleaseGrids();
                grids = new LayerGrid[layers.Length];
            }

            Vector3 cameraPosition = viewCamera.transform.position;
            transform.SetPositionAndRotation(
                new Vector3(cameraPosition.x, cameraPosition.y, worldDepth),
                Quaternion.identity);

            float height = viewCamera.orthographicSize * 2f;
            // Cover the camera's corners even if its Z rotation changes.
            float diameter = height * Mathf.Sqrt(1f + viewCamera.aspect * viewCamera.aspect);
            float scale = Mathf.Max(0.1f, spriteScale);

            for (int i = 0; i < layers.Length; i++)
            {
                Layer layer = layers[i];
                if (layer == null || layer.sprite == null)
                {
                    if (grids[i] != null) grids[i].root.gameObject.SetActive(false);
                    continue;
                }

                Vector2 size = (Vector2)layer.sprite.bounds.size * scale;
                if (size.x <= 0f || size.y <= 0f) continue;

                int columns = Mathf.CeilToInt(diameter / size.x) + 2;
                int rows = Mathf.CeilToInt(diameter / size.y) + 2;
                LayerGrid grid = grids[i];
                if (grid == null || grid.columns != columns || grid.rows != rows)
                {
                    Vector2 drift = grid != null ? grid.drift : Vector2.zero;
                    if (grid != null)
                    {
                        grid.root.gameObject.SetActive(false);
                        Destroy(grid.root.gameObject);
                    }
                    grid = CreateGrid(i, columns, rows);
                    grid.drift = drift;
                    grids[i] = grid;
                }

                grid.root.gameObject.SetActive(true);
                grid.drift += layer.scrollSpeed * Time.deltaTime;
                grid.drift = new Vector2(
                    Mathf.Repeat(grid.drift.x, size.x),
                    Mathf.Repeat(grid.drift.y, size.y));

                Vector2 offset = grid.drift - (Vector2)cameraPosition * layer.cameraParallax;
                offset = new Vector2(
                    Mathf.Repeat(offset.x + size.x * 0.5f, size.x) - size.x * 0.5f,
                    Mathf.Repeat(offset.y + size.y * 0.5f, size.y) - size.y * 0.5f);

                if (snapToSpritePixels)
                {
                    float pixel = scale / layer.sprite.pixelsPerUnit;
                    offset = new Vector2(
                        Mathf.Round(offset.x / pixel) * pixel,
                        Mathf.Round(offset.y / pixel) * pixel);
                }

                for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    SpriteRenderer tile = grid.tiles[row * columns + column];
                    tile.sprite = layer.sprite;
                    tile.color = layer.tint;
                    tile.sortingOrder = layer.sortingOrder;
                    tile.transform.localScale = Vector3.one * scale;
                    tile.transform.localPosition = new Vector3(
                        (column - (columns - 1) * 0.5f) * size.x + offset.x,
                        (row - (rows - 1) * 0.5f) * size.y + offset.y, 0f);
                }
            }
        }

        private LayerGrid CreateGrid(int index, int columns, int rows)
        {
            var root = new GameObject("SpaceLayer_" + index);
            root.transform.SetParent(transform, false);
            var grid = new LayerGrid
            {
                root = root.transform,
                columns = columns,
                rows = rows,
                tiles = new SpriteRenderer[columns * rows]
            };

            for (int i = 0; i < grid.tiles.Length; i++)
            {
                var tile = new GameObject("Repeat_" + i);
                tile.layer = gameObject.layer;
                tile.transform.SetParent(root.transform, false);
                var renderer = tile.AddComponent<SpriteRenderer>();
                if (unlitMaterial != null) renderer.sharedMaterial = unlitMaterial;
                grid.tiles[i] = renderer;
            }
            return grid;
        }

        private void OnDisable()
        {
            if (grids == null) return;
            foreach (LayerGrid grid in grids)
                if (grid != null && grid.root != null) grid.root.gameObject.SetActive(false);
        }

        private void ReleaseGrids()
        {
            if (grids == null) return;
            foreach (LayerGrid grid in grids)
            {
                if (grid == null || grid.root == null) continue;
                grid.root.gameObject.SetActive(false);
                Destroy(grid.root.gameObject);
            }
            grids = null;
        }
    }
}

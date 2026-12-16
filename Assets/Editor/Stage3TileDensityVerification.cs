using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Nytherion.Data.ScriptableObjects.Dungeon;
using Nytherion.GamePlay.Dungeon;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// Headless check: Unity.exe -batchmode -projectPath ... -executeMethod Stage3TileDensityVerification.Run
public static class Stage3TileDensityVerification
{
    public static void Run()
    {
        GameObject root = null;
        try
        {
            string[] stages = { "Stage3-1DungeonData", "Stage3-2DungeonData", "Stage3-3DungeonData", "Stage3_BossDungeonData" };
            foreach (string stage in stages)
            {
                var data = AssetDatabase.LoadAssetAtPath<DungeonData>("Assets/Nytherion/Data/ScriptableObjects/Stage/" + stage + ".asset");
                Require(data != null && data.tileVisualSubdivisions == 2, stage + " density");
                root = new GameObject("Density Verification", typeof(Grid));
                var visualizer = root.AddComponent<TilemapVisualizer>();
                visualizer.floorTilemap = NewMap(root, "FloorTilemap");
                visualizer.wallTilemap = NewMap(root, "WallTilemap");
                visualizer.ApplyDungeonTiles(data);
                var floor = (from x in Enumerable.Range(-3, 6) from y in Enumerable.Range(-2, 5)
                    select new Vector2Int(x, y)).ToArray();
                var walls = (from x in Enumerable.Range(-4, 8) from y in Enumerable.Range(-3, 7)
                    where x == -4 || x == 3 || y == -3 || y == 3 select new Vector2Int(x, y)).ToArray();
                visualizer.PaintFloorTiles(floor);
                visualizer.PaintWallsWithRuleTile(walls);
                FloorDecorationPattern pattern = data.floorDecorations.First(p => p.size == new Vector2Int(3, 3));
                typeof(TilemapVisualizer).GetMethod("EnsureDecorationTilemap", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(visualizer, null);
                Vector2Int decorationAnchor = new Vector2Int(-3, -2);
                bool placed = (bool)typeof(TilemapVisualizer).GetMethod("TryPlaceDecoration", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(visualizer, new object[] { pattern, decorationAnchor, new HashSet<Vector2Int>(floor) });
                Require(placed, stage + " multi-cell decoration fixture");
                Vector3 center = visualizer.floorTilemap.GetCellCenterWorld(new Vector3Int(-3, -2, 0));
                visualizer.RebuildSubdividedTilemaps();
                Tilemap[] dense = root.GetComponentsInChildren<Tilemap>().Where(map => map.name.EndsWith("Subdivided Visuals")).ToArray();
                Require(dense.Length == 3, stage + " visual layers including decorations");
                Tilemap denseFloor = dense.Single(map => map.name == "FloorTilemap Subdivided Visuals");
                Tilemap denseWalls = dense.Single(map => map.name.StartsWith("Wall"));
                Tilemap denseDecorations = dense.Single(map => map.name.StartsWith("FloorDecoration"));
                Require(Count(denseDecorations) == pattern.tiles.Length, stage + " one complete decoration motif");
                for (int y = 0; y < pattern.size.y; y++)
                    for (int x = 0; x < pattern.size.x; x++)
                    {
                        Vector3Int target = new Vector3Int(decorationAnchor.x * 2 + pattern.size.x / 2 + x,
                            decorationAnchor.y * 2 + pattern.size.y / 2 + y, 0);
                        Require(denseDecorations.GetTile(target) == pattern.tiles[y * pattern.size.x + x],
                            stage + " decoration fragments stay connected");
                        Require(denseDecorations.GetSprite(target).pixelsPerUnit == 32f, stage + " decoration PPU 32");
                    }
                Require(!denseDecorations.HasTile(new Vector3Int(decorationAnchor.x * 2, decorationAnchor.y * 2, 0)),
                    stage + " surrounding floor remains visible");
                VerifyFixedDecorations(root.transform, data);
                Require(Count(denseFloor) == floor.Length * 4, stage + " four floor tiles per cell");
                Require(Count(denseWalls) == walls.Length * 4, stage + " four wall tiles per cell");
                Require(denseFloor.GetComponents<Collider2D>().Length == 0 && denseWalls.GetComponents<Collider2D>().Length == 0,
                    stage + " visual maps do not add physics");
                Require(visualizer.floorTilemap.GetCellCenterWorld(new Vector3Int(-3, -2, 0)) == center, stage + " logical coordinates");
                Require(!visualizer.floorTilemap.GetComponent<TilemapRenderer>().enabled, stage + " hide original graphics");
                foreach (Vector2Int cell in floor)
                    for (int y = 0; y < 2; y++)
                        for (int x = 0; x < 2; x++)
                        {
                            Vector3Int target = new Vector3Int(cell.x * 2 + x, cell.y * 2 + y, 0);
                            Sprite sprite = denseFloor.GetSprite(target);
                            Require(sprite != null && sprite.pixelsPerUnit == 32f, stage + " imported PPU 32");
                            float width = denseFloor.GetTransformMatrix(target).MultiplyVector(sprite.bounds.size).x;
                            Require(Mathf.Abs(width - 0.5f) < 0.0001f, stage + " half-unit floor coverage");
                        }
                var rule = data.wallRuleTile as FloorAwareWallRuleTile;
                Require(rule != null, stage + " floor-aware walls");
                Sprite top = denseWalls.GetSprite(new Vector3Int(0, 6, 0));
                Require(top == rule.topWall || rule.topWallVariants.Contains(top), stage + " fine-grid wall boundary");
                Require(denseWalls.GetSprite(new Vector3Int(0, 7, 0)) != top, stage + " inner wall does not repeat boundary");
                Vector3Int first = new Vector3Int(-3, -2, 0);
                Sprite logicalSprite = visualizer.floorTilemap.GetSprite(first);
                Matrix4x4 compensated = visualizer.floorTilemap.GetTransformMatrix(first);
                Require(Mathf.Abs(compensated.MultiplyVector(logicalSprite.bounds.size).x - 1f) < 0.0001f,
                    stage + " original collision size");
                visualizer.RebuildSubdividedTilemaps();
                Require(visualizer.floorTilemap.GetTransformMatrix(first) == compensated, stage + " repeated rebuild keeps scale");
                denseDecorations = root.GetComponentsInChildren<Tilemap>()
                    .Single(map => map.name == "FloorDecorationTilemap Subdivided Visuals");
                Require(Count(denseDecorations) == pattern.tiles.Length, stage + " repeated rebuild does not duplicate decorations");
                visualizer.Clear();
                Require(root.GetComponentsInChildren<Tilemap>().Length == 3, stage + " clear removes visuals");
                Require(visualizer.floorTilemap.GetComponent<TilemapRenderer>().enabled, stage + " clear restores renderer");
                var nextStage = AssetDatabase.LoadAssetAtPath<DungeonData>("Assets/Nytherion/Data/ScriptableObjects/Stage/Stage1-1DungeonData.asset");
                visualizer.ApplyDungeonTiles(nextStage);
                visualizer.PaintFloorTiles(floor);
                visualizer.RebuildSubdividedTilemaps();
                Require(root.GetComponentsInChildren<Tilemap>().Length == 3, stage + " next stage keeps original grid");
                UnityEngine.Object.DestroyImmediate(root);
                root = null;
                Debug.Log("STAGE3_DENSITY_PASS " + stage);
            }
            Debug.Log("STAGE3_DENSITY_ALL_PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            EditorApplication.Exit(1);
        }
    }

    private static void VerifyFixedDecorations(Transform parent, DungeonData data)
    {
        Type helper = typeof(TilemapVisualizer).Assembly.GetType("Nytherion.GamePlay.Dungeon.SubdividedDungeonTilemaps");
        foreach (GameObject prefab in new[] { data.StartRoomPrefab, data.ShopRoomPrefab, data.bossRoomPrefab })
        {
            Transform source = prefab.GetComponentsInChildren<Transform>(true).First(t => t.name == "FloorDetails");
            GameObject copy = UnityEngine.Object.Instantiate(source.gameObject, parent);
            int originalCount = copy.GetComponentsInChildren<SpriteRenderer>(true).Length;
            helper.GetMethod("SubdivideDecorationSprites", BindingFlags.Static | BindingFlags.Public)
                .Invoke(null, new object[] { copy.transform, 2, data.floorDecorations });
            Require(copy.GetComponentsInChildren<SpriteRenderer>(true).Length == originalCount,
                prefab.name + " fixed decorations have no extra copies");
            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    private static Tilemap NewMap(GameObject parent, string name)
    {
        var map = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer), typeof(TilemapCollider2D));
        map.transform.SetParent(parent.transform, false);
        return map.GetComponent<Tilemap>();
    }

    private static int Count(Tilemap map)
    {
        int count = 0;
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
            if (map.HasTile(cell)) count++;
        return count;
    }
    private static void Require(bool passed, string check)
    {
        if (!passed) throw new InvalidOperationException("STAGE3_DENSITY_FAIL " + check);
    }
}

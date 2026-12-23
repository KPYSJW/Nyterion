using System;
using System.Collections.Generic;
using System.Linq;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Nytherion.Editor
{
    public static class FollowerProjectileSetup
    {
        private const string Art = "Assets/Nytherion/Art/Characters/Companions/Drone/Effects/";
        private const string Prefabs = "Assets/Prefabs/Gameplay/Combat/Proj/";

        [MenuItem("Nytherion/동반 유물 발사 효과 설정")]
        public static void Apply()
        {
            foreach (string name in new[] { "CatEye", "Venenus", "Glacia", "Malleus", "Daemon", "Lumen", "Ignis", "Fulmen" })
            {
                string path = Prefabs + (name == "CatEye" ? "CatEyes" : name) + "Proj.prefab";
                Sprite[] cast = Slice(name + "_Cast", 10, 24, out _);
                int count = name == "CatEye" || name == "Venenus" ? 16 : name == "Glacia" ? 20 : 32;
                int pivot = count == 16 ? 16 : name == "Glacia" ? 96 : name == "Malleus" ? 116 : 80;
                Sprite[] flight = Slice(name + "_Flight", count, pivot, out Sprite[] launch);

                using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
                {
                    var root = scope.prefabContentsRoot;
                    if (root.TryGetComponent(out Animator animator))
                        animator.enabled = false;
                    if (!root.TryGetComponent(out FollowerProjectileVisual visual))
                        visual = root.AddComponent<FollowerProjectileVisual>();

                    var data = new SerializedObject(visual);
                    SetFrames(data.FindProperty("castFrames"), cast);
                    SetFrames(data.FindProperty("launchFrames"), launch);
                    SetFrames(data.FindProperty("flightFrames"), flight);
                    data.FindProperty("framesPerSecond").intValue = count == 16 ? 25 : 50;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    root.GetComponent<SpriteRenderer>().sprite = launch.Length > 0 ? launch[0] : flight[0];
                }

                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var config = new SerializedObject(saved.GetComponent<FollowerProjectileVisual>());
                foreach (string field in new[] { "castFrames", "launchFrames", "flightFrames" })
                {
                    var frames = config.FindProperty(field);
                    for (int i = 0; i < frames.arraySize; i++)
                        if (frames.GetArrayElementAtIndex(i).objectReferenceValue == null)
                            throw new InvalidOperationException(path + " " + field);
                }
                Debug.Log($"[FollowerProjectile] {name} 발사 {cast.Length}, 시작 {launch.Length}, 반복 {flight.Length}");
            }
        }

        private static void SetFrames(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static Sprite[] Slice(string name, int count, int pivot, out Sprite[] launch)
        {
            string path = Art + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            int cell = width / count;
            if (width % count != 0 || cell < pivot + 16)
                throw new InvalidOperationException(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.maxTextureSize = 8192;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            // 충돌체와 이동 속도에 영향을 주지 않도록 그림의 표시 배율만 조정합니다.
            importer.spritePixelsPerUnit = (height == 48 ? 20f : 32f) / GetVisualScale(name);
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var ids = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            var previous = ids.GetNameFileIdPairs().ToDictionary(pair => pair.name);
            var rects = new List<SpriteRect>();
            void Add(string label, int index, int trim)
            {
                rects.Add(new SpriteRect
                {
                    name = label,
                    rect = new Rect(index * cell + trim, 0, cell - trim, height),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2((pivot - trim) / (float)(cell - trim), 0.5f),
                    spriteID = previous.TryGetValue(label, out var pair) ? pair.GetFileGUID() : GUID.Generate()
                });
            }

            for (int i = 0; i < count; i++)
                Add($"{name}_{i:00}", i, 0);

            // 긴 꼬리는 발사 시점 이전의 잔상이 보이지 않도록 같은 시트의 오른쪽부터 노출합니다.
            if (cell > 48)
            {
                for (int i = 0; i < count; i++)
                {
                    int trim = pivot - 16 - Mathf.RoundToInt(i * 4.8125f);
                    if (trim <= 0) break;
                    Add($"{name}_Launch_{i:00}", i, trim);
                }
            }

            ids.SetNameFileIdPairs(Enumerable.Empty<SpriteNameFileIdPair>());
            provider.SetSpriteRects(rects.ToArray());
            ids.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            var loaded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            var sprites = rects.Select(r => loaded[r.name]).ToArray();
            for (int i = 0; i < sprites.Length; i++)
                if (Mathf.Abs(sprites[i].pivot.x - rects[i].pivot.x * rects[i].rect.width) > 0.01f)
                    throw new InvalidOperationException("중심점 불일치 " + sprites[i].name);
            launch = sprites.Skip(count).ToArray();
            return sprites.Take(count).ToArray();
        }

        private static float GetVisualScale(string sheet)
        {
            return sheet switch
            {
                "Daemon_Cast" => 0.75f,
                "CatEye_Flight" => 2f,
                "Venenus_Flight" => 0.6f,
                "Glacia_Flight" => 0.97f,
                "Malleus_Flight" => 0.71f,
                "Daemon_Flight" => 1.41f,
                "Lumen_Flight" => 1.5f,
                "Ignis_Flight" => 0.9f,
                "Fulmen_Flight" => 1.3f,
                _ => 1f
            };
        }
    }
}

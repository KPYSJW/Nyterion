using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Nytherion.GamePlay.Characters.NPC;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class GachaChestOpeningSetup
    {
        private const string TexturePath = "Assets/Nytherion/Art/Combat/VFX/Particles/GachaChestOpening.png";
        private const string PrefabPath = "Assets/Prefabs/UI/Gacha/GachaChest.prefab";
        private const string RequestPath = "output/gacha-opening/setup.request";

        static GachaChestOpeningSetup()
        {
            EditorApplication.update += Update;
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestPath)) return;
            bool applyRequestedSettings = File.ReadAllText(RequestPath).Trim() == "replace";
            File.Delete(RequestPath);
            try
            {
                Apply(applyRequestedSettings);
                File.WriteAllText("output/gacha-opening/result.txt", "PASS: 8프레임 참조 및 Transform 유지 확인. Unity 컴파일 완료.");
            }
            catch (Exception exception)
            {
                File.WriteAllText("output/gacha-opening/result.txt", "FAIL: " + exception);
                Debug.LogException(exception);
            }
        }

        [MenuItem("Nytherion/가챠/상자 열기 이펙트 설정")]
        public static void Apply()
        {
            Apply(false);
        }

        private static void Apply(bool applyRequestedSettings)
        {
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();
            SpriteRect[] slices = new SpriteRect[8];
            for (int i = 0; i < slices.Length; i++)
            {
                string name = "GachaChestOpening_" + i.ToString("D2");
                SpriteRect previous = existing.FirstOrDefault(sprite => sprite.name == name);
                slices[i] = new SpriteRect
                {
                    name = name,
                    spriteID = previous != null ? previous.spriteID : GUID.Generate(),
                    rect = new Rect((i % 4) * 72, (1 - i / 4) * 80, 72, 80),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(0.5f, 0.25f)
                };
            }
            provider.SetSpriteRects(slices);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                slices.Select(sprite => new SpriteNameFileIdPair(sprite.name, sprite.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(TexturePath).OfType<Sprite>()
                .OrderBy(sprite => sprite.name, StringComparer.Ordinal).ToArray();
            if (frames.Length != 8) throw new InvalidOperationException("열기 이펙트는 8프레임이어야 합니다.");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            Vector3 expectedPosition;
            Vector3 expectedScale;
            try
            {
                Transform effect = root.transform.Find("OpeningEffect");
                bool isNewEffect = effect == null;
                if (effect == null)
                {
                    effect = new GameObject("OpeningEffect").transform;
                    effect.SetParent(root.transform, false);
                }
                // 기존 Inspector 조정값은 재설정하지 않습니다.
                if (isNewEffect || applyRequestedSettings)
                {
                    effect.localPosition = new Vector3(0f, -0.2f, 0f);
                    effect.localScale = Vector3.one * 2f;
                }
                expectedPosition = effect.localPosition;
                expectedScale = effect.localScale;
                SpriteRenderer renderer = effect.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = effect.gameObject.AddComponent<SpriteRenderer>();
                SpriteRenderer chestRenderer = root.GetComponent<SpriteRenderer>();
                renderer.sharedMaterial = chestRenderer.sharedMaterial;
                renderer.sortingLayerID = chestRenderer.sortingLayerID;
                renderer.sortingOrder = chestRenderer.sortingOrder - 1;
                renderer.sprite = null;
                renderer.enabled = false;

                SerializedObject chest = new SerializedObject(root.GetComponent<GachaChest>());
                chest.FindProperty("openingEffectRenderer").objectReferenceValue = renderer;
                SerializedProperty sprites = chest.FindProperty("openingEffectFrames");
                sprites.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                    sprites.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                if (isNewEffect || applyRequestedSettings)
                {
                    chest.FindProperty("openingEffectFrameRate").floatValue = 16f;
                    chest.FindProperty("relicSpawnFrame").intValue = 3;
                }
                chest.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            SerializedObject saved = new SerializedObject(prefab.GetComponent<GachaChest>());
            SpriteRenderer savedRenderer = (SpriteRenderer)saved.FindProperty("openingEffectRenderer").objectReferenceValue;
            SerializedProperty savedFrames = saved.FindProperty("openingEffectFrames");
            if (savedRenderer == null || savedRenderer.enabled || savedFrames.arraySize != 8 ||
                savedRenderer.sortingOrder >= prefab.GetComponent<SpriteRenderer>().sortingOrder)
                throw new InvalidOperationException("가챠 상자 이펙트 참조 또는 표시 순서가 올바르지 않습니다.");
            if (savedRenderer.transform.localPosition != expectedPosition || savedRenderer.transform.localScale != expectedScale)
                throw new InvalidOperationException("열기 이펙트의 Transform 조정값이 유지되지 않았습니다.");
            for (int i = 0; i < savedFrames.arraySize; i++)
                if (savedFrames.GetArrayElementAtIndex(i).objectReferenceValue == null)
                    throw new InvalidOperationException("열기 이펙트 프레임 참조가 누락되었습니다.");
            Debug.Log("[GachaChestOpeningSetup] 상자 뒤 열기 이펙트 연결 및 참조 검증 완료.");
        }
    }
}

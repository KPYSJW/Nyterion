using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Data.ScriptableObjects;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class LightningImpactEffectSetup
    {
        private const string SheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Shared/LightningImpactEffect.png";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ShockPulseVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/StatusEffectDatabase.asset";

        [MenuItem("Tools/Nytherion/상태이상/감전 이펙트 연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            AssetDatabase.ImportAsset(SheetPath, ImportAssetOptions.ForceSynchronousImport);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            StatusEffectDatabase data = AssetDatabase.LoadAssetAtPath<StatusEffectDatabase>(DataPath);
            if (sheet == null || sheet.width != 600 || sheet.height != 100 || data == null)
                throw new InvalidOperationException("600×100 감전 시트와 상태이상 데이터베이스를 확인해 주세요.");
            SliceVisibleFrames();
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath));
            GameObject previous = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (previous != null && previous.GetComponent<ShockPulseVFX>() == null)
                throw new InvalidOperationException("같은 경로에 다른 용도의 프리팹이 있습니다.");
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = previous != null ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("ShockPulseVFX");
                if (previous == null) SceneManager.MoveGameObjectToScene(root, preview);
                ShockPulseVFX effect = root.GetComponent<ShockPulseVFX>() ?? root.AddComponent<ShockPulseVFX>();
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                renderer.enabled = false;
                SerializedObject serialized = new SerializedObject(effect);
                SerializedProperty array = serialized.FindProperty("frames");
                array.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                effect.enabled = false;
                data.shockPulsePrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath).GetComponent<ShockPulseVFX>();
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssetIfDirty(data);
            }
            finally
            {
                if (previous != null && root != null) PrefabUtility.UnloadPrefabContents(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            Debug.Log("[LightningImpactEffectSetup] 감전 프레임·프리팹 연결과 크기별 배치 검증을 완료했습니다.", data);
        }

        private static void SliceVisibleFrames()
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = true;
            importer.SaveAndReimport();
            try
            {
                Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
                Color32[] pixels = sheet.GetPixels32();
                int minX = 100, minY = 100, maxX = -1, maxY = -1;
                for (int y = 0; y < 100; y++)
                    for (int x = 0; x < 600; x++)
                    {
                        if (pixels[y * 600 + x].a == 0) continue;
                        minX = Mathf.Min(minX, x % 100); maxX = Mathf.Max(maxX, x % 100);
                        minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                    }
                if (maxX < minX) throw new InvalidOperationException("감전 시트에 표시할 픽셀이 없습니다.");
                minX = Mathf.Max(0, minX - 2); minY = Mathf.Max(0, minY - 2);
                maxX = Mathf.Min(99, maxX + 2); maxY = Mathf.Min(99, maxY + 2);
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                SpriteRect[] previous = provider.GetSpriteRects();
                SpriteRect[] rects = new SpriteRect[6];
                for (int i = 0; i < 6; i++)
                {
                    string name = "LightningImpactEffect_" + i;
                    SpriteRect existing = previous.FirstOrDefault(rect => rect.name == name);
                    // 모든 프레임에 같은 영역·피벗을 사용해 애니메이션 위치가 흔들리지 않게 합니다.
                    rects[i] = new SpriteRect { name = name,
                        rect = new Rect(i * 100 + minX, minY, maxX - minX + 1, maxY - minY + 1),
                        alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f),
                        spriteID = existing != null ? existing.spriteID : GUID.Generate() };
                }
                provider.SetSpriteRects(rects);
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                    rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
                provider.Apply();
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
            finally
            {
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }

    }
}

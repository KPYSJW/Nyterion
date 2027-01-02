using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class FrostShatterEffectSetup
    {
        private const string SheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/FrostShatter.png";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/FrostShatterVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/FrostWardenSet.asset";
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [MenuItem("Tools/Nytherion/유물/만년서리 냉기 소모 이펙트 연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            Require(sheet != null && sheet.width == 680 && sheet.height == 208, "시트 680×208 크기");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(136, 104), 68f);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.wrapMode = TextureWrapMode.Clamp;

            Texture2D pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            float nativeHeight = 0f;
            try
            {
                Require(pixels.LoadImage(File.ReadAllBytes(SheetPath)), "시트 픽셀 읽기");
                var factories = new SpriteDataProviderFactories();
                factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                SpriteRect[] rects = provider.GetSpriteRects();
                foreach (SpriteRect rect in rects)
                {
                    Color[] colors = pixels.GetPixels((int)rect.rect.x, (int)rect.rect.y, 136, 104);
                    int bottom = 104, top = -1;
                    for (int y = 0; y < 104; y++)
                        for (int x = 0; x < 136; x++)
                            if (colors[y * 136 + x].a > 0f)
                            {
                                bottom = Mathf.Min(bottom, y);
                                top = Mathf.Max(top, y);
                            }
                    Require(top >= bottom, "빈 프레임 없음");
                    rect.alignment = SpriteAlignment.Custom;
                    rect.pivot = new Vector2(0.5f, bottom / 104f);
                    nativeHeight = Mathf.Max(nativeHeight, (top + 1 - bottom) / 68f);
                }
                provider.SetSpriteRects(rects);
                provider.Apply();
            }
            finally { Object.DestroyImmediate(pixels); }
            importer.SaveAndReimport();
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath));
            Require(frames.Length == 10, "프레임 10장");

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Require(existing == null || existing.GetComponent<FrostShatterVFX>() != null, "프리팹 경로 충돌 없음");
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            FrostShatterVFX prefab;
            try
            {
                root = existing != null ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("FrostShatterVFX");
                if (existing == null) SceneManager.MoveGameObjectToScene(root, preview);
                FrostShatterVFX effect = root.GetComponent<FrostShatterVFX>() ?? root.AddComponent<FrostShatterVFX>();
                SerializedObject serialized = new SerializedObject(effect);
                SerializedProperty frameProperty = serialized.FindProperty("frames");
                frameProperty.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) frameProperty.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                serialized.FindProperty("framesPerSecond").floatValue = 12f;
                serialized.FindProperty("nativeVisibleHeight").floatValue = nativeHeight;
                serialized.FindProperty("bodyHeightRatio").floatValue = 1f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath).GetComponent<FrostShatterVFX>();
            }
            finally
            {
                if (existing != null && root != null) PrefabUtility.UnloadPrefabContents(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }

            RelicSetBonusData data = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(DataPath);
            FrostSetBonusEffect[] effects = data.bonusModules.SelectMany(module => module.effects).OfType<FrostSetBonusEffect>().ToArray();
            Require(effects.Length == 2 && effects.Count(effect => effect.enableShatter) == 1, "만년서리 3·5세트 구성");
            foreach (FrostSetBonusEffect effect in effects)
                effect.shatterEffectPrefab = effect.enableShatter ? prefab : null;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("만년서리 검증 실패: " + message);
        }
    }
}

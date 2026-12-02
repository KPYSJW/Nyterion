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
    [InitializeOnLoad]
    public static class FrostShatterEffectSetup
    {
        private const string Output = "output/frost-shatter";
        private const string SheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/FrostShatter.png";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/FrostShatterVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/FrostWardenSet.asset";
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        static FrostShatterEffectSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + "/setup.request");
            try { Apply(); }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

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
            Verify(prefab, frames);
        }

        private static void Verify(FrostShatterVFX prefab, Sprite[] frames)
        {
            Texture2D pixels = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Scene preview = EditorSceneManager.NewPreviewScene();
            Sprite targetSprite = null;
            Texture2D targetTexture = null;
            try
            {
                pixels.LoadImage(File.ReadAllBytes(SheetPath));
                foreach (Sprite frame in frames)
                {
                    int bottom = (int)frame.rect.height;
                    Color[] colors = pixels.GetPixels((int)frame.rect.x, (int)frame.rect.y, 136, 104);
                    for (int y = 0; y < 104; y++)
                        for (int x = 0; x < 136; x++)
                            if (colors[y * 136 + x].a > 0f) bottom = Mathf.Min(bottom, y);
                    Require(Mathf.Abs(frame.pivot.y - bottom) < 0.001f, "모든 프레임 실제 픽셀 하단 피벗");
                }
                // 투명 여백이 큰 대상을 사용해 뒤집기·회전·비균일 배율에서도 하단을 검증합니다.
                targetTexture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                Color[] targetPixels = new Color[256];
                for (int y = 3; y < 12; y++)
                    for (int x = 4; x < 10; x++) targetPixels[y * 16 + x] = Color.white;
                targetTexture.SetPixels(targetPixels);
                targetTexture.Apply();
                targetSprite = Sprite.Create(targetTexture, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
                GameObject bodyObject = new GameObject("[만년서리 검증] 대상");
                SceneManager.MoveGameObjectToScene(bodyObject, preview);
                SpriteRenderer body = bodyObject.AddComponent<SpriteRenderer>();
                body.sprite = targetSprite;
                EnemyBase enemy = bodyObject.AddComponent<EnemyBase>();
                typeof(EnemyBase).GetField("spriteRenderer", PrivateInstance).SetValue(enemy, body);
                GameObject instance = Object.Instantiate(prefab.gameObject);
                SceneManager.MoveGameObjectToScene(instance, preview);
                FrostShatterVFX effect = instance.GetComponent<FrostShatterVFX>();
                for (int variant = 0; variant < 4; variant++)
                {
                    body.transform.position = new Vector3(2f, 3f, 0f);
                    body.transform.localScale = variant < 2 ? Vector3.one : new Vector3(-1.3f, 2.1f, 1f);
                    body.transform.rotation = Quaternion.Euler(0f, 0f, variant == 3 ? 23f : 0f);
                    body.flipY = variant % 2 != 0;
                    effect.Play(null, enemy);
                    UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                    typeof(FrostShatterVFX).GetMethod("UpdateVisual", PrivateInstance).Invoke(effect, null);
                    float minimum = float.PositiveInfinity;
                    foreach (Vector2 point in new[] { new Vector2(4, 3), new Vector2(10, 3), new Vector2(4, 12), new Vector2(10, 12) })
                    {
                        Vector3 local = new Vector3((point.x - 8) / 16f, (point.y - 8) / 16f, 0f);
                        if (body.flipY) local.y = -local.y;
                        minimum = Mathf.Min(minimum, body.transform.TransformPoint(local).y);
                    }
                    Require(Mathf.Abs(instance.transform.position.y - minimum) < 0.002f, "투명 여백 제외·뒤집기·배율·회전 하단 정렬");
                    for (int i = 0; i < frames.Length; i++)
                    {
                        typeof(FrostShatterVFX).GetField("elapsed", PrivateInstance).SetValue(effect, (i + 0.1f) / 12f);
                        typeof(FrostShatterVFX).GetMethod("UpdateVisual", PrivateInstance).Invoke(effect, null);
                        Require(instance.GetComponent<SpriteRenderer>().sprite == frames[i], "10프레임 순서");
                    }
                    instance.SetActive(false);
                    instance.SetActive(true);
                }
                Require(prefab.GetComponent<Collider2D>() == null, "피해용 충돌체 추가 없음");
                GameObject poolObject = new GameObject("[만년서리 검증] 풀");
                SceneManager.MoveGameObjectToScene(poolObject, preview);
                ObjectPoolManager pool = poolObject.AddComponent<ObjectPoolManager>();
                GameObject pooled = pool.SpawnFromPool(prefab.gameObject, Vector3.zero, Quaternion.identity, 1);
                FrostShatterVFX pooledEffect = pooled.GetComponent<FrostShatterVFX>();
                pooledEffect.Play(pool, enemy);
                typeof(FrostShatterVFX).GetField("elapsed", PrivateInstance).SetValue(pooledEffect, 1f);
                typeof(FrostShatterVFX).GetMethod("LateUpdate", PrivateInstance).Invoke(pooledEffect, null);
                Require(!pooled.activeSelf, "재생 종료 시 풀 반환");
                GameObject reused = pool.SpawnFromPool(prefab.gameObject, Vector3.zero, Quaternion.identity, 1);
                Require(reused == pooled, "동일 풀 인스턴스 재사용");
                reused.GetComponent<FrostShatterVFX>().Play(pool, enemy);
                Require(reused.activeSelf && reused.GetComponent<SpriteRenderer>().sprite == frames[0], "재사용 시 첫 프레임 초기화");
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/verification.txt",
                    "PASS 136×104 10프레임, 위 행 왼쪽부터, 12fps, 0.833초 단발\n" +
                    "PASS 10프레임 불투명 하단 피벗, 투명 여백 대상·뒤집기·비균일 배율·회전 정렬\n" +
                    "PASS 만년서리 5세트 연출 참조 연결, 3세트 미연결, 추가 충돌체 없음\n" +
                    "PASS 단발 재생 종료 후 풀 반환·동일 인스턴스 재사용·첫 프레임 초기화\n");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (targetSprite != null) Object.DestroyImmediate(targetSprite);
                if (targetTexture != null) Object.DestroyImmediate(targetTexture);
                Object.DestroyImmediate(pixels);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("만년서리 검증 실패: " + message);
        }
    }
}

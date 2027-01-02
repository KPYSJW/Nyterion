using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>백익 Part A/B 적용 및 자동 검증 도구.</summary>
    [InitializeOnLoad]
    public static class WhiteWingMigrationTool
    {
        private const string OutputDir = "output/white-wing";
        private const string VerifyPartARequestPath = OutputDir + "/verify-part-a.request";
        private const string VerifyPartAResultPath = OutputDir + "/verify-part-a.txt";
        private const string ApplyPartBRequestPath = OutputDir + "/apply-part-b.request";
        private const string VerifyPartBResultPath = OutputDir + "/verify-part-b.txt";
        private const string VerifySortingRequestPath = OutputDir + "/verify-sorting.request";
        private const string VerifySortingResultPath = OutputDir + "/verify-sorting.txt";
        private const string GuidBeforePath = OutputDir + "/guid-before.tsv";

        private const string WeaponAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/WhiteWing.asset";
        private const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/WhiteWingWeapon.prefab";
        private const string PoolManagerPrefabPath = "Assets/Prefabs/Infrastructure/Managers/ObjectPoolManager.prefab";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string SpritesRoot = "Assets/Nytherion/Art/Combat/Weapons/Sprites/";
        private const string IconsRoot = "Assets/Nytherion/Art/Combat/Weapons/Icons/";
        private const string StorageIconsRoot = "Assets/Nytherion/Art/Combat/Weapons/Icons/Storage/";

        private static readonly string[] TierSuffixes = { "", "_Uncommon", "_Rare", "_Epic", "_Legendary" };
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        static WhiteWingMigrationTool() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(VerifySortingRequestPath))
            {
                File.Delete(VerifySortingRequestPath);
                try
                {
                    RunSortingFixVerify();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(VerifySortingResultPath, "RESULT: FAIL\nEXCEPTION:\n" + ex, Utf8NoBom);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(ApplyPartBRequestPath))
            {
                File.Delete(ApplyPartBRequestPath);
                try
                {
                    ApplyAndVerifyPartB();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(VerifyPartBResultPath, "RESULT: FAIL\nEXCEPTION:\n" + ex, Utf8NoBom);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyPartARequestPath))
            {
                File.Delete(VerifyPartARequestPath);
                try
                {
                    RunPartAVerify();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(VerifyPartAResultPath, "FAIL\n" + ex, Utf8NoBom);
                    Debug.LogException(ex);
                }
            }
        }

        private static void ApplyAndVerifyPartB()
        {
            Directory.CreateDirectory(OutputDir);

            // 1. 텍스처 임포트 설정 (32PPU, Point, 무압축, 피벗 가운데)
            var weaponSprites = new Sprite[5];
            var equipIcons = new Sprite[5];
            var storageIcons = new Sprite[5];
            var drawSets = new WhiteWingWeapon.DrawSpriteSet[5];

            for (int i = 0; i < 5; i++)
            {
                string suffix = TierSuffixes[i];
                string weaponTexPath = SpritesRoot + "WhiteWing" + suffix + ".png";
                string iconTexPath = IconsRoot + "WhiteWing" + suffix + "_Icon.png";
                string storageTexPath = StorageIconsRoot + "WhiteWing" + suffix + "_StorageIcon.png";
                string drawTexPath = SpritesRoot + "WhiteWing" + suffix + "_Draw.png";

                ConfigureSingleSprite(weaponTexPath);
                ConfigureSingleSprite(iconTexPath);
                ConfigureSingleSprite(storageTexPath);
                Sprite[] drawFrames = ConfigureAndSliceDrawSheet(drawTexPath, "WhiteWing" + suffix + "_Draw");

                weaponSprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(weaponTexPath);
                equipIcons[i] = AssetDatabase.LoadAssetAtPath<Sprite>(iconTexPath);
                storageIcons[i] = AssetDatabase.LoadAssetAtPath<Sprite>(storageTexPath);
                drawSets[i] = new WhiteWingWeapon.DrawSpriteSet
                {
                    released = drawFrames[0],
                    drawing = drawFrames[1],
                    fullDraw = drawFrames[2]
                };
            }

            // 2. WhiteWing.asset 갱신 (전투 수치·uniqueID 유지)
            WeaponData weapon = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath);
            if (weapon == null) throw new InvalidOperationException("WhiteWing.asset 로드 실패");

            weapon.visualScale = 0.6f;
            weapon.visualPositionOffset = new Vector3(-0.30f, -0.05f, 0f);
            weapon.firePointOffset = new Vector3(0.58f, 0f, 0f);
            weapon.weaponSprite = weaponSprites[0];
            weapon.icon = equipIcons[0];
            weapon.storageIcon = storageIcons[0];
            weapon.rarityWeaponSprites = weaponSprites;
            weapon.rarityIcons = equipIcons;
            weapon.rarityStorageIcons = storageIcons;
            EditorUtility.SetDirty(weapon);
            AssetDatabase.SaveAssetIfDirty(weapon);

            // 3. WhiteWingWeapon.prefab 갱신 (시각 전용 Visual 자식 + Draw 5x3 + 반동 0.07/0.1 + CrossbowRecoil 제거)
            GameObject root = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                WeaponCrossbowRecoil oldRecoil = root.GetComponent<WeaponCrossbowRecoil>();
                if (oldRecoil != null)
                {
                    Object.DestroyImmediate(oldRecoil);
                }

                Transform visualTr = root.transform.Find("Visual");
                if (visualTr == null)
                {
                    var visualGo = new GameObject("Visual");
                    visualGo.transform.SetParent(root.transform, false);
                    visualGo.transform.localPosition = Vector3.zero;
                    visualGo.transform.localRotation = Quaternion.identity;
                    visualGo.transform.localScale = Vector3.one;
                    visualTr = visualGo.transform;
                }
                visualTr.SetAsFirstSibling();

                SpriteRenderer rootSr = root.GetComponent<SpriteRenderer>();
                SpriteRenderer visualSr = visualTr.GetComponent<SpriteRenderer>();
                if (visualSr == null)
                {
                    visualSr = visualTr.gameObject.AddComponent<SpriteRenderer>();
                }
                if (rootSr != null)
                {
                    visualSr.sharedMaterial = rootSr.sharedMaterial;
                    visualSr.color = rootSr.color;
                    visualSr.sortingLayerID = rootSr.sortingLayerID;
                    visualSr.sortingOrder = rootSr.sortingOrder;
                    visualSr.sprite = weaponSprites[0];
                    Object.DestroyImmediate(rootSr);
                }
                else
                {
                    visualSr.sprite = weaponSprites[0];
                }

                Transform fp = root.transform.Find("FirePoint");
                if (fp != null)
                {
                    fp.localPosition = new Vector3(0.58f, 0f, 0f);
                }

                WhiteWingWeapon ww = root.GetComponent<WhiteWingWeapon>();
                if (ww == null) throw new InvalidOperationException("WhiteWingWeapon.prefab에 WhiteWingWeapon 컴포넌트 없음");

                var so = new SerializedObject(ww);
                so.FindProperty("projectilePoolTag").stringValue = "WhiteWingProj";
                so.FindProperty("visualTransform").objectReferenceValue = visualTr;
                so.FindProperty("visualRenderer").objectReferenceValue = visualSr;
                so.FindProperty("recoilDistance").floatValue = 0.07f;
                so.FindProperty("recoilReturnDuration").floatValue = 0.1f;

                SerializedProperty drawProp = so.FindProperty("rarityDrawSprites");
                drawProp.arraySize = 5;
                for (int i = 0; i < 5; i++)
                {
                    SerializedProperty elem = drawProp.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("released").objectReferenceValue = drawSets[i].released;
                    elem.FindPropertyRelative("drawing").objectReferenceValue = drawSets[i].drawing;
                    elem.FindPropertyRelative("fullDraw").objectReferenceValue = drawSets[i].fullDraw;
                }
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, WeaponPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();

            // 4. 종합 검증 실행
            RunPartBVerify(weapon, weaponSprites, equipIcons, storageIcons, drawSets);
        }

        private static void ConfigureSingleSprite(string assetPath)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("TextureImporter 없음: " + assetPath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        private static Sprite[] ConfigureAndSliceDrawSheet(string assetPath, string baseName)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null || tex.width != 192 || tex.height != 64)
            {
                throw new InvalidOperationException($"Draw 시트 크기 불일치({assetPath}): {(tex != null ? $"{tex.width}x{tex.height}" : "null")}");
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();
            var rects = new SpriteRect[3];
            for (int i = 0; i < 3; i++)
            {
                string name = $"{baseName}_{i}";
                SpriteRect prev = existing.FirstOrDefault(r => r.name == name);
                rects[i] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(i * 64, 0, 64, 64),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    spriteID = prev != null ? prev.spriteID : GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
            if (sprites.Length != 3)
            {
                throw new InvalidOperationException($"Draw 시트 분할 실패({assetPath}): {sprites.Length}장");
            }
            return sprites;
        }

        private static void RunPartBVerify(
            WeaponData weapon,
            Sprite[] weaponSprites,
            Sprite[] equipIcons,
            Sprite[] storageIcons,
            WhiteWingWeapon.DrawSpriteSet[] drawSets)
        {
            var sb = new StringBuilder();
            var failures = new List<string>();

            void Check(bool cond, string msg)
            {
                if (!cond) failures.Add(msg);
            }

            // 1. 5등급 에셋 연결 및 크기/설정 검증
            for (int i = 0; i < 5; i++)
            {
                Check(weaponSprites[i] != null && Mathf.RoundToInt(weaponSprites[i].rect.width) == 64 && Mathf.RoundToInt(weaponSprites[i].rect.height) == 64,
                    $"등급 {i} 무기 스프라이트 64x64 누락/불일치");
                Check(equipIcons[i] != null && Mathf.RoundToInt(equipIcons[i].rect.width) == 64 && Mathf.RoundToInt(equipIcons[i].rect.height) == 64,
                    $"등급 {i} 장착 아이콘 64x64 누락/불일치");
                Check(storageIcons[i] != null && Mathf.RoundToInt(storageIcons[i].rect.width) == 80 && Mathf.RoundToInt(storageIcons[i].rect.height) == 80,
                    $"등급 {i} 보관함 아이콘 80x80 누락/불일치");
                Check(drawSets[i].released != null && drawSets[i].drawing != null && drawSets[i].fullDraw != null,
                    $"등급 {i} Draw 3장 누락");
                Check(weapon.rarityWeaponSprites[i] == weaponSprites[i], $"rarityWeaponSprites[{i}] 연결 불일치");
                Check(weapon.rarityIcons[i] == equipIcons[i], $"rarityIcons[{i}] 연결 불일치");
                Check(weapon.rarityStorageIcons[i] == storageIcons[i], $"rarityStorageIcons[{i}] 연결 불일치");
            }
            sb.AppendLine("1) 5등급 그림(64x64)·장착 아이콘(64x64)·보관함 아이콘(80x80)·Draw 3장 연결 확인 완료");

            // 2. WhiteWing.asset 데이터 및 전투 수치 불변 확인
            Check(Mathf.Approximately(weapon.visualScale, 0.6f), $"visualScale={weapon.visualScale} != 0.6");
            Check(Vector3.Distance(weapon.visualPositionOffset, new Vector3(-0.30f, -0.05f, 0f)) < 0.001f, $"visualPositionOffset={weapon.visualPositionOffset}");
            Check(Vector3.Distance(weapon.firePointOffset, new Vector3(0.58f, 0f, 0f)) < 0.001f, $"firePointOffset={weapon.firePointOffset}");
            Check(Mathf.Approximately(weapon.damage, 7f), $"damage={weapon.damage} != 7");
            Check(Mathf.Approximately(weapon.cooldown, 0.3f), $"cooldown={weapon.cooldown} != 0.3");
            Check(Mathf.Approximately(weapon.projectileSpeed, 10f), $"projectileSpeed={weapon.projectileSpeed} != 10");
            Check(Mathf.Approximately(weapon.maxChargeTime, 1f), $"maxChargeTime={weapon.maxChargeTime} != 1");
            Check(Mathf.Approximately(weapon.chargeThresholdTime, 0.15f), $"chargeThresholdTime={weapon.chargeThresholdTime} != 0.15");
            sb.AppendLine($"2) 데이터 확인: visualScale={weapon.visualScale}, visualOffset={weapon.visualPositionOffset}, firePointOffset={weapon.firePointOffset}, dmg={weapon.damage}, cd={weapon.cooldown}, spd={weapon.projectileSpeed}, charge={weapon.maxChargeTime}/{weapon.chargeThresholdTime}");

            // 3. 시간별 장면 선택 (0.05 / 0.13 / 0.25초, 빠른 공격, 차징 중 2번 유지)
            int f005 = WhiteWingWeapon.EvaluateDrawFrameIndex(0.05f, 0.3f, false);
            int f013 = WhiteWingWeapon.EvaluateDrawFrameIndex(0.13f, 0.3f, false);
            int f025 = WhiteWingWeapon.EvaluateDrawFrameIndex(0.25f, 0.3f, false);
            Check(f005 == 0, $"0.05s 장면={f005} != 0");
            Check(f013 == 1, $"0.13s 장면={f013} != 1");
            Check(f025 == 2, $"0.25s 장면={f025} != 2");

            // 빠른 공격 (실제 간격 0.15초 -> 33%=0.0495s, 57%=0.0855s)
            int fast0 = WhiteWingWeapon.EvaluateDrawFrameIndex(0.02f, 0.15f, false);
            int fast1 = WhiteWingWeapon.EvaluateDrawFrameIndex(0.06f, 0.15f, false);
            int fast2 = WhiteWingWeapon.EvaluateDrawFrameIndex(0.10f, 0.15f, false);
            Check(fast0 == 0 && fast1 == 1 && fast2 == 2, $"빠른 공격(0.15s) 장면 불일치: {fast0}/{fast1}/{fast2}");

            // 차징 중 2번 유지
            int chgFrame = WhiteWingWeapon.EvaluateDrawFrameIndex(0.05f, 0.3f, true);
            Check(chgFrame == 2, $"차징 중 0.05s 장면={chgFrame} != 2");
            sb.AppendLine($"3) 장면 선택: 0.3s(0.05={f005}, 0.13={f013}, 0.25={f025}), 0.15s(0.02={fast0}, 0.06={fast1}, 0.10={fast2}), 차징중={chgFrame}");

            // 4. 화살촉 끝과 발사 지점 거리 측정
            byte[] pngBytes = File.ReadAllBytes(SpritesRoot + "WhiteWing.png");
            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            float tipLocalX = 0f;
            float tipWorldX = 0f;
            float firePointWorldX = 0f;
            try
            {
                tempTex.LoadImage(pngBytes);
                Color32[] pixels = tempTex.GetPixels32();
                int maxX = -1;
                for (int y = 0; y < tempTex.height; y++)
                {
                    for (int x = 0; x < tempTex.width; x++)
                    {
                        if (pixels[y * tempTex.width + x].a > 0)
                        {
                            if (x > maxX) maxX = x;
                        }
                    }
                }
                // 중심 피벗(32.0px), 32PPU -> 로컬 X = (maxX + 0.5 - 32) / 32
                tipLocalX = (maxX + 0.5f - 32f) / 32f;
                tipWorldX = tipLocalX * weapon.visualScale;
                firePointWorldX = weapon.firePointOffset.x * weapon.visualScale;
                float diffWorld = Mathf.Abs(firePointWorldX - tipWorldX);
                sb.AppendLine($"4) 화살촉 끝 vs 발사 지점: maxPixelX={maxX} -> 로컬 tipX={tipLocalX:F4}u, firePointOffset.x={weapon.firePointOffset.x:F4}u (스케일 0.6 적용 월드: tip={tipWorldX:F4}u, firePoint={firePointWorldX:F4}u, 차이={diffWorld:F4}u)");
                Check(diffWorld < 0.25f, $"화살촉 끝과 발사 지점 월드 거리 과다: {diffWorld:F4}u");
            }
            finally
            {
                Object.DestroyImmediate(tempTex);
            }

            // 5. 프리뷰 씬에서 밀림·복귀·뒤집힘·OnDisable·일반/차징 풀 발사 검증
            Scene preview = EditorSceneManager.NewPreviewScene();
            ObjectPoolManager prevPoolInst = ObjectPoolManager.Instance;
            var spawnedToDestroy = new List<GameObject>();
            try
            {
                // ObjectPoolManager 생성 및 프리뷰 씬 내부 전용 초기화 (활성 씬 오염 방지)
                GameObject poolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PoolManagerPrefabPath);
                ObjectPoolManager prefabPoolMgr = poolPrefab.GetComponent<ObjectPoolManager>();
                Check(prefabPoolMgr != null && prefabPoolMgr.pools.Any(p => p.tag == "WhiteWingProj" && p.prefab == weapon.projectilePrefab),
                    "ObjectPoolManager.prefab에 WhiteWingProj 풀 정의 누락");

                var poolGo = new GameObject("TempObjectPoolManager");
                SceneManager.MoveGameObjectToScene(poolGo, preview);
                spawnedToDestroy.Add(poolGo);
                ObjectPoolManager poolMgr = poolGo.AddComponent<ObjectPoolManager>();
                poolMgr.pools = new List<ObjectPoolManager.Pool>();
                typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, poolMgr);
                poolMgr.Initialize();

                // PrewarmPool -> StepPrewarm 후, 혹시 EditMode에서 미실행된 경우 Spawn/Return으로 풀 워밍업 + CollisionObject.Awake 호출
                poolMgr.PrewarmPool(weapon.projectilePrefab, 2, 10);
                poolMgr.PrewarmPool(weapon.chargedProjectilePrefab, 2, 10);
                poolMgr.PrewarmPool(weapon.hitEffectPrefab, 2, 10);
                MethodInfo stepPrewarm = typeof(ObjectPoolManager).GetMethod("StepPrewarm", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int s = 0; s < 5; s++) stepPrewarm?.Invoke(poolMgr, null);

                // 풀에서 미리 한 번 꺼내어 Edit Mode에서 미호출된 CollisionObject.Awake를 실행한 뒤 반환
                MethodInfo coAwake = typeof(CollisionObject).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
                foreach (GameObject prefab in new[] { weapon.projectilePrefab, weapon.chargedProjectilePrefab })
                {
                    GameObject warm = poolMgr.SpawnFromPool(prefab, Vector3.zero, Quaternion.identity);
                    if (warm != null)
                    {
                        if (warm.TryGetComponent<CollisionObject>(out var warmCo)) coAwake?.Invoke(warmCo, null);
                        poolMgr.ReturnToPool(prefab.name, warm);
                    }
                }
                foreach (CollisionObject co in poolGo.GetComponentsInChildren<CollisionObject>(true))
                {
                    coAwake?.Invoke(co, null);
                }

                // 무기 마운트 생성
                var pivotGo = new GameObject("WeaponPoint");
                SceneManager.MoveGameObjectToScene(pivotGo, preview);
                spawnedToDestroy.Add(pivotGo);

                GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);
                GameObject weaponGo = Object.Instantiate(weaponPrefab, pivotGo.transform, false);
                spawnedToDestroy.Add(weaponGo);
                weaponGo.transform.localPosition = weapon.visualPositionOffset;
                weaponGo.transform.localScale = Vector3.one * weapon.visualScale;

                WhiteWingWeapon ww = weaponGo.GetComponent<WhiteWingWeapon>();
                WeaponFireAudio fireAudio = weaponGo.GetComponent<WeaponFireAudio>() ?? weaponGo.AddComponent<WeaponFireAudio>();
                typeof(WeaponFireAudio).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(fireAudio, null);
                ww.Initialize(weapon);

                Vector3 fpWorldBefore = ww.firePoint.position;
                Vector3 rootLocalBefore = ww.transform.localPosition;

                // 발사 직후 밀림(t=0)
                ww.TriggerDrawAndRecoil(10f);
                Vector3 visWorld0 = ww.VisualTransform.position;
                float worldRecoil0 = Vector3.Distance(ww.transform.position, visWorld0);
                Check(Mathf.Abs(worldRecoil0 - 0.07f) < 0.002f, $"t=0 밀림 거리={worldRecoil0:F4} != 0.07");
                Check(Vector3.Distance(ww.firePoint.position, fpWorldBefore) < 0.0001f, "밀림 중 FirePoint 위치 변함");
                Check(Vector3.Distance(ww.transform.localPosition, rootLocalBefore) < 0.0001f, "밀림 중 visualPositionOffset 변함");
                Check(ww.VisualRenderer.sprite == drawSets[0].released, "t=0 스프라이트 != 0번(released)");

                // 좌우 뒤집힘 상태에서도 조준 반대(-X) 밀림 유지 확인
                pivotGo.transform.localScale = new Vector3(1f, -1f, 1f);
                ww.ApplyVisualForElapsed(0f, 0.3f, false);
                float flippedRecoilX = ww.VisualTransform.position.x - ww.transform.position.x;
                Check(Mathf.Abs(flippedRecoilX - (-0.07f)) < 0.002f, $"뒤집힘 시 밀림 X={flippedRecoilX:F4} != -0.07");
                pivotGo.transform.localScale = Vector3.one;

                // 복귀 확인 (t=0.10s)
                ww.ApplyVisualForElapsed(0.10f, 0.3f, false);
                Check(Vector3.Distance(ww.VisualTransform.localPosition, Vector3.zero) < 0.0001f, "t=0.10s 밀림 복귀 실패");
                Check(ww.VisualRenderer.sprite == drawSets[0].drawing, "t=0.10s 스프라이트 != 1번(drawing)");

                // OnDisable 시 밀림 잔존 없음 확인
                ww.TriggerDrawAndRecoil(20f);
                MethodInfo onDisableMethod = typeof(WhiteWingWeapon).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                onDisableMethod?.Invoke(ww, null);
                Check(Vector3.Distance(ww.VisualTransform.localPosition, Vector3.zero) < 0.0001f, "OnDisable 후 밀림 잔존");
                Check(ww.VisualRenderer.sprite == drawSets[0].fullDraw, "OnDisable 후 기본(2번) 복귀 실패");
                sb.AppendLine($"5) 밀림·복귀·뒤집힘·OnDisable: t=0={worldRecoil0:F4}u, flippedX={flippedRecoilX:F4}u, FirePoint/visualOffset 불변, t=0.1s/OnDisable 복귀 OK");

                // 일반 발사 & 차징 발사 풀 스폰 검증
                GameObject normalProj = ww.SpawnProj(Vector2.right, default, 0f, 1f);
                Check(normalProj != null && normalProj.activeSelf && normalProj.name.StartsWith("WhiteWingProj"),
                    $"일반 발사 풀 스폰 실패: {(normalProj != null ? normalProj.name : "null")}");

                GameObject chargedProj = ww.SpawnProj(Vector2.right, default, 1f, 2f);
                Check(chargedProj != null && chargedProj.activeSelf && chargedProj.name.StartsWith("WhiteWingChargedProj"),
                    $"차징 발사 풀 스폰 실패: {(chargedProj != null ? chargedProj.name : "null")}");

                GameObject hitVfx = poolMgr.SpawnFromPool(weapon.hitEffectPrefab, Vector3.zero, Quaternion.identity);
                Check(hitVfx != null && hitVfx.activeSelf && hitVfx.name.StartsWith("WhiteWingHitVFX"),
                    $"타격 이펙트 풀 스폰 실패: {(hitVfx != null ? hitVfx.name : "null")}");

                sb.AppendLine($"6) 풀 스폰 확인: 일반={normalProj?.name}, 차징={chargedProj?.name}, 타격={hitVfx?.name}");

                // 풀 내부 생성 오브젝트까지 정리
                if (normalProj != null) spawnedToDestroy.Add(normalProj);
                if (chargedProj != null) spawnedToDestroy.Add(chargedProj);
                if (hitVfx != null) spawnedToDestroy.Add(hitVfx);
                foreach (GameObject rootObj in preview.GetRootGameObjects())
                {
                    if (!spawnedToDestroy.Contains(rootObj)) spawnedToDestroy.Add(rootObj);
                }
            }
            finally
            {
                // ObjectPoolManager.Instance 복원
                FieldInfo instField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
                instField?.SetValue(null, prevPoolInst);
                foreach (GameObject go in spawnedToDestroy)
                {
                    if (go != null) Object.DestroyImmediate(go);
                }
                EditorSceneManager.ClosePreviewScene(preview);
            }

            // 6. uniqueID로 ItemDatabase 조회 검증
            ItemDatabaseSO db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            ItemDatabase.Initialize(db);
            ItemData foundById = ItemDatabase.GetItemByID("f72a2b4d-65f9-48e4-a9f8-f17d7e80e3c6");
            Check(foundById == weapon, $"uniqueID 조회 실패: {(foundById != null ? foundById.name : "null")}");
            sb.AppendLine($"7) uniqueID 조회: {(foundById != null ? foundById.name : "null")} (KR={weapon.itemName_KR}, EN={weapon.itemName_EN})");

            // 7. 활성 씬 오염 여부 확인
            Scene active = SceneManager.GetActiveScene();
            Check(!active.IsValid() || !active.isDirty, $"검증 후 활성 씬이 dirty 상태: {active.path}");
            sb.AppendLine($"8) 활성 씬 상태: isDirty={(active.IsValid() && active.isDirty)}");

            var output = new StringBuilder();
            output.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count})");
            output.Append(sb);
            foreach (string f in failures) output.AppendLine("FAIL: " + f);
            File.WriteAllText(VerifyPartBResultPath, output.ToString(), Utf8NoBom);
        }

        private sealed class RenameEntry
        {
            public string Kind;
            public string OriginalPath;
            public string NewName;
            public string Guid;
        }

        private static List<RenameEntry> LoadEntries()
        {
            var list = new List<RenameEntry>();
            string[] lines = File.ReadAllLines(GuidBeforePath, Encoding.UTF8);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                string[] parts = lines[i].Split('\t');
                if (parts.Length < 4) continue;
                list.Add(new RenameEntry
                {
                    Kind = parts[0].Trim(),
                    OriginalPath = parts[1].Trim(),
                    NewName = parts[2].Trim(),
                    Guid = parts[3].Trim()
                });
            }
            return list;
        }

        private static void RunPartAVerify()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            var failures = new List<string>();

            List<RenameEntry> entries = LoadEntries();
            int guidOk = 0;
            foreach (RenameEntry e in entries)
            {
                string currentPath = AssetDatabase.GUIDToAssetPath(e.Guid);
                if (string.IsNullOrEmpty(currentPath)) { failures.Add($"GUID 소실: {e.Guid}"); continue; }
                if (!string.Equals(Path.GetFileName(currentPath), e.NewName, StringComparison.Ordinal))
                { failures.Add($"이름 불일치: {currentPath}"); continue; }
                guidOk++;
            }
            sb.AppendLine($"GUID 검증: {guidOk}/{entries.Count} 일치");

            var output = new StringBuilder();
            output.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count})");
            output.Append(sb);
            foreach (string f in failures) output.AppendLine("FAIL: " + f);
            File.WriteAllText(VerifyPartAResultPath, output.ToString(), Utf8NoBom);
        }

        private static void RunSortingFixVerify()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            var failures = new List<string>();
            void Check(bool cond, string msg)
            {
                if (!cond) failures.Add(msg);
            }

            Scene activeBefore = SceneManager.GetActiveScene();
            int activeRootCountBefore = activeBefore.IsValid() ? activeBefore.rootCount : 0;
            bool activeDirtyBefore = activeBefore.IsValid() && activeBefore.isDirty;

            WeaponData whiteWingData = AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponAssetPath);
            GameObject whiteWingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);
            Check(whiteWingData != null, "WhiteWing.asset 로드 실패");
            Check(whiteWingPrefab != null, "WhiteWingWeapon.prefab 로드 실패");

            if (whiteWingPrefab != null)
            {
                Transform vChild = whiteWingPrefab.transform.Find("Visual");
                Transform fChild = whiteWingPrefab.transform.Find("FirePoint");
                Check(vChild != null && vChild.GetSiblingIndex() == 0,
                    $"WhiteWingWeapon.prefab Visual siblingIndex={(vChild != null ? vChild.GetSiblingIndex().ToString() : "null")} != 0");
                Check(fChild != null && fChild.GetSiblingIndex() == 1,
                    $"WhiteWingWeapon.prefab FirePoint siblingIndex={(fChild != null ? fChild.GetSiblingIndex().ToString() : "null")} != 1");
                sb.AppendLine($"0) 프리팹 자식 순서: Visual={vChild?.GetSiblingIndex()}, FirePoint={fChild?.GetSiblingIndex()}");
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            ObjectPoolManager prevPoolInst = ObjectPoolManager.Instance;
            var toDestroy = new List<GameObject>();
            var dummyAssets = new List<Object>();
            try
            {
                typeof(ObjectPoolManager)
                    .GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
                    ?.SetValue(null, null);

                // Player + PlayerCombat + PlayerEightDirectionSprite 구성
                var playerGo = new GameObject("PreviewPlayer");
                SceneManager.MoveGameObjectToScene(playerGo, preview);
                toDestroy.Add(playerGo);

                SpriteRenderer playerSr = playerGo.AddComponent<SpriteRenderer>();
                playerSr.sortingOrder = 10;

                var weaponPointGo = new GameObject("WeaponPoint");
                weaponPointGo.transform.SetParent(playerGo.transform, false);

                PlayerEightDirectionSprite eightDir = playerGo.AddComponent<PlayerEightDirectionSprite>();
                Texture2D dummyTex = new Texture2D(2, 2);
                Sprite dummySprite = Sprite.Create(dummyTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 32f);
                dummyAssets.Add(dummyTex);
                dummyAssets.Add(dummySprite);

                const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(PlayerEightDirectionSprite).GetField("useBoxCharacter", Priv)?.SetValue(eightDir, true);
                typeof(PlayerEightDirectionSprite).GetField("spriteRenderer", Priv)?.SetValue(eightDir, playerSr);
                typeof(PlayerEightDirectionSprite).GetField("idleSprites", Priv)?.SetValue(eightDir, Enumerable.Repeat(dummySprite, 16).ToArray());
                typeof(PlayerEightDirectionSprite).GetField("blinkSprites", Priv)?.SetValue(eightDir, Enumerable.Repeat(dummySprite, 8).ToArray());
                typeof(PlayerEightDirectionSprite).GetField("runSprites", Priv)?.SetValue(eightDir, Enumerable.Repeat(dummySprite, 32).ToArray());
                typeof(PlayerEightDirectionSprite).GetField("dashSprites", Priv)?.SetValue(eightDir, Enumerable.Repeat(dummySprite, 8).ToArray());
                FieldInfo dirIndexField = typeof(PlayerEightDirectionSprite).GetField("directionIndex", Priv);
                dirIndexField?.SetValue(eightDir, 1); // 우하(아래쪽 시선)
                Check(eightDir.IsActive && !eightDir.IsFacingUp, "PlayerEightDirectionSprite 초기 상태(아래 시선) 설정 실패");

                PlayerCombat combat = playerGo.AddComponent<PlayerCombat>();
                typeof(PlayerCombat).GetField("playerSpriteRenderer", Priv)?.SetValue(combat, playerSr);
                typeof(PlayerCombat).GetField("eightDirectionSprite", Priv)?.SetValue(combat, eightDir);
                typeof(PlayerCombat).GetField("weaponPoint", Priv)?.SetValue(combat, weaponPointGo.transform);

                MethodInfo updateSorting = typeof(PlayerCombat).GetMethod("UpdateWeaponSortingOrder", Priv);
                MethodInfo showGenericCharge = typeof(PlayerCombat).GetMethod("ShowGenericChargeEffect", Priv);
                MethodInfo hideGenericCharge = typeof(PlayerCombat).GetMethod("HideGenericChargeEffect", Priv);
                FieldInfo genericChargeField = typeof(PlayerCombat).GetField("genericChargeEffect", Priv);

                MethodInfo spawnWeaponCharge = typeof(ChargeableRangedWeapon).GetMethod("SpawnChargeEffect", Priv);
                MethodInfo clearWeaponCharge = typeof(ChargeableRangedWeapon).GetMethod("ClearChargeEffect", Priv);
                FieldInfo activeWeaponChargeField = typeof(ChargeableRangedWeapon).GetField("activeChargeEffectInstance", Priv);

                // --- A. HEAD 구조(루트 SpriteRenderer) 기준 참조 무기 생성 ---
                var headRefGo = new GameObject("HeadArcSeraphRef");
                headRefGo.transform.SetParent(weaponPointGo.transform, false);
                headRefGo.transform.localPosition = whiteWingData.visualPositionOffset;
                headRefGo.transform.localScale = Vector3.one * whiteWingData.visualScale;
                SpriteRenderer headRootSr = headRefGo.AddComponent<SpriteRenderer>();
                headRootSr.sortingOrder = 2;
                var headFirePointGo = new GameObject("FirePoint");
                headFirePointGo.transform.SetParent(headRefGo.transform, false);
                headFirePointGo.transform.localPosition = whiteWingData.firePointOffset;
                GenericRangedWeapon headWeapon = headRefGo.AddComponent<GenericRangedWeapon>();
                headWeapon.weaponData = whiteWingData;
                headWeapon.firePoint = headFirePointGo.transform;

                int expectedDownOrder = playerSr.sortingOrder + whiteWingData.sortingOrderOffset; // 10 + 5 = 15
                int expectedUpOrder = playerSr.sortingOrder - 1; // 10 - 1 = 9

                // HEAD 기준 값 측정 (아래 시선 / 위 시선)
                combat.currentWeapon = headWeapon;
                dirIndexField?.SetValue(eightDir, 1);
                updateSorting?.Invoke(combat, null);
                int headBodyDown = headRootSr.sortingOrder;
                showGenericCharge?.Invoke(combat, null);
                GameObject headCharge = genericChargeField?.GetValue(combat) as GameObject;
                SpriteRenderer headChargeSr = headCharge != null ? headCharge.GetComponentInChildren<SpriteRenderer>() : null;
                int headChargeDown = headChargeSr != null ? headChargeSr.sortingOrder : int.MinValue;
                dirIndexField?.SetValue(eightDir, 4); // 위 시선
                updateSorting?.Invoke(combat, null);
                int headBodyUp = headRootSr.sortingOrder;
                int headChargeUp = headChargeSr != null ? headChargeSr.sortingOrder : int.MinValue;
                hideGenericCharge?.Invoke(combat, null);
                if (headCharge != null) Object.DestroyImmediate(headCharge);
                dirIndexField?.SetValue(eightDir, 1);
                updateSorting?.Invoke(combat, null);
                sb.AppendLine($"1) HEAD 구조 기준: down(body={headBodyDown}, charge={headChargeDown}), up(body={headBodyUp}, charge={headChargeUp})");
                Check(headBodyDown == expectedDownOrder && headChargeDown == expectedDownOrder + 1, "HEAD 기준 아래 시선 순서 이상");
                Check(headBodyUp == expectedUpOrder && headChargeUp == expectedUpOrder + 1, "HEAD 기준 위 시선 순서 이상");

                // --- B. WhiteWingWeapon 프리팹 마운트 및 일반 차징(ManaCharger) 경로 검증 ---
                GameObject wwGo = Object.Instantiate(whiteWingPrefab, weaponPointGo.transform, false);
                toDestroy.Add(wwGo);
                wwGo.transform.localPosition = whiteWingData.visualPositionOffset;
                wwGo.transform.localScale = Vector3.one * whiteWingData.visualScale;
                WhiteWingWeapon ww = wwGo.GetComponent<WhiteWingWeapon>();
                ww.Initialize(whiteWingData);
                SpriteRenderer wwBodySr = ww.VisualRenderer;
                combat.currentWeapon = ww;

                dirIndexField?.SetValue(eightDir, 1);
                updateSorting?.Invoke(combat, null);
                showGenericCharge?.Invoke(combat, null);
                GameObject genCharge = genericChargeField?.GetValue(combat) as GameObject;
                SpriteRenderer genChargeSr = genCharge != null ? genCharge.GetComponentInChildren<SpriteRenderer>() : null;
                Check(genChargeSr != null, "마나 차저 일반 차징 이펙트 생성 실패");
                for (int i = 0; i < 10; i++) updateSorting?.Invoke(combat, null);
                int wwGenBodyDown = wwBodySr.sortingOrder;
                int wwGenChargeDown = genChargeSr != null ? genChargeSr.sortingOrder : int.MinValue;
                Check(wwGenBodyDown == headBodyDown && wwGenChargeDown == headChargeDown,
                    $"일반 차징 아래 시선(10회 반복) 불일치: body={wwGenBodyDown}(exp {headBodyDown}), charge={wwGenChargeDown}(exp {headChargeDown})");

                dirIndexField?.SetValue(eightDir, 4);
                for (int i = 0; i < 10; i++) updateSorting?.Invoke(combat, null);
                int wwGenBodyUp = wwBodySr.sortingOrder;
                int wwGenChargeUp = genChargeSr != null ? genChargeSr.sortingOrder : int.MinValue;
                Check(wwGenBodyUp == headBodyUp && wwGenChargeUp == headChargeUp,
                    $"일반 차징 위 시선(10회 반복) 불일치: body={wwGenBodyUp}(exp {headBodyUp}), charge={wwGenChargeUp}(exp {headChargeUp})");
                hideGenericCharge?.Invoke(combat, null);
                if (genCharge != null) Object.DestroyImmediate(genCharge);
                sb.AppendLine($"2) 마나 차저 일반 차징(10회 반복): down(body={wwGenBodyDown}, charge={wwGenChargeDown}), up(body={wwGenBodyUp}, charge={wwGenChargeUp})");

                // --- C. 무기 자체 차징(ChargeableRangedWeapon.SpawnChargeEffect) 경로 검증 ---
                dirIndexField?.SetValue(eightDir, 1);
                updateSorting?.Invoke(combat, null);
                spawnWeaponCharge?.Invoke(ww, null);
                GameObject selfCharge = activeWeaponChargeField?.GetValue(ww) as GameObject;
                SpriteRenderer selfChargeSr = selfCharge != null ? selfCharge.GetComponentInChildren<SpriteRenderer>() : null;
                Check(selfChargeSr != null, "무기 자체 차징 이펙트 생성 실패");
                for (int i = 0; i < 10; i++) updateSorting?.Invoke(combat, null);
                int wwSelfBodyDown = wwBodySr.sortingOrder;
                int wwSelfChargeDown = selfChargeSr != null ? selfChargeSr.sortingOrder : int.MinValue;
                Check(wwSelfBodyDown == headBodyDown && wwSelfChargeDown == headChargeDown,
                    $"자체 차징 아래 시선(10회 반복) 불일치: body={wwSelfBodyDown}(exp {headBodyDown}), charge={wwSelfChargeDown}(exp {headChargeDown})");

                dirIndexField?.SetValue(eightDir, 4);
                for (int i = 0; i < 10; i++) updateSorting?.Invoke(combat, null);
                int wwSelfBodyUp = wwBodySr.sortingOrder;
                int wwSelfChargeUp = selfChargeSr != null ? selfChargeSr.sortingOrder : int.MinValue;
                Check(wwSelfBodyUp == headBodyUp && wwSelfChargeUp == headChargeUp,
                    $"자체 차징 위 시선(10회 반복) 불일치: body={wwSelfBodyUp}(exp {headBodyUp}), charge={wwSelfChargeUp}(exp {headChargeUp})");
                clearWeaponCharge?.Invoke(ww, null);
                if (selfCharge != null) Object.DestroyImmediate(selfCharge);
                sb.AppendLine($"3) 무기 자체 차징(10회 반복): down(body={wwSelfBodyDown}, charge={wwSelfChargeDown}), up(body={wwSelfBodyUp}, charge={wwSelfChargeUp})");

                // --- D. 일반·차징 발사 이펙트(SpriteMuzzleFlashEffect) 비교 (WhiteWing vs HEAD 구조) ---
                void CompareFlash(string label, GameObject flashPrefab, Quaternion pointRot, Vector3 pointScale, int aimDirIdx)
                {
                    weaponPointGo.transform.rotation = pointRot;
                    weaponPointGo.transform.localScale = pointScale;
                    dirIndexField?.SetValue(eightDir, aimDirIdx);

                    combat.currentWeapon = headWeapon;
                    updateSorting?.Invoke(combat, null);
                    GameObject refInst = Object.Instantiate(flashPrefab, headWeapon.firePoint.position, headWeapon.firePoint.rotation);
                    SceneManager.MoveGameObjectToScene(refInst, preview);
                    toDestroy.Add(refInst);
                    SpriteMuzzleFlashEffect refFx = refInst.GetComponent<SpriteMuzzleFlashEffect>();
                    refFx.Play(null, headWeapon.firePoint, flashPrefab.transform.localPosition);
                    SpriteRenderer refSr = refInst.GetComponent<SpriteRenderer>();

                    combat.currentWeapon = ww;
                    updateSorting?.Invoke(combat, null);
                    GameObject wwInst = Object.Instantiate(flashPrefab, ww.firePoint.position, ww.firePoint.rotation);
                    SceneManager.MoveGameObjectToScene(wwInst, preview);
                    toDestroy.Add(wwInst);
                    SpriteMuzzleFlashEffect wwFx = wwInst.GetComponent<SpriteMuzzleFlashEffect>();
                    wwFx.Play(null, ww.firePoint, flashPrefab.transform.localPosition);
                    SpriteRenderer wwSr = wwInst.GetComponent<SpriteRenderer>();

                    bool orderEq = wwSr.sortingOrder == refSr.sortingOrder && wwSr.sortingLayerID == refSr.sortingLayerID;
                    bool rotEq = Quaternion.Angle(wwInst.transform.rotation, refInst.transform.rotation) < 0.01f && wwSr.flipY == refSr.flipY;
                    bool scaleEq = Vector3.Distance(wwInst.transform.localScale, refInst.transform.localScale) < 0.0001f;
                    bool posEq = Vector3.Distance(wwInst.transform.position, refInst.transform.position) < 0.0001f;
                    Check(orderEq, $"{label} sortingOrder 불일치: ww={wwSr.sortingOrder}, head={refSr.sortingOrder}");
                    Check(rotEq, $"{label} 회전/flipY 불일치: ww={wwInst.transform.eulerAngles}/flipY={wwSr.flipY}, head={refInst.transform.eulerAngles}/flipY={refSr.flipY}");
                    Check(scaleEq, $"{label} 크기 불일치: ww={wwInst.transform.localScale}, head={refInst.transform.localScale}");
                    Check(posEq, $"{label} 위치 불일치: ww={wwInst.transform.position}, head={refInst.transform.position}");
                    sb.AppendLine($"   - {label}: order={wwSr.sortingOrder}(head={refSr.sortingOrder}), rotZ={wwInst.transform.eulerAngles.z:F1}, flipY={wwSr.flipY}, scale={wwInst.transform.localScale}");
                }

                sb.AppendLine("4) 발사 이펙트 비교 (WhiteWing vs HEAD ArcSeraphWeapon 구조):");
                CompareFlash("일반 발사(우하)", whiteWingData.fireEffectPrefab, Quaternion.identity, Vector3.one, 1);
                CompareFlash("일반 발사(좌상/반전)", whiteWingData.fireEffectPrefab, Quaternion.Euler(0, 0, 180f), new Vector3(1, -1, 1), 4);
                CompareFlash("차징 발사(우하)", whiteWingData.chargedFireEffectPrefab, Quaternion.identity, Vector3.one, 1);
                CompareFlash("차징 발사(좌상/반전)", whiteWingData.chargedFireEffectPrefab, Quaternion.Euler(0, 0, 180f), new Vector3(1, -1, 1), 4);
                weaponPointGo.transform.rotation = Quaternion.identity;
                weaponPointGo.transform.localScale = Vector3.one;

                // --- E. 다른 원거리 무기(Corrosion) 영향 없음 검증 ---
                WeaponData corrosionData = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/Corrosion.asset");
                GameObject corrosionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Combat/Weapons/Corrosion.prefab");
                Check(corrosionData != null && corrosionPrefab != null && corrosionData.fireEffectPrefab != null, "Corrosion 비교 에셋 로드 실패");
                if (corrosionData != null && corrosionPrefab != null && corrosionData.fireEffectPrefab != null)
                {
                    GameObject corGo = Object.Instantiate(corrosionPrefab, weaponPointGo.transform, false);
                    toDestroy.Add(corGo);
                    RangedWeapon corRw = corGo.GetComponent<RangedWeapon>();
                    SpriteRenderer corRootSr = corGo.GetComponent<SpriteRenderer>();
                    Check(corRw != null && corRootSr != null && corRw.firePoint != null, "Corrosion 구조 확인 실패");
                    if (corRw != null && corRootSr != null && corRw.firePoint != null)
                    {
                        corRootSr.sortingOrder = 15;
                        GameObject corFlash = Object.Instantiate(corrosionData.fireEffectPrefab, corRw.firePoint.position, corRw.firePoint.rotation);
                        SceneManager.MoveGameObjectToScene(corFlash, preview);
                        toDestroy.Add(corFlash);
                        SpriteMuzzleFlashEffect corFx = corFlash.GetComponent<SpriteMuzzleFlashEffect>();
                        corFx.Play(null, corRw.firePoint, corrosionData.fireEffectPrefab.transform.localPosition);
                        SpriteRenderer corFlashSr = corFlash.GetComponent<SpriteRenderer>();
                        int corOffset = new SerializedObject(corFx).FindProperty("sortingOrderOffset").intValue;
                        Check(corFlashSr.sortingOrder == 15 + corOffset,
                            $"Corrosion 발사 이펙트 순서 불일치: {corFlashSr.sortingOrder} != {15 + corOffset}");
                        Check(Vector3.Distance(corFlash.transform.localScale, corrosionData.fireEffectPrefab.transform.localScale) < 0.0001f,
                            $"Corrosion 발사 이펙트 크기 불일치: {corFlash.transform.localScale}");
                        sb.AppendLine($"5) 다른 원거리 무기(Corrosion) 검증: weaponOrder=15, flashOrder={corFlashSr.sortingOrder}(exp {15 + corOffset}), scale={corFlash.transform.localScale}");
                    }
                }

                foreach (GameObject rootObj in preview.GetRootGameObjects())
                {
                    if (!toDestroy.Contains(rootObj)) toDestroy.Add(rootObj);
                }
            }
            finally
            {
                typeof(ObjectPoolManager)
                    .GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
                    ?.SetValue(null, prevPoolInst);
                foreach (GameObject go in toDestroy)
                {
                    if (go != null) Object.DestroyImmediate(go);
                }
                foreach (Object asset in dummyAssets)
                {
                    if (asset != null) Object.DestroyImmediate(asset);
                }
                EditorSceneManager.ClosePreviewScene(preview);
            }

            Scene activeAfter = SceneManager.GetActiveScene();
            int activeRootCountAfter = activeAfter.IsValid() ? activeAfter.rootCount : 0;
            bool activeDirtyAfter = activeAfter.IsValid() && activeAfter.isDirty;
            Check(activeRootCountAfter == activeRootCountBefore, $"활성 씬 루트 오브젝트 수 변함: {activeRootCountBefore} -> {activeRootCountAfter}");
            Check(activeDirtyAfter == activeDirtyBefore && !activeDirtyAfter, $"활성 씬 dirty 상태: before={activeDirtyBefore}, after={activeDirtyAfter}");
            sb.AppendLine($"6) 활성 씬 상태: rootCount={activeRootCountBefore}->{activeRootCountAfter}, isDirty={activeDirtyAfter}");

            var output = new StringBuilder();
            output.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count})");
            output.Append(sb);
            foreach (string f in failures) output.AppendLine("FAIL: " + f);
            File.WriteAllText(VerifySortingResultPath, output.ToString(), Utf8NoBom);
        }
    }
}

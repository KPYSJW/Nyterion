using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class StormbringerMuzzleSetup
    {
        public const string OutputDir = "output/stormbringer-muzzle";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Stormbringer/TierMuzzle";
        private const string AnimFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/StormbringerTierMuzzle";
        private const string PrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string StormbringerAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Stormbringer.asset";

        private const float PixelsPerUnit = 32f;
        private const float ClipFps = 25f;
        private static readonly Vector2Int CellSize = new Vector2Int(128, 96);
        private static readonly Vector2 Pivot = new Vector2(0.475f, 0.4933f);
        private const int NormalFrameCount = 6;
        private const int ChargedFrameCount = 7;

        static StormbringerMuzzleSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    Apply();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/apply_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    Verify();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/verify_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/발사 연출/번개부르미 등급별 발사 이펙트 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            IgnitionMuzzleSetup.EnsureFolder(AnimFolder);
            IgnitionMuzzleSetup.EnsureFolder(PrefabFolder);

            WeaponData stormbringer = AssetDatabase.LoadAssetAtPath<WeaponData>(StormbringerAssetPath);
            if (stormbringer == null)
            {
                throw new InvalidOperationException("Stormbringer.asset을 찾을 수 없습니다: " + StormbringerAssetPath);
            }

            string[] tierNames = IgnitionMuzzleSetup.TierNames;
            var normalPrefabs = new GameObject[tierNames.Length];
            var chargedPrefabs = new GameObject[tierNames.Length];
            var log = new List<string>();

            for (int i = 0; i < tierNames.Length; i++)
            {
                string tier = tierNames[i];

                string normalName = "StormbringerMuzzle_" + tier;
                string normalSheetPath = SpriteFolder + "/" + normalName + ".png";
                IgnitionMuzzleSetup.SliceSheet(normalSheetPath, CellSize, NormalFrameCount, Pivot, PixelsPerUnit);
                Sprite[] normalFrames = IgnitionMuzzleSetup.LoadFrames(normalSheetPath);
                if (normalFrames.Length != NormalFrameCount)
                {
                    throw new InvalidOperationException($"{normalName} 프레임 수 불일치: {normalFrames.Length}");
                }
                normalPrefabs[i] = IgnitionMuzzleSetup.CreateOrUpdateEffectAssets(AnimFolder, PrefabFolder, normalName, normalFrames, ClipFps);
                log.Add($"PASS {normalName}: {normalFrames.Length}f, {ClipFps}fps, pivot {Pivot}");

                string chargedName = "StormbringerCharged_" + tier;
                string chargedSheetPath = SpriteFolder + "/" + chargedName + ".png";
                IgnitionMuzzleSetup.SliceSheet(chargedSheetPath, CellSize, ChargedFrameCount, Pivot, PixelsPerUnit);
                Sprite[] chargedFrames = IgnitionMuzzleSetup.LoadFrames(chargedSheetPath);
                if (chargedFrames.Length != ChargedFrameCount)
                {
                    throw new InvalidOperationException($"{chargedName} 프레임 수 불일치: {chargedFrames.Length}");
                }
                chargedPrefabs[i] = IgnitionMuzzleSetup.CreateOrUpdateEffectAssets(AnimFolder, PrefabFolder, chargedName, chargedFrames, ClipFps);
                log.Add($"PASS {chargedName}: {chargedFrames.Length}f, {ClipFps}fps, pivot {Pivot}");
            }

            var serialized = new SerializedObject(stormbringer);
            IgnitionMuzzleSetup.AssignObjectArray(serialized.FindProperty("rarityFireEffectPrefabs"), normalPrefabs);
            IgnitionMuzzleSetup.AssignObjectArray(serialized.FindProperty("rarityChargedFireEffectPrefabs"), chargedPrefabs);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(stormbringer);
            AssetDatabase.SaveAssets();

            log.Add("PASS Stormbringer.asset rarityFireEffectPrefabs(5) / rarityChargedFireEffectPrefabs(5) 연결 완료");
            File.WriteAllLines(OutputDir + "/apply_result.txt", log);
            Debug.Log("[StormbringerMuzzleSetup] 번개부르미 등급별 발사 이펙트 10종 적용 완료");
        }

        [MenuItem("Tools/Nytherion/발사 연출/번개부르미 등급별 발사 이펙트 검증")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            Scene activeBefore = SceneManager.GetActiveScene();
            bool activeDirtyBefore = activeBefore.IsValid() && activeBefore.isDirty;
            int activeRootCountBefore = activeBefore.IsValid() ? activeBefore.rootCount : 0;

            WeaponData stormbringer = AssetDatabase.LoadAssetAtPath<WeaponData>(StormbringerAssetPath);
            Check(stormbringer != null, "Stormbringer.asset 로드");
            if (stormbringer == null)
            {
                File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
                return;
            }

            string[] tierNames = IgnitionMuzzleSetup.TierNames;
            Rarity[] tiers = IgnitionMuzzleSetup.Tiers;

            // 1. 시트 10장, 클립 10개(0.24s/0.28s), 프리팹 10개 검증
            for (int i = 0; i < tierNames.Length; i++)
            {
                string tier = tierNames[i];
                IgnitionMuzzleSetup.VerifySingleAssetSet(
                    SpriteFolder, AnimFolder, PrefabFolder,
                    "StormbringerMuzzle_" + tier, CellSize, NormalFrameCount, Pivot, 0.24f, Check, PixelsPerUnit, ClipFps);
                IgnitionMuzzleSetup.VerifySingleAssetSet(
                    SpriteFolder, AnimFolder, PrefabFolder,
                    "StormbringerCharged_" + tier, CellSize, ChargedFrameCount, Pivot, 0.28f, Check, PixelsPerUnit, ClipFps);
            }

            // 2. Stormbringer.asset 기존 필드 유지 및 새 배열 연결
            Check(stormbringer.fireEffectPrefab != null && stormbringer.fireEffectPrefab.name == "StormbringerMuzzleFlash",
                "Stormbringer.asset 기존 fireEffectPrefab 유지",
                stormbringer.fireEffectPrefab != null ? stormbringer.fireEffectPrefab.name : "null");
            Check(stormbringer.chargedFireEffectPrefab != null && stormbringer.chargedFireEffectPrefab.name == "StormbringerChargedFlash",
                "Stormbringer.asset 기존 chargedFireEffectPrefab 유지",
                stormbringer.chargedFireEffectPrefab != null ? stormbringer.chargedFireEffectPrefab.name : "null");
            Check(stormbringer.chargeEffectPrefab != null && stormbringer.chargeEffectPrefab.name == "StormbringerCharging",
                "Stormbringer.asset 기존 chargeEffectPrefab 유지",
                stormbringer.chargeEffectPrefab != null ? stormbringer.chargeEffectPrefab.name : "null");
            Check(Mathf.Approximately(stormbringer.projectileSpeed, 5f),
                "Stormbringer.asset 탄속 5 확인", $"projectileSpeed={stormbringer.projectileSpeed}");
            Check(Mathf.Abs(stormbringer.firePointOffset.x - 0.15f) <= 0.001f &&
                  Mathf.Abs(stormbringer.firePointOffset.y) <= 0.001f,
                "Stormbringer.asset firePointOffset(0.15,0,0) 유지", stormbringer.firePointOffset.ToString("F3"));
            Check(Mathf.Approximately(stormbringer.visualScale, 0.8f),
                "Stormbringer.asset visualScale 0.8 확인", $"visualScale={stormbringer.visualScale}");
            Check(stormbringer.rarityFireEffectPrefabs != null && stormbringer.rarityFireEffectPrefabs.Length == 5,
                "Stormbringer.asset rarityFireEffectPrefabs 길이 5");
            Check(stormbringer.rarityChargedFireEffectPrefabs != null && stormbringer.rarityChargedFireEffectPrefabs.Length == 5,
                "Stormbringer.asset rarityChargedFireEffectPrefabs 길이 5");

            // 3. 등급 5개 x 평소/차징 선택 및 등급 변경 직후
            WeaponData runtimeWeapon = Object.Instantiate(stormbringer);
            try
            {
                bool allTierSelectionOk = true;
                for (int i = 0; i < tiers.Length; i++)
                {
                    runtimeWeapon.ApplyRarityStats(tiers[i]);
                    GameObject norm = runtimeWeapon.GetFireEffectPrefab(false);
                    GameObject chg = runtimeWeapon.GetFireEffectPrefab(true);
                    bool ok = norm != null && norm.name == "StormbringerMuzzle_" + tierNames[i] &&
                              chg != null && chg.name == "StormbringerCharged_" + tierNames[i];
                    if (!ok) allTierSelectionOk = false;
                }
                Check(allTierSelectionOk, "등급 5개 x 평소/차징 프리팹 선택");

                runtimeWeapon.ApplyRarityStats(Rarity.Common);
                GameObject beforeSwitch = runtimeWeapon.GetFireEffectPrefab(false);
                runtimeWeapon.ApplyRarityStats(Rarity.Legendary);
                GameObject afterSwitch = runtimeWeapon.GetFireEffectPrefab(false);
                Check(beforeSwitch != null && beforeSwitch.name == "StormbringerMuzzle_Common" &&
                      afterSwitch != null && afterSwitch.name == "StormbringerMuzzle_Legendary",
                    "등급 변경 직후 새 등급 프리팹 선택");
            }
            finally
            {
                Object.DestroyImmediate(runtimeWeapon);
            }

            // 4. 미리보기 씬 검증 + 등급별 게임 캡처
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    VerifyInPreviewScene(previewScene, stormbringer, Check);
                    CaptureTierComparisons(previewScene, stormbringer);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            // 5. 인화 결과 불변 검증
            IgnitionMuzzleSetup.Verify();
            string ignitionResultPath = IgnitionMuzzleSetup.OutputDir + "/verify_result.txt";
            bool ignitionPassed = File.Exists(ignitionResultPath) && File.ReadAllText(ignitionResultPath).StartsWith("OVERALL PASS");
            Check(ignitionPassed, "인화 결과 불변(IgnitionMuzzleSetup.Verify PASS)");

            // 6. 활성 씬 청결 확인
            Scene activeAfter = SceneManager.GetActiveScene();
            bool activeDirtyAfter = activeAfter.IsValid() && activeAfter.isDirty;
            int activeRootCountAfter = activeAfter.IsValid() ? activeAfter.rootCount : 0;
            Check(activeRootCountAfter == activeRootCountBefore && activeDirtyAfter == activeDirtyBefore,
                "활성 씬 잔류 물체 없음 및 dirty 변화 없음",
                $"roots {activeRootCountBefore}->{activeRootCountAfter}, dirty {activeDirtyBefore}->{activeDirtyAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[StormbringerMuzzleSetup] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static void VerifyInPreviewScene(Scene previewScene, WeaponData stormbringer, Action<bool, string, string> check)
        {
            MethodInfo staffLateUpdate = typeof(WeaponStaffMotion).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo muzzleLateUpdate = typeof(SpriteMuzzleFlashEffect).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo spawnFrameField = typeof(SpriteMuzzleFlashEffect).GetField("spawnFrame", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo elapsedField = typeof(WeaponStaffMotion).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic);

            var poolGo = new GameObject("PreviewPool");
            SceneManager.MoveGameObjectToScene(poolGo, previewScene);
            var pool = poolGo.AddComponent<ObjectPoolManager>();
            pool.Initialize();

            var weaponPointGo = new GameObject("WeaponPoint");
            SceneManager.MoveGameObjectToScene(weaponPointGo, previewScene);

            GameObject weaponGo = (GameObject)PrefabUtility.InstantiatePrefab(stormbringer.weaponPrefab.gameObject, previewScene);
            weaponGo.transform.SetParent(weaponPointGo.transform, false);
            weaponGo.transform.localPosition = stormbringer.visualPositionOffset;
            weaponGo.transform.localScale = Vector3.one * stormbringer.visualScale;

            var weapon = weaponGo.GetComponent<RangedWeapon>();
            var weaponRenderer = weaponGo.GetComponent<SpriteRenderer>();
            weaponRenderer.sortingOrder = 15;
            weapon.Initialize(stormbringer);
            Transform firePoint = weapon.firePoint;

            check(Mathf.Approximately(weapon.projectileSpeed, 5f), "Initialize 후 런타임 탄속 5 확인", $"weapon.projectileSpeed={weapon.projectileSpeed}");

            GameObject normalEpicPrefab = stormbringer.rarityFireEffectPrefabs[(int)Rarity.Epic];
            GameObject chargedEpicPrefab = stormbringer.rarityChargedFireEffectPrefabs[(int)Rarity.Epic];

            (string name, float angle, Vector3 pointScale)[] poses =
            {
                ("오른쪽", 0f, Vector3.one),
                ("왼쪽(y반전)", 180f, new Vector3(1f, -1f, 1f)),
                ("위", 90f, Vector3.one),
                ("아래", -90f, Vector3.one),
                ("대각45", 45f, Vector3.one),
                ("대각-135(y반전)", -135f, new Vector3(1f, -1f, 1f)),
            };

            bool allPosesOk = true;
            var staffMotion = weaponGo.GetComponent<WeaponStaffMotion>();
            check(staffMotion != null, "WeaponStaffMotion(Shock) 부착 확인", string.Empty);

            foreach (var pose in poses)
            {
                weaponPointGo.transform.position = new Vector3(1.25f, -0.5f, 0f);
                weaponPointGo.transform.rotation = Quaternion.Euler(0f, 0f, pose.angle);
                weaponPointGo.transform.localScale = pose.pointScale;

                GameObject fxGo = pool.SpawnFromPool(normalEpicPrefab, firePoint.position, firePoint.rotation);
                if (fxGo.transform.parent == null && fxGo.scene != previewScene) SceneManager.MoveGameObjectToScene(fxGo, previewScene);
                var fx = fxGo.GetComponent<SpriteMuzzleFlashEffect>();
                var fxRenderer = fxGo.GetComponent<SpriteRenderer>();

                fx.Play(pool, firePoint, normalEpicPrefab.transform.localPosition);

                if (staffMotion != null && staffMotion.enabled)
                {
                    staffMotion.Play(1f, 0f);
                    if (elapsedField != null) elapsedField.SetValue(staffMotion, 0.03f);
                    staffLateUpdate?.Invoke(staffMotion, null);
                }
                muzzleLateUpdate?.Invoke(fx, null);

                float posDiff = Vector3.Distance(fxGo.transform.position, weaponGo.transform.position);
                float rotDiff = Quaternion.Angle(fxGo.transform.rotation, weaponGo.transform.rotation);
                bool scaleSignOk =
                    Mathf.Approximately(Mathf.Sign(fxGo.transform.lossyScale.x), Mathf.Sign(weaponGo.transform.lossyScale.x)) &&
                    Mathf.Approximately(Mathf.Sign(fxGo.transform.lossyScale.y), Mathf.Sign(weaponGo.transform.lossyScale.y));
                bool scaleMagOk =
                    Mathf.Abs(Mathf.Abs(fxGo.transform.lossyScale.x) - stormbringer.visualScale) <= 0.001f &&
                    Mathf.Abs(Mathf.Abs(fxGo.transform.lossyScale.y) - stormbringer.visualScale) <= 0.001f;
                bool orderOk = fxRenderer.sortingOrder == weaponRenderer.sortingOrder + 2;

                if (posDiff > 0.001f || rotDiff > 0.01f || !scaleSignOk || !scaleMagOk || !orderOk)
                {
                    allPosesOk = false;
                    check(false, $"조준/떨림({pose.name})",
                        $"posDiff={posDiff:F5}, rotDiff={rotDiff:F3}, scaleSignOk={scaleSignOk}, scaleMagOk={scaleMagOk}, order={fxRenderer.sortingOrder}/{weaponRenderer.sortingOrder}");
                }

                if (staffMotion != null) staffMotion.StopAndRestore();
                fx.AnimationFinished();
            }

            check(allPosesOk, "6방향 조준·떨림(배율 0.8) 위치 0.001 이내·회전·배율 부호·정렬(무기+2) 일치", string.Empty);

            // 같은 총구에 하나만 남음 (평소->평소, 평소->차징)
            GameObject fx1 = pool.SpawnFromPool(normalEpicPrefab, firePoint.position, firePoint.rotation);
            if (fx1.transform.parent == null && fx1.scene != previewScene) SceneManager.MoveGameObjectToScene(fx1, previewScene);
            var c1 = fx1.GetComponent<SpriteMuzzleFlashEffect>();
            c1.Play(pool, firePoint);

            GameObject fx2 = pool.SpawnFromPool(normalEpicPrefab, firePoint.position, firePoint.rotation);
            if (fx2.transform.parent == null && fx2.scene != previewScene) SceneManager.MoveGameObjectToScene(fx2, previewScene);
            var c2 = fx2.GetComponent<SpriteMuzzleFlashEffect>();
            c2.Play(pool, firePoint);
            check(!fx1.activeSelf && fx2.activeSelf, "같은 총구 연사(평소->평소) 하나만 유지", string.Empty);

            GameObject fx3 = pool.SpawnFromPool(chargedEpicPrefab, firePoint.position, firePoint.rotation);
            if (fx3.transform.parent == null && fx3.scene != previewScene) SceneManager.MoveGameObjectToScene(fx3, previewScene);
            var c3 = fx3.GetComponent<SpriteMuzzleFlashEffect>();
            c3.Play(pool, firePoint);
            check(!fx2.activeSelf && fx3.activeSelf, "같은 총구 전환(평소->차징) 하나만 유지", string.Empty);

            // 분신은 따로 유지
            var cloneMuzzleGo = new GameObject("CloneFirePoint");
            SceneManager.MoveGameObjectToScene(cloneMuzzleGo, previewScene);
            GameObject fxClone = pool.SpawnFromPool(normalEpicPrefab, cloneMuzzleGo.transform.position, Quaternion.identity);
            if (fxClone.transform.parent == null && fxClone.scene != previewScene) SceneManager.MoveGameObjectToScene(fxClone, previewScene);
            var cClone = fxClone.GetComponent<SpriteMuzzleFlashEffect>();
            cClone.Play(pool, cloneMuzzleGo.transform);
            check(fx3.activeSelf && fxClone.activeSelf, "분신 발사 지점 별도 유지", string.Empty);

            // 풀 재사용 첫 프레임
            cClone.AnimationFinished();
            GameObject fxReused = pool.SpawnFromPool(normalEpicPrefab, cloneMuzzleGo.transform.position, Quaternion.identity);
            var cReused = fxReused.GetComponent<SpriteMuzzleFlashEffect>();
            cReused.Play(pool, cloneMuzzleGo.transform);
            Sprite firstFrame = IgnitionMuzzleSetup.LoadFrames(SpriteFolder + "/StormbringerMuzzle_Epic.png")[0];
            check(fxReused.GetComponent<SpriteRenderer>().sprite == firstFrame, "풀 재사용 첫 프레임 재생",
                $"reused={fxReused == fx1 || fxReused == fx2 || fxReused == fxClone}");

            // 재생 중 무기 끄기
            weaponGo.SetActive(false);
            if (spawnFrameField != null) spawnFrameField.SetValue(c3, Time.frameCount - 1);
            muzzleLateUpdate?.Invoke(c3, null);
            check(!fx3.activeSelf, "재생 중 무기 끄기 시 반환", string.Empty);

            cReused.AnimationFinished();
            weaponGo.SetActive(true);
        }

        private static void CaptureTierComparisons(Scene previewScene, WeaponData stormbringer)
        {
            string captureDir = OutputDir + "/captures";
            Directory.CreateDirectory(captureDir);

            var camGo = new GameObject("CaptureCamera");
            SceneManager.MoveGameObjectToScene(camGo, previewScene);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.12f, 0.16f, 1f);
            cam.transform.position = new Vector3(0.4f, 0f, -10f);
            cam.scene = previewScene;

            var weaponGo = new GameObject("CaptureWeapon");
            SceneManager.MoveGameObjectToScene(weaponGo, previewScene);
            weaponGo.transform.position = Vector3.zero;
            weaponGo.transform.localScale = Vector3.one * stormbringer.visualScale;
            var weaponSr = weaponGo.AddComponent<SpriteRenderer>();
            weaponSr.sortingOrder = 10;

            var fxGo = new GameObject("CaptureFx");
            SceneManager.MoveGameObjectToScene(fxGo, previewScene);
            fxGo.transform.position = Vector3.zero;
            fxGo.transform.localScale = Vector3.one * stormbringer.visualScale;
            var fxSr = fxGo.AddComponent<SpriteRenderer>();
            fxSr.sortingOrder = 12;

            var rt = new RenderTexture(320, 240, 24, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Point;
            cam.targetTexture = rt;
            var tex = new Texture2D(320, 240, TextureFormat.RGBA32, false);

            WeaponData runtimeWeapon = Object.Instantiate(stormbringer);
            try
            {
                string[] tierNames = IgnitionMuzzleSetup.TierNames;
                Rarity[] tiers = IgnitionMuzzleSetup.Tiers;

                for (int i = 0; i < tiers.Length; i++)
                {
                    runtimeWeapon.ApplyRarityStats(tiers[i]);
                    weaponSr.sprite = runtimeWeapon.weaponSprite;

                    Sprite[] normalFrames = IgnitionMuzzleSetup.LoadFrames($"{SpriteFolder}/StormbringerMuzzle_{tierNames[i]}.png");
                    fxSr.sprite = normalFrames.Length > 1 ? normalFrames[1] : normalFrames[0];
                    RenderToPng(cam, rt, tex, $"{captureDir}/normal_{tierNames[i]}.png");

                    Sprite[] chargedFrames = IgnitionMuzzleSetup.LoadFrames($"{SpriteFolder}/StormbringerCharged_{tierNames[i]}.png");
                    fxSr.sprite = chargedFrames.Length > 2 ? chargedFrames[2] : chargedFrames[0];
                    RenderToPng(cam, rt, tex, $"{captureDir}/charged_{tierNames[i]}.png");
                }
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(runtimeWeapon);
                Object.DestroyImmediate(fxGo);
                Object.DestroyImmediate(weaponGo);
                Object.DestroyImmediate(camGo);
            }
        }

        private static void RenderToPng(Camera cam, RenderTexture rt, Texture2D tex, string path)
        {
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
    }
}

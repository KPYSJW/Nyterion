using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class IgnitionMuzzleSetup
    {
        public const string OutputDir = "output/ignition-muzzle";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";
        private const string CheckDirtyRequestPath = OutputDir + "/check-dirty.request";

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Ignition/TierMuzzle";
        private const string AnimFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/IgnitionTierMuzzle";
        private const string PrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string IgnitionAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Ignition.asset";
        private const string FrenzyAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Frenzy.asset";

        private const float PixelsPerUnit = 32f;
        private const float ClipFps = 25f;
        private static readonly Vector2Int NormalCell = new Vector2Int(128, 64);
        private static readonly Vector2 NormalPivot = new Vector2(0.5f, 0.5f);
        private const int NormalFrameCount = 8;

        private static readonly Vector2Int ChargedCell = new Vector2Int(160, 96);
        private static readonly Vector2 ChargedPivot = new Vector2(0.4f, 0.5f);
        private const int ChargedFrameCount = 10;

        internal static readonly string[] TierNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        internal static readonly Rarity[] Tiers =
        {
            Rarity.Common,
            Rarity.Uncommon,
            Rarity.Rare,
            Rarity.Epic,
            Rarity.Legendary
        };

        static IgnitionMuzzleSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(CheckDirtyRequestPath))
            {
                File.Delete(CheckDirtyRequestPath);
                try
                {
                    CheckDirtyScenes();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/dirty_check.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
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

        private static void CheckDirtyScenes()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isDirty) continue;
                sb.AppendLine($"DIRTY: {scene.path}");
                string tempCopy = "Assets/__dirty_check_copy.unity";
                try
                {
                    bool saved = EditorSceneManager.SaveScene(scene, tempCopy, true);
                    if (!saved || !File.Exists(tempCopy))
                    {
                        sb.AppendLine("  SaveScene(saveAsCopy=true) failed");
                        continue;
                    }
                    string copyOut = OutputDir + "/dirty_copy_" + Path.GetFileName(scene.path);
                    File.Copy(tempCopy, copyOut, true);
                    sb.AppendLine($"  Saved copy to: {copyOut}");
                }
                finally
                {
                    if (File.Exists(tempCopy)) AssetDatabase.DeleteAsset(tempCopy);
                }
            }
            if (sb.Length == 0) sb.AppendLine("NO_DIRTY_SCENES");
            File.WriteAllText(OutputDir + "/dirty_check.txt", sb.ToString());
        }

        [MenuItem("Tools/Nytherion/발사 연출/인화 등급별 발사 이펙트 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            EnsureFolder(AnimFolder);
            EnsureFolder(PrefabFolder);

            WeaponData ignition = AssetDatabase.LoadAssetAtPath<WeaponData>(IgnitionAssetPath);
            if (ignition == null)
            {
                throw new InvalidOperationException("Ignition.asset을 찾을 수 없습니다: " + IgnitionAssetPath);
            }

            var normalPrefabs = new GameObject[TierNames.Length];
            var chargedPrefabs = new GameObject[TierNames.Length];
            var log = new List<string>();

            for (int i = 0; i < TierNames.Length; i++)
            {
                string tier = TierNames[i];

                string normalName = "IgnitionMuzzle_" + tier;
                string normalSheetPath = SpriteFolder + "/" + normalName + ".png";
                SliceSheet(normalSheetPath, NormalCell, NormalFrameCount, NormalPivot);
                Sprite[] normalFrames = LoadFrames(normalSheetPath);
                if (normalFrames.Length != NormalFrameCount)
                {
                    throw new InvalidOperationException($"{normalName} 프레임 수 불일치: {normalFrames.Length}");
                }
                normalPrefabs[i] = CreateOrUpdateEffectAssets(normalName, normalFrames);
                log.Add($"PASS {normalName}: {normalFrames.Length}f, {ClipFps}fps, pivot {NormalPivot}");

                string chargedName = "IgnitionCharged_" + tier;
                string chargedSheetPath = SpriteFolder + "/" + chargedName + ".png";
                SliceSheet(chargedSheetPath, ChargedCell, ChargedFrameCount, ChargedPivot);
                Sprite[] chargedFrames = LoadFrames(chargedSheetPath);
                if (chargedFrames.Length != ChargedFrameCount)
                {
                    throw new InvalidOperationException($"{chargedName} 프레임 수 불일치: {chargedFrames.Length}");
                }
                chargedPrefabs[i] = CreateOrUpdateEffectAssets(chargedName, chargedFrames);
                log.Add($"PASS {chargedName}: {chargedFrames.Length}f, {ClipFps}fps, pivot {ChargedPivot}");
            }

            var serializedIgnition = new SerializedObject(ignition);
            AssignObjectArray(serializedIgnition.FindProperty("rarityFireEffectPrefabs"), normalPrefabs);
            AssignObjectArray(serializedIgnition.FindProperty("rarityChargedFireEffectPrefabs"), chargedPrefabs);
            serializedIgnition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ignition);
            AssetDatabase.SaveAssets();

            log.Add("PASS Ignition.asset rarityFireEffectPrefabs(5) / rarityChargedFireEffectPrefabs(5) 연결 완료");
            File.WriteAllLines(OutputDir + "/apply_result.txt", log);
            Debug.Log("[IgnitionMuzzleSetup] 인화 등급별 발사 이펙트 10종 적용 완료");
        }

        private delegate void CheckDelegate(bool condition, string label, string detail = "");

        [MenuItem("Tools/Nytherion/발사 연출/인화 등급별 발사 이펙트 검증")]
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

            WeaponData ignition = AssetDatabase.LoadAssetAtPath<WeaponData>(IgnitionAssetPath);
            Check(ignition != null, "Ignition.asset 로드");
            if (ignition == null)
            {
                File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
                return;
            }

            // 1. 시트 10장, 클립 10개, 프리팹 10개 검증
            for (int i = 0; i < TierNames.Length; i++)
            {
                string tier = TierNames[i];
                VerifySingleAssetSet("IgnitionMuzzle_" + tier, NormalCell, NormalFrameCount, NormalPivot, 0.32f, Check);
                VerifySingleAssetSet("IgnitionCharged_" + tier, ChargedCell, ChargedFrameCount, ChargedPivot, 0.40f, Check);
            }

            // 2. Ignition.asset 기존 필드 유지 및 새 배열 연결
            Check(ignition.fireEffectPrefab != null && ignition.fireEffectPrefab.name == "IgnitionMuzzleFlash",
                "Ignition.asset 기존 fireEffectPrefab 유지",
                ignition.fireEffectPrefab != null ? ignition.fireEffectPrefab.name : "null");
            Check(ignition.chargedFireEffectPrefab != null && ignition.chargedFireEffectPrefab.name == "IgnitionChargedFlash",
                "Ignition.asset 기존 chargedFireEffectPrefab 유지",
                ignition.chargedFireEffectPrefab != null ? ignition.chargedFireEffectPrefab.name : "null");
            Check(ignition.firePointOffset == Vector3.zero,
                "Ignition.asset firePointOffset 유지", ignition.firePointOffset.ToString("F3"));
            Check(ignition.rarityFireEffectPrefabs != null && ignition.rarityFireEffectPrefabs.Length == 5,
                "Ignition.asset rarityFireEffectPrefabs 길이 5");
            Check(ignition.rarityChargedFireEffectPrefabs != null && ignition.rarityChargedFireEffectPrefabs.Length == 5,
                "Ignition.asset rarityChargedFireEffectPrefabs 길이 5");

            // 3. 등급 5개 x 평소/차징 선택, 등급 즉시 전환, 빈 배열 무기 폴백
            WeaponData runtimeIgnition = Object.Instantiate(ignition);
            try
            {
                bool allTierSelectionOk = true;
                for (int i = 0; i < Tiers.Length; i++)
                {
                    runtimeIgnition.ApplyRarityStats(Tiers[i]);
                    GameObject norm = runtimeIgnition.GetFireEffectPrefab(false);
                    GameObject chg = runtimeIgnition.GetFireEffectPrefab(true);
                    bool ok = norm != null && norm.name == "IgnitionMuzzle_" + TierNames[i] &&
                              chg != null && chg.name == "IgnitionCharged_" + TierNames[i];
                    if (!ok) allTierSelectionOk = false;
                }
                Check(allTierSelectionOk, "등급 5개 x 평소/차징 프리팹 선택");

                runtimeIgnition.ApplyRarityStats(Rarity.Common);
                GameObject beforeSwitch = runtimeIgnition.GetFireEffectPrefab(false);
                runtimeIgnition.ApplyRarityStats(Rarity.Legendary);
                GameObject afterSwitch = runtimeIgnition.GetFireEffectPrefab(false);
                Check(beforeSwitch != null && beforeSwitch.name == "IgnitionMuzzle_Common" &&
                      afterSwitch != null && afterSwitch.name == "IgnitionMuzzle_Legendary",
                    "등급 변경 직후 새 등급 프리팹 선택");
            }
            finally
            {
                Object.DestroyImmediate(runtimeIgnition);
            }

            WeaponData frenzy = AssetDatabase.LoadAssetAtPath<WeaponData>(FrenzyAssetPath);
            if (frenzy != null)
            {
                GameObject expectedNormal = frenzy.fireEffectPrefab;
                GameObject expectedCharged = frenzy.chargedFireEffectPrefab != null
                    ? frenzy.chargedFireEffectPrefab
                    : frenzy.fireEffectPrefab;
                Check(frenzy.GetFireEffectPrefab(false) == expectedNormal &&
                      frenzy.GetFireEffectPrefab(true) == expectedCharged,
                    "빈 배열 무기(Frenzy) 기존 선택 유지");
            }

            // 4. 스크립트 실행 순서 검증
            int recoilOrder = GetDefaultExecutionOrder(typeof(WeaponCrossbowRecoil));
            int staffMotionOrder = GetDefaultExecutionOrder(typeof(WeaponStaffMotion));
            int muzzleOrder = GetDefaultExecutionOrder(typeof(SpriteMuzzleFlashEffect));
            Check(muzzleOrder > recoilOrder && muzzleOrder > staffMotionOrder,
                "실행 순서(이펙트 LateUpdate가 반동 이후 실행)",
                $"Recoil={recoilOrder}, StaffMotion={staffMotionOrder}, Muzzle={muzzleOrder}");

            // 5. 미리보기 씬에서 실제 무기 프리팹 위치/회전/배율/정렬/반동/겹침/풀 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    VerifyInPreviewScene(previewScene, ignition, Check);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            // 6. 활성 씬 청결 확인
            Scene activeAfter = SceneManager.GetActiveScene();
            bool activeDirtyAfter = activeAfter.IsValid() && activeAfter.isDirty;
            int activeRootCountAfter = activeAfter.IsValid() ? activeAfter.rootCount : 0;
            Check(activeRootCountAfter == activeRootCountBefore && activeDirtyAfter == activeDirtyBefore,
                "활성 씬 잔류 물체 없음 및 dirty 변화 없음",
                $"roots {activeRootCountBefore}->{activeRootCountAfter}, dirty {activeDirtyBefore}->{activeDirtyAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[IgnitionMuzzleSetup] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static void VerifySingleAssetSet(
            string assetName,
            Vector2Int expectedCell,
            int expectedFrames,
            Vector2 expectedPivot,
            float expectedLength,
            CheckDelegate check)
        {
            VerifySingleAssetSet(
                SpriteFolder,
                AnimFolder,
                PrefabFolder,
                assetName,
                expectedCell,
                expectedFrames,
                expectedPivot,
                expectedLength,
                (cond, label, detail) => check(cond, label, detail),
                PixelsPerUnit,
                ClipFps);
        }

        internal static void VerifySingleAssetSet(
            string spriteFolder,
            string animFolder,
            string prefabFolder,
            string assetName,
            Vector2Int expectedCell,
            int expectedFrames,
            Vector2 expectedPivot,
            float expectedLength,
            Action<bool, string, string> check,
            float pixelsPerUnit = PixelsPerUnit,
            float clipFps = ClipFps)
        {
            string sheetPath = spriteFolder + "/" + assetName + ".png";
            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            Sprite[] frames = LoadFrames(sheetPath);

            bool importOk = importer != null &&
                            Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) &&
                            importer.filterMode == FilterMode.Point &&
                            importer.textureCompression == TextureImporterCompression.Uncompressed;
            bool framesOk = frames.Length == expectedFrames && frames.All(s =>
                Mathf.Approximately(s.rect.width, expectedCell.x) &&
                Mathf.Approximately(s.rect.height, expectedCell.y) &&
                Mathf.Abs(s.pivot.x / s.rect.width - expectedPivot.x) <= 0.001f &&
                Mathf.Abs(s.pivot.y / s.rect.height - expectedPivot.y) <= 0.001f);
            check(importOk && framesOk, $"시트 검증 {assetName}",
                $"count={frames.Length}, cell={expectedCell.x}x{expectedCell.y}, pivot={expectedPivot}");

            string clipPath = animFolder + "/" + assetName + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            AnimationEvent[] events = clip != null ? AnimationUtility.GetAnimationEvents(clip) : Array.Empty<AnimationEvent>();
            var settings = clip != null ? AnimationUtility.GetAnimationClipSettings(clip) : null;
            bool clipOk = clip != null &&
                          Mathf.Abs(clip.frameRate - clipFps) <= 0.001f &&
                          Mathf.Abs(clip.length - expectedLength) <= 0.002f &&
                          settings != null && !settings.loopTime &&
                          events.Length == 1 &&
                          events[0].functionName == nameof(SpriteMuzzleFlashEffect.AnimationFinished);
            check(clipOk, $"클립 검증 {assetName}",
                clip != null ? $"len={clip.length:F3}s, fps={clip.frameRate}, events={events.Length}" : "null");

            string prefabPath = prefabFolder + "/" + assetName + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            SpriteMuzzleFlashEffect fx = prefab != null ? prefab.GetComponent<SpriteMuzzleFlashEffect>() : null;
            if (fx != null)
            {
                var so = new SerializedObject(fx);
                bool prefabOk = prefab.transform.localScale == Vector3.one &&
                                so.FindProperty("animationClip").objectReferenceValue == clip &&
                                so.FindProperty("inheritMuzzleTransform").boolValue &&
                                so.FindProperty("muzzleOffset").vector3Value == Vector3.zero &&
                                !so.FindProperty("usePrefabPositionOffset").boolValue &&
                                !so.FindProperty("preserveVerticalOrientation").boolValue &&
                                !so.FindProperty("lockPoseAndSortingOnPlay").boolValue &&
                                so.FindProperty("followWeaponOrigin").boolValue &&
                                so.FindProperty("replaceActiveOnSameMuzzle").boolValue &&
                                so.FindProperty("sortingOrderOffset").intValue == 2;
                check(prefabOk, $"프리팹 설정 검증 {assetName}", string.Empty);
            }
            else
            {
                check(false, $"프리팹 설정 검증 {assetName}", "프리팹 또는 컴포넌트 누락");
            }
        }

        private static void VerifyInPreviewScene(Scene previewScene, WeaponData ignition, CheckDelegate check)
        {
            MethodInfo recoilLateUpdate = typeof(WeaponCrossbowRecoil).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo muzzleLateUpdate = typeof(SpriteMuzzleFlashEffect).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo spawnFrameField = typeof(SpriteMuzzleFlashEffect).GetField("spawnFrame", BindingFlags.Instance | BindingFlags.NonPublic);

            var poolGo = new GameObject("PreviewPool");
            SceneManager.MoveGameObjectToScene(poolGo, previewScene);
            var pool = poolGo.AddComponent<ObjectPoolManager>();
            pool.Initialize();

            var weaponPointGo = new GameObject("WeaponPoint");
            SceneManager.MoveGameObjectToScene(weaponPointGo, previewScene);

            GameObject weaponGo = (GameObject)PrefabUtility.InstantiatePrefab(ignition.weaponPrefab.gameObject, previewScene);
            weaponGo.transform.SetParent(weaponPointGo.transform, false);
            weaponGo.transform.localPosition = ignition.visualPositionOffset;
            weaponGo.transform.localScale = Vector3.one * ignition.visualScale;

            var weapon = weaponGo.GetComponent<RangedWeapon>();
            var weaponRenderer = weaponGo.GetComponent<SpriteRenderer>();
            weaponRenderer.sortingOrder = 15;
            Transform firePoint = weapon.firePoint;

            GameObject normalEpicPrefab = ignition.rarityFireEffectPrefabs[(int)Rarity.Epic];
            GameObject chargedEpicPrefab = ignition.rarityChargedFireEffectPrefabs[(int)Rarity.Epic];
            GameObject legacyPrefab = ignition.fireEffectPrefab;

            // Initialize 전 (firePoint.localPosition == 0.69) + 후 (firePoint.localPosition == 0.00)
            bool preInitFirePointOk = Mathf.Abs(firePoint.localPosition.x - 0.69f) <= 0.01f;
            check(preInitFirePointOk, "Initialize 전 FirePoint 로컬 위치 확인", firePoint.localPosition.ToString("F3"));

            bool VerifyAimSet(string phaseLabel)
            {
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
                var recoil = weaponGo.GetComponent<WeaponCrossbowRecoil>();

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

                    // 반동 시뮬레이션 (Initialize 이후에는 WeaponCrossbowRecoil이 부착되어 있음)
                    if (recoil != null && recoil.enabled)
                    {
                        recoil.PlayLocalBack(1f);
                        recoilLateUpdate?.Invoke(recoil, null);
                    }
                    muzzleLateUpdate?.Invoke(fx, null);

                    float posDiff = Vector3.Distance(fxGo.transform.position, weaponGo.transform.position);
                    float rotDiff = Quaternion.Angle(fxGo.transform.rotation, weaponGo.transform.rotation);
                    bool scaleSignOk =
                        Mathf.Approximately(Mathf.Sign(fxGo.transform.lossyScale.x), Mathf.Sign(weaponGo.transform.lossyScale.x)) &&
                        Mathf.Approximately(Mathf.Sign(fxGo.transform.lossyScale.y), Mathf.Sign(weaponGo.transform.lossyScale.y));
                    bool orderOk = fxRenderer.sortingOrder == weaponRenderer.sortingOrder + 2;

                    if (posDiff > 0.001f || rotDiff > 0.01f || !scaleSignOk || !orderOk)
                    {
                        allPosesOk = false;
                        check(false, $"{phaseLabel} 조준/반동({pose.name})",
                            $"posDiff={posDiff:F5}, rotDiff={rotDiff:F3}, scaleSignOk={scaleSignOk}, order={fxRenderer.sortingOrder}/{weaponRenderer.sortingOrder}");
                    }

                    fx.AnimationFinished();
                }

                check(allPosesOk, $"{phaseLabel} 6방향 조준·반동 일치 및 정렬순서(무기+2)");
                return allPosesOk;
            }

            VerifyAimSet("Initialize 전");

            weapon.Initialize(ignition);
            bool postInitFirePointOk = firePoint.localPosition.sqrMagnitude <= 0.00001f;
            check(postInitFirePointOk, "Initialize 후 FirePoint 로컬 위치 확인", firePoint.localPosition.ToString("F3"));

            VerifyAimSet("Initialize 후");

            // 겹침 방지 검증: 같은 firePoint에서 0.3초보다 빠르게 연사(평소->평소, 평소->차징)
            GameObject fx1 = pool.SpawnFromPool(normalEpicPrefab, firePoint.position, firePoint.rotation);
            if (fx1.transform.parent == null && fx1.scene != previewScene) SceneManager.MoveGameObjectToScene(fx1, previewScene);
            var c1 = fx1.GetComponent<SpriteMuzzleFlashEffect>();
            c1.Play(pool, firePoint);

            GameObject fx2 = pool.SpawnFromPool(normalEpicPrefab, firePoint.position, firePoint.rotation);
            if (fx2.transform.parent == null && fx2.scene != previewScene) SceneManager.MoveGameObjectToScene(fx2, previewScene);
            var c2 = fx2.GetComponent<SpriteMuzzleFlashEffect>();
            c2.Play(pool, firePoint);

            check(!fx1.activeSelf && fx2.activeSelf, "같은 발사 지점 빠른 연사(평소->평소) 시 이전 이펙트 반환");

            GameObject fx3 = pool.SpawnFromPool(chargedEpicPrefab, firePoint.position, firePoint.rotation);
            if (fx3.transform.parent == null && fx3.scene != previewScene) SceneManager.MoveGameObjectToScene(fx3, previewScene);
            var c3 = fx3.GetComponent<SpriteMuzzleFlashEffect>();
            c3.Play(pool, firePoint);

            check(!fx2.activeSelf && fx3.activeSelf, "같은 발사 지점 평소->차징 전환 시 이전 이펙트 반환");

            // 다른 발사 지점(분신 등) 동시 유지
            var otherMuzzleGo = new GameObject("CloneFirePoint");
            SceneManager.MoveGameObjectToScene(otherMuzzleGo, previewScene);
            GameObject fxOther = pool.SpawnFromPool(normalEpicPrefab, otherMuzzleGo.transform.position, Quaternion.identity);
            if (fxOther.transform.parent == null && fxOther.scene != previewScene) SceneManager.MoveGameObjectToScene(fxOther, previewScene);
            var cOther = fxOther.GetComponent<SpriteMuzzleFlashEffect>();
            cOther.Play(pool, otherMuzzleGo.transform);

            check(fx3.activeSelf && fxOther.activeSelf, "서로 다른 발사 지점(본체/분신) 동시 유지");

            // 풀 재사용 뒤 첫 프레임부터 재생
            cOther.AnimationFinished();
            GameObject fxReused = pool.SpawnFromPool(normalEpicPrefab, otherMuzzleGo.transform.position, Quaternion.identity);
            var cReused = fxReused.GetComponent<SpriteMuzzleFlashEffect>();
            cReused.Play(pool, otherMuzzleGo.transform);
            Sprite firstNormalEpic = LoadFrames(SpriteFolder + "/IgnitionMuzzle_Epic.png")[0];
            bool firstFrameOk = fxReused.GetComponent<SpriteRenderer>().sprite == firstNormalEpic;
            check(firstFrameOk, "풀 재사용 뒤 첫 프레임부터 재생",
                $"reusedSameObj={fxReused == fx1 || fxReused == fx2 || fxReused == fxOther}");

            // 재생 중 무기를 끄면 LateUpdate에서 반환
            weaponGo.SetActive(false);
            if (spawnFrameField != null) spawnFrameField.SetValue(c3, Time.frameCount - 1);
            muzzleLateUpdate?.Invoke(c3, null);
            check(!fx3.activeSelf, "재생 중 무기 비활성화 시 이펙트 반환");

            cReused.AnimationFinished();
            weaponGo.SetActive(true);

            // 옵션이 꺼진 기존 이펙트(IgnitionMuzzleFlash)는 겹침 방지 없이 기존 동작 유지
            GameObject leg1 = pool.SpawnFromPool(legacyPrefab, firePoint.position, firePoint.rotation);
            if (leg1.transform.parent == null && leg1.scene != previewScene) SceneManager.MoveGameObjectToScene(leg1, previewScene);
            var lc1 = leg1.GetComponent<SpriteMuzzleFlashEffect>();
            lc1.Play(pool, firePoint);

            GameObject leg2 = pool.SpawnFromPool(legacyPrefab, firePoint.position, firePoint.rotation);
            if (leg2.transform.parent == null && leg2.scene != previewScene) SceneManager.MoveGameObjectToScene(leg2, previewScene);
            var lc2 = leg2.GetComponent<SpriteMuzzleFlashEffect>();
            lc2.Play(pool, firePoint);

            check(!lc1.ReplaceActiveOnSameMuzzle && !lc1.FollowWeaponOrigin && leg1.activeSelf && leg2.activeSelf,
                "옵션 꺼진 기존 이펙트(IgnitionMuzzleFlash) 동작 변화 없음");

            lc1.AnimationFinished();
            lc2.AnimationFinished();
        }

        internal static void SliceSheet(string assetPath, Vector2Int cell, int expectedFrames, Vector2 pivot, float pixelsPerUnit = PixelsPerUnit)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("텍스처 임포터를 찾을 수 없습니다: " + assetPath);
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
            {
                throw new InvalidOperationException("텍스처를 로드할 수 없습니다: " + assetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            // 텍스처 원본 크기 재확인
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            int columns = tex.width / cell.x;
            int rows = tex.height / cell.y;
            if (tex.width % cell.x != 0 || tex.height % cell.y != 0 || columns * rows != expectedFrames)
            {
                throw new InvalidOperationException(
                    $"{assetPath} 크기({tex.width}x{tex.height})가 {cell.x}x{cell.y} x {expectedFrames}와 맞지 않습니다.");
            }

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            var rects = new SpriteRect[expectedFrames];
            string prefix = Path.GetFileNameWithoutExtension(assetPath);
            SpriteAlignment alignment = pivot == new Vector2(0.5f, 0.5f)
                ? SpriteAlignment.Center
                : SpriteAlignment.Custom;

            for (int i = 0; i < expectedFrames; i++)
            {
                var rect = new Rect((i % columns) * cell.x, (rows - 1 - i / columns) * cell.y, cell.x, cell.y);
                SpriteRect existing = previous.FirstOrDefault(v => v.rect == rect);
                rects[i] = new SpriteRect
                {
                    name = existing != null ? existing.name : $"{prefix}_{i}",
                    rect = rect,
                    alignment = alignment,
                    pivot = pivot,
                    spriteID = existing != null ? existing.spriteID : GUID.Generate()
                };
            }

            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        internal static Sprite[] LoadFrames(string sheetPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(sheetPath)
                .OfType<Sprite>()
                .OrderByDescending(s => s.rect.y)
                .ThenBy(s => s.rect.x)
                .ToArray();
        }

        private static GameObject CreateOrUpdateEffectAssets(string assetName, Sprite[] frames)
        {
            return CreateOrUpdateEffectAssets(AnimFolder, PrefabFolder, assetName, frames, ClipFps);
        }

        internal static GameObject CreateOrUpdateEffectAssets(
            string animFolder,
            string prefabFolder,
            string assetName,
            Sprite[] frames,
            float clipFps = ClipFps)
        {
            string clipPath = animFolder + "/" + assetName + ".anim";
            string controllerPath = animFolder + "/" + assetName + ".controller";
            string prefabPath = prefabFolder + "/" + assetName + ".prefab";

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = clipFps;
            clip.wrapMode = WrapMode.Once;
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / clipFps, value = frames[i] };
            }
            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = false;
            clipSettings.startTime = 0f;
            clipSettings.stopTime = frames.Length / clipFps;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent
                {
                    time = keys[frames.Length - 1].time,
                    functionName = nameof(SpriteMuzzleFlashEffect.AnimationFinished)
                }
            });
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Fire");
            if (state == null) state = machine.AddState("Fire");
            state.motion = clip;
            state.speed = 1f;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject root = existingPrefab != null ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject(assetName);
            GameObject saved;
            try
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                var effect = root.GetComponent<SpriteMuzzleFlashEffect>() ?? root.AddComponent<SpriteMuzzleFlashEffect>();
                var so = new SerializedObject(effect);
                so.FindProperty("animationClip").objectReferenceValue = clip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = false;
                so.FindProperty("lockPoseAndSortingOnPlay").boolValue = false;
                so.FindProperty("followWeaponOrigin").boolValue = true;
                so.FindProperty("replaceActiveOnSameMuzzle").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 2;
                so.FindProperty("minimumSortingOrder").intValue = -32768;
                so.ApplyModifiedPropertiesWithoutUndo();

                var renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                if (renderer.sharedMaterial == null)
                {
                    renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                }
                renderer.enabled = true;

                var animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = false;

                saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                if (existingPrefab != null) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            return saved;
        }

        internal static void AssignObjectArray(SerializedProperty arrayProp, GameObject[] items)
        {
            arrayProp.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        internal static int GetDefaultExecutionOrder(Type type)
        {
            var attr = type.GetCustomAttribute<DefaultExecutionOrder>();
            return attr != null ? attr.order : 0;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.Test;
using TMPro;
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
    public static class RideDroneAmmoRelicSetup
    {
        public const string PlasmaProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/RideDronePlasmaProj.prefab";
        public const string PlasmaMuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/RideDronePlasmaMuzzle.prefab";
        public const string PlasmaHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/RideDronePlasmaHit.prefab";

        public const string BurstFeederRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneBurstFeeder.asset";
        public const string PlasmaMagazineRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DronePlasmaMagazine.asset";

        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/RideDrone";
        private const string RelicIconFolder = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/RideDrone";

        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string EpicRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";

        private const string OutputDir = "output/ridedrone_ammo";
        private const string RequestFile = OutputDir + "/setup.request";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 PlasmaMuzzlePivot = new Vector2(3f / 28f, 0.5f);

        private static readonly float[] PlasmaBulletFrameDurations = { 0.05f, 0.05f, 0.05f, 0.05f };
        private static readonly float[] PlasmaMuzzleFrameDurations = { 0.035f, 0.035f, 0.035f, 0.035f };
        private static readonly float[] PlasmaHitFrameDurations = { 0.04f, 0.04f, 0.04f, 0.04f, 0.04f, 0.04f };

        static RideDroneAmmoRelicSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile))
            {
                return;
            }

            string request = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
            Directory.CreateDirectory(OutputDir);

            bool setupCompleted = false;
            try
            {
                if (request == "verify")
                {
                    setupCompleted = true;
                    VerifyAll();
                }
                else if (request == "update_mounted_and_art")
                {
                    ApplyMountedOnlyAndArtUpdates();
                    setupCompleted = true;
                    VerifyAll();
                }
                else if (request == "all")
                {
                    CreateAssets();
                    setupCompleted = true;
                    VerifyAll();
                }
                else
                {
                    CreateAssets();
                    setupCompleted = true;
                }
            }
            catch (Exception error)
            {
                string targetLog = setupCompleted
                    ? OutputDir + "/verification.txt"
                    : OutputDir + "/setup.txt";
                File.WriteAllText(targetLog, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/RideDrone/드론 전용 설명·레이저 충돌 6프레임 반영")]
        public static void ApplyMountedOnlyAndArtUpdates()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("에셋 갱신은 편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);

            // 1. 교체된 RideDrone_Plasma_Hit.png 재임포트 (336x56, 56x56 x 6, .meta/슬라이스 유지)
            AssetDatabase.ImportAsset($"{VfxSpriteFolder}/RideDrone_Plasma_Hit.png", ImportAssetOptions.ForceSynchronousImport);

            // 2. RideDrone_Laser_Impact.png 64x64 x 6프레임 재슬라이스 (파일 GUID 유지)
            Sprite[] laserImpactFrames = ImportSheet(
                $"{VfxSpriteFolder}/RideDrone_Laser_Impact.png",
                new Vector2Int(64, 64),
                CenterPivot);
            if (laserImpactFrames.Length != 6)
            {
                throw new InvalidOperationException($"RideDrone_Laser_Impact 프레임 수 불일치: {laserImpactFrames.Length} != 6");
            }

            // 3. RideDroneLaser.prefab의 impactFrames(6개)와 impactFrameDuration(0.05)만 갱신
            GameObject laserContents = PrefabUtility.LoadPrefabContents(RideDroneStage2Setup.LaserVfxPrefabPath);
            try
            {
                Transform impactT = laserContents.transform.Find("Impact");
                if (impactT != null && impactT.TryGetComponent(out SpriteRenderer impactSr))
                {
                    impactSr.sprite = laserImpactFrames[0];
                }

                RideDroneLaser laser = laserContents.GetComponent<RideDroneLaser>();
                if (laser == null)
                {
                    throw new InvalidOperationException("RideDroneLaser.prefab에서 RideDroneLaser 컴포넌트를 찾을 수 없습니다.");
                }

                SerializedObject so = new SerializedObject(laser);
                SerializedProperty impactFramesProp = so.FindProperty("impactFrames");
                impactFramesProp.arraySize = laserImpactFrames.Length;
                for (int i = 0; i < laserImpactFrames.Length; i++)
                {
                    impactFramesProp.GetArrayElementAtIndex(i).objectReferenceValue = laserImpactFrames[i];
                }
                so.FindProperty("impactFrameDuration").floatValue = 0.05f;
                so.FindProperty("screenEdgeOvershoot").floatValue = 0.1f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(laserContents, RideDroneStage2Setup.LaserVfxPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("RideDroneLaser.prefab 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(laserContents);
            }

            // 4. 기존 드론 유물 4종 설명(KR/EN 및 effectModules 설명)만 갱신
            UpdateRelicDescriptions(
                RideDroneStage2Setup.ThrusterRelicPath,
                "탑승 드론 장착 시 이동 속도 +18% (레벨당 +2%p), 대시 재사용 대기시간 -8% (레벨당 -1.5%p), 대시 거리 +20%.",
                "While riding the Ride Drone, gain +18% move speed (+2pp per level), -8% dash cooldown (-1.5pp per level), and +20% dash distance.",
                "탑승 드론 장착 시 이동 속도와 대시 성능을 강화합니다.",
                "Improves move speed and dash mobility while riding the Ride Drone.");

            UpdateRelicDescriptions(
                RideDroneStage2Setup.BombBayRelicPath,
                "탑승 드론 장착 시 전투 중 8초마다 공격력의 180% (레벨당 +20%p) 피해를 주는 폭탄 로봇을 투하합니다 (최대 3기).",
                "While riding the Ride Drone, deploys a bomb bot every 8s during combat that deals 180% attack damage (+20pp per level), up to 3 active.",
                "탑승 드론 장착 시 전투 중 주기적으로 적을 추적해 폭발하는 폭탄 로봇을 투하합니다.",
                "While riding the Ride Drone, periodically deploys bomb bots during combat that chase enemies and explode.");

            UpdateRelicDescriptions(
                RideDroneStage2Setup.ShieldCoreRelicPath,
                "탑승 드론 장착 시 최대 체력의 22.5% (레벨당 +3%p) 피해를 흡수하는 보호막을 생성합니다. 파괴 후 7초 뒤 재생성됩니다.",
                "While riding the Ride Drone, generates a shield absorbing 22.5% of max health (+3pp per level), regenerating 7s after breaking.",
                "탑승 드론 장착 시 최대 체력 비례 전용 보호막을 주기적으로 생성합니다.",
                "While riding the Ride Drone, periodically generates a dedicated shield scaling with max health.");

            UpdateRelicDescriptions(
                RideDroneStage2Setup.FocusCrystalRelicPath,
                "탑승 드론 장착 시 공격하면 3.5초마다 예열 후 0.6초 동안 적을 관통하는 레이저를 발사해 0.1초마다 공격력의 43.75% (레벨당 +5%p) 피해를 줍니다.",
                "While riding the Ride Drone, attacking every 3.5s charges and fires a piercing laser for 0.6s dealing 43.75% attack damage (+5pp per level) every 0.1s.",
                "탑승 드론 장착 시 공격하면 주기적으로 마우스 방향을 따라가는 관통 레이저를 발사합니다.",
                "While riding the Ride Drone, periodically fires a piercing laser toward the cursor when attacking.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 드론 전용 설명 4종 갱신, RideDrone_Plasma_Hit 재임포트, RideDrone_Laser_Impact 64x64 6프레임 및 RideDroneLaser.prefab(impactFrames 6개, 0.05s) 반영 완료\n";
            File.WriteAllText(OutputDir + "/mounted_art_setup.txt", summary, Encoding.UTF8);
            Debug.Log("[RideDroneAmmoRelicSetup] " + summary);
        }

        private static void UpdateRelicDescriptions(
            string assetPath,
            string descKr,
            string descEn,
            string moduleDescKr,
            string moduleDescEn)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
            if (relic == null) throw new InvalidOperationException("유물 에셋 누락: " + assetPath);
            relic.description_KR = descKr;
            relic.description_EN = descEn;
            if (relic.effectModules != null && relic.effectModules.Count > 0)
            {
                relic.effectModules[0].description_KR = moduleDescKr;
                relic.effectModules[0].description_EN = moduleDescEn;
            }
            EditorUtility.SetDirty(relic);
        }

        [MenuItem("Tools/Nytherion/RideDrone/탄약 유물 2종 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("탄약 유물 2종 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            EnsureFolder(AnimationFolder);
            EnsureFolder("Assets/Prefabs/Gameplay/Combat/Proj");
            EnsureFolder("Assets/Prefabs/Gameplay/Combat/VFX");
            EnsureFolder("Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility");

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO epicRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicPoolPath);
            if (spriteMaterial == null || relicDatabase == null || epicRelicPool == null)
            {
                throw new InvalidOperationException("Sprites-Default, RelicDatabase 또는 Epic_Relic 가챠 풀을 찾을 수 없습니다.");
            }

            string[] originalRelicDbLines = File.ReadAllLines(RelicDatabasePath);
            string[] originalEpicPoolLines = File.ReadAllLines(EpicRelicPoolPath);

            // 1. 플라즈마 VFX 시트 및 유물 아이콘 2종 임포트
            Sprite[] bulletFrames = ImportSheet($"{VfxSpriteFolder}/RideDrone_Plasma_Bullet.png", new Vector2Int(24, 12), CenterPivot);
            Sprite[] muzzleFrames = ImportSheet($"{VfxSpriteFolder}/RideDrone_Plasma_Muzzle.png", new Vector2Int(28, 24), PlasmaMuzzlePivot);
            Sprite[] hitFrames = ImportSheet($"{VfxSpriteFolder}/RideDrone_Plasma_Hit.png", new Vector2Int(56, 56), CenterPivot);
            Sprite burstFeederIcon = ImportSingle($"{RelicIconFolder}/DroneBurstFeeder.png");
            Sprite plasmaMagazineIcon = ImportSingle($"{RelicIconFolder}/DronePlasmaMagazine.png");

            if (bulletFrames.Length != 4 || muzzleFrames.Length != 4 || hitFrames.Length != 6 ||
                burstFeederIcon == null || plasmaMagazineIcon == null)
            {
                throw new InvalidOperationException(
                    $"플라즈마 VFX/아이콘 임포트 실패 (bullet={bulletFrames.Length}, muzzle={muzzleFrames.Length}, hit={hitFrames.Length})");
            }

            // 2. 애니메이션 클립 및 컨트롤러 생성
            AnimatorController bulletController = CreateTimedAnimation(
                "RideDronePlasmaBullet", bulletFrames, PlasmaBulletFrameDurations, true, null, out _);
            AnimatorController muzzleController = CreateTimedAnimation(
                "RideDronePlasmaMuzzle", muzzleFrames, PlasmaMuzzleFrameDurations, false,
                nameof(SpriteMuzzleFlashEffect.AnimationFinished), out AnimationClip muzzleClip);
            AnimatorController hitController = CreateTimedAnimation(
                "RideDronePlasmaHit", hitFrames, PlasmaHitFrameDurations, false,
                nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

            // 3. 타격 이펙트 프리팹
            GameObject hitPrefab = CreateOrUpdatePrefab(PlasmaHitPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = hitFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = hitController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "RideDronePlasmaHit";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 4. 총구 화염 프리팹
            GameObject muzzlePrefab = CreateOrUpdatePrefab(PlasmaMuzzlePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = muzzleFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.flipX = false;
                sr.flipY = false;
                sr.enabled = true;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = muzzleController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.enabled = false;

                SpriteMuzzleFlashEffect flash = EnsureComponent<SpriteMuzzleFlashEffect>(root);
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("animationClip").objectReferenceValue = muzzleClip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 5;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 5. 플라즈마 투사체 프리팹
            GameObject projPrefab = CreateOrUpdatePrefab(PlasmaProjPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = bulletFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = bulletController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Rigidbody2D body = EnsureComponent<Rigidbody2D>(root);
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                CircleCollider2D strayCircle = root.GetComponent<CircleCollider2D>();
                if (strayCircle != null) Object.DestroyImmediate(strayCircle);

                // 플라즈마탄 머리·몸통(24x12 @ 32PPU, x=9..22 실체 14x8px)에 맞춘 가로 캡슐 트리거
                CapsuleCollider2D collider = EnsureComponent<CapsuleCollider2D>(root);
                collider.isTrigger = true;
                collider.direction = CapsuleDirection2D.Horizontal;
                collider.offset = new Vector2(0.11f, 0f);
                collider.size = new Vector2(0.44f, 0.25f);

                CollisionObject collision = EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = hitPrefab;
                collision.poolTag = "RideDronePlasmaProj";
                collision.alignHitEffectToIncomingDirection = true;

                EnsureComponent<PlasmaExplosionModifier>(root);

                AutoReturnToPool lifetime = EnsureComponent<AutoReturnToPool>(root);
                SerializedObject so = new SerializedObject(lifetime);
                so.FindProperty("poolTag").stringValue = "RideDronePlasmaProj";
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 6. 유물 에셋 2종 생성/갱신
            RelicData burstFeederRelic = CreateOrUpdateBurstFeederRelic(burstFeederIcon);
            RelicData plasmaMagazineRelic = CreateOrUpdatePlasmaMagazineRelic(plasmaMagazineIcon, projPrefab, muzzlePrefab);

            // 7. RelicDatabase 및 Epic_Relic 가챠 풀 등록 (중복 방지, 기존 줄 보존)
            RelicData[] newRelics = { burstFeederRelic, plasmaMagazineRelic };
            foreach (RelicData relic in newRelics)
            {
                if (!relicDatabase.allRelics.Contains(relic))
                {
                    relicDatabase.allRelics.Add(relic);
                    EditorUtility.SetDirty(relicDatabase);
                }
                RegisterInPoolIfMissing(epicRelicPool, relic);
            }

            AssetDatabase.SaveAssets();
            RestorePreservedLines(RelicDatabasePath, originalRelicDbLines);
            RestorePreservedLines(EpicRelicPoolPath, originalEpicPoolLines);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 탑승 드론 탄약 유물 2종 에셋·프리팹 생성 및 DB/Epic 가챠 풀 등록 완료\n" +
                $"Relics: {BurstFeederRelicPath} (Epic), {PlasmaMagazineRelicPath} (Epic)\n" +
                $"Prefabs: {PlasmaProjPrefabPath}, {PlasmaMuzzlePrefabPath}, {PlasmaHitPrefabPath}\n";
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[RideDroneAmmoRelicSetup] " + summary);
        }

        [MenuItem("Tools/Nytherion/RideDrone/탄약 유물 2종 전체 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
            {
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            List<string> results = new List<string>();

            VerifyAssetsAndRegistrations(results);
            VerifyGameplayBehaviors(results);

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);

            bool anyFail = results.Any(line => line.StartsWith("FAIL "));
            if (anyFail)
            {
                Debug.LogError("[RideDroneAmmoRelicSetup] 검증 실패 항목 존재:\n" + report);
            }
            else
            {
                Debug.Log("[RideDroneAmmoRelicSetup] 검증 완료:\n" + report);
            }
        }

        private static void VerifyAssetsAndRegistrations(List<string> results)
        {
            RunVerificationStep(results, "에셋·임포트·DB·가챠 등록 검증", () =>
            {
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
                GachaPoolSO epicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicPoolPath);
                RelicData burstRelic = AssetDatabase.LoadAssetAtPath<RelicData>(BurstFeederRelicPath);
                RelicData plasmaRelic = AssetDatabase.LoadAssetAtPath<RelicData>(PlasmaMagazineRelicPath);
                GameObject projPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaProjPrefabPath);
                GameObject muzzlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaMuzzlePrefabPath);
                GameObject hitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaHitPrefabPath);

                if (relicDb == null || epicPool == null || burstRelic == null || plasmaRelic == null ||
                    projPrefab == null || muzzlePrefab == null || hitPrefab == null)
                {
                    throw new InvalidOperationException("필수 에셋 또는 프리팹 누락");
                }

                foreach (Object asset in new Object[] { burstRelic, plasmaRelic, projPrefab, muzzlePrefab, hitPrefab })
                {
                    AssertNoMissingObjectReferences(asset);
                }

                // DB 및 가챠 풀 중복 없는 등록 확인
                if (relicDb.allRelics.Count(r => r == burstRelic) != 1 ||
                    relicDb.allRelics.Count(r => r == plasmaRelic) != 1)
                {
                    throw new InvalidOperationException("RelicDatabase 등록 횟수 오류");
                }

                if (epicPool.items.Count(e => e.item == burstRelic && e.weight == 100) != 1 ||
                    epicPool.items.Count(e => e.item == plasmaRelic && e.weight == 100) != 1)
                {
                    throw new InvalidOperationException("Epic_Relic 가챠 풀 등록 오류");
                }

                if (burstRelic.rarity != Rarity.Epic || plasmaRelic.rarity != Rarity.Epic ||
                    burstRelic.Image == null || plasmaRelic.Image == null)
                {
                    throw new InvalidOperationException("유물 등급 또는 아이콘 누락");
                }

                // 프리팹 구성 검증
                CollisionObject colObj = projPrefab.GetComponent<CollisionObject>();
                PlasmaExplosionModifier plasmaMod = projPrefab.GetComponent<PlasmaExplosionModifier>();
                CapsuleCollider2D capCol = projPrefab.GetComponent<CapsuleCollider2D>();
                if (colObj == null || colObj.hitEffectPrefab != hitPrefab || colObj.poolTag != "RideDronePlasmaProj" ||
                    plasmaMod == null || capCol == null || !capCol.isTrigger || capCol.direction != CapsuleDirection2D.Horizontal)
                {
                    throw new InvalidOperationException("RideDronePlasmaProj 프리팹 설정 불일치");
                }

                // 스프라이트 임포트 설정·프레임·피벗 검증 (교체된 아트의 슬라이스 4/6/6 및 참조 누락 없음 포함)
                AssertSheet($"{VfxSpriteFolder}/RideDrone_Plasma_Bullet.png", 4, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/RideDrone_Plasma_Muzzle.png", 4, PlasmaMuzzlePivot);
                AssertSheet($"{VfxSpriteFolder}/RideDrone_Plasma_Hit.png", 6, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/RideDrone_Laser_Impact.png", 6, CenterPivot);
                AssertImporterSettings($"{RelicIconFolder}/DroneBurstFeeder.png");
                AssertImporterSettings($"{RelicIconFolder}/DronePlasmaMagazine.png");

                GameObject laserPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RideDroneStage2Setup.LaserVfxPrefabPath);
                if (laserPrefab == null) throw new InvalidOperationException("RideDroneLaser.prefab 누락");
                AssertNoMissingObjectReferences(laserPrefab);
                RideDroneLaser laserComp = laserPrefab.GetComponent<RideDroneLaser>();
                SerializedObject laserSo = new SerializedObject(laserComp);
                SerializedProperty impactProp = laserSo.FindProperty("impactFrames");
                float impactDur = laserSo.FindProperty("impactFrameDuration").floatValue;
                if (impactProp.arraySize != 6 || Mathf.Abs(impactDur - 0.05f) > 0.001f)
                    throw new InvalidOperationException($"RideDroneLaser impactFrames/duration 불일치: len={impactProp.arraySize}, dur={impactDur:F3}");
                for (int i = 0; i < 6; i++)
                {
                    if (impactProp.GetArrayElementAtIndex(i).objectReferenceValue == null)
                        throw new InvalidOperationException($"RideDroneLaser impactFrames[{i}] 참조 누락");
                }

                results.Add("PASS 에셋·임포트·DB·가챠 등록 검증: 프리팹 4종/유물 2종 누락 참조 0건, 32PPU·Point·Uncompressed·피벗·슬라이스(Muzzle4/Hit6/LaserImpact6, 0.05s) 일치, DB/Epic_Relic 각 1회");
            });
        }

        private static void VerifyGameplayBehaviors(List<string> results)
        {
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(testScene);
            Vector3 testOrigin = new Vector3(500f, 500f, 0f);
            BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

            GameObject poolRoot = null;
            PlayerManager pm = null;
            RideDroneWeapon drone = null;
            RideDroneWeapon cloneDrone = null;
            RideDroneRelicRuntime runtime = null;
            WeaponData originalDroneData = AssetDatabase.LoadAssetAtPath<WeaponData>(RideDroneWeaponSetup.DataPath);
            WeaponData droneData = Object.Instantiate(originalDroneData);
            droneData.fireSound = null;
            droneData.fireSoundVariants = null;
            List<EnemyData> createdEnemyData = new List<EnemyData>();

            RelicData burstRelic = AssetDatabase.LoadAssetAtPath<RelicData>(BurstFeederRelicPath);
            RelicData plasmaRelic = AssetDatabase.LoadAssetAtPath<RelicData>(PlasmaMagazineRelicPath);
            DroneBurstFeederRelicEffect burstEffect = burstRelic.effectModules[0].effects[0] as DroneBurstFeederRelicEffect;
            DronePlasmaMagazineRelicEffect plasmaEffect = plasmaRelic.effectModules[0].effects[0] as DronePlasmaMagazineRelicEffect;

            try
            {
                // ObjectPoolManager 초기화 (편집 모드이므로 풀 사전 생성 및 CollisionObject.Awake 명시 호출)
                poolRoot = new GameObject("AmmoVerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, testScene);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                InvokeOptionalLifecycle(pool, "Awake");
                GameObject plasmaProjPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaProjPrefabPath);
                GameObject plasmaHitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaHitPrefabPath);
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = originalDroneData.projectilePrefab.name, prefab = originalDroneData.projectilePrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = originalDroneData.hitEffectPrefab.name, prefab = originalDroneData.hitEffectPrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = plasmaProjPrefab.name, prefab = plasmaProjPrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = plasmaHitPrefab.name, prefab = plasmaHitPrefab, size = 8 }
                };
                pool.Initialize();
                foreach (CollisionObject col in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                {
                    InvokeOptionalLifecycle(col, "Awake");
                }
                foreach (PlasmaExplosionModifier mod in poolRoot.GetComponentsInChildren<PlasmaExplosionModifier>(true))
                {
                    InvokeOptionalLifecycle(mod, "Awake");
                }

                // EventManager 초기화
                GameObject eventMgrObj = new GameObject("AmmoVerifyEventManager");
                SceneManager.MoveGameObjectToScene(eventMgrObj, testScene);
                EventManager eventManager = eventMgrObj.AddComponent<EventManager>();

                // Player 생성
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                GameObject playerObj = Object.Instantiate(playerPrefab);
                SceneManager.MoveGameObjectToScene(playerObj, testScene);
                playerObj.transform.position = testOrigin;

                pm = playerObj.GetComponent<PlayerManager>();
                PlayerCombat combat = playerObj.GetComponent<PlayerCombat>();
                InvokeOptionalLifecycle(combat, "Awake");
                pm.Initialize();
                typeof(PlayerManager).GetField("eventManager", privateInstance)?.SetValue(pm, eventManager);
                typeof(PlayerManager).GetField("objectPool", privateInstance)?.SetValue(pm, pool);
                pm.currentPlayerData.rangedSpeed = 1f;
                pm.currentPlayerData.extraProjectiles = 0f;
                pm.currentPlayerData.projectileSizeMultiplier = 1f;

                // RideDrone 장착
                GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RideDroneWeaponSetup.WeaponPrefabPath);
                GameObject droneObj = Object.Instantiate(dronePrefab, playerObj.transform);
                drone = droneObj.GetComponent<RideDroneWeapon>();
                InvokeOptionalLifecycle(drone, "Awake");
                drone.Initialize(droneData);
                combat.currentWeapon = drone;

                runtime = RideDroneRelicRuntime.GetOrCreate(pm);

                GameObject originalProjRef = originalDroneData.projectilePrefab;
                GameObject originalMuzzleRef = originalDroneData.fireEffectPrefab;
                float baseShotDamage = droneData.damage * drone.CurrentDamageMultiplier;

                // 1. 레벨 1~7 발사 수·피해 배율 (+ 범위 밖 클램프)
                RunVerificationStep(results, "연발 급탄기 레벨 1~7 발사 수·배율", () =>
                {
                    int[] expectedShots = { 2, 2, 2, 3, 3, 3, 4 };
                    float[] expectedMults = { 0.60f, 0.65f, 0.70f, 0.70f, 0.75f, 0.80f, 0.80f };

                    // 범위 밖 레벨 클램프 확인
                    burstEffect.EvaluateLevel(0, out int lowShots, out float lowMult);
                    burstEffect.EvaluateLevel(99, out int highShots, out float highMult);
                    if (lowShots != 2 || Mathf.Abs(lowMult - 0.60f) > 0.001f ||
                        highShots != 4 || Mathf.Abs(highMult - 0.80f) > 0.001f)
                    {
                        throw new InvalidOperationException("레벨 범위 밖 클램프 실패");
                    }

                    for (int lv = 1; lv <= 7; lv++)
                    {
                        ReturnAllActiveProjectiles(poolRoot, pool);
                        burstEffect.ApplyEffect(pm, lv);
                        ResetWeaponCooldown(drone);

                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        StepBurstToCompletion(drone, 20, 0.02f);

                        List<CollisionObject> activeProjs = GetActiveProjectiles(poolRoot);
                        if (activeProjs.Count != expectedShots[lv - 1])
                        {
                            throw new InvalidOperationException($"Lv{lv} 발사 수 불일치: {activeProjs.Count} != {expectedShots[lv - 1]}");
                        }
                        float expectedDmg = baseShotDamage * expectedMults[lv - 1];
                        foreach (CollisionObject p in activeProjs)
                        {
                            if (Mathf.Abs(p.damage - expectedDmg) > 0.05f)
                            {
                                throw new InvalidOperationException($"Lv{lv} 피해 불일치: {p.damage:F3} != {expectedDmg:F3}");
                            }
                        }
                    }

                    results.Add("PASS 연발 급탄기 레벨 1~7 발사 수·배율: Lv1~7(2/2/2/3/3/3/4발, 0.60~0.80배) 및 범위 밖 클램프 확인");
                });

                // 2. 총구 교대 및 묶음당 이벤트 1회
                RunVerificationStep(results, "총구 교대 및 묶음당 이벤트 1회", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    burstEffect.ApplyEffect(pm, 4); // 3점사
                    int rangedEventCount = 0;
                    Action<Vector2, int, float, Transform, string> handler = (_, __, ___, ____, _____) => rangedEventCount++;
                    eventManager.OnPlayerRangedAttack += handler;
                    try
                    {
                        ResetWeaponCooldown(drone);
                        bool firstIsLeft = drone.NextFireLeft;
                        Transform firstMuzzle = firstIsLeft ? drone.LeftMuzzle : drone.RightMuzzle;

                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        if (drone.LastFiredLeft != firstIsLeft || drone.NextFireLeft == firstIsLeft)
                            throw new InvalidOperationException("1차 공격 총구 교대 플래그 오류");
                        StepBurstToCompletion(drone, 10, 0.02f);

                        List<CollisionObject> firstBurst = GetActiveProjectiles(poolRoot);
                        if (firstBurst.Count != 3 || rangedEventCount != 1)
                            throw new InvalidOperationException($"1차 공격 발사={firstBurst.Count}, 이벤트={rangedEventCount}");
                        foreach (CollisionObject p in firstBurst)
                        {
                            if (Vector2.Distance(p.transform.position, firstMuzzle.position) > 0.05f)
                                throw new InvalidOperationException("1차 묶음 탄이 지정 총구에서 발사되지 않음");
                        }

                        ReturnAllActiveProjectiles(poolRoot, pool);
                        ResetWeaponCooldown(drone);
                        Transform secondMuzzle = firstIsLeft ? drone.RightMuzzle : drone.LeftMuzzle;

                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        StepBurstToCompletion(drone, 10, 0.02f);

                        List<CollisionObject> secondBurst = GetActiveProjectiles(poolRoot);
                        if (secondBurst.Count != 3 || rangedEventCount != 2)
                            throw new InvalidOperationException($"2차 공격 발사={secondBurst.Count}, 이벤트={rangedEventCount}");
                        foreach (CollisionObject p in secondBurst)
                        {
                            if (Vector2.Distance(p.transform.position, secondMuzzle.position) > 0.05f)
                                throw new InvalidOperationException("2차 묶음 탄이 반대 총구에서 발사되지 않음");
                        }
                    }
                    finally
                    {
                        eventManager.OnPlayerRangedAttack -= handler;
                    }
                    results.Add("PASS 총구 교대 및 묶음당 이벤트 1회: 1차/2차 묶음 좌우 교대 및 TriggerPlayerRangedAttack 묶음당 정확히 1회 확인");
                });

                // 3. 추가 투사체(extraProjectiles)는 첫 발에만 적용
                RunVerificationStep(results, "추가 투사체 첫 발만 적용", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    burstEffect.ApplyEffect(pm, 7); // 4점사
                    pm.currentPlayerData.extraProjectiles = 2f;
                    try
                    {
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        int afterShot0 = GetActiveProjectiles(poolRoot).Count;
                        StepBurstToCompletion(drone, 20, 0.02f);
                        int totalAfterBurst = GetActiveProjectiles(poolRoot).Count;

                        // 첫 발 1+2=3발, 나머지 3발은 각 1발 -> 총 6발 (3*4=12발이 아님)
                        if (afterShot0 != 3 || totalAfterBurst != 6)
                        {
                            throw new InvalidOperationException($"추가 투사체 적용 오류: shot0={afterShot0}(기대 3), total={totalAfterBurst}(기대 6)");
                        }
                    }
                    finally
                    {
                        pm.currentPlayerData.extraProjectiles = 0f;
                    }
                    results.Add("PASS 추가 투사체 첫 발만 적용: 4점사 + extraProjectiles=2 -> 첫 발 3발, 후속 3발 각 1발 = 총 6발 확인");
                });

                // 4. 빠른 공격 속도에서 점사 간격 제한
                RunVerificationStep(results, "빠른 공격 속도 간격 제한", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    burstEffect.ApplyEffect(pm, 7); // 4점사
                    float originalSpeed = pm.currentPlayerData.rangedSpeed;
                    pm.currentPlayerData.rangedSpeed = 10f; // 매우 빠른 공격 속도
                    try
                    {
                        ResetWeaponCooldown(drone);
                        float expectedEffectiveCd = Mathf.Max(0.02f, droneData.cooldown / 10f);
                        float expectedInterval = Mathf.Min(0.045f, expectedEffectiveCd * 0.8f / 4f);

                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        if (drone.CurrentBurstInterval >= 0.045f - 0.0001f ||
                            Mathf.Abs(drone.CurrentBurstInterval - expectedInterval) > 0.001f)
                        {
                            throw new InvalidOperationException(
                                $"간격 제한 오류: actual={drone.CurrentBurstInterval:F4}, expected={expectedInterval:F4}");
                        }
                        StepBurstToCompletion(drone, 20, expectedInterval * 0.5f);
                        if (GetActiveProjectiles(poolRoot).Count != 4)
                        {
                            throw new InvalidOperationException("간격 제한 후 4발 미완료");
                        }
                    }
                    finally
                    {
                        pm.currentPlayerData.rangedSpeed = originalSpeed;
                    }
                    results.Add("PASS 빠른 공격 속도 간격 제한: min(0.045, EffectiveCooldown*0.8/발사수) 적용 및 정상 발사 확인");
                });

                // 5. 묶음 도중 비활성화 시 남은 발사 취소
                RunVerificationStep(results, "묶음 도중 비활성화 취소", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    burstEffect.ApplyEffect(pm, 7); // 4점사
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    if (drone.PendingBurstShots != 3)
                        throw new InvalidOperationException($"대기 발사 수 오류: {drone.PendingBurstShots}");

                    InvokeOptionalLifecycle(drone, "OnDisable");
                    if (drone.PendingBurstShots != 0)
                        throw new InvalidOperationException("OnDisable 후 대기 발사 미취소");

                    drone.StepBurst(0.2f);
                    if (GetActiveProjectiles(poolRoot).Count != 1)
                        throw new InvalidOperationException("취소 후 추가 탄 발사됨");

                    InvokeOptionalLifecycle(drone, "OnEnable");
                    results.Add("PASS 묶음 도중 비활성화 취소: OnDisable 시 남은 3발 즉시 취소 및 추가 발사 0건 확인");
                });

                // 6. 유물 해제 후 원상 복귀
                RunVerificationStep(results, "유물 해제 후 원상 복귀", () =>
                {
                    burstEffect.RemoveEffect(pm, 7);
                    runtime.FlushPendingRemovals();
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);

                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    drone.StepBurst(0.2f);
                    List<CollisionObject> active = GetActiveProjectiles(poolRoot);
                    if (active.Count != 1 || active[0].poolTag != "RideDroneProj" ||
                        Mathf.Abs(active[0].damage - baseShotDamage) > 0.05f || drone.PendingBurstShots != 0)
                    {
                        throw new InvalidOperationException("유물 해제 후 기본 동작 복귀 실패");
                    }
                    results.Add("PASS 유물 해제 후 원상 복귀: 1발 기본탄(RideDroneProj) 및 1.0배 피해 복귀 확인");
                });

                // 7. 플라즈마 탄창: 직격/폭발 피해, 직격 대상 제외, 다중 콜라이더 중복 금지, 벽 폭발 없음, 관통 호환, 풀 재사용 초기화
                RunVerificationStep(results, "플라즈마 직격·폭발·중복방지·벽·관통·풀초기화", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    plasmaEffect.ApplyEffect(pm, 1); // Lv1: +15% 직격, 35% 폭발 (반경 0.8)
                    ResetWeaponCooldown(drone);

                    // WeaponData 공유 에셋 미수정 확인
                    if (originalDroneData.projectilePrefab != originalProjRef ||
                        originalDroneData.fireEffectPrefab != originalMuzzleRef ||
                        droneData.projectilePrefab != originalProjRef)
                    {
                        throw new InvalidOperationException("런타임에 WeaponData가 수정되었습니다.");
                    }

                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    List<CollisionObject> plasmaProjs = GetActiveProjectiles(poolRoot);
                    if (plasmaProjs.Count != 1 || plasmaProjs[0].poolTag != "RideDronePlasmaProj")
                        throw new InvalidOperationException("플라즈마탄 교체 실패");

                    CollisionObject proj = plasmaProjs[0];
                    float expectedDirectLv1 = baseShotDamage * 1.15f;
                    float expectedExplLv1 = expectedDirectLv1 * 0.35f;
                    if (Mathf.Abs(proj.damage - expectedDirectLv1) > 0.05f)
                        throw new InvalidOperationException($"Lv1 직격 피해 불일치: {proj.damage:F3} != {expectedDirectLv1:F3}");

                    // 테스트용 적 3마리 배치 (직격 대상, 반경 내 다중 콜라이더 적, 반경 외 적)
                    EnemyBase directEnemy = CreateTestEnemy(testScene, createdEnemyData, "DirectEnemy", testOrigin + new Vector3(5f, 0f, 0f), 1000f, extraCollider: false);
                    EnemyBase nearEnemy = CreateTestEnemy(testScene, createdEnemyData, "NearMultiColEnemy", testOrigin + new Vector3(5.5f, 0f, 0f), 1000f, extraCollider: true);
                    EnemyBase farEnemy = CreateTestEnemy(testScene, createdEnemyData, "FarEnemy", testOrigin + new Vector3(6.5f, 0f, 0f), 1000f, extraCollider: false);
                    Physics2D.SyncTransforms();

                    InvokeOptionalLifecycle(proj, "OnEnable");
                    proj.transform.position = directEnemy.transform.position;
                    Collider2D directCol = directEnemy.GetComponent<Collider2D>();
                    MethodInfo onTriggerEnter = typeof(CollisionObject).GetMethod("OnTriggerEnter2D", privateInstance);

                    float directHpBefore = directEnemy.CurrentHealth;
                    float nearHpBefore = nearEnemy.CurrentHealth;
                    float farHpBefore = farEnemy.CurrentHealth;

                    onTriggerEnter.Invoke(proj, new object[] { directCol });

                    float directLost = directHpBefore - directEnemy.CurrentHealth;
                    float nearLost = nearHpBefore - nearEnemy.CurrentHealth;
                    float farLost = farHpBefore - farEnemy.CurrentHealth;

                    if (Mathf.Abs(directLost - expectedDirectLv1) > 0.1f)
                        throw new InvalidOperationException($"직격 대상 피해 불일치(폭발 중복 의심): {directLost:F3} != {expectedDirectLv1:F3}");
                    if (Mathf.Abs(nearLost - expectedExplLv1) > 0.1f)
                        throw new InvalidOperationException($"주변 다중 콜라이더 적 폭발 피해 불일치: {nearLost:F3} != {expectedExplLv1:F3}");
                    if (farLost > 0.001f)
                        throw new InvalidOperationException($"반경 외 적이 피해를 입음: {farLost:F3}");

                    // 풀 반환 후 재사용 시 상태 초기화 확인 (편집 모드에서는 OnDisable/OnEnable 수동 호출로 런타임 수명 주기 재현)
                    PlasmaExplosionModifier mod = proj.GetComponent<PlasmaExplosionModifier>();
                    if (proj.gameObject.activeSelf)
                        throw new InvalidOperationException("적중 후 플라즈마탄이 풀로 반환되지 않음");
                    InvokeOptionalLifecycle(mod, "OnDisable");
                    InvokeOptionalLifecycle(mod, "OnEnable");
                    if (mod.IsConfigured || mod.ExplosionDamageRatio != 0f)
                        throw new InvalidOperationException("풀 반환 후 PlasmaExplosionModifier 상태가 초기화되지 않음");

                    // 벽 적중 시 폭발 없음 확인
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    CollisionObject wallProj = GetActiveProjectiles(poolRoot)[0];
                    InvokeOptionalLifecycle(wallProj, "OnEnable");
                    GameObject wallObj = new GameObject("TestWall") { tag = "Wall" };
                    SceneManager.MoveGameObjectToScene(wallObj, testScene);
                    wallObj.transform.position = testOrigin + new Vector3(5.4f, 0f, 0f);
                    BoxCollider2D wallCol = wallObj.AddComponent<BoxCollider2D>();
                    Physics2D.SyncTransforms();

                    float nearHpBeforeWall = nearEnemy.CurrentHealth;
                    wallProj.transform.position = wallObj.transform.position;
                    onTriggerEnter.Invoke(wallProj, new object[] { wallCol });
                    if (Mathf.Abs(nearHpBeforeWall - nearEnemy.CurrentHealth) > 0.001f)
                        throw new InvalidOperationException("벽 적중 시 폭발 피해가 발생함");
                    Object.DestroyImmediate(wallObj);

                    // 관통 호환 확인: 관통 활성화된 플라즈마탄이 1차 적중 후 생존하며 2차 적중에도 폭발
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    CollisionObject pierceProj = GetActiveProjectiles(poolRoot)[0];
                    InvokeOptionalLifecycle(pierceProj, "OnEnable");
                    PiercingModifier pierceMod = pierceProj.GetComponent<PiercingModifier>();
                    pierceMod.enabled = true;

                    float directHpBeforePierce = directEnemy.CurrentHealth;
                    float nearHpBeforePierce = nearEnemy.CurrentHealth;
                    pierceProj.transform.position = directEnemy.transform.position;
                    onTriggerEnter.Invoke(pierceProj, new object[] { directCol });
                    if (!pierceProj.gameObject.activeSelf)
                        throw new InvalidOperationException("플라즈마 모디파이어가 관통 생존 판정을 깨뜨림");
                    float directLostAfterHit1 = directHpBeforePierce - directEnemy.CurrentHealth;
                    float nearLostAfterHit1 = nearHpBeforePierce - nearEnemy.CurrentHealth;
                    if (Mathf.Abs(nearLostAfterHit1 - expectedExplLv1) > 0.1f)
                        throw new InvalidOperationException($"관통 1차 적중 폭발 실패: actual={nearLostAfterHit1:F3}, expected={expectedExplLv1:F3}");

                    float directHpBeforeHit2 = directEnemy.CurrentHealth;
                    pierceProj.transform.position = nearEnemy.transform.position;
                    onTriggerEnter.Invoke(pierceProj, new object[] { nearEnemy.GetComponent<Collider2D>() });
                    float directLostAfterHit2 = directHpBeforeHit2 - directEnemy.CurrentHealth;
                    if (Mathf.Abs(directLostAfterHit2 - expectedExplLv1) > 0.1f)
                        throw new InvalidOperationException($"관통 2차 적중 폭발 실패: actual={directLostAfterHit2:F3}, expected={expectedExplLv1:F3}");
                    pierceMod.enabled = false;

                    // 레벨 스케일링 확인 (Lv3: 직격 +23%, 폭발 41%)
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    plasmaEffect.ApplyEffect(pm, 3);
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    CollisionObject lv3Proj = GetActiveProjectiles(poolRoot)[0];
                    PlasmaExplosionModifier lv3Mod = lv3Proj.GetComponent<PlasmaExplosionModifier>();
                    if (Mathf.Abs(lv3Proj.damage - baseShotDamage * 1.23f) > 0.05f ||
                        Mathf.Abs(lv3Mod.ExplosionDamageRatio - 0.41f) > 0.001f)
                    {
                        throw new InvalidOperationException("플라즈마 레벨 스케일링 불일치");
                    }

                    Object.DestroyImmediate(directEnemy.gameObject);
                    Object.DestroyImmediate(nearEnemy.gameObject);
                    Object.DestroyImmediate(farEnemy.gameObject);
                    ReturnAllActiveProjectiles(poolRoot, pool);

                    results.Add("PASS 플라즈마 직격·폭발·중복방지·벽·관통·풀초기화: 직격(+15%+4%p/lv), 반경0.8 폭발(35%+3%p/lv), 직격제외·다중콜라이더1회·벽폭발없음·관통생존/재폭발·풀초기화 확인");
                });

                // 8. 두 유물 동시 장착 (점사 + 플라즈마탄 + 피해 배율 곱연산)
                RunVerificationStep(results, "두 유물 동시 장착", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    burstEffect.ApplyEffect(pm, 4);  // 3점사, 0.70배
                    plasmaEffect.ApplyEffect(pm, 1); // 직격 1.15배, 폭발 0.35배
                    ResetWeaponCooldown(drone);

                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    StepBurstToCompletion(drone, 15, 0.02f);

                    List<CollisionObject> active = GetActiveProjectiles(poolRoot);
                    float expectedDmg = baseShotDamage * 0.70f * 1.15f;
                    if (active.Count != 3)
                        throw new InvalidOperationException($"동시 장착 발사 수 불일치: {active.Count} != 3");
                    foreach (CollisionObject p in active)
                    {
                        if (p.poolTag != "RideDronePlasmaProj" || Mathf.Abs(p.damage - expectedDmg) > 0.05f)
                            throw new InvalidOperationException($"동시 장착 탄종/피해 불일치: tag={p.poolTag}, dmg={p.damage:F3} != {expectedDmg:F3}");
                    }
                    results.Add("PASS 두 유물 동시 장착: 3점사 플라즈마탄 발사 및 피해 배율 곱연산(0.70*1.15) 확인");
                });

                // 9. 그림자 분신 동작 (점사·플라즈마 적용, 본체 교대 순서·firePoint 미간섭)
                RunVerificationStep(results, "그림자 분신 점사·플라즈마 및 본체 비간섭", () =>
                {
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    GameObject cloneObj = Object.Instantiate(dronePrefab, playerObj.transform);
                    cloneDrone = cloneObj.GetComponent<RideDroneWeapon>();
                    cloneDrone.IsCloneWeapon = true;
                    typeof(WeaponBase).GetProperty("CloneDamageRatio", privateInstance)?.SetValue(cloneDrone, 0.5f);
                    cloneDrone.BindCloneMuzzleOwner(drone);
                    InvokeOptionalLifecycle(cloneDrone, "Awake");
                    cloneDrone.Initialize(droneData);

                    bool ownerNextBefore = drone.NextFireLeft;
                    Transform ownerFirePointBefore = drone.firePoint;

                    ResetWeaponCooldown(cloneDrone);
                    cloneDrone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    StepBurstToCompletion(cloneDrone, 15, 0.02f);

                    List<CollisionObject> cloneProjs = GetActiveProjectiles(poolRoot);
                    if (cloneProjs.Count != 3 || cloneProjs.Any(p => p.poolTag != "RideDronePlasmaProj"))
                        throw new InvalidOperationException($"분신 점사/플라즈마 실패: count={cloneProjs.Count}");
                    if (drone.NextFireLeft != ownerNextBefore || drone.firePoint != ownerFirePointBefore)
                        throw new InvalidOperationException("분신 공격이 본체의 교대 순서 또는 firePoint를 변경함");

                    // 플라즈마 해제 시 즉시 기본 탄 복귀 확인
                    plasmaEffect.RemoveEffect(pm, 1);
                    burstEffect.RemoveEffect(pm, 4);
                    runtime.FlushPendingRemovals();
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    List<CollisionObject> reverted = GetActiveProjectiles(poolRoot);
                    if (reverted.Count != 1 || reverted[0].poolTag != "RideDroneProj")
                        throw new InvalidOperationException("플라즈마 해제 후 기본탄 즉시 복귀 실패");

                    results.Add("PASS 그림자 분신 점사·플라즈마 및 본체 비간섭: 분신 3점사 플라즈마 발사, 본체 교대/firePoint 불변, 해제 시 즉시 기본탄 복귀 확인");
                });

                // 10. F12 디버그 패널 드론 유물 6종 지급
                RunVerificationStep(results, "F12 드론 유물 6종 버튼", () =>
                {
                    GameObject relicMgrObj = new GameObject("AmmoVerifyRelicManager");
                    SceneManager.MoveGameObjectToScene(relicMgrObj, testScene);
                    RelicManager relicMgr = relicMgrObj.AddComponent<RelicManager>();
                    typeof(RelicManager).GetField("relicDatabaseSO", privateInstance).SetValue(
                        relicMgr, AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath));
                    InvokeOptionalLifecycle(relicMgr, "Awake");
                    relicMgr.Initialize();

                    GameObject debugObj = new GameObject("AmmoVerifyDebugPanel");
                    SceneManager.MoveGameObjectToScene(debugObj, testScene);
                    DebugPanelUI debugPanel = debugObj.AddComponent<DebugPanelUI>();
                    TextMeshProUGUI statusText = new GameObject("StatusText").AddComponent<TextMeshProUGUI>();
                    SceneManager.MoveGameObjectToScene(statusText.gameObject, testScene);
                    typeof(DebugPanelUI).GetField("relicManager", privateInstance).SetValue(debugPanel, relicMgr);
                    typeof(DebugPanelUI).GetField("statusText", privateInstance).SetValue(debugPanel, statusText);

                    debugPanel.AddDroneRelics();
                    string[] allSix =
                    {
                        "DroneThruster", "DroneBombBay", "DroneShieldCore",
                        "DroneFocusCrystal", "DroneBurstFeeder", "DronePlasmaMagazine"
                    };
                    foreach (string id in allSix)
                    {
                        if (!relicMgr.HasRelicOwned(id))
                            throw new InvalidOperationException($"F12 드론 유물 6종 지급 누락: {id}");
                    }
                    string firstMsg = statusText.text;
                    debugPanel.AddDroneRelics();
                    results.Add($"PASS F12 드론 유물 6종 버튼: 6종 일괄 지급('{firstMsg}') 및 중복 클릭 안전('{statusText.text}') 확인");
                });

                // 11. 집속 수정 레이저 끝 이펙트 및 화면 가장자리 길이 제한 검증
                RunVerificationStep(results, "집속 수정 레이저 끝 이펙트·화면 가장자리·벽·Ending", () =>
                {
                    GameObject laserPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RideDroneStage2Setup.LaserVfxPrefabPath);
                    if (laserPrefab == null) throw new InvalidOperationException("RideDroneLaser.prefab 누락");

                    // 열린 씬의 MainCamera가 간섭하지 않도록 임시 비활성화했다가 finally에서 복원합니다.
                    List<Camera> disabledExistingCameras = new List<Camera>();
                    foreach (Camera cam in Object.FindObjectsOfType<Camera>())
                    {
                        if (cam != null && cam.enabled && cam.CompareTag("MainCamera"))
                        {
                            cam.enabled = false;
                            disabledExistingCameras.Add(cam);
                        }
                    }

                    GameObject laserObj = Object.Instantiate(laserPrefab);
                    SceneManager.MoveGameObjectToScene(laserObj, testScene);
                    RideDroneLaser laser = laserObj.GetComponent<RideDroneLaser>();
                    InvokeOptionalLifecycle(laser, "Awake");

                    GameObject tempCamObj = null;
                    GameObject wallObj = null;
                    try
                    {
                        Vector2 origin = testOrigin;

                        // (a) 카메라가 없고 벽도 없는 경우: maxLength=7, HitWall=false, Firing에서 impactRenderer 켜짐 및 위치=currentLength
                        laser.BeginCharge(origin, Vector2.right, 0.6f, 0.1f, 10f, 7f, 0.4f, 0, 5);
                        for (int i = 0; i < 20 && laser.State == RideDroneLaserState.Charging; i++)
                        {
                            laser.Step(0.05f, origin, Vector2.right, 0, 5);
                        }
                        if (laser.State != RideDroneLaserState.Firing)
                            throw new InvalidOperationException("카메라 없음 케이스에서 Firing 진입 실패");
                        if (laser.HitWall || Mathf.Abs(laser.CurrentLength - 7f) > 0.01f ||
                            !laser.ImpactRenderer.enabled ||
                            Mathf.Abs(laser.ImpactRenderer.transform.localPosition.x - laser.CurrentLength) > 0.01f)
                        {
                            throw new InvalidOperationException(
                                $"카메라 없음/벽 없음 실패: len={laser.CurrentLength:F3}, hitWall={laser.HitWall}, impact={laser.ImpactRenderer.enabled}, posX={laser.ImpactRenderer.transform.localPosition.x:F3}");
                        }

                        // (b) 카메라 존재 시 좌/우/상/하 및 여러 대각선 각도에서 끝 이펙트 중심이 화면 가장자리 위 또는 바로 바깥(틈 없음, 초과 0.45 이하)
                        tempCamObj = new GameObject("TempLaserVerifyCamera") { tag = "MainCamera" };
                        SceneManager.MoveGameObjectToScene(tempCamObj, testScene);
                        tempCamObj.transform.position = new Vector3(origin.x, origin.y, -10f);
                        Camera tempCam = tempCamObj.AddComponent<Camera>();
                        tempCam.orthographic = true;
                        tempCam.orthographicSize = 5f;
                        tempCam.aspect = 16f / 9f;
                        float halfH = 5f;
                        float halfW = halfH * tempCam.aspect; // ~8.889

                        float[] testAngles = { 0f, 30f, 45f, 60f, 85f, 90f, 135f, 180f, 225f, 270f, 315f };
                        foreach (float deg in testAngles)
                        {
                            float rad = deg * Mathf.Deg2Rad;
                            Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
                            laser.Step(0.01f, origin, dir, 0, 5);
                            if (float.IsNaN(laser.CurrentLength) || float.IsInfinity(laser.CurrentLength))
                                throw new InvalidOperationException($"각도 {deg}도에서 NaN/Infinity 발생");

                            float hx = Mathf.Abs(dir.x) > 0.0001f ? halfW / Mathf.Abs(dir.x) : float.PositiveInfinity;
                            float hy = Mathf.Abs(dir.y) > 0.0001f ? halfH / Mathf.Abs(dir.y) : float.PositiveInfinity;
                            float rawEdgeDist = Mathf.Min(hx, hy);
                            float overshoot = laser.CurrentLength - rawEdgeDist;
                            if (laser.HitWall || !laser.ImpactRenderer.enabled ||
                                overshoot < 0.09f || overshoot > 0.46f ||
                                Mathf.Abs(laser.ImpactRenderer.transform.localPosition.x - laser.CurrentLength) > 0.01f)
                            {
                                throw new InvalidOperationException(
                                    $"각도 {deg}도 가장자리 연장 실패: len={laser.CurrentLength:F3}, rawEdge={rawEdgeDist:F3}, overshoot={overshoot:F3}, hitWall={laser.HitWall}");
                            }
                            if ((Mathf.Approximately(deg, 0f) || Mathf.Approximately(deg, 180f)) && laser.CurrentLength <= 7f)
                            {
                                throw new InvalidOperationException($"좌우 방향에서 7유닛 초과 실패: deg={deg}, len={laser.CurrentLength:F3}");
                            }
                        }

                        // (c) 벽이 카메라 가장자리보다 가까운 경우(3유닛 위): 기존 벽 적중 동작 유지 (HitWall=true)
                        wallObj = new GameObject("LaserVerifyWall") { tag = "Wall" };
                        SceneManager.MoveGameObjectToScene(wallObj, testScene);
                        wallObj.transform.position = new Vector3(origin.x, origin.y + 3f, 0f);
                        BoxCollider2D wallCol = wallObj.AddComponent<BoxCollider2D>();
                        wallCol.size = new Vector2(2f, 0.4f);
                        Physics2D.SyncTransforms();

                        laser.Step(0.01f, origin, Vector2.up, 0, 5);
                        if (!laser.HitWall || laser.CurrentLength >= 3f || laser.CurrentLength <= 2.5f ||
                            !laser.ImpactRenderer.enabled ||
                            Mathf.Abs(laser.ImpactRenderer.transform.localPosition.x - laser.CurrentLength) > 0.01f)
                        {
                            throw new InvalidOperationException(
                                $"근거리 벽 적중 동작 실패: len={laser.CurrentLength:F3}, hitWall={laser.HitWall}, impact={laser.ImpactRenderer.enabled}");
                        }

                        // (d) 7~9유닛 사이의 벽도 감지 (오른쪽 8유닛, 화면 끝 ~8.889)
                        wallObj.transform.position = new Vector3(origin.x + 8f, origin.y, 0f);
                        wallCol.size = new Vector2(0.4f, 2f);
                        Physics2D.SyncTransforms();
                        laser.Step(0.01f, origin, Vector2.right, 0, 5);
                        if (!laser.HitWall || laser.CurrentLength < 7.5f || laser.CurrentLength > 8.1f)
                        {
                            throw new InvalidOperationException(
                                $"7~9유닛 사이 벽 감지 실패: len={laser.CurrentLength:F3}, hitWall={laser.HitWall}");
                        }

                        // (e) 벽이 카메라 가장자리보다 먼 경우(위쪽 6유닛, 가장자리 5유닛): 가장자리에서 멈추고 HitWall=false
                        wallObj.transform.position = new Vector3(origin.x, origin.y + 6f, 0f);
                        wallCol.size = new Vector2(2f, 0.4f);
                        Physics2D.SyncTransforms();
                        laser.Step(0.01f, origin, Vector2.up, 0, 5);
                        if (laser.HitWall || laser.CurrentLength < 5.05f || laser.CurrentLength > 5.46f)
                        {
                            throw new InvalidOperationException(
                                $"가장자리<벽 우선순위 실패: len={laser.CurrentLength:F3}, hitWall={laser.HitWall}");
                        }

                        // (f) LateUpdate 카메라 재동기화(RefreshVisualGeometry)가 피해 틱 횟수를 늘리지 않음
                        int ticksBeforeResync = laser.TotalDamageTicks;
                        tempCamObj.transform.position = new Vector3(origin.x, origin.y - 1f, -10f);
                        laser.SyncPoseAndSorting(origin, Vector2.up, 0, 5);
                        laser.RefreshVisualGeometry();
                        if (laser.TotalDamageTicks != ticksBeforeResync ||
                            Mathf.Abs(laser.CurrentLength - (4f + laser.ScreenEdgeOvershoot)) > 0.05f)
                        {
                            throw new InvalidOperationException(
                                $"LateUpdate 재동기화 실패: ticks={laser.TotalDamageTicks} (기대 {ticksBeforeResync}), len={laser.CurrentLength:F3}");
                        }

                        // (g) Ending 단계에서는 impactRenderer가 꺼짐
                        for (int i = 0; i < 20 && laser.State == RideDroneLaserState.Firing; i++)
                        {
                            laser.Step(0.05f, origin, Vector2.up, 0, 5);
                        }
                        if (laser.State != RideDroneLaserState.Ending || laser.ImpactRenderer.enabled)
                        {
                            throw new InvalidOperationException(
                                $"Ending 끝 이펙트 해제 실패: state={laser.State}, impact={laser.ImpactRenderer.enabled}");
                        }
                    }
                    finally
                    {
                        if (wallObj != null) Object.DestroyImmediate(wallObj);
                        if (tempCamObj != null) Object.DestroyImmediate(tempCamObj);
                        if (laserObj != null) Object.DestroyImmediate(laserObj);
                        for (int i = 0; i < disabledExistingCameras.Count; i++)
                        {
                            if (disabledExistingCameras[i] != null) disabledExistingCameras[i].enabled = true;
                        }
                    }

                    results.Add("PASS 집속 수정 레이저 끝 이펙트·화면 가장자리·벽·Ending: 카메라없음(7유닛), 좌우/상하/대각선(틈없음·초과0.10~0.45·좌우>7), 7~9유닛 벽 감지, LateUpdate 재동기화 무틱증가, Ending 꺼짐 확인");
                });

                // 12. 드론 유물 6종 탑승 드론 전용 작동·교체 즉시 정리·타이머 보존·비장착 안전 검증
                RunVerificationStep(results, "드론 유물 6종 탑승 전용·교체 정리·보존·비장착 안전", () =>
                {
                    RelicData thrusterRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RideDroneStage2Setup.ThrusterRelicPath);
                    RelicData bombBayRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RideDroneStage2Setup.BombBayRelicPath);
                    RelicData shieldCoreRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RideDroneStage2Setup.ShieldCoreRelicPath);
                    RelicData focusCrystalRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RideDroneStage2Setup.FocusCrystalRelicPath);
                    DroneThrusterRelicEffect thrusterEffect = thrusterRelic.effectModules[0].effects[0] as DroneThrusterRelicEffect;
                    DroneBombBayRelicEffect bombEffect = bombBayRelic.effectModules[0].effects[0] as DroneBombBayRelicEffect;
                    DroneShieldCoreRelicEffect shieldEffect = shieldCoreRelic.effectModules[0].effects[0] as DroneShieldCoreRelicEffect;
                    DroneFocusCrystalRelicEffect crystalEffect = focusCrystalRelic.effectModules[0].effects[0] as DroneFocusCrystalRelicEffect;

                    WeaponData outlawData = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset");
                    GameObject outlawObj = Object.Instantiate(outlawData.weaponPrefab.gameObject, playerObj.transform);
                    WeaponBase outlawWeapon = outlawObj.GetComponent<WeaponBase>();
                    InvokeOptionalLifecycle(outlawWeapon, "Awake");
                    outlawWeapon.Initialize(outlawData);

                    PlayerHealth health = playerObj.GetComponent<PlayerHealth>();
                    InvokeOptionalLifecycle(health, "Awake");
                    pm.currentPlayerData.defense = 0f;
                    health.InitializeHealth(100f);
                    float baseMove = pm.currentPlayerData.moveSpeed;
                    float baseDashCd = pm.currentPlayerData.dashCooldown;
                    float baseDashDist = pm.EffectiveDashDistance;

                    EnemyBase dummyEnemy = CreateTestEnemy(testScene, createdEnemyData, "MountedOnlyDummyEnemy", testOrigin + new Vector3(2.5f, 0f, 0f), 1000f, false);
                    Physics2D.SyncTransforms();

                    try
                    {
                        // (a) 드론 없이(무기 없음 -> 다른 무기 Outlaw) 유물 6종 먼저 장착: 모두 효과 없음 + 레벨변경/방이동/사망 안전
                        combat.currentWeapon = null;
                        runtime.StepSimulation(0f);

                        thrusterEffect.ApplyEffect(pm, 1);
                        bombEffect.ApplyEffect(pm, 1);
                        shieldEffect.ApplyEffect(pm, 1);
                        crystalEffect.ApplyEffect(pm, 1);
                        burstEffect.ApplyEffect(pm, 4);
                        plasmaEffect.ApplyEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        runtime.StepSimulation(10f, forceCombatForBombSpawn: true);

                        if (Mathf.Abs(pm.currentPlayerData.moveSpeed - baseMove) > 0.01f ||
                            Mathf.Abs(pm.currentPlayerData.dashCooldown - baseDashCd) > 0.01f ||
                            Mathf.Abs(pm.EffectiveDashDistance - baseDashDist) > 0.01f ||
                            runtime.ActiveBombBotCount != 0 || runtime.TrySpawnBombBot(true) != null ||
                            runtime.IsShieldUp || Mathf.Abs(runtime.ShieldRegenRemaining - 7f) > 0.05f ||
                            runtime.TriggerFocusLaser(Vector2.right))
                        {
                            throw new InvalidOperationException("무기 없음 상태에서 드론 유물 효과가 발동함");
                        }

                        // 다른 무기(Outlaw) 장착에서도 6종 모두 효과 없음 + 비장착 중 레벨변경/방이동/사망 안전
                        combat.currentWeapon = outlawWeapon;
                        runtime.StepSimulation(5f, forceCombatForBombSpawn: true);
                        float hpBeforeUnmountedHit = health.CurrentHealth;
                        health.TakeDamage(10f);
                        if (Mathf.Abs(health.CurrentHealth - (hpBeforeUnmountedHit - 10f)) > 0.05f)
                            throw new InvalidOperationException("다른 무기 장착 중 보호막이 피해를 흡수함");
                        if (Mathf.Abs(pm.currentPlayerData.moveSpeed - baseMove) > 0.01f ||
                            runtime.ActiveBombBotCount != 0 || runtime.TriggerFocusLaser(Vector2.right))
                            throw new InvalidOperationException("다른 무기 장착 중 드론 유물 효과가 발동함");

                        // 비장착 중 레벨 변경/방 이동/사망 안전 확인
                        shieldEffect.ApplyEffect(pm, 2);
                        runtime.FlushPendingRemovals();
                        runtime.HandleRoomTransitionCleanup();
                        runtime.HandlePlayerDied();
                        shieldEffect.ApplyEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        health.InitializeHealth(100f);

                        // (b) 첫 드론 장착 시 정상 시작 및 최종 수치 유지 확인
                        combat.currentWeapon = drone;
                        runtime.StepSimulation(0f);
                        if (Mathf.Abs(pm.currentPlayerData.moveSpeed - Mathf.Min(8f, baseMove * 1.18f)) > 0.02f ||
                            Mathf.Abs(pm.currentPlayerData.dashCooldown - Mathf.Max(0.2f, baseDashCd * 0.92f)) > 0.01f ||
                            Mathf.Abs(pm.EffectiveDashDistance - baseDashDist * 1.20f) > 0.02f ||
                            runtime.EffectiveMaxBombBots != 3)
                        {
                            throw new InvalidOperationException("첫 드론 장착 시 최종 수치 불일치");
                        }

                        // 보호막 7초 후 생성 (22.5) -> 10 피해 흡수해 잔량 12.5
                        runtime.StepSimulation(7.05f);
                        if (!runtime.IsShieldUp || Mathf.Abs(runtime.CurrentShield - 22.5f) > 0.05f)
                            throw new InvalidOperationException($"드론 첫 장착 후 보호막 생성 실패: up={runtime.IsShieldUp}, cur={runtime.CurrentShield:F2}");
                        health.TakeDamage(10f);
                        if (Mathf.Abs(runtime.CurrentShield - 12.5f) > 0.05f)
                            throw new InvalidOperationException($"드론 장착 중 보호막 흡수 불일치: {runtime.CurrentShield:F2}");

                        // 폭탄 로봇 1기 투하 + 레이저 발사(3.5초 쿨타임) + 0.5초 진행(쿨 3.0초, 폭탄 타이머 0.5초)
                        RideDroneBombBot activeBot = runtime.TrySpawnBombBot(true);
                        if (activeBot == null || runtime.ActiveBombBotCount != 1)
                            throw new InvalidOperationException("드론 장착 중 폭탄 로봇 투하 실패");
                        if (!runtime.TriggerFocusLaser(Vector2.right) || Mathf.Abs(runtime.LaserCooldownRemaining - 3.5f) > 0.05f)
                            throw new InvalidOperationException("드론 장착 중 레이저 발사 실패");
                        runtime.StepSimulation(0.5f, overrideLaserAim: Vector2.right);
                        float savedLaserCd = runtime.LaserCooldownRemaining;
                        float savedBombTimer = runtime.BombSpawnTimer;
                        float savedShield = runtime.CurrentShield;
                        float enemyHpBeforeSwap = dummyEnemy.CurrentHealth;

                        // (c) 드론 -> 다른 무기 교체 순간 즉시 정리 확인
                        combat.currentWeapon = outlawWeapon;
                        runtime.StepSimulation(0f);
                        if (Mathf.Abs(pm.currentPlayerData.moveSpeed - baseMove) > 0.01f ||
                            Mathf.Abs(pm.EffectiveDashDistance - baseDashDist) > 0.01f ||
                            runtime.ActiveBombBotCount != 0 ||
                            Mathf.Abs(dummyEnemy.CurrentHealth - enemyHpBeforeSwap) > 0.01f ||
                            runtime.IsShieldUp ||
                            (runtime.ShieldVfxInstance != null && runtime.ShieldVfxInstance.State != RideDroneShieldVisualState.Hidden) ||
                            (runtime.LaserInstance != null && runtime.LaserInstance.IsBusy))
                        {
                            throw new InvalidOperationException("다른 무기 교체 순간 즉시 정리 실패");
                        }

                        // 비장착 중 시간 경과(4초)해도 잔량/쿨타임/타이머가 멈춘 채 보존되고 피해 흡수 없음
                        runtime.StepSimulation(4f, forceCombatForBombSpawn: true);
                        float hpBeforeSwapHit = health.CurrentHealth;
                        health.TakeDamage(10f);
                        if (Mathf.Abs(health.CurrentHealth - (hpBeforeSwapHit - 10f)) > 0.05f ||
                            Mathf.Abs(runtime.CurrentShield - savedShield) > 0.05f ||
                            Mathf.Abs(runtime.LaserCooldownRemaining - savedLaserCd) > 0.05f ||
                            Mathf.Abs(runtime.BombSpawnTimer - savedBombTimer) > 0.05f ||
                            runtime.ActiveBombBotCount != 0)
                        {
                            throw new InvalidOperationException("비장착 중 상태 정지/보존 또는 흡수 차단 실패");
                        }

                        // (d) 드론 재장착 시 보존된 잔량·쿨타임·타이머가 그대로 이어짐 (초기화 악용 불가)
                        combat.currentWeapon = drone;
                        runtime.StepSimulation(0f);
                        if (!runtime.IsShieldUp ||
                            Mathf.Abs(runtime.CurrentShield - savedShield) > 0.05f ||
                            Mathf.Abs(runtime.LaserCooldownRemaining - savedLaserCd) > 0.05f ||
                            Mathf.Abs(runtime.BombSpawnTimer - savedBombTimer) > 0.05f ||
                            runtime.TriggerFocusLaser(Vector2.right))
                        {
                            throw new InvalidOperationException("드론 재장착 시 보존된 상태 이어받기 실패");
                        }
                    }
                    finally
                    {
                        thrusterEffect.RemoveEffect(pm, 1);
                        bombEffect.RemoveEffect(pm, 1);
                        shieldEffect.RemoveEffect(pm, 1);
                        crystalEffect.RemoveEffect(pm, 1);
                        burstEffect.RemoveEffect(pm, 4);
                        plasmaEffect.RemoveEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        combat.currentWeapon = drone;
                        if (outlawObj != null) Object.DestroyImmediate(outlawObj);
                        if (dummyEnemy != null) Object.DestroyImmediate(dummyEnemy.gameObject);
                    }

                    results.Add("PASS 드론 유물 6종 탑승 전용·교체 정리·보존·비장착 안전: 비장착/다른무기 효과없음, 교체 즉시 스탯·로봇·실드·레이저 정리, 잔량·쿨타임·타이머 정지/보존 및 재장착 이어받기, 선장착/비장착 안전 확인");
                });

                // 13. 풀 미리 채우기(분할·상한·중복방지·전투 중 Instantiate 감소) 및 런타임 캐시 검증
                RunVerificationStep(results, "풀 미리 채우기·상한·전투중 Instantiate 비교·런타임 캐시", () =>
                {
                    GameObject plasmaProj = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaProjPrefabPath);
                    GameObject plasmaMuzzle = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaMuzzlePrefabPath);
                    GameObject plasmaHit = AssetDatabase.LoadAssetAtPath<GameObject>(PlasmaHitPrefabPath);

                    // (a-0) 초기화 전 PrewarmPool 요청: Initialize 미호출, 풀 구조 미생성, 중복 요청 병합, 이후 Initialize/SpawnFromPool 뒤 목표까지 채움
                    GameObject preInitPoolObj = new GameObject("PreInitPrewarmPool");
                    SceneManager.MoveGameObjectToScene(preInitPoolObj, testScene);
                    ObjectPoolManager preInitPool = preInitPoolObj.AddComponent<ObjectPoolManager>();
                    try
                    {
                        preInitPool.PrewarmPool(plasmaProj, 12, 3);
                        preInitPool.PrewarmPool(plasmaProj, 8, 3);
                        preInitPool.PrewarmPool(plasmaProj, 15, 3);
                        if (preInitPool.poolDictionary != null || preInitPool.GetPoolTotalCount(plasmaProj.name) != 0 ||
                            preInitPool.StepPrewarm() != 0 || !preInitPool.HasPendingPrewarm || preInitPoolObj.transform.childCount != 0)
                        {
                            throw new InvalidOperationException("초기화 전 PrewarmPool이 풀을 조기 생성하거나 요청을 누락함");
                        }

                        preInitPool.Initialize();
                        if (!preInitPool.HasPendingPrewarm || preInitPool.GetPoolTotalCount(plasmaProj.name) != 0)
                            throw new InvalidOperationException("Initialize 직후 보관된 Prewarm 요청이 지워지거나 동기 생성됨");

                        while (preInitPool.HasPendingPrewarm)
                        {
                            if (preInitPool.StepPrewarm() > 3)
                                throw new InvalidOperationException("초기화 후 프레임당 최대 생성 수(3) 초과");
                        }
                        if (preInitPool.GetPoolTotalCount(plasmaProj.name) != 15 ||
                            preInitPool.GetPoolAvailableCount(plasmaProj.name) != 15)
                        {
                            throw new InvalidOperationException($"초기화 전 병합 요청 목표(15) 미달: total={preInitPool.GetPoolTotalCount(plasmaProj.name)}");
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(preInitPoolObj);
                    }

                    // 초기화 전 보관 요청이 있는 상태에서 SpawnFromPool이 먼저 불려도 안전하고 남은 부족분만 채움
                    GameObject preInitSpawnPoolObj = new GameObject("PreInitSpawnFirstPool");
                    SceneManager.MoveGameObjectToScene(preInitSpawnPoolObj, testScene);
                    ObjectPoolManager preInitSpawnPool = preInitSpawnPoolObj.AddComponent<ObjectPoolManager>();
                    try
                    {
                        preInitSpawnPool.PrewarmPool(plasmaProj, 14, 3);
                        GameObject first = preInitSpawnPool.SpawnFromPool(plasmaProj, testOrigin, Quaternion.identity);
                        if (first == null || preInitSpawnPool.GetPoolTotalCount(plasmaProj.name) != 10)
                            throw new InvalidOperationException("초기화 전 요청 상태에서 SpawnFromPool 지연 초기화 실패");
                        while (preInitSpawnPool.HasPendingPrewarm) preInitSpawnPool.StepPrewarm();
                        if (preInitSpawnPool.GetPoolTotalCount(plasmaProj.name) != 14)
                            throw new InvalidOperationException($"SpawnFromPool 후 남은 부족분 채우기 실패: total={preInitSpawnPool.GetPoolTotalCount(plasmaProj.name)}");
                    }
                    finally
                    {
                        Object.DestroyImmediate(preInitSpawnPoolObj);
                    }

                    // (a) 별도 격리 풀에서 프레임당 분할(최대 3개)·중복 요청·중복 반환 방지 검증
                    GameObject isolatedPoolObj = new GameObject("PrewarmUnitPool");
                    SceneManager.MoveGameObjectToScene(isolatedPoolObj, testScene);
                    ObjectPoolManager isolatedPool = isolatedPoolObj.AddComponent<ObjectPoolManager>();
                    isolatedPool.Initialize();
                    try
                    {
                        isolatedPool.PrewarmPool(plasmaProj, 10, 3);
                        int step1 = isolatedPool.StepPrewarm();
                        int step2 = isolatedPool.StepPrewarm();
                        if (step1 != 3 || step2 != 3 || isolatedPool.GetPoolTotalCount(plasmaProj.name) != 6)
                            throw new InvalidOperationException($"프레임당 분할 생성 불일치: step1={step1}, step2={step2}, total={isolatedPool.GetPoolTotalCount(plasmaProj.name)}");

                        // 같은 프리팹에 더 작거나 같은 목표를 재요청해도 중복 생성하지 않음
                        isolatedPool.PrewarmPool(plasmaProj, 8, 3);
                        isolatedPool.PrewarmPool(plasmaProj, 10, 3);
                        while (isolatedPool.HasPendingPrewarm)
                        {
                            if (isolatedPool.StepPrewarm() > 3)
                                throw new InvalidOperationException("프레임당 최대 생성 수(3) 초과");
                        }
                        if (isolatedPool.GetPoolTotalCount(plasmaProj.name) != 10 ||
                            isolatedPool.GetPoolAvailableCount(plasmaProj.name) != 10)
                        {
                            throw new InvalidOperationException($"목표 10 채우기 불일치: total={isolatedPool.GetPoolTotalCount(plasmaProj.name)}, avail={isolatedPool.GetPoolAvailableCount(plasmaProj.name)}");
                        }

                        // 더 큰 목표(14) 요청 시 부족분(4)만 추가 생성
                        isolatedPool.PrewarmPool(plasmaProj, 14, 3);
                        while (isolatedPool.HasPendingPrewarm) isolatedPool.StepPrewarm();
                        if (isolatedPool.GetPoolTotalCount(plasmaProj.name) != 14)
                            throw new InvalidOperationException($"목표 상향 추가 생성 불일치: total={isolatedPool.GetPoolTotalCount(plasmaProj.name)}");

                        // 모든 미리 채워진 오브젝트는 비활성 상태이며 중복 ReturnToPool 시 중복 등록되지 않음
                        GameObject spawned = isolatedPool.SpawnFromPool(plasmaProj.name, testOrigin, Quaternion.identity);
                        isolatedPool.ReturnToPool(plasmaProj.name, spawned);
                        isolatedPool.ReturnToPool(plasmaProj.name, spawned);
                        if (isolatedPool.GetPoolAvailableCount(plasmaProj.name) != 14)
                            throw new InvalidOperationException($"중복 반환 차단 실패: avail={isolatedPool.GetPoolAvailableCount(plasmaProj.name)}");

                        // (b) 상한(탄 64, 피격 24, 총구 12) 및 공격 속도 급증 재계산 검증
                        float savedSpeed = pm.currentPlayerData.rangedSpeed;
                        float savedExtra = pm.currentPlayerData.extraProjectiles;
                        try
                        {
                            burstEffect.ApplyEffect(pm, 7);  // 4점사
                            plasmaEffect.ApplyEffect(pm, 1);
                            runtime.FlushPendingRemovals();
                            pm.currentPlayerData.rangedSpeed = 5f;
                            pm.currentPlayerData.extraProjectiles = 4f;
                            drone.EstimatePoolPrewarmTargets(out _, out _, out _, out int capProj, out int capHit, out int capMuzzle);
                            if (capProj != RideDroneWeapon.MaxProjectilePoolTarget ||
                                capHit != RideDroneWeapon.MaxHitEffectPoolTarget ||
                                capMuzzle != RideDroneWeapon.MaxMuzzleEffectPoolTarget)
                            {
                                throw new InvalidOperationException($"풀 상한 불일치: proj={capProj}/64, hit={capHit}/24, muzzle={capMuzzle}/12");
                            }
                        }
                        finally
                        {
                            pm.currentPlayerData.rangedSpeed = savedSpeed;
                            pm.currentPlayerData.extraProjectiles = savedExtra;
                        }

                        // (c) Lv7 4점사 + 플라즈마 기본 공격 속도로 2초 이상 전투 시 새로 Instantiate되는 탄 수 비교 (수정 전 vs 수정 후)
                        int baselineInstantiates;
                        int prewarmedInstantiates;
                        float cooldown = Mathf.Max(0.02f, droneData.cooldown);
                        int attacksInTwoSeconds = Mathf.CeilToInt(2.05f / cooldown);

                        // 수정 전 방식: 최초 10개 풀로 시작, 미리 채우기 없음 (Lv7 4점사 2초 이상 총 발사 수만큼 SpawnFromPool 호출)
                        int totalShotsInTwoSeconds = attacksInTwoSeconds * 4;
                        GameObject beforePoolObj = new GameObject("BeforeCombatPool");
                        SceneManager.MoveGameObjectToScene(beforePoolObj, testScene);
                        ObjectPoolManager beforePool = beforePoolObj.AddComponent<ObjectPoolManager>();
                        beforePool.pools = new List<ObjectPoolManager.Pool>
                        {
                            new ObjectPoolManager.Pool { tag = plasmaProj.name, prefab = plasmaProj, size = 10 }
                        };
                        beforePool.Initialize();
                        try
                        {
                            beforePool.ResetFallbackInstantiateCounts();
                            for (int s = 0; s < totalShotsInTwoSeconds; s++)
                            {
                                beforePool.SpawnFromPool(plasmaProj, testOrigin, Quaternion.identity);
                            }
                            baselineInstantiates = beforePool.GetFallbackInstantiateCount(plasmaProj.name);
                        }
                        finally
                        {
                            Object.DestroyImmediate(beforePoolObj);
                        }

                        // 수정 후 방식: 미리 채우기 완료 후 동일한 2초 이상 실제 드론 공격·점사 진행
                        PropertyInfo instanceProp = typeof(ObjectPoolManager).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
                        ObjectPoolManager savedInstance = ObjectPoolManager.Instance;
                        GameObject afterPoolObj = new GameObject("AfterCombatPool");
                        SceneManager.MoveGameObjectToScene(afterPoolObj, testScene);
                        ObjectPoolManager afterPool = afterPoolObj.AddComponent<ObjectPoolManager>();
                        afterPool.Initialize();
                        try
                        {
                            instanceProp.SetValue(null, afterPool);
                            typeof(PlayerManager).GetField("objectPool", privateInstance)?.SetValue(pm, afterPool);

                            // 이전 요청 기록을 비우고 드론 미리 채우기 실행
                            InvokeOptionalLifecycle(drone, "OnDisable");
                            InvokeOptionalLifecycle(drone, "OnEnable");
                            drone.RequestPoolPrewarm();
                            while (afterPool.HasPendingPrewarm) afterPool.StepPrewarm();
                            foreach (CollisionObject c in afterPoolObj.GetComponentsInChildren<CollisionObject>(true)) InvokeOptionalLifecycle(c, "Awake");
                            foreach (PlasmaExplosionModifier m in afterPoolObj.GetComponentsInChildren<PlasmaExplosionModifier>(true)) InvokeOptionalLifecycle(m, "Awake");
                            afterPool.ResetFallbackInstantiateCounts();

                            for (int a = 0; a < attacksInTwoSeconds; a++)
                            {
                                ResetWeaponCooldown(drone);
                                drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                                StepBurstToCompletion(drone, 12, 0.02f);
                            }
                            prewarmedInstantiates = afterPool.GetFallbackInstantiateCount(plasmaProj.name);
                        }
                        finally
                        {
                            instanceProp.SetValue(null, savedInstance);
                            typeof(PlayerManager).GetField("objectPool", privateInstance)?.SetValue(pm, pool);
                            Object.DestroyImmediate(afterPoolObj);
                        }

                        if (baselineInstantiates <= 0 || prewarmedInstantiates != 0)
                        {
                            throw new InvalidOperationException(
                                $"전투 중 Instantiate 감소 검증 실패: before={baselineInstantiates}, after={prewarmedInstantiates}");
                        }

                        // (d) 런타임 캐시 검증: 유물 해제·재장착·비활성화·무기 교체 즉시 반영
                        burstEffect.RemoveEffect(pm, 7);
                        plasmaEffect.RemoveEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        ReturnAllActiveProjectiles(poolRoot, pool);
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        if (GetActiveProjectiles(poolRoot).Count != 1 || GetActiveProjectiles(poolRoot)[0].poolTag != "RideDroneProj")
                            throw new InvalidOperationException("캐시 상태에서 유물 해제 즉시 반영 실패");

                        // 런타임 비활성 시 즉시 무시, 재활성 시 즉시 반영
                        burstEffect.ApplyEffect(pm, 4);
                        plasmaEffect.ApplyEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        runtime.enabled = false;
                        ReturnAllActiveProjectiles(poolRoot, pool);
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        if (GetActiveProjectiles(poolRoot).Count != 1 || GetActiveProjectiles(poolRoot)[0].poolTag != "RideDroneProj")
                            throw new InvalidOperationException("캐시된 런타임 비활성 상태 무시 실패");

                        runtime.enabled = true;
                        ReturnAllActiveProjectiles(poolRoot, pool);
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        StepBurstToCompletion(drone, 12, 0.02f);
                        if (GetActiveProjectiles(poolRoot).Count != 3 || GetActiveProjectiles(poolRoot)[0].poolTag != "RideDronePlasmaProj")
                            throw new InvalidOperationException("캐시된 런타임 재활성 즉시 반영 실패");

                        burstEffect.RemoveEffect(pm, 4);
                        plasmaEffect.RemoveEffect(pm, 1);
                        runtime.FlushPendingRemovals();

                        results.Add($"PASS 풀 미리 채우기·상한·전투중 Instantiate 비교·런타임 캐시: 프레임당 3개 분할·중복방지·상한(64/24/12), Lv7 4점사+플라즈마 2초 전투 중 신규 Instantiate 수정전={baselineInstantiates} -> 수정후={prewarmedInstantiates}, 캐시 즉시 반영 확인");
                    }
                    finally
                    {
                        Object.DestroyImmediate(isolatedPoolObj);
                    }
                });
            }
            finally
            {
                if (runtime != null)
                {
                    InvokeOptionalLifecycle(runtime, "OnDisable");
                    InvokeOptionalLifecycle(runtime, "OnDestroy");
                }
                if (cloneDrone != null) InvokeOptionalLifecycle(cloneDrone, "OnDisable");
                if (drone != null) InvokeOptionalLifecycle(drone, "OnDisable");
                if (pm != null) InvokeOptionalLifecycle(pm, "OnDisable");
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);
                for (int i = 0; i < createdEnemyData.Count; i++)
                {
                    if (createdEnemyData[i] != null) Object.DestroyImmediate(createdEnemyData[i]);
                }
                if (droneData != null) Object.DestroyImmediate(droneData);
                if (previousActiveScene.IsValid()) SceneManager.SetActiveScene(previousActiveScene);
                EditorSceneManager.CloseScene(testScene, true);
            }
        }

        private static EnemyBase CreateTestEnemy(
            Scene scene,
            List<EnemyData> createdEnemyData,
            string name,
            Vector3 position,
            float maxHealth,
            bool extraCollider)
        {
            GameObject enemyObj = new GameObject(name) { tag = "Enemy" };
            SceneManager.MoveGameObjectToScene(enemyObj, scene);
            enemyObj.transform.position = position;

            CircleCollider2D primaryCol = enemyObj.AddComponent<CircleCollider2D>();
            primaryCol.radius = 0.2f;
            if (extraCollider)
            {
                GameObject childColObj = new GameObject("ExtraHitbox") { tag = "Enemy" };
                childColObj.transform.SetParent(enemyObj.transform, false);
                CircleCollider2D secondCol = childColObj.AddComponent<CircleCollider2D>();
                secondCol.radius = 0.25f;
            }

            EnemyData enemyData = ScriptableObject.CreateInstance<EnemyData>();
            enemyData.enemyName = name;
            enemyData.maxHealth = maxHealth;
            enemyData.moveSpeed = 0f;
            createdEnemyData.Add(enemyData);

            DummyVerifyEnemy enemy = enemyObj.AddComponent<DummyVerifyEnemy>();
            enemy.enemyData = enemyData;
            InvokeOptionalLifecycle(enemy, "Awake");
            enemy.Initialize(enemyData);
            return enemy;
        }

        private sealed class DummyVerifyEnemy : EnemyBase
        {
        }

        private static void StepBurstToCompletion(RideDroneWeapon weapon, int maxSteps, float dt)
        {
            for (int i = 0; i < maxSteps && weapon.PendingBurstShots > 0; i++)
            {
                weapon.StepBurst(dt);
            }
        }

        private static List<CollisionObject> GetActiveProjectiles(GameObject poolRoot)
        {
            return poolRoot.GetComponentsInChildren<CollisionObject>(true)
                .Where(c => c != null && c.gameObject.activeSelf)
                .ToList();
        }

        private static void ReturnAllActiveProjectiles(GameObject poolRoot, ObjectPoolManager pool)
        {
            foreach (CollisionObject c in poolRoot.GetComponentsInChildren<CollisionObject>(true))
            {
                if (c != null && c.gameObject.activeSelf)
                {
                    c.ReturnToPool();
                    InvokeOptionalLifecycle(c, "OnEnable");
                    if (c.TryGetComponent(out PlasmaExplosionModifier mod))
                    {
                        InvokeOptionalLifecycle(mod, "OnDisable");
                    }
                }
            }
        }

        private static void ResetWeaponCooldown(WeaponBase weapon)
        {
            FieldInfo field = typeof(WeaponBase).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(weapon, Time.time - 10f);
        }

        private static void InvokeOptionalLifecycle(object target, string methodName)
        {
            if (target == null) return;
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        private static void RunVerificationStep(List<string> results, string label, Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                results.Add($"FAIL {label}: {error.Message}");
                Debug.LogException(error);
            }
        }

        private static RelicData CreateOrUpdateBurstFeederRelic(Sprite icon)
        {
            RelicData relic = LoadOrCreateRelic(BurstFeederRelicPath);
            relic.name = "DroneBurstFeeder";
            relic.relicName = "DroneBurstFeeder";
            relic.koreanName = "연발 급탄기";
            relic.englishName = "Burst Feeder";
            relic.description_KR = "탑승 드론의 총구마다 2점사로 발사합니다.\n4레벨에 3점사, 7레벨에 4점사로 늘어나며 그 외 레벨에서는 피해가 증가합니다.";
            relic.description_EN = "The Ride Drone fires a 2-round burst from each muzzle.\nIncreases to 3 rounds at level 4 and 4 rounds at level 7; other levels increase damage.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "탑승 드론 장착 시 각 총구가 여러 발을 연달아 발사합니다.",
                    description_EN = "While riding the Ride Drone, each muzzle fires a rapid burst.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneBurstFeederRelicEffect
                        {
                            shotsPerMuzzleByLevel = new[] { 2, 2, 2, 3, 3, 3, 4 },
                            damageMultiplierByLevel = new[] { 0.60f, 0.65f, 0.70f, 0.70f, 0.75f, 0.80f, 0.80f },
                            baseShotInterval = 0.045f,
                            cooldownFillRatio = 0.8f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData CreateOrUpdatePlasmaMagazineRelic(Sprite icon, GameObject projPrefab, GameObject muzzlePrefab)
        {
            RelicData relic = LoadOrCreateRelic(PlasmaMagazineRelicPath);
            relic.name = "DronePlasmaMagazine";
            relic.relicName = "DronePlasmaMagazine";
            relic.koreanName = "플라즈마 탄창";
            relic.englishName = "Plasma Magazine";
            relic.description_KR = "탑승 드론의 총알을 플라즈마탄으로 바꿉니다.\n피해 +15% (레벨당 +4%p), 적중 시 주변 적에게 35% (레벨당 +3%p) 폭발 피해를 줍니다.";
            relic.description_EN = "Replaces the Ride Drone's bullets with plasma rounds.\n+15% damage (+4pp per level), and hits explode for 35% (+3pp per level) damage to nearby enemies.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "탑승 드론 장착 시 기본 탄환을 폭발형 플라즈마탄으로 교체합니다.",
                    description_EN = "While riding the Ride Drone, replaces standard bullets with explosive plasma rounds.",
                    effects = new List<RelicEffectBase>
                    {
                        new DronePlasmaMagazineRelicEffect
                        {
                            plasmaProjectilePrefab = projPrefab,
                            plasmaMuzzlePrefab = muzzlePrefab,
                            baseDirectDamageBonus = 0.15f,
                            directDamageBonusPerLevel = 0.04f,
                            baseExplosionDamageRatio = 0.35f,
                            explosionDamageRatioPerLevel = 0.03f,
                            explosionRadius = 0.8f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData LoadOrCreateRelic(string path)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
            if (relic != null) return relic;
            relic = ScriptableObject.CreateInstance<RelicData>();
            AssetDatabase.CreateAsset(relic, path);
            return relic;
        }

        private static void RegisterInPoolIfMissing(GachaPoolSO pool, RelicData relic)
        {
            if (pool == null || relic == null) return;
            if (pool.items == null) pool.items = new List<GachaItemRate>();
            if (!pool.items.Any(entry => entry.item == relic))
            {
                pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(pool);
            }
        }

        private static Sprite ImportSingle(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("이미지 임포터 누락: " + path);

            ConfigureImporter(importer, SpriteImportMode.Single);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = CenterPivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSheet(string path, Vector2Int cellSize, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("스프라이트 시트 임포터 로드 실패: " + path);

            ConfigureImporter(importer, SpriteImportMode.Multiple);

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (texture == null) throw new InvalidOperationException("스프라이트 시트 텍스처 로드 실패: " + path);

            if (texture.width % cellSize.x != 0 || texture.height % cellSize.y != 0)
            {
                throw new InvalidOperationException($"시트 크기가 셀 크기와 맞지 않습니다: {path} ({texture.width}x{texture.height})");
            }

            int columns = texture.width / cellSize.x;
            int rows = texture.height / cellSize.y;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);
            SpriteAlignment alignment = pivot == CenterPivot ? SpriteAlignment.Center : SpriteAlignment.Custom;

            for (int i = 0; i < rects.Length; i++)
            {
                Rect rect = new Rect((i % columns) * cellSize.x, (rows - 1 - (i / columns)) * cellSize.y, cellSize.x, cellSize.y);
                SpriteRect existing = previous.FirstOrDefault(entry => entry.rect == rect);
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
                rects.Select(entry => new SpriteNameFileIdPair(entry.name, entry.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.y)
                .ThenBy(sprite => sprite.rect.x)
                .ToArray();
        }

        private static void ConfigureImporter(TextureImporter importer, SpriteImportMode mode)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;

            TextureImporterPlatformSettings defaultPlatform = importer.GetDefaultPlatformTextureSettings();
            defaultPlatform.maxTextureSize = 2048;
            defaultPlatform.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(defaultPlatform);
        }

        private static AnimatorController CreateTimedAnimation(
            string name,
            Sprite[] frames,
            float[] durations,
            bool loop,
            string endEventMethod,
            out AnimationClip createdClip)
        {
            string basePath = $"{AnimationFolder}/{name}";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(basePath + ".anim");
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, basePath + ".anim");
            }

            clip.frameRate = 100f;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            clip.ClearCurves();

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
            float time = 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = time, value = frames[i] };
                time += i < durations.Length ? durations[i] : 0.05f;
            }
            keys[frames.Length] = new ObjectReferenceKeyframe
            {
                time = time,
                value = loop ? frames[0] : frames[frames.Length - 1]
            };

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = time;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (!loop && !string.IsNullOrEmpty(endEventMethod))
            {
                AnimationUtility.SetAnimationEvents(clip, new[]
                {
                    new AnimationEvent { time = time, functionName = endEventMethod }
                });
            }
            else
            {
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            }

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            createdClip = clip;

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(basePath + ".controller");
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(basePath + ".controller");
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == name)
                ?? stateMachine.states.Select(entry => entry.state).FirstOrDefault()
                ?? stateMachine.AddState(name);
            state.motion = clip;
            state.speed = 1f;
            stateMachine.defaultState = state;

            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static GameObject CreateOrUpdatePrefab(string path, Action<GameObject> configure)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
                    SceneManager.MoveGameObjectToScene(root, preview);
                    configure(root);
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success || prefab == null) throw new InvalidOperationException("프리팹 생성 실패: " + path);
                    return prefab;
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                configure(contents);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, path, out bool success);
                if (!success || saved == null) throw new InvalidOperationException("프리팹 갱신 실패: " + path);
                return saved;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void AssertImporterSettings(string pngPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            if (importer == null || texture == null ||
                Mathf.Abs(importer.spritePixelsPerUnit - PixelsPerUnit) > 0.01f ||
                importer.filterMode != FilterMode.Point ||
                importer.mipmapEnabled ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                throw new InvalidOperationException($"임포트 설정 불일치: {pngPath}");
            }

            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            if (texture.width != sourceWidth || texture.height != sourceHeight)
            {
                throw new InvalidOperationException(
                    $"임포트 크기 불일치: {pngPath} (imported={texture.width}x{texture.height}, source={sourceWidth}x{sourceHeight})");
            }
        }

        private static void AssertSheet(string pngPath, int expectedCount, Vector2 expectedPivot)
        {
            AssertImporterSettings(pngPath);
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().ToArray();
            if (sprites.Length != expectedCount)
                throw new InvalidOperationException($"프레임 수 불일치: {pngPath} ({sprites.Length} != {expectedCount})");
            foreach (Sprite sp in sprites)
            {
                Vector2 normPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                if (Mathf.Abs(normPivot.x - expectedPivot.x) > 0.001f || Mathf.Abs(normPivot.y - expectedPivot.y) > 0.001f)
                    throw new InvalidOperationException($"피벗 불일치: {sp.name} ({normPivot.x:F4}, {normPivot.y:F4})");
            }
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            return comp != null ? comp : target.AddComponent<T>();
        }

        private static void RestorePreservedLines(string assetPath, string[] originalLines)
        {
            string[] saved = File.ReadAllLines(assetPath);
            bool modified = false;
            int minLength = Mathf.Min(saved.Length, originalLines.Length);
            for (int i = 0; i < minLength; i++)
            {
                if (originalLines[i].Contains("guid:") && saved[i].Contains("{fileID: 0}"))
                {
                    saved[i] = originalLines[i];
                    modified = true;
                }
            }
            if (modified)
            {
                File.WriteAllLines(assetPath, saved);
            }
        }

        private static void AssertNoMissingObjectReferences(Object asset)
        {
            if (asset is GameObject go)
            {
                foreach (Component component in go.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) throw new InvalidOperationException($"누락된 스크립트 컴포넌트: {go.name}");
                    CheckSerializedObject(component, go.name + "/" + component.GetType().Name);
                }
            }
            else if (asset != null)
            {
                CheckSerializedObject(asset, asset.name);
            }
        }

        private static void CheckSerializedObject(Object target, string label)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.GetIterator();
            bool enterChildren = true;
            while (prop.NextVisible(enterChildren))
            {
                enterChildren = true;
                if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                    prop.objectReferenceValue == null &&
                    prop.objectReferenceInstanceIDValue != 0)
                {
                    throw new InvalidOperationException($"깨진 참조(Missing) 발견: {label}.{prop.propertyPath}");
                }
            }
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

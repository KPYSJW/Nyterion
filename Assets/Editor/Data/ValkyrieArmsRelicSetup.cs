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
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class ValkyrieArmsRelicSetup
    {
        public const string GatlingProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieGatlingProj.prefab";
        public const string GatlingMuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieGatlingMuzzle.prefab";
        public const string GatlingHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieGatlingHit.prefab";
        public const string GuidedMissilePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieGuidedMissile.prefab";
        public const string MissileExplosionPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieMissileExplosion.prefab";
        public const string HeatGaugeHudPrefabPath = "Assets/Prefabs/UI/HUD/ValkyrieHeatGaugeHUD.prefab";
        public const string HeatBarPrefabPath = "Assets/Prefabs/UI/HUD/ValkyrieHeatBar.prefab";

        public const string RotaryBarrelRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneRotaryBarrel.asset";
        public const string GuidedMissileRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneGuidedMissile.asset";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie";
        private const string HeatHudSpriteFolder = "Assets/Nytherion/Art/UI/HUD/Valkyrie";
        private const string RelicIconFolder = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Valkyrie";

        private const string BaseProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieProj.prefab";
        private const string BaseMuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieMuzzle.prefab";

        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string EpicRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string WeaponPrefabPath = ValkyrieWeaponSetup.WeaponPrefabPath;

        private const string OutputDir = "output/valkyrie_arms";
        private const string HeatOutputDir = "output/valkyrie_heat";
        private const string RequestFile = OutputDir + "/setup.request";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 GatlingMuzzlePivot = new Vector2(0f, 0.5f);
        private static readonly Vector2 GatlingHitPivot = new Vector2(11f / 14f, 0.5f);

        private static readonly float[] GatlingBulletDurations = { 0.04f, 0.04f };
        private static readonly float[] GatlingMuzzlePairDurations = { 0.035f, 0.035f };
        private static readonly float[] GatlingHitDurations = { 0.04f, 0.04f, 0.04f, 0.04f };
        private static readonly float[] MissileExplosionDurations = { 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f };

        static ValkyrieArmsRelicSetup() => EditorApplication.update += ProcessRequest;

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

        [MenuItem("Tools/Nytherion/Valkyrie/무장 유물 2종 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무장 유물 2종 에셋은 편집 모드에서 생성해 주세요.");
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

            // 1. 무장 몸체·글로우·잔상 18장 임포트 (96x96, 32PPU, Point, Uncompressed, BodyPivot)
            ValkyrieArmsSpriteSet gatBase = ImportArmsSet("Gat", "Base", 4);
            ValkyrieArmsSpriteSet gatBoost = ImportArmsSet("Gat", "Boost", 4);
            ValkyrieArmsSpriteSet misBase = ImportArmsSet("Mis", "Base", 10);
            ValkyrieArmsSpriteSet misBoost = ImportArmsSet("Mis", "Boost", 10);
            ValkyrieArmsSpriteSet gatMisBase = ImportArmsSet("GatMis", "Base", 8);
            ValkyrieArmsSpriteSet gatMisBoost = ImportArmsSet("GatMis", "Boost", 8);

            // 2. 개틀링 및 미사일 VFX 시트 임포트
            Sprite[] gatlingBulletFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Bullet.png", new Vector2Int(24, 3), CenterPivot);
            Sprite[] gatlingMuzzleFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Muzzle.png", new Vector2Int(26, 13), GatlingMuzzlePivot);
            Sprite[] gatlingHitFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Hit.png", new Vector2Int(14, 14), GatlingHitPivot);
            Sprite[] gatlingCasingFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Casing.png", new Vector2Int(4, 4), CenterPivot);

            Sprite[] missileFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Missile.png", new Vector2Int(29, 29), CenterPivot);
            Sprite[] missileSmokeFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Missile_Smoke.png", new Vector2Int(6, 6), CenterPivot);
            Sprite[] missileExplosionFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Missile_Explosion.png", new Vector2Int(40, 40), CenterPivot);
            Sprite[] heatSmokeFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Heat_Smoke.png", new Vector2Int(12, 12), CenterPivot);

            // 2-2. 과열 HUD·머리 위 막대 시트 임포트 (Point, Uncompressed, Mipmap 없음)
            Sprite[] heatGaugeLevelFrames = ImportSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Level.png", new Vector2Int(32, 64), CenterPivot);
            Sprite[] heatGaugeCoolFrames = ImportSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Cool.png", new Vector2Int(32, 64), CenterPivot);
            Sprite[] heatGaugeFlashFrames = ImportSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Flash.png", new Vector2Int(32, 64), CenterPivot);
            Sprite[] heatGaugeSmokeFrames = ImportSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Smoke.png", new Vector2Int(32, 64), CenterPivot);
            Sprite[] heatBarFrames = ImportSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Bar.png", new Vector2Int(40, 9), CenterPivot);
            Sprite[] heatBarFlashFrames = ImportSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Bar_Flash.png", new Vector2Int(40, 9), CenterPivot);

            if (gatlingBulletFrames.Length != 2 || gatlingMuzzleFrames.Length != 4 || gatlingHitFrames.Length != 4 ||
                gatlingCasingFrames.Length != 4 || missileFrames.Length != 32 || missileSmokeFrames.Length != 5 ||
                missileExplosionFrames.Length != 8 || heatSmokeFrames.Length != 14 ||
                heatGaugeLevelFrames.Length != 35 || heatGaugeCoolFrames.Length != 35 ||
                heatGaugeFlashFrames.Length != 2 || heatGaugeSmokeFrames.Length != 16 ||
                heatBarFrames.Length != 33 || heatBarFlashFrames.Length != 2)
            {
                throw new InvalidOperationException(
                    $"VFX/HUD 프레임 수 불일치: bullet={gatlingBulletFrames.Length}, muzzle={gatlingMuzzleFrames.Length}, " +
                    $"hit={gatlingHitFrames.Length}, casing={gatlingCasingFrames.Length}, missile={missileFrames.Length}, " +
                    $"smoke={missileSmokeFrames.Length}, explosion={missileExplosionFrames.Length}, heatSmoke={heatSmokeFrames.Length}, " +
                    $"gaugeLevel={heatGaugeLevelFrames.Length}, gaugeCool={heatGaugeCoolFrames.Length}, gaugeFlash={heatGaugeFlashFrames.Length}, " +
                    $"gaugeSmoke={heatGaugeSmokeFrames.Length}, bar={heatBarFrames.Length}, barFlash={heatBarFlashFrames.Length}");
            }

            // 3. 유물 아이콘 2종 임포트 및 교체된 DroneBurstFeeder.png 재임포트(.meta·GUID 보존)
            Sprite rotaryBarrelIcon = ImportSingle($"{RelicIconFolder}/DroneRotaryBarrel.png");
            Sprite guidedMissileIcon = ImportSingle($"{RelicIconFolder}/DroneGuidedMissile.png");
            AssetDatabase.ImportAsset($"{RelicIconFolder}/DroneBurstFeeder.png", ImportAssetOptions.ForceSynchronousImport);

            if (rotaryBarrelIcon == null || guidedMissileIcon == null)
            {
                throw new InvalidOperationException("회전 총열 또는 유도 미사일 유물 아이콘 임포트 실패");
            }

            // 4. 애니메이션 클립 및 컨트롤러 생성
            AnimatorController gatlingBulletController = CreateTimedAnimation(
                "ValkyrieGatlingBullet", gatlingBulletFrames, GatlingBulletDurations, true, null, out _);

            AnimationClip gatlingMuzzleClipA = CreateOrUpdateClip(
                "ValkyrieGatlingMuzzleA",
                new[] { gatlingMuzzleFrames[0], gatlingMuzzleFrames[1] },
                GatlingMuzzlePairDurations,
                false,
                nameof(SpriteMuzzleFlashEffect.AnimationFinished));
            AnimationClip gatlingMuzzleClipB = CreateOrUpdateClip(
                "ValkyrieGatlingMuzzleB",
                new[] { gatlingMuzzleFrames[2], gatlingMuzzleFrames[3] },
                GatlingMuzzlePairDurations,
                false,
                nameof(SpriteMuzzleFlashEffect.AnimationFinished));
            AnimatorController gatlingMuzzleController = CreateTwoStateController(
                "ValkyrieGatlingMuzzle",
                "VariantA", gatlingMuzzleClipA,
                "VariantB", gatlingMuzzleClipB);

            AnimatorController gatlingHitController = CreateTimedAnimation(
                "ValkyrieGatlingHit", gatlingHitFrames, GatlingHitDurations, false,
                nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

            AnimatorController missileExplosionController = CreateTimedAnimation(
                "ValkyrieMissileExplosion", missileExplosionFrames, MissileExplosionDurations, false,
                nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

            // 5. 개틀링 타격 이펙트 프리팹
            GameObject gatlingHitPrefab = CreateOrUpdatePrefab(GatlingHitPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = gatlingHitFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = gatlingHitController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "ValkyrieGatlingHit";
                so.FindProperty("animationStates").arraySize = 0;
                // +X가 탄 진행 방향이므로 진행 방향 정렬 + 왼쪽 발사 상하 보정을 켭니다.
                so.FindProperty("useUprightTravelDirection").boolValue = true;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 6. 개틀링 총구 불꽃 프리팹 (0·1 / 2·3 번갈아 재생)
            GameObject gatlingMuzzlePrefab = CreateOrUpdatePrefab(GatlingMuzzlePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = gatlingMuzzleFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.flipX = false;
                sr.flipY = false;
                sr.enabled = true;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = gatlingMuzzleController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.enabled = false;

                SpriteMuzzleFlashEffect flash = EnsureComponent<SpriteMuzzleFlashEffect>(root);
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("animationClip").objectReferenceValue = gatlingMuzzleClipA;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.FindProperty("lockPoseAndSortingOnPlay").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 5;
                SerializedProperty statesProp = so.FindProperty("alternateStateNames");
                statesProp.arraySize = 2;
                statesProp.GetArrayElementAtIndex(0).stringValue = "VariantA";
                statesProp.GetArrayElementAtIndex(1).stringValue = "VariantB";
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 7. 개틀링 투사체 프리팹 (ValkyrieProj.prefab과 동일 구성·수명, 머리 쪽 얇은 캡슐 높이 6px)
            GameObject gatlingProjPrefab = CreateOrUpdatePrefab(GatlingProjPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = gatlingBulletFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = gatlingBulletController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Rigidbody2D body = EnsureComponent<Rigidbody2D>(root);
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;

                EnsureComponent<ValkyrieProjectileSortingOrder>(root);

                CircleCollider2D strayCircle = root.GetComponent<CircleCollider2D>();
                if (strayCircle != null) Object.DestroyImmediate(strayCircle);

                // 24x3px(0.75x0.09375) 스프라이트의 머리(+X) 쪽에 높이 6px(0.1875) 가로 캡슐 트리거
                CapsuleCollider2D collider = EnsureComponent<CapsuleCollider2D>(root);
                collider.isTrigger = true;
                collider.direction = CapsuleDirection2D.Horizontal;
                collider.offset = new Vector2(0.1875f, 0f);
                collider.size = new Vector2(0.375f, 0.1875f);

                CollisionObject collision = EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = gatlingHitPrefab;
                collision.poolTag = "ValkyrieGatlingProj";
                collision.alignHitEffectToIncomingDirection = true;

                AutoReturnToPool lifetime = EnsureComponent<AutoReturnToPool>(root);
                SerializedObject so = new SerializedObject(lifetime);
                so.FindProperty("poolTag").stringValue = "ValkyrieGatlingProj";
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 8. 유도 미사일 폭발 VFX 프리팹 (몸·적보다 앞)
            GameObject missileExplosionPrefab = CreateOrUpdatePrefab(MissileExplosionPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = missileExplosionFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = missileExplosionController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "ValkyrieMissileExplosion";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 9. 유도 미사일 본체 프리팹 (Transform 회전 금지, 32칸 방향 시트)
            GameObject guidedMissilePrefab = CreateOrUpdatePrefab(GuidedMissilePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = missileFrames[24]; // i=12 (위) 불꽃 0
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = 10;

                ValkyrieGuidedMissile missile = EnsureComponent<ValkyrieGuidedMissile>(root);
                SerializedObject so = new SerializedObject(missile);
                so.FindProperty("spriteRenderer").objectReferenceValue = sr;
                SetObjectArray(so.FindProperty("frames"), missileFrames);
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 9-2. 발키리 기본·플라즈마 불꽃 프리팹 2종도 lockPoseAndSortingOnPlay 활성화, 탄 프리팹 2종도 Interpolate+정렬 복원 컴포넌트 적용
            ConfigureValkyrieMuzzleFlickerFix(BaseMuzzlePrefabPath);
            ConfigureValkyrieMuzzleFlickerFix(ValkyrieAmmoRelicSetup.PlasmaMuzzlePrefabPath);
            ConfigureValkyrieProjectileFlickerFix(BaseProjPrefabPath);
            ConfigureValkyrieProjectileFlickerFix(ValkyrieAmmoRelicSetup.PlasmaProjPrefabPath);

            // 9-3. 과열 화면 게이지 HUD & 머리 위 막대 프리팹 생성/갱신 (OutlawAmmoHUD / OutlawReloadBar 방식)
            GameObject heatGaugeHudPrefab = CreateOrUpdateHeatGaugeHudPrefab(
                heatGaugeLevelFrames, heatGaugeCoolFrames, heatGaugeFlashFrames, heatGaugeSmokeFrames);
            GameObject heatBarPrefab = CreateOrUpdateHeatBarPrefab(
                spriteMaterial, heatBarFrames, heatBarFlashFrames);

            // 10. Valkyrie.prefab에 6개 무장 세트(과열 1~3단계 포함) 연결 (기존 직렬화 필드 무변경)
            BindArmsSetsToValkyriePrefab(gatBase, gatBoost, misBase, misBoost, gatMisBase, gatMisBoost);

            // 11. 유물 에셋 2종 생성/갱신
            RelicData rotaryRelic = CreateOrUpdateRotaryBarrelRelic(
                rotaryBarrelIcon, gatlingProjPrefab, gatlingMuzzlePrefab, gatlingCasingFrames,
                heatSmokeFrames, heatGaugeHudPrefab, heatBarPrefab);
            RelicData missileRelic = CreateOrUpdateGuidedMissileRelic(
                guidedMissileIcon, guidedMissilePrefab, missileExplosionPrefab, missileSmokeFrames);

            // 12. RelicDatabase 및 Epic_Relic 가챠 풀 등록 (중복 방지, 기존 줄 보존)
            RelicData[] newRelics = { rotaryRelic, missileRelic };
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

            string summary = "PASS 발키리 무장 유물 2종(회전 총열·유도 미사일) 에셋·프리팹 생성, Valkyrie.prefab 연결 및 DB/Epic 가챠 풀 등록 완료\n" +
                $"Relics: {RotaryBarrelRelicPath} (Epic), {GuidedMissileRelicPath} (Epic)\n" +
                $"Prefabs: {GatlingProjPrefabPath}, {GatlingMuzzlePrefabPath}, {GatlingHitPrefabPath}, {GuidedMissilePrefabPath}, {MissileExplosionPrefabPath}\n";
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[ValkyrieArmsRelicSetup] " + summary);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/무장 유물 2종 전체 검증")]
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
                Debug.LogError("[ValkyrieArmsRelicSetup] 검증 실패 항목 존재:\n" + report);
            }
            else
            {
                Debug.Log("[ValkyrieArmsRelicSetup] 검증 완료:\n" + report);
            }
        }

        private static void VerifyAssetsAndRegistrations(List<string> results)
        {
            RunVerificationStep(results, "에셋·임포트·DB·가챠·프리팹 연결 검증", () =>
            {
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
                GachaPoolSO epicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicPoolPath);
                RelicData rotaryRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RotaryBarrelRelicPath);
                RelicData missileRelic = AssetDatabase.LoadAssetAtPath<RelicData>(GuidedMissileRelicPath);
                GameObject gatProj = AssetDatabase.LoadAssetAtPath<GameObject>(GatlingProjPrefabPath);
                GameObject gatMuzzle = AssetDatabase.LoadAssetAtPath<GameObject>(GatlingMuzzlePrefabPath);
                GameObject gatHit = AssetDatabase.LoadAssetAtPath<GameObject>(GatlingHitPrefabPath);
                GameObject missilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuidedMissilePrefabPath);
                GameObject missileExp = AssetDatabase.LoadAssetAtPath<GameObject>(MissileExplosionPrefabPath);
                GameObject valkyriePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);

                if (relicDb == null || epicPool == null || rotaryRelic == null || missileRelic == null ||
                    gatProj == null || gatMuzzle == null || gatHit == null ||
                    missilePrefab == null || missileExp == null || valkyriePrefab == null)
                {
                    throw new InvalidOperationException("필수 에셋 또는 프리팹 누락");
                }

                foreach (Object asset in new Object[] { rotaryRelic, missileRelic, gatProj, gatMuzzle, gatHit, missilePrefab, missileExp, valkyriePrefab })
                {
                    AssertNoMissingObjectReferences(asset);
                }

                if (relicDb.allRelics.Count(r => r == rotaryRelic) != 1 ||
                    relicDb.allRelics.Count(r => r == missileRelic) != 1)
                {
                    throw new InvalidOperationException("RelicDatabase 등록 횟수 오류");
                }

                if (epicPool.items.Count(e => e.item == rotaryRelic && e.weight == 100) != 1 ||
                    epicPool.items.Count(e => e.item == missileRelic && e.weight == 100) != 1)
                {
                    throw new InvalidOperationException("Epic_Relic 가챠 풀 등록 오류");
                }

                if (rotaryRelic.rarity != Rarity.Epic || missileRelic.rarity != Rarity.Epic ||
                    rotaryRelic.Image == null || missileRelic.Image == null)
                {
                    throw new InvalidOperationException("유물 등급 또는 아이콘 누락");
                }

                string err2 = null;
                if (!RelicInfluencePolicy.TryValidateInfluenceZones(rotaryRelic.influenceZones, out string err1) ||
                    !RelicInfluencePolicy.TryValidateInfluenceZones(missileRelic.influenceZones, out err2))
                {
                    throw new InvalidOperationException($"영향 구역 검증 실패: {err1} / {err2}");
                }

                // 두 유물의 영향 구역이 서로 다른지 확인
                string sig1 = string.Join(",", rotaryRelic.influenceZones.Select(z => $"{z.offset.x}:{z.offset.y}:{(int)z.type}:{z.levelAmount}"));
                string sig2 = string.Join(",", missileRelic.influenceZones.Select(z => $"{z.offset.x}:{z.offset.y}:{(int)z.type}:{z.levelAmount}"));
                if (sig1 == sig2) throw new InvalidOperationException("두 유물의 영향 구역이 동일합니다.");

                // 시트 임포트 설정·프레임·피벗 검증
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Gat_Base_Body.png", 40, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Gat_Base_Glow.png", 40, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Gat_Base_Ghost.png", 25, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Gat_Boost_Body.png", 40, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Gat_Boost_Glow.png", 40, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Gat_Boost_Ghost.png", 25, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Mis_Base_Body.png", 100, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Mis_Base_Glow.png", 100, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Mis_Base_Ghost.png", 25, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Mis_Boost_Body.png", 100, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Mis_Boost_Glow.png", 100, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_Mis_Boost_Ghost.png", 25, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_GatMis_Base_Body.png", 80, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_GatMis_Base_Glow.png", 80, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_GatMis_Base_Ghost.png", 25, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_GatMis_Boost_Body.png", 80, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_GatMis_Boost_Glow.png", 80, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_GatMis_Boost_Ghost.png", 25, BodyPivot);

                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Bullet.png", 2, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Muzzle.png", 4, GatlingMuzzlePivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Hit.png", 4, GatlingHitPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Gatling_Casing.png", 4, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Missile.png", 32, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Missile_Smoke.png", 5, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Missile_Explosion.png", 8, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Heat_Smoke.png", 14, CenterPivot);

                // 과열 1~3단계 몸체 12장 시트 검증
                foreach (string equip in new[] { "Gat", "GatMis" })
                {
                    int expectedBodyCount = equip == "Gat" ? 40 : 80;
                    foreach (string boost in new[] { "Base", "Boost" })
                    {
                        for (int h = 1; h <= 3; h++)
                        {
                            AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Arms_{equip}_{boost}_Heat{h}.png", expectedBodyCount, BodyPivot);
                        }
                    }
                }

                // 과열 HUD·막대 6장 시트 검증
                AssertSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Level.png", 35, CenterPivot);
                AssertSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Cool.png", 35, CenterPivot);
                AssertSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Flash.png", 2, CenterPivot);
                AssertSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Gauge_Smoke.png", 16, CenterPivot);
                AssertSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Bar.png", 33, CenterPivot);
                AssertSheet($"{HeatHudSpriteFolder}/Valkyrie_Heat_Bar_Flash.png", 2, CenterPivot);

                GameObject heatHudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeatGaugeHudPrefabPath);
                GameObject heatBarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeatBarPrefabPath);
                if (heatHudPrefab == null || heatHudPrefab.GetComponent<ValkyrieHeatGaugeHUD>() == null ||
                    heatBarPrefab == null || heatBarPrefab.GetComponent<ValkyrieHeatBar>() == null)
                {
                    throw new InvalidOperationException("과열 HUD 또는 머리 위 막대 프리팹 누락");
                }
                AssertNoMissingObjectReferences(heatHudPrefab);
                AssertNoMissingObjectReferences(heatBarPrefab);

                // 깜빡임 수정 설정 검증: 불꽃 프리팹 3종 lockPoseAndSortingOnPlay=true, 탄 프리팹 3종 Interpolate+정렬 복원
                foreach (string muzzlePath in new[] { BaseMuzzlePrefabPath, ValkyrieAmmoRelicSetup.PlasmaMuzzlePrefabPath, GatlingMuzzlePrefabPath })
                {
                    GameObject muzzleAsset = AssetDatabase.LoadAssetAtPath<GameObject>(muzzlePath);
                    SpriteMuzzleFlashEffect flash = muzzleAsset != null ? muzzleAsset.GetComponent<SpriteMuzzleFlashEffect>() : null;
                    if (flash == null || !flash.LockPoseAndSortingOnPlay)
                    {
                        throw new InvalidOperationException($"발키리 불꽃 프리팹 lockPoseAndSortingOnPlay 미활성: {muzzlePath}");
                    }
                }
                foreach (string projPath in new[] { BaseProjPrefabPath, ValkyrieAmmoRelicSetup.PlasmaProjPrefabPath, GatlingProjPrefabPath })
                {
                    GameObject projAsset = AssetDatabase.LoadAssetAtPath<GameObject>(projPath);
                    Rigidbody2D projRb = projAsset != null ? projAsset.GetComponent<Rigidbody2D>() : null;
                    if (projRb == null || projRb.interpolation != RigidbodyInterpolation2D.Interpolate ||
                        projAsset.GetComponent<ValkyrieProjectileSortingOrder>() == null)
                    {
                        throw new InvalidOperationException($"발키리 탄 프리팹 Interpolate 또는 정렬 복원 컴포넌트 누락: {projPath}");
                    }
                }

                DroneRotaryBarrelRelicEffect rotaryVerifyEffect = rotaryRelic.effectModules[0].effects[0] as DroneRotaryBarrelRelicEffect;
                if (rotaryVerifyEffect == null ||
                    Mathf.Abs(rotaryVerifyEffect.heatUpDuration - 5f) > 0.001f ||
                    Mathf.Abs(rotaryVerifyEffect.coolDownDuration - 1.5f) > 0.001f ||
                    Mathf.Abs(rotaryVerifyEffect.overheatDuration - 1.8f) > 0.001f ||
                    Mathf.Abs(rotaryVerifyEffect.maxHeatDamageMultiplier - 1.3f) > 0.001f ||
                    rotaryVerifyEffect.heatSmokeFrames == null || rotaryVerifyEffect.heatSmokeFrames.Length != 14 ||
                    rotaryVerifyEffect.heatGaugeHudPrefab != heatHudPrefab ||
                    rotaryVerifyEffect.heatBarPrefab != heatBarPrefab ||
                    !rotaryRelic.description_KR.Contains("과열") ||
                    !rotaryRelic.description_EN.ToLowerInvariant().Contains("overheat"))
                {
                    throw new InvalidOperationException("DroneRotaryBarrel 과열 필드·연출 참조·설명 검증 실패");
                }

                AssertImporterSettings($"{RelicIconFolder}/DroneRotaryBarrel.png");
                AssertImporterSettings($"{RelicIconFolder}/DroneGuidedMissile.png");
                AssertImporterSettings($"{RelicIconFolder}/DroneBurstFeeder.png");

                CollisionObject gatCol = gatProj.GetComponent<CollisionObject>();
                CapsuleCollider2D gatCap = gatProj.GetComponent<CapsuleCollider2D>();
                if (gatCol == null || gatCol.hitEffectPrefab != gatHit || !gatCol.alignHitEffectToIncomingDirection ||
                    gatCol.poolTag != "ValkyrieGatlingProj" || gatCap == null || !gatCap.isTrigger ||
                    gatCap.direction != CapsuleDirection2D.Horizontal || Mathf.Abs(gatCap.size.y - 6f / 32f) > 0.02f)
                {
                    throw new InvalidOperationException("ValkyrieGatlingProj 프리팹 구성 불일치");
                }

                results.Add("PASS 에셋·임포트·DB·가챠·프리팹 연결 검증: 18장 무장시트·7장 VFX시트·3종 아이콘·5개 프리팹·2종 유물·Valkyrie.prefab 참조 누락 0건");
            });
        }

        private static void VerifyGameplayBehaviors(List<string> results)
        {
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(testScene);
            Vector3 testOrigin = new Vector3(700f, 700f, 0f);
            BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

            GameObject poolRoot = null;
            PlayerManager pm = null;
            ValkyrieWeapon drone = null;
            ValkyrieRelicRuntime runtime = null;
            WeaponData originalDroneData = AssetDatabase.LoadAssetAtPath<WeaponData>(ValkyrieWeaponSetup.DataPath);
            WeaponData droneData = Object.Instantiate(originalDroneData);
            droneData.fireSound = null;
            droneData.fireSoundVariants = null;
            List<EnemyData> createdEnemyData = new List<EnemyData>();
            List<GameObject> spawnedEnemies = new List<GameObject>();

            RelicData rotaryRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RotaryBarrelRelicPath);
            RelicData missileRelic = AssetDatabase.LoadAssetAtPath<RelicData>(GuidedMissileRelicPath);
            RelicData burstRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieAmmoRelicSetup.BurstFeederRelicPath);
            RelicData plasmaRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieAmmoRelicSetup.PlasmaMagazineRelicPath);

            DroneRotaryBarrelRelicEffect rotaryEffect = rotaryRelic.effectModules[0].effects[0] as DroneRotaryBarrelRelicEffect;
            DroneGuidedMissileRelicEffect missileEffect = missileRelic.effectModules[0].effects[0] as DroneGuidedMissileRelicEffect;
            DroneBurstFeederRelicEffect burstEffect = burstRelic.effectModules[0].effects[0] as DroneBurstFeederRelicEffect;
            DronePlasmaMagazineRelicEffect plasmaEffect = plasmaRelic.effectModules[0].effects[0] as DronePlasmaMagazineRelicEffect;

            try
            {
                // ObjectPoolManager 초기화
                poolRoot = new GameObject("ArmsVerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, testScene);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                InvokeOptionalLifecycle(pool, "Awake");

                GameObject gatProjPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatlingProjPrefabPath);
                GameObject gatMuzzlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatlingMuzzlePrefabPath);
                GameObject gatHitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatlingHitPrefabPath);
                GameObject plasmaProjPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyrieAmmoRelicSetup.PlasmaProjPrefabPath);
                GameObject plasmaMuzzlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyrieAmmoRelicSetup.PlasmaMuzzlePrefabPath);
                GameObject plasmaHitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyrieAmmoRelicSetup.PlasmaHitPrefabPath);
                GameObject missilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuidedMissilePrefabPath);
                GameObject missileExpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MissileExplosionPrefabPath);

                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = originalDroneData.projectilePrefab.name, prefab = originalDroneData.projectilePrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = originalDroneData.hitEffectPrefab.name, prefab = originalDroneData.hitEffectPrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = gatProjPrefab.name, prefab = gatProjPrefab, size = 24 },
                    new ObjectPoolManager.Pool { tag = gatMuzzlePrefab.name, prefab = gatMuzzlePrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = gatHitPrefab.name, prefab = gatHitPrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = plasmaProjPrefab.name, prefab = plasmaProjPrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = plasmaMuzzlePrefab.name, prefab = plasmaMuzzlePrefab, size = 6 },
                    new ObjectPoolManager.Pool { tag = plasmaHitPrefab.name, prefab = plasmaHitPrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = missilePrefab.name, prefab = missilePrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = missileExpPrefab.name, prefab = missileExpPrefab, size = 8 }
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
                GameObject eventMgrObj = new GameObject("ArmsVerifyEventManager");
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

                // Valkyrie 장착
                GameObject dronePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);
                GameObject droneObj = Object.Instantiate(dronePrefab, playerObj.transform);
                drone = droneObj.GetComponent<ValkyrieWeapon>();
                InvokeOptionalLifecycle(drone, "Awake");
                drone.Initialize(droneData);
                combat.currentWeapon = drone;

                runtime = ValkyrieRelicRuntime.GetOrCreate(pm);
                float baseShotDamage = droneData.damage * drone.CurrentDamageMultiplier;

                // 두 유물 없을 때 기준선 기록
                drone.ApplyDirectionIndex(2); // Right
                string baselineBackName = drone.BackRenderer.sprite != null ? drone.BackRenderer.sprite.name : "";
                string baselineFrontName = drone.FrontRenderer.sprite != null ? drone.FrontRenderer.sprite.name : "";
                Vector3 baselineLeftMuzzle = drone.LeftMuzzle.localPosition;

                // 1. 회전 총열 레벨 1~7 피해 배율 및 가속/감속·총열 회전·탄피 검증
                RunVerificationStep(results, "회전 총열 레벨 1~7 피해·가속/감속·총열회전·탄피", () =>
                {
                    float[] expectedMults = { 0.55f, 0.60f, 0.65f, 0.70f, 0.75f, 0.80f, 0.85f };
                    if (Mathf.Abs(rotaryEffect.EvaluateDamageMultiplier(0) - 0.55f) > 0.001f ||
                        Mathf.Abs(rotaryEffect.EvaluateDamageMultiplier(99) - 0.85f) > 0.001f)
                    {
                        throw new InvalidOperationException("회전 총열 레벨 클램프 오류");
                    }

                    for (int lv = 1; lv <= 7; lv++)
                    {
                        ReturnAllActiveProjectiles(poolRoot, pool);
                        rotaryEffect.ApplyEffect(pm, lv);
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));

                        List<CollisionObject> active = GetActiveProjectiles(poolRoot);
                        if (active.Count != 1 || active[0].poolTag != "ValkyrieGatlingProj")
                            throw new InvalidOperationException($"Lv{lv} 개틀링 탄 발사 오류: count={active.Count}");
                        float expectedDmg = baseShotDamage * expectedMults[lv - 1];
                        if (Mathf.Abs(active[0].damage - expectedDmg) > 0.05f)
                            throw new InvalidOperationException($"Lv{lv} 피해 불일치: {active[0].damage:F3} != {expectedDmg:F3}");
                    }

                    // 가속(1.2s -> 2.5x) & 감속(0.6s -> 1.0x)
                    drone.ResetRotaryBarrelState();
                    float baseCd = drone.CurrentEffectiveCooldown;
                    for (int i = 0; i < 12; i++)
                    {
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                        drone.StepRotaryBarrel(0.1f);
                    }
                    if (Mathf.Abs(drone.CurrentRotaryFireRateMultiplier - 2.5f) > 0.05f)
                        throw new InvalidOperationException($"1.2초 가속 후 연사 배율 불일치: {drone.CurrentRotaryFireRateMultiplier:F3}");
                    float maxCd = drone.CurrentEffectiveCooldown;
                    if (Mathf.Abs(maxCd - Mathf.Max(0.02f, baseCd / 2.5f)) > 0.005f)
                        throw new InvalidOperationException($"최고 연사 쿨타임 불일치: {maxCd:F4}");

                    // 총열 회전 프레임 정지 시 마지막 프레임 유지
                    int stoppedFrameBefore = drone.RotaryBarrelFrameIndex;
                    // holdWindow(0.25s) + spinDown(0.6s) 이상 경과
                    for (int i = 0; i < 15; i++) drone.StepRotaryBarrel(0.1f);
                    if (Mathf.Abs(drone.CurrentRotaryFireRateMultiplier - 1.0f) > 0.02f)
                        throw new InvalidOperationException($"감속 후 연사 배율 미복귀: {drone.CurrentRotaryFireRateMultiplier:F3}");
                    int frameAfterStop = drone.RotaryBarrelFrameIndex;
                    drone.StepRotaryBarrel(0.5f);
                    if (drone.RotaryBarrelFrameIndex != frameAfterStop)
                        throw new InvalidOperationException("정지 후 총열 프레임이 유지되지 않음");

                    // 탄피 최대 24개 버퍼 및 소멸 검증
                    drone.ClearCasings();
                    for (int i = 0; i < 30; i++)
                    {
                        ReturnAllActiveProjectiles(poolRoot, pool);
                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    }
                    if (drone.CasingHost == null || drone.CasingHost.ActiveCount > ValkyrieGatlingCasingHost.MaxCasings || drone.CasingHost.ActiveCount == 0)
                        throw new InvalidOperationException($"탄피 버퍼 수 오류: {drone.CasingHost?.ActiveCount}");
                    drone.CasingHost.Step(0.6f);
                    if (drone.CasingHost.ActiveCount != 0)
                        throw new InvalidOperationException($"탄피 0.5초 후 미소멸: {drone.CasingHost.ActiveCount}");

                    // 총구 불꽃 뒤/앞 정렬 판정 (Up, UpRight = 뒤 / 그 외 = 앞)
                    drone.ApplyDirectionIndex(4); // Up
                    bool upBehind = drone.ShouldDrawMuzzleBehindBack();
                    drone.ApplyDirectionIndex(3); // UpRight
                    bool upRightBehind = drone.ShouldDrawMuzzleBehindBack();
                    drone.ApplyDirectionIndex(2); // Right
                    bool rightBehind = drone.ShouldDrawMuzzleBehindBack();
                    drone.ApplyDirectionIndex(0); // Down
                    bool downBehind = drone.ShouldDrawMuzzleBehindBack();
                    if (!upBehind || !upRightBehind || rightBehind || downBehind)
                        throw new InvalidOperationException($"총구 불꽃 정렬 오류: Up={upBehind}, UpRight={upRightBehind}, Right={rightBehind}, Down={downBehind}");

                    ReturnAllActiveProjectiles(poolRoot, pool);
                    results.Add("PASS 회전 총열 레벨 1~7 피해·가속/감속·총열회전·탄피: Lv1~7(0.55~0.85), 1.2s→2.5배/0.6s→1.0배, 정지 프레임 유지, 탄피 24상한/소멸, 총구 정렬 일치");
                });

                // 2. 연발 급탄기 / 플라즈마 조합 및 수렴 거리 검증
                RunVerificationStep(results, "급탄기·플라즈마 조합 및 수렴 거리", () =>
                {
                    rotaryEffect.ApplyEffect(pm, 1); // 0.55x
                    burstEffect.ApplyEffect(pm, 1); // 2점사, 0.60x
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);

                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    StepBurstToCompletion(drone, 15, 0.02f);
                    List<CollisionObject> comboBurst = GetActiveProjectiles(poolRoot);
                    float expectedBurstRotary = baseShotDamage * 0.55f * 0.60f;
                    if (comboBurst.Count != 2 || Mathf.Abs(comboBurst[0].damage - expectedBurstRotary) > 0.05f)
                        throw new InvalidOperationException($"급탄기+회전총열 조합 오류: count={comboBurst.Count}, dmg={comboBurst[0].damage:F3} != {expectedBurstRotary:F3}");

                    // 플라즈마 우선 (플라즈마 탄·총구·피격 우선, 연사·몸체는 개틀링, 탄피 미생성)
                    plasmaEffect.ApplyEffect(pm, 1); // 1.15x
                    drone.ClearCasings();
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);

                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    StepBurstToCompletion(drone, 15, 0.02f);
                    List<CollisionObject> comboPlasma = GetActiveProjectiles(poolRoot);
                    float expectedTriple = baseShotDamage * 0.55f * 0.60f * 1.15f;
                    if (comboPlasma.Count != 2 || comboPlasma[0].poolTag != "ValkyriePlasmaProj" ||
                        Mathf.Abs(comboPlasma[0].damage - expectedTriple) > 0.05f ||
                        !drone.IsRotaryBarrelVisualActive ||
                        (drone.CasingHost != null && drone.CasingHost.ActiveCount > 0))
                    {
                        throw new InvalidOperationException("플라즈마+회전총열 우선순위 또는 곱연산 오류");
                    }

                    burstEffect.RemoveEffect(pm, 1);
                    plasmaEffect.RemoveEffect(pm, 1);
                    runtime.FlushPendingRemovals();

                    // 수렴 거리: 회전 총열일 때 조준점(거리 4)에서 좌우 탄이 교차
                    drone.ApplyDirectionIndex(2); // Right
                    Vector3 aimPoint = testOrigin + new Vector3(4f, 0f, 0f);
                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, aimPoint);
                    CollisionObject leftShot = GetActiveProjectiles(poolRoot)[0];
                    Vector2 leftPos = leftShot.transform.position;
                    Vector2 leftDir = leftShot.GetComponent<Rigidbody2D>().velocity.normalized;

                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, aimPoint);
                    CollisionObject rightShot = GetActiveProjectiles(poolRoot)[0];
                    Vector2 rightPos = rightShot.transform.position;
                    Vector2 rightDir = rightShot.GetComponent<Rigidbody2D>().velocity.normalized;

                    // 두 직선의 교점 X가 조준점(testOrigin.x + 4) 부근인지 확인
                    float denom = leftDir.x * rightDir.y - leftDir.y * rightDir.x;
                    if (Mathf.Abs(denom) < 0.0001f)
                        throw new InvalidOperationException("개틀링 좌우 탄이 수렴하지 않음");
                    float t = ((rightPos.x - leftPos.x) * rightDir.y - (rightPos.y - leftPos.y) * rightDir.x) / denom;
                    Vector2 intersect = leftPos + leftDir * t;
                    if (Vector2.Distance(intersect, aimPoint) > 0.25f)
                        throw new InvalidOperationException($"수렴 지점 오차: intersect={intersect}, aim={aimPoint}");

                    ReturnAllActiveProjectiles(poolRoot, pool);
                    results.Add("PASS 급탄기·플라즈마 조합 및 수렴 거리: 곱연산, 플라즈마 탄 우선+개틀링 외형/연사, 조준점 수렴 확인");
                });

                // 3. 6개 장비 조합 × 5방향 × flipX 스프라이트·불빛·잔상 선택 검증
                RunVerificationStep(results, "6장비×5방향×flipX 스프라이트·글로우·잔상 선택", () =>
                {
                    var combos = new (bool gat, bool mis, bool boost, string prefix)[]
                    {
                        (true, false, false, "Valkyrie_Arms_Gat_Base_"),
                        (true, false, true, "Valkyrie_Arms_Gat_Boost_"),
                        (false, true, false, "Valkyrie_Arms_Mis_Base_"),
                        (false, true, true, "Valkyrie_Arms_Mis_Boost_"),
                        (true, true, false, "Valkyrie_Arms_GatMis_Base_"),
                        (true, true, true, "Valkyrie_Arms_GatMis_Boost_")
                    };
                    // 8방향 인덱스 중 5방향(flipX=false: 0,1,2,3,4) + flipX=true(5,6,7)
                    int[] dirIndices = { 0, 1, 2, 3, 4, 5, 6, 7 };

                    drone.SetShieldGlowActive(true);
                    int checkedCount = 0;
                    foreach (var c in combos)
                    {
                        drone.SetThrusterVisualActive(c.boost);
                        drone.SetArmsVisualState(c.gat, c.mis, false);
                        foreach (int dirIdx in dirIndices)
                        {
                            drone.ApplyDirectionIndex(dirIdx);
                            string backName = drone.BackRenderer.sprite != null ? drone.BackRenderer.sprite.name : "";
                            string frontName = drone.FrontRenderer.sprite != null ? drone.FrontRenderer.sprite.name : "";
                            string glowBackName = drone.ShieldGlowBackRenderer.sprite != null ? drone.ShieldGlowBackRenderer.sprite.name : "";
                            string glowFrontName = drone.ShieldGlowFrontRenderer.sprite != null ? drone.ShieldGlowFrontRenderer.sprite.name : "";

                            if (!backName.StartsWith(c.prefix + "Body") || !frontName.StartsWith(c.prefix + "Body") ||
                                !glowBackName.StartsWith(c.prefix + "Glow") || !glowFrontName.StartsWith(c.prefix + "Glow"))
                            {
                                throw new InvalidOperationException(
                                    $"스프라이트 선택 불일치 ({c.prefix}, dir={dirIdx}): back={backName}, front={frontName}, glowB={glowBackName}, glowF={glowFrontName}");
                            }

                            bool expectedFlip = dirIdx >= 5;
                            if (drone.BackRenderer.flipX != expectedFlip || drone.FrontRenderer.flipX != expectedFlip ||
                                drone.ShieldGlowBackRenderer.flipX != expectedFlip)
                            {
                                throw new InvalidOperationException($"flipX 불일치 (dir={dirIdx})");
                            }

                            // 대시 잔상 확인
                            drone.PlayMountedDashEffect(Vector2.right, 3f, 0.2f);
                            string ghostName = drone.DashEffectHost != null ? drone.DashEffectHost.LastGhostSpriteName : "";
                            if (!ghostName.StartsWith(c.prefix + "Ghost"))
                            {
                                throw new InvalidOperationException($"잔상 선택 불일치 ({c.prefix}, dir={dirIdx}): {ghostName}");
                            }
                            drone.ClearDashEffects();
                            checkedCount++;
                        }

                        // 미사일 포함 시 빈 상자 프레임 전환 확인
                        if (c.mis)
                        {
                            drone.ApplyDirectionIndex(2);
                            string loadedFront = drone.FrontRenderer.sprite.name;
                            drone.SetArmsVisualState(c.gat, c.mis, true);
                            string emptyFront = drone.FrontRenderer.sprite.name;
                            if (loadedFront == emptyFront)
                                throw new InvalidOperationException($"미사일 빈 상자 프레임 전환 실패 ({c.prefix})");
                        }
                    }

                    drone.SetShieldGlowActive(false);
                    drone.SetThrusterVisualActive(false);
                    rotaryEffect.RemoveEffect(pm, 7);
                    runtime.FlushPendingRemovals();
                    drone.SetArmsVisualState(false, false, false);
                    results.Add($"PASS 6장비×5방향×flipX 스프라이트·글로우·잔상 선택: 총 {checkedCount}조합 Body/Glow/Ghost·flipX·빈상자 전환 모두 일치");
                });

                // 4. 유도 미사일 16방향 식·레벨 피해·4발 솟구침→추적→명중·이동 적·사망 재지정·적 없을 때 미발사
                RunVerificationStep(results, "유도 미사일 16방향·레벨피해·추적·재지정·적없음", () =>
                {
                    // 16방향 식 검증: i=0(오른쪽 0°), i=4(아래 -90°), i=8(왼쪽 180°/-180°), i=12(위 +90°)
                    if (ValkyrieGuidedMissile.ComputeDirectionIndexFromAngle(0f) != 0 ||
                        ValkyrieGuidedMissile.ComputeDirectionIndexFromAngle(-90f) != 4 ||
                        ValkyrieGuidedMissile.ComputeDirectionIndexFromAngle(180f) != 8 ||
                        ValkyrieGuidedMissile.ComputeDirectionIndexFromAngle(-180f) != 8 ||
                        ValkyrieGuidedMissile.ComputeDirectionIndexFromAngle(90f) != 12)
                    {
                        throw new InvalidOperationException("미사일 16방향 인덱스 계산식 오류");
                    }

                    // 레벨 1~7 배율 확인
                    float[] expectedMissileMults = { 1.5f, 1.7f, 1.9f, 2.1f, 2.3f, 2.5f, 2.7f };
                    for (int lv = 1; lv <= 7; lv++)
                    {
                        if (Mathf.Abs(missileEffect.EvaluateDamageMultiplier(lv) - expectedMissileMults[lv - 1]) > 0.001f)
                            throw new InvalidOperationException($"유도 미사일 Lv{lv} 배율 불일치");
                    }

                    // 적이 없을 때 미발사 & 타이머 상한(5초) 고정
                    missileEffect.ApplyEffect(pm, 1);
                    runtime.StepSimulation(6.0f, forceCombatForBombSpawn: false);
                    if (runtime.ActiveGuidedMissileCount != 0 || Mathf.Abs(runtime.MissileCooldownTimer - 5f) > 0.01f)
                    {
                        throw new InvalidOperationException(
                            $"적 없을 때 미사일 오발사 또는 타이머 미고정: count={runtime.ActiveGuidedMissileCount}, timer={runtime.MissileCooldownTimer:F2}");
                    }

                    // 적 2기 배치 (1기는 이동, 1기는 도중 사망 -> 재지정 검증)
                    EnemyBase enemyA = CreateTestEnemy("MissileTargetA", testOrigin + new Vector3(4f, 0f, 0f), 5000f, testScene, createdEnemyData, spawnedEnemies);
                    EnemyBase enemyB = CreateTestEnemy("MissileTargetB", testOrigin + new Vector3(5f, 2f, 0f), 5000f, testScene, createdEnemyData, spawnedEnemies);
                    Physics2D.SyncTransforms();

                    // 전투 진입 직후 4발 발사 (0.0, 0.1, 0.2, 0.3초)
                    runtime.StepSimulation(0.01f);
                    if (!runtime.IsMissilePodEmpty)
                        throw new InvalidOperationException("발사 직후 발사대가 빈 상자 상태로 전환되지 않음");
                    for (int i = 0; i < 4; i++) runtime.StepSimulation(0.1f);
                    if (runtime.ActiveGuidedMissileCount != 4)
                        throw new InvalidOperationException($"일제 발사 수 불일치: {runtime.ActiveGuidedMissileCount} != 4");

                    // 솟구침 단계: Transform 회전 0 유지 + 연기 생성
                    foreach (ValkyrieGuidedMissile m in runtime.ActiveGuidedMissiles)
                    {
                        if (m.transform.rotation != Quaternion.identity)
                            throw new InvalidOperationException("미사일 Transform이 회전했습니다.");
                        m.Step(0.15f);
                        if (m.transform.rotation != Quaternion.identity)
                            throw new InvalidOperationException("미사일 비행 중 Transform이 회전했습니다.");
                    }
                    if (runtime.MissileSmokeHost == null || runtime.MissileSmokeHost.ActiveCount <= 0)
                        throw new InvalidOperationException("미사일 연기 꼬리가 생성되지 않음");

                    // 적 A 이동 + 적 B 즉사시켜 재지정 유도
                    enemyB.TakeDamage(99999f, true);
                    float hpABefore = enemyA.CurrentHealth;
                    for (int step = 0; step < 80 && runtime.ActiveGuidedMissileCount > 0; step++)
                    {
                        enemyA.transform.position += new Vector3(0.02f, 0.015f, 0f);
                        Physics2D.SyncTransforms();
                        for (int mIdx = runtime.ActiveGuidedMissiles.Count - 1; mIdx >= 0; mIdx--)
                        {
                            runtime.ActiveGuidedMissiles[mIdx].Step(0.05f);
                        }
                        runtime.MissileSmokeHost?.Step(0.05f);
                    }

                    if (runtime.ActiveGuidedMissileCount != 0)
                        throw new InvalidOperationException($"미사일 미명중/미소멸 잔류: {runtime.ActiveGuidedMissileCount}");
                    float totalDealtToA = hpABefore - enemyA.CurrentHealth;
                    float expectedOneHit = baseShotDamage * 1.5f;
                    // 적 B가 죽었으므로 4발 모두 적 A로 재지정되어 명중해야 함 (4 * expectedOneHit)
                    if (totalDealtToA < expectedOneHit * 3.5f)
                        throw new InvalidOperationException($"이동 적/재지정 명중 피해 부족: dealt={totalDealtToA:F1}, expected~={expectedOneHit * 4f:F1}");

                    // 발사대 장전 전환 (다음 발사 1초 전 = 4.0초 시점)
                    runtime.StepSimulation(3.6f); // 누적 약 4.01초
                    if (runtime.IsMissilePodEmpty)
                        throw new InvalidOperationException("다음 발사 1초 전 장전 프레임 복귀 실패");

                    CleanupTestEnemies(spawnedEnemies);

                    // 4-2. 4발 최고 속도(8유닛/초) 비행 중 연기 256 버퍼 재사용(덮어쓰기) 없음 검증
                    EnemyBase farTarget = CreateTestEnemy("MissileFarSmokeTarget", testOrigin + new Vector3(15f, 0f, 0f), 99999f, testScene, createdEnemyData, spawnedEnemies);
                    Physics2D.SyncTransforms();
                    runtime.StepSimulation(1.1f); // 5초 도달 -> 4발 발사 시작
                    for (int i = 0; i < 4; i++) runtime.StepSimulation(0.1f);
                    if (runtime.ActiveGuidedMissileCount != 4)
                        throw new InvalidOperationException($"연기 검증용 4발 미발사: {runtime.ActiveGuidedMissileCount}");
                    runtime.MissileSmokeHost?.ClearAll();
                    // 가속(0.65s) + 최고 속도 유지(0.6s) = 1.25s 동안 4발 동시 비행
                    int maxObservedSmoke = 0;
                    for (int step = 0; step < 50; step++)
                    {
                        for (int mIdx = runtime.ActiveGuidedMissiles.Count - 1; mIdx >= 0; mIdx--)
                        {
                            runtime.ActiveGuidedMissiles[mIdx].Step(0.025f);
                        }
                        runtime.MissileSmokeHost?.Step(0.025f);
                        if (runtime.MissileSmokeHost != null && runtime.MissileSmokeHost.ActiveCount > maxObservedSmoke)
                            maxObservedSmoke = runtime.MissileSmokeHost.ActiveCount;
                    }
                    if (runtime.MissileSmokeHost == null || maxObservedSmoke <= 128 || runtime.MissileSmokeHost.OverwriteReuseCount != 0)
                    {
                        throw new InvalidOperationException(
                            $"최고 속도 4발 연기 버퍼 검증 실패: maxActive={maxObservedSmoke}, overwrite={runtime.MissileSmokeHost?.OverwriteReuseCount}");
                    }
                    runtime.DespawnAllGuidedMissilesWithoutExplosion();
                    CleanupTestEnemies(spawnedEnemies);

                    // 4-3. 발사/추적 시작 시점 모두 적 없음 -> 0.35s + 0.4s 후 제자리 폭발 vs 0.4s 이내 새 적 등장 시 정상 추적
                    GameObject noTargetObj = Object.Instantiate(missilePrefab, testOrigin, Quaternion.identity);
                    SceneManager.MoveGameObjectToScene(noTargetObj, testScene);
                    ValkyrieGuidedMissile noTargetMissile = noTargetObj.GetComponent<ValkyrieGuidedMissile>();
                    noTargetMissile.ConfigureAndLaunch(
                        null, missilePrefab.name, missileExpPrefab, runtime.MissileSmokeHost, null,
                        testOrigin, 90f, null, baseShotDamage * 1.5f, 0.6f, 4f, 0, 10,
                        _ => null, null);
                    for (int step = 0; step < 16 && !noTargetMissile.HasExploded; step++)
                    {
                        noTargetMissile.Step(0.05f); // 최대 0.80초 (0.35 + 0.40 = 0.75초에 폭발해야 함)
                    }
                    if (!noTargetMissile.HasExploded || noTargetMissile.Age > 1.0f)
                        throw new InvalidOperationException($"적 없는 미사일 0.4초 자폭 실패: exploded={noTargetMissile.HasExploded}, age={noTargetMissile.Age:F2}");
                    Object.DestroyImmediate(noTargetObj);

                    // 0.4초 경과 전 새 적 등장 시 정상 추적 및 명중
                    GameObject lateTargetObj = Object.Instantiate(missilePrefab, testOrigin, Quaternion.identity);
                    SceneManager.MoveGameObjectToScene(lateTargetObj, testScene);
                    ValkyrieGuidedMissile lateTargetMissile = lateTargetObj.GetComponent<ValkyrieGuidedMissile>();
                    EnemyBase spawnedLateEnemy = null;
                    lateTargetMissile.ConfigureAndLaunch(
                        null, missilePrefab.name, missileExpPrefab, runtime.MissileSmokeHost, null,
                        testOrigin, 90f, null, baseShotDamage * 1.5f, 0.6f, 4f, 0, 10,
                        _ => spawnedLateEnemy != null ? spawnedLateEnemy.transform : null, null);
                    // 0.55초 진행 (상승 0.35초 + 적 없음 0.20초 < 0.40초)
                    for (int step = 0; step < 11; step++) lateTargetMissile.Step(0.05f);
                    if (lateTargetMissile.HasExploded)
                        throw new InvalidOperationException("0.4초 전에 적 없는 미사일이 조기 폭발함");

                    spawnedLateEnemy = CreateTestEnemy("LateSpawnTarget", testOrigin + new Vector3(3.5f, 2f, 0f), 5000f, testScene, createdEnemyData, spawnedEnemies);
                    Physics2D.SyncTransforms();
                    float lateHpBefore = spawnedLateEnemy.CurrentHealth;
                    for (int step = 0; step < 60 && !lateTargetMissile.HasExploded; step++)
                    {
                        lateTargetMissile.Step(0.05f);
                    }
                    if (!lateTargetMissile.HasExploded || spawnedLateEnemy.CurrentHealth >= lateHpBefore - 0.1f)
                        throw new InvalidOperationException($"새 적 등장 후 추적 명중 실패: exploded={lateTargetMissile.HasExploded}, hp={spawnedLateEnemy.CurrentHealth}/{lateHpBefore}");
                    Object.DestroyImmediate(lateTargetObj);
                    CleanupTestEnemies(spawnedEnemies);

                    results.Add($"PASS 유도 미사일 16방향·레벨피해·추적·재지정·적없음·연기256: 16방향식, 4발/회전0/이동적+사망재지정({totalDealtToA:F1}), 최고속4발 연기 max={maxObservedSmoke}/재사용0, 무적 0.4s 자폭 및 중간 적 등장 추적 확인");
                });

                // 5. 정리 상황(방 이동·무기 교체·유물 해제·사망·Remove→Apply 재계산) 및 무유물 기준선 복귀 검증
                RunVerificationStep(results, "정리 상황·재계산·유물 해제 후 원상 복귀", () =>
                {
                    EnemyBase enemyC = CreateTestEnemy("MissileTargetC", testOrigin + new Vector3(8f, 0f, 0f), 5000f, testScene, createdEnemyData, spawnedEnemies);
                    Physics2D.SyncTransforms();

                    // 발사 직후 방 이동 정리 -> 폭발 없이 미사일·연기 회수, 적 피해 0
                    runtime.StepSimulation(5.0f);
                    for (int i = 0; i < 4; i++) runtime.StepSimulation(0.1f);
                    if (runtime.ActiveGuidedMissileCount != 4)
                        throw new InvalidOperationException("정리 테스트용 미사일 4발 미발사");
                    foreach (ValkyrieGuidedMissile m in runtime.ActiveGuidedMissiles) m.Step(0.1f);
                    float hpBeforeCleanup = enemyC.CurrentHealth;

                    runtime.HandleRoomTransitionCleanup();
                    if (runtime.ActiveGuidedMissileCount != 0 ||
                        (runtime.MissileSmokeHost != null && runtime.MissileSmokeHost.ActiveCount != 0) ||
                        Mathf.Abs(enemyC.CurrentHealth - hpBeforeCleanup) > 0.01f)
                    {
                        throw new InvalidOperationException("방 이동 정리 시 미사일/연기 무폭발 회수 실패");
                    }

                    // Remove→Apply 같은 프레임 재계산으로 타이머 초기화/공짜 발사 없음 확인
                    float timerBeforeRecalc = runtime.MissileCooldownTimer;
                    missileEffect.RemoveEffect(pm, 1);
                    missileEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    if (Mathf.Abs(runtime.MissileCooldownTimer - timerBeforeRecalc) > 0.01f || runtime.ActiveGuidedMissileCount != 0)
                        throw new InvalidOperationException("Remove→Apply 재계산 중 타이머 초기화 또는 공짜 발사 발생");

                    // 사망 정리 확인
                    runtime.StepSimulation(5.0f);
                    for (int i = 0; i < 4; i++) runtime.StepSimulation(0.1f);
                    runtime.HandlePlayerDied();
                    if (runtime.ActiveGuidedMissileCount != 0)
                        throw new InvalidOperationException("사망 정리 시 미사일 미회수");

                    // 무기 교체(비장착) 시 타이머 정지·보존 확인
                    float preservedTimer = runtime.MissileCooldownTimer;
                    combat.currentWeapon = null;
                    runtime.StepSimulation(2.0f);
                    if (Mathf.Abs(runtime.MissileCooldownTimer - preservedTimer) > 0.01f)
                        throw new InvalidOperationException("비장착 중 미사일 타이머가 진행됨");
                    combat.currentWeapon = drone;
                    runtime.StepSimulation(0f);

                    // 두 유물 모두 해제 후 기존과 완전 동일 복귀 확인
                    missileEffect.RemoveEffect(pm, 2);
                    rotaryEffect.RemoveEffect(pm, 7);
                    runtime.FlushPendingRemovals();
                    drone.StepRecoil(0.5f);
                    drone.ApplyDirectionIndex(2); // Right

                    string restoredBack = drone.BackRenderer.sprite != null ? drone.BackRenderer.sprite.name : "";
                    string restoredFront = drone.FrontRenderer.sprite != null ? drone.FrontRenderer.sprite.name : "";
                    if (restoredBack != baselineBackName || restoredFront != baselineFrontName ||
                        Vector3.Distance(drone.LeftMuzzle.localPosition, baselineLeftMuzzle) > 0.001f)
                    {
                        throw new InvalidOperationException(
                            $"유물 해제 후 원상 복귀 실패: back={restoredBack}({baselineBackName}), front={restoredFront}({baselineFrontName})");
                    }

                    ReturnAllActiveProjectiles(poolRoot, pool);
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                    List<CollisionObject> restoredProjs = GetActiveProjectiles(poolRoot);
                    if (restoredProjs.Count != 1 || restoredProjs[0].poolTag != "ValkyrieProj" ||
                        Mathf.Abs(restoredProjs[0].damage - baseShotDamage) > 0.05f)
                    {
                        throw new InvalidOperationException("유물 해제 후 기본 탄환/피해 복귀 실패");
                    }

                    CleanupTestEnemies(spawnedEnemies);
                    results.Add("PASS 정리 상황·재계산·유물 해제 후 원상 복귀: 방이동/사망/비장착/Remove→Apply 보존 및 무유물 기준선 완벽 복귀 확인");
                });

                // 6. 회전 총열 과열 시스템 전체 검증 + 과열 상태(게이지·막대·연기) 캡처
                RunVerificationStep(results, "회전 총열 과열 시스템·몸체단계·HUD·연기·캡처", () =>
                {
                    VerifyOverheatSystemAndCapture(
                        testScene, testOrigin, poolRoot, pool, pm, combat, drone, runtime,
                        baseShotDamage, rotaryEffect, missileEffect, burstEffect, plasmaEffect,
                        createdEnemyData, spawnedEnemies);
                    results.Add("PASS 회전 총열 과열 시스템·몸체단계·HUD·연기·캡처: 5s가열/1.5s냉각/1.8s과열(0발·무피해·재발사·점사취소), 1.0→1.3x 직격곱연산(미사일/레이저/폭탄 제외), 과열중 미사일·레이저·폭탄·보호막·추진기 정상, 교체시간흐름/재계산보존/해제·사망초기화/분신무열, 4장비×5방향×좌우 열단계+0.03여유, HUD/막대/연기 및 캡처 확인");
                });
            }
            finally
            {
                CleanupTestEnemies(spawnedEnemies);
                if (runtime != null) InvokeOptionalLifecycle(runtime, "OnDestroy");
                if (drone != null) InvokeOptionalLifecycle(drone, "OnDestroy");
                if (pm != null)
                {
                    // 편집 모드에서는 자동으로 불리지 않으므로 사망 이벤트 구독을 직접 해제합니다.
                    InvokeOptionalLifecycle(pm, "OnDisable");
                    InvokeOptionalLifecycle(pm, "OnDestroy");
                }
                foreach (EnemyData ed in createdEnemyData)
                {
                    if (ed != null) Object.DestroyImmediate(ed);
                }
                if (droneData != null) Object.DestroyImmediate(droneData);
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);
                if (previousActiveScene.IsValid()) SceneManager.SetActiveScene(previousActiveScene);
                EditorSceneManager.CloseScene(testScene, true);
            }
        }

        private static ValkyrieArmsSpriteSet ImportArmsSet(string equipTag, string boostTag, int columnsPerRow)
        {
            string prefix = $"{WeaponSpriteFolder}/Valkyrie_Arms_{equipTag}_{boostTag}";
            Sprite[] body = ImportSheet($"{prefix}_Body.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] glow = ImportSheet($"{prefix}_Glow.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] ghost = ImportSheet($"{prefix}_Ghost.png", new Vector2Int(96, 96), BodyPivot);

            int expectedBody = columnsPerRow * 10;
            if (body.Length != expectedBody || glow.Length != expectedBody || ghost.Length != 25)
            {
                throw new InvalidOperationException(
                    $"무장 시트 프레임 수 불일치 ({equipTag}_{boostTag}): body={body.Length}/{expectedBody}, glow={glow.Length}/{expectedBody}, ghost={ghost.Length}/25");
            }

            Sprite[] heat1 = null;
            Sprite[] heat2 = null;
            Sprite[] heat3 = null;
            if (equipTag == "Gat" || equipTag == "GatMis")
            {
                heat1 = ImportSheet($"{prefix}_Heat1.png", new Vector2Int(96, 96), BodyPivot);
                heat2 = ImportSheet($"{prefix}_Heat2.png", new Vector2Int(96, 96), BodyPivot);
                heat3 = ImportSheet($"{prefix}_Heat3.png", new Vector2Int(96, 96), BodyPivot);
                if (heat1.Length != expectedBody || heat2.Length != expectedBody || heat3.Length != expectedBody)
                {
                    throw new InvalidOperationException(
                        $"과열 무장 시트 프레임 수 불일치 ({equipTag}_{boostTag}): h1={heat1.Length}, h2={heat2.Length}, h3={heat3.Length} (expected {expectedBody})");
                }
            }

            return new ValkyrieArmsSpriteSet
            {
                columnsPerRow = columnsPerRow,
                bodySprites = body,
                glowSprites = glow,
                ghostSprites = ghost,
                heat1BodySprites = heat1,
                heat2BodySprites = heat2,
                heat3BodySprites = heat3
            };
        }

        private static void BindArmsSetsToValkyriePrefab(
            ValkyrieArmsSpriteSet gatBase,
            ValkyrieArmsSpriteSet gatBoost,
            ValkyrieArmsSpriteSet misBase,
            ValkyrieArmsSpriteSet misBoost,
            ValkyrieArmsSpriteSet gatMisBase,
            ValkyrieArmsSpriteSet gatMisBoost)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                ValkyrieWeapon weapon = contents.GetComponent<ValkyrieWeapon>();
                if (weapon == null) throw new InvalidOperationException("Valkyrie.prefab에서 ValkyrieWeapon 컴포넌트를 찾을 수 없습니다.");

                SerializedObject so = new SerializedObject(weapon);
                WriteArmsSetProperty(so.FindProperty("gatBaseArms"), gatBase);
                WriteArmsSetProperty(so.FindProperty("gatBoostArms"), gatBoost);
                WriteArmsSetProperty(so.FindProperty("misBaseArms"), misBase);
                WriteArmsSetProperty(so.FindProperty("misBoostArms"), misBoost);
                WriteArmsSetProperty(so.FindProperty("gatMisBaseArms"), gatMisBase);
                WriteArmsSetProperty(so.FindProperty("gatMisBoostArms"), gatMisBoost);
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, WeaponPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("Valkyrie.prefab 무장 세트 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void WriteArmsSetProperty(SerializedProperty prop, ValkyrieArmsSpriteSet set)
        {
            if (prop == null) throw new InvalidOperationException("ValkyrieWeapon 무장 세트 직렬화 프로퍼티를 찾을 수 없습니다.");
            prop.FindPropertyRelative("columnsPerRow").intValue = set.columnsPerRow;
            SetObjectArray(prop.FindPropertyRelative("bodySprites"), set.bodySprites);
            SetObjectArray(prop.FindPropertyRelative("glowSprites"), set.glowSprites);
            SetObjectArray(prop.FindPropertyRelative("ghostSprites"), set.ghostSprites);
            SetObjectArray(prop.FindPropertyRelative("heat1BodySprites"), set.heat1BodySprites);
            SetObjectArray(prop.FindPropertyRelative("heat2BodySprites"), set.heat2BodySprites);
            SetObjectArray(prop.FindPropertyRelative("heat3BodySprites"), set.heat3BodySprites);
        }

        private static void ConfigureValkyrieMuzzleFlickerFix(string prefabPath)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                SpriteMuzzleFlashEffect flash = contents.GetComponent<SpriteMuzzleFlashEffect>();
                if (flash == null) throw new InvalidOperationException($"SpriteMuzzleFlashEffect 누락: {prefabPath}");
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("lockPoseAndSortingOnPlay").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException($"프리팹 저장 실패: {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void ConfigureValkyrieProjectileFlickerFix(string prefabPath)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                Rigidbody2D body = contents.GetComponent<Rigidbody2D>();
                if (body == null) throw new InvalidOperationException($"Rigidbody2D 누락: {prefabPath}");
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                EnsureComponent<ValkyrieProjectileSortingOrder>(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException($"프리팹 저장 실패: {prefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static GameObject CreateOrUpdateHeatGaugeHudPrefab(
            Sprite[] levelFrames,
            Sprite[] coolFrames,
            Sprite[] flashFrames,
            Sprite[] smokeFrames)
        {
            return CreateOrUpdatePrefab(HeatGaugeHudPrefabPath, root =>
            {
                root.layer = 5;
                Canvas canvas = EnsureComponent<Canvas>(root);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = true;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 290;

                CanvasScaler scaler = EnsureComponent<CanvasScaler>(root);
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referencePixelsPerUnit = PixelsPerUnit;

                CanvasGroup canvasGroup = EnsureComponent<CanvasGroup>(root);
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;

                GraphicRaycaster strayRaycaster = root.GetComponent<GraphicRaycaster>();
                if (strayRaycaster != null) Object.DestroyImmediate(strayRaycaster);

                RectTransform panelRect = EnsureUIChild(root.transform, "HeatGaugePanel");
                panelRect.anchorMin = new Vector2(1f, 0f);
                panelRect.anchorMax = new Vector2(1f, 0f);
                panelRect.pivot = new Vector2(1f, 0f);
                panelRect.anchoredPosition = new Vector2(-16f, 176f);
                panelRect.sizeDelta = new Vector2(32f * 4f, 64f * 4f);

                Image gaugeImage = EnsureFullStretchUIImage(panelRect, "Gauge", levelFrames[0], true);
                Image flashImage = EnsureFullStretchUIImage(panelRect, "Flash", flashFrames[0], false);
                Image smokeImage = EnsureFullStretchUIImage(panelRect, "Smoke", smokeFrames[0], false);

                ValkyrieHeatGaugeHUD hud = EnsureComponent<ValkyrieHeatGaugeHUD>(root);
                SerializedObject so = new SerializedObject(hud);
                so.FindProperty("panelRoot").objectReferenceValue = panelRect;
                so.FindProperty("gaugeImage").objectReferenceValue = gaugeImage;
                so.FindProperty("flashImage").objectReferenceValue = flashImage;
                so.FindProperty("smokeImage").objectReferenceValue = smokeImage;
                SetObjectArray(so.FindProperty("levelFrames"), levelFrames);
                SetObjectArray(so.FindProperty("coolFrames"), coolFrames);
                SetObjectArray(so.FindProperty("flashFrames"), flashFrames);
                SetObjectArray(so.FindProperty("smokeFrames"), smokeFrames);
                so.FindProperty("pixelScale").floatValue = 4f;
                so.FindProperty("baseAnchoredPosition").vector2Value = new Vector2(-16f, 176f);
                so.FindProperty("flashFrameDuration").floatValue = 0.05f;
                so.FindProperty("flashTotalDuration").floatValue = 0.25f;
                so.FindProperty("smokeFrameDuration").floatValue = 0.07f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static GameObject CreateOrUpdateHeatBarPrefab(
            Material spriteMaterial,
            Sprite[] barFrames,
            Sprite[] flashFrames)
        {
            return CreateOrUpdatePrefab(HeatBarPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * 0.6f;

                Transform barTransform = EnsureChild(root.transform, "Bar");
                barTransform.localPosition = Vector3.zero;
                barTransform.localRotation = Quaternion.identity;
                barTransform.localScale = Vector3.one;
                SpriteRenderer barRenderer = EnsureComponent<SpriteRenderer>(barTransform.gameObject);
                barRenderer.sprite = barFrames[barFrames.Length - 1];
                barRenderer.sharedMaterial = spriteMaterial;
                barRenderer.color = Color.white;
                barRenderer.sortingOrder = 50;

                Transform flashTransform = EnsureChild(root.transform, "Flash");
                flashTransform.localPosition = Vector3.zero;
                flashTransform.localRotation = Quaternion.identity;
                flashTransform.localScale = Vector3.one;
                SpriteRenderer flashRenderer = EnsureComponent<SpriteRenderer>(flashTransform.gameObject);
                flashRenderer.sprite = flashFrames[0];
                flashRenderer.sharedMaterial = spriteMaterial;
                flashRenderer.color = Color.white;
                flashRenderer.sortingOrder = 51;
                flashRenderer.enabled = false;

                ValkyrieHeatBar bar = EnsureComponent<ValkyrieHeatBar>(root);
                SerializedObject so = new SerializedObject(bar);
                so.FindProperty("barRenderer").objectReferenceValue = barRenderer;
                so.FindProperty("flashRenderer").objectReferenceValue = flashRenderer;
                SetObjectArray(so.FindProperty("barFrames"), barFrames);
                SetObjectArray(so.FindProperty("flashFrames"), flashFrames);
                so.FindProperty("flashFrameDuration").floatValue = 0.05f;
                so.FindProperty("flashTotalDuration").floatValue = 0.25f;
                so.FindProperty("barScale").floatValue = 0.6f;
                so.FindProperty("baseHeightOffset").floatValue = 0.5f;
                so.FindProperty("chargeBarClearance").floatValue = 0.08f;
                so.FindProperty("sortingOrderOffset").intValue = 20;
                so.FindProperty("fallbackSortingOrder").intValue = 50;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static RectTransform EnsureUIChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            RectTransform rect = EnsureComponent<RectTransform>(go);
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image EnsureFullStretchUIImage(RectTransform parent, string name, Sprite initialSprite, bool enabled)
        {
            RectTransform rect = EnsureUIChild(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            EnsureComponent<CanvasRenderer>(rect.gameObject);
            Image img = EnsureComponent<Image>(rect.gameObject);
            img.sprite = initialSprite;
            img.color = Color.white;
            img.raycastTarget = false;
            img.preserveAspect = false;
            img.enabled = enabled;
            return img;
        }

        private static Transform EnsureChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static RelicData CreateOrUpdateRotaryBarrelRelic(
            Sprite icon,
            GameObject gatlingProjPrefab,
            GameObject gatlingMuzzlePrefab,
            Sprite[] casingFrames,
            Sprite[] heatSmokeFrames,
            GameObject heatGaugeHudPrefab,
            GameObject heatBarPrefab)
        {
            RelicData relic = LoadOrCreateRelic(RotaryBarrelRelicPath);
            relic.name = "DroneRotaryBarrel";
            relic.relicName = "DroneRotaryBarrel";
            relic.koreanName = "회전 총열";
            relic.englishName = "Rotary Barrel";
            relic.description_KR = "발키리의 두 총이 회전 총열로 바뀝니다. 계속 발사할수록 빨라져 최대 2.5배 속도로 발사합니다.\n계속 쏘면 총열이 달아올라 피해가 최대 30% 늘지만, 과열되면 잠시 쏠 수 없습니다.\n레벨이 오르면 피해가 증가합니다.";
            relic.description_EN = "Replaces Valkyrie's twin guns with rotary barrels. Continuous fire ramps up attack speed to 2.5x.\nSustained fire heats the barrels for up to 30% more damage, but overheating briefly halts firing.\nHigher levels increase damage.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.preserveCustomInfluenceZones = true;
            relic.influenceZones = new List<InfluenceZone>
            {
                new InfluenceZone { offset = new Vector2Int(1, 0), type = InfluenceType.LevelUp, levelAmount = 2 },
                new InfluenceZone { offset = new Vector2Int(0, 1), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(-1, 0), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(0, -1), type = InfluenceType.LevelDown, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(1, -1), type = InfluenceType.LevelDown, levelAmount = 1 }
            };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 두 총이 회전 총열로 바뀌어 연사가 가속됩니다. 계속 쏘면 총열이 달아올라 피해가 최대 30% 늘지만, 과열되면 잠시 쏠 수 없습니다.",
                    description_EN = "While riding Valkyrie, replaces both guns with rotary barrels that ramp up fire rate. Sustained fire heats the barrels for up to 30% more damage, but overheating briefly halts firing.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneRotaryBarrelRelicEffect
                        {
                            gatlingProjectilePrefab = gatlingProjPrefab,
                            gatlingMuzzlePrefab = gatlingMuzzlePrefab,
                            casingFrames = casingFrames,
                            damageMultiplierByLevel = new[] { 0.55f, 0.60f, 0.65f, 0.70f, 0.75f, 0.80f, 0.85f },
                            maxFireRateMultiplier = 2.5f,
                            spinUpDuration = 1.2f,
                            spinDownDuration = 0.6f,
                            heatUpDuration = 5f,
                            coolDownDuration = 1.5f,
                            overheatDuration = 1.8f,
                            maxHeatDamageMultiplier = 1.3f,
                            heatSmokeFrames = heatSmokeFrames,
                            heatGaugeHudPrefab = heatGaugeHudPrefab,
                            heatBarPrefab = heatBarPrefab
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData CreateOrUpdateGuidedMissileRelic(
            Sprite icon,
            GameObject missilePrefab,
            GameObject explosionPrefab,
            Sprite[] smokeFrames)
        {
            RelicData relic = LoadOrCreateRelic(GuidedMissileRelicPath);
            relic.name = "DroneGuidedMissile";
            relic.relicName = "DroneGuidedMissile";
            relic.koreanName = "유도 미사일";
            relic.englishName = "Guided Missile";
            relic.description_KR = "발키리가 전투 중 5초마다 유도 미사일 4발을 쏘아 올립니다. 미사일은 적을 추적해 폭발합니다.\n레벨이 오르면 피해가 증가합니다.";
            relic.description_EN = "While in combat, Valkyrie launches 4 guided missiles every 5 seconds that track enemies and explode.\nHigher levels increase damage.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.preserveCustomInfluenceZones = true;
            relic.influenceZones = new List<InfluenceZone>
            {
                new InfluenceZone { offset = new Vector2Int(0, -1), type = InfluenceType.LevelUp, levelAmount = 2 },
                new InfluenceZone { offset = new Vector2Int(-1, 0), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(1, 0), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(0, 1), type = InfluenceType.LevelDown, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(1, 1), type = InfluenceType.LevelDown, levelAmount = 1 }
            };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 전투 중 주기적으로 유도 미사일 4발을 발사합니다.",
                    description_EN = "While riding Valkyrie, periodically launches 4 homing missiles during combat.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneGuidedMissileRelicEffect
                        {
                            missilePrefab = missilePrefab,
                            explosionVfxPrefab = explosionPrefab,
                            smokeFrames = smokeFrames,
                            damageMultiplierByLevel = new[] { 1.5f, 1.7f, 1.9f, 2.1f, 2.3f, 2.5f, 2.7f },
                            salvoInterval = 5f,
                            missilesPerSalvo = 4,
                            shotInterval = 0.1f,
                            explosionRadius = 0.6f,
                            missileLifetime = 4f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static void VerifyOverheatSystemAndCapture(
            Scene testScene,
            Vector3 testOrigin,
            GameObject poolRoot,
            ObjectPoolManager pool,
            PlayerManager pm,
            PlayerCombat combat,
            ValkyrieWeapon drone,
            ValkyrieRelicRuntime runtime,
            float baseShotDamage,
            DroneRotaryBarrelRelicEffect rotaryEffect,
            DroneGuidedMissileRelicEffect missileEffect,
            DroneBurstFeederRelicEffect burstEffect,
            DronePlasmaMagazineRelicEffect plasmaEffect,
            List<EnemyData> createdEnemyData,
            List<GameObject> spawnedEnemies)
        {
            RelicData crystalRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieStage2Setup.FocusCrystalRelicPath);
            RelicData bombRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieStage2Setup.BombBayRelicPath);
            RelicData shieldRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieStage2Setup.ShieldCoreRelicPath);
            RelicData thrusterRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieStage2Setup.ThrusterRelicPath);

            DroneFocusCrystalRelicEffect crystalEffect = crystalRelic != null ? crystalRelic.effectModules[0].effects[0] as DroneFocusCrystalRelicEffect : null;
            DroneBombBayRelicEffect bombEffect = bombRelic != null ? bombRelic.effectModules[0].effects[0] as DroneBombBayRelicEffect : null;
            DroneShieldCoreRelicEffect shieldEffect = shieldRelic != null ? shieldRelic.effectModules[0].effects[0] as DroneShieldCoreRelicEffect : null;
            DroneThrusterRelicEffect thrusterEffect = thrusterRelic != null ? thrusterRelic.effectModules[0].effects[0] as DroneThrusterRelicEffect : null;

            // A. 회전 총열이 없을 때: 열 0, 과열 없음, HUD/막대 숨김
            runtime.ResetRotaryHeatState(true);
            if (runtime.RotaryHeat > 0.0001f || runtime.IsRotaryOverheated ||
                (runtime.HeatGaugeHudInstance != null && runtime.HeatGaugeHudInstance.IsVisible) ||
                (runtime.HeatBarInstance != null && runtime.HeatBarInstance.IsVisible))
            {
                throw new InvalidOperationException("회전 총열 미장착 시 과열 상태 또는 HUD가 남아있음");
            }

            // B. 히스테리시스(0.03 여유) 경계 검증
            int st = 0;
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.19f); if (st != 0) throw new InvalidOperationException($"0.19->stage {st}");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.20f); if (st != 1) throw new InvalidOperationException($"0.20->stage {st}");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.18f); if (st != 1) throw new InvalidOperationException($"0.18->stage {st} (히스테리시스 유지 실패)");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.16f); if (st != 0) throw new InvalidOperationException($"0.16->stage {st}");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.50f); if (st != 2) throw new InvalidOperationException($"0.50->stage {st}");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.48f); if (st != 2) throw new InvalidOperationException($"0.48->stage {st} (히스테리시스 유지 실패)");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.46f); if (st != 1) throw new InvalidOperationException($"0.46->stage {st}");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.80f); if (st != 3) throw new InvalidOperationException($"0.80->stage {st}");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.78f); if (st != 3) throw new InvalidOperationException($"0.78->stage {st} (히스테리시스 유지 실패)");
            st = ValkyrieRelicRuntime.EvaluateRotaryHeatStage(st, 0.76f); if (st != 2) throw new InvalidOperationException($"0.76->stage {st}");

            // C. 회전 총열 장착 -> HUD 즉시 표시, 머리 위 막대는 숨김
            rotaryEffect.ApplyEffect(pm, 1); // 0.55x
            runtime.StepSimulation(0f);
            if (runtime.HeatGaugeHudInstance == null || !runtime.HeatGaugeHudInstance.IsVisible)
                throw new InvalidOperationException("회전 총열 장착 시 화면 게이지 HUD 미표시");
            if (runtime.HeatBarInstance != null && runtime.HeatBarInstance.IsVisible)
                throw new InvalidOperationException("비과열 상태에서 머리 위 막대가 표시됨");

            // D. 열 증가(5초) 및 냉각(1.5초) - 공속·급탄기와 무관하게 시간 기준
            pm.currentPlayerData.rangedSpeed = 2.5f;
            burstEffect.ApplyEffect(pm, 1); // 2점사
            for (int i = 0; i < 25; i++) // 2.5초 지속 발사
            {
                ReturnAllActiveProjectiles(poolRoot, pool);
                ResetWeaponCooldown(drone);
                drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                drone.StepRotaryBarrel(0.1f);
                runtime.StepSimulation(0.1f);
            }
            if (Mathf.Abs(runtime.RotaryHeat - 0.5f) > 0.04f || runtime.IsRotaryOverheated)
                throw new InvalidOperationException($"2.5초 발사 후 열 불일치: heat={runtime.RotaryHeat:F3}, overheated={runtime.IsRotaryOverheated}");

            // D-2. 열 0.5 시 피해 배율(1.15x) 곱연산 검증 (점사 후속탄 + 플라즈마 포함)
            plasmaEffect.ApplyEffect(pm, 1); // 1.15x
            ReturnAllActiveProjectiles(poolRoot, pool);
            ResetWeaponCooldown(drone);
            float expectedHeatMult = Mathf.Lerp(1f, 1.3f, runtime.RotaryHeat);
            drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
            StepBurstToCompletion(drone, 15, 0.02f);
            List<CollisionObject> heatedShots = GetActiveProjectiles(poolRoot);
            float expectedHeatedDmg = baseShotDamage * 0.55f * 0.60f * 1.15f * expectedHeatMult;
            if (heatedShots.Count != 2 ||
                Mathf.Abs(heatedShots[0].damage - expectedHeatedDmg) > 0.1f ||
                Mathf.Abs(heatedShots[1].damage - expectedHeatedDmg) > 0.1f)
            {
                throw new InvalidOperationException(
                    $"열 비례 직격 피해(점사+플라즈마) 불일치: count={heatedShots.Count}, dmg0={heatedShots[0].damage:F3}, dmg1={(heatedShots.Count > 1 ? heatedShots[1].damage : 0f):F3}, expected={expectedHeatedDmg:F3}");
            }
            plasmaEffect.RemoveEffect(pm, 1);
            runtime.FlushPendingRemovals();
            ReturnAllActiveProjectiles(poolRoot, pool);

            // D-3. 발사 중단 후 냉각 (holdWindow 초과 후 0.30초씩 냉각 -> 0.30 / 1.5 = 0.20 감소)
            runtime.StepSimulation(0.30f); // holdWindow(0.25s) 초과하여 냉각 시작 (0.50 -> 0.30)
            float heatAfterHold = runtime.RotaryHeat;
            runtime.StepSimulation(0.30f); // 0.30 / 1.5 = 0.20 추가 감소 (0.30 -> 0.10)
            if (Mathf.Abs((heatAfterHold - runtime.RotaryHeat) - 0.2f) > 0.03f)
                throw new InvalidOperationException($"냉각 속도 불일치: before={heatAfterHold:F3}, after={runtime.RotaryHeat:F3}");
            runtime.StepSimulation(0.30f);
            if (runtime.RotaryHeat > 0.001f)
                throw new InvalidOperationException($"완전 냉각 실패: heat={runtime.RotaryHeat:F3}");

            // E. 열 0.8 이상 떨림 + 5초 과열 진입 + 점사 취소 + 무피해/무밀어내기 + 과열 중 0발 + 끝난 뒤 재발사
            pm.currentPlayerData.rangedSpeed = 1f;
            EnemyBase nearEnemy = CreateTestEnemy("OverheatNoDmgEnemy", testOrigin + new Vector3(0.6f, 0f, 0f), 5000f, testScene, createdEnemyData, spawnedEnemies);
            Vector3 nearEnemyStartPos = nearEnemy.transform.position;
            Physics2D.SyncTransforms();

            bool sawShakeAtHighHeat = false;
            for (int i = 0; i < 49; i++) // 4.9초
            {
                ReturnAllActiveProjectiles(poolRoot, pool);
                ResetWeaponCooldown(drone);
                drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                drone.StepRotaryBarrel(0.1f);
                runtime.StepSimulation(0.1f);
                if (runtime.RotaryHeat >= 0.8f && runtime.HeatGaugeHudInstance != null)
                {
                    runtime.HeatGaugeHudInstance.TickVisuals(0.05f);
                    if (Mathf.Abs(runtime.HeatGaugeHudInstance.PanelRoot.anchoredPosition.x - runtime.HeatGaugeHudInstance.BaseAnchoredPosition.x) >= 3.5f)
                    {
                        sawShakeAtHighHeat = true;
                    }
                }
            }
            if (!sawShakeAtHighHeat)
                throw new InvalidOperationException("열 0.8 이상에서 게이지 떨림(±4 UI px) 미발생");
            if (runtime.IsRotaryOverheated)
                throw new InvalidOperationException("4.9초 시점에 조기 과열됨");

            // 5.0초 도달 직전 점사 예약 상태에서 과열 진입
            ReturnAllActiveProjectiles(poolRoot, pool);
            ResetWeaponCooldown(drone);
            drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f)); // pendingBurstShots = 1
            if (drone.PendingBurstShots <= 0)
                throw new InvalidOperationException("점사 취소 검증용 대기 탄 미생성");
            float enemyHpBeforeOverheat = nearEnemy.CurrentHealth;
            runtime.StepSimulation(0.15f); // 5.0초 돌파 -> 과열 시작!

            if (!runtime.IsRotaryOverheated)
                throw new InvalidOperationException("5.0초 지속 발사 후 과열 미진입");
            if (drone.PendingBurstShots != 0)
                throw new InvalidOperationException($"과열 시 남은 점사 미취소: {drone.PendingBurstShots}");
            if (Mathf.Abs(nearEnemy.CurrentHealth - enemyHpBeforeOverheat) > 0.01f ||
                Vector3.Distance(nearEnemy.transform.position, nearEnemyStartPos) > 0.01f)
            {
                throw new InvalidOperationException("과열 발생 시 인접 적에게 피해 또는 밀어내기가 발생함");
            }
            if (runtime.HeatBarInstance == null || !runtime.HeatBarInstance.IsVisible)
                throw new InvalidOperationException("과열 중 머리 위 막대 미표시");
            if (runtime.HeatGaugeHudInstance == null || !runtime.HeatGaugeHudInstance.IsOverheated || !runtime.HeatGaugeHudInstance.IsFlashing)
                throw new InvalidOperationException("과열 시작 시 게이지 과열/점멸 상태 미전환");

            // 과열 중 총 발사 0발 검증
            ReturnAllActiveProjectiles(poolRoot, pool);
            ResetWeaponCooldown(drone);
            if (drone.CanAttack())
                throw new InvalidOperationException("과열 중 CanAttack()이 true를 반환함");
            drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
            if (GetActiveProjectiles(poolRoot).Count != 0)
                throw new InvalidOperationException("과열 중 탄이 발사됨");

            // 과열 중 게이지·막대·연기가 함께 보이는 캡처 (레이저/보호막 가림 없이 선명하게)
            Slider chargeSlider = pm.GetComponentInChildren<Slider>(true);
            bool prevSliderActive = chargeSlider != null && chargeSlider.gameObject.activeSelf;
            if (chargeSlider != null) chargeSlider.gameObject.SetActive(false);
            runtime.StepSimulation(0.15f);
            runtime.HeatSmokeHost?.Step(0.15f);
            runtime.StepSimulation(0.15f);
            runtime.HeatSmokeHost?.Step(0.15f);
            runtime.HeatGaugeHudInstance?.TickVisuals(0.14f);
            runtime.HeatBarInstance?.TickVisuals(0.14f);
            runtime.HeatBarInstance?.UpdateTransformAndSorting();
            CaptureOverheatComposite(testScene, pm.transform.position, runtime);
            if (chargeSlider != null) chargeSlider.gameObject.SetActive(prevSliderActive);

            // F. 과열 중 다른 유물(미사일·레이저·폭탄·보호막·추진기) 정상 작동 및 피해 배율 미적용 확인
            missileEffect.ApplyEffect(pm, 1);
            crystalEffect?.ApplyEffect(pm, 1);
            bombEffect?.ApplyEffect(pm, 1);
            shieldEffect?.ApplyEffect(pm, 1);
            thrusterEffect?.ApplyEffect(pm, 1);
            runtime.StepSimulation(0f);

            int laserCountBefore = runtime.LaserFireCount;
            drone.SetAttackHeld(true); // 과열 중 공격 입력 누름 -> 레이저 발사돼야 함
            if (crystalEffect != null && runtime.LaserFireCount <= laserCountBefore)
                throw new InvalidOperationException("과열 중 공격 입력 시 집속 수정 레이저가 막힘");
            // 미사일·폭탄 타이머를 발사 직전까지 진행하지 않고도 과열 중 정상 스텝되는지 확인
            float missileTimerBefore = runtime.MissileCooldownTimer;
            float bombTimerBefore = runtime.BombSpawnTimer;
            float shieldRegenBefore = runtime.ShieldRegenRemaining;
            runtime.StepSimulation(0.2f, forceCombatForBombSpawn: true);
            if (runtime.MissileCooldownTimer <= missileTimerBefore ||
                (bombEffect != null && runtime.BombSpawnTimer <= bombTimerBefore && runtime.ActiveBombBotCount == 0) ||
                (shieldEffect != null && runtime.ShieldRegenRemaining >= shieldRegenBefore && !runtime.IsShieldUp))
            {
                throw new InvalidOperationException("과열 중 미사일/폭탄/보호막 타이머가 정지함");
            }

            // G. 연기 개수·월드 고정·회전0·상승 확인
            runtime.HeatSmokeHost?.ResetStats();
            Vector3 playerPosBeforeMove = pm.transform.position;
            runtime.StepSimulation(0.15f); // 연기 추가 생성
            if (runtime.HeatSmokeHost == null || runtime.HeatSmokeHost.ActiveCount <= 0)
                throw new InvalidOperationException("과열 중 총구 연기가 생성되지 않음");

            // 플레이어를 이동해도 기존 연기가 드론을 따라오지 않고 회전 0인지 확인
            Transform firstActiveSmoke = null;
            for (int c = 0; c < runtime.HeatSmokeHost.transform.childCount; c++)
            {
                Transform child = runtime.HeatSmokeHost.transform.GetChild(c);
                if (child.gameObject.activeSelf)
                {
                    firstActiveSmoke = child;
                    break;
                }
            }
            Vector3 smokePosBefore = firstActiveSmoke != null ? firstActiveSmoke.position : Vector3.zero;
            pm.transform.position = playerPosBeforeMove + new Vector3(2f, 0f, 0f);
            runtime.HeatSmokeHost.Step(0.1f);
            if (firstActiveSmoke != null)
            {
                if (Mathf.Abs(firstActiveSmoke.position.x - smokePosBefore.x) > 0.01f ||
                    firstActiveSmoke.position.y <= smokePosBefore.y + 0.01f ||
                    firstActiveSmoke.rotation != Quaternion.identity)
                {
                    throw new InvalidOperationException("과열 연기가 월드 고정/상승/무회전 규칙을 위반함");
                }
            }
            pm.transform.position = playerPosBeforeMove;

            // H. 무기 교체 중에도 과열 시간은 흐르고 공짜 해제 안 됨 + Remove→Apply 재계산 보존
            float remBeforeRecalc = runtime.RotaryOverheatRemaining;
            rotaryEffect.RemoveEffect(pm, 1);
            rotaryEffect.ApplyEffect(pm, 2);
            runtime.FlushPendingRemovals();
            if (!runtime.IsRotaryOverheated || Mathf.Abs(runtime.RotaryOverheatRemaining - remBeforeRecalc) > 0.01f)
                throw new InvalidOperationException("Remove→Apply 재계산으로 과열이 초기화됨");

            float remBeforeSwap = runtime.RotaryOverheatRemaining;
            combat.currentWeapon = null;
            runtime.StepSimulation(0.5f); // 다른 무기를 든 동안 0.5초 경과
            if (runtime.HeatGaugeHudInstance != null && runtime.HeatGaugeHudInstance.IsVisible)
                throw new InvalidOperationException("다른 무기 장착 중 과열 게이지 HUD가 숨겨지지 않음");
            if (!runtime.IsRotaryOverheated || Mathf.Abs((remBeforeSwap - runtime.RotaryOverheatRemaining) - 0.5f) > 0.03f)
                throw new InvalidOperationException($"무기 교체 중 과열 시간 흐름 오류: before={remBeforeSwap:F3}, after={runtime.RotaryOverheatRemaining:F3}");
            combat.currentWeapon = drone;
            runtime.StepSimulation(0f);

            // I. 분신 무기는 열이 없고 과열에 막히지 않음
            GameObject cloneObj = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath), pm.transform);
            ValkyrieWeapon cloneDrone = cloneObj.GetComponent<ValkyrieWeapon>();
            cloneDrone.IsCloneWeapon = true;
            cloneDrone.BindCloneMuzzleOwner(drone);
            InvokeOptionalLifecycle(cloneDrone, "Awake");
            cloneDrone.Initialize(drone.weaponData);
            ResetWeaponCooldown(cloneDrone);
            if (!cloneDrone.CanAttack())
                throw new InvalidOperationException("본체 과열 중 분신 무기가 발사 불가로 막힘");
            ReturnAllActiveProjectiles(poolRoot, pool);
            cloneDrone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
            List<CollisionObject> cloneShots = GetActiveProjectiles(poolRoot);
            float expectedCloneDmg = baseShotDamage * 0.60f * 0.60f; // Lv2 rotary(0.60) * Lv1 burst(0.60), NO heat mult!
            if (cloneShots.Count != 1 || Mathf.Abs(cloneShots[0].damage - expectedCloneDmg) > 0.1f)
                throw new InvalidOperationException($"분신 무기 피해에 열 배율이 섞였거나 발사 실패: count={cloneShots.Count}, dmg={(cloneShots.Count > 0 ? cloneShots[0].damage : 0f):F3} != {expectedCloneDmg:F3}");
            ReturnAllActiveProjectiles(poolRoot, pool);
            Object.DestroyImmediate(cloneObj);

            // J. 남은 과열 시간 종료 -> 자동 재발사 가능 + 머리 위 막대 숨김
            float remaining = runtime.RotaryOverheatRemaining;
            runtime.StepSimulation(remaining + 0.05f);
            if (runtime.IsRotaryOverheated || runtime.RotaryHeat > 0.001f)
                throw new InvalidOperationException($"과열 종료 실패: overheated={runtime.IsRotaryOverheated}, heat={runtime.RotaryHeat:F3}");
            if (runtime.HeatBarInstance != null && runtime.HeatBarInstance.IsVisible)
                throw new InvalidOperationException("과열 종료 후 머리 위 막대가 숨겨지지 않음");
            ResetWeaponCooldown(drone);
            if (!drone.CanAttack())
                throw new InvalidOperationException("과열 종료 직후 재발사 불가");
            drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
            if (GetActiveProjectiles(poolRoot).Count != 1)
                throw new InvalidOperationException("과열 종료 직후 발사 실패");
            ReturnAllActiveProjectiles(poolRoot, pool);
            drone.SetAttackHeld(false);

            // K. 4종 장비(Gat/GatMis × Base/Boost) × 5방향 × 좌우(8 dirIdx) × 열 단계(0/1/2/3) 몸체 선택 검증 (Glow·Ghost 불변)
            var heatCombos = new (bool mis, bool boost, string prefix)[]
            {
                (false, false, "Valkyrie_Arms_Gat_Base_"),
                (false, true, "Valkyrie_Arms_Gat_Boost_"),
                (true, false, "Valkyrie_Arms_GatMis_Base_"),
                (true, true, "Valkyrie_Arms_GatMis_Boost_")
            };
            string[] stageSuffixes = { "Body", "Heat1", "Heat2", "Heat3" };
            drone.SetShieldGlowActive(true);
            foreach (var c in heatCombos)
            {
                drone.SetThrusterVisualActive(c.boost);
                drone.SetArmsVisualState(true, c.mis, false);
                for (int dirIdx = 0; dirIdx < 8; dirIdx++)
                {
                    for (int stage = 0; stage <= 3; stage++)
                    {
                        drone.SetRotaryHeatStage(stage);
                        drone.ApplyDirectionIndex(dirIdx);
                        string backName = drone.BackRenderer.sprite != null ? drone.BackRenderer.sprite.name : "";
                        string frontName = drone.FrontRenderer.sprite != null ? drone.FrontRenderer.sprite.name : "";
                        string glowBackName = drone.ShieldGlowBackRenderer.sprite != null ? drone.ShieldGlowBackRenderer.sprite.name : "";
                        string expectedBodyPrefix = c.prefix + stageSuffixes[stage];
                        if (!backName.StartsWith(expectedBodyPrefix) || !frontName.StartsWith(expectedBodyPrefix) ||
                            !glowBackName.StartsWith(c.prefix + "Glow"))
                        {
                            throw new InvalidOperationException(
                                $"열 단계 몸체 선택 불일치 ({c.prefix}, dir={dirIdx}, stage={stage}): back={backName}, front={frontName}, glow={glowBackName}");
                        }
                    }
                }
            }
            drone.SetRotaryHeatStage(0);
            drone.SetShieldGlowActive(false);
            drone.SetThrusterVisualActive(false);

            // L. 사망·유물 실제 해제 시 초기화 및 연기 정리 검증
            // 다시 열 올린 후 사망 -> 0 초기화
            for (int i = 0; i < 10; i++)
            {
                ReturnAllActiveProjectiles(poolRoot, pool);
                ResetWeaponCooldown(drone);
                drone.Attack(Vector2.right, testOrigin + new Vector3(10f, 0f, 0f));
                runtime.StepSimulation(0.1f);
            }
            if (runtime.RotaryHeat <= 0.1f) throw new InvalidOperationException($"사망 테스트용 열 상승 실패: heat={runtime.RotaryHeat:F3}");
            runtime.HandlePlayerDied();
            if (runtime.RotaryHeat > 0.001f || runtime.IsRotaryOverheated ||
                (runtime.HeatSmokeHost != null && runtime.HeatSmokeHost.ActiveCount != 0))
            {
                throw new InvalidOperationException("사망 시 열/연기 초기화 실패");
            }

            // 유물 모두 해제
            burstEffect.RemoveEffect(pm, 1);
            missileEffect.RemoveEffect(pm, 1);
            crystalEffect?.RemoveEffect(pm, 1);
            bombEffect?.RemoveEffect(pm, 1);
            shieldEffect?.RemoveEffect(pm, 1);
            thrusterEffect?.RemoveEffect(pm, 1);
            rotaryEffect.RemoveEffect(pm, 2);
            runtime.FlushPendingRemovals();
            if (runtime.RotaryHeat > 0.001f || runtime.IsRotaryOverheated ||
                (runtime.HeatGaugeHudInstance != null && runtime.HeatGaugeHudInstance.IsVisible) ||
                (runtime.HeatBarInstance != null && runtime.HeatBarInstance.IsVisible))
            {
                throw new InvalidOperationException("회전 총열 해제 후 과열 상태 또는 HUD 미정리");
            }
            ReturnAllActiveProjectiles(poolRoot, pool);
            CleanupTestEnemies(spawnedEnemies);
        }

        private static void CaptureOverheatComposite(Scene scene, Vector3 focusPos, ValkyrieRelicRuntime runtime)
        {
            Directory.CreateDirectory(HeatOutputDir);
            GameObject lightObj = new GameObject("OverheatCaptureLight");
            SceneManager.MoveGameObjectToScene(lightObj, scene);
            Light2D light = lightObj.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            GameObject camObj = new GameObject("OverheatCaptureCam");
            SceneManager.MoveGameObjectToScene(camObj, scene);
            camObj.transform.position = new Vector3(focusPos.x, focusPos.y + 0.1f, -10f);
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.8f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.12f, 0.16f, 1f);
            cam.cullingMask = ~0;

            Canvas hudCanvas = runtime.HeatGaugeHudInstance != null ? runtime.HeatGaugeHudInstance.GetComponent<Canvas>() : null;
            RenderMode prevMode = RenderMode.ScreenSpaceOverlay;
            Camera prevCam = null;
            float prevPlaneDist = 100f;
            if (hudCanvas != null)
            {
                prevMode = hudCanvas.renderMode;
                prevCam = hudCanvas.worldCamera;
                prevPlaneDist = hudCanvas.planeDistance;
                hudCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                hudCanvas.worldCamera = cam;
                hudCanvas.planeDistance = 5f;
            }

            RenderTexture rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            Texture2D tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
            try
            {
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                tex.Apply();
                File.WriteAllBytes(HeatOutputDir + "/overheat_hud_bar_smoke.png", tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = null;
                if (hudCanvas != null)
                {
                    hudCanvas.renderMode = prevMode;
                    hudCanvas.worldCamera = prevCam;
                    hudCanvas.planeDistance = prevPlaneDist;
                }
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camObj);
                Object.DestroyImmediate(lightObj);
            }
        }

        private sealed class DummyArmsVerifyEnemy : EnemyBase
        {
        }

        internal static EnemyBase CreateTestEnemy(
            string name,
            Vector3 position,
            float maxHp,
            Scene targetScene,
            List<EnemyData> dataTracker,
            List<GameObject> objTracker)
        {
            GameObject go = new GameObject(name) { tag = "Enemy" };
            SceneManager.MoveGameObjectToScene(go, targetScene);
            go.transform.position = position;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            if (enemyLayer >= 0) go.layer = enemyLayer;

            CircleCollider2D col = go.AddComponent<CircleCollider2D>();
            col.radius = 0.25f;

            EnemyData data = ScriptableObject.CreateInstance<EnemyData>();
            data.enemyName = name;
            data.maxHealth = maxHp;
            data.moveSpeed = 0f;
            dataTracker.Add(data);

            DummyArmsVerifyEnemy enemy = go.AddComponent<DummyArmsVerifyEnemy>();
            enemy.enemyData = data;
            InvokeOptionalLifecycle(enemy, "Awake");
            enemy.Initialize(data);

            objTracker.Add(go);
            return enemy;
        }

        internal static void CleanupTestEnemies(List<GameObject> spawnedEnemies)
        {
            for (int i = spawnedEnemies.Count - 1; i >= 0; i--)
            {
                if (spawnedEnemies[i] != null) Object.DestroyImmediate(spawnedEnemies[i]);
            }
            spawnedEnemies.Clear();
        }

        internal static void ResetWeaponCooldown(WeaponBase weapon)
        {
            typeof(WeaponBase).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(weapon, -999f);
        }

        private static void StepBurstToCompletion(ValkyrieWeapon drone, int maxSteps, float dt)
        {
            for (int i = 0; i < maxSteps && drone.PendingBurstShots > 0; i++)
            {
                drone.StepBurst(dt);
            }
        }

        internal static List<CollisionObject> GetActiveProjectiles(GameObject poolRoot)
        {
            return poolRoot.GetComponentsInChildren<CollisionObject>(false).ToList();
        }

        internal static void ReturnAllActiveProjectiles(GameObject poolRoot, ObjectPoolManager pool)
        {
            foreach (CollisionObject col in poolRoot.GetComponentsInChildren<CollisionObject>(false))
            {
                if (!string.IsNullOrEmpty(col.poolTag))
                    pool.ReturnToPool(col.poolTag, col.gameObject);
                else
                    col.gameObject.SetActive(false);
            }
        }

        internal static void InvokeOptionalLifecycle(Component comp, string methodName)
        {
            if (comp == null) return;
            MethodInfo method = comp.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            method?.Invoke(comp, null);
        }

        internal static void RunVerificationStep(List<string> results, string title, Action action)
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                results.Add($"FAIL {title}: {error.Message}");
                Debug.LogException(error);
            }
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

        internal static Sprite[] ImportSheet(string path, Vector2Int cellSize, Vector2 pivot)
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

        internal static AnimationClip CreateOrUpdateClip(
            string name,
            Sprite[] frames,
            float[] durations,
            bool loop,
            string endEventMethod)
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
            return clip;
        }

        internal static AnimatorController CreateTimedAnimation(
            string name,
            Sprite[] frames,
            float[] durations,
            bool loop,
            string endEventMethod,
            out AnimationClip createdClip)
        {
            createdClip = CreateOrUpdateClip(name, frames, durations, loop, endEventMethod);
            string basePath = $"{AnimationFolder}/{name}";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(basePath + ".controller");
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(basePath + ".controller");
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == name)
                ?? stateMachine.states.Select(entry => entry.state).FirstOrDefault()
                ?? stateMachine.AddState(name);
            state.motion = createdClip;
            state.speed = 1f;
            stateMachine.defaultState = state;

            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        internal static AnimatorController CreateTwoStateController(
            string name,
            string stateAName,
            AnimationClip clipA,
            string stateBName,
            AnimationClip clipB)
        {
            string path = $"{AnimationFolder}/{name}.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState stateA = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == stateAName)
                ?? stateMachine.AddState(stateAName);
            stateA.motion = clipA;
            stateA.speed = 1f;

            AnimatorState stateB = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == stateBName)
                ?? stateMachine.AddState(stateBName);
            stateB.motion = clipB;
            stateB.speed = 1f;

            stateMachine.defaultState = stateA;

            EditorUtility.SetDirty(stateA);
            EditorUtility.SetDirty(stateB);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        internal static GameObject CreateOrUpdatePrefab(string path, Action<GameObject> configure)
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

        internal static void SetObjectArray<T>(SerializedProperty prop, T[] items) where T : Object
        {
            if (prop == null) return;
            prop.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < prop.arraySize; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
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

        internal static void AssertSheet(string pngPath, int expectedCount, Vector2 expectedPivot)
        {
            AssertImporterSettings(pngPath);
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().ToArray();
            if (sprites.Length != expectedCount)
                throw new InvalidOperationException($"프레임 수 불일치: {pngPath} ({sprites.Length} != {expectedCount})");
            foreach (Sprite sp in sprites)
            {
                Vector2 normPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                if (Mathf.Abs(normPivot.x - expectedPivot.x) > 0.002f || Mathf.Abs(normPivot.y - expectedPivot.y) > 0.002f)
                    throw new InvalidOperationException($"피벗 불일치: {sp.name} ({normPivot.x:F4}, {normPivot.y:F4}) != ({expectedPivot.x:F4}, {expectedPivot.y:F4})");
            }
        }

        internal static T EnsureComponent<T>(GameObject target) where T : Component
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

        internal static void AssertNoMissingObjectReferences(Object asset)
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

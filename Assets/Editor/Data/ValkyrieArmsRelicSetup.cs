using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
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
        private const string WeaponPrefabPath = ValkyrieWeaponSetup.WeaponPrefabPath;

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 GatlingMuzzlePivot = new Vector2(0f, 0.5f);
        private static readonly Vector2 GatlingHitPivot = new Vector2(11f / 14f, 0.5f);

        private static readonly float[] GatlingBulletDurations = { 0.04f, 0.04f };
        private static readonly float[] GatlingMuzzlePairDurations = { 0.035f, 0.035f };
        private static readonly float[] GatlingHitDurations = { 0.04f, 0.04f, 0.04f, 0.04f };
        private static readonly float[] MissileExplosionDurations = { 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f };

        [MenuItem("Tools/Nytherion/Valkyrie/무장 유물 2종 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무장 유물 2종 에셋은 편집 모드에서 생성해 주세요.");
            }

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
            Debug.Log("[ValkyrieArmsRelicSetup] " + summary);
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

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

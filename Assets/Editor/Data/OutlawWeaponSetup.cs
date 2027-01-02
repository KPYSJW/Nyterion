using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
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
    public static class OutlawWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset";
        public const string ElementVisualDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/OutlawElementVisuals.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Outlaw.prefab";
        public const string ProjectilePrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/OutlawProj.prefab";
        public const string MuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/OutlawMuzzle_Common.prefab";
        public const string HitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/OutlawHit_Common.prefab";
        public const string ReloadBarPrefabPath = "Assets/Prefabs/UI/HUD/OutlawReloadBar.prefab";
        public const string AmmoHudPrefabPath = "Assets/Prefabs/UI/HUD/OutlawAmmoHUD.prefab";

        private const string VfxPrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Outlaw";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Outlaw";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Outlaw";
        private const string HudSpriteFolder = "Assets/Nytherion/Art/UI/HUD/Outlaw";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Outlaw";
        private const string DefaultFireSoundPath = "Assets/Nytherion/Audio/Weapons/Ember_Fire.wav";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string RarePoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/Rare_Weapon.asset";

        private const float PixelsPerUnit = 32f;
        private const float WorldScale = 0.6f;
        private const float HitEffectScale = 0.75f;

        private static readonly Vector2Int BulletCellSize = new Vector2Int(64, 24);
        private static readonly Vector2Int MuzzleCellSize = new Vector2Int(56, 48);
        private static readonly Vector2Int HitCellSize = new Vector2Int(48, 48);

        private static readonly Vector2 BulletPivot = new Vector2(50f / 64f, 11.5f / 24f);
        private static readonly Vector2 MuzzlePivot = new Vector2(4f / 56f, 23.5f / 48f);
        private static readonly Vector2 HitPivot = new Vector2(20f / 48f, 23.5f / 48f);

        private static readonly float[] ReloadFrameWeights =
        {
            0.05f, 0.05f, 0.07f, 0.08f, 0.08f, 0.08f,
            0.09f, 0.06f, 0.07f,
            0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f,
            0.06f, 0.08f
        };

        private static readonly float[] BulletFrameDurations = { 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f, 0.05f };
        private static readonly float[] MuzzleFrameDurations = { 0.03f, 0.04f, 0.04f, 0.05f, 0.06f, 0.07f };
        private static readonly float[] HitFrameDurations = { 0.03f, 0.04f, 0.05f, 0.05f, 0.06f, 0.07f };
        private static readonly float[] CompleteBarDurations = { 0.04f, 0.05f, 0.05f, 0.06f };
        private static readonly float[] AmmoSpendDurations = { 0.04f, 0.05f, 0.05f, 0.06f };
        private static readonly float[] AmmoLoadDurations = { 0.04f, 0.04f, 0.05f, 0.05f };

        private static readonly (Rarity rarity, string suffix, Vector3 firePointOffset)[] TierSpecs =
        {
            (Rarity.Common, "Common", new Vector3(0.25f, 0.125f, 0f)),
            (Rarity.Uncommon, "Uncommon", new Vector3(0.40625f, 0.125f, 0f)),
            (Rarity.Rare, "Rare", new Vector3(0.53125f, 0.125f, 0f)),
            (Rarity.Epic, "Epic", new Vector3(0.53125f, 0.140625f, 0f)),
            (Rarity.Legendary, "Legendary", new Vector3(0.53125f, 0.078125f, 0f))
        };

        private static readonly (EquipmentTrait trait, string suffix)[] ElementSpecs =
        {
            (EquipmentTrait.Fire, "Fire"),
            (EquipmentTrait.Ice, "Ice"),
            (EquipmentTrait.Lightning, "Lightning"),
            (EquipmentTrait.Poison, "Poison"),
            (EquipmentTrait.Curse, "Curse"),
            (EquipmentTrait.Holy, "Holy"),
            (EquipmentTrait.Demonic, "Demonic")
        };

        [MenuItem("Tools/Nytherion/Outlaw/무법자 등급별 투사체·발사·피격 이펙트 갱신")]
        public static void UpdateTierEffects()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무법자(Outlaw) 이펙트는 편집 모드에서 갱신해 주세요.");
            }

            EnsureFolder(AnimationFolder);

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            OutlawWeaponData data = AssetDatabase.LoadAssetAtPath<OutlawWeaponData>(DataPath);
            if (spriteMaterial == null || data == null)
            {
                throw new InvalidOperationException("Sprites-Default 또는 Outlaw.asset을 찾을 수 없습니다.");
            }

            ApplyTierEffects(data, spriteMaterial);

            string summary = "PASS 무법자(Outlaw) 등급별 투사체·발사·피격 이펙트 갱신 완료\n" +
                $"Data={DataPath} (ID={data.ID})\n" +
                $"RarityProjectileAnimators={(data.rarityProjectileAnimators != null ? data.rarityProjectileAnimators.Length : 0)}\n" +
                $"FireEffect={(data.fireEffectPrefab != null ? data.fireEffectPrefab.name : "null")}, " +
                $"HitEffect={(data.hitEffectPrefab != null ? data.hitEffectPrefab.name : "null")}\n";
            Debug.Log("[OutlawWeaponSetup] " + summary, data);
        }

        private static string GetMuzzlePrefabPath(string suffix) => $"{VfxPrefabFolder}/OutlawMuzzle_{suffix}.prefab";
        private static string GetHitPrefabPath(string suffix) => $"{VfxPrefabFolder}/OutlawHit_{suffix}.prefab";

        [MenuItem("Tools/Nytherion/Outlaw/무법자 속성탄 이펙트·HUD 생성 및 갱신")]
        public static void UpdateElementEffects()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무법자(Outlaw) 속성탄 이펙트는 편집 모드에서 갱신해 주세요.");
            }

            EnsureFolder(AnimationFolder);
            EnsureFolder(VfxPrefabFolder);

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            OutlawWeaponData data = AssetDatabase.LoadAssetAtPath<OutlawWeaponData>(DataPath);
            if (spriteMaterial == null || data == null)
            {
                throw new InvalidOperationException("Sprites-Default 또는 Outlaw.asset을 찾을 수 없습니다.");
            }

            ApplyElementEffects(data, spriteMaterial);

            int elementCount = data.elementVisuals != null && data.elementVisuals.elements != null
                ? data.elementVisuals.elements.Length
                : 0;
            string summary = "PASS 무법자(Outlaw) 속성탄 이펙트·HUD 생성 및 연결 완료\n" +
                $"Data={DataPath} (ID={data.ID})\n" +
                $"ElementVisualData={ElementVisualDataPath}\n" +
                $"Elements={elementCount}, TiersPerElement={TierSpecs.Length}\n";
            Debug.Log("[OutlawWeaponSetup] " + summary, data);
        }

        private static void ApplyElementEffects(OutlawWeaponData data, Material spriteMaterial)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Vector2 centerPivot = new Vector2(0.5f, 0.5f);
            Vector2Int ammoFullCell = new Vector2Int(16, 6);
            Vector2Int ammoEffectCell = new Vector2Int(32, 10);
            Vector2Int ammoShineCell = new Vector2Int(16, 6);

            // 1. 7속성 x 7시트(49장) 임포터 일괄 설정
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int e = 0; e < ElementSpecs.Length; e++)
                {
                    string elem = ElementSpecs[e].suffix;
                    ConfigureSheetImporter($"{VfxSpriteFolder}/OutlawBullet_Element_{elem}.png", BulletCellSize, BulletPivot);
                    ConfigureSheetImporter($"{VfxSpriteFolder}/OutlawMuzzle_Element_{elem}.png", MuzzleCellSize, MuzzlePivot);
                    ConfigureSheetImporter($"{VfxSpriteFolder}/OutlawHit_Element_{elem}.png", HitCellSize, HitPivot);
                    ConfigureSheetImporter($"{HudSpriteFolder}/Ammo_Full_Element_{elem}.png", ammoFullCell, centerPivot);
                    ConfigureSheetImporter($"{HudSpriteFolder}/Ammo_Spend_Element_{elem}.png", ammoEffectCell, centerPivot);
                    ConfigureSheetImporter($"{HudSpriteFolder}/Ammo_Load_Element_{elem}.png", ammoEffectCell, centerPivot);
                    ConfigureSheetImporter($"{HudSpriteFolder}/Ammo_Shine_Element_{elem}.png", ammoShineCell, centerPivot);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            // 2. 임포트된 스프라이트 로드 및 행 분할 검증
            int elementCount = ElementSpecs.Length;
            int tierCount = TierSpecs.Length;
            Sprite[][][] bulletRowFrames = new Sprite[elementCount][][];
            Sprite[][][] muzzleRowFrames = new Sprite[elementCount][][];
            Sprite[][][] hitRowFrames = new Sprite[elementCount][][];
            Sprite[][] ammoFullRows = new Sprite[elementCount][];
            Sprite[][][] ammoSpendRows = new Sprite[elementCount][][];
            Sprite[][][] ammoLoadRows = new Sprite[elementCount][][];
            Sprite[][] ammoShineSheets = new Sprite[elementCount][];

            for (int e = 0; e < elementCount; e++)
            {
                string elem = ElementSpecs[e].suffix;
                Sprite[] bulletSheet = LoadOrderedSheetSprites($"{VfxSpriteFolder}/OutlawBullet_Element_{elem}.png");
                Sprite[] muzzleSheet = LoadOrderedSheetSprites($"{VfxSpriteFolder}/OutlawMuzzle_Element_{elem}.png");
                Sprite[] hitSheet = LoadOrderedSheetSprites($"{VfxSpriteFolder}/OutlawHit_Element_{elem}.png");
                Sprite[] fullSheet = LoadOrderedSheetSprites($"{HudSpriteFolder}/Ammo_Full_Element_{elem}.png");
                Sprite[] spendSheet = LoadOrderedSheetSprites($"{HudSpriteFolder}/Ammo_Spend_Element_{elem}.png");
                Sprite[] loadSheet = LoadOrderedSheetSprites($"{HudSpriteFolder}/Ammo_Load_Element_{elem}.png");
                Sprite[] shineSheet = LoadOrderedSheetSprites($"{HudSpriteFolder}/Ammo_Shine_Element_{elem}.png");

                if (bulletSheet.Length != 8 * tierCount || muzzleSheet.Length != 6 * tierCount || hitSheet.Length != 6 * tierCount ||
                    fullSheet.Length != tierCount || spendSheet.Length != 4 * tierCount || loadSheet.Length != 4 * tierCount ||
                    shineSheet.Length != 8)
                {
                    throw new InvalidOperationException(
                        $"무법자 {elem} 속성 시트 프레임 수 불일치 " +
                        $"(bullet={bulletSheet.Length}, muzzle={muzzleSheet.Length}, hit={hitSheet.Length}, " +
                        $"full={fullSheet.Length}, spend={spendSheet.Length}, load={loadSheet.Length}, shine={shineSheet.Length})");
                }

                bulletRowFrames[e] = new Sprite[tierCount][];
                muzzleRowFrames[e] = new Sprite[tierCount][];
                hitRowFrames[e] = new Sprite[tierCount][];
                ammoFullRows[e] = fullSheet;
                ammoSpendRows[e] = new Sprite[tierCount][];
                ammoLoadRows[e] = new Sprite[tierCount][];
                ammoShineSheets[e] = shineSheet;

                for (int t = 0; t < tierCount; t++)
                {
                    bulletRowFrames[e][t] = SliceRow(bulletSheet, t, 8);
                    muzzleRowFrames[e][t] = SliceRow(muzzleSheet, t, 6);
                    hitRowFrames[e][t] = SliceRow(hitSheet, t, 6);
                    ammoSpendRows[e][t] = SliceRow(spendSheet, t, 4);
                    ammoLoadRows[e][t] = SliceRow(loadSheet, t, 4);
                }
            }

            // 3. 애니메이션 클립 & 컨트롤러 일괄 생성/갱신
            AnimatorController[,] bulletControllers = new AnimatorController[elementCount, tierCount];
            AnimatorController[,] muzzleControllers = new AnimatorController[elementCount, tierCount];
            AnimationClip[,] muzzleClips = new AnimationClip[elementCount, tierCount];
            AnimatorController[,] hitControllers = new AnimatorController[elementCount, tierCount];

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int e = 0; e < elementCount; e++)
                {
                    string elem = ElementSpecs[e].suffix;
                    for (int t = 0; t < tierCount; t++)
                    {
                        string suffix = $"{elem}_{TierSpecs[t].suffix}";
                        bulletControllers[e, t] = CreateTimedAnimation(
                            $"OutlawBullet_{suffix}", bulletRowFrames[e][t], BulletFrameDurations, true, null, out _, false);
                        muzzleControllers[e, t] = CreateTimedAnimation(
                            $"OutlawMuzzle_{suffix}", muzzleRowFrames[e][t], MuzzleFrameDurations, false,
                            nameof(SpriteMuzzleFlashEffect.AnimationFinished), out muzzleClips[e, t], false);
                        hitControllers[e, t] = CreateTimedAnimation(
                            $"OutlawHit_{suffix}", hitRowFrames[e][t], HitFrameDurations, false,
                            nameof(PooledVFXAnimationEvent.AnimationFinished), out _, false);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            AssetDatabase.SaveAssets();

            // 4. 발사·피격 프리팹 생성/갱신 (PrefabUtility.SaveAsPrefabAsset은 StartAssetEditing 밖에서 실행)
            GameObject[,] muzzlePrefabs = new GameObject[elementCount, tierCount];
            GameObject[,] hitPrefabs = new GameObject[elementCount, tierCount];

            for (int e = 0; e < elementCount; e++)
            {
                string elem = ElementSpecs[e].suffix;
                for (int t = 0; t < tierCount; t++)
                {
                    string suffix = $"{elem}_{TierSpecs[t].suffix}";
                    string hitTag = $"OutlawHit_{suffix}";
                    Sprite hitFirst = hitRowFrames[e][t][0];
                    AnimatorController hitCtrl = hitControllers[e, t];
                    hitPrefabs[e, t] = CreateOrUpdatePrefab(GetHitPrefabPath(suffix), root =>
                        ConfigureHitEffectPrefab(root, hitFirst, spriteMaterial, hitCtrl, hitTag));

                    Sprite muzzleFirst = muzzleRowFrames[e][t][0];
                    AnimatorController muzzleCtrl = muzzleControllers[e, t];
                    AnimationClip muzzleClip = muzzleClips[e, t];
                    muzzlePrefabs[e, t] = CreateOrUpdatePrefab(GetMuzzlePrefabPath(suffix), root =>
                        ConfigureMuzzleEffectPrefab(root, muzzleFirst, spriteMaterial, muzzleCtrl, muzzleClip));
                }
            }

            // 5. OutlawElementVisualData 생성/갱신 및 Outlaw.asset 연결
            OutlawElementVisualData visualData = LoadOrCreateElementVisualData();
            OutlawElementEntry[] entries = new OutlawElementEntry[elementCount];
            for (int e = 0; e < elementCount; e++)
            {
                OutlawElementTierVisual[] tiers = new OutlawElementTierVisual[tierCount];
                for (int t = 0; t < tierCount; t++)
                {
                    Rarity rarity = TierSpecs[t].rarity;
                    tiers[t] = new OutlawElementTierVisual
                    {
                        rarity = rarity,
                        projectileAnimator = bulletControllers[e, t],
                        fireEffectPrefab = muzzlePrefabs[e, t],
                        hitEffectPrefab = hitPrefabs[e, t],
                        ammoFullSprite = ammoFullRows[e][t],
                        ammoSpendFrames = ammoSpendRows[e][t],
                        ammoLoadFrames = ammoLoadRows[e][t],
                        ammoShineFrames = rarity == Rarity.Legendary ? ammoShineSheets[e] : Array.Empty<Sprite>()
                    };
                }

                entries[e] = new OutlawElementEntry
                {
                    trait = ElementSpecs[e].trait,
                    tiers = tiers
                };
            }

            visualData.elements = entries;
            EditorUtility.SetDirty(visualData);

            data.elementVisuals = visualData;
            EditorUtility.SetDirty(data);

            AssetDatabase.SaveAssets();
        }

        private static OutlawElementVisualData LoadOrCreateElementVisualData()
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(ElementVisualDataPath);
            if (existing != null && !(existing is OutlawElementVisualData))
            {
                throw new InvalidOperationException($"기존 속성탄 데이터 타입 불일치: {ElementVisualDataPath}");
            }

            OutlawElementVisualData visualData = existing as OutlawElementVisualData;
            if (visualData != null)
            {
                return visualData;
            }

            visualData = ScriptableObject.CreateInstance<OutlawElementVisualData>();
            EnsureFolder(Path.GetDirectoryName(ElementVisualDataPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(visualData, ElementVisualDataPath);
            return visualData;
        }

        private static Sprite[] SliceRow(Sprite[] sheet, int rowIndex, int framesPerRow)
        {
            Sprite[] result = new Sprite[framesPerRow];
            Array.Copy(sheet, rowIndex * framesPerRow, result, 0, framesPerRow);
            return result;
        }

        private static void ConfigureHitEffectPrefab(
            GameObject root,
            Sprite firstFrame,
            Material spriteMaterial,
            AnimatorController hitController,
            string hitTag)
        {
            root.transform.localScale = Vector3.one * HitEffectScale;
            SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
            renderer.sprite = firstFrame;
            renderer.sharedMaterial = spriteMaterial;
            renderer.color = Color.white;
            renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

            Animator animator = EnsureComponent<Animator>(root);
            animator.runtimeAnimatorController = hitController;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;

            PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
            SerializedObject so = new SerializedObject(pooled);
            so.FindProperty("poolTag").stringValue = hitTag;
            so.FindProperty("animationStates").arraySize = 0;
            so.FindProperty("useUprightTravelDirection").boolValue = false;
            so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureMuzzleEffectPrefab(
            GameObject root,
            Sprite firstFrame,
            Material spriteMaterial,
            AnimatorController muzzleController,
            AnimationClip muzzleClip)
        {
            // inheritMuzzleTransform=false로 두고 자체 스케일 0.6만 적용해 이중 스케일을 방지합니다.
            root.transform.localScale = Vector3.one * WorldScale;
            SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
            renderer.sprite = firstFrame;
            renderer.sharedMaterial = spriteMaterial;
            renderer.color = Color.white;
            renderer.flipX = false;
            renderer.flipY = false;
            renderer.enabled = true;

            Animator animator = EnsureComponent<Animator>(root);
            animator.runtimeAnimatorController = muzzleController;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = false;

            SpriteMuzzleFlashEffect flash = EnsureComponent<SpriteMuzzleFlashEffect>(root);
            SerializedObject so = new SerializedObject(flash);
            so.FindProperty("animationClip").objectReferenceValue = muzzleClip;
            so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
            so.FindProperty("inheritMuzzleTransform").boolValue = false;
            so.FindProperty("usePrefabPositionOffset").boolValue = false;
            so.FindProperty("preserveVerticalOrientation").boolValue = true;
            so.FindProperty("sortingOrderOffset").intValue = 2;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ApplyTierEffects(OutlawWeaponData data, Material spriteMaterial)
        {
            RuntimeAnimatorController[] bulletControllers = new RuntimeAnimatorController[TierSpecs.Length];
            GameObject[] muzzlePrefabs = new GameObject[TierSpecs.Length];
            GameObject[] hitPrefabs = new GameObject[TierSpecs.Length];
            Sprite commonBulletFirstFrame = null;

            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                string bulletPng = $"{VfxSpriteFolder}/OutlawBullet_{spec.suffix}.png";
                string muzzlePng = $"{VfxSpriteFolder}/OutlawMuzzle_{spec.suffix}.png";
                string hitPng = $"{VfxSpriteFolder}/OutlawHit_{spec.suffix}.png";

                Sprite[] bulletFrames = ImportSheet(bulletPng, BulletCellSize, BulletPivot);
                Sprite[] muzzleFrames = ImportSheet(muzzlePng, MuzzleCellSize, MuzzlePivot);
                Sprite[] hitFrames = ImportSheet(hitPng, HitCellSize, HitPivot);

                if (bulletFrames.Length != 8 || muzzleFrames.Length != 6 || hitFrames.Length != 6)
                {
                    throw new InvalidOperationException(
                        $"무법자 {spec.suffix} VFX 프레임 수 불일치 (bullet={bulletFrames.Length}, muzzle={muzzleFrames.Length}, hit={hitFrames.Length})");
                }

                if (i == 0)
                {
                    commonBulletFirstFrame = bulletFrames[0];
                }

                AnimatorController bulletController = CreateTimedAnimation(
                    $"OutlawBullet_{spec.suffix}", bulletFrames, BulletFrameDurations, true, null, out _);
                AnimatorController muzzleController = CreateTimedAnimation(
                    $"OutlawMuzzle_{spec.suffix}", muzzleFrames, MuzzleFrameDurations, false, nameof(SpriteMuzzleFlashEffect.AnimationFinished), out AnimationClip muzzleClip);
                AnimatorController hitController = CreateTimedAnimation(
                    $"OutlawHit_{spec.suffix}", hitFrames, HitFrameDurations, false, nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

                bulletControllers[i] = bulletController;

                string hitTag = $"OutlawHit_{spec.suffix}";
                hitPrefabs[i] = CreateOrUpdatePrefab(GetHitPrefabPath(spec.suffix), root =>
                    ConfigureHitEffectPrefab(root, hitFrames[0], spriteMaterial, hitController, hitTag));

                muzzlePrefabs[i] = CreateOrUpdatePrefab(GetMuzzlePrefabPath(spec.suffix), root =>
                    ConfigureMuzzleEffectPrefab(root, muzzleFrames[0], spriteMaterial, muzzleController, muzzleClip));
            }

            GameObject projectilePrefab = CreateOrUpdatePrefab(ProjectilePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * WorldScale;
                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = commonBulletFirstFrame;
                renderer.sharedMaterial = spriteMaterial;
                renderer.color = Color.white;
                SerializedObject rendererSo = new SerializedObject(renderer);
                rendererSo.FindProperty("m_Sprite").objectReferenceValue = commonBulletFirstFrame;
                rendererSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(renderer);

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = bulletControllers[0];
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                EnsureComponent<ProjectileRarityVisual>(root);

                Rigidbody2D body = EnsureComponent<Rigidbody2D>(root);
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                // 64x24 시트 피벗(50/64, 11.5/24) 기준 탄두 오프셋 +4/32 = 0.125, 0.6배 뒤 반지름 0.09 -> 로컬 반지름 0.15
                CircleCollider2D collider = EnsureComponent<CircleCollider2D>(root);
                collider.isTrigger = true;
                collider.offset = new Vector2(4f / PixelsPerUnit, 0f);
                collider.radius = 0.09f / WorldScale;

                CollisionObject collision = EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = hitPrefabs[0];
                collision.poolTag = "OutlawProj";
                collision.alignHitEffectToIncomingDirection = true;

                AutoReturnToPool lifetime = EnsureComponent<AutoReturnToPool>(root);
                SerializedObject so = new SerializedObject(lifetime);
                so.FindProperty("poolTag").stringValue = "OutlawProj";
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            Sprite[] legendaryAmmoShineFrames = ImportSheet(
                $"{HudSpriteFolder}/Ammo_Shine_Legendary.png",
                new Vector2Int(16, 6),
                new Vector2(0.5f, 0.5f));
            if (legendaryAmmoShineFrames.Length != 8)
            {
                throw new InvalidOperationException(
                    $"무법자 전설 탄약 반짝임 프레임 수 불일치 (expected=8, actual={legendaryAmmoShineFrames.Length})");
            }

            OutlawTierConfig[] updatedTierConfigs = new OutlawTierConfig[TierSpecs.Length];
            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                Sprite tierAmmoFull = ImportSingle($"{HudSpriteFolder}/Ammo_Full_{spec.suffix}.png", new Vector2(0.5f, 0.5f));
                Sprite tierAmmoEmpty = ImportSingle($"{HudSpriteFolder}/Ammo_Empty_{spec.suffix}.png", new Vector2(0.5f, 0.5f));
                Sprite[] tierAmmoSpend = ImportSheet($"{HudSpriteFolder}/Ammo_Spend_{spec.suffix}.png", new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));
                Sprite[] tierAmmoLoad = ImportSheet($"{HudSpriteFolder}/Ammo_Load_{spec.suffix}.png", new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));

                if (tierAmmoFull == null || tierAmmoEmpty == null || tierAmmoSpend.Length != 4 || tierAmmoLoad.Length != 4)
                {
                    throw new InvalidOperationException(
                        $"무법자 {spec.suffix} 등급 탄약 HUD 스프라이트 검증 실패 (full={tierAmmoFull != null}, empty={tierAmmoEmpty != null}, spend={tierAmmoSpend.Length}, load={tierAmmoLoad.Length})");
                }

                OutlawTierConfig config = data.TryGetTierConfig(spec.rarity, out OutlawTierConfig existing)
                    ? existing
                    : new OutlawTierConfig { rarity = spec.rarity, firePointOffset = spec.firePointOffset };
                config.rarity = spec.rarity;
                config.fireEffectPrefab = muzzlePrefabs[i];
                config.hitEffectPrefab = hitPrefabs[i];
                config.ammoFullSprite = tierAmmoFull;
                config.ammoEmptySprite = tierAmmoEmpty;
                config.ammoSpendFrames = tierAmmoSpend;
                config.ammoLoadFrames = tierAmmoLoad;
                config.ammoShineFrames = spec.rarity == Rarity.Legendary ? legendaryAmmoShineFrames : Array.Empty<Sprite>();
                updatedTierConfigs[i] = config;
            }

            data.tierConfigs = updatedTierConfigs;
            data.rarityProjectileAnimators = bulletControllers;
            data.projectilePrefab = projectilePrefab;
            data.fireEffectPrefab = muzzlePrefabs[0];
            data.hitEffectPrefab = hitPrefabs[0];

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        [MenuItem("Tools/Nytherion/Outlaw/무법자 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무법자(Outlaw) 에셋은 편집 모드에서 생성해 주세요.");
            }

            EnsureFolder(AnimationFolder);

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO rarePool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RarePoolPath);
            if (spriteMaterial == null || database == null || rarePool == null)
            {
                throw new InvalidOperationException("Sprites-Default, ItemDatabaseSO 또는 Rare_Weapon 뽑기 풀을 찾을 수 없습니다.");
            }

            string[] originalDatabaseLines = File.ReadAllLines(DatabasePath);
            string[] originalPoolLines = File.ReadAllLines(RarePoolPath);

            // 1. 등급별 무기 스프라이트·아이콘·장전 18프레임 임포트
            WeaponTierVisual[] tierVisuals = new WeaponTierVisual[TierSpecs.Length];
            OutlawTierConfig[] tierConfigs = new OutlawTierConfig[TierSpecs.Length];

            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                Sprite weaponSprite = ImportSingle($"{WeaponSpriteFolder}/Outlaw_{spec.suffix}.png", new Vector2(0.5f, 0.5f));
                Sprite iconSprite = ImportSingle($"{WeaponIconFolder}/Outlaw_{spec.suffix}_Icon.png", new Vector2(0.5f, 0.5f));
                Sprite[] reloadFrames = ImportSheet(
                    $"{WeaponSpriteFolder}/Outlaw_{spec.suffix}_Reload.png",
                    new Vector2Int(64, 64),
                    new Vector2(0.5f, 0.5f));

                if (weaponSprite == null || iconSprite == null || reloadFrames.Length != 18)
                {
                    throw new InvalidOperationException(
                        $"무법자 {spec.suffix} 등급 이미지 검증 실패 (weapon={weaponSprite != null}, icon={iconSprite != null}, reload={reloadFrames.Length})");
                }

                tierVisuals[i] = new WeaponTierVisual
                {
                    rarity = spec.rarity,
                    weaponSprite = weaponSprite,
                    icon = iconSprite
                };

                tierConfigs[i] = new OutlawTierConfig
                {
                    rarity = spec.rarity,
                    reloadFrames = reloadFrames,
                    firePointOffset = spec.firePointOffset
                };
            }

            // 2. 장전 바 & 탄약 HUD 스프라이트 임포트
            Sprite trackSprite = ImportSingle($"{HudSpriteFolder}/ReloadBar_Track.png", new Vector2(0.5f, 0.5f));
            Sprite markerSprite = ImportSingle($"{HudSpriteFolder}/ReloadBar_Marker.png", new Vector2(0.5f, 0.5f));
            Sprite[] completeFrames = ImportSheet($"{HudSpriteFolder}/ReloadBar_Complete.png", new Vector2Int(48, 17), new Vector2(0.5f, 0.5f));
            Sprite capTopSprite = ImportSingle($"{HudSpriteFolder}/Ammo_CapTop.png", new Vector2(0.5f, 0.5f));
            Sprite capBottomSprite = ImportSingle($"{HudSpriteFolder}/Ammo_CapBottom.png", new Vector2(0.5f, 0.5f));
            Sprite ammoFullSprite = ImportSingle($"{HudSpriteFolder}/Ammo_Full.png", new Vector2(0.5f, 0.5f));
            Sprite ammoEmptySprite = ImportSingle($"{HudSpriteFolder}/Ammo_Empty.png", new Vector2(0.5f, 0.5f));
            Sprite[] spendFrames = ImportSheet($"{HudSpriteFolder}/Ammo_Spend.png", new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));
            Sprite[] loadFrames = ImportSheet($"{HudSpriteFolder}/Ammo_Load.png", new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));

            if (trackSprite == null || markerSprite == null || completeFrames.Length != 4 ||
                capTopSprite == null || capBottomSprite == null || ammoFullSprite == null || ammoEmptySprite == null ||
                spendFrames.Length != 4 || loadFrames.Length != 4)
            {
                throw new InvalidOperationException("무법자 장전 바 또는 탄약 HUD 스프라이트 임포트 실패");
            }

            // 3. UI 프리팹 생성/갱신
            GameObject reloadBarPrefab = CreateOrUpdatePrefab(ReloadBarPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * WorldScale;

                Transform trackTransform = EnsureChild(root.transform, "Track");
                trackTransform.localPosition = Vector3.zero;
                trackTransform.localRotation = Quaternion.identity;
                trackTransform.localScale = Vector3.one;
                SpriteRenderer trackRenderer = EnsureComponent<SpriteRenderer>(trackTransform.gameObject);
                trackRenderer.sprite = trackSprite;
                trackRenderer.sharedMaterial = spriteMaterial;
                trackRenderer.sortingOrder = 50;

                Transform markerTransform = EnsureChild(root.transform, "Marker");
                markerTransform.localPosition = new Vector3(-15.5f / PixelsPerUnit, 0f, 0f);
                markerTransform.localRotation = Quaternion.identity;
                markerTransform.localScale = Vector3.one;
                SpriteRenderer markerRenderer = EnsureComponent<SpriteRenderer>(markerTransform.gameObject);
                markerRenderer.sprite = markerSprite;
                markerRenderer.sharedMaterial = spriteMaterial;
                markerRenderer.sortingOrder = 51;

                Transform completeTransform = EnsureChild(root.transform, "Complete");
                completeTransform.localPosition = Vector3.zero;
                completeTransform.localRotation = Quaternion.identity;
                completeTransform.localScale = Vector3.one;
                SpriteRenderer completeRenderer = EnsureComponent<SpriteRenderer>(completeTransform.gameObject);
                completeRenderer.sprite = completeFrames[0];
                completeRenderer.sharedMaterial = spriteMaterial;
                completeRenderer.sortingOrder = 52;
                completeRenderer.enabled = false;

                OutlawReloadBar bar = EnsureComponent<OutlawReloadBar>(root);
                SerializedObject so = new SerializedObject(bar);
                so.FindProperty("trackRenderer").objectReferenceValue = trackRenderer;
                so.FindProperty("markerRenderer").objectReferenceValue = markerRenderer;
                so.FindProperty("completeRenderer").objectReferenceValue = completeRenderer;
                SetObjectArray(so.FindProperty("completeFrames"), completeFrames);
                SetFloatArray(so.FindProperty("completeFrameDurations"), CompleteBarDurations);
                so.FindProperty("barScale").floatValue = WorldScale;
                so.FindProperty("baseHeightOffset").floatValue = 0.5f;
                so.FindProperty("chargeBarClearance").floatValue = 0.08f;
                so.FindProperty("sortingOrderOffset").intValue = 20;
                so.FindProperty("fallbackSortingOrder").intValue = 50;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject ammoHudPrefab = CreateOrUpdatePrefab(AmmoHudPrefabPath, root =>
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

                // 화면 오른쪽 아래(CurrencyLayout 위)에 배치해 기존 HUD와 겹치지 않도록 합니다.
                RectTransform panelRect = EnsureUIChild(root.transform, "AmmoPanel");
                panelRect.anchorMin = new Vector2(1f, 0f);
                panelRect.anchorMax = new Vector2(1f, 0f);
                panelRect.pivot = new Vector2(1f, 0f);
                panelRect.anchoredPosition = new Vector2(-36f, 184f);
                panelRect.sizeDelta = new Vector2(20f * 4f, 50f * 4f);

                RectTransform capTopRect = EnsureUIChild(panelRect, "CapTop");
                capTopRect.anchorMin = new Vector2(0.5f, 1f);
                capTopRect.anchorMax = new Vector2(0.5f, 1f);
                capTopRect.pivot = new Vector2(0.5f, 1f);
                capTopRect.anchoredPosition = Vector2.zero;
                capTopRect.sizeDelta = new Vector2(20f * 4f, 7f * 4f);
                Image capTopImage = EnsureComponent<Image>(capTopRect.gameObject);
                capTopImage.sprite = capTopSprite;
                capTopImage.raycastTarget = false;

                RectTransform slotsRect = EnsureUIChild(panelRect, "Slots");
                slotsRect.anchorMin = Vector2.zero;
                slotsRect.anchorMax = Vector2.one;
                slotsRect.pivot = new Vector2(0.5f, 0.5f);
                slotsRect.offsetMin = Vector2.zero;
                slotsRect.offsetMax = Vector2.zero;

                RectTransform capBottomRect = EnsureUIChild(panelRect, "CapBottom");
                capBottomRect.anchorMin = new Vector2(0.5f, 1f);
                capBottomRect.anchorMax = new Vector2(0.5f, 1f);
                capBottomRect.pivot = new Vector2(0.5f, 1f);
                capBottomRect.anchoredPosition = new Vector2(0f, -43f * 4f);
                capBottomRect.sizeDelta = new Vector2(20f * 4f, 7f * 4f);
                Image capBottomImage = EnsureComponent<Image>(capBottomRect.gameObject);
                capBottomImage.sprite = capBottomSprite;
                capBottomImage.raycastTarget = false;

                OutlawAmmoHUD hud = EnsureComponent<OutlawAmmoHUD>(root);
                SerializedObject so = new SerializedObject(hud);
                so.FindProperty("panelRoot").objectReferenceValue = panelRect;
                so.FindProperty("capTopRect").objectReferenceValue = capTopRect;
                so.FindProperty("capTopImage").objectReferenceValue = capTopImage;
                so.FindProperty("capBottomRect").objectReferenceValue = capBottomRect;
                so.FindProperty("capBottomImage").objectReferenceValue = capBottomImage;
                so.FindProperty("slotsContainer").objectReferenceValue = slotsRect;
                so.FindProperty("capTopSprite").objectReferenceValue = capTopSprite;
                so.FindProperty("capBottomSprite").objectReferenceValue = capBottomSprite;
                so.FindProperty("ammoFullSprite").objectReferenceValue = ammoFullSprite;
                so.FindProperty("ammoEmptySprite").objectReferenceValue = ammoEmptySprite;
                SetObjectArray(so.FindProperty("spendFrames"), spendFrames);
                SetFloatArray(so.FindProperty("spendFrameDurations"), AmmoSpendDurations);
                SetObjectArray(so.FindProperty("loadFrames"), loadFrames);
                SetFloatArray(so.FindProperty("loadFrameDurations"), AmmoLoadDurations);
                so.FindProperty("pixelScale").floatValue = 4f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 4. OutlawWeaponData 에셋 생성/갱신 (기존 조정값 및 uniqueID 보존)
            OutlawWeaponData data = LoadOrCreateWeaponData(tierVisuals, tierConfigs);
            data.tierVisuals = tierVisuals;
            data.tierConfigs = tierConfigs;
            data.weaponSprite = tierVisuals[0].weaponSprite;
            data.icon = tierVisuals[0].icon;
            data.firePointOffset = tierConfigs[0].firePointOffset;
            data.reloadBarPrefab = reloadBarPrefab;
            data.ammoHudPrefab = ammoHudPrefab;
            if (data.fireSound == null)
            {
                data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            }
            if (data.reloadFrameWeights == null || data.reloadFrameWeights.Length != ReloadFrameWeights.Length)
            {
                data.reloadFrameWeights = (float[])ReloadFrameWeights.Clone();
            }

            // 5. 등급별 투사체·발사·피격 이펙트 생성/갱신 및 Outlaw.asset 연결
            ApplyTierEffects(data, spriteMaterial);

            // 7. 무기 프리팹 생성/갱신
            GameObject weaponPrefab = CreateOrUpdatePrefab(WeaponPrefabPath, root =>
            {
                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = tierVisuals[0].weaponSprite;
                renderer.sharedMaterial = spriteMaterial;
                renderer.sortingOrder = 5;

                EnsureComponent<WeaponCrossbowRecoil>(root);

                Transform firePoint = EnsureChild(root.transform, "FirePoint");
                firePoint.localPosition = tierConfigs[0].firePointOffset;
                firePoint.localRotation = Quaternion.identity;
                firePoint.localScale = Vector3.one;

                OutlawWeapon weapon = EnsureComponent<OutlawWeapon>(root);
                weapon.weaponData = data;
                weapon.firePoint = firePoint;
            });

            data.weaponPrefab = weaponPrefab.GetComponent<OutlawWeapon>();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 8. ItemDatabaseSO와 희귀 무기 뽑기 풀에 뒤에 추가 (기존 항목 무변경 보존)
            if (!database.allItems.Contains(data))
            {
                database.allItems.Add(data);
                EditorUtility.SetDirty(database);
            }

            if (!rarePool.items.Any(entry => entry.item == data))
            {
                rarePool.items.Add(new GachaItemRate { item = data, weight = 100 });
                EditorUtility.SetDirty(rarePool);
            }

            AssetDatabase.SaveAssets();
            RestorePreservedLines(DatabasePath, originalDatabaseLines);
            RestorePreservedLines(RarePoolPath, originalPoolLines);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 무법자(Outlaw) 에셋 생성 및 DB/희귀 무기 뽑기 풀 등록 완료\n" +
                $"Data={DataPath} (ID={data.ID})\n" +
                $"FireSound={(data.fireSound != null ? data.fireSound.name : "null")} (vol={data.fireSoundVolume:F2})\n" +
                $"Tiers={data.tierVisuals.Length}, ReloadConfigs={data.tierConfigs.Length}, ReloadFramesPerTier={data.tierConfigs[0].reloadFrames.Length}\n";
            Debug.Log("[OutlawWeaponSetup] " + summary, data);
        }

        private static OutlawWeaponData LoadOrCreateWeaponData(WeaponTierVisual[] tierVisuals, OutlawTierConfig[] tierConfigs)
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(DataPath);
            if (existing != null && !(existing is OutlawWeaponData))
            {
                throw new InvalidOperationException($"기존 에셋 타입 불일치: {DataPath}");
            }

            OutlawWeaponData data = existing as OutlawWeaponData;
            if (data != null)
            {
                return data;
            }

            data = ScriptableObject.CreateInstance<OutlawWeaponData>();
            data.itemName_KR = "무법자";
            data.itemName_EN = "Outlaw";
            data.description_KR = "여섯 발을 쏘고 장전하는 리볼버입니다.";
            data.description_EN = "A revolver that fires six shots before reloading.";
            data.isStackable = false;
            data.maxStack = 1;
            data.baseValue = 150;
            data.equipmentType = EquipmentType.Weapon;
            data.traits = new List<EquipmentTrait>();
            data.statModifiers = new List<Nytherion.Core.Data.StatModifier>();

            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1f;
            data.inventoryIconScale = 1f;
            data.inventoryIconSizeMultiplier = 1f;

            data.damage = 12f;
            data.range = 12f;
            data.cooldown = 0.28f;
            data.weaponType = WeaponType.Ranged;
            data.projectileSpeed = 16f;
            data.extraProjectileMode = ExtraProjectileMode.Spread;
            data.maxChargeTime = 1f;
            data.chargeThresholdTime = 0.15f;
            data.fullChargeProjectileCountMultiplier = 1;
            data.requiredRelicId = string.Empty;
            data.isArchivable = true;

            data.visualScale = WorldScale;
            data.visualPositionOffset = new Vector3(0.2531f, 0.0656f, 0f);
            data.spriteRotationOffset = 0f;
            data.sortingOrderOffset = 5;
            data.useFixedFacingPose = false;
            data.useStaffRecoil = true;

            data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            data.fireSoundVolume = 0.65f;

            data.magazineSize = 6;
            data.reloadDuration = 1.1f;
            data.idleReloadDelay = 1.5f;
            data.emptyReloadDelay = 0.2f;
            data.handPivotOffset = new Vector2(0.26f, -0.10f);
            data.handPivotFacingHysteresis = 0.08f;
            data.handPivotDeadZoneRadius = 0.15f;
            data.tierVisuals = tierVisuals;
            data.tierConfigs = tierConfigs;
            data.reloadFrameWeights = (float[])ReloadFrameWeights.Clone();

            SerializedObject serialized = new SerializedObject(data);
            serialized.FindProperty("uniqueID").stringValue = Guid.NewGuid().ToString();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(data, DataPath);
            return data;
        }

        private static Sprite ImportSingle(string path, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("이미지 임포터 누락: " + path);

            ConfigureImporter(importer, SpriteImportMode.Single);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = pivot == new Vector2(0.5f, 0.5f)
                ? (int)SpriteAlignment.Center
                : (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSheet(string path, Vector2Int cellSize, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            ConfigureSheetImporter(path, cellSize, pivot);
            return LoadOrderedSheetSprites(path);
        }

        private static void ConfigureSheetImporter(string path, Vector2Int cellSize, Vector2 pivot)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texture == null || importer == null)
            {
                throw new InvalidOperationException("스프라이트 시트 로드 실패: " + path);
            }

            if (texture.width % cellSize.x != 0 || texture.height % cellSize.y != 0)
            {
                throw new InvalidOperationException($"시트 크기가 셀 크기와 맞지 않습니다: {path} ({texture.width}x{texture.height})");
            }

            ConfigureImporter(importer, SpriteImportMode.Multiple);

            int columns = texture.width / cellSize.x;
            int rows = texture.height / cellSize.y;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);
            SpriteAlignment alignment = pivot == new Vector2(0.5f, 0.5f)
                ? SpriteAlignment.Center
                : SpriteAlignment.Custom;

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
        }

        private static Sprite[] LoadOrderedSheetSprites(string path)
        {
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
        }

        private static AnimatorController CreateTimedAnimation(
            string name,
            Sprite[] frames,
            float[] durations,
            bool loop,
            string endEventMethod,
            out AnimationClip createdClip,
            bool saveImmediately = true)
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
            if (saveImmediately) AssetDatabase.SaveAssetIfDirty(clip);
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
            if (saveImmediately) AssetDatabase.SaveAssetIfDirty(controller);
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

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            return comp != null ? comp : target.AddComponent<T>();
        }

        private static Transform EnsureChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        private static RectTransform EnsureUIChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null)
            {
                RectTransform existingRect = child as RectTransform ?? child.gameObject.AddComponent<RectTransform>();
                child.gameObject.layer = 5;
                return existingRect;
            }
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.layer = 5;
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void SetObjectArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static void SetFloatArray(SerializedProperty property, float[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).floatValue = values[i];
            }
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

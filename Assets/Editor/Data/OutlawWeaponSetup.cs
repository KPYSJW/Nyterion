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
    [InitializeOnLoad]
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
        private const string OutputDir = "output/outlaw";
        private const string RequestFile = OutputDir + "/setup.request";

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

        static OutlawWeaponSetup() => EditorApplication.update += ProcessRequest;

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

            try
            {
                if (request == "verify")
                {
                    VerifyAll();
                }
                else if (request == "tierfx")
                {
                    UpdateTierEffects();
                }
                else if (request == "elementfx")
                {
                    UpdateElementEffects();
                }
                else if (request == "all")
                {
                    CreateAssets();
                    VerifyAll();
                }
                else
                {
                    CreateAssets();
                }
            }
            catch (Exception error)
            {
                string targetLog = request == "verify" || (request == "all" && File.Exists(OutputDir + "/setup.txt"))
                    ? OutputDir + "/verification.txt"
                    : OutputDir + "/setup.txt";
                File.WriteAllText(targetLog, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Outlaw/무법자 등급별 투사체·발사·피격 이펙트 갱신")]
        public static void UpdateTierEffects()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무법자(Outlaw) 이펙트는 편집 모드에서 갱신해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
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

            Directory.CreateDirectory(OutputDir);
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
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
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

            Directory.CreateDirectory(OutputDir);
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
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[OutlawWeaponSetup] " + summary, data);
        }

        [MenuItem("Tools/Nytherion/Outlaw/무법자 에셋 및 장전 상태 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
            {
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            List<string> results = new List<string>();

            OutlawWeaponData data = AssetDatabase.LoadAssetAtPath<OutlawWeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("Outlaw.asset을 찾을 수 없습니다.");

            VerifyAssetsAndReferences(data, results);
            VerifyReloadAndCombatBehavior(data, results);
            VerifyElementAmmoBehavior(data, results);

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);
            Debug.Log("[OutlawWeaponSetup] 검증 완료:\n" + report, data);
        }

        private static void VerifyAssetsAndReferences(OutlawWeaponData data, List<string> results)
        {
            if (data.weaponPrefab == null || !(data.weaponPrefab is OutlawWeapon))
                throw new InvalidOperationException("weaponPrefab 누락 또는 타입 불일치");
            if (data.projectilePrefab == null || data.fireEffectPrefab == null || data.hitEffectPrefab == null)
                throw new InvalidOperationException("투사체/총구/피격 프리팹 참조 누락");
            if (data.reloadBarPrefab == null || data.reloadBarPrefab.GetComponent<OutlawReloadBar>() == null)
                throw new InvalidOperationException("reloadBarPrefab 누락");
            if (data.ammoHudPrefab == null || data.ammoHudPrefab.GetComponent<OutlawAmmoHUD>() == null)
                throw new InvalidOperationException("ammoHudPrefab 누락");
            if (data.ammoHudPrefab.GetComponent<GraphicRaycaster>() != null)
                throw new InvalidOperationException("AmmoHUD에 GraphicRaycaster가 남아 있습니다.");
            if (data.fireSound == null)
                throw new InvalidOperationException("fireSound 누락");
            if (data.tierVisuals == null || data.tierVisuals.Length != 5)
                throw new InvalidOperationException("tierVisuals 5등급 구성 누락");
            if (data.tierConfigs == null || data.tierConfigs.Length != 5)
                throw new InvalidOperationException("tierConfigs 5등급 구성 누락");
            if (data.rarityProjectileAnimators == null || data.rarityProjectileAnimators.Length != 5 ||
                data.rarityProjectileAnimators.Any(ctrl => ctrl == null))
                throw new InvalidOperationException("rarityProjectileAnimators 5등급 구성 누락");

            if (data.projectilePrefab.GetComponent<ProjectileRarityVisual>() == null)
                throw new InvalidOperationException("OutlawProj에 ProjectileRarityVisual 컴포넌트가 없습니다.");

            CollisionObject projCollision = data.projectilePrefab.GetComponent<CollisionObject>();
            if (projCollision == null || !projCollision.alignHitEffectToIncomingDirection)
                throw new InvalidOperationException("OutlawProj의 alignHitEffectToIncomingDirection 설정이 꺼져 있습니다.");

            Animator projAnimator = data.projectilePrefab.GetComponent<Animator>();
            if (projAnimator == null || projAnimator.runtimeAnimatorController != data.rarityProjectileAnimators[0])
                throw new InvalidOperationException("OutlawProj 기본 애니메이터가 Common 컨트롤러와 다릅니다.");

            SpriteRenderer projRenderer = data.projectilePrefab.GetComponent<SpriteRenderer>();
            if (projRenderer == null || projRenderer.sprite == null ||
                AssetDatabase.GetAssetPath(projRenderer.sprite) != $"{VfxSpriteFolder}/OutlawBullet_Common.png")
                throw new InvalidOperationException("OutlawProj 기본 스프라이트가 Common 투사체 스프라이트와 다릅니다.");

            CircleCollider2D projCollider = data.projectilePrefab.GetComponent<CircleCollider2D>();
            if (projCollider == null ||
                Vector2.Distance(projCollider.offset, new Vector2(4f / PixelsPerUnit, 0f)) > 0.0001f ||
                Mathf.Abs(projCollider.radius - 0.15f) > 0.0001f ||
                Vector3.Distance(data.projectilePrefab.transform.localScale, Vector3.one * WorldScale) > 0.0001f)
                throw new InvalidOperationException("OutlawProj 스케일 또는 콜라이더 설정 불일치");

            List<Object> assetsToCheck = new List<Object>
            {
                data, data.weaponPrefab.gameObject, data.projectilePrefab, data.fireEffectPrefab,
                data.hitEffectPrefab, data.reloadBarPrefab, data.ammoHudPrefab
            };

            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                if (!data.TryGetTierVisual(spec.rarity, out WeaponTierVisual visual) ||
                    visual.weaponSprite == null || visual.icon == null)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 스프라이트 또는 아이콘 누락");
                }
                if (!data.TryGetTierConfig(spec.rarity, out OutlawTierConfig config) ||
                    config.reloadFrames == null || config.reloadFrames.Length != 18 ||
                    config.reloadFrames.Any(frame => frame == null))
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 장전 18프레임 누락");
                }
                if (Vector3.Distance(config.firePointOffset, spec.firePointOffset) > 0.0001f)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 총구 오프셋 불일치");
                }
                if (config.fireEffectPrefab == null || config.fireEffectPrefab.name != $"OutlawMuzzle_{spec.suffix}")
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 발사 이펙트 프리팹 참조 불일치");
                }
                if (Vector3.Distance(config.fireEffectPrefab.transform.localScale, Vector3.one * WorldScale) > 0.0001f)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 발사 이펙트 스케일 불일치");
                }
                if (config.hitEffectPrefab == null || config.hitEffectPrefab.name != $"OutlawHit_{spec.suffix}")
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 피격 이펙트 프리팹 참조 불일치");
                }
                if (Vector3.Distance(config.hitEffectPrefab.transform.localScale, Vector3.one * HitEffectScale) > 0.0001f)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 피격 이펙트 스케일 불일치");
                }
                PooledVFXAnimationEvent hitPooled = config.hitEffectPrefab.GetComponent<PooledVFXAnimationEvent>();
                if (hitPooled == null ||
                    new SerializedObject(hitPooled).FindProperty("poolTag").stringValue != $"OutlawHit_{spec.suffix}")
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 피격 이펙트 poolTag 불일치");
                }
                if (data.rarityProjectileAnimators[i].name != $"OutlawBullet_{spec.suffix}")
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 투사체 애니메이터 참조 불일치");
                }

                VerifySheetFramesAndPivot($"{VfxSpriteFolder}/OutlawBullet_{spec.suffix}.png", 8, BulletCellSize, BulletPivot);
                VerifySheetFramesAndPivot($"{VfxSpriteFolder}/OutlawMuzzle_{spec.suffix}.png", 6, MuzzleCellSize, MuzzlePivot);
                VerifySheetFramesAndPivot($"{VfxSpriteFolder}/OutlawHit_{spec.suffix}.png", 6, HitCellSize, HitPivot);

                if (config.ammoFullSprite == null || config.ammoEmptySprite == null ||
                    config.ammoSpendFrames == null || config.ammoSpendFrames.Length != 4 || config.ammoSpendFrames.Any(f => f == null) ||
                    config.ammoLoadFrames == null || config.ammoLoadFrames.Length != 4 || config.ammoLoadFrames.Any(f => f == null))
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 탄약 HUD 스프라이트 참조 누락");
                }

                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Full_{spec.suffix}.png", 1, new Vector2Int(16, 6), new Vector2(0.5f, 0.5f));
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Empty_{spec.suffix}.png", 1, new Vector2Int(16, 6), new Vector2(0.5f, 0.5f));
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Spend_{spec.suffix}.png", 4, new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Load_{spec.suffix}.png", 4, new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));

                if (spec.rarity == Rarity.Legendary)
                {
                    if (config.ammoShineFrames == null || config.ammoShineFrames.Length != 8 || config.ammoShineFrames.Any(f => f == null))
                    {
                        throw new InvalidOperationException("Legendary 등급 탄약 반짝임 8프레임 참조 누락");
                    }
                    VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Shine_Legendary.png", 8, new Vector2Int(16, 6), new Vector2(0.5f, 0.5f));
                }
                else if (config.ammoShineFrames != null && config.ammoShineFrames.Length > 0)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급에 불필요한 탄약 반짝임 프레임이 연결되어 있습니다.");
                }

                assetsToCheck.Add(config.fireEffectPrefab);
                assetsToCheck.Add(config.hitEffectPrefab);
                assetsToCheck.Add(data.rarityProjectileAnimators[i]);
            }

            if (data.fireEffectPrefab != data.tierConfigs[0].fireEffectPrefab ||
                data.hitEffectPrefab != data.tierConfigs[0].hitEffectPrefab ||
                projCollision.hitEffectPrefab != data.tierConfigs[0].hitEffectPrefab)
            {
                throw new InvalidOperationException("Outlaw.asset 또는 OutlawProj의 기본 fire/hit 프리팹이 Common과 다릅니다.");
            }

            VerifyElementAssetsAndReferences(data, assetsToCheck, results);

            // 프리팹 및 데이터 내부 직렬화 참조 누락 검사
            foreach (Object asset in assetsToCheck)
            {
                AssertNoMissingObjectReferences(asset);
            }

            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO rarePool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RarePoolPath);
            if (database == null || !database.allItems.Contains(data))
                throw new InvalidOperationException("ItemDatabaseSO에 Outlaw가 등록되지 않았습니다.");
            if (rarePool == null || !rarePool.items.Any(entry => entry.item == data))
                throw new InvalidOperationException("Rare_Weapon 뽑기 풀에 Outlaw가 등록되지 않았습니다.");

            // 임포터 설정 확인
            string[] allPngs = Directory.GetFiles(WeaponSpriteFolder, "*.png")
                .Concat(Directory.GetFiles(WeaponIconFolder, "*.png"))
                .Concat(Directory.GetFiles(VfxSpriteFolder, "*.png"))
                .Concat(Directory.GetFiles(HudSpriteFolder, "*.png"))
                .Select(p => p.Replace('\\', '/'))
                .ToArray();

            foreach (string png in allPngs)
            {
                TextureImporter importer = AssetImporter.GetAtPath(png) as TextureImporter;
                if (importer == null ||
                    Mathf.Abs(importer.spritePixelsPerUnit - PixelsPerUnit) > 0.01f ||
                    importer.filterMode != FilterMode.Point ||
                    importer.mipmapEnabled ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    throw new InvalidOperationException($"임포트 설정 불일치: {png}");
                }
            }

            results.Add($"PASS 에셋/참조 검증: 누락 0건, 5등급 스프라이트·아이콘·장전 18프레임·등급별 투사체(8f)/발사(6f)/피격(6f) 피벗·프리팹 연결, PNG {allPngs.Length}종 임포트(32PPU/Point/Uncompressed/NoMip) 확인");
            results.Add($"PASS 등록 검증: ItemDatabaseSO 및 Rare_Weapon 등록, 발사음={data.fireSound.name} (vol={data.fireSoundVolume:F2})");
        }

        private static void VerifyElementAssetsAndReferences(
            OutlawWeaponData data,
            List<Object> assetsToCheck,
            List<string> results)
        {
            OutlawElementVisualData visualData = data.elementVisuals;
            if (visualData == null)
                throw new InvalidOperationException("Outlaw.asset의 elementVisuals 참조가 비어 있습니다.");
            if (visualData.elements == null || visualData.elements.Length != ElementSpecs.Length)
                throw new InvalidOperationException("OutlawElementVisualData 7속성 구성 누락");

            assetsToCheck.Add(visualData);

            Vector2 centerPivot = new Vector2(0.5f, 0.5f);
            Vector2Int ammoFullCell = new Vector2Int(16, 6);
            Vector2Int ammoEffectCell = new Vector2Int(32, 10);
            Vector2Int ammoShineCell = new Vector2Int(16, 6);

            for (int e = 0; e < ElementSpecs.Length; e++)
            {
                var elemSpec = ElementSpecs[e];
                if (!visualData.HasElement(elemSpec.trait))
                    throw new InvalidOperationException($"속성탄 데이터 HasElement({elemSpec.trait}) 실패");

                VerifySheetFramesAndPivot($"{VfxSpriteFolder}/OutlawBullet_Element_{elemSpec.suffix}.png", 8 * TierSpecs.Length, BulletCellSize, BulletPivot);
                VerifySheetFramesAndPivot($"{VfxSpriteFolder}/OutlawMuzzle_Element_{elemSpec.suffix}.png", 6 * TierSpecs.Length, MuzzleCellSize, MuzzlePivot);
                VerifySheetFramesAndPivot($"{VfxSpriteFolder}/OutlawHit_Element_{elemSpec.suffix}.png", 6 * TierSpecs.Length, HitCellSize, HitPivot);
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Full_Element_{elemSpec.suffix}.png", TierSpecs.Length, ammoFullCell, centerPivot);
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Spend_Element_{elemSpec.suffix}.png", 4 * TierSpecs.Length, ammoEffectCell, centerPivot);
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Load_Element_{elemSpec.suffix}.png", 4 * TierSpecs.Length, ammoEffectCell, centerPivot);
                VerifySheetFramesAndPivot($"{HudSpriteFolder}/Ammo_Shine_Element_{elemSpec.suffix}.png", 8, ammoShineCell, centerPivot);

                for (int t = 0; t < TierSpecs.Length; t++)
                {
                    var tierSpec = TierSpecs[t];
                    string expectedSuffix = $"{elemSpec.suffix}_{tierSpec.suffix}";
                    if (!visualData.TryGet(elemSpec.trait, tierSpec.rarity, out OutlawElementTierVisual visual))
                        throw new InvalidOperationException($"속성탄 데이터 TryGet({elemSpec.trait}, {tierSpec.rarity}) 실패");

                    if (visual.projectileAnimator == null || visual.projectileAnimator.name != $"OutlawBullet_{expectedSuffix}")
                        throw new InvalidOperationException($"속성탄 투사체 애니메이터 불일치: {expectedSuffix}");
                    if (visual.fireEffectPrefab == null || visual.fireEffectPrefab.name != $"OutlawMuzzle_{expectedSuffix}")
                        throw new InvalidOperationException($"속성탄 발사 프리팹 불일치: {expectedSuffix}");
                    if (Vector3.Distance(visual.fireEffectPrefab.transform.localScale, Vector3.one * WorldScale) > 0.0001f)
                        throw new InvalidOperationException($"속성탄 발사 프리팹 스케일 불일치: {expectedSuffix}");
                    if (visual.hitEffectPrefab == null || visual.hitEffectPrefab.name != $"OutlawHit_{expectedSuffix}")
                        throw new InvalidOperationException($"속성탄 피격 프리팹 불일치: {expectedSuffix}");
                    if (Vector3.Distance(visual.hitEffectPrefab.transform.localScale, Vector3.one * HitEffectScale) > 0.0001f)
                        throw new InvalidOperationException($"속성탄 피격 프리팹 스케일 불일치: {expectedSuffix}");

                    PooledVFXAnimationEvent hitPooled = visual.hitEffectPrefab.GetComponent<PooledVFXAnimationEvent>();
                    if (hitPooled == null ||
                        new SerializedObject(hitPooled).FindProperty("poolTag").stringValue != $"OutlawHit_{expectedSuffix}")
                    {
                        throw new InvalidOperationException($"속성탄 피격 프리팹 poolTag 불일치: {expectedSuffix}");
                    }

                    if (visual.ammoFullSprite == null ||
                        visual.ammoSpendFrames == null || visual.ammoSpendFrames.Length != 4 || visual.ammoSpendFrames.Any(f => f == null) ||
                        visual.ammoLoadFrames == null || visual.ammoLoadFrames.Length != 4 || visual.ammoLoadFrames.Any(f => f == null))
                    {
                        throw new InvalidOperationException($"속성탄 HUD 스프라이트 누락: {expectedSuffix}");
                    }

                    if (tierSpec.rarity == Rarity.Legendary)
                    {
                        if (visual.ammoShineFrames == null || visual.ammoShineFrames.Length != 8 || visual.ammoShineFrames.Any(f => f == null))
                            throw new InvalidOperationException($"속성탄 전설 반짝임 8프레임 누락: {expectedSuffix}");
                    }
                    else if (visual.ammoShineFrames != null && visual.ammoShineFrames.Length > 0)
                    {
                        throw new InvalidOperationException($"속성탄 비전설 등급에 불필요한 반짝임 프레임 존재: {expectedSuffix}");
                    }

                    assetsToCheck.Add(visual.projectileAnimator);
                    assetsToCheck.Add(visual.fireEffectPrefab);
                    assetsToCheck.Add(visual.hitEffectPrefab);
                }
            }

            results.Add("PASS 속성탄 에셋/참조 검증: 7속성 x 5등급 투사체(8f)/발사(6f)/피격(6f)/HUD(full·spend4·load4·전설shine8) 참조·프레임·피벗·poolTag 일치 확인");
        }

        private static void VerifySheetFramesAndPivot(string path, int expectedCount, Vector2Int expectedCell, Vector2 expectedPivot)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderByDescending(s => s.rect.y)
                .ThenBy(s => s.rect.x)
                .ToArray();

            if (sprites.Length != expectedCount)
                throw new InvalidOperationException($"시트 프레임 수 불일치: {path} (expected={expectedCount}, actual={sprites.Length})");

            for (int i = 0; i < sprites.Length; i++)
            {
                Rect rect = sprites[i].rect;
                if (Mathf.Abs(rect.width - expectedCell.x) > 0.01f || Mathf.Abs(rect.height - expectedCell.y) > 0.01f)
                    throw new InvalidOperationException($"시트 셀 크기 불일치: {path}[{i}] ({rect.width}x{rect.height})");

                Vector2 normalizedPivot = new Vector2(sprites[i].pivot.x / rect.width, sprites[i].pivot.y / rect.height);
                if (Vector2.Distance(normalizedPivot, expectedPivot) > 0.001f)
                    throw new InvalidOperationException($"시트 피벗 불일치: {path}[{i}] (expected={expectedPivot}, actual={normalizedPivot})");
            }
        }

        private static void VerifyReloadAndCombatBehavior(OutlawWeaponData sourceData, List<string> results)
        {
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            using var sceneCleanup = new EditorSceneCleanupScope();
            Scene preview = EditorSceneManager.NewPreviewScene();
            OutlawWeaponData data = Object.Instantiate(sourceData);
            try
            {
                data.cooldown = 0f;
                data.fireEffectPrefab = null;
                data.fireSound = null;

                // 1. ObjectPoolManager 준비
                GameObject poolRoot = new GameObject("OutlawVerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                typeof(ObjectPoolManager).GetMethod("Awake", privateInstance).Invoke(pool, null);
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = data.projectilePrefab.name, prefab = data.projectilePrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = data.hitEffectPrefab.name, prefab = data.hitEffectPrefab, size = 8 }
                };
                pool.Initialize();
                foreach (CollisionObject proj in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                {
                    typeof(CollisionObject).GetMethod("Awake", privateInstance).Invoke(proj, null);
                }
                foreach (ProjectileRarityVisual visual in poolRoot.GetComponentsInChildren<ProjectileRarityVisual>(true))
                {
                    typeof(ProjectileRarityVisual).GetMethod("Awake", privateInstance).Invoke(visual, null);
                }

                // 2. 무기 인스턴스 생성 및 초기화
                GameObject ownerObj = new GameObject("OutlawVerifyOwner");
                SceneManager.MoveGameObjectToScene(ownerObj, preview);
                PlayerManager mockPlayerManager = ownerObj.AddComponent<PlayerManager>();
                mockPlayerManager.currentPlayerData = ScriptableObject.CreateInstance<Nytherion.Data.ScriptableObjects.Player.PlayerData>();
                mockPlayerManager.currentPlayerData.rangedSpeed = 1f;
                mockPlayerManager.currentPlayerData.projectileSizeMultiplier = 1f;
                mockPlayerManager.currentPlayerData.extraProjectiles = 0f;

                GameObject weaponObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                weaponObj.transform.SetParent(ownerObj.transform, false);
                weaponObj.transform.localPosition = data.visualPositionOffset;
                weaponObj.transform.localScale = Vector3.one * data.visualScale;

                OutlawWeapon weapon = weaponObj.GetComponent<OutlawWeapon>();
                typeof(OutlawWeapon).GetMethod("Awake", privateInstance).Invoke(weapon, null);
                weapon.Initialize(data);

                // 등급별 외형·아이콘·장전 18프레임·총구 위치·fire/hit 프리팹 오르내리기 적용 검증
                OutlawWeaponData tierClone = Object.Instantiate(sourceData);
                try
                {
                    Rarity[] sequence =
                    {
                        Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Epic, Rarity.Legendary,
                        Rarity.Rare, Rarity.Common, Rarity.Epic, Rarity.Uncommon, Rarity.Common
                    };
                    foreach (Rarity targetRarity in sequence)
                    {
                        var spec = TierSpecs[(int)targetRarity];
                        tierClone.ApplyRarityStats(targetRarity);
                        Sprite[] frames = tierClone.GetReloadFrames(targetRarity);
                        sourceData.TryGetTierConfig(targetRarity, out OutlawTierConfig expectedTier);
                        if (tierClone.weaponSprite == null || tierClone.icon == null ||
                            frames.Length != 18 ||
                            Vector3.Distance(tierClone.firePointOffset, spec.firePointOffset) > 0.0001f ||
                            tierClone.fireEffectPrefab != expectedTier.fireEffectPrefab ||
                            tierClone.hitEffectPrefab != expectedTier.hitEffectPrefab ||
                            tierClone.GetRarityProjectileHitEffect() != expectedTier.hitEffectPrefab ||
                            tierClone.GetRarityProjectileAnimator(false) != sourceData.rarityProjectileAnimators[(int)targetRarity])
                        {
                            throw new InvalidOperationException($"등급 ApplyRarityStats 검증 실패: {spec.suffix}");
                        }
                    }

                    // 등급 항목이 비어 있으면 원본(Common)으로 복구되는지 확인
                    OutlawTierConfig[] fallbackConfigs = (OutlawTierConfig[])tierClone.tierConfigs.Clone();
                    fallbackConfigs[(int)Rarity.Epic].fireEffectPrefab = null;
                    fallbackConfigs[(int)Rarity.Epic].hitEffectPrefab = null;
                    tierClone.tierConfigs = fallbackConfigs;
                    tierClone.ApplyRarityStats(Rarity.Legendary);
                    tierClone.ApplyRarityStats(Rarity.Epic);
                    if (tierClone.fireEffectPrefab != sourceData.fireEffectPrefab ||
                        tierClone.hitEffectPrefab != sourceData.hitEffectPrefab ||
                        tierClone.GetRarityProjectileHitEffect() != null)
                    {
                        throw new InvalidOperationException("등급 fire/hit 미지정 시 원본 복구 검증 실패");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(tierClone);
                }
                results.Add("PASS 등급별 ApplyRarityStats: 5등급 오르내리기 시 외형·아이콘·장전 18프레임·총구 오프셋·fire/hit 프리팹 교체 및 원본 복구 확인");

                // 투사체 풀 재사용·Copy·재정의 없음 복구·독립 재정의 검증
                VerifyProjectileRarityVisualBehavior(sourceData, preview, privateInstance);
                results.Add("PASS ProjectileRarityVisual: 같은 탄 풀 재사용 시 등급 외형·hitEffectPrefab 교체, Copy 전파, 재정의 없음 기본값 복구 및 외형/피격 독립 동작 확인");

                // 탄약 HUD 등급별 교체 및 전설 반짝임 검증
                VerifyAmmoHudTierAndShineBehavior(sourceData, weapon);
                weapon.Initialize(data);
                results.Add("PASS 탄약 HUD 등급/반짝임: 5등급 오르내리기 칸 그림 교체, 전설 전용 4초 반짝임 시작·종료·복구 및 반짝임 중 소모 시 빈 칸 전환 확인");

                Sprite baseSprite = weapon.GetComponent<SpriteRenderer>().sprite;
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready || !weapon.CanAttack())
                    throw new InvalidOperationException("초기 장착 상태(6발/Ready/CanAttack) 검증 실패");
                if (!weapon.HasReloadBarInstance || !weapon.HasAmmoHudInstance || weapon.AmmoHudInstance.SlotCount != 6)
                    throw new InvalidOperationException("초기 UI(장전 바/탄약 HUD 6칸) 생성 검증 실패");

                // 2-1. 추가 투사체(+2 -> 3발 발사)여도 탄약은 1발만 소모되는지 검증
                mockPlayerManager.currentPlayerData.extraProjectiles = 2f;
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int spreadFired);
                if (spreadFired != 3 || weapon.CurrentAmmo != 5)
                    throw new InvalidOperationException($"추가 투사체 1발 소모 검증 실패 (발사={spreadFired}, 잔탄={weapon.CurrentAmmo})");
                mockPlayerManager.currentPlayerData.extraProjectiles = 0f;
                weapon.Initialize(data); // 6발로 재초기화
                results.Add("PASS 시나리오 0: 추가 투사체 +2(총 3발 발사) 시 탄약 1발만 소모 확인");

                // 3. 시나리오 A: 6발 소모 -> 0.2초 뒤 자동 장전 -> 장전 중 공격 불가 -> 1.1초 뒤 6발 복구
                for (int shot = 1; shot <= 6; shot++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                    if (weapon.CurrentAmmo != 6 - shot)
                        throw new InvalidOperationException($"발사 {shot}회 후 탄 수 불일치: {weapon.CurrentAmmo}");
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int firedSix);
                if (firedSix != 6) throw new InvalidOperationException($"6발 발사 투사체 수 불일치: {firedSix}");

                if (weapon.CurrentReloadState != OutlawReloadState.PendingEmpty || weapon.CanAttack())
                    throw new InvalidOperationException("0발 직후 PendingEmpty 및 공격 불가 검증 실패");

                weapon.TickReload(0.15f);
                if (weapon.CurrentReloadState != OutlawReloadState.PendingEmpty || weapon.CanAttack())
                    throw new InvalidOperationException("0.2초 경과 전 장전 조기 진입 또는 공격 허용 오류");

                weapon.TickReload(0.06f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingEmpty || weapon.CanAttack())
                    throw new InvalidOperationException("0.2초 뒤 ReloadingEmpty 진입 또는 공격 불가 검증 실패");
                if (!weapon.ReloadBarInstance.IsShowingProgress || weapon.AmmoHudInstance.DisplayedFullCount != 0)
                    throw new InvalidOperationException("0발 장전 중 장전 바 표시 또는 HUD 실제 탄수(0) 유지 검증 실패");

                // 0발 장전 중 공격 및 공용 차징 입력은 장전을 취소하거나 발사하면 안 됨
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                weapon.OnGenericChargePressStarted();
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int blockedShots);
                if (blockedShots != 0 || weapon.CurrentReloadState != OutlawReloadState.ReloadingEmpty)
                    throw new InvalidOperationException("0발 장전 중 공격 차단 또는 취소 방지 검증 실패");

                weapon.TickReload(0.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingEmpty ||
                    weapon.ReloadBarInstance.MarkerPixelX < 2 || weapon.ReloadBarInstance.MarkerPixelX > 33)
                    throw new InvalidOperationException("0발 장전 중 마커 이동 범위 검증 실패");

                weapon.TickReload(0.56f);
                ResetWeaponCooldown(weapon);
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready || !weapon.CanAttack())
                    throw new InvalidOperationException("0발 장전 완료 후 6발 복구 검증 실패");
                if (weapon.GetComponent<SpriteRenderer>().sprite != baseSprite)
                    throw new InvalidOperationException("장전 완료 후 기본 스프라이트 복원 실패");
                if (!weapon.ReloadBarInstance.IsPlayingComplete || weapon.AmmoHudInstance.DisplayedFullCount != 6)
                    throw new InvalidOperationException("장전 완료 후 완료 섬광 또는 HUD 6발 갱신 검증 실패");
                weapon.ReloadBarInstance.TickCompleteFlash(0.25f);
                if (weapon.ReloadBarInstance.IsVisible)
                    throw new InvalidOperationException("완료 섬광 종료 후 장전 바 숨김 실패");

                results.Add("PASS 시나리오 1·2: 6발 소모 → 0.2초 지연 → 0발 자동 장전(공격 불가·취소 불가) → 1.1초 완료 시 6발 복구 및 완료 섬광");

                // 4. 시나리오 B: 3발 남은 상태에서 1.5초 유휴 -> 장전 시작 -> 그 장전 중 공격 시 같은 프레임 발사 & 2발 남음
                for (int i = 0; i < 3; i++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                if (weapon.CurrentAmmo != 3) throw new InvalidOperationException("3발 소모 후 잔탄 불일치");

                weapon.TickReload(1.4f);
                if (weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("1.5초 이전 유휴 장전 조기 시작");

                weapon.TickReload(0.15f);
                ResetWeaponCooldown(weapon);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle || !weapon.CanAttack())
                    throw new InvalidOperationException("3발 1.5초 후 ReloadingIdle 진입 또는 CanAttack=true 검증 실패");
                if (!weapon.ReloadBarInstance.IsShowingProgress || weapon.AmmoHudInstance.DisplayedFullCount != 3)
                    throw new InvalidOperationException("유휴 장전 중 HUD 미리 채움 방지(3발 유지) 검증 실패");

                // 유휴 장전 중 공격 -> 즉시 취소 + 같은 프레임 발사 + 잔탄 2발 + 완료 섬광 없음
                weapon.TickReload(0.5f);
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int interruptShot);
                if (interruptShot != 1 || weapon.CurrentAmmo != 2 || weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException(
                        $"유휴 장전 중 공격 실패 (발사={interruptShot}, 잔탄={weapon.CurrentAmmo}, 상태={weapon.CurrentReloadState})");
                if (weapon.GetComponent<SpriteRenderer>().sprite != baseSprite ||
                    weapon.ReloadBarInstance.IsVisible || weapon.ReloadBarInstance.IsPlayingComplete)
                    throw new InvalidOperationException("유휴 장전 취소 후 스프라이트 복원 또는 완료 섬광 없는 장전 바 숨김 실패");

                // 취소 후 유휴 대기 시간 리셋 확인 (1.0초 뒤에는 아직 대기 중, 0.55초 더 지나면 재시작)
                weapon.TickReload(1.0f);
                if (weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("취소 뒤 유휴 대기 시간 초기화 실패");
                weapon.TickReload(0.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle)
                    throw new InvalidOperationException("취소 뒤 1.5초 경과 후 유휴 장전 재시작 실패");

                // 유휴 장전 완료 -> 6발 복구, 채워진 4칸(0..3)에만 Load 연출 재생 확인
                weapon.TickReload(1.15f);
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("유휴 장전 완료 후 6발 복구 실패");
                for (int slot = 0; slot < 6; slot++)
                {
                    bool expectedLoad = slot < 4;
                    if (weapon.AmmoHudInstance.IsSlotEffectPlaying(slot) != expectedLoad)
                        throw new InvalidOperationException($"채워진 칸 Load 연출 불일치: slot={slot}");
                }

                results.Add("PASS 시나리오 3·4·5: 3발→1.5초 유휴 장전→장전 중 같은 프레임 발사(잔탄 2발·섬광 없이 취소·대기 초기화)→완료 시 6발 및 채워진 칸 Load 연출");

                // 5. 시나리오 C: 공용 차징 시작 시 취소, 공격 버튼 유지 중 유휴 장전 억제, 만탄 시 미장전
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right); // 5발
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                weapon.SetAttackHeld(true);
                weapon.TickReload(2.0f);
                if (weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("공격 버튼 유지 중 유휴 장전 억제 실패");
                weapon.SetAttackHeld(false);
                weapon.TickReload(1.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle)
                    throw new InvalidOperationException("5발 유휴 장전 시작 실패");
                weapon.OnGenericChargePressStarted();
                if (weapon.CurrentReloadState != OutlawReloadState.Ready || weapon.CurrentAmmo != 5 || weapon.ReloadBarInstance.IsVisible)
                    throw new InvalidOperationException("공용 차징 입력 시작 시 유휴 장전 취소 실패");

                // 만탄 상태에서 장전 시작 안 함 확인
                weapon.TickReload(1.55f);
                weapon.TickReload(1.15f);
                weapon.TickReload(5.0f);
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("만탄 상태에서 불필요한 장전 시작");

                results.Add("PASS 시나리오 6: 버튼 유지 중 유휴 장전 억제 / 공용 차징 시작 시 즉시 취소 / 만탄 시 미장전");

                // 6. 시나리오 D: 분신 복제 무기는 탄 미소모·미장전·HUD/장전 바 미생성
                GameObject cloneObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                OutlawWeapon cloneWeapon = cloneObj.GetComponent<OutlawWeapon>();
                cloneWeapon.IsCloneWeapon = true;
                typeof(OutlawWeapon).GetMethod("Awake", privateInstance).Invoke(cloneWeapon, null);
                cloneWeapon.Initialize(data);

                if (cloneWeapon.HasReloadBarInstance || cloneWeapon.HasAmmoHudInstance)
                    throw new InvalidOperationException("분신 무기가 장전 바 또는 탄약 HUD를 생성했습니다.");

                for (int i = 0; i < 10; i++)
                {
                    ResetWeaponCooldown(cloneWeapon);
                    if (!cloneWeapon.CanAttack()) throw new InvalidOperationException($"분신 무기 {i + 1}회차 공격 불가");
                    cloneWeapon.Attack(Vector2.right);
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int cloneShots);
                if (cloneShots != 10 || cloneWeapon.CurrentAmmo != 6 || cloneWeapon.IsReloading)
                    throw new InvalidOperationException($"분신 무기 미소모/미장전 실패 (발사={cloneShots}, 잔탄={cloneWeapon.CurrentAmmo})");

                results.Add("PASS 시나리오 7: 분신 복제 무기 10회 연속 발사(탄 미소모·미장전·HUD/장전 바 미생성)");

                // 7. 시나리오 E: RandomArchiveWeapon 등 외부 무기에서 OutlawProj 단독 발사·충돌 호환성
                GameObject wall = new GameObject("OutlawVerifyWall");
                SceneManager.MoveGameObjectToScene(wall, preview);
                wall.tag = "Wall";
                wall.transform.position = Vector3.right;
                BoxCollider2D wallCollider = wall.AddComponent<BoxCollider2D>();

                GameObject soloBullet = pool.SpawnFromPool(data.projectilePrefab, Vector3.zero, Quaternion.identity);
                CollisionObject soloCollision = soloBullet.GetComponent<CollisionObject>();
                typeof(CollisionObject).GetMethod("OnEnable", privateInstance).Invoke(soloCollision, null);
                typeof(CollisionObject).GetMethod("OnTriggerEnter2D", privateInstance).Invoke(soloCollision, new object[] { wallCollider });
                int activeHits = poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Count(vfx => vfx.gameObject.activeSelf);
                if (soloBullet.activeSelf || activeHits != 1)
                    throw new InvalidOperationException("OutlawProj 단독 충돌/피격 이펙트/풀 반환 검증 실패");

                results.Add("PASS 시나리오 8: OutlawProj 단독 발사·벽 충돌·피격 이펙트 생성·풀 반환(RandomArchiveWeapon 호환)");

                // 8. 시나리오 F: 탄창 크기 변경 반영 및 비활성화/파괴 시 정리
                data.magazineSize = 8;
                weapon.AmmoHudInstance.SyncAmmo(weapon.CurrentAmmo, weapon.MagazineSize, true);
                if (weapon.AmmoHudInstance.SlotCount != 8)
                    throw new InvalidOperationException("탄창 크기 변경 시 HUD 칸 수 갱신 실패");

                typeof(OutlawWeapon).GetMethod("OnDisable", privateInstance).Invoke(weapon, null);
                typeof(OutlawWeapon).GetMethod("OnDestroy", privateInstance).Invoke(weapon, null);
                if (weapon.HasReloadBarInstance || weapon.HasAmmoHudInstance)
                    throw new InvalidOperationException("무기 파괴 시 장전 바/HUD 정리 실패");

                Object.DestroyImmediate(mockPlayerManager.currentPlayerData);
                results.Add("PASS 시나리오 9: 탄창 크기 변경(8칸) 반영 및 무기 해제/파괴 시 장전 바·HUD 정리 완료");
            }
            finally
            {
                Object.DestroyImmediate(data);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void VerifyProjectileRarityVisualBehavior(
            OutlawWeaponData sourceData,
            Scene preview,
            BindingFlags privateInstance)
        {
            MethodInfo collisionAwake = typeof(CollisionObject).GetMethod("Awake", privateInstance);
            MethodInfo collisionOnEnable = typeof(CollisionObject).GetMethod("OnEnable", privateInstance);
            MethodInfo visualAwake = typeof(ProjectileRarityVisual).GetMethod("Awake", privateInstance);
            MethodInfo visualOnEnable = typeof(ProjectileRarityVisual).GetMethod("OnEnable", privateInstance);

            GameObject projA = (GameObject)PrefabUtility.InstantiatePrefab(sourceData.projectilePrefab, preview);
            GameObject projB = (GameObject)PrefabUtility.InstantiatePrefab(sourceData.projectilePrefab, preview);
            OutlawWeaponData legendaryData = Object.Instantiate(sourceData);
            OutlawWeaponData rareData = Object.Instantiate(sourceData);
            OutlawWeaponData visualOnlyData = Object.Instantiate(sourceData);
            OutlawWeaponData hitOnlyData = Object.Instantiate(sourceData);
            WeaponData plainData = ScriptableObject.CreateInstance<WeaponData>();

            try
            {
                legendaryData.ApplyRarityStats(Rarity.Legendary);
                rareData.ApplyRarityStats(Rarity.Rare);

                visualOnlyData.ApplyRarityStats(Rarity.Epic);
                visualOnlyData.tierConfigs = Array.Empty<OutlawTierConfig>();

                hitOnlyData.ApplyRarityStats(Rarity.Uncommon);
                hitOnlyData.rarityProjectileAnimators = null;

                void InitProj(GameObject go)
                {
                    collisionAwake.Invoke(go.GetComponent<CollisionObject>(), null);
                    visualAwake.Invoke(go.GetComponent<ProjectileRarityVisual>(), null);
                }

                void ReuseProj(GameObject go)
                {
                    go.SetActive(false);
                    go.SetActive(true);
                    collisionOnEnable.Invoke(go.GetComponent<CollisionObject>(), null);
                    visualOnEnable.Invoke(go.GetComponent<ProjectileRarityVisual>(), null);
                }

                InitProj(projA);
                InitProj(projB);

                RuntimeAnimatorController commonCtrl = sourceData.rarityProjectileAnimators[(int)Rarity.Common];
                RuntimeAnimatorController rareCtrl = sourceData.rarityProjectileAnimators[(int)Rarity.Rare];
                RuntimeAnimatorController epicCtrl = sourceData.rarityProjectileAnimators[(int)Rarity.Epic];
                RuntimeAnimatorController legendaryCtrl = sourceData.rarityProjectileAnimators[(int)Rarity.Legendary];
                sourceData.TryGetTierConfig(Rarity.Common, out OutlawTierConfig commonTier);
                sourceData.TryGetTierConfig(Rarity.Uncommon, out OutlawTierConfig uncommonTier);
                sourceData.TryGetTierConfig(Rarity.Rare, out OutlawTierConfig rareTier);
                sourceData.TryGetTierConfig(Rarity.Legendary, out OutlawTierConfig legendaryTier);

                Animator animA = projA.GetComponent<Animator>();
                CollisionObject colA = projA.GetComponent<CollisionObject>();
                Animator animB = projB.GetComponent<Animator>();
                CollisionObject colB = projB.GetComponent<CollisionObject>();

                // 1. Legendary 적용 및 Copy 전파
                ProjectileRarityVisual.Apply(projA, legendaryData, false);
                if (animA.runtimeAnimatorController != legendaryCtrl || colA.hitEffectPrefab != legendaryTier.hitEffectPrefab)
                    throw new InvalidOperationException("Legendary 투사체 외형/피격 이펙트 적용 실패");

                ProjectileRarityVisual.Copy(colA, projB);
                if (animB.runtimeAnimatorController != legendaryCtrl || colB.hitEffectPrefab != legendaryTier.hitEffectPrefab)
                    throw new InvalidOperationException("Copy 투사체 외형/피격 이펙트 전파 실패");

                // 2. 같은 탄 풀 재사용 -> 기본값 복구 후 Rare 적용
                ReuseProj(projA);
                if (animA.runtimeAnimatorController != commonCtrl || colA.hitEffectPrefab != commonTier.hitEffectPrefab)
                    throw new InvalidOperationException("풀 재사용 시 프리팹 기본값(Common) 복구 실패");

                ProjectileRarityVisual.Apply(projA, rareData, false);
                if (animA.runtimeAnimatorController != rareCtrl || colA.hitEffectPrefab != rareTier.hitEffectPrefab)
                    throw new InvalidOperationException("풀 재사용 탄에 Rare 등급 적용 실패");

                // 3. 재정의가 없는 무기로 재사용 시 프리팹 기본값 유지
                ReuseProj(projA);
                ProjectileRarityVisual.Apply(projA, plainData, false);
                if (animA.runtimeAnimatorController != commonCtrl || colA.hitEffectPrefab != commonTier.hitEffectPrefab)
                    throw new InvalidOperationException("재정의 없는 무기 적용 시 기본값 유지 실패");

                // 4. 외형만 재정의(피격 재정의 없음)
                ReuseProj(projA);
                ReuseProj(projB);
                ProjectileRarityVisual.Apply(projA, visualOnlyData, false);
                if (animA.runtimeAnimatorController != epicCtrl || colA.hitEffectPrefab != commonTier.hitEffectPrefab)
                    throw new InvalidOperationException("외형 단독 재정의 실패");
                ProjectileRarityVisual.Copy(colA, projB);
                if (animB.runtimeAnimatorController != epicCtrl || colB.hitEffectPrefab != commonTier.hitEffectPrefab)
                    throw new InvalidOperationException("외형 단독 Copy 실패");

                // 5. 피격만 재정의(외형 재정의 없음)
                ReuseProj(projA);
                ReuseProj(projB);
                ProjectileRarityVisual.Apply(projA, hitOnlyData, false);
                if (animA.runtimeAnimatorController != commonCtrl || colA.hitEffectPrefab != uncommonTier.hitEffectPrefab)
                    throw new InvalidOperationException("피격 이펙트 단독 재정의 실패");
                ProjectileRarityVisual.Copy(colA, projB);
                if (animB.runtimeAnimatorController != commonCtrl || colB.hitEffectPrefab != uncommonTier.hitEffectPrefab)
                    throw new InvalidOperationException("피격 이펙트 단독 Copy 실패");

                // 6. 피격 단독 재정의 후 재사용 시 기본값 복구
                ReuseProj(projA);
                if (animA.runtimeAnimatorController != commonCtrl || colA.hitEffectPrefab != commonTier.hitEffectPrefab)
                    throw new InvalidOperationException("피격 이펙트 단독 재정의 후 기본값 복구 실패");

                // 7. 재정의를 쓰지 않는 다른 무기에서 hitEffectPrefab을 건드리지 않는지 확인
                GameObject nonOverrideProj = (GameObject)PrefabUtility.InstantiatePrefab(sourceData.projectilePrefab, preview);
                CollisionObject nonOverrideCol = nonOverrideProj.GetComponent<CollisionObject>();
                nonOverrideCol.hitEffectPrefab = null;
                InitProj(nonOverrideProj);
                ProjectileRarityVisual.Apply(nonOverrideProj, plainData, false);
                nonOverrideCol.Configure(10f, null, 0f, legendaryTier.hitEffectPrefab, CombatModifierSnapshot.Empty);
                ReuseProj(nonOverrideProj);
                if (nonOverrideCol.hitEffectPrefab != legendaryTier.hitEffectPrefab)
                    throw new InvalidOperationException("재정의 미사용 무기에서 hitEffectPrefab이 예기치 않게 초기화됨");
            }
            finally
            {
                Object.DestroyImmediate(legendaryData);
                Object.DestroyImmediate(rareData);
                Object.DestroyImmediate(visualOnlyData);
                Object.DestroyImmediate(hitOnlyData);
                Object.DestroyImmediate(plainData);
            }
        }

        private static void VerifyAmmoHudTierAndShineBehavior(OutlawWeaponData sourceData, OutlawWeapon weapon)
        {
            OutlawWeaponData tierClone = Object.Instantiate(sourceData);
            try
            {
                tierClone.cooldown = 0f;
                tierClone.fireEffectPrefab = null;
                tierClone.fireSound = null;

                Rarity[] sequence =
                {
                    Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Epic, Rarity.Legendary,
                    Rarity.Rare, Rarity.Common, Rarity.Epic, Rarity.Legendary, Rarity.Common
                };

                foreach (Rarity targetRarity in sequence)
                {
                    tierClone.ApplyRarityStats(targetRarity);
                    weapon.Initialize(tierClone);
                    sourceData.TryGetTierConfig(targetRarity, out OutlawTierConfig expectedTier);

                    OutlawAmmoHUD hud = weapon.AmmoHudInstance;
                    if (hud == null || hud.SlotCount != 6)
                        throw new InvalidOperationException($"탄약 HUD 초기화 실패: {targetRarity}");
                    if (hud.GetSlotBulletSprite(0) != expectedTier.ammoFullSprite ||
                        hud.GetSlotBulletSprite(5) != expectedTier.ammoFullSprite)
                        throw new InvalidOperationException($"탄약 HUD 등급 스프라이트 교체 실패: {targetRarity}");
                    bool expectShine = targetRarity == Rarity.Legendary;
                    if (hud.HasShine != expectShine)
                        throw new InvalidOperationException($"탄약 HUD 반짝임 보유 여부 불일치: {targetRarity} (expected={expectShine})");
                }

                // 비전설(Epic)은 4초 경과 후에도 반짝임이 시작되지 않아야 함
                tierClone.ApplyRarityStats(Rarity.Epic);
                weapon.Initialize(tierClone);
                sourceData.TryGetTierConfig(Rarity.Epic, out OutlawTierConfig epicTier);
                weapon.AmmoHudInstance.TickEffects(4.05f);
                if (weapon.AmmoHudInstance.IsShinePlaying ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(0) != epicTier.ammoFullSprite)
                {
                    throw new InvalidOperationException("비전설 등급에서 반짝임이 재생되었습니다.");
                }

                // 전설(Legendary) 반짝임 시작 -> 종료 -> 원래 그림 복구 검증
                tierClone.ApplyRarityStats(Rarity.Legendary);
                weapon.Initialize(tierClone);
                sourceData.TryGetTierConfig(Rarity.Legendary, out OutlawTierConfig legendaryTier);
                OutlawAmmoHUD legendaryHud = weapon.AmmoHudInstance;

                legendaryHud.TickEffects(3.9f);
                if (legendaryHud.IsShinePlaying || legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoFullSprite)
                    throw new InvalidOperationException("전설 반짝임이 4초 이전에 시작되었습니다.");

                legendaryHud.TickEffects(0.11f); // 누적 4.01초 -> 0번 칸 0프레임, 1번 칸은 0.06초 지연으로 아직 기본 그림
                if (!legendaryHud.IsShinePlaying ||
                    legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoShineFrames[0] ||
                    legendaryHud.GetSlotBulletSprite(1) != legendaryTier.ammoFullSprite)
                {
                    throw new InvalidOperationException("전설 반짝임 시작 또는 칸 지연(0.06초) 동작 불일치");
                }

                legendaryHud.TickEffects(1.0f); // 전체 웨이브(5*0.06 + 8*0.05 = 0.70초) 종료 후 원래 그림 복구
                if (legendaryHud.IsShinePlaying ||
                    legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoFullSprite ||
                    legendaryHud.GetSlotBulletSprite(5) != legendaryTier.ammoFullSprite)
                {
                    throw new InvalidOperationException("전설 반짝임 종료 후 원래 그림 복구 실패");
                }

                // 반짝임 재생 중 0번 칸 소모 시 즉시 빈 칸 그림으로 전환되는지 확인
                legendaryHud.TickEffects(4.02f);
                if (!legendaryHud.IsShinePlaying || legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoShineFrames[0])
                    throw new InvalidOperationException("전설 반짝임 2회차 시작 실패");

                legendaryHud.OnAmmoSpent(0, 5, 6);
                if (legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoEmptySprite)
                    throw new InvalidOperationException("반짝임 중 탄 소모 시 즉시 빈 칸 그림으로 전환되지 않음");

                legendaryHud.TickEffects(0.02f);
                if (legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoEmptySprite)
                    throw new InvalidOperationException("소모된 칸에 반짝임이 다시 그려졌습니다.");

                legendaryHud.TickEffects(1.0f);
                if (legendaryHud.IsShinePlaying ||
                    legendaryHud.GetSlotBulletSprite(0) != legendaryTier.ammoEmptySprite ||
                    legendaryHud.GetSlotBulletSprite(1) != legendaryTier.ammoFullSprite)
                {
                    throw new InvalidOperationException("소모 후 반짝임 종료 상태 복구 실패");
                }
            }
            finally
            {
                Object.DestroyImmediate(tierClone);
            }
        }

        private static void VerifyElementAmmoBehavior(OutlawWeaponData sourceData, List<string> results)
        {
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            using var sceneCleanup = new EditorSceneCleanupScope();
            Scene preview = EditorSceneManager.NewPreviewScene();
            OutlawWeaponData data = Object.Instantiate(sourceData);
            try
            {
                data.cooldown = 0f;
                data.fireSound = null;
                data.ApplyRarityStats(Rarity.Common);

                GameObject poolRoot = new GameObject("OutlawElementVerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                typeof(ObjectPoolManager).GetMethod("Awake", privateInstance).Invoke(pool, null);
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = data.projectilePrefab.name, prefab = data.projectilePrefab, size = 16 }
                };
                pool.Initialize();
                foreach (CollisionObject proj in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                {
                    typeof(CollisionObject).GetMethod("Awake", privateInstance).Invoke(proj, null);
                }
                foreach (ProjectileRarityVisual visual in poolRoot.GetComponentsInChildren<ProjectileRarityVisual>(true))
                {
                    typeof(ProjectileRarityVisual).GetMethod("Awake", privateInstance).Invoke(visual, null);
                }

                GameObject ownerObj = new GameObject("OutlawElementVerifyOwner");
                SceneManager.MoveGameObjectToScene(ownerObj, preview);
                PlayerManager mockPlayerManager = ownerObj.AddComponent<PlayerManager>();
                mockPlayerManager.currentPlayerData = ScriptableObject.CreateInstance<Nytherion.Data.ScriptableObjects.Player.PlayerData>();
                mockPlayerManager.currentPlayerData.rangedSpeed = 1f;
                mockPlayerManager.currentPlayerData.projectileSizeMultiplier = 1f;
                mockPlayerManager.currentPlayerData.extraProjectiles = 0f;

                GameObject weaponObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                weaponObj.transform.SetParent(ownerObj.transform, false);
                OutlawWeapon weapon = weaponObj.GetComponent<OutlawWeapon>();
                typeof(OutlawWeapon).GetMethod("Awake", privateInstance).Invoke(weapon, null);
                MethodInfo weaponUpdate = typeof(OutlawWeapon).GetMethod("Update", privateInstance);
                MethodInfo getFireEffect = typeof(OutlawWeapon).GetMethod("GetFireEffectPrefab", privateInstance);

                OutlawElementVisualData elementVisuals = sourceData.elementVisuals;
                sourceData.TryGetTierConfig(Rarity.Common, out OutlawTierConfig commonTier);
                RuntimeAnimatorController commonBulletCtrl = sourceData.rarityProjectileAnimators[(int)Rarity.Common];

                // 1. 속성 없음 -> 기존 등급 외형 유지
                data.traits = new List<EquipmentTrait>();
                weapon.Initialize(data);
                for (int i = 0; i < 6; i++)
                {
                    if (weapon.GetChamberElement(i) != EquipmentTrait.None)
                        throw new InvalidOperationException("속성 없음 상태에서 탄창에 속성이 배정되었습니다.");
                    if (weapon.AmmoHudInstance.GetSlotBulletSprite(i) != commonTier.ammoFullSprite)
                        throw new InvalidOperationException("속성 없음 상태에서 HUD 그림이 기본 등급 그림과 다릅니다.");
                }
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                CollisionObject noneProj = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(p => p.gameObject.activeSelf);
                if (noneProj.GetComponent<Animator>().runtimeAnimatorController != commonBulletCtrl ||
                    noneProj.hitEffectPrefab != commonTier.hitEffectPrefab ||
                    (GameObject)getFireEffect.Invoke(weapon, null) != commonTier.fireEffectPrefab)
                {
                    throw new InvalidOperationException("속성 없음 발사 시 기본 등급 외형 유지 실패");
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);

                // 2. 세 속성(불·얼음·번개) 순환 순서 및 HUD·발사·투사체·피격 외형 확인
                data.traits = new List<EquipmentTrait> { EquipmentTrait.Fire, EquipmentTrait.Ice, EquipmentTrait.Lightning };
                weapon.Initialize(data);
                EquipmentTrait[] expectedOrder =
                {
                    EquipmentTrait.Fire, EquipmentTrait.Ice, EquipmentTrait.Lightning,
                    EquipmentTrait.Fire, EquipmentTrait.Ice, EquipmentTrait.Lightning
                };
                for (int slot = 0; slot < 6; slot++)
                {
                    int bulletIndex = 5 - slot;
                    if (weapon.GetChamberElement(bulletIndex) != expectedOrder[slot])
                        throw new InvalidOperationException($"세 속성 초기 순환 배정 불일치: slot={slot}");
                    elementVisuals.TryGet(expectedOrder[slot], Rarity.Common, out OutlawElementTierVisual expectedVis);
                    if (weapon.AmmoHudInstance.GetSlotBulletSprite(slot) != expectedVis.ammoFullSprite)
                        throw new InvalidOperationException($"세 속성 HUD 초기 칸 그림 불일치: slot={slot}");
                }

                // 첫 두 발(불, 얼음) 발사 검증 + 소모 연출 색 확인
                for (int shot = 0; shot < 2; shot++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                    EquipmentTrait expectedElem = expectedOrder[shot];
                    elementVisuals.TryGet(expectedElem, Rarity.Common, out OutlawElementTierVisual expectedVis);

                    if (weapon.CurrentShotElement != expectedElem)
                        throw new InvalidOperationException($"발사 속성 기록 불일치: shot={shot}");
                    if ((GameObject)getFireEffect.Invoke(weapon, null) != expectedVis.fireEffectPrefab)
                        throw new InvalidOperationException($"발사 이펙트 속성 프리팹 불일치: shot={shot}");

                    CollisionObject firedProj = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(p => p.gameObject.activeSelf);
                    if (firedProj.GetComponent<Animator>().runtimeAnimatorController != expectedVis.projectileAnimator ||
                        firedProj.hitEffectPrefab != expectedVis.hitEffectPrefab)
                    {
                        throw new InvalidOperationException($"발사된 투사체 컨트롤러/피격 프리팹 속성 불일치: shot={shot}");
                    }
                    if (weapon.AmmoHudInstance.GetSlotEffectSprite(shot) != expectedVis.ammoSpendFrames[0])
                        throw new InvalidOperationException($"소모 연출 색 불일치: slot={shot}");

                    ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                }

                // 3. 유휴 장전 취소 시 불변, 완료 시 남은 4발 유지 + 위 2칸(불, 얼음) 순환 배정 및 장전 연출 색 확인
                weapon.TickReload(1.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle)
                    throw new InvalidOperationException("속성탄 유휴 장전 진입 실패");
                weapon.OnGenericChargePressStarted();
                if (weapon.CurrentAmmo != 4 ||
                    weapon.GetChamberElement(3) != EquipmentTrait.Lightning ||
                    weapon.GetChamberElement(2) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(1) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(0) != EquipmentTrait.Lightning)
                {
                    throw new InvalidOperationException("유휴 장전 취소 시 남은 탄 속성 불변 검증 실패");
                }

                weapon.TickReload(1.55f);
                weapon.TickReload(1.15f);
                if (weapon.CurrentAmmo != 6 ||
                    weapon.GetChamberElement(5) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(4) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(3) != EquipmentTrait.Lightning ||
                    weapon.GetChamberElement(2) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(1) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(0) != EquipmentTrait.Lightning)
                {
                    throw new InvalidOperationException("유휴 장전 완료 시 남은 탄 유지 및 신규 탄 순환 배정 실패");
                }
                elementVisuals.TryGet(EquipmentTrait.Fire, Rarity.Common, out OutlawElementTierVisual fireCommon);
                elementVisuals.TryGet(EquipmentTrait.Ice, Rarity.Common, out OutlawElementTierVisual iceCommon);
                if (weapon.AmmoHudInstance.GetSlotEffectSprite(0) != fireCommon.ammoLoadFrames[0] ||
                    weapon.AmmoHudInstance.GetSlotEffectSprite(1) != iceCommon.ammoLoadFrames[0])
                {
                    throw new InvalidOperationException("장전 연출 색이 새로 채운 탄 속성과 일치하지 않음");
                }

                // 4. 속성 획득·상실은 남은 탄에 영향 없고 다음 장전에서 채우는 탄부터 반영
                for (int i = 0; i < 2; i++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                    ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                }
                data.traits = new List<EquipmentTrait> { EquipmentTrait.Holy, EquipmentTrait.Poison };
                if (weapon.GetChamberElement(3) != EquipmentTrait.Lightning ||
                    weapon.GetChamberElement(2) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(1) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(0) != EquipmentTrait.Lightning)
                {
                    throw new InvalidOperationException("보유 속성 변경 직후 남은 탄 속성이 바뀌었습니다.");
                }
                weapon.TickReload(1.55f);
                weapon.TickReload(1.15f);
                if (weapon.GetChamberElement(5) != EquipmentTrait.Holy ||
                    weapon.GetChamberElement(4) != EquipmentTrait.Poison ||
                    weapon.GetChamberElement(3) != EquipmentTrait.Lightning ||
                    weapon.GetChamberElement(2) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(1) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(0) != EquipmentTrait.Lightning)
                {
                    throw new InvalidOperationException("보유 속성 변경 후 다음 장전 반영 검증 실패");
                }

                // 5. 탄창 크기 증감(6 -> 8 -> 3) 시 남은 탄 속성 및 HUD 그림 유지
                for (int i = 0; i < 2; i++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                    ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                }
                // 남은 4발: [3]=Lightning, [2]=Fire, [1]=Ice, [0]=Lightning
                data.magazineSize = 8;
                weaponUpdate.Invoke(weapon, null);
                elementVisuals.TryGet(EquipmentTrait.Lightning, Rarity.Common, out OutlawElementTierVisual lightningCommon);
                if (weapon.CurrentAmmo != 4 || weapon.AmmoHudInstance.SlotCount != 8 ||
                    weapon.GetChamberElement(3) != EquipmentTrait.Lightning ||
                    weapon.GetChamberElement(2) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(1) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(0) != EquipmentTrait.Lightning ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(4) != lightningCommon.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(5) != fireCommon.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(6) != iceCommon.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(7) != lightningCommon.ammoFullSprite)
                {
                    throw new InvalidOperationException("탄창 크기 증가(8칸) 시 남은 탄 속성/HUD 유지 실패");
                }

                data.magazineSize = 3;
                weaponUpdate.Invoke(weapon, null);
                if (weapon.CurrentAmmo != 3 || weapon.AmmoHudInstance.SlotCount != 3 ||
                    weapon.GetChamberElement(2) != EquipmentTrait.Fire ||
                    weapon.GetChamberElement(1) != EquipmentTrait.Ice ||
                    weapon.GetChamberElement(0) != EquipmentTrait.Lightning ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(0) != fireCommon.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(1) != iceCommon.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(2) != lightningCommon.ammoFullSprite)
                {
                    throw new InvalidOperationException("탄창 크기 감소(3칸) 시 남은 탄 속성/HUD 유지 실패");
                }

                // 6. 등급 변경(Common -> Legendary) 시 같은 속성의 새 등급 그림 갱신 및 칸별 반짝임 확인
                data.magazineSize = 6;
                data.traits = new List<EquipmentTrait> { EquipmentTrait.Fire, EquipmentTrait.Ice, EquipmentTrait.Lightning };
                data.ApplyRarityStats(Rarity.Common);
                weapon.Initialize(data);

                data.ApplyRarityStats(Rarity.Legendary);
                weaponUpdate.Invoke(weapon, null);
                elementVisuals.TryGet(EquipmentTrait.Fire, Rarity.Legendary, out OutlawElementTierVisual fireLegendary);
                elementVisuals.TryGet(EquipmentTrait.Ice, Rarity.Legendary, out OutlawElementTierVisual iceLegendary);
                elementVisuals.TryGet(EquipmentTrait.Lightning, Rarity.Legendary, out OutlawElementTierVisual lightningLegendary);

                if (weapon.AmmoHudInstance.GetSlotBulletSprite(0) != fireLegendary.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(1) != iceLegendary.ammoFullSprite ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(2) != lightningLegendary.ammoFullSprite)
                {
                    throw new InvalidOperationException("등급 변경 시 속성별 새 등급 HUD 그림 갱신 실패");
                }

                weapon.AmmoHudInstance.TickEffects(4.01f);
                if (weapon.AmmoHudInstance.GetSlotBulletSprite(0) != fireLegendary.ammoShineFrames[0] ||
                    weapon.AmmoHudInstance.GetSlotBulletSprite(1) != iceLegendary.ammoFullSprite)
                {
                    throw new InvalidOperationException("전설 등급 속성탄 반짝임(0번 칸 Fire) 검증 실패");
                }
                weapon.AmmoHudInstance.TickEffects(0.06f);
                if (weapon.AmmoHudInstance.GetSlotBulletSprite(1) != iceLegendary.ammoShineFrames[0])
                {
                    throw new InvalidOperationException("전설 등급 속성탄 반짝임(1번 칸 Ice) 검증 실패");
                }

                // 7. 풀 재사용 시 이전 속성 컨트롤러/피격 프리팹이 남지 않는지 확인
                data.ApplyRarityStats(Rarity.Common);
                data.traits = new List<EquipmentTrait> { EquipmentTrait.Fire };
                weapon.Initialize(data);
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                CollisionObject fireBullet = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(p => p.gameObject.activeSelf);
                if (fireBullet.GetComponent<Animator>().runtimeAnimatorController != fireCommon.projectileAnimator ||
                    fireBullet.hitEffectPrefab != fireCommon.hitEffectPrefab)
                {
                    throw new InvalidOperationException("풀 재사용 전 Fire 속성 투사체 적용 실패");
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);

                // 풀 전체(16개)를 None으로 다시 발사해 방금 반환한 탄이 재사용되어도 Fire가 남지 않는지 확인
                data.traits = new List<EquipmentTrait>();
                weapon.Initialize(data);
                for (int i = 0; i < 16; i++)
                {
                    if (weapon.CurrentAmmo <= 0)
                    {
                        weapon.TickReload(0.25f);
                        weapon.TickReload(1.15f);
                    }
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                    CollisionObject reused = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(p => p.gameObject.activeSelf);
                    if (reused.GetComponent<Animator>().runtimeAnimatorController != commonBulletCtrl ||
                        reused.hitEffectPrefab != commonTier.hitEffectPrefab)
                    {
                        throw new InvalidOperationException($"풀 재사용 시 이전 속성 잔류 발견 (회차={i})");
                    }
                    ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                }

                typeof(OutlawWeapon).GetMethod("OnDisable", privateInstance).Invoke(weapon, null);
                typeof(OutlawWeapon).GetMethod("OnDestroy", privateInstance).Invoke(weapon, null);
                Object.DestroyImmediate(mockPlayerManager.currentPlayerData);
                results.Add("PASS 시나리오 10(속성탄): 무속성 기본 외형, 3속성 순환, 유휴 장전 유지/취소 불변, 속성 변경 다음 장전 반영, 탄창 증감 유지, 등급 변경·칸별 소모/장전/반짝임 HUD, 투사체 속성 적용 및 풀 재사용 초기화 확인");
            }
            finally
            {
                Object.DestroyImmediate(data);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void ResetWeaponCooldown(WeaponBase weapon)
        {
            FieldInfo field = typeof(WeaponBase).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(weapon, Time.time - 10f);
        }

        private static void ReturnAllActiveProjectiles(GameObject poolRoot, ObjectPoolManager pool, string tag, out int count)
        {
            CollisionObject[] active = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                .Where(p => p.gameObject.activeSelf)
                .ToArray();
            count = active.Length;
            foreach (CollisionObject proj in active)
            {
                pool.ReturnToPool(tag, proj.gameObject);
            }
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

        private static void AssertNoMissingObjectReferences(Object asset)
        {
            if (asset is GameObject go)
            {
                foreach (Component component in go.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                    {
                        throw new InvalidOperationException($"누락된 스크립트 컴포넌트 발견: {go.name}");
                    }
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

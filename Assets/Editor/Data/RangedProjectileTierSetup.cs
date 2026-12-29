using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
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
    /// <summary>
    /// 원거리 무기 7종(잔향·광란·불씨·고드름·부식·숲의 가시·인화 일반/차징)의 등급별 투사체와
    /// 인화 공용 이펙트(차징·발사·차징 발사·피격)를 일괄 적용하고 검증하는 에디터 도구입니다.
    /// </summary>
    [InitializeOnLoad]
    public static class RangedProjectileTierSetup
    {
        private const string SourceRootV6 = @"C:\Users\kyung\Desktop\ArtDrafts\Weapons\ProjectileTiers\V6";
        private const string SourceRootFinal = @"C:\Users\kyung\Desktop\ArtDrafts\Weapons\ProjectileTiers\Final";

        private const string SpriteRoot = "Assets/Nytherion/Art/Combat/Projectiles/Sprites/RangedTiers";
        private const string AnimationRoot = "Assets/Nytherion/Art/Combat/VFX/Animations/RangedTiers";
        private const string IcicleBaseControllerPath = "Assets/Nytherion/Art/Combat/VFX/Animations/Icicle/Icicle.controller";

        private const string IgnitionFxSpriteRoot = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Ignition/Tiered";
        private const string IgnitionFxAnimRoot = AnimationRoot + "/IgnitionFX";
        private const string IgnitionDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Ignition.asset";
        private const string EmberHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/EmberHit.prefab";
        private const string IgnitionChargingPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/IgnitionCharging.prefab";
        private const string IgnitionMuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/IgnitionMuzzleFlash.prefab";
        private const string IgnitionChargedFlashPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/IgnitionChargedFlash.prefab";
        private const string IgnitionHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/IgnitionHitVFX.prefab";

        private const string OutputDir = "output/ranged-projectile-tiers";
        private const string RequestFile = OutputDir + "/setup.request";

        private const int DefaultFrameCount = 8;
        private const float FxPixelsPerUnit = 32f;

        private static readonly Vector2 CorrosionColliderOffset = new Vector2(0.21f, 0.02f);
        private static readonly Vector2 CorrosionColliderSize = new Vector2(0.45f, 0.6f);

        private static readonly (Rarity rarity, string suffix)[] TierSpecs =
        {
            (Rarity.Common, "Common"),
            (Rarity.Uncommon, "Uncommon"),
            (Rarity.Rare, "Rare"),
            (Rarity.Epic, "Epic"),
            (Rarity.Legendary, "Legendary")
        };

        private readonly struct WeaponProjectileSpec
        {
            public readonly string WeaponKey;
            public readonly string AssetPrefix;
            public readonly string DisplayName;
            public readonly string SourceFolder;
            public readonly string WeaponDataPath;
            public readonly string PrefabPath;
            public readonly int CellWidth;
            public readonly int CellHeight;
            public readonly float ExpectedPrefabScale;
            public readonly float PixelsPerUnit;
            public readonly float PivotXPixel;
            public readonly float PivotYPixel;
            public readonly float FrameDuration;
            public readonly bool IsChargedSlot;
            public readonly string BaseOverrideControllerPath;
            public readonly bool ApplyCorrosionFix;
            public readonly bool EnableAlignHitEffect;

            public WeaponProjectileSpec(
                string weaponKey,
                string displayName,
                string sourceFolder,
                float expectedPrefabScale,
                float pixelsPerUnit,
                float pivotXPixel,
                float frameDuration,
                int cellWidth = 64,
                int cellHeight = 40,
                float pivotYPixel = 19.5f,
                string assetPrefix = null,
                string prefabName = null,
                bool isChargedSlot = false,
                string baseOverrideControllerPath = null,
                bool applyCorrosionFix = false,
                bool enableAlignHitEffect = false)
            {
                WeaponKey = weaponKey;
                AssetPrefix = string.IsNullOrEmpty(assetPrefix) ? $"{weaponKey}Proj" : assetPrefix;
                DisplayName = displayName;
                SourceFolder = sourceFolder;
                WeaponDataPath = $"Assets/Nytherion/Data/ScriptableObjects/Weapons/{weaponKey}.asset";
                string resolvedPrefab = string.IsNullOrEmpty(prefabName) ? AssetPrefix : prefabName;
                PrefabPath = $"Assets/Prefabs/Gameplay/Combat/Proj/{resolvedPrefab}.prefab";
                CellWidth = cellWidth;
                CellHeight = cellHeight;
                ExpectedPrefabScale = expectedPrefabScale;
                PixelsPerUnit = pixelsPerUnit;
                PivotXPixel = pivotXPixel;
                PivotYPixel = pivotYPixel;
                FrameDuration = frameDuration;
                IsChargedSlot = isChargedSlot;
                BaseOverrideControllerPath = baseOverrideControllerPath;
                ApplyCorrosionFix = applyCorrosionFix;
                EnableAlignHitEffect = enableAlignHitEffect;
            }

            public Vector2 NormalizedPivot => new Vector2(PivotXPixel / CellWidth, PivotYPixel / CellHeight);
            public bool UsesOverrideController => !string.IsNullOrEmpty(BaseOverrideControllerPath);
        }

        private readonly struct IgnitionFxSpec
        {
            public readonly string Name;
            public readonly string SourceFileName;
            public readonly string PrefabPath;
            public readonly int CellWidth;
            public readonly int CellHeight;
            public readonly int FrameCount;
            public readonly float FrameDuration;
            public readonly float PivotXPixel;
            public readonly float PivotYPixel;
            public readonly float TargetScale;
            public readonly bool Loop;
            public readonly string EndEventMethod;

            public IgnitionFxSpec(
                string name,
                string sourceFileName,
                string prefabPath,
                int cellWidth,
                int cellHeight,
                int frameCount,
                float frameDuration,
                float pivotXPixel,
                float pivotYPixel,
                float targetScale,
                bool loop,
                string endEventMethod = null)
            {
                Name = name;
                SourceFileName = sourceFileName;
                PrefabPath = prefabPath;
                CellWidth = cellWidth;
                CellHeight = cellHeight;
                FrameCount = frameCount;
                FrameDuration = frameDuration;
                PivotXPixel = pivotXPixel;
                PivotYPixel = pivotYPixel;
                TargetScale = targetScale;
                Loop = loop;
                EndEventMethod = endEventMethod;
            }

            public Vector2 NormalizedPivot => new Vector2(PivotXPixel / CellWidth, PivotYPixel / CellHeight);
        }

        // 원거리 무기 등급별 투사체 명세 표
        private static readonly WeaponProjectileSpec[] WeaponSpecs =
        {
            new WeaponProjectileSpec("Afterglow", "잔향", Path.Combine(SourceRootV6, "Afterglow"), 1f, 32f, 32.5f, 0.0625f),
            new WeaponProjectileSpec("Frenzy", "광란", Path.Combine(SourceRootV6, "Frenzy"), 0.4f, 12.8f, 55f, 0.06f),
            new WeaponProjectileSpec("Ember", "불씨", Path.Combine(SourceRootV6, "Ember"), 0.65f, 20.8f, 49f, 0.06f),
            new WeaponProjectileSpec("Icicle", "고드름", Path.Combine(SourceRootV6, "Icicle"), 1f, 32f, 53f, 0.06f,
                baseOverrideControllerPath: IcicleBaseControllerPath),
            new WeaponProjectileSpec("Corrosion", "부식", Path.Combine(SourceRootV6, "Corrosion"), 0.75f, 24f, 50f, 0.06f,
                applyCorrosionFix: true),
            new WeaponProjectileSpec("ForestThorn", "숲의 가시", Path.Combine(SourceRootFinal, "ForestThorn"), 1f, 32f, 56f, 0.06f),
            new WeaponProjectileSpec("Ignition", "인화(일반)", Path.Combine(SourceRootFinal, "Ignition"), 0.75f, 24f, 52f, 0.06f,
                enableAlignHitEffect: true),
            new WeaponProjectileSpec("Ignition", "인화(차징)", Path.Combine(SourceRootFinal, "IgnitionFX"), 0.75f, 24f, 81f, 0.06f,
                cellWidth: 96, cellHeight: 64, pivotYPixel: 31.5f,
                assetPrefix: "IgnitionChargedProj", prefabName: "IgnitionChargedProj",
                isChargedSlot: true, enableAlignHitEffect: true)
        };

        private static readonly IgnitionFxSpec IgnitionChargingSpec = new IgnitionFxSpec(
            "IgnitionCharging", "IgnitionCharging.png", IgnitionChargingPrefabPath,
            48, 48, 8, 0.0667f, 24f, 23.5f, 0.75f, loop: true);

        private static readonly IgnitionFxSpec IgnitionMuzzleSpec = new IgnitionFxSpec(
            "IgnitionMuzzleFlash", "IgnitionMuzzleFlash.png", IgnitionMuzzlePrefabPath,
            64, 48, 6, 0.05f, 11f, 23.5f, 0.75f, loop: false, endEventMethod: nameof(SpriteMuzzleFlashEffect.AnimationFinished));

        private static readonly IgnitionFxSpec IgnitionChargedFlashSpec = new IgnitionFxSpec(
            "IgnitionChargedFlash", "IgnitionChargedFlash.png", IgnitionChargedFlashPrefabPath,
            88, 64, 8, 0.045f, 15f, 31.5f, 0.75f, loop: false, endEventMethod: nameof(SpriteMuzzleFlashEffect.AnimationFinished));

        private static readonly IgnitionFxSpec IgnitionHitSpec = new IgnitionFxSpec(
            "IgnitionHit", "IgnitionHit.png", IgnitionHitPrefabPath,
            64, 48, 6, 0.055f, 37f, 23.5f, 0.75f, loop: false, endEventMethod: nameof(PooledVFXAnimationEvent.AnimationFinished));

        static RangedProjectileTierSetup() => EditorApplication.update += ProcessRequest;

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
                else if (request == "apply")
                {
                    ApplyAll();
                }
                else
                {
                    ApplyAll();
                    VerifyAll();
                }
            }
            catch (Exception error)
            {
                string targetLog = request == "verify" || File.Exists(OutputDir + "/setup.txt")
                    ? OutputDir + "/verification.txt"
                    : OutputDir + "/setup.txt";
                File.WriteAllText(targetLog, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Weapons/원거리 7종 등급별 투사체 및 인화 이펙트 적용")]
        public static void ApplyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            EnsureFolder(SpriteRoot);
            EnsureFolder(AnimationRoot);

            List<string> lines = new List<string>();
            for (int i = 0; i < WeaponSpecs.Length; i++)
            {
                ApplyWeapon(WeaponSpecs[i], copyFromSource: true);
                lines.Add($"PASS {WeaponSpecs[i].AssetPrefix}({WeaponSpecs[i].DisplayName}) 등급별 투사체 5종 적용 완료");
            }

            ApplyIgnitionEffects(copyFromSource: true);
            lines.Add("PASS Ignition 공용 이펙트 4종(차징·발사·차징 발사·피격) 적용 완료");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = string.Join("\n", lines) + "\n";
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[RangedProjectileTierSetup] " + summary);
        }

        /// <summary>
        /// 기존 개별 무기 Setup(예: EmberWeaponSetup) 재실행 후 등급별 투사체가 이미 적용되어 있다면
        /// 옛 투사체로 되돌아가지 않도록 해당 무기의 등급별 투사체 연결을 복구합니다.
        /// </summary>
        public static void ReapplyIfTierAssetsExist(string weaponKey)
        {
            bool applied = false;
            for (int i = 0; i < WeaponSpecs.Length; i++)
            {
                WeaponProjectileSpec spec = WeaponSpecs[i];
                if (!string.Equals(spec.WeaponKey, weaponKey, StringComparison.Ordinal)) continue;
                string commonSpritePath = GetSpriteAssetPath(spec, TierSpecs[0].suffix);
                if (!File.Exists(commonSpritePath)) continue;

                ApplyWeapon(spec, copyFromSource: false);
                applied = true;
            }

            if (applied)
            {
                AssetDatabase.SaveAssets();
            }
        }

        private static void ApplyWeapon(WeaponProjectileSpec spec, bool copyFromSource)
        {
            string spriteFolder = $"{SpriteRoot}/{spec.WeaponKey}";
            string animFolder = $"{AnimationRoot}/{spec.WeaponKey}";
            EnsureFolder(spriteFolder);
            EnsureFolder(animFolder);

            WeaponData weaponData = AssetDatabase.LoadAssetAtPath<WeaponData>(spec.WeaponDataPath);
            if (weaponData == null)
            {
                throw new InvalidOperationException($"WeaponData를 찾을 수 없습니다: {spec.WeaponDataPath}");
            }

            AnimatorController baseIcicleController = null;
            AnimationClip originalStartClip = null;
            AnimationClip originalRepeatClip = null;
            if (spec.UsesOverrideController)
            {
                baseIcicleController = AssetDatabase.LoadAssetAtPath<AnimatorController>(spec.BaseOverrideControllerPath);
                if (baseIcicleController == null)
                {
                    throw new InvalidOperationException($"원본 컨트롤러를 찾을 수 없습니다: {spec.BaseOverrideControllerPath}");
                }

                originalStartClip = FindStateClip(baseIcicleController, "Start");
                originalRepeatClip = FindStateClip(baseIcicleController, "Repeat");
                AnimationClip originalHitClip = FindStateClip(baseIcicleController, "Hit");
                if (originalStartClip == null || originalRepeatClip == null || originalHitClip == null)
                {
                    throw new InvalidOperationException("Icicle.controller의 Start/Repeat/Hit 클립을 모두 찾지 못했습니다.");
                }
            }

            RuntimeAnimatorController[] tierControllers = new RuntimeAnimatorController[TierSpecs.Length];
            Sprite commonFirstFrame = null;

            for (int t = 0; t < TierSpecs.Length; t++)
            {
                var tier = TierSpecs[t];
                string destSpritePath = GetSpriteAssetPath(spec, tier.suffix);

                if (copyFromSource)
                {
                    string srcPngPath = Path.Combine(spec.SourceFolder, $"{spec.AssetPrefix}_{tier.suffix}.png");
                    CopyFileIfChanged(srcPngPath, destSpritePath);
                }

                Sprite[] frames = ImportSheet(
                    destSpritePath,
                    spec.CellWidth,
                    spec.CellHeight,
                    DefaultFrameCount,
                    spec.PixelsPerUnit,
                    spec.NormalizedPivot);

                if (t == 0)
                {
                    commonFirstFrame = frames[0];
                }

                if (spec.UsesOverrideController)
                {
                    string repeatClipName = $"{spec.AssetPrefix}_{tier.suffix}_Repeat";
                    string repeatClipPath = $"{animFolder}/{repeatClipName}.anim";
                    AnimationClip repeatClip = CreateOrUpdateClip(
                        repeatClipPath, repeatClipName, frames, spec.FrameDuration, loop: true, endEventMethod: null);

                    string startClipName = $"{spec.AssetPrefix}_{tier.suffix}_Start";
                    string startClipPath = $"{animFolder}/{startClipName}.anim";
                    AnimationClip startClip = CreateOrUpdateStartClipFromOriginal(startClipPath, startClipName, originalStartClip, frames);

                    string overridePath = $"{animFolder}/{spec.AssetPrefix}_{tier.suffix}.overrideController";
                    tierControllers[t] = CreateOrUpdateOverrideController(
                        overridePath,
                        $"{spec.AssetPrefix}_{tier.suffix}",
                        baseIcicleController,
                        originalStartClip,
                        startClip,
                        originalRepeatClip,
                        repeatClip);
                }
                else
                {
                    string baseName = $"{spec.AssetPrefix}_{tier.suffix}";
                    string clipPath = $"{animFolder}/{baseName}.anim";
                    string controllerPath = $"{animFolder}/{baseName}.controller";
                    AnimationClip loopClip = CreateOrUpdateClip(
                        clipPath, baseName, frames, spec.FrameDuration, loop: true, endEventMethod: null);
                    tierControllers[t] = CreateOrUpdateSingleStateController(controllerPath, baseName, loopClip);
                }
            }

            if (spec.IsChargedSlot)
            {
                weaponData.rarityChargedProjectileAnimators = tierControllers;
            }
            else
            {
                weaponData.rarityProjectileAnimators = tierControllers;
            }

            EditorUtility.SetDirty(weaponData);
            AssetDatabase.SaveAssetIfDirty(weaponData);

            UpdateProjectilePrefab(spec, commonFirstFrame, tierControllers[0]);
        }

        private static void ApplyIgnitionEffects(bool copyFromSource)
        {
            EnsureFolder(IgnitionFxSpriteRoot);
            EnsureFolder(IgnitionFxAnimRoot);

            string fxSourceFolder = Path.Combine(SourceRootFinal, "IgnitionFX");

            // 1. IgnitionCharging (자식 Visual에 SpriteRenderer, 루트에 Animator)
            Sprite[] chargingFrames = ImportIgnitionFxSheet(fxSourceFolder, IgnitionChargingSpec, copyFromSource);
            AnimationClip chargingClip = CreateOrUpdateClip(
                $"{IgnitionFxAnimRoot}/{IgnitionChargingSpec.Name}.anim",
                IgnitionChargingSpec.Name,
                chargingFrames,
                IgnitionChargingSpec.FrameDuration,
                loop: true,
                endEventMethod: null,
                spriteTargetPath: "Visual");
            AnimatorController chargingController = CreateOrUpdateSingleStateController(
                $"{IgnitionFxAnimRoot}/{IgnitionChargingSpec.Name}.controller",
                IgnitionChargingSpec.Name,
                chargingClip);

            UpdatePrefabContents(IgnitionChargingPrefabPath, root =>
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    throw new InvalidOperationException("IgnitionCharging 프리팹에 Visual 자식이 없습니다.");
                }

                SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
                if (renderer == null)
                {
                    throw new InvalidOperationException("IgnitionCharging/Visual에 SpriteRenderer가 없습니다.");
                }

                Animator animator = root.GetComponent<Animator>();
                if (animator == null)
                {
                    throw new InvalidOperationException("IgnitionCharging 루트에 Animator가 없습니다.");
                }
                animator.runtimeAnimatorController = chargingController;
                animator.enabled = true;
                EditorUtility.SetDirty(animator);

                AssignSpriteSerialized(renderer, GetFxSpriteAssetPath(IgnitionChargingSpec), chargingFrames[0]);
            });

            // 2. IgnitionMuzzleFlash (1회 재생, 배율 0.6 -> 0.75, muzzleOffset (-0.3, 0, 0) 유지, preserveVerticalOrientation 켬)
            Sprite[] muzzleFrames = ImportIgnitionFxSheet(fxSourceFolder, IgnitionMuzzleSpec, copyFromSource);
            AnimationClip muzzleClip = CreateOrUpdateClip(
                $"{IgnitionFxAnimRoot}/{IgnitionMuzzleSpec.Name}.anim",
                IgnitionMuzzleSpec.Name,
                muzzleFrames,
                IgnitionMuzzleSpec.FrameDuration,
                loop: false,
                endEventMethod: IgnitionMuzzleSpec.EndEventMethod);
            AnimatorController muzzleController = CreateOrUpdateSingleStateController(
                $"{IgnitionFxAnimRoot}/{IgnitionMuzzleSpec.Name}.controller",
                IgnitionMuzzleSpec.Name,
                muzzleClip);

            UpdatePrefabContents(IgnitionMuzzlePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * IgnitionMuzzleSpec.TargetScale;

                Animator animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = muzzleController;
                animator.enabled = false;
                EditorUtility.SetDirty(animator);

                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                AssignSpriteSerialized(renderer, GetFxSpriteAssetPath(IgnitionMuzzleSpec), muzzleFrames[0]);

                SpriteMuzzleFlashEffect flash = root.GetComponent<SpriteMuzzleFlashEffect>();
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("animationClip").objectReferenceValue = muzzleClip;
                so.FindProperty("muzzleOffset").vector3Value = new Vector3(-0.3f, 0f, 0f);
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flash);
            });

            // 3. IgnitionChargedFlash (1회 재생, 배율 0.68 -> 0.75, muzzleOffset (-0.25, 0.01, 0), preserveVerticalOrientation 켬)
            Sprite[] chargedFlashFrames = ImportIgnitionFxSheet(fxSourceFolder, IgnitionChargedFlashSpec, copyFromSource);
            AnimationClip chargedFlashClip = CreateOrUpdateClip(
                $"{IgnitionFxAnimRoot}/{IgnitionChargedFlashSpec.Name}.anim",
                IgnitionChargedFlashSpec.Name,
                chargedFlashFrames,
                IgnitionChargedFlashSpec.FrameDuration,
                loop: false,
                endEventMethod: IgnitionChargedFlashSpec.EndEventMethod);
            AnimatorController chargedFlashController = CreateOrUpdateSingleStateController(
                $"{IgnitionFxAnimRoot}/{IgnitionChargedFlashSpec.Name}.controller",
                IgnitionChargedFlashSpec.Name,
                chargedFlashClip);

            UpdatePrefabContents(IgnitionChargedFlashPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * IgnitionChargedFlashSpec.TargetScale;

                Animator animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = chargedFlashController;
                animator.enabled = false;
                EditorUtility.SetDirty(animator);

                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                AssignSpriteSerialized(renderer, GetFxSpriteAssetPath(IgnitionChargedFlashSpec), chargedFlashFrames[0]);

                SpriteMuzzleFlashEffect flash = root.GetComponent<SpriteMuzzleFlashEffect>();
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("animationClip").objectReferenceValue = chargedFlashClip;
                so.FindProperty("muzzleOffset").vector3Value = new Vector3(-0.25f, 0.01f, 0f);
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(flash);
            });

            // 4. IgnitionHitVFX (신규 프리팹, EmberHit 참고, useUprightTravelDirection 켬, poolTag="IgnitionHitVFX")
            Sprite[] hitFrames = ImportIgnitionFxSheet(fxSourceFolder, IgnitionHitSpec, copyFromSource);
            AnimationClip hitClip = CreateOrUpdateClip(
                $"{IgnitionFxAnimRoot}/{IgnitionHitSpec.Name}.anim",
                IgnitionHitSpec.Name,
                hitFrames,
                IgnitionHitSpec.FrameDuration,
                loop: false,
                endEventMethod: IgnitionHitSpec.EndEventMethod);
            AnimatorController hitController = CreateOrUpdateSingleStateController(
                $"{IgnitionFxAnimRoot}/{IgnitionHitSpec.Name}.controller",
                IgnitionHitSpec.Name,
                hitClip);

            Material spriteMaterial = null;
            GameObject emberHitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EmberHitPrefabPath);
            if (emberHitPrefab != null && emberHitPrefab.TryGetComponent(out SpriteRenderer emberHitRenderer))
            {
                spriteMaterial = emberHitRenderer.sharedMaterial;
            }
            if (spriteMaterial == null)
            {
                spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            }

            GameObject hitPrefab = CreateOrUpdatePrefab(IgnitionHitPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * IgnitionHitSpec.TargetScale;

                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sharedMaterial = spriteMaterial;
                renderer.color = Color.white;
                renderer.flipX = false;
                renderer.flipY = false;
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
                AssignSpriteSerialized(renderer, GetFxSpriteAssetPath(IgnitionHitSpec), hitFrames[0]);

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = hitController;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.enabled = true;
                EditorUtility.SetDirty(animator);

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "IgnitionHitVFX";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = true;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pooled);
            });

            WeaponData ignitionData = AssetDatabase.LoadAssetAtPath<WeaponData>(IgnitionDataPath);
            if (ignitionData == null)
            {
                throw new InvalidOperationException("Ignition.asset을 찾을 수 없습니다.");
            }
            ignitionData.hitEffectPrefab = hitPrefab;
            EditorUtility.SetDirty(ignitionData);
            AssetDatabase.SaveAssetIfDirty(ignitionData);
        }

        private static Sprite[] ImportIgnitionFxSheet(string sourceFolder, IgnitionFxSpec spec, bool copyFromSource)
        {
            string destPath = GetFxSpriteAssetPath(spec);
            if (copyFromSource)
            {
                CopyFileIfChanged(Path.Combine(sourceFolder, spec.SourceFileName), destPath);
            }

            return ImportSheet(
                destPath,
                spec.CellWidth,
                spec.CellHeight,
                spec.FrameCount,
                FxPixelsPerUnit,
                spec.NormalizedPivot);
        }

        private static void CopyFileIfChanged(string sourcePath, string destAssetPath)
        {
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException("원본 PNG를 찾을 수 없습니다.", sourcePath);
            }

            string fullDestPath = Path.GetFullPath(destAssetPath);
            string destDir = Path.GetDirectoryName(fullDestPath);
            if (!string.IsNullOrEmpty(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            byte[] srcBytes = File.ReadAllBytes(sourcePath);
            if (File.Exists(fullDestPath))
            {
                byte[] existingBytes = File.ReadAllBytes(fullDestPath);
                if (existingBytes.Length == srcBytes.Length && existingBytes.SequenceEqual(srcBytes))
                {
                    return;
                }
            }

            File.WriteAllBytes(fullDestPath, srcBytes);
        }

        private static Sprite[] ImportSheet(
            string assetPath,
            int cellWidth,
            int cellHeight,
            int expectedFrameCount,
            float pixelsPerUnit,
            Vector2 normalizedPivot)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("TextureImporter를 찾을 수 없습니다: " + assetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            int expectedWidth = cellWidth * expectedFrameCount;
            if (texture == null || texture.width != expectedWidth || texture.height != cellHeight)
            {
                throw new InvalidOperationException(
                    $"스프라이트 시트 크기가 {expectedWidth}x{cellHeight}가 아닙니다: {assetPath} ({texture?.width}x{texture?.height})");
            }

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects() ?? Array.Empty<SpriteRect>();
            SpriteRect[] rects = new SpriteRect[expectedFrameCount];
            string prefix = Path.GetFileNameWithoutExtension(assetPath);

            for (int i = 0; i < expectedFrameCount; i++)
            {
                Rect rect = new Rect(i * cellWidth, 0f, cellWidth, cellHeight);
                SpriteRect existing = previous.FirstOrDefault(entry => entry.rect == rect);
                string frameName = existing != null && !string.IsNullOrEmpty(existing.name)
                    ? existing.name
                    : $"{prefix}_{i}";
                GUID spriteId = existing != null && !existing.spriteID.Empty()
                    ? existing.spriteID
                    : GUID.Generate();

                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = rect,
                    alignment = SpriteAlignment.Custom,
                    pivot = normalizedPivot,
                    spriteID = spriteId
                };
            }

            provider.SetSpriteRects(rects);
            ISpriteNameFileIdDataProvider nameFileIdProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                nameFileIdProvider.SetNameFileIdPairs(
                    rects.Select(entry => new SpriteNameFileIdPair(entry.name, entry.spriteID)));
            }

            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] loaded = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.rect.x)
                .ToArray();
            if (loaded.Length != expectedFrameCount)
            {
                throw new InvalidOperationException($"{assetPath} 슬라이스 수 불일치: {loaded.Length} != {expectedFrameCount}");
            }

            return loaded;
        }

        private static AnimationClip CreateOrUpdateClip(
            string clipPath,
            string clipName,
            Sprite[] frames,
            float frameDuration,
            bool loop,
            string endEventMethod,
            string spriteTargetPath = "")
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            float fps = 1f / frameDuration;
            float totalDuration = frames.Length * frameDuration;
            clip.ClearCurves();
            clip.frameRate = fps;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i * frameDuration,
                    value = frames[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(spriteTargetPath ?? string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = totalDuration;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (!loop && !string.IsNullOrEmpty(endEventMethod))
            {
                AnimationUtility.SetAnimationEvents(clip, new[]
                {
                    new AnimationEvent
                    {
                        time = totalDuration,
                        functionName = endEventMethod
                    }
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

        private static AnimationClip CreateOrUpdateStartClipFromOriginal(
            string clipPath,
            string clipName,
            AnimationClip originalStartClip,
            Sprite[] tierFrames)
        {
            EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            ObjectReferenceKeyframe[] originalKeys = AnimationUtility.GetObjectReferenceCurve(originalStartClip, spriteBinding);
            if (originalKeys == null || originalKeys.Length == 0)
            {
                throw new InvalidOperationException("원본 Icicle Start 클립에 스프라이트 키프레임이 없습니다.");
            }

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.ClearCurves();
            clip.frameRate = originalStartClip.frameRate;
            clip.wrapMode = originalStartClip.wrapMode;

            ObjectReferenceKeyframe[] newKeys = new ObjectReferenceKeyframe[originalKeys.Length];
            for (int i = 0; i < originalKeys.Length; i++)
            {
                newKeys[i] = new ObjectReferenceKeyframe
                {
                    time = originalKeys[i].time,
                    value = tierFrames[Mathf.Min(i, tierFrames.Length - 1)]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, newKeys);

            AnimationClipSettings originalSettings = AnimationUtility.GetAnimationClipSettings(originalStartClip);
            AnimationClipSettings newSettings = AnimationUtility.GetAnimationClipSettings(clip);
            newSettings.loopTime = originalSettings.loopTime;
            newSettings.startTime = originalSettings.startTime;
            newSettings.stopTime = originalSettings.stopTime;
            AnimationUtility.SetAnimationClipSettings(clip, newSettings);

            AnimationEvent[] originalEvents = AnimationUtility.GetAnimationEvents(originalStartClip);
            AnimationEvent[] clonedEvents = originalEvents.Select(ev => new AnimationEvent
            {
                time = ev.time,
                functionName = ev.functionName,
                stringParameter = ev.stringParameter,
                floatParameter = ev.floatParameter,
                intParameter = ev.intParameter,
                objectReferenceParameter = ev.objectReferenceParameter,
                messageOptions = ev.messageOptions
            }).ToArray();
            AnimationUtility.SetAnimationEvents(clip, clonedEvents);

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            return clip;
        }

        private static AnimatorController CreateOrUpdateSingleStateController(
            string controllerPath,
            string stateName,
            AnimationClip clip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == stateName)
                ?? stateMachine.states.Select(entry => entry.state).FirstOrDefault()
                ?? stateMachine.AddState(stateName);
            state.name = stateName;
            state.motion = clip;
            state.speed = 1f;
            stateMachine.defaultState = state;

            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static AnimatorOverrideController CreateOrUpdateOverrideController(
            string controllerPath,
            string controllerName,
            RuntimeAnimatorController baseController,
            AnimationClip originalStartClip,
            AnimationClip overrideStartClip,
            AnimationClip originalRepeatClip,
            AnimationClip overrideRepeatClip)
        {
            AnimatorOverrideController overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(controllerPath);
            if (overrideController == null)
            {
                overrideController = new AnimatorOverrideController(baseController) { name = controllerName };
                AssetDatabase.CreateAsset(overrideController, controllerPath);
            }
            else if (overrideController.runtimeAnimatorController != baseController)
            {
                overrideController.runtimeAnimatorController = baseController;
            }

            overrideController[originalStartClip] = overrideStartClip;
            overrideController[originalRepeatClip] = overrideRepeatClip;

            EditorUtility.SetDirty(overrideController);
            AssetDatabase.SaveAssetIfDirty(overrideController);
            return overrideController;
        }

        private static void UpdateProjectilePrefab(
            WeaponProjectileSpec spec,
            Sprite commonFirstFrame,
            RuntimeAnimatorController commonController)
        {
            UpdatePrefabContents(spec.PrefabPath, root =>
            {
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                if (renderer == null)
                {
                    throw new InvalidOperationException($"SpriteRenderer 누락: {spec.PrefabPath}");
                }

                Animator animator = root.GetComponent<Animator>();
                if (animator == null)
                {
                    animator = root.AddComponent<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.applyRootMotion = false;
                }
                animator.enabled = true;
                animator.runtimeAnimatorController = commonController;
                EditorUtility.SetDirty(animator);

                AssignSpriteSerialized(renderer, GetSpriteAssetPath(spec, TierSpecs[0].suffix), commonFirstFrame);

                if (root.GetComponent<ProjectileRarityVisual>() == null)
                {
                    root.AddComponent<ProjectileRarityVisual>();
                }

                if (spec.ApplyCorrosionFix)
                {
                    PoisonProj poisonProj = root.GetComponent<PoisonProj>();
                    if (poisonProj == null)
                    {
                        throw new InvalidOperationException("CorrosionProj에 PoisonProj 컴포넌트가 없습니다.");
                    }

                    SerializedObject poisonSo = new SerializedObject(poisonProj);
                    poisonSo.FindProperty("spriteRotationOffset").floatValue = 0f;
                    poisonSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(poisonProj);

                    BoxCollider2D boxCollider = root.GetComponent<BoxCollider2D>();
                    if (boxCollider == null)
                    {
                        throw new InvalidOperationException("CorrosionProj에 BoxCollider2D가 없습니다.");
                    }

                    boxCollider.offset = CorrosionColliderOffset;
                    boxCollider.size = CorrosionColliderSize;
                    EditorUtility.SetDirty(boxCollider);
                }

                if (spec.EnableAlignHitEffect)
                {
                    CollisionObject collision = root.GetComponent<CollisionObject>();
                    if (collision == null)
                    {
                        throw new InvalidOperationException($"CollisionObject 누락: {spec.PrefabPath}");
                    }

                    SerializedObject collisionSo = new SerializedObject(collision);
                    collisionSo.FindProperty("alignHitEffectToIncomingDirection").boolValue = true;
                    collisionSo.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(collision);
                }
            });
        }

        private static void AssignSpriteSerialized(SpriteRenderer renderer, string spriteAssetPath, Sprite fallback)
        {
            Sprite resolved = AssetDatabase.LoadAllAssetsAtPath(spriteAssetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .FirstOrDefault() ?? fallback;

            SerializedObject rendererSo = new SerializedObject(renderer);
            rendererSo.Update();
            SerializedProperty spriteProp = rendererSo.FindProperty("m_Sprite");
            if (spriteProp != null)
            {
                spriteProp.objectReferenceValue = resolved;
                rendererSo.ApplyModifiedPropertiesWithoutUndo();
            }
            renderer.sprite = resolved;
            EditorUtility.SetDirty(renderer);
        }

        private static void UpdatePrefabContents(string prefabPath, Action<GameObject> configure)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
            {
                throw new InvalidOperationException("프리팹을 찾을 수 없습니다: " + prefabPath);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                configure(root);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                if (!success)
                {
                    throw new InvalidOperationException("프리팹 저장 실패: " + prefabPath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static GameObject CreateOrUpdatePrefab(string path, Action<GameObject> configure)
        {
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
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
                    if (!success || prefab == null)
                    {
                        throw new InvalidOperationException("프리팹 생성 실패: " + path);
                    }
                    return prefab;
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            UpdatePrefabContents(path, configure);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            return comp != null ? comp : target.AddComponent<T>();
        }

        [MenuItem("Tools/Nytherion/Weapons/원거리 7종 등급별 투사체 및 인화 이펙트 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 검증해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            List<string> results = new List<string>();
            EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");

            AnimatorController originalIcicleController = AssetDatabase.LoadAssetAtPath<AnimatorController>(IcicleBaseControllerPath);
            AnimationClip originalIcicleStart = FindStateClip(originalIcicleController, "Start");
            AnimationClip originalIcicleRepeat = FindStateClip(originalIcicleController, "Repeat");
            AnimationClip originalIcicleHit = FindStateClip(originalIcicleController, "Hit");

            if (originalIcicleController == null || originalIcicleStart == null ||
                originalIcicleRepeat == null || originalIcicleHit == null)
            {
                throw new InvalidOperationException("원본 Icicle.controller 또는 Start/Repeat/Hit 클립 누락");
            }

            AnimationEvent originalLaunchEvent = AnimationUtility.GetAnimationEvents(originalIcicleStart)
                .FirstOrDefault(e => e.functionName == nameof(IcicleProj.LaunchProjectile));
            AnimationEvent originalFinishHitEvent = AnimationUtility.GetAnimationEvents(originalIcicleHit)
                .FirstOrDefault(e => e.functionName == nameof(IcicleProj.FinishHit));
            if (originalLaunchEvent == null || originalFinishHitEvent == null)
            {
                throw new InvalidOperationException("원본 Icicle 클립에 LaunchProjectile 또는 FinishHit 이벤트가 없습니다.");
            }

            for (int w = 0; w < WeaponSpecs.Length; w++)
            {
                WeaponProjectileSpec spec = WeaponSpecs[w];
                WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(spec.WeaponDataPath);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(spec.PrefabPath);
                if (data == null || prefab == null)
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: WeaponData 또는 프리팹 누락");
                }

                if (spec.IsChargedSlot)
                {
                    if (data.chargedProjectilePrefab == null)
                    {
                        throw new InvalidOperationException($"{spec.AssetPrefix}: chargedProjectilePrefab 누락");
                    }
                }
                else if (spec.WeaponKey != "Ignition")
                {
                    if (data.chargedProjectilePrefab != null)
                    {
                        throw new InvalidOperationException($"{spec.AssetPrefix}: 예상치 못한 chargedProjectilePrefab 존재");
                    }
                    if (data.rarityChargedProjectileAnimators != null && data.rarityChargedProjectileAnimators.Length > 0)
                    {
                        throw new InvalidOperationException($"{spec.AssetPrefix}: 비어 있어야 할 rarityChargedProjectileAnimators에 항목 존재");
                    }
                }

                RuntimeAnimatorController[] targetArray = spec.IsChargedSlot
                    ? data.rarityChargedProjectileAnimators
                    : data.rarityProjectileAnimators;

                if (targetArray == null || targetArray.Length != TierSpecs.Length || targetArray.Any(c => c == null))
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: 등급별 애니메이터 5종 구성 누락");
                }

                if (prefab.GetComponent<ProjectileRarityVisual>() == null)
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: 프리팹에 ProjectileRarityVisual 없음");
                }

                if (Mathf.Abs(prefab.transform.localScale.x - spec.ExpectedPrefabScale) > 0.0001f ||
                    Mathf.Abs(prefab.transform.localScale.y - spec.ExpectedPrefabScale) > 0.0001f)
                {
                    throw new InvalidOperationException(
                        $"{spec.AssetPrefix}: 프리팹 스케일 변경됨 (expected={spec.ExpectedPrefabScale}, actual={prefab.transform.localScale})");
                }

                Animator prefabAnimator = prefab.GetComponent<Animator>();
                if (prefabAnimator == null || !prefabAnimator.enabled ||
                    prefabAnimator.runtimeAnimatorController != targetArray[0])
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: 프리팹 기본 Animator 활성화 또는 Common 컨트롤러 불일치");
                }

                SpriteRenderer prefabRenderer = prefab.GetComponent<SpriteRenderer>();
                string commonSpritePath = GetSpriteAssetPath(spec, TierSpecs[0].suffix);
                if (prefabRenderer == null || prefabRenderer.sprite == null ||
                    !string.Equals(AssetDatabase.GetAssetPath(prefabRenderer.sprite), commonSpritePath, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: 프리팹 기본 스프라이트가 Common 시트와 다릅니다.");
                }

                if (spec.ApplyCorrosionFix)
                {
                    PoisonProj poisonProj = prefab.GetComponent<PoisonProj>();
                    float rotOffset = new SerializedObject(poisonProj).FindProperty("spriteRotationOffset").floatValue;
                    BoxCollider2D box = prefab.GetComponent<BoxCollider2D>();
                    if (Mathf.Abs(rotOffset) > 0.0001f)
                    {
                        throw new InvalidOperationException($"Corrosion: spriteRotationOffset={rotOffset} (expected 0)");
                    }
                    if (Vector2.Distance(box.offset, CorrosionColliderOffset) > 0.0001f ||
                        Vector2.Distance(box.size, CorrosionColliderSize) > 0.0001f)
                    {
                        throw new InvalidOperationException($"Corrosion: BoxCollider2D 불일치 (offset={box.offset}, size={box.size})");
                    }
                    results.Add($"PASS Corrosion 특수 설정: spriteRotationOffset=0, BoxCollider2D offset={box.offset}, size={box.size}");
                }

                if (spec.EnableAlignHitEffect)
                {
                    CollisionObject collision = prefab.GetComponent<CollisionObject>();
                    if (collision == null || !collision.alignHitEffectToIncomingDirection)
                    {
                        throw new InvalidOperationException($"{spec.AssetPrefix}: alignHitEffectToIncomingDirection=false");
                    }
                }

                float expectedLoopLength = DefaultFrameCount * spec.FrameDuration;
                for (int t = 0; t < TierSpecs.Length; t++)
                {
                    var tier = TierSpecs[t];
                    string spritePath = GetSpriteAssetPath(spec, tier.suffix);
                    Sprite[] sprites = VerifyImportedSheet(
                        spritePath, spec.CellWidth, spec.CellHeight, DefaultFrameCount,
                        spec.PixelsPerUnit, spec.PivotXPixel, spec.PivotYPixel);

                    RuntimeAnimatorController controller = targetArray[t];
                    AnimationClip loopClip;
                    if (spec.UsesOverrideController)
                    {
                        AnimatorOverrideController overrideCtrl = controller as AnimatorOverrideController;
                        if (overrideCtrl == null || overrideCtrl.runtimeAnimatorController != originalIcicleController)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Icicle.controller 기반 OverrideController 아님");
                        }

                        AnimationClip startClip = overrideCtrl[originalIcicleStart];
                        loopClip = overrideCtrl[originalIcicleRepeat];
                        AnimationClip hitClip = overrideCtrl[originalIcicleHit];

                        if (startClip == null || startClip == originalIcicleStart)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Start 클립 오버라이드 누락");
                        }
                        if (hitClip != originalIcicleHit)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Hit 클립이 원본과 다름");
                        }

                        AnimationEvent startLaunchEv = AnimationUtility.GetAnimationEvents(startClip)
                            .FirstOrDefault(e => e.functionName == nameof(IcicleProj.LaunchProjectile));
                        if (startLaunchEv == null || Mathf.Abs(startLaunchEv.time - originalLaunchEvent.time) > 0.0005f)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Start 클립 LaunchProjectile 이벤트 누락 또는 시점 불일치");
                        }
                        if (Mathf.Abs(startClip.length - originalIcicleStart.length) > 0.001f)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Start 클립 길이 불일치");
                        }

                        ObjectReferenceKeyframe[] startKeys = AnimationUtility.GetObjectReferenceCurve(startClip, spriteBinding);
                        if (startKeys == null || startKeys.Length == 0 ||
                            startKeys.Any(k => !string.Equals(AssetDatabase.GetAssetPath(k.value), spritePath, StringComparison.Ordinal)))
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Start 클립이 해당 등급 시트를 참조하지 않음");
                        }

                        AnimationEvent hitFinishEv = AnimationUtility.GetAnimationEvents(hitClip)
                            .FirstOrDefault(e => e.functionName == nameof(IcicleProj.FinishHit));
                        if (hitFinishEv == null)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: Hit 클립 FinishHit 이벤트 누락");
                        }
                    }
                    else
                    {
                        AnimatorController animCtrl = controller as AnimatorController;
                        if (animCtrl == null || animCtrl.layers.Length == 0 || animCtrl.layers[0].stateMachine.defaultState == null)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: AnimatorController 기본 상태 누락");
                        }
                        if (animCtrl.layers[0].stateMachine.states.Length != 1)
                        {
                            throw new InvalidOperationException($"{spec.AssetPrefix}_{tier.suffix}: 단일 반복 상태 컨트롤러가 아닙니다.");
                        }
                        loopClip = animCtrl.layers[0].stateMachine.defaultState.motion as AnimationClip;
                    }

                    VerifyClip(loopClip, sprites, expectedLoopLength, loop: true, endEventMethod: null, spriteTargetPath: "");
                }

                VerifyPoolReuseAndRaritySwitching(spec, data, prefab, targetArray);
                results.Add(
                    $"PASS {spec.AssetPrefix}({spec.DisplayName}): 5등급 {spec.CellWidth}x{spec.CellHeight} PPU={spec.PixelsPerUnit}, 피벗=({spec.PivotXPixel},{spec.PivotYPixel}), 8프레임({expectedLoopLength:F3}s), 프리팹·풀 재사용 검증 통과");
            }

            VerifyIciclePoolOrderAndSplitCopy(results);
            VerifyIgnitionNormalAndChargedSeparation(results);
            VerifyIgnitionEffectsAndHitPool(results);

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);
            Debug.Log("[RangedProjectileTierSetup] 검증 완료:\n" + report);
        }

        private static Sprite[] VerifyImportedSheet(
            string spritePath,
            int cellWidth,
            int cellHeight,
            int expectedFrameCount,
            float expectedPpu,
            float expectedPivotX,
            float expectedPivotY)
        {
            TextureImporter importer = AssetImporter.GetAtPath(spritePath) as TextureImporter;
            if (importer == null ||
                importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Multiple ||
                importer.filterMode != FilterMode.Point ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.mipmapEnabled ||
                Mathf.Abs(importer.spritePixelsPerUnit - expectedPpu) > 0.0001f)
            {
                throw new InvalidOperationException(
                    $"{spritePath}: TextureImporter 설정 불일치 (PPU={importer?.spritePixelsPerUnit})");
            }

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(spritePath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
            if (sprites.Length != expectedFrameCount)
            {
                throw new InvalidOperationException($"{spritePath}: 슬라이스 수 {sprites.Length} != {expectedFrameCount}");
            }

            for (int f = 0; f < expectedFrameCount; f++)
            {
                Sprite s = sprites[f];
                if (Mathf.Abs(s.pixelsPerUnit - expectedPpu) > 0.0001f)
                {
                    throw new InvalidOperationException($"{spritePath}_{f}: PPU 불일치 ({s.pixelsPerUnit} != {expectedPpu})");
                }
                if (s.rect != new Rect(f * cellWidth, 0f, cellWidth, cellHeight))
                {
                    throw new InvalidOperationException($"{spritePath}_{f}: rect 불일치 ({s.rect})");
                }
                if (Mathf.Abs(s.pivot.x - expectedPivotX) > 0.01f ||
                    Mathf.Abs(s.pivot.y - expectedPivotY) > 0.01f)
                {
                    throw new InvalidOperationException(
                        $"{spritePath}_{f}: pivot 불일치 ({s.pivot} != ({expectedPivotX}, {expectedPivotY}))");
                }
            }

            return sprites;
        }

        private static void VerifyClip(
            AnimationClip clip,
            Sprite[] expectedSprites,
            float expectedLength,
            bool loop,
            string endEventMethod,
            string spriteTargetPath)
        {
            if (clip == null)
            {
                throw new InvalidOperationException("AnimationClip이 null입니다.");
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (settings.loopTime != loop)
            {
                throw new InvalidOperationException($"{clip.name}: loopTime={settings.loopTime} (expected {loop})");
            }

            if (Mathf.Abs(clip.length - expectedLength) > 0.002f)
            {
                throw new InvalidOperationException(
                    $"{clip.name}: 클립 길이 불일치 ({clip.length:F4} != {expectedLength:F4})");
            }

            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(spriteTargetPath ?? string.Empty, typeof(SpriteRenderer), "m_Sprite");
            ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            if (keys == null || keys.Length != expectedSprites.Length)
            {
                throw new InvalidOperationException($"{clip.name}: 키프레임 수 {keys?.Length ?? 0} != {expectedSprites.Length}");
            }

            for (int i = 0; i < expectedSprites.Length; i++)
            {
                if (keys[i].value != expectedSprites[i])
                {
                    throw new InvalidOperationException($"{clip.name}: 프레임 {i} 스프라이트 불일치");
                }
            }

            AnimationEvent[] events = AnimationUtility.GetAnimationEvents(clip);
            if (string.IsNullOrEmpty(endEventMethod))
            {
                if (events.Length != 0)
                {
                    throw new InvalidOperationException($"{clip.name}: 불필요한 AnimationEvent 존재 ({events.Length})");
                }
            }
            else
            {
                AnimationEvent ev = events.FirstOrDefault(e => e.functionName == endEventMethod);
                if (ev == null || Mathf.Abs(ev.time - expectedLength) > 0.002f)
                {
                    throw new InvalidOperationException(
                        $"{clip.name}: {endEventMethod} 이벤트 누락 또는 시점 불일치 (time={ev?.time}, expected={expectedLength})");
                }
            }
        }

        private static void VerifyPoolReuseAndRaritySwitching(
            WeaponProjectileSpec spec,
            WeaponData sourceData,
            GameObject prefab,
            RuntimeAnimatorController[] expectedControllers)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData dataClone = Object.Instantiate(sourceData);
            try
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                ProjectileRarityVisual visual = instance.GetComponent<ProjectileRarityVisual>();
                Animator animator = instance.GetComponent<Animator>();
                SpriteRenderer renderer = instance.GetComponent<SpriteRenderer>();

                MethodInfo awakeMethod = typeof(ProjectileRarityVisual).GetMethod("Awake", flags);
                MethodInfo onEnableMethod = typeof(ProjectileRarityVisual).GetMethod("OnEnable", flags);
                awakeMethod.Invoke(visual, null);
                onEnableMethod.Invoke(visual, null);

                RuntimeAnimatorController defaultCtrl = expectedControllers[(int)Rarity.Common];
                Sprite defaultSprite = renderer.sprite;

                dataClone.ApplyRarityStats(Rarity.Legendary);
                ProjectileRarityVisual.Apply(instance, dataClone, spec.IsChargedSlot);
                if (animator.runtimeAnimatorController != expectedControllers[(int)Rarity.Legendary])
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: Legendary 등급 전환 실패");
                }

                instance.SetActive(false);
                instance.SetActive(true);
                onEnableMethod.Invoke(visual, null);
                if (animator.runtimeAnimatorController != defaultCtrl || renderer.sprite != defaultSprite)
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: 풀 재사용 시 기본값(Common) 복구 실패");
                }

                dataClone.ApplyRarityStats(Rarity.Rare);
                ProjectileRarityVisual.Apply(instance, dataClone, spec.IsChargedSlot);
                if (animator.runtimeAnimatorController != expectedControllers[(int)Rarity.Rare])
                {
                    throw new InvalidOperationException($"{spec.AssetPrefix}: 풀 재사용 후 Rare 등급 전환 실패");
                }
            }
            finally
            {
                Object.DestroyImmediate(dataClone);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void VerifyIgnitionNormalAndChargedSeparation(List<string> results)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            WeaponData ignitionData = AssetDatabase.LoadAssetAtPath<WeaponData>(IgnitionDataPath);
            GameObject normalPrefab = ignitionData.projectilePrefab;
            GameObject chargedPrefab = ignitionData.chargedProjectilePrefab;

            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData dataClone = Object.Instantiate(ignitionData);
            try
            {
                GameObject normalGo = (GameObject)PrefabUtility.InstantiatePrefab(normalPrefab, preview);
                GameObject chargedGo = (GameObject)PrefabUtility.InstantiatePrefab(chargedPrefab, preview);

                MethodInfo awakeMethod = typeof(ProjectileRarityVisual).GetMethod("Awake", flags);
                awakeMethod.Invoke(normalGo.GetComponent<ProjectileRarityVisual>(), null);
                awakeMethod.Invoke(chargedGo.GetComponent<ProjectileRarityVisual>(), null);

                dataClone.ApplyRarityStats(Rarity.Epic);
                ProjectileRarityVisual.Apply(normalGo, dataClone, charged: false);
                ProjectileRarityVisual.Apply(chargedGo, dataClone, charged: true);

                RuntimeAnimatorController normalCtrl = normalGo.GetComponent<Animator>().runtimeAnimatorController;
                RuntimeAnimatorController chargedCtrl = chargedGo.GetComponent<Animator>().runtimeAnimatorController;
                if (normalCtrl != ignitionData.rarityProjectileAnimators[(int)Rarity.Epic] ||
                    chargedCtrl != ignitionData.rarityChargedProjectileAnimators[(int)Rarity.Epic] ||
                    normalCtrl == chargedCtrl)
                {
                    throw new InvalidOperationException("Ignition 일반/차징 투사체 등급 외형 분리 실패");
                }

                results.Add("PASS Ignition 차징/일반 외형 분리: charged=false/true 각각 rarityProjectileAnimators·rarityChargedProjectileAnimators 적용 확인");
            }
            finally
            {
                Object.DestroyImmediate(dataClone);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void VerifyIgnitionEffectsAndHitPool(List<string> results)
        {
            // 1. 4종 스프라이트·클립·프리팹 검증
            Sprite[] chargingSprites = VerifyImportedSheet(
                GetFxSpriteAssetPath(IgnitionChargingSpec), 48, 48, 8, FxPixelsPerUnit, 24f, 23.5f);
            Sprite[] muzzleSprites = VerifyImportedSheet(
                GetFxSpriteAssetPath(IgnitionMuzzleSpec), 64, 48, 6, FxPixelsPerUnit, 11f, 23.5f);
            Sprite[] chargedFlashSprites = VerifyImportedSheet(
                GetFxSpriteAssetPath(IgnitionChargedFlashSpec), 88, 64, 8, FxPixelsPerUnit, 15f, 31.5f);
            Sprite[] hitSprites = VerifyImportedSheet(
                GetFxSpriteAssetPath(IgnitionHitSpec), 64, 48, 6, FxPixelsPerUnit, 37f, 23.5f);

            AnimationClip chargingClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{IgnitionFxAnimRoot}/{IgnitionChargingSpec.Name}.anim");
            AnimationClip muzzleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{IgnitionFxAnimRoot}/{IgnitionMuzzleSpec.Name}.anim");
            AnimationClip chargedFlashClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{IgnitionFxAnimRoot}/{IgnitionChargedFlashSpec.Name}.anim");
            AnimationClip hitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{IgnitionFxAnimRoot}/{IgnitionHitSpec.Name}.anim");

            VerifyClip(chargingClip, chargingSprites, 8 * 0.0667f, loop: true, endEventMethod: null, spriteTargetPath: "Visual");
            VerifyClip(muzzleClip, muzzleSprites, 6 * 0.05f, loop: false, endEventMethod: nameof(SpriteMuzzleFlashEffect.AnimationFinished), spriteTargetPath: "");
            VerifyClip(chargedFlashClip, chargedFlashSprites, 8 * 0.045f, loop: false, endEventMethod: nameof(SpriteMuzzleFlashEffect.AnimationFinished), spriteTargetPath: "");
            VerifyClip(hitClip, hitSprites, 6 * 0.055f, loop: false, endEventMethod: nameof(PooledVFXAnimationEvent.AnimationFinished), spriteTargetPath: "");

            // Charging 프리팹 구조·위치·스케일 확인
            GameObject chargingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IgnitionChargingPrefabPath);
            Transform chargingVisual = chargingPrefab.transform.Find("Visual");
            if (chargingVisual == null ||
                Vector3.Distance(chargingPrefab.transform.localPosition, new Vector3(-0.16f, 0.03f, 0f)) > 0.001f ||
                Vector3.Distance(chargingVisual.localScale, Vector3.one * 0.75f) > 0.001f ||
                chargingVisual.GetComponent<SpriteRenderer>().sprite != chargingSprites[0])
            {
                throw new InvalidOperationException("IgnitionCharging 프리팹 구조·위치·배율 또는 스프라이트 불일치");
            }

            // MuzzleFlash 프리팹 확인
            GameObject muzzlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IgnitionMuzzlePrefabPath);
            SerializedObject muzzleSo = new SerializedObject(muzzlePrefab.GetComponent<SpriteMuzzleFlashEffect>());
            if (Vector3.Distance(muzzlePrefab.transform.localScale, Vector3.one * 0.75f) > 0.001f ||
                muzzleSo.FindProperty("animationClip").objectReferenceValue != muzzleClip ||
                Vector3.Distance(muzzleSo.FindProperty("muzzleOffset").vector3Value, new Vector3(-0.3f, 0f, 0f)) > 0.001f ||
                !muzzleSo.FindProperty("preserveVerticalOrientation").boolValue)
            {
                throw new InvalidOperationException("IgnitionMuzzleFlash 프리팹 설정 불일치");
            }

            // ChargedFlash 프리팹 확인
            GameObject chargedFlashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IgnitionChargedFlashPrefabPath);
            SerializedObject chargedFlashSo = new SerializedObject(chargedFlashPrefab.GetComponent<SpriteMuzzleFlashEffect>());
            if (Vector3.Distance(chargedFlashPrefab.transform.localScale, Vector3.one * 0.75f) > 0.001f ||
                chargedFlashSo.FindProperty("animationClip").objectReferenceValue != chargedFlashClip ||
                Vector3.Distance(chargedFlashSo.FindProperty("muzzleOffset").vector3Value, new Vector3(-0.25f, 0.01f, 0f)) > 0.001f ||
                !chargedFlashSo.FindProperty("preserveVerticalOrientation").boolValue)
            {
                throw new InvalidOperationException("IgnitionChargedFlash 프리팹 설정 불일치");
            }

            // HitVFX 프리팹 및 Ignition.asset 연결 확인
            GameObject hitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(IgnitionHitPrefabPath);
            WeaponData ignitionData = AssetDatabase.LoadAssetAtPath<WeaponData>(IgnitionDataPath);
            if (hitPrefab == null || ignitionData.hitEffectPrefab != hitPrefab)
            {
                throw new InvalidOperationException("Ignition.asset.hitEffectPrefab이 IgnitionHitVFX와 다릅니다.");
            }

            PooledVFXAnimationEvent hitPooled = hitPrefab.GetComponent<PooledVFXAnimationEvent>();
            SerializedObject hitSo = new SerializedObject(hitPooled);
            if (Vector3.Distance(hitPrefab.transform.localScale, Vector3.one * 0.75f) > 0.001f ||
                !hitPooled.UseUprightTravelDirection ||
                hitSo.FindProperty("poolTag").stringValue != "IgnitionHitVFX")
            {
                throw new InvalidOperationException("IgnitionHitVFX 프리팹 배율·useUprightTravelDirection·poolTag 불일치");
            }

            // 2. IgnitionHitVFX 방향 정렬 및 ObjectPoolManager 풀 반환 검증
            if (ObjectPoolManager.Instance != null)
            {
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");
            }

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject poolRoot = new GameObject("IgnitionHitPoolVerify");
                SceneManager.MoveGameObjectToScene(poolRoot, preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                typeof(ObjectPoolManager).GetMethod("Awake", flags).Invoke(pool, null);
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = hitPrefab.name, prefab = hitPrefab, size = 2 }
                };
                pool.Initialize();

                GameObject spawned = pool.SpawnFromPool(hitPrefab, Vector3.zero, Quaternion.identity);
                PooledVFXAnimationEvent effect = spawned.GetComponent<PooledVFXAnimationEvent>();
                SpriteRenderer effectRenderer = spawned.GetComponent<SpriteRenderer>();
                typeof(PooledVFXAnimationEvent).GetMethod("Awake", flags).Invoke(effect, null);

                foreach (Vector2 dir in new[] { Vector2.right, Vector2.left, new Vector2(1f, 1f).normalized, new Vector2(-1f, -1f).normalized })
                {
                    effect.AlignToTravelDirection(dir);
                    Vector3 uprightUp = spawned.transform.up * (effectRenderer.flipY ? -1f : 1f);
                    if (Vector2.Dot(spawned.transform.right, dir) < 0.999f || uprightUp.y < -0.001f)
                    {
                        throw new InvalidOperationException($"IgnitionHitVFX 방향 정렬 실패: dir={dir}, flipY={effectRenderer.flipY}");
                    }
                }

                effect.AnimationFinished();
                if (spawned.activeSelf)
                {
                    throw new InvalidOperationException("IgnitionHitVFX AnimationFinished 호출 후 풀 반환(비활성화) 실패");
                }

                // 풀에서 같은 태그로 재사용 가능 확인
                GameObject reused = pool.SpawnFromPool(hitPrefab, Vector3.one, Quaternion.identity);
                if (reused == null || !reused.activeSelf || poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Length != 2)
                {
                    throw new InvalidOperationException("IgnitionHitVFX 풀 재사용 검증 실패");
                }
                reused.GetComponent<PooledVFXAnimationEvent>().AnimationFinished();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }

            results.Add("PASS Ignition 공용 이펙트 4종: PPU=32·피벗·프레임 길이·AnimationFinished 이벤트·프리팹 배율/오프셋·피격 방향 정렬 및 풀 반환 통과");
        }

        private static void VerifyIciclePoolOrderAndSplitCopy(List<string> results)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            WeaponProjectileSpec icicleSpec = WeaponSpecs.First(s => s.WeaponKey == "Icicle");
            WeaponData sourceData = AssetDatabase.LoadAssetAtPath<WeaponData>(icicleSpec.WeaponDataPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(icicleSpec.PrefabPath);

            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData dataClone = Object.Instantiate(sourceData);
            try
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                IcicleProj icicle = instance.GetComponent<IcicleProj>();
                ProjectileRarityVisual visual = instance.GetComponent<ProjectileRarityVisual>();
                Animator animator = instance.GetComponent<Animator>();
                Rigidbody2D rb = instance.GetComponent<Rigidbody2D>();

                MethodInfo icicleAwake = typeof(IcicleProj).GetMethod("Awake", flags);
                MethodInfo icicleOnEnable = typeof(IcicleProj).GetMethod("OnEnable", flags);
                MethodInfo visualAwake = typeof(ProjectileRarityVisual).GetMethod("Awake", flags);
                MethodInfo visualOnEnable = typeof(ProjectileRarityVisual).GetMethod("OnEnable", flags);

                icicleAwake.Invoke(icicle, null);
                visualAwake.Invoke(visual, null);

                int startStateHash = Animator.StringToHash("Base Layer.Start");
                int repeatStateHash = Animator.StringToHash("Base Layer.Repeat");

                for (int order = 0; order < 2; order++)
                {
                    dataClone.ApplyRarityStats(Rarity.Legendary);
                    ProjectileRarityVisual.Apply(instance, dataClone, false);
                    icicle.SetSpeed(12f);
                    icicle.LaunchProjectile();
                    animator.Update(0.02f);

                    instance.SetActive(false);
                    instance.SetActive(true);

                    if (order == 0)
                    {
                        visualOnEnable.Invoke(visual, null);
                        icicleOnEnable.Invoke(icicle, null);
                    }
                    else
                    {
                        icicleOnEnable.Invoke(icicle, null);
                        visualOnEnable.Invoke(visual, null);
                    }

                    animator.Update(0f);
                    if (animator.runtimeAnimatorController != sourceData.rarityProjectileAnimators[(int)Rarity.Common])
                    {
                        throw new InvalidOperationException($"Icicle 풀 재사용(순서 {order}): 기본 컨트롤러 복구 실패");
                    }
                    if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash != startStateHash)
                    {
                        throw new InvalidOperationException($"Icicle 풀 재사용(순서 {order}): Start 상태 초기화 실패");
                    }

                    icicle.SetSpeed(15f);
                    icicle.LaunchProjectile();
                    animator.Update(0.02f);
                    if (rb.velocity.magnitude < 14.9f ||
                        animator.GetCurrentAnimatorStateInfo(0).fullPathHash != repeatStateHash)
                    {
                        throw new InvalidOperationException(
                            $"Icicle 풀 재사용(순서 {order}): 재발사 또는 Repeat 전이 실패 (vel={rb.velocity.magnitude})");
                    }
                }

                GameObject fragment = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
                IcicleProj childIcicle = fragment.GetComponent<IcicleProj>();
                ProjectileRarityVisual childVisual = fragment.GetComponent<ProjectileRarityVisual>();
                Animator childAnimator = fragment.GetComponent<Animator>();
                Rigidbody2D childRb = fragment.GetComponent<Rigidbody2D>();

                icicleAwake.Invoke(childIcicle, null);
                visualAwake.Invoke(childVisual, null);
                icicleOnEnable.Invoke(childIcicle, null);
                visualOnEnable.Invoke(childVisual, null);

                dataClone.ApplyRarityStats(Rarity.Epic);
                ProjectileRarityVisual.Apply(instance, dataClone, false);

                childIcicle.canSplit = false;
                childIcicle.SetSpeed(10f);
                ProjectileRarityVisual.Copy(icicle, fragment);
                childIcicle.LaunchProjectile();
                childAnimator.Update(0.02f);

                if (childAnimator.runtimeAnimatorController != sourceData.rarityProjectileAnimators[(int)Rarity.Epic] ||
                    childRb.velocity.magnitude < 9.9f ||
                    childAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash != repeatStateHash)
                {
                    throw new InvalidOperationException("Icicle 분열 파편 등급 외형 복사 또는 Repeat 전이 실패");
                }

                results.Add("PASS Icicle 특수 검증: 양쪽 OnEnable 순서 풀 재사용 정상 발사 + 분열 파편 Copy->LaunchProjectile 등급 상속 및 Repeat 전이 확인");
            }
            finally
            {
                Object.DestroyImmediate(dataClone);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static AnimationClip FindStateClip(AnimatorController controller, string stateName)
        {
            if (controller == null || controller.layers == null || controller.layers.Length == 0)
            {
                return null;
            }

            foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            {
                if (child.state != null && child.state.name == stateName)
                {
                    return child.state.motion as AnimationClip;
                }
            }

            return null;
        }

        private static string GetSpriteAssetPath(WeaponProjectileSpec spec, string tierSuffix)
        {
            return $"{SpriteRoot}/{spec.WeaponKey}/{spec.AssetPrefix}_{tierSuffix}.png";
        }

        private static string GetFxSpriteAssetPath(IgnitionFxSpec spec)
        {
            return $"{IgnitionFxSpriteRoot}/{spec.SourceFileName}";
        }

        private static void EnsureFolder(string folderPath)
        {
            if (string.IsNullOrEmpty(folderPath) || AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            int slash = folderPath.LastIndexOf('/');
            if (slash > 0)
            {
                EnsureFolder(folderPath.Substring(0, slash));
                AssetDatabase.CreateFolder(folderPath.Substring(0, slash), folderPath.Substring(slash + 1));
            }
        }
    }
}

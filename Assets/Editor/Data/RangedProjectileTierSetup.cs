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

        [MenuItem("Tools/Nytherion/Weapons/원거리 7종 등급별 투사체 및 인화 이펙트 적용")]
        public static void ApplyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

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

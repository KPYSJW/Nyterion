using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.Editor.Data
{
    /// <summary>
    /// 1단계 식물 유물 3종(새싹·네펜데스·해바라기)의 스프라이트 슬라이싱, 프리팹, 데이터 에셋,
    /// 유물 등록을 메뉴 실행으로 일괄 구성하는 설정 도구입니다.
    /// </summary>
    public static class PlantRelicsStage1Setup
    {
        private const string RelicSpriteDir = "Assets/Nytherion/Art/Relics/Sprites/PlantRelics";
        private const string PlantSpriteDir = "Assets/Nytherion/Art/Skills/Sprites/Plants";
        private const string PlantDataDir = "Assets/Nytherion/Data/ScriptableObjects/Relics/Plants";
        private const string SkillRelicsDir = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics";
        private const string PlantAnimDir = "Assets/Nytherion/Art/Skills/Animations/Plants";

        private const string RootiAssetPath = SkillRelicsDir + "/Rooti.asset";
        private const string NepenthesRelicPath = SkillRelicsDir + "/NepenthesPot.asset";
        private const string SunflowerRelicPath = SkillRelicsDir + "/SunflowerPot.asset";
        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string RareGachaPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Rare_Relic.asset";
        private const string StatueTrialAchvPath = "Assets/Nytherion/Data/ScriptableObjects/Progression/Achievements/achv_statue_trial.asset";

        private const string ExistingRootiIdlePath = "Assets/Nytherion/Art/Characters/Companions/Rooti/Sprites/Rooti_Idle.png";
        private const string ExistingRootiAttackPath = "Assets/Nytherion/Art/Characters/Companions/Rooti/Sprites/Rooti_FlowerWhipAttack.png";
        private const string ExistingRootiTurretPrefabPath = "Assets/Prefabs/Gameplay/Skills/RootiTurret.prefab";
        private const string ExistingRootiProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/RootiSeedProjectile.prefab";

        private const string PlantTurretPrefabPath = "Assets/Prefabs/Gameplay/Skills/PlantTurret.prefab";
        private const string SproutHitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SproutHitVFX.prefab";
        private const string NepenthesSummonPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/NepenthesSummonVFX.prefab";
        private const string NepenthesBiteHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/NepenthesBiteHitVFX.prefab";
        private const string SunflowerBeamPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SunflowerBeamVFX.prefab";
        private const string SunflowerHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SunflowerHitVFX.prefab";
        private const string BeamMaskTexturePath = PlantSpriteDir + "/Sunflower/BeamMaskUnit.png";

        [MenuItem("Tools/Nytherion/식물 유물/1단계 에셋 설정")]
        public static void RunStage1Setup()
        {
            EnsureFolder(PlantDataDir);
            EnsureFolder(PlantAnimDir);

            // 1. 빔 마스크용 32x32 화이트 텍스처 생성(피벗 0, 0.5 → 1x1 유닛)
            EnsureBeamMaskTexture();

            // 2. 스프라이트 임포터 설정 (32PPU, Point, 무압축, FullRect, 정확한 피벗)
            ConfigureSingleSprite(RelicSpriteDir + "/Relic_RootiPot.png", new Vector2(0.5f, 0.5f));
            ConfigureSingleSprite(RelicSpriteDir + "/Relic_NepenthesPot.png", new Vector2(0.5f, 0.5f));
            ConfigureSingleSprite(RelicSpriteDir + "/Relic_SunPot.png", new Vector2(0.5f, 0.5f));
            ConfigureSingleSprite(BeamMaskTexturePath, new Vector2(0f, 0.5f));

            ConfigureStrip(PlantSpriteDir + "/Sprout/RootiSeed.png", 20, 20, 8, new Vector2(0.5f, 0.5f));
            ConfigureStrip(PlantSpriteDir + "/Sprout/RootiGrow.png", 48, 40, 7, new Vector2(20f / 48f, 0.5f));
            ConfigureStrip(PlantSpriteDir + "/Sprout/Rooti_Projectile.png", 40, 17, 8, new Vector2(29.5f / 40f, 0.5f));
            ConfigureStrip(PlantSpriteDir + "/Sprout/Rooti_Hit.png", 40, 33, 6, new Vector2(29.5f / 40f, 0.5f));

            ConfigureStrip(PlantSpriteDir + "/Nepenthes/Nepenthes_Seed.png", 20, 20, 8, new Vector2(0.5f, 0.5f));
            ConfigureStrip(PlantSpriteDir + "/Nepenthes/NepMini_Grow.png", 44, 48, 7, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Nepenthes/NepMini_Idle.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Nepenthes/NepMini_Attack.png", 44, 48, 9, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Nepenthes/Nepenthes_Summon.png", 48, 56, 16, new Vector2(0.5f, 9f / 56f));
            ConfigureStrip(PlantSpriteDir + "/Nepenthes/Nepenthes_BiteHit.png", 40, 40, 6, new Vector2(0.5f, 0.5f));

            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_Seed.png", 20, 20, 8, new Vector2(0.5f, 0.5f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/SunMini_Grow.png", 44, 48, 7, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_RD_Idle.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_RD_Attack.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_R_Idle.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_R_Attack.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_RU_Idle.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_RU_Attack.png", 44, 48, 6, new Vector2(0.5f, 17f / 48f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_Beam.png", 140, 28, 7, new Vector2(4f / 140f, 0.5f));
            ConfigureStrip(PlantSpriteDir + "/Sunflower/Sun_Hit.png", 36, 36, 6, new Vector2(20f / 36f, 19f / 36f));

            Material spriteMaterial = LoadDefaultSpriteMaterial();

            // 3. 프리팹 생성 및 갱신
            GameObject plantTurretPrefab = CreateOrUpdatePlantTurretPrefab(spriteMaterial);
            GameObject sproutHitPrefab = CreateOrUpdateSproutHitVfxPrefab(spriteMaterial);
            UpdateRootiSeedProjectilePrefab(sproutHitPrefab);
            GameObject nepSummonPrefab = CreateOrUpdateSimpleVfxPrefab<PlantGroundSummonVFX>(NepenthesSummonPrefabPath, "NepenthesSummonVFX", spriteMaterial);
            GameObject nepBiteHitPrefab = CreateOrUpdateSimpleVfxPrefab<PlantPooledFrameVFX>(NepenthesBiteHitPrefabPath, "NepenthesBiteHitVFX", spriteMaterial);
            GameObject sunBeamPrefab = CreateOrUpdateSunflowerBeamPrefab(spriteMaterial);
            GameObject sunHitPrefab = CreateOrUpdateSimpleVfxPrefab<PlantPooledFrameVFX>(SunflowerHitPrefabPath, "SunflowerHitVFX", spriteMaterial);

            // 4. PlantTurretData 3종 생성/갱신
            PlantTurretData sproutData = CreateOrUpdateSproutData(plantTurretPrefab);
            PlantTurretData nepenthesData = CreateOrUpdateNepenthesData(plantTurretPrefab, nepSummonPrefab, nepBiteHitPrefab);
            PlantTurretData sunflowerData = CreateOrUpdateSunflowerData(plantTurretPrefab, sunBeamPrefab, sunHitPrefab);

            // 5. 유물 에셋 갱신/생성 및 등록 (다른 세션 에셋을 건드리지 않도록 SaveAssetIfDirty만 사용)
            Sprite rootiIcon = AssetDatabase.LoadAssetAtPath<Sprite>(RelicSpriteDir + "/Relic_RootiPot.png");
            Sprite nepIcon = AssetDatabase.LoadAssetAtPath<Sprite>(RelicSpriteDir + "/Relic_NepenthesPot.png");
            Sprite sunIcon = AssetDatabase.LoadAssetAtPath<Sprite>(RelicSpriteDir + "/Relic_SunPot.png");

            UpdateRootiRelicInPlace(sproutData, rootiIcon);
            UpdateStatueTrialAchievement(rootiIcon);

            RelicData nepenthesRelic = CreateOrUpdatePlantRelic(
                NepenthesRelicPath,
                "NepenthesPot",
                "네펜데스 화분",
                "Nepenthes Pot",
                "[소환]\n• 8초마다 가까운 적 쪽으로 네펜데스 씨앗을 던져 10초 동안 유지한다.",
                "[Summon]\n• Throws a Nepenthes seed toward the nearest enemy every 8s (lasts 10s).",
                nepIcon,
                nepenthesData);

            RelicData sunflowerRelic = CreateOrUpdatePlantRelic(
                SunflowerRelicPath,
                "SunflowerPot",
                "해바라기 화분",
                "Sunflower Pot",
                "[소환]\n• 8초마다 가까운 적 쪽으로 해바라기 씨앗을 던져 10초 동안 유지한다.",
                "[Summon]\n• Throws a Sunflower seed toward the nearest enemy every 8s (lasts 10s).",
                sunIcon,
                sunflowerData);

            RegisterInRelicDatabase(nepenthesRelic, sunflowerRelic);
            RegisterInRareGachaPool(nepenthesRelic, sunflowerRelic);

            // 이후 확정된 새싹·해바라기 그림과 강화 유물 설정을 다시 덮어씁니다.
            PlantRelicsStage2Setup.RunStage2Setup();

            Debug.Log("[PlantRelicsStage1Setup] 1단계 식물 유물 3종 에셋 설정 완료.");
        }

        private static void EnsureBeamMaskTexture()
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), BeamMaskTexturePath);
            if (!File.Exists(fullPath))
            {
                Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                Color32[] pixels = new Color32[32 * 32];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(pixels);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(BeamMaskTexturePath, ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void ConfigureSingleSprite(string assetPath, Vector2 pivot)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[PlantRelicsStage1Setup] 텍스처를 찾을 수 없습니다: " + assetPath);
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }

        internal static void ConfigureStrip(string assetPath, int frameWidth, int frameHeight, int frameCount, Vector2 pivot)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError("[PlantRelicsStage1Setup] 스프라이트 시트를 찾을 수 없습니다: " + assetPath);
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            string baseName = Path.GetFileNameWithoutExtension(assetPath);
            SpriteMetaData[] metas = new SpriteMetaData[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i * frameWidth, 0, frameWidth, frameHeight),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = pivot
                };
            }
#pragma warning disable CS0618
            importer.spritesheet = metas;
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }

        internal static Sprite[] LoadOrderedSprites(string assetPath)
        {
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Sprite>().ToArray();
            Array.Sort(sprites, (a, b) =>
            {
                int cmp = a.rect.x.CompareTo(b.rect.x);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.name, b.name);
            });
            return sprites;
        }

        private static Material LoadDefaultSpriteMaterial()
        {
            GameObject existingTurret = AssetDatabase.LoadAssetAtPath<GameObject>(ExistingRootiTurretPrefabPath);
            if (existingTurret != null)
            {
                SpriteRenderer sr = existingTurret.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null && sr.sharedMaterial != null) return sr.sharedMaterial;
            }
            return null;
        }

        private static GameObject CreateOrUpdatePlantTurretPrefab(Material spriteMaterial)
        {
            GameObject root = new GameObject("PlantTurret");
            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;

            PlantTurretController controller = root.AddComponent<PlantTurretController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("visualRenderer").objectReferenceValue = sr;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PlantTurretPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateOrUpdateSproutHitVfxPrefab(Material spriteMaterial)
        {
            Sprite[] hitFrames = LoadOrderedSprites(PlantSpriteDir + "/Sprout/Rooti_Hit.png");

            // 16fps 애니메이션 클립 + 마지막 프레임 ReturnToPool 이벤트
            string clipPath = PlantAnimDir + "/SproutHit.anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.frameRate = 16f;
            EditorCurveBinding spriteBinding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[hitFrames.Length];
            for (int i = 0; i < hitFrames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / 16f, value = hitFrames[i] };
            }
            AnimationUtility.SetObjectReferenceCurve(clip, spriteBinding, keys);
            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent
                {
                    time = hitFrames.Length / 16f,
                    functionName = "ReturnToPool"
                }
            });
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            string controllerPath = PlantAnimDir + "/SproutHit.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState state = sm.states.Length > 0 ? sm.states[0].state : sm.AddState("SproutHit");
            state.name = "SproutHit";
            state.motion = clip;
            sm.defaultState = state;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject root = new GameObject("SproutHitVFX");
            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            if (hitFrames.Length > 0) sr.sprite = hitFrames[0];
            sr.sortingOrder = 10;

            Animator anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;

            PooledVFXAnimationEvent vfxEvent = root.AddComponent<PooledVFXAnimationEvent>();
            SerializedObject so = new SerializedObject(vfxEvent);
            so.FindProperty("poolTag").stringValue = "SproutHitVFX";
            so.FindProperty("useUprightTravelDirection").boolValue = true;
            SerializedProperty statesProp = so.FindProperty("animationStates");
            statesProp.arraySize = 1;
            statesProp.GetArrayElementAtIndex(0).stringValue = "SproutHit";
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SproutHitVfxPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void UpdateRootiSeedProjectilePrefab(GameObject sproutHitPrefab)
        {
            Sprite[] projFrames = LoadOrderedSprites(PlantSpriteDir + "/Sprout/Rooti_Projectile.png");
            GameObject contents = PrefabUtility.LoadPrefabContents(ExistingRootiProjPrefabPath);
            try
            {
                // 새 투사체 그림은 배율 1, 반지름 0.14로 설정해 실제 판정을 유지합니다.
                contents.transform.localScale = Vector3.one;
                if (contents.TryGetComponent(out CircleCollider2D circle))
                    circle.radius = 0.14f;
                if (contents.TryGetComponent(out SpriteRenderer sr) && projFrames.Length > 0)
                    sr.sprite = projFrames[0];
                if (contents.TryGetComponent(out CollisionObject collision))
                {
                    collision.hitEffectPrefab = sproutHitPrefab;
                    collision.alignHitEffectToIncomingDirection = true;
                    collision.playHitEffectOnWall = true;
                }
                PrefabUtility.SaveAsPrefabAsset(contents, ExistingRootiProjPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static GameObject CreateOrUpdateSimpleVfxPrefab<T>(string path, string name, Material spriteMaterial) where T : Component
        {
            GameObject root = new GameObject(name);
            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            root.AddComponent<T>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateOrUpdateSunflowerBeamPrefab(Material spriteMaterial)
        {
            Sprite maskSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BeamMaskTexturePath);

            GameObject root = new GameObject("SunflowerBeamVFX");
            root.AddComponent<SortingGroup>();

            GameObject beamChild = new GameObject("BeamSprite");
            beamChild.transform.SetParent(root.transform, false);
            SpriteRenderer beamSr = beamChild.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) beamSr.sharedMaterial = spriteMaterial;
            beamSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

            GameObject maskChild = new GameObject("BeamMask");
            maskChild.transform.SetParent(root.transform, false);
            SpriteMask mask = maskChild.AddComponent<SpriteMask>();
            mask.sprite = maskSprite;

            PlantBeamVFX vfx = root.AddComponent<PlantBeamVFX>();
            SerializedObject so = new SerializedObject(vfx);
            so.FindProperty("beamRenderer").objectReferenceValue = beamSr;
            so.FindProperty("beamMask").objectReferenceValue = mask;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, SunflowerBeamPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static PlantTurretData CreateOrUpdateSproutData(GameObject turretPrefab)
        {
            string path = PlantDataDir + "/Plant_Sprout.asset";
            PlantTurretData data = LoadOrCreateAsset<PlantTurretData>(path);

            data.plantId = "plant_sprout";
            data.turretPrefab = turretPrefab;
            data.seedFrames = LoadOrderedSprites(PlantSpriteDir + "/Sprout/RootiSeed.png");
            data.seedFps = 16f;
            data.throwInterval = 8f;
            data.duration = 10f;
            data.throwFlightDuration = 0.45f;
            data.throwFlightHeight = 0.8f;
            data.minThrowDistance = 0.6f;
            data.maxThrowDistance = 3f;
            data.floorAreaName = "Floor";

            data.growFrames = LoadOrderedSprites(PlantSpriteDir + "/Sprout/RootiGrow.png");
            data.growFps = 14f;
            data.firstAttackDelayReduction = 0.3f;

            data.directionMode = PlantDirectionMode.SingleHorizontalFlip;
            data.idleFps = 8.3f;
            data.attackFps = 10f;
            data.attackFireFrameIndex = 2;
            data.facingDeadZoneX = 0.15f;
            data.directionSets = new[]
            {
                new PlantDirectionSprites
                {
                    idleFrames = LoadOrderedSprites(ExistingRootiIdlePath),
                    attackFrames = LoadOrderedSprites(ExistingRootiAttackPath),
                    fireOffset = new Vector2(0f, 0.46f),
                    renderAttackBehindPlant = false
                }
            };

            data.baseDamage = 12f;
            data.damageGrowthPerLevel = 0.16f;
            data.attackInterval = 1f;
            data.attackRange = 4f;
            data.obstacleLayers = (1 << 9) | (1 << 11);

            data.traitType = PlantTraitType.AttackSpeed;
            data.traitValue = 0.2f;

            data.attackBehavior = new PlantProjectileAttackBehavior
            {
                projectilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ExistingRootiProjPrefabPath),
                projectilePoolTag = "RootiSeedProjectile",
                projectileFrames = LoadOrderedSprites(PlantSpriteDir + "/Sprout/Rooti_Projectile.png"),
                projectileFps = 16f,
                projectileSpeed = 5f,
                projectileScale = 1f,
                applyEffectSizeMultiplier = true,
                alignHitEffectToTravelDirection = true
            };

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            return data;
        }

        private static PlantTurretData CreateOrUpdateNepenthesData(
            GameObject turretPrefab,
            GameObject summonPrefab,
            GameObject biteHitPrefab)
        {
            string path = PlantDataDir + "/Plant_Nepenthes.asset";
            PlantTurretData data = LoadOrCreateAsset<PlantTurretData>(path);

            Sprite[] allBiteFrames = LoadOrderedSprites(PlantSpriteDir + "/Nepenthes/Nepenthes_BiteHit.png");
            // 명세: Nepenthes_BiteHit 6장 중 2~6번째만 16fps 사용
            Sprite[] biteFrames = allBiteFrames.Length >= 6 ? allBiteFrames.Skip(1).Take(5).ToArray() : allBiteFrames;

            data.plantId = "plant_nepenthes";
            data.turretPrefab = turretPrefab;
            data.seedFrames = LoadOrderedSprites(PlantSpriteDir + "/Nepenthes/Nepenthes_Seed.png");
            data.seedFps = 16f;
            data.throwInterval = 8f;
            data.duration = 10f;
            data.throwFlightDuration = 0.45f;
            data.throwFlightHeight = 0.8f;
            data.minThrowDistance = 0.6f;
            data.maxThrowDistance = 3f;
            data.floorAreaName = "Floor";

            data.growFrames = LoadOrderedSprites(PlantSpriteDir + "/Nepenthes/NepMini_Grow.png");
            data.growFps = 14f;
            data.firstAttackDelayReduction = 0.3f;

            data.directionMode = PlantDirectionMode.SingleHorizontalFlip;
            data.idleFps = 1000f / 130f;
            data.attackFps = 1000f / 80f;
            data.attackFireFrameIndex = 2; // 0.16초(3번째 장)에 Summon 생성
            data.facingDeadZoneX = 0.15f;
            data.directionSets = new[]
            {
                new PlantDirectionSprites
                {
                    idleFrames = LoadOrderedSprites(PlantSpriteDir + "/Nepenthes/NepMini_Idle.png"),
                    attackFrames = LoadOrderedSprites(PlantSpriteDir + "/Nepenthes/NepMini_Attack.png"),
                    fireOffset = Vector2.zero,
                    renderAttackBehindPlant = false
                }
            };

            data.baseDamage = 30f;
            data.damageGrowthPerLevel = 0.16f;
            data.attackInterval = 1.5f;
            data.attackRange = 4f;
            data.obstacleLayers = (1 << 9) | (1 << 11);

            data.traitType = PlantTraitType.Damage;
            data.traitValue = 0.3f;

            data.attackBehavior = new PlantGroundSummonAttackBehavior
            {
                summonPrefab = summonPrefab,
                summonPoolTag = "NepenthesSummonVFX",
                summonFrames = LoadOrderedSprites(PlantSpriteDir + "/Nepenthes/Nepenthes_Summon.png"),
                summonFps = 1000f / 60f,
                damageFrameIndex = 6, // 7번째 장 시작 = 0.36초
                biteHitPrefab = biteHitPrefab,
                biteHitPoolTag = "NepenthesBiteHitVFX",
                biteHitFrames = biteFrames,
                biteHitFps = 16f,
                biteHitYOffset = 0.41f
            };

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            return data;
        }

        private static PlantTurretData CreateOrUpdateSunflowerData(
            GameObject turretPrefab,
            GameObject beamPrefab,
            GameObject hitPrefab)
        {
            string path = PlantDataDir + "/Plant_Sunflower.asset";
            PlantTurretData data = LoadOrCreateAsset<PlantTurretData>(path);

            data.plantId = "plant_sunflower";
            data.turretPrefab = turretPrefab;
            data.seedFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_Seed.png");
            data.seedFps = 16f;
            data.throwInterval = 8f;
            data.duration = 10f;
            data.throwFlightDuration = 0.45f;
            data.throwFlightHeight = 0.8f;
            data.minThrowDistance = 0.6f;
            data.maxThrowDistance = 3f;
            data.floorAreaName = "Floor";

            data.growFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/SunMini_Grow.png");
            data.growFps = 14f;
            data.firstAttackDelayReduction = 0.3f;

            data.directionMode = PlantDirectionMode.SixDirection;
            data.idleFps = 1000f / 130f;
            data.attackFps = 1000f / 90f;
            data.attackFireFrameIndex = 2; // 0.18초(3번째 장)에 발사
            data.facingDeadZoneX = 0.15f;
            data.directionSets = new[]
            {
                // [0] RD (오른쪽 아래)
                new PlantDirectionSprites
                {
                    idleFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_RD_Idle.png"),
                    attackFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_RD_Attack.png"),
                    fireOffset = new Vector2(0.03f, 0.20f),
                    renderAttackBehindPlant = false
                },
                // [1] R (오른쪽)
                new PlantDirectionSprites
                {
                    idleFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_R_Idle.png"),
                    attackFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_R_Attack.png"),
                    fireOffset = new Vector2(0.16f, 0.19f),
                    renderAttackBehindPlant = false
                },
                // [2] RU (오른쪽 위) — 빛이 해바라기 아래(적보다는 위)
                new PlantDirectionSprites
                {
                    idleFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_RU_Idle.png"),
                    attackFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_RU_Attack.png"),
                    fireOffset = new Vector2(0.02f, 0.20f),
                    renderAttackBehindPlant = true
                }
            };

            data.baseDamage = 20f;
            data.damageGrowthPerLevel = 0.16f;
            data.attackInterval = 2f;
            data.attackRange = 4f;
            data.obstacleLayers = (1 << 9) | (1 << 11);

            data.traitType = PlantTraitType.Duration;
            data.traitValue = 0.3f;

            data.attackBehavior = new PlantBeamAttackBehavior
            {
                beamPrefab = beamPrefab,
                beamPoolTag = "SunflowerBeamVFX",
                beamFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_Beam.png"),
                beamFps = 1000f / 60f,
                beamBaseWidth = 0.5f,
                applyWidthSizeMultiplier = true,
                hitPrefab = hitPrefab,
                hitPoolTag = "SunflowerHitVFX",
                hitFrames = LoadOrderedSprites(PlantSpriteDir + "/Sunflower/Sun_Hit.png"),
                hitFps = 1000f / 60f,
                maxHitDelay = 0.13f
            };

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            return data;
        }

        private static void UpdateRootiRelicInPlace(PlantTurretData sproutData, Sprite icon)
        {
            RelicData rooti = AssetDatabase.LoadAssetAtPath<RelicData>(RootiAssetPath);
            if (rooti == null)
            {
                Debug.LogError("[PlantRelicsStage1Setup] Rooti.asset을 찾을 수 없습니다.");
                return;
            }

            // ID(relicName), GUID, rarity, 군단 세트(synergySeriesId/synergySetBonusData), shape, influenceZones 유지
            rooti.koreanName = "새싹 화분";
            rooti.englishName = "Sprout Pot";
            rooti.description_KR = "[소환]\n• 8초마다 가까운 적 쪽으로 새싹 씨앗을 던져 10초 동안 유지한다.";
            rooti.description_EN = "[Summon]\n• Throws a Sprout seed toward the nearest enemy every 8s (lasts 10s).";
            if (icon != null) rooti.Image = icon;
            rooti.keywords = RelicKeyword.Summon;

            rooti.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = string.Empty,
                    description_EN = string.Empty,
                    condition = null,
                    effects = new List<RelicEffectBase>
                    {
                        new PlantRelicEffect { plantData = sproutData }
                    }
                }
            };

            EditorUtility.SetDirty(rooti);
            AssetDatabase.SaveAssetIfDirty(rooti);
        }

        private static void UpdateStatueTrialAchievement(Sprite rootiIcon)
        {
            MilestoneData achv = AssetDatabase.LoadAssetAtPath<MilestoneData>(StatueTrialAchvPath);
            if (achv == null) return;

            if (rootiIcon != null)
            {
                achv.icon = rootiIcon;
                achv.iconBottomPadding = ComputeBottomTransparentPixels(RelicSpriteDir + "/Relic_RootiPot.png");
            }

            EditorUtility.SetDirty(achv);
            AssetDatabase.SaveAssetIfDirty(achv);
        }

        private static int ComputeBottomTransparentPixels(string textureAssetPath)
        {
            string fullPath = Path.Combine(Directory.GetCurrentDirectory(), textureAssetPath);
            if (!File.Exists(fullPath)) return 0;

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(fullPath))) return 0;
                for (int y = 0; y < tex.height; y++)
                {
                    for (int x = 0; x < tex.width; x++)
                    {
                        if (tex.GetPixel(x, y).a > 0.05f) return y;
                    }
                }
                return 0;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static RelicData CreateOrUpdatePlantRelic(
            string assetPath,
            string relicId,
            string krName,
            string enName,
            string descKr,
            string descEn,
            Sprite icon,
            PlantTurretData plantData)
        {
            RelicData relic = LoadOrCreateAsset<RelicData>(assetPath);
            relic.relicName = relicId;
            relic.koreanName = krName;
            relic.englishName = enName;
            relic.description_KR = descKr;
            relic.description_EN = descEn;
            relic.Image = icon;
            relic.rarity = Rarity.Rare;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.preserveCustomInfluenceZones = false;
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
            relic.keywords = RelicKeyword.Summon;
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = string.Empty,
                    description_EN = string.Empty,
                    condition = null,
                    effects = new List<RelicEffectBase>
                    {
                        new PlantRelicEffect { plantData = plantData }
                    }
                }
            };

            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            AssetDatabase.SaveAssetIfDirty(relic);
            return relic;
        }

        private static void RegisterInRelicDatabase(params RelicData[] relics)
        {
            RelicDatabaseSO db = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            if (db == null)
            {
                Debug.LogError("[PlantRelicsStage1Setup] RelicDatabase.asset을 찾을 수 없습니다.");
                return;
            }

            bool changed = false;
            foreach (RelicData relic in relics)
            {
                if (relic != null && !db.allRelics.Contains(relic))
                {
                    db.allRelics.Add(relic);
                    changed = true;
                }
            }

            if (changed)
            {
                EditorUtility.SetDirty(db);
                AssetDatabase.SaveAssetIfDirty(db);
            }
        }

        private static void RegisterInRareGachaPool(params RelicData[] relics)
        {
            ScriptableObject pool = AssetDatabase.LoadAssetAtPath<ScriptableObject>(RareGachaPoolPath);
            if (pool == null)
            {
                Debug.LogError("[PlantRelicsStage1Setup] Rare_Relic.asset을 찾을 수 없습니다.");
                return;
            }

            SerializedObject so = new SerializedObject(pool);
            SerializedProperty listProp = so.FindProperty("items");
            if (listProp == null || !listProp.isArray)
            {
                // 첫 번째 배열 필드를 탐색합니다.
                SerializedProperty iter = so.GetIterator();
                if (iter.NextVisible(true))
                {
                    do
                    {
                        if (iter.isArray && iter.propertyType == SerializedPropertyType.Generic)
                        {
                            listProp = iter.Copy();
                            break;
                        }
                    } while (iter.NextVisible(false));
                }
            }

            if (listProp == null || !listProp.isArray)
            {
                Debug.LogError("[PlantRelicsStage1Setup] Rare_Relic.asset의 항목 리스트를 찾을 수 없습니다.");
                return;
            }

            bool changed = false;
            foreach (RelicData relic in relics)
            {
                if (relic == null) continue;
                bool exists = false;
                for (int i = 0; i < listProp.arraySize; i++)
                {
                    SerializedProperty entry = listProp.GetArrayElementAtIndex(i);
                    SerializedProperty itemProp = entry.FindPropertyRelative("item");
                    if (itemProp != null && itemProp.objectReferenceValue == relic)
                    {
                        exists = true;
                        break;
                    }
                }
                if (exists) continue;

                int idx = listProp.arraySize;
                listProp.InsertArrayElementAtIndex(idx);
                SerializedProperty added = listProp.GetArrayElementAtIndex(idx);
                SerializedProperty addedItem = added.FindPropertyRelative("item");
                SerializedProperty addedWeight = added.FindPropertyRelative("weight");
                if (addedItem != null) addedItem.objectReferenceValue = relic;
                if (addedWeight != null) addedWeight.floatValue = 100f;
                changed = true;
            }

            if (changed)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pool);
                AssetDatabase.SaveAssetIfDirty(pool);
            }
        }

        private static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}

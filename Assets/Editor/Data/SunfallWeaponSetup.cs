using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class SunfallWeaponSetup
    {
        private const string RequestDir = "output/sunfall-setup";
        private const string RequestFile = RequestDir + "/setup.request";
        private const string ResultFile = RequestDir + "/verification.txt";
        private const string DefaultFireSoundPath = "Assets/Nytherion/Audio/Weapons/Pyrofall_Fire.wav";

        static SunfallWeaponSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile))
            {
                return;
            }

            File.Delete(RequestFile);
            try
            {
                CreateAssets();
                Directory.CreateDirectory(RequestDir);
                File.WriteAllText(ResultFile, "PASS Sunfall assets created and registered.");
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(RequestDir);
                File.WriteAllText(ResultFile, "FAIL " + error);
                Debug.LogException(error);
            }
        }
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Sunfall.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Sunfall.prefab";
        public const string BlastPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SunfallBlastVFX.prefab";
        public const string HitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SunfallHitVFX.prefab";
        public const string HitClipPath = "Assets/Nytherion/Art/Combat/VFX/Animations/SunfallHit.anim";
        public const string HitControllerPath = "Assets/Nytherion/Art/Combat/VFX/Animations/SunfallHit.controller";

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Sunfall";
        private const string IconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Sunfall";
        private const string BlastSheetFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Sunfall";
        private const string BlastPrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string HitSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Sunfall/ShotgunHit_Sheet.png";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string CommonPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/Common_Weapon.asset";

        private const float PixelsPerUnit = 32f;
        private static readonly float[] FrameDurations = { 0.02f, 0.03f, 0.025f, 0.035f, 0.04f, 0.055f, 0.065f, 0.075f };

        private static readonly (Rarity rarity, string suffix, Vector3 firePointOffset, float rangeMul, float angleMul)[] TierSpecs =
        {
            (Rarity.Common, "Common", new Vector3(20f / PixelsPerUnit, 1f / PixelsPerUnit, 0f), 1.00f, 1.00f),
            (Rarity.Uncommon, "Uncommon", new Vector3(24f / PixelsPerUnit, 1f / PixelsPerUnit, 0f), 1.20f, 1.04f),
            (Rarity.Rare, "Rare", new Vector3(28f / PixelsPerUnit, 1f / PixelsPerUnit, 0f), 1.45f, 1.08f),
            (Rarity.Epic, "Epic", new Vector3(28f / PixelsPerUnit, 1f / PixelsPerUnit, 0f), 1.70f, 1.14f),
            (Rarity.Legendary, "Legendary", new Vector3(28f / PixelsPerUnit, 1f / PixelsPerUnit, 0f), 2.00f, 1.20f)
        };

        [MenuItem("Tools/Nytherion/Sunfall/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("황혼(Sunfall) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO commonPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(CommonPoolPath);

            if (spriteMaterial == null || database == null || LayerMask.NameToLayer("Enemy") < 0)
            {
                throw new InvalidOperationException("Sprites-Default 재질, ItemDatabaseSO 또는 Enemy 레이어를 확인해 주세요.");
            }

            ShotgunTierConfig[] tierConfigs = new ShotgunTierConfig[TierSpecs.Length];
            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                string spritePath = $"{SpriteFolder}/Sunfall_{spec.suffix}.png";
                string iconPath = $"{IconFolder}/Sunfall_{spec.suffix}_Icon.png";
                Sprite weaponSprite = ConfigureSingleSprite(spritePath);
                Sprite iconSprite = ConfigureSingleSprite(iconPath);
                if (weaponSprite == null || iconSprite == null)
                {
                    throw new InvalidOperationException($"황혼 {spec.suffix} 등급 스프라이트 또는 아이콘을 찾을 수 없습니다.");
                }

                string tierBlastSheetPath = $"{BlastSheetFolder}/ShotgunFlash_{spec.suffix}.png";
                Sprite[] tierBlastFrames = SliceHorizontalSheet(tierBlastSheetPath, new Vector2Int(128, 96), new Vector2(16f / 128f, 48f / 96f));
                if (tierBlastFrames.Length != 8)
                {
                    throw new InvalidOperationException($"황혼 {spec.suffix} 발사 이펙트 시트 프레임 수가 올바르지 않습니다. (Frames: {tierBlastFrames.Length}, Path: {tierBlastSheetPath})");
                }

                string tierBlastPrefabPath = GetTierBlastPrefabPath(spec.rarity, spec.suffix);
                GameObject tierBlastPrefab = CreateOrUpdateBlastPrefab(tierBlastPrefabPath, tierBlastFrames, spriteMaterial);

                tierConfigs[i] = new ShotgunTierConfig
                {
                    rarity = spec.rarity,
                    weaponSprite = weaponSprite,
                    icon = iconSprite,
                    firePointOffset = spec.firePointOffset,
                    rangeMultiplier = spec.rangeMul,
                    coneAngleMultiplier = spec.angleMul,
                    fireEffectPrefab = tierBlastPrefab
                };
            }

            Sprite[] hitFrames = SliceHorizontalSheet(HitSheetPath, new Vector2Int(64, 64), new Vector2(0.5f, 0.5f));
            if (hitFrames.Length != 8)
            {
                throw new InvalidOperationException($"샷건 타격 이펙트 시트 프레임 수가 올바르지 않습니다. (Hit: {hitFrames.Length})");
            }

            GameObject blastPrefab = tierConfigs[0].fireEffectPrefab;
            AnimatorController hitController = CreateOrUpdateHitAnimation(hitFrames);
            GameObject hitPrefab = CreateOrUpdateHitPrefab(hitFrames[0], spriteMaterial, hitController);

            ShotgunWeaponData data = LoadOrCreateData(tierConfigs, blastPrefab, hitPrefab);
            GameObject weaponPrefab = CreateOrUpdateWeaponPrefab(data, tierConfigs[0].weaponSprite, tierConfigs[0].firePointOffset, spriteMaterial);

            data.weaponPrefab = weaponPrefab.GetComponent<ShotgunWeapon>();
            data.fireEffectPrefab = blastPrefab;
            data.hitEffectPrefab = hitPrefab;
            data.tierConfigs = tierConfigs;
            data.weaponSprite = tierConfigs[0].weaponSprite;
            data.icon = tierConfigs[0].icon;
            data.firePointOffset = tierConfigs[0].firePointOffset;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            RegisterInDatabase(database, data);
            if (commonPool != null)
            {
                RegisterInGachaPool(commonPool, data);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = data;
            Debug.Log("[SunfallWeaponSetup] 황혼(Sunfall) 샷건 5등급 데이터, 발사/타격 이펙트, 무기 프리팹 및 DB 등록 완료.", data);
        }

        private static ShotgunWeaponData LoadOrCreateData(
            ShotgunTierConfig[] tierConfigs,
            GameObject blastPrefab,
            GameObject hitPrefab)
        {
            UnityEngine.Object existing = AssetDatabase.LoadMainAssetAtPath(DataPath);
            if (existing != null && !(existing is ShotgunWeaponData))
            {
                throw new InvalidOperationException($"기존 에셋 타입 불일치: {DataPath}");
            }

            ShotgunWeaponData data = existing as ShotgunWeaponData;
            if (data != null)
            {
                return data;
            }

            data = ScriptableObject.CreateInstance<ShotgunWeaponData>();
            data.itemName_KR = "황혼";
            data.itemName_EN = "Sunfall";
            data.description_KR = "전방 부채꼴 범위에 강렬한 산탄을 퍼부어 범위 내 모든 적에게 피해를 줍니다. 등급이 오를수록 피해량과 공격 범위가 증가합니다.";
            data.description_EN = "Blasts a wide cone of golden buckshot in front of you. Higher rarities increase damage and blast range.";
            data.isStackable = false;
            data.maxStack = 1;
            data.baseValue = 150;
            data.equipmentType = EquipmentType.Weapon;
            data.traits = new List<EquipmentTrait>();
            data.statModifiers = new List<Nytherion.Core.Data.StatModifier>();

            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1.15f;
            data.inventoryIconScale = 1.1f;
            data.inventoryIconSizeMultiplier = 1f;

            data.damage = 18f;
            data.range = 1.8f;
            data.cooldown = 0.9f;
            data.weaponType = WeaponType.Ranged;
            data.weaponSprite = tierConfigs[0].weaponSprite;
            data.icon = tierConfigs[0].icon;
            data.firePointOffset = tierConfigs[0].firePointOffset;
            data.spriteRotationOffset = 0f;
            data.visualPositionOffset = new Vector3(-0.12f, -0.05f, 0f);
            data.visualScale = 0.45f;
            data.sortingOrderOffset = 5;
            data.useFixedFacingPose = false;
            data.useStaffRecoil = false;

            data.fireEffectPrefab = blastPrefab;
            data.hitEffectPrefab = hitPrefab;
            data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            data.fireSoundVolume = 0.65f;
            data.projectileSpeed = 0f;
            data.fullChargeRangeMultiplier = 1.35f;
            data.isArchivable = false;

            data.coneHalfAngle = 28f;
            data.closeRangeRadius = 0.45f;
            data.blastVisualLength = 2.78f;
            data.hitEffectOffsetRadius = 0.15f;
            data.obstructionLayers = 0;
            data.tierConfigs = tierConfigs;

            SerializedObject serialized = new SerializedObject(data);
            serialized.FindProperty("uniqueID").stringValue = Guid.NewGuid().ToString();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(data, DataPath);
            return data;
        }

        private static Sprite ConfigureSingleSprite(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] SliceHorizontalSheet(string path, Vector2Int cellSize, Vector2 normalizedPivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texture == null || importer == null)
            {
                return Array.Empty<Sprite>();
            }

            int columns = texture.width / cellSize.x;
            int rows = texture.height / cellSize.y;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);

            for (int i = 0; i < rects.Length; i++)
            {
                Rect rect = new Rect((i % columns) * cellSize.x, (rows - 1 - (i / columns)) * cellSize.y, cellSize.x, cellSize.y);
                SpriteRect existing = previous.FirstOrDefault(entry => entry.rect == rect);
                rects[i] = new SpriteRect
                {
                    name = existing != null ? existing.name : $"{prefix}_{i}",
                    rect = rect,
                    alignment = SpriteAlignment.Custom,
                    pivot = normalizedPivot,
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

        private static string GetTierBlastPrefabPath(Rarity rarity, string suffix)
        {
            return rarity == Rarity.Common
                ? BlastPrefabPath
                : $"{BlastPrefabFolder}/SunfallBlast{suffix}VFX.prefab";
        }

        private static GameObject CreateOrUpdateBlastPrefab(string prefabPath, Sprite[] frames, Material material)
        {
            EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            string prefabName = Path.GetFileNameWithoutExtension(prefabPath);

            if (existing == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject(prefabName);
                    SceneManager.MoveGameObjectToScene(root, preview);
                    ConfigureBlastObject(root, frames, material);
                    return SavePrefab(root, prefabPath);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                ConfigureBlastObject(contents, frames, material);
                return PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void ConfigureBlastObject(GameObject root, Sprite[] frames, Material material)
        {
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = frames[0];
            renderer.sharedMaterial = material;
            renderer.color = Color.white;
            renderer.sortingOrder = 10;

            ShotgunBlastEffect blast = root.GetComponent<ShotgunBlastEffect>();
            if (blast == null) blast = root.AddComponent<ShotgunBlastEffect>();

            SerializedObject serialized = new SerializedObject(blast);
            SerializedProperty framesProp = serialized.FindProperty("frames");
            framesProp.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }

            SerializedProperty durationsProp = serialized.FindProperty("frameDurations");
            durationsProp.arraySize = FrameDurations.Length;
            for (int i = 0; i < FrameDurations.Length; i++)
            {
                durationsProp.GetArrayElementAtIndex(i).floatValue = FrameDurations[i];
            }

            serialized.FindProperty("followMuzzle").boolValue = false;
            serialized.FindProperty("sortingOrderOffset").intValue = 2;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static AnimatorController CreateOrUpdateHitAnimation(Sprite[] frames)
        {
            EnsureFolder(Path.GetDirectoryName(HitClipPath).Replace('\\', '/'));

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(HitClipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = "SunfallHit" };
                AssetDatabase.CreateAsset(clip, HitClipPath);
            }

            clip.frameRate = 100f;
            clip.wrapMode = WrapMode.Once;
            clip.ClearCurves();

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            float time = 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = time, value = frames[i] };
                time += i < FrameDurations.Length ? FrameDurations[i] : 0.04f;
            }

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.startTime = 0f;
            settings.stopTime = time;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent
                {
                    time = time,
                    functionName = nameof(PooledVFXAnimationEvent.AnimationFinished)
                }
            });

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HitControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(HitControllerPath);
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(entry => entry.name == "Hit");
            if (state == null) state = stateMachine.AddState("Hit");
            state.motion = clip;
            state.speed = 1f;
            stateMachine.defaultState = state;

            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static GameObject CreateOrUpdateHitPrefab(Sprite firstFrame, Material material, AnimatorController controller)
        {
            EnsureFolder(Path.GetDirectoryName(HitPrefabPath).Replace('\\', '/'));
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(HitPrefabPath);

            if (existing == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject("SunfallHitVFX");
                    SceneManager.MoveGameObjectToScene(root, preview);
                    ConfigureHitObject(root, firstFrame, material, controller);
                    return SavePrefab(root, HitPrefabPath);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(HitPrefabPath);
            try
            {
                ConfigureHitObject(contents, firstFrame, material, controller);
                return PrefabUtility.SaveAsPrefabAsset(contents, HitPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void ConfigureHitObject(GameObject root, Sprite firstFrame, Material material, AnimatorController controller)
        {
            root.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = firstFrame;
            renderer.color = Color.white;
            renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
            renderer.sharedMaterial = material;

            Animator animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;

            PooledVFXAnimationEvent pooled = root.GetComponent<PooledVFXAnimationEvent>();
            if (pooled == null) pooled = root.AddComponent<PooledVFXAnimationEvent>();

            SerializedObject serialized = new SerializedObject(pooled);
            serialized.FindProperty("poolTag").stringValue = "SunfallHitVFX";
            serialized.FindProperty("animationStates").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateOrUpdateWeaponPrefab(
            ShotgunWeaponData data,
            Sprite defaultSprite,
            Vector3 defaultFirePointOffset,
            Material material)
        {
            EnsureFolder(Path.GetDirectoryName(WeaponPrefabPath).Replace('\\', '/'));
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);

            if (existing == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject("Sunfall");
                    SceneManager.MoveGameObjectToScene(root, preview);
                    ConfigureWeaponObject(root, data, defaultSprite, defaultFirePointOffset, material);
                    return SavePrefab(root, WeaponPrefabPath);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                ConfigureWeaponObject(contents, data, defaultSprite, defaultFirePointOffset, material);
                return PrefabUtility.SaveAsPrefabAsset(contents, WeaponPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void ConfigureWeaponObject(
            GameObject root,
            ShotgunWeaponData data,
            Sprite defaultSprite,
            Vector3 defaultFirePointOffset,
            Material material)
        {
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = defaultSprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 5;

            Transform firePointTransform = root.transform.Find("FirePoint");
            if (firePointTransform == null)
            {
                GameObject firePointObject = new GameObject("FirePoint");
                firePointTransform = firePointObject.transform;
                firePointTransform.SetParent(root.transform, false);
            }
            firePointTransform.localPosition = defaultFirePointOffset;
            firePointTransform.localRotation = Quaternion.identity;
            firePointTransform.localScale = Vector3.one;

            WeaponCrossbowRecoil recoil = root.GetComponent<WeaponCrossbowRecoil>();
            if (recoil == null) recoil = root.AddComponent<WeaponCrossbowRecoil>();
            SerializedObject recoilSerialized = new SerializedObject(recoil);
            recoilSerialized.FindProperty("recoilDistance").floatValue = 0.16f;
            recoilSerialized.FindProperty("kickRotationDegrees").floatValue = 8f;
            recoilSerialized.FindProperty("returnDuration").floatValue = 0.16f;
            recoilSerialized.ApplyModifiedPropertiesWithoutUndo();

            ShotgunWeapon weapon = root.GetComponent<ShotgunWeapon>();
            if (weapon == null) weapon = root.AddComponent<ShotgunWeapon>();
            weapon.weaponData = data;
            weapon.firePoint = firePointTransform;

            SerializedObject weaponSerialized = new SerializedObject(weapon);
            weaponSerialized.FindProperty("enemyLayers").intValue = LayerMask.GetMask("Enemy");
            weaponSerialized.FindProperty("overlapBufferSize").intValue = 64;
            weaponSerialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RegisterInDatabase(ItemDatabaseSO database, WeaponData data)
        {
            if (database.allItems == null)
            {
                database.allItems = new List<ItemData>();
            }
            if (database.allItems.Contains(data)) return;

            database.allItems.Add(data);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);
        }

        private static void RegisterInGachaPool(GachaPoolSO pool, WeaponData data)
        {
            if (pool.items == null)
            {
                pool.items = new List<GachaItemRate>();
            }
            if (pool.items.Any(entry => entry.item == data)) return;

            pool.items.Add(new GachaItemRate { item = data, weight = 100 });
            EditorUtility.SetDirty(pool);
            AssetDatabase.SaveAssetIfDirty(pool);
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            if (!success || prefab == null)
            {
                throw new InvalidOperationException($"프리팹 저장 실패: {path}");
            }
            return prefab;
        }
    }
}

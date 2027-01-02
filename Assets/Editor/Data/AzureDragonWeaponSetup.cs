using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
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
    /// 전설 전용 원거리 무기 청룡(AzureDragon)의 스프라이트 슬라이싱, 프리팹·데이터 생성, DB/가챠 등록 및 검증을 수행합니다.
    /// </summary>
    public static class AzureDragonWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/AzureDragon.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/AzureDragon.prefab";
        public const string AttackVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AzureDragonAttackVFX.prefab";
        public const string ChargedVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AzureDragonChargedVFX.prefab";
        public const string ChargeVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AzureDragonChargeVFX.prefab";
        public const string HitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AzureDragonHitVFX.prefab";
        public const string HitFlippedVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AzureDragonHitFlippedVFX.prefab";
        public const string HitClipPath = "Assets/Nytherion/Art/Combat/VFX/Animations/AzureDragonHit.anim";
        public const string HitControllerPath = "Assets/Nytherion/Art/Combat/VFX/Animations/AzureDragonHit.controller";

        private const string WeaponSpritePath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/AzureDragon/AzureDragon.png";
        private const string IconSpritePath = "Assets/Nytherion/Art/Combat/Weapons/Icons/AzureDragon/AzureDragon_Icon.png";
        private const string AttackSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/AzureDragon/AzureDragonAttack.png";
        private const string ChargedSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/AzureDragon/AzureDragonCharged.png";
        private const string ChargeSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/AzureDragon/AzureDragonCharge.png";
        private const string HitSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/AzureDragon/AzureDragonHit.png";

        private const string SunfallDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Sunfall.asset";
        private const string FallbackFireSoundPath = "Assets/Nytherion/Audio/Weapons/Pyrofall_Fire.wav";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string LegendaryPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/Legendary_Weapon.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string PlayerSheetPath = "Assets/Nytherion/Art/Characters/Player/BoxCharacter/BoxCharacterSheet.png";

        private const string UniqueId = "a7c4e912-3f68-4b5d-8e21-9c0d5f4a2b71";

        private const float FrameDuration = 0.03f;
        private const float GameSceneCameraOrthoSize = 5.1041665f;
        private const int LegendaryPoolWeight = 100;
        private const float RangeScale = 0.7f;
        private const float BaseAttackSheetPpu = 20f;
        private const float AttackSheetPpu = BaseAttackSheetPpu / RangeScale;
        private const float BaseRange = 6.3f;
        private const float ScaledRange = BaseRange * RangeScale;
        private const float BaseHalfWidth = 0.45f * RangeScale;
        private const float MaxHalfWidth = 1.4f * RangeScale;

        private static readonly float[] NormalHitFronts =
            new[] { 1.0f, 2.2f, 3.2f, 4.0f, 4.5f, 5.0f, 5.5f, 6.3f }.Select(v => v * RangeScale).ToArray();
        private static readonly float[] ChargedHitFronts =
            new[] { 1.2f, 2.6f, 3.6f, 4.2f, 4.9f, 5.9f, 6.6f, 7.3f, 8.0f, 8.6f, 9.1f, 9.4f }.Select(v => v * RangeScale).ToArray();

        [MenuItem("Tools/Nytherion/AzureDragon/청룡 에셋 생성 및 검증")]
        public static void CreateAndVerify()
        {
            CreateAssets();
        }

        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("청룡(AzureDragon) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO legendaryPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(LegendaryPoolPath);
            if (spriteMaterial == null || database == null || legendaryPool == null)
            {
                throw new InvalidOperationException("Sprites-Default 재질, ItemDatabaseSO 또는 Legendary_Weapon 풀을 찾을 수 없습니다.");
            }

            // 1. 스프라이트 임포트 및 슬라이싱
            Sprite weaponSprite = ConfigureSingleSprite(WeaponSpritePath, 32f, new Vector2(0.5f, 0.5f));
            Sprite iconSprite = ConfigureSingleSprite(IconSpritePath, 32f, new Vector2(0.5f, 0.5f));
            Sprite[] attackFrames = SliceGridSheet(AttackSheetPath, new Vector2Int(250, 130), 5, 14, AttackSheetPpu, new Vector2(30f / 250f, 65f / 130f));
            Sprite[] chargedFrames = SliceGridSheet(ChargedSheetPath, new Vector2Int(260, 150), 5, 20, AttackSheetPpu, new Vector2(30f / 260f, 75f / 150f));
            Sprite[] chargeFrames = SliceGridSheet(ChargeSheetPath, new Vector2Int(112, 72), 8, 56, 32f, new Vector2(49.5f / 112f, 35.5f / 72f));
            Sprite[] hitFrames = SliceGridSheet(HitSheetPath, new Vector2Int(64, 48), 7, 7, 20f, new Vector2(0.5f, 0.5f));

            if (weaponSprite == null || iconSprite == null ||
                attackFrames.Length != 14 || chargedFrames.Length != 20 ||
                chargeFrames.Length != 56 || hitFrames.Length != 7)
            {
                throw new InvalidOperationException(
                    $"스프라이트 임포트 실패 (attack={attackFrames.Length}, charged={chargedFrames.Length}, charge={chargeFrames.Length}, hit={hitFrames.Length})");
            }

            // 2. 발사·차징 발사·모으기·피격 프리팹 및 애니메이션 생성
            GameObject attackVfxPrefab = CreateOrUpdateBlastPrefab(AttackVfxPrefabPath, attackFrames, spriteMaterial);
            GameObject chargedVfxPrefab = CreateOrUpdateBlastPrefab(ChargedVfxPrefabPath, chargedFrames, spriteMaterial);
            GameObject chargeVfxPrefab = CreateOrUpdateChargePrefab(ChargeVfxPrefabPath, chargeFrames, spriteMaterial);
            AnimatorController hitController = CreateOrUpdateHitAnimation(hitFrames);
            GameObject hitVfxPrefab = CreateOrUpdateHitPrefab(HitVfxPrefabPath, hitFrames[0], spriteMaterial, hitController, false, "AzureDragonHitVFX");
            GameObject hitFlippedVfxPrefab = CreateOrUpdateHitPrefab(HitFlippedVfxPrefabPath, hitFrames[0], spriteMaterial, hitController, true, "AzureDragonHitFlippedVFX");

            // 3. WeaponData 생성/갱신 (기존 GUID와 uniqueID 유지)
            WeaponData sunfall = AssetDatabase.LoadAssetAtPath<WeaponData>(SunfallDataPath);
            AudioClip fireSound = sunfall != null && sunfall.fireSound != null
                ? sunfall.fireSound
                : AssetDatabase.LoadAssetAtPath<AudioClip>(FallbackFireSoundPath);
            float fireSoundVolume = sunfall != null ? sunfall.fireSoundVolume : 0.65f;

            WeaponData data = LoadOrCreateWeaponData();
            data.itemName_KR = "청룡";
            data.itemName_EN = "Azure Dragon";
            data.description_KR = "총구에서 청룡이 튀어나와 앞의 적들을 덮쳐 물어뜯습니다.";
            data.description_EN = "An azure dragon lunges from the muzzle to bite enemies ahead.";
            data.isStackable = false;
            data.maxStack = 1;
            data.baseValue = 1600;
            data.equipmentType = EquipmentType.Weapon;
            if (data.traits == null) data.traits = new List<EquipmentTrait>();
            if (data.statModifiers == null) data.statModifiers = new List<Nytherion.Core.Data.StatModifier>();

            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1.15f;
            data.inventoryIconScale = 1f;
            data.inventoryIconSizeMultiplier = 1f;

            data.damage = 18f;
            data.cooldown = 1.2f;
            data.range = ScaledRange;
            data.maxChargeTime = 1f;
            data.weaponType = WeaponType.Ranged;
            data.minimumRarity = Rarity.Legendary;
            data.isDisabled = false;
            data.weaponSprite = weaponSprite;
            data.icon = iconSprite;
            data.tierVisuals = new[]
            {
                new WeaponTierVisual
                {
                    rarity = Rarity.Legendary,
                    weaponSprite = weaponSprite,
                    icon = iconSprite
                }
            };
            data.visualScale = 0.8f;
            data.visualPositionOffset = new Vector3(-0.28f, -0.08f, 0f);
            data.firePointOffset = new Vector3(0.4f, -0.09375f, 0f);
            data.spriteRotationOffset = 0f;
            data.sortingOrderOffset = 5;
            data.useFixedFacingPose = false;
            data.useStaffRecoil = false;

            data.fireEffectPrefab = attackVfxPrefab;
            data.chargedFireEffectPrefab = chargedVfxPrefab;
            data.chargeEffectPrefab = chargeVfxPrefab;
            data.hitEffectPrefab = hitVfxPrefab;
            data.fireSound = fireSound;
            data.fireSoundVolume = fireSoundVolume;
            data.projectilePrefab = null;
            data.chargedProjectilePrefab = null;
            data.projectileSpeed = 0f;
            data.fullChargeRangeMultiplier = 1f;
            data.isArchivable = false;
            data.rarityCooldownMultipliers = null;

            SerializedObject dataSerialized = new SerializedObject(data);
            dataSerialized.FindProperty("uniqueID").stringValue = UniqueId;
            dataSerialized.FindProperty("_rarity").enumValueIndex = (int)Rarity.Legendary;
            dataSerialized.ApplyModifiedPropertiesWithoutUndo();

            // 4. 무기 프리팹 생성/갱신
            GameObject weaponPrefab = CreateOrUpdateWeaponPrefab(data, weaponSprite, hitFlippedVfxPrefab, spriteMaterial);
            data.weaponPrefab = weaponPrefab.GetComponent<AzureDragonWeapon>();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 5. ItemDatabaseSO 및 Legendary_Weapon 가챠 풀 등록 (기존 항목 순서 유지, 중복 금지)
            if (database.allItems == null) database.allItems = new List<ItemData>();
            if (!database.allItems.Contains(data))
            {
                database.allItems.Add(data);
                EditorUtility.SetDirty(database);
            }

            if (legendaryPool.items == null) legendaryPool.items = new List<GachaItemRate>();
            if (!legendaryPool.items.Any(entry => entry.item == data))
            {
                legendaryPool.items.Add(new GachaItemRate { item = data, weight = LegendaryPoolWeight });
                EditorUtility.SetDirty(legendaryPool);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[AzureDragonWeaponSetup] 청룡(AzureDragon) 에셋 생성 및 등록 완료.", data);
        }

        private static WeaponData LoadOrCreateWeaponData()
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(DataPath);
            if (existing != null)
            {
                if (existing.GetType() != typeof(WeaponData))
                {
                    throw new InvalidOperationException($"기존 에셋 타입 불일치: {DataPath} ({existing.GetType().Name})");
                }
                return (WeaponData)existing;
            }

            WeaponData data = ScriptableObject.CreateInstance<WeaponData>();
            EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(data, DataPath);
            return data;
        }

        private static Sprite ConfigureSingleSprite(string path, float ppu, Vector2 normalizedPivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = normalizedPivot;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] SliceGridSheet(
            string path,
            Vector2Int cellSize,
            int expectedColumns,
            int frameCount,
            float ppu,
            Vector2 normalizedPivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return Array.Empty<Sprite>();

            importer.GetSourceTextureWidthAndHeight(out int texWidth, out int texHeight);
            int maxDim = Mathf.Max(texWidth, texHeight);
            int maxTextureSize = Mathf.Max(2048, Mathf.NextPowerOfTwo(maxDim));

            int columns = texWidth / cellSize.x;
            int rows = texHeight / cellSize.y;
            if (columns != expectedColumns || columns * rows < frameCount)
            {
                throw new InvalidOperationException(
                    $"시트 크기 불일치: {path} ({texWidth}x{texHeight}, cols={columns}, rows={rows}, expectedCols={expectedColumns}, frames={frameCount})");
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = maxTextureSize;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[frameCount];
            string prefix = Path.GetFileNameWithoutExtension(path);

            for (int i = 0; i < frameCount; i++)
            {
                int col = i % columns;
                int rowFromTop = i / columns;
                Rect rect = new Rect(col * cellSize.x, (rows - 1 - rowFromTop) * cellSize.y, cellSize.x, cellSize.y);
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

        private static GameObject CreateOrUpdateBlastPrefab(string prefabPath, Sprite[] frames, Material material)
        {
            return CreateOrUpdatePrefab(prefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = frames[0];
                renderer.sharedMaterial = material;
                renderer.color = Color.white;
                renderer.sortingOrder = 10;

                ShotgunBlastEffect blast = EnsureComponent<ShotgunBlastEffect>(root);
                SerializedObject so = new SerializedObject(blast);
                SerializedProperty framesProp = so.FindProperty("frames");
                framesProp.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                {
                    framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }

                SerializedProperty durationsProp = so.FindProperty("frameDurations");
                durationsProp.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                {
                    durationsProp.GetArrayElementAtIndex(i).floatValue = FrameDuration;
                }

                so.FindProperty("followMuzzle").boolValue = false;
                so.FindProperty("sortingOrderOffset").intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static GameObject CreateOrUpdateChargePrefab(string prefabPath, Sprite[] frames, Material material)
        {
            return CreateOrUpdatePrefab(prefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = frames[0];
                renderer.sharedMaterial = material;
                renderer.color = Color.white;
                renderer.sortingOrder = 6;

                AzureDragonChargeEffect effect = EnsureComponent<AzureDragonChargeEffect>(root);
                SerializedObject so = new SerializedObject(effect);
                SerializedProperty framesProp = so.FindProperty("frames");
                framesProp.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++)
                {
                    framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                }
                so.FindProperty("chargeFrameCount").intValue = 30;
                so.FindProperty("fullChargeStartFrame").intValue = 30;
                so.FindProperty("fullChargeLoopStartFrame").intValue = 32;
                so.FindProperty("fullChargeFrameDuration").floatValue = FrameDuration;
                so.FindProperty("fullChargeThreshold").floatValue = 0.99f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static AnimatorController CreateOrUpdateHitAnimation(Sprite[] frames)
        {
            EnsureFolder(Path.GetDirectoryName(HitClipPath).Replace('\\', '/'));

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(HitClipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = "AzureDragonHit" };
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
                time += FrameDuration;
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

        private static GameObject CreateOrUpdateHitPrefab(
            string prefabPath,
            Sprite firstFrame,
            Material material,
            AnimatorController controller,
            bool flipY,
            string poolTag)
        {
            return CreateOrUpdatePrefab(prefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = firstFrame;
                renderer.sharedMaterial = material;
                renderer.color = Color.white;
                renderer.flipX = false;
                renderer.flipY = flipY;
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = poolTag;
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static GameObject CreateOrUpdateWeaponPrefab(
            WeaponData data,
            Sprite weaponSprite,
            GameObject flippedHitPrefab,
            Material material)
        {
            return CreateOrUpdatePrefab(WeaponPrefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = weaponSprite;
                renderer.sharedMaterial = material;
                renderer.color = Color.white;
                renderer.sortingOrder = 5;

                Transform firePoint = root.transform.Find("FirePoint");
                if (firePoint == null)
                {
                    GameObject firePointObj = new GameObject("FirePoint");
                    firePoint = firePointObj.transform;
                    firePoint.SetParent(root.transform, false);
                }
                firePoint.localPosition = data.firePointOffset;
                firePoint.localRotation = Quaternion.identity;
                firePoint.localScale = Vector3.one;

                WeaponCrossbowRecoil recoil = EnsureComponent<WeaponCrossbowRecoil>(root);
                SerializedObject recoilSo = new SerializedObject(recoil);
                recoilSo.FindProperty("recoilDistance").floatValue = 0.16f;
                recoilSo.FindProperty("kickRotationDegrees").floatValue = 8f;
                recoilSo.FindProperty("returnDuration").floatValue = 0.16f;
                recoilSo.ApplyModifiedPropertiesWithoutUndo();

                AzureDragonWeapon weapon = EnsureComponent<AzureDragonWeapon>(root);
                weapon.weaponData = data;
                weapon.firePoint = firePoint;

                SerializedObject weaponSo = new SerializedObject(weapon);
                weaponSo.FindProperty("flippedHitEffectPrefab").objectReferenceValue = flippedHitPrefab;
                weaponSo.FindProperty("hitStepDuration").floatValue = FrameDuration;
                SetFloatArray(weaponSo.FindProperty("normalHitFronts"), NormalHitFronts);
                SetFloatArray(weaponSo.FindProperty("chargedHitFronts"), ChargedHitFronts);
                weaponSo.FindProperty("baseHalfWidth").floatValue = BaseHalfWidth;
                weaponSo.FindProperty("halfWidthSlope").floatValue = 0.35f;
                weaponSo.FindProperty("maxHalfWidth").floatValue = MaxHalfWidth;
                weaponSo.FindProperty("overlapBufferSize").intValue = 64;
                weaponSo.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static GameObject CreateOrUpdatePrefab(string prefabPath, Action<GameObject> configure)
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
                    configure(root);
                    GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool success);
                    if (!success || saved == null) throw new InvalidOperationException($"프리팹 저장 실패: {prefabPath}");
                    return saved;
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                configure(contents);
                return PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static T EnsureComponent<T>(GameObject obj) where T : Component
        {
            T comp = obj.GetComponent<T>();
            return comp != null ? comp : obj.AddComponent<T>();
        }

        private static void SetFloatArray(SerializedProperty prop, float[] values)
        {
            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).floatValue = values[i];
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

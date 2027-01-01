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
    [InitializeOnLoad]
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

        private const string OutputDir = "output/azure-dragon";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string SetupLogPath = OutputDir + "/setup.txt";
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

        static AzureDragonWeaponSetup() => EditorApplication.update += ProcessRequest;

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
                CreateAndVerify();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(SetupLogPath, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/AzureDragon/청룡 에셋 생성 및 검증")]
        public static void CreateAndVerify()
        {
            CreateAssets();
            VerifyAll();
        }

        /// <summary>배치 모드에서 에셋 생성과 전체 검증을 실행하고 종료 코드를 반환합니다.</summary>
        public static void RunBatchCreateAndVerify()
        {
            try
            {
                CreateAssets();
                bool passed = VerifyAll();
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(passed ? 0 : 1);
                }
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(SetupLogPath, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("청룡(AzureDragon) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);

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

        public static bool VerifyAll()
        {
            Directory.CreateDirectory(OutputDir);
            List<string> passes = new List<string>();
            List<string> failures = new List<string>();
            List<string> notes = new List<string>();

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
            {
                failures.Add("AzureDragon.asset을 찾을 수 없습니다.");
            }
            else
            {
                VerifyAssetsAndRegistration(data, passes, failures);
                VerifySprites(passes, failures);
                VerifyRuntimeAndCaptures(data, passes, failures, notes);
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(failures.Count == 0 ? "PASS AzureDragon setup and verification succeeded." : $"FAIL AzureDragon verification ({failures.Count}건)");
            sb.AppendLine($"Data={DataPath} (ID={(data != null ? data.ID : "null")})");
            sb.AppendLine();
            sb.AppendLine("=== PASS ===");
            foreach (string pass in passes) sb.AppendLine("PASS " + pass);
            if (notes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("=== NOTES ===");
                foreach (string note in notes) sb.AppendLine("NOTE " + note);
            }
            if (failures.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("=== FAIL ===");
                foreach (string fail in failures) sb.AppendLine("FAIL " + fail);
            }

            string report = sb.ToString();
            File.WriteAllText(SetupLogPath, report, Encoding.UTF8);
            Debug.Log("[AzureDragonWeaponSetup]\n" + report);
            return failures.Count == 0;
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

        private static void VerifyAssetsAndRegistration(WeaponData data, List<string> passes, List<string> failures)
        {
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO legendaryPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(LegendaryPoolPath);
            int dbCount = database != null ? database.allItems.Count(item => item == data) : 0;
            int idCount = database != null ? database.allItems.Count(item => item != null && item.ID == data.ID) : 0;
            int poolCount = legendaryPool != null ? legendaryPool.items.Count(entry => entry.item == data) : 0;
            GachaItemRate poolEntry = legendaryPool != null ? legendaryPool.items.FirstOrDefault(entry => entry.item == data) : null;

            if (dbCount != 1 || idCount != 1) failures.Add($"ItemDatabaseSO 등록 오류 (count={dbCount}, idCount={idCount})");
            if (poolCount != 1 || poolEntry == null || poolEntry.weight != LegendaryPoolWeight)
                failures.Add($"Legendary_Weapon 등록 오류 (count={poolCount}, weight={poolEntry?.weight})");

            if (data.ClampRarity(Rarity.Common) != Rarity.Legendary || data.SupportsRarity(Rarity.Epic) ||
                data.rarity != Rarity.Legendary || data.minimumRarity != Rarity.Legendary ||
                data.tierVisuals == null || data.tierVisuals.Length != 1)
            {
                failures.Add("전설 전용 설정 불일치");
            }

            if (Mathf.Abs(data.range - ScaledRange) > 0.001f)
            {
                failures.Add($"사거리 불일치: data.range={data.range:F4} (기대 {ScaledRange:F4})");
            }

            if (data.weaponPrefab == null || !(data.weaponPrefab is AzureDragonWeapon) ||
                data.fireEffectPrefab == null || data.chargedFireEffectPrefab == null ||
                data.chargeEffectPrefab == null || data.hitEffectPrefab == null)
            {
                failures.Add("필수 프리팹 참조 누락");
            }

            GameObject hitFlipped = AssetDatabase.LoadAssetAtPath<GameObject>(HitFlippedVfxPrefabPath);
            if (hitFlipped == null) failures.Add("AzureDragonHitFlippedVFX 프리팹 누락");

            Object[] assetsToCheck = new Object[]
            {
                data,
                data.weaponPrefab != null ? data.weaponPrefab.gameObject : null,
                data.fireEffectPrefab,
                data.chargedFireEffectPrefab,
                data.chargeEffectPrefab,
                data.hitEffectPrefab,
                hitFlipped
            };
            int missingRefs = 0;
            foreach (Object asset in assetsToCheck)
            {
                if (asset == null) continue;
                SerializedProperty prop = new SerializedObject(asset).GetIterator();
                while (prop.Next(true))
                {
                    if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                        prop.objectReferenceValue == null && prop.objectReferenceInstanceIDValue != 0)
                    {
                        failures.Add($"참조 끊김: {asset.name}.{prop.propertyPath}");
                        missingRefs++;
                    }
                }
            }

            if (missingRefs == 0 && dbCount == 1 && poolCount == 1)
            {
                passes.Add($"에셋·참조·등록·전설 전용 검증: 누락 0건, ItemDatabaseSO={dbCount}회, Legendary_Weapon={poolCount}회(weight={poolEntry.weight}), uniqueID={data.ID}");
            }
        }

        private static void VerifySprites(List<string> passes, List<string> failures)
        {
            var specs = new (string path, int count, float ppu, Vector2 pivot)[]
            {
                (WeaponSpritePath, 1, 32f, new Vector2(0.5f, 0.5f)),
                (IconSpritePath, 1, 32f, new Vector2(0.5f, 0.5f)),
                (AttackSheetPath, 14, AttackSheetPpu, new Vector2(30f / 250f, 65f / 130f)),
                (ChargedSheetPath, 20, AttackSheetPpu, new Vector2(30f / 260f, 75f / 150f)),
                (ChargeSheetPath, 56, 32f, new Vector2(49.5f / 112f, 35.5f / 72f)),
                (HitSheetPath, 7, 20f, new Vector2(0.5f, 0.5f))
            };

            int failBefore = failures.Count;
            foreach (var spec in specs)
            {
                TextureImporter importer = AssetImporter.GetAtPath(spec.path) as TextureImporter;
                if (importer == null)
                {
                    failures.Add($"TextureImporter 없음: {spec.path}");
                    continue;
                }

                importer.GetSourceTextureWidthAndHeight(out int w, out int h);
                if (importer.filterMode != FilterMode.Point ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed ||
                    importer.mipmapEnabled ||
                    importer.maxTextureSize < Mathf.Max(w, h) ||
                    Mathf.Abs(importer.spritePixelsPerUnit - spec.ppu) > 0.01f)
                {
                    failures.Add($"임포트 설정 오류: {spec.path} (ppu={importer.spritePixelsPerUnit}, max={importer.maxTextureSize}, src={w}x{h})");
                }

                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(spec.path)
                    .OfType<Sprite>()
                    .OrderByDescending(s => s.rect.y)
                    .ThenBy(s => s.rect.x)
                    .ToArray();
                if (sprites.Length != spec.count)
                {
                    failures.Add($"스프라이트 장수 오류: {spec.path} ({sprites.Length} != {spec.count})");
                    continue;
                }

                foreach (Sprite sp in sprites)
                {
                    Vector2 normPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                    if (Mathf.Abs(normPivot.x - spec.pivot.x) > 0.002f || Mathf.Abs(normPivot.y - spec.pivot.y) > 0.002f)
                    {
                        failures.Add($"피벗 오류: {sp.name} ({normPivot.x:F4},{normPivot.y:F4} != {spec.pivot.x:F4},{spec.pivot.y:F4})");
                        break;
                    }
                }
            }

            if (failures.Count == failBefore)
            {
                passes.Add("스프라이트 임포트 검증: 6종(Point/Uncompressed/NoMip/maxTextureSize/장수/PPU/피벗) 모두 일치");
            }
        }

        private sealed class DummyTarget : MonoBehaviour, IDamageable
        {
            public int hits;
            public float totalDamage;
            public float firstHitTime = -1f;
            public Func<float> clock;
            public Action onHit;

            public void ResetStats()
            {
                hits = 0;
                totalDamage = 0f;
                firstHitTime = -1f;
            }

            public void TakeDamage(float amount, bool isCritical = false)
            {
                hits++;
                totalDamage += amount;
                if (firstHitTime < 0f && clock != null)
                {
                    firstHitTime = clock();
                }
                onHit?.Invoke();
            }
        }

        private static void VerifyRuntimeAndCaptures(WeaponData source, List<string> passes, List<string> failures, List<string> notes)
        {
            using var sceneCleanup = new EditorSceneCleanupScope();
            List<Object> cleanup = new List<Object>();
            List<Camera> disabledCameras = new List<Camera>();

            try
            {
                foreach (Camera existingCam in Object.FindObjectsOfType<Camera>())
                {
                    if (existingCam.enabled)
                    {
                        existingCam.enabled = false;
                        disabledCameras.Add(existingCam);
                    }
                }

                // Player.prefab의 실제 PlayerCombat 설정(orbitRadius, centerOffset)을 읽어 적용합니다.
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                PlayerCombat prefabCombat = playerPrefab != null ? playerPrefab.GetComponent<PlayerCombat>() : null;
                if (prefabCombat == null)
                {
                    failures.Add($"Player.prefab의 PlayerCombat을 찾을 수 없습니다: {PlayerPrefabPath}");
                    return;
                }

                SerializedObject prefabCombatSo = new SerializedObject(prefabCombat);
                float orbitRadius = prefabCombatSo.FindProperty("orbitRadius").floatValue;
                Vector3 centerOffset = prefabCombatSo.FindProperty("centerOffset").vector3Value;

                // 플레이어 및 PlayerCombat 구성
                GameObject root = new GameObject("AzureDragonValidationRoot") { hideFlags = HideFlags.HideAndDontSave };
                cleanup.Add(root);
                root.transform.position = new Vector3(1200f, 0f, 0f);

                SpriteRenderer playerBody = root.AddComponent<SpriteRenderer>();
                playerBody.sprite = AssetDatabase.LoadAllAssetsAtPath(PlayerSheetPath).OfType<Sprite>().FirstOrDefault();
                playerBody.sortingOrder = 0;

                Transform weaponPoint = new GameObject("WeaponPoint").transform;
                Transform meleePoint = new GameObject("MeleeWeaponPoint").transform;
                weaponPoint.SetParent(root.transform, false);
                meleePoint.SetParent(root.transform, false);

                PlayerCombat combat = root.AddComponent<PlayerCombat>();
                SetField(combat, "weaponPoint", weaponPoint);
                SetField(combat, "meleeWeaponPoint", meleePoint);
                SetField(combat, "orbitRadius", orbitRadius);
                SetField(combat, "centerOffset", centerOffset);
                Call(combat, "Awake");
                Call(root.AddComponent<PlayerRelicManager>(), "Awake");

                PlayerManager manager = root.AddComponent<PlayerManager>();
                PlayerData playerData = ScriptableObject.CreateInstance<PlayerData>();
                cleanup.Add(playerData);
                playerData.maxHealth = playerData.maxMana = 100f;
                playerData.rangedDamage = 10f;
                playerData.rangedSpeed = playerData.critDamageMultiplier = 1f;
                playerData.skillDamageMultiplier = playerData.skillCooldownMultiplier = playerData.projectileSizeMultiplier = 1f;
                playerData.critChance = 0f;
                SetField(manager, "basePlayerData", playerData);
                manager.Initialize();
                if (manager.currentPlayerData != null) cleanup.Add(manager.currentPlayerData);

                // GameScene과 동일한 카메라 구성 (orthographicSize=5.1041665, aspect=16:9 -> halfWidth=9.074, halfHeight=5.104)
                GameObject mainCamObj = new GameObject("AzureDragonMainCam") { hideFlags = HideFlags.HideAndDontSave, tag = "MainCamera" };
                cleanup.Add(mainCamObj);
                Camera mainCam = mainCamObj.AddComponent<Camera>();
                mainCam.orthographic = true;
                mainCam.orthographicSize = GameSceneCameraOrthoSize;
                mainCam.aspect = 16f / 9f;
                mainCamObj.transform.position = root.transform.position + new Vector3(0f, 0f, -10f);

                // 청룡 장착
                WeaponData runtimeData = Object.Instantiate(source);
                runtimeData.hideFlags = HideFlags.HideAndDontSave;
                cleanup.Add(runtimeData);
                runtimeData.ApplyRarityStats(Rarity.Legendary);
                runtimeData.fireSound = null;

                combat.EquipWeapon(runtimeData.weaponPrefab, runtimeData);
                AzureDragonWeapon weapon = combat.currentWeapon as AzureDragonWeapon;
                if (weapon == null)
                {
                    failures.Add("PlayerCombat.EquipWeapon 장착 실패");
                    return;
                }
                weapon.gameObject.hideFlags = HideFlags.HideAndDontSave;
                Call(weapon, "Awake");

                void AimWeapon(Vector2 aim)
                {
                    Vector2 dir = aim.normalized;
                    weaponPoint.localPosition = centerOffset + (Vector3)(dir * orbitRadius);
                    weaponPoint.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                    weaponPoint.localScale = dir.x < 0f ? new Vector3(1f, -1f, 1f) : Vector3.one;
                    playerBody.flipX = dir.x < 0f;
                    Physics2D.SyncTransforms();
                }

                void ResetCooldown()
                {
                    SetField(weapon, "lastAttackTime", -100f);
                }

                void StepAttackToEnd(Action<float> onStep = null, bool destroyEffects = true)
                {
                    float elapsed = 0f;
                    for (int i = 0; i < 30 && weapon.HasActiveAttacks; i++)
                    {
                        elapsed += FrameDuration;
                        onStep?.Invoke(elapsed);
                        weapon.AdvanceActiveAttacks(FrameDuration);
                    }
                    if (destroyEffects)
                    {
                        DestroySpawnedEffects();
                    }
                }

                // 0. 실제 Player.prefab 기준 무기 중심·총구 좌표 검증 (허용 오차 0.01)
                int poseFailBefore = failures.Count;
                AimWeapon(Vector2.right);
                Vector2 rightWeaponRel = (Vector2)(weapon.transform.position - root.transform.position);
                Vector2 rightMuzzleRel = (Vector2)(weapon.firePoint.position - root.transform.position);
                if (Vector2.Distance(rightWeaponRel, new Vector2(0.22f, -0.08f)) > 0.01f ||
                    Vector2.Distance(rightMuzzleRel, new Vector2(0.54f, -0.155f)) > 0.01f)
                {
                    failures.Add($"[오른쪽 배치] weapon={rightWeaponRel:F3} (기대 0.220,-0.080), muzzle={rightMuzzleRel:F3} (기대 0.540,-0.155)");
                }

                AimWeapon(Vector2.left);
                Vector2 leftWeaponRel = (Vector2)(weapon.transform.position - root.transform.position);
                Vector2 leftMuzzleRel = (Vector2)(weapon.firePoint.position - root.transform.position);
                if (Vector2.Distance(leftWeaponRel, new Vector2(-0.22f, -0.08f)) > 0.01f ||
                    Vector2.Distance(leftMuzzleRel, new Vector2(-0.54f, -0.155f)) > 0.01f)
                {
                    failures.Add($"[왼쪽 배치] weapon={leftWeaponRel:F3} (기대 -0.220,-0.080), muzzle={leftMuzzleRel:F3} (기대 -0.540,-0.155)");
                }

                if (failures.Count == poseFailBefore)
                {
                    passes.Add($"무기·총구 배치 검증(Player.prefab orbit={orbitRadius:F2}, offset={centerOffset}): 우 weapon=({rightWeaponRel.x:F3},{rightWeaponRel.y:F3}) muzzle=({rightMuzzleRel.x:F3},{rightMuzzleRel.y:F3}), 좌 대칭 일치");
                }

                // 더미 적 생성
                GameObject enemyObj = new GameObject("AzureDragonDummy") { hideFlags = HideFlags.HideAndDontSave, tag = "Enemy" };
                cleanup.Add(enemyObj);
                CircleCollider2D enemyCol = enemyObj.AddComponent<CircleCollider2D>();
                enemyCol.radius = 0.1f;
                DummyTarget enemy = enemyObj.AddComponent<DummyTarget>();

                int hitFailBefore = failures.Count;

                // 1. 오른쪽·왼쪽·위 조준 기본/차징 거리 판정 (기본 최대 4.41, 차징 최대 6.58)
                float normalMax = NormalHitFronts[NormalHitFronts.Length - 1];
                float chargedMax = ChargedHitFronts[ChargedHitFronts.Length - 1];
                foreach (Vector2 aim in new[] { Vector2.right, Vector2.left, Vector2.up })
                {
                    AimWeapon(aim);
                    Vector2 muzzle = weapon.firePoint != null ? (Vector2)weapon.firePoint.position : (Vector2)weapon.transform.position;

                    foreach ((float dist, int expectedNormal) in new[]
                    {
                        (3f * RangeScale, 1),
                        (6f * RangeScale, 1),
                        (8f * RangeScale, 0)
                    })
                    {
                        Vector2 targetPos = aim == Vector2.up
                            ? (Vector2)root.transform.position + aim * dist
                            : muzzle + aim * dist;
                        enemyObj.transform.position = targetPos;
                        Physics2D.SyncTransforms();
                        enemy.ResetStats();
                        ResetCooldown();
                        weapon.ResetGenericChargeMultiplier();
                        weapon.Attack(aim);
                        StepAttackToEnd();
                        if (enemy.hits != expectedNormal)
                        {
                            failures.Add($"[기본 {aim}] 거리 {dist:F2}: 적중={enemy.hits} (기대 {expectedNormal})");
                        }
                    }

                    foreach ((float dist, int expectedCharged) in new[]
                    {
                        (4f * RangeScale, 1),
                        (9f * RangeScale, aim == Vector2.up ? 0 : 1),
                        (11f * RangeScale, 0)
                    })
                    {
                        Vector2 targetPos = (Vector2)root.transform.position + aim * dist;
                        enemyObj.transform.position = targetPos;
                        Physics2D.SyncTransforms();
                        enemy.ResetStats();
                        ResetCooldown();
                        weapon.AttackWithGenericCharge(aim, default, 1f);
                        weapon.ResetGenericChargeMultiplier();
                        StepAttackToEnd();
                        if (enemy.hits != expectedCharged)
                        {
                            failures.Add($"[차징 {aim}] 거리 {dist:F2}: 적중={enemy.hits} (기대 {expectedCharged})");
                        }
                    }
                }

                // 1-b. 총구 기준 경계 판정: 기본 4.41 안쪽 맞음 / 바깥 안 맞음, 차징 6.58 동일 (적 반지름 0.1 고려)
                foreach (Vector2 aim in new[] { Vector2.right, Vector2.left })
                {
                    AimWeapon(aim);
                    Vector2 muzzle = weapon.firePoint.position;

                    foreach ((float dist, int expected) in new[] { (normalMax - 0.05f, 1), (normalMax + 0.05f, 1), (normalMax + 0.15f, 0) })
                    {
                        enemyObj.transform.position = muzzle + aim * dist;
                        Physics2D.SyncTransforms();
                        enemy.ResetStats();
                        ResetCooldown();
                        weapon.ResetGenericChargeMultiplier();
                        weapon.Attack(aim);
                        StepAttackToEnd();
                        if (enemy.hits != expected)
                        {
                            failures.Add($"[기본 경계 {aim}] 총구+{dist:F2}(최근접 {dist - 0.1f:F2} vs {normalMax:F2}): 적중={enemy.hits} (기대 {expected})");
                        }
                    }

                    foreach ((float dist, int expected) in new[] { (chargedMax - 0.05f, 1), (chargedMax + 0.05f, 1), (chargedMax + 0.15f, 0) })
                    {
                        enemyObj.transform.position = muzzle + aim * dist;
                        Physics2D.SyncTransforms();
                        enemy.ResetStats();
                        ResetCooldown();
                        weapon.AttackWithGenericCharge(aim, default, 1f);
                        weapon.ResetGenericChargeMultiplier();
                        StepAttackToEnd();
                        if (enemy.hits != expected)
                        {
                            failures.Add($"[차징 경계 {aim}] 총구+{dist:F2}(최근접 {dist - 0.1f:F2} vs {chargedMax:F2}): 적중={enemy.hits} (기대 {expected})");
                        }
                    }
                }
                notes.Add($"위쪽 조준 차징 거리 {9f * RangeScale:F2}은 GameScene 카메라 상단(5.104) 밖이므로 화면 밖 제외 기준에 따라 0회 적중 확인. 기본 경계 {normalMax:F2}, 차징 경계 {chargedMax:F2} 확인.");

                // 2. 옆으로 2.5*0.7(=1.75) 벗어난 적 0회
                AimWeapon(Vector2.right);
                Vector2 rightMuzzle = weapon.firePoint.position;
                enemyObj.transform.position = rightMuzzle + new Vector2(4f * RangeScale, 2.5f * RangeScale);
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                ResetCooldown();
                weapon.AttackWithGenericCharge(Vector2.right, default, 1f);
                weapon.ResetGenericChargeMultiplier();
                StepAttackToEnd();
                if (enemy.hits != 0) failures.Add($"[측면 {2.5f * RangeScale:F2}] 적중={enemy.hits} (기대 0)");

                // 3. 벽 뒤 적 0회
                GameObject wall = new GameObject("AzureDragonWall") { hideFlags = HideFlags.HideAndDontSave, layer = LayerMask.NameToLayer("Wall") };
                cleanup.Add(wall);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.5f, 6f);
                wall.transform.position = rightMuzzle + new Vector2(2f * RangeScale, 0f);
                enemyObj.transform.position = rightMuzzle + new Vector2(4f * RangeScale, 0f);
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                ResetCooldown();
                weapon.AttackWithGenericCharge(Vector2.right, default, 1f);
                weapon.ResetGenericChargeMultiplier();
                StepAttackToEnd();
                if (enemy.hits != 0) failures.Add($"[벽 뒤] 적중={enemy.hits} (기대 0)");
                Object.DestroyImmediate(wall);

                // 4. 멀리 있는 적이 가까운 적보다 늦게 맞는지
                GameObject farEnemyObj = new GameObject("AzureDragonFarDummy") { hideFlags = HideFlags.HideAndDontSave, tag = "Enemy" };
                cleanup.Add(farEnemyObj);
                farEnemyObj.AddComponent<CircleCollider2D>().radius = 0.1f;
                DummyTarget farEnemy = farEnemyObj.AddComponent<DummyTarget>();

                float simTime = 0f;
                enemy.clock = () => simTime;
                farEnemy.clock = () => simTime;
                enemyObj.transform.position = rightMuzzle + new Vector2(2.5f * RangeScale, 0f);
                farEnemyObj.transform.position = rightMuzzle + new Vector2(5.8f * RangeScale, 0f);
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                farEnemy.ResetStats();
                ResetCooldown();
                weapon.ResetGenericChargeMultiplier();
                weapon.Attack(Vector2.right);
                StepAttackToEnd(t => simTime = t);
                float nearHitTime = enemy.firstHitTime;
                float farHitTime = farEnemy.firstHitTime;
                if (enemy.hits != 1 || farEnemy.hits != 1 || !(farHitTime > nearHitTime))
                {
                    failures.Add($"[시간차 판정] near={enemy.hits}@{nearHitTime:F3}s, far={farEnemy.hits}@{farHitTime:F3}s");
                }

                // 5. 충전 50% (기본 판정: 거리 6.3에서 0회, 거리 2.1에서 피해 1.5배) 및 100% (피해 2배)
                farEnemyObj.SetActive(false);
                enemyObj.transform.position = rightMuzzle + new Vector2(3f * RangeScale, 0f);
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                ResetCooldown();
                weapon.ResetGenericChargeMultiplier();
                weapon.Attack(Vector2.right);
                StepAttackToEnd();
                float baseDamage = enemy.totalDamage;

                enemy.ResetStats();
                ResetCooldown();
                weapon.AttackWithGenericCharge(Vector2.right, default, 0.5f);
                weapon.ResetGenericChargeMultiplier();
                StepAttackToEnd();
                float halfChargeDamage = enemy.totalDamage;

                enemy.ResetStats();
                ResetCooldown();
                weapon.AttackWithGenericCharge(Vector2.right, default, 1f);
                weapon.ResetGenericChargeMultiplier();
                StepAttackToEnd();
                float fullChargeDamage = enemy.totalDamage;

                if (baseDamage <= 0f ||
                    Mathf.Abs(halfChargeDamage / baseDamage - 1.5f) > 0.01f ||
                    Mathf.Abs(fullChargeDamage / baseDamage - 2.0f) > 0.01f)
                {
                    failures.Add($"[충전 피해 배율] base={baseDamage:F2}, 50%={halfChargeDamage:F2}, 100%={fullChargeDamage:F2}");
                }

                enemyObj.transform.position = (Vector2)root.transform.position + new Vector2(9f * RangeScale, 0f);
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                ResetCooldown();
                weapon.AttackWithGenericCharge(Vector2.right, default, 0.5f);
                weapon.ResetGenericChargeMultiplier();
                StepAttackToEnd();
                if (enemy.hits != 0) failures.Add($"[충전 50% 거리 {9f * RangeScale:F2}] 적중={enemy.hits} (기대 0)");

                if (failures.Count == hitFailBefore)
                {
                    passes.Add($"전투 판정 검증: 3방향 거리·경계(기본 {normalMax:F2}/차징 {chargedMax:F2})·화면 밖·측면 {2.5f * RangeScale:F2}·벽 가림·시간차(근={nearHitTime:F2}s<원={farHitTime:F2}s)·50%(1.5x,거리{9f * RangeScale:F2}=0)·100%(2.0x) 모두 통과");
                }

                // 6. 적중 즉시 무기 비활성화 재진입 안전성 검증 (기본·차징 각각)
                int reentryFailBefore = failures.Count;
                farEnemyObj.SetActive(true);
                AimWeapon(Vector2.right);
                rightMuzzle = weapon.firePoint.position;
                enemyObj.transform.position = rightMuzzle + new Vector2(2.5f * RangeScale, 0f);
                farEnemyObj.transform.position = rightMuzzle + new Vector2(5.0f * RangeScale, 0f);
                Physics2D.SyncTransforms();

                foreach (bool testCharged in new[] { false, true })
                {
                    string mode = testCharged ? "차징" : "기본";
                    weapon.gameObject.SetActive(true);
                    enemy.ResetStats();
                    farEnemy.ResetStats();
                    enemy.onHit = () =>
                    {
                        weapon.gameObject.SetActive(false);
                        Call(weapon, "OnDisable");
                    };
                    ResetCooldown();
                    weapon.ResetGenericChargeMultiplier();

                    try
                    {
                        if (testCharged) weapon.AttackWithGenericCharge(Vector2.right, default, 1f);
                        else weapon.Attack(Vector2.right);
                        weapon.ResetGenericChargeMultiplier();
                        StepAttackToEnd();
                    }
                    catch (Exception ex)
                    {
                        failures.Add($"[재진입 {mode}] 예외 발생: {ex.GetType().Name}: {ex.Message}");
                    }

                    if (weapon.HasActiveAttacks || enemy.hits != 1 || farEnemy.hits != 0)
                    {
                        failures.Add($"[재진입 {mode}] HasActiveAttacks={weapon.HasActiveAttacks}, front={enemy.hits}(기대 1), rear={farEnemy.hits}(기대 0)");
                    }

                    // 다시 켜서 공격하면 앞·뒤 적 모두 정상 적중
                    enemy.onHit = null;
                    weapon.gameObject.SetActive(true);
                    enemy.ResetStats();
                    farEnemy.ResetStats();
                    ResetCooldown();
                    if (testCharged) weapon.AttackWithGenericCharge(Vector2.right, default, 1f);
                    else weapon.Attack(Vector2.right);
                    weapon.ResetGenericChargeMultiplier();
                    StepAttackToEnd();
                    if (enemy.hits != 1 || farEnemy.hits != 1)
                    {
                        failures.Add($"[재진입 복구 {mode}] front={enemy.hits}(기대 1), rear={farEnemy.hits}(기대 1)");
                    }
                }

                if (failures.Count == reentryFailBefore)
                {
                    passes.Add("재진입 안전성 검증: 적중 즉시 비활성화 시 기본·차징 모두 예외 0건, HasActiveAttacks=false, 뒤쪽 적 0회, 재활성화 후 정상 적중 확인");
                }

                // 7. 피격 이펙트 생성 수·조준 방향 회전·교대 상하 반전 검증
                int vfxFailBefore = failures.Count;
                GameObject midEnemyObj = new GameObject("AzureDragonMidDummy") { hideFlags = HideFlags.HideAndDontSave, tag = "Enemy" };
                cleanup.Add(midEnemyObj);
                midEnemyObj.AddComponent<CircleCollider2D>().radius = 0.1f;
                DummyTarget midEnemy = midEnemyObj.AddComponent<DummyTarget>();

                foreach (Vector2 vfxAim in new[] { Vector2.right, Vector2.left })
                {
                    DestroySpawnedEffects();
                    AimWeapon(vfxAim);
                    Vector2 muzzlePos = weapon.firePoint.position;
                    enemyObj.transform.position = muzzlePos + vfxAim * (2.0f * RangeScale);
                    midEnemyObj.transform.position = muzzlePos + vfxAim * (3.8f * RangeScale);
                    farEnemyObj.transform.position = muzzlePos + vfxAim * (5.2f * RangeScale);
                    Physics2D.SyncTransforms();

                    enemy.ResetStats();
                    midEnemy.ResetStats();
                    farEnemy.ResetStats();
                    ResetCooldown();
                    weapon.ResetGenericChargeMultiplier();

                    List<PooledVFXAnimationEvent> spawnedInOrder = new List<PooledVFXAnimationEvent>();
                    void CollectNewHitEffects()
                    {
                        foreach (PooledVFXAnimationEvent vfx in Object.FindObjectsOfType<PooledVFXAnimationEvent>())
                        {
                            if (vfx != null && !spawnedInOrder.Contains(vfx))
                            {
                                spawnedInOrder.Add(vfx);
                            }
                        }
                    }

                    weapon.Attack(vfxAim);
                    CollectNewHitEffects();
                    StepAttackToEnd(_ => CollectNewHitEffects(), destroyEffects: false);
                    CollectNewHitEffects();

                    int totalHits = enemy.hits + midEnemy.hits + farEnemy.hits;
                    float expectedAngle = Mathf.Atan2(vfxAim.y, vfxAim.x) * Mathf.Rad2Deg;
                    if (totalHits != 3 || spawnedInOrder.Count != totalHits)
                    {
                        failures.Add($"[피격 이펙트 {vfxAim}] 적중={totalHits}, 생성={spawnedInOrder.Count} (기대 3)");
                    }
                    else
                    {
                        for (int k = 0; k < spawnedInOrder.Count; k++)
                        {
                            float zAngle = spawnedInOrder[k].transform.eulerAngles.z;
                            if (Mathf.Abs(Mathf.DeltaAngle(zAngle, expectedAngle)) > 0.1f)
                            {
                                failures.Add($"[피격 회전 {vfxAim}] #{k} z={zAngle:F1} (기대 {expectedAngle:F1})");
                            }
                            if (k > 0)
                            {
                                bool prevFlip = spawnedInOrder[k - 1].GetComponent<SpriteRenderer>().flipY;
                                bool curFlip = spawnedInOrder[k].GetComponent<SpriteRenderer>().flipY;
                                if (prevFlip == curFlip)
                                {
                                    failures.Add($"[피격 반전 {vfxAim}] #{k - 1}({prevFlip})와 #{k}({curFlip})가 교대되지 않음");
                                }
                            }
                        }
                    }

                    DestroySpawnedEffects();
                }

                Object.DestroyImmediate(midEnemyObj);
                Object.DestroyImmediate(farEnemyObj);

                if (failures.Count == vfxFailBefore)
                {
                    passes.Add("피격 이펙트 검증: 좌/우 조준 각 3회 적중 시 이펙트 3개 생성, 조준 방향 회전 일치, 순차 상하 반전 교대 확인");
                }

                // 8. 모으기 이펙트 검증 (0%, 50%, 100%, 32~55 반복, 재사용 초기화)
                int chargeFailBefore = failures.Count;
                GameObject chargeObj = Object.Instantiate(runtimeData.chargeEffectPrefab, weapon.transform, false);
                chargeObj.hideFlags = HideFlags.HideAndDontSave;
                cleanup.Add(chargeObj);
                AzureDragonChargeEffect chargeEffect = chargeObj.GetComponent<AzureDragonChargeEffect>();

                SetField(combat, "genericChargeTime", 0f);
                chargeEffect.Step(0f);
                int frame0 = chargeEffect.CurrentFrameIndex;

                SetField(combat, "genericChargeTime", 0.5f);
                chargeEffect.Step(0f);
                int frame50 = chargeEffect.CurrentFrameIndex;

                SetField(combat, "genericChargeTime", 1.0f);
                chargeEffect.Step(0f);
                int frame100Start = chargeEffect.CurrentFrameIndex;
                chargeEffect.Step(FrameDuration);
                int frame100Flash2 = chargeEffect.CurrentFrameIndex;
                chargeEffect.Step(FrameDuration);
                int frame100LoopStart = chargeEffect.CurrentFrameIndex;

                for (int i = 0; i < 23; i++) chargeEffect.Step(FrameDuration);
                int frame100LoopEnd = chargeEffect.CurrentFrameIndex;
                chargeEffect.Step(FrameDuration);
                int frame100Wrapped = chargeEffect.CurrentFrameIndex;

                if (frame0 != 0 || frame50 != 15 || frame100Start != 30 ||
                    frame100Flash2 != 31 || frame100LoopStart != 32 ||
                    frame100LoopEnd != 55 || frame100Wrapped != 32)
                {
                    failures.Add($"[모으기 프레임] 0%={frame0}(0), 50%={frame50}(15), 100%={frame100Start}(30)->{frame100Flash2}(31)->{frame100LoopStart}(32)..{frame100LoopEnd}(55)->{frame100Wrapped}(32)");
                }

                chargeObj.SetActive(false);
                SetField(combat, "genericChargeTime", 0f);
                chargeObj.SetActive(true);
                chargeEffect.Step(0f);
                if (chargeEffect.CurrentFrameIndex != 0 || chargeEffect.IsFullChargePlaying)
                {
                    failures.Add($"[모으기 재사용] frame={chargeEffect.CurrentFrameIndex}, full={chargeEffect.IsFullChargePlaying}");
                }

                if (failures.Count == chargeFailBefore)
                {
                    passes.Add($"모으기 이펙트 검증: 0%={frame0}, 50%={frame50}, 100%={frame100Start}->{frame100Flash2}->{frame100LoopStart}..{frame100LoopEnd}->{frame100Wrapped} 반복 및 재사용 초기화 확인");
                }

                // 9. 캡처 생성 (플레이어 + 실제로 맞는 적 배치 + 시간 경과에 맞춘 피격 이펙트 포함)
                enemyObj.SetActive(false);
                chargeObj.SetActive(false);
                GenerateCaptures(root, combat, weapon, chargeObj, chargeEffect, AimWeapon, ResetCooldown, cleanup);
                passes.Add("캡처 PNG 11종 생성 완료: idle(우/좌), charge(50%/가득), attack(5/8/9, 좌8), charged(7/10/12) + 피격 이펙트 포함");
            }
            finally
            {
                DestroySpawnedEffects();
                foreach (Object obj in cleanup)
                {
                    if (obj != null) Object.DestroyImmediate(obj);
                }
                foreach (Camera cam in disabledCameras)
                {
                    if (cam != null) cam.enabled = true;
                }
            }
        }

        private static void GenerateCaptures(
            GameObject root,
            PlayerCombat combat,
            AzureDragonWeapon weapon,
            GameObject chargeObj,
            AzureDragonChargeEffect chargeEffect,
            Action<Vector2> aimWeapon,
            Action resetCooldown,
            List<Object> cleanup)
        {
            Texture2D markerTex = CreateMarkerTexture();
            cleanup.Add(markerTex);
            Sprite markerSprite = Sprite.Create(markerTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 32f);
            cleanup.Add(markerSprite);

            // 정면 + 위아래 1칸 오프셋 위치에 실제 피격 가능한 더미 적 배치 (총구 기준)
            Vector2[] enemyLayouts =
            {
                new Vector2(2.5f, 0f) * RangeScale,
                new Vector2(3.8f, 1.0f) * RangeScale,
                new Vector2(5.0f, 0f) * RangeScale,
                new Vector2(5.8f, -1.0f) * RangeScale,
                new Vector2(8.0f, 0f) * RangeScale
            };
            Color[] enemyColors =
            {
                new Color(1f, 0.35f, 0.35f, 0.95f),
                new Color(1f, 0.55f, 0.35f, 0.95f),
                new Color(1f, 0.7f, 0.25f, 0.95f),
                new Color(0.95f, 0.85f, 0.3f, 0.95f),
                new Color(0.95f, 0.95f, 0.45f, 0.95f)
            };

            GameObject enemyGroup = new GameObject("CaptureEnemies") { hideFlags = HideFlags.HideAndDontSave };
            cleanup.Add(enemyGroup);
            DummyTarget[] captureEnemies = new DummyTarget[enemyLayouts.Length];
            for (int i = 0; i < enemyLayouts.Length; i++)
            {
                GameObject e = new GameObject($"CaptureEnemy_{i}") { hideFlags = HideFlags.HideAndDontSave, tag = "Enemy" };
                e.transform.SetParent(enemyGroup.transform, false);
                SpriteRenderer sr = e.AddComponent<SpriteRenderer>();
                sr.sprite = markerSprite;
                sr.color = enemyColors[i];
                sr.sortingOrder = 1;
                CircleCollider2D col = e.AddComponent<CircleCollider2D>();
                col.radius = 0.15f;
                captureEnemies[i] = e.AddComponent<DummyTarget>();
            }

            void PlaceCaptureEnemies(Vector2 aim)
            {
                Vector2 dir = aim.normalized;
                Vector2 muzzle = weapon.firePoint.position;
                for (int i = 0; i < enemyLayouts.Length; i++)
                {
                    Vector2 layout = enemyLayouts[i];
                    // 위아래 1칸(Y)은 항상 화면 기준 상하로 배치
                    Vector2 pos = muzzle + dir * layout.x + new Vector2(0f, layout.y);
                    captureEnemies[i].transform.position = pos;
                    captureEnemies[i].ResetStats();
                }
                Physics2D.SyncTransforms();
            }

            Sprite[] attackFrames = AssetDatabase.LoadAllAssetsAtPath(AttackSheetPath)
                .OfType<Sprite>().OrderByDescending(s => s.rect.y).ThenBy(s => s.rect.x).ToArray();
            Sprite[] chargedFrames = AssetDatabase.LoadAllAssetsAtPath(ChargedSheetPath)
                .OfType<Sprite>().OrderByDescending(s => s.rect.y).ThenBy(s => s.rect.x).ToArray();
            Sprite[] hitFrames = AssetDatabase.LoadAllAssetsAtPath(HitSheetPath)
                .OfType<Sprite>().OrderByDescending(s => s.rect.y).ThenBy(s => s.rect.x).ToArray();

            void CaptureAttackFrame(Vector2 aim, bool charged, int frameNum, Vector3 camOffset, float orthoSize, string captureName)
            {
                DestroySpawnedEffects();
                aimWeapon(aim);
                PlaceCaptureEnemies(aim);
                resetCooldown();
                weapon.ResetGenericChargeMultiplier();

                Dictionary<PooledVFXAnimationEvent, float> spawnTimes = new Dictionary<PooledVFXAnimationEvent, float>();
                void RecordNewHitVfx(float time)
                {
                    foreach (PooledVFXAnimationEvent vfx in Object.FindObjectsOfType<PooledVFXAnimationEvent>())
                    {
                        if (vfx != null && !spawnTimes.ContainsKey(vfx))
                        {
                            spawnTimes[vfx] = time;
                        }
                    }
                }

                if (charged) weapon.AttackWithGenericCharge(aim, default, 1f);
                else weapon.Attack(aim);
                weapon.ResetGenericChargeMultiplier();
                RecordNewHitVfx(0f);

                int targetStep = frameNum - 1;
                for (int step = 1; step <= targetStep; step++)
                {
                    weapon.AdvanceActiveAttacks(FrameDuration);
                    RecordNewHitVfx(step * FrameDuration);
                }

                float targetTime = targetStep * FrameDuration;
                Sprite[] dragonFrames = charged ? chargedFrames : attackFrames;
                ShotgunBlastEffect blast = Object.FindObjectsOfType<ShotgunBlastEffect>().FirstOrDefault();
                if (blast != null && targetStep >= 0 && targetStep < dragonFrames.Length)
                {
                    blast.GetComponent<SpriteRenderer>().sprite = dragonFrames[targetStep];
                }

                // 맞은 뒤 지난 시간에 맞는 피격 프레임 적용 (재생이 끝난 이펙트는 숨김)
                foreach (KeyValuePair<PooledVFXAnimationEvent, float> pair in spawnTimes)
                {
                    if (pair.Key == null) continue;
                    float age = targetTime - pair.Value;
                    int hitFrameIdx = Mathf.FloorToInt((age + 0.0001f) / FrameDuration);
                    SpriteRenderer hitSr = pair.Key.GetComponent<SpriteRenderer>();
                    if (hitFrameIdx < 0 || hitFrameIdx >= hitFrames.Length)
                    {
                        hitSr.enabled = false;
                    }
                    else
                    {
                        hitSr.enabled = true;
                        hitSr.sprite = hitFrames[hitFrameIdx];
                        hitSr.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
                    }
                }

                CaptureScene(root.transform.position + camOffset, orthoSize, captureName);
                while (weapon.HasActiveAttacks) weapon.AdvanceActiveAttacks(FrameDuration);
                DestroySpawnedEffects();
            }

            // 1) 오른쪽/왼쪽 조준 대기
            aimWeapon(Vector2.right);
            PlaceCaptureEnemies(Vector2.right);
            CaptureScene(root.transform.position + new Vector3(1.5f, 0f, 0f), 3.0f, "idle-right");

            aimWeapon(Vector2.left);
            PlaceCaptureEnemies(Vector2.left);
            CaptureScene(root.transform.position + new Vector3(-1.5f, 0f, 0f), 3.0f, "idle-left");

            // 2) 모으기 50% / 가득
            aimWeapon(Vector2.right);
            PlaceCaptureEnemies(Vector2.right);
            chargeObj.SetActive(true);
            SetField(combat, "genericChargeTime", 0.5f);
            chargeEffect.Step(0f);
            CaptureScene(root.transform.position + new Vector3(1.5f, 0f, 0f), 3.0f, "charge-50");

            SetField(combat, "genericChargeTime", 1.0f);
            chargeEffect.Step(0f);
            chargeEffect.Step(FrameDuration);
            chargeEffect.Step(FrameDuration);
            CaptureScene(root.transform.position + new Vector3(1.5f, 0f, 0f), 3.0f, "charge-full");
            chargeObj.SetActive(false);

            // 3) 기본 공격 5·8·9번째 (우) + 8번째 (좌)
            foreach (int frameNum in new[] { 5, 8, 9 })
            {
                CaptureAttackFrame(Vector2.right, false, frameNum, new Vector3(3.5f, 0f, 0f), 4.6f, $"attack-{frameNum}");
            }
            CaptureAttackFrame(Vector2.left, false, 8, new Vector3(-3.5f, 0f, 0f), 4.6f, "attack-left-8");

            // 4) 차징 공격 7·10·12번째 (우)
            foreach (int frameNum in new[] { 7, 10, 12 })
            {
                CaptureAttackFrame(Vector2.right, true, frameNum, new Vector3(4.5f, 0f, 0f), 5.0f, $"charged-{frameNum}");
            }
        }

        private static Texture2D CreateMarkerTexture()
        {
            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                hideFlags = HideFlags.HideAndDontSave
            };
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color fill = Color.white;
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    int dx = Mathf.Abs(x - 7);
                    int dy = Mathf.Abs(y - 7);
                    bool inDiamond = dx + dy <= 6;
                    tex.SetPixel(x, y, inDiamond ? fill : clear);
                }
            }
            tex.Apply();
            return tex;
        }

        private static void CaptureScene(Vector3 center, float orthoSize, string name)
        {
            GameObject camObj = new GameObject("AzureDragonCaptureCam") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture rt = new RenderTexture(960, 540, 24);
            Texture2D img = new Texture2D(960, 540, TextureFormat.RGB24, false);
            RenderTexture prev = RenderTexture.active;
            Material unlit = new Material(Shader.Find("Sprites/Default"));
            SpriteRenderer[] renderers = Object.FindObjectsOfType<SpriteRenderer>();
            Material[] originalMaterials = renderers.Select(r => r.sharedMaterial).ToArray();
            try
            {
                foreach (SpriteRenderer r in renderers) r.sharedMaterial = unlit;
                Camera cam = camObj.AddComponent<Camera>();
                cam.transform.position = new Vector3(center.x, center.y, -10f);
                cam.orthographic = true;
                cam.orthographicSize = orthoSize;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(42, 52, 58, 255);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                img.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                img.Apply();
                File.WriteAllBytes($"{OutputDir}/capture-{name}.png", img.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) renderers[i].sharedMaterial = originalMaterials[i];
                }
                RenderTexture.active = prev;
                Object.DestroyImmediate(camObj);
                Object.DestroyImmediate(img);
                Object.DestroyImmediate(unlit);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        private static void DestroySpawnedEffects()
        {
            foreach (ShotgunBlastEffect blast in Object.FindObjectsOfType<ShotgunBlastEffect>())
            {
                if (blast != null) Object.DestroyImmediate(blast.gameObject);
            }
            foreach (PooledVFXAnimationEvent vfx in Object.FindObjectsOfType<PooledVFXAnimationEvent>())
            {
                if (vfx != null) Object.DestroyImmediate(vfx.gameObject);
            }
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

        private static object Call(object target, string name, params object[] args)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(
                    name,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly,
                    null,
                    args.Select(a => a.GetType()).ToArray(),
                    null);
                if (method != null) return method.Invoke(target, args);
            }
            return null;
        }

        private static void SetField(object target, string name, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }
    }
}

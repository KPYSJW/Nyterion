using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class KatanaWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Katana.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Katana.prefab";
        public const string HitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/KatanaHitVFX.prefab";
        public const string ElementEffectsPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ElementEffects/KatanaElementEffects.asset";
        public const string TatamiRollDataPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/TatamiRoll.asset";

        private const string SpearDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Spear.asset";
        private const string SpearPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Spear.prefab";
        private const string SpearHitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SpearHitVFX.prefab";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string EpicRelicGachaPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset";
        private const string AfterimageSetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/AfterimageSet.asset";
        private const string TatamiRollSpritePath = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility/TatamiRoll.png";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Katana";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Katana";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Katana";
        private const string AudioFolder = "Assets/Nytherion/Audio/Weapons";
        private const string ExistingMeleePrefabFolder = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated";


        private const string KatanaUniqueId = "a4d7c2f9-61be-4835-8f0c-27e9b5d3146a";
        private const string KatanaNameKr = "카타나";
        private const string KatanaNameEn = "Katana";
        private const string KatanaDescKr = "칼집에서 뽑는 순간 베는 칼입니다. 네 번째 공격은 더 크게 벱니다.";
        private const string KatanaDescEn = "A blade that cuts the instant it is drawn. The fourth attack is a larger slash.";

        private const string TatamiRollRelicName = "TatamiRoll";
        private const string TatamiRollNameKr = "다다미 묶음";
        private const string TatamiRollNameEn = "Tatami Roll";
        private const string TatamiRollDescKr = "[카타나 전용]\n• 네 번째 공격이 여섯 번 연달아 베는 공격으로 변경\n• 다섯 번은 공격력의 35%, 마지막은 120% 피해 (레벨당 타격마다 +5%)";
        private const string TatamiRollDescEn = "[Katana Only]\n• The fourth attack becomes six rapid slashes\n• Five slashes deal 35% attack damage and the last deals 120% (+5% per hit / Lv)";
        private const string AfterimageSeriesId = "AfterimageSeries";
        private const int EpicRelicGachaWeight = 100;

        private const int BodyFramesPerTier = 10;
        private const int HitFramesPerCue = 7;
        private const int ExpectedAttackFramesPerBundle = 47;
        private const int ExpectedTotalHitSprites = 70;
        private const float MeleePaceFloor = 0.5f;
        private const float TargetHitsTolerance = 0.01f;
        private const float FloatTolerance = 0.001f;

        private static readonly (Rarity rarity, string suffix)[] TierSpecs =
        {
            (Rarity.Common, "Common"),
            (Rarity.Uncommon, "Uncommon"),
            (Rarity.Rare, "Rare"),
            (Rarity.Epic, "Epic"),
            (Rarity.Legendary, "Legendary")
        };

        private static readonly EquipmentTrait[] AllElements =
        {
            EquipmentTrait.Fire,
            EquipmentTrait.Ice,
            EquipmentTrait.Lightning,
            EquipmentTrait.Poison,
            EquipmentTrait.Curse,
            EquipmentTrait.Holy,
            EquipmentTrait.Demonic
        };

        private static readonly float[] TargetHitsPerSec = { 1.83f, 1.94f, 2.05f, 2.17f, 2.29f };
        private static readonly float[] RaritySizeMultipliers = { 1f, 1.04f, 1.08f, 1.12f, 1.16f };

        private static readonly string[] ExistingMeleeWeaponNames =
        {
            "BattleStaff",
            "GreatSword",
            "Hammer",
            "Hatchet",
            "Spear",
            "TwinDagger",
            "Whip"
        };

        private static readonly string[] AllHitKeyNames =
        {
            "Draw",
            "Return",
            "Cross1",
            "Cross2",
            "Great",
            "Flurry1",
            "Flurry2",
            "Flurry3",
            "Flurry4",
            "Flurry5"
        };

        private readonly struct HitSpec
        {
            public readonly int tick;
            public readonly float damageRatio;
            public readonly float range;
            public readonly float lineWidth;
            public readonly string hitKey;

            public HitSpec(int tick, float damageRatio, float range, float lineWidth, string hitKey)
            {
                this.tick = tick;
                this.damageRatio = damageRatio;
                this.range = range;
                this.lineWidth = lineWidth;
                this.hitKey = hitKey;
            }
        }

        private readonly struct ActionSpec
        {
            public readonly string name;
            public readonly int[] bodyIndices;
            public readonly int effectTick;
            public readonly int effectFrameCount;
            public readonly HitSpec[] hits;
            public readonly int[] drawSoundTicks;

            public ActionSpec(
                string name,
                int[] bodyIndices,
                int effectTick,
                int effectFrameCount,
                HitSpec[] hits,
                int[] drawSoundTicks)
            {
                this.name = name;
                this.bodyIndices = bodyIndices;
                this.effectTick = effectTick;
                this.effectFrameCount = effectFrameCount;
                this.hits = hits;
                this.drawSoundTicks = drawSoundTicks;
            }
        }

        private static readonly int[] DrawBodyIndices =
        {
            1, 2, 3, 4, 4,
            6, 6, 7, 7, 8, 9, 5, 5,
            3, 2, 1, 0, 0
        };

        private static readonly int[] CrossBodyIndices =
        {
            1, 2, 3, 4, 4,
            6, 6, 7, 7, 8, 9, 5, 5, 5, 5,
            3, 2, 1, 0, 0
        };

        private static readonly int[] GreatBodyIndices =
        {
            1, 2, 2, 3, 4, 4,
            6, 6, 7, 7, 8, 9, 5, 5, 5,
            3, 2, 1, 0, 0,
            0, 0, 0, 0, 0, 0
        };

        private static readonly int[] FlurryBodyIndices =
        {
            1, 2, 2, 3, 4, 4,
            6, 6, 7, 7, 8, 9, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5,
            3, 2, 1, 0, 0,
            0, 0, 0, 0, 0, 0
        };

        private static readonly ActionSpec[] ComboActionSpecs =
        {
            new ActionSpec(
                "Draw",
                DrawBodyIndices,
                5,
                7,
                new[] { new HitSpec(6, 1.0f, 112f, 90f, "Draw") },
                new[] { 5 }),
            new ActionSpec(
                "Return",
                DrawBodyIndices,
                5,
                7,
                new[] { new HitSpec(6, 1.0f, 104f, 100f, "Return") },
                new[] { 5 }),
            new ActionSpec(
                "Cross",
                CrossBodyIndices,
                5,
                8,
                new[]
                {
                    new HitSpec(6, 0.6f, 98f, 104f, "Cross1"),
                    new HitSpec(9, 0.6f, 98f, 104f, "Cross2")
                },
                new[] { 5 }),
            new ActionSpec(
                "Great",
                GreatBodyIndices,
                6,
                8,
                new[] { new HitSpec(7, 1.6f, 124f, 100f, "Great") },
                new[] { 6 })
        };

        private static readonly ActionSpec FlurryActionSpec = new ActionSpec(
            "Flurry",
            FlurryBodyIndices,
            6,
            17,
            new[]
            {
                new HitSpec(7,  0.35f,  94f, 100f, "Flurry1"),
                new HitSpec(9,  0.35f,  94f, 100f, "Flurry2"),
                new HitSpec(11, 0.35f,  94f, 100f, "Flurry3"),
                new HitSpec(13, 0.35f,  94f, 100f, "Flurry4"),
                new HitSpec(14, 0.35f,  94f, 100f, "Flurry5"),
                new HitSpec(17, 1.20f, 124f, 100f, "Great")
            },
            new[] { 6, 10, 16 });

        [MenuItem("Tools/Nytherion/Katana/카타나 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("카타나(Katana) 에셋은 편집 모드에서 생성해 주세요.");
            }

            EnsureFolder(Path.GetDirectoryName(HitVfxPrefabPath).Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(WeaponPrefabPath).Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(TatamiRollDataPath).Replace('\\', '/'));

            WeaponData spearData = AssetDatabase.LoadAssetAtPath<WeaponData>(SpearDataPath);
            GameObject spearPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpearPrefabPath);
            GameObject spearHitVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpearHitVfxPrefabPath);
            MeleeElementEffectData elementEffects = AssetDatabase.LoadAssetAtPath<MeleeElementEffectData>(ElementEffectsPath);
            ItemDatabaseSO itemDatabase = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO epicRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicGachaPoolPath);
            RelicSetBonusData afterimageSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AfterimageSetPath);
            Sprite tatamiRollSprite = LoadSingleSprite(TatamiRollSpritePath);

            if (spearData == null || spearPrefab == null || spearHitVfxPrefab == null ||
                elementEffects == null || itemDatabase == null || relicDatabase == null ||
                epicRelicPool == null || afterimageSet == null)
            {
                throw new InvalidOperationException(
                    $"필수 참조 에셋 누락 (SpearData={spearData != null}, SpearPrefab={spearPrefab != null}, " +
                    $"SpearHitVFX={spearHitVfxPrefab != null}, KatanaElementEffects={elementEffects != null}, " +
                    $"ItemDatabase={itemDatabase != null}, RelicDatabase={relicDatabase != null}, " +
                    $"EpicRelicPool={epicRelicPool != null}, AfterimageSet={afterimageSet != null})");
            }

            SpriteRenderer spearWeaponRenderer = spearPrefab.GetComponent<SpriteRenderer>();
            SpriteRenderer spearHitRenderer = spearHitVfxPrefab.GetComponent<SpriteRenderer>();
            if (spearWeaponRenderer == null || spearHitRenderer == null)
            {
                throw new InvalidOperationException("Spear.prefab 또는 SpearHitVFX.prefab의 SpriteRenderer를 찾지 못했습니다.");
            }

            // 1. 등급별 무기 스프라이트·아이콘 로드
            WeaponTierVisual[] tierVisuals = new WeaponTierVisual[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                Sprite held = LoadSingleSprite($"{WeaponSpriteFolder}/Katana_{suffix}.png");
                Sprite icon = LoadSingleSprite($"{WeaponIconFolder}/Katana_{suffix}_Icon.png");
                tierVisuals[t] = new WeaponTierVisual
                {
                    rarity = TierSpecs[t].rarity,
                    weaponSprite = held,
                    icon = icon
                };
            }

            // 2. 본체·공격·피격 스프라이트 시트 로드
            Dictionary<string, Sprite>[] bodySheets = new Dictionary<string, Sprite>[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                bodySheets[t] = LoadSpriteMap($"{WeaponSpriteFolder}/KatanaBody_{TierSpecs[t].suffix}.png");
            }

            Dictionary<string, Sprite> baseAttackSheet = LoadSpriteMap($"{VfxSpriteFolder}/KatanaAttack_Base.png");
            Dictionary<string, Sprite> epicAttackSheet = LoadSpriteMap($"{VfxSpriteFolder}/KatanaAttack_Epic.png");
            Dictionary<string, Sprite> legendaryAttackSheet = LoadSpriteMap($"{VfxSpriteFolder}/KatanaAttack_Legendary.png");
            Dictionary<string, Sprite> hitSheet = LoadSpriteMap($"{VfxSpriteFolder}/KatanaHit.png");

            // 3. 오디오 클립 로드
            AudioClip[] drawClips = LoadAudioClips("Katana_Draw_", 4);
            AudioClip[] sheathClips = LoadAudioClips("Katana_Sheath_", 3);
            ComboMeleeWeapon.SoundSet[] katanaSounds =
            {
                new ComboMeleeWeapon.SoundSet { clips = drawClips, volume = 0.5f },
                new ComboMeleeWeapon.SoundSet { clips = sheathClips, volume = 0.35f }
            };

            // 4. KatanaHitVFX.prefab 생성/갱신 (Animator 없음, MeleeHitFrameEffect 사용)
            Sprite[] defaultHitFrames = ExtractSequence(hitSheet, "KatanaHit_Draw_", HitFramesPerCue);
            GameObject hitVfxPrefab = CreateOrUpdatePrefab(HitVfxPrefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                Animator oldAnimator = root.GetComponent<Animator>();
                if (oldAnimator != null) Object.DestroyImmediate(oldAnimator);

                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = defaultHitFrames[0];
                sr.sharedMaterial = spearHitRenderer.sharedMaterial;
                sr.color = Color.white;
                sr.sortingLayerID = spearHitRenderer.sortingLayerID;
                sr.sortingOrder = spearHitRenderer.sortingOrder;
                sr.flipX = false;
                sr.flipY = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject pooledSo = new SerializedObject(pooled);
                pooledSo.FindProperty("poolTag").stringValue = "KatanaHitVFX";
                pooledSo.FindProperty("animationStates").arraySize = 0;
                pooledSo.FindProperty("useUprightTravelDirection").boolValue = true;
                pooledSo.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                pooledSo.ApplyModifiedPropertiesWithoutUndo();

                MeleeHitFrameEffect frameEffect = EnsureComponent<MeleeHitFrameEffect>(root);
                SetPrivateField(frameEffect, "defaultFrames", defaultHitFrames);
                EditorUtility.SetDirty(frameEffect);
            });

            // 5. 콤보 동작 4개 + 유물 대체 동작 Flurry 구성
            ComboMeleeWeapon.Pose defaultPose = new ComboMeleeWeapon.Pose
            {
                angle = 196f,
                reach = 3f,
                flip = false,
                grip = 26f,
                secondAngle = 0f,
                secondReach = 0f,
                secondFlip = false
            };

            ComboMeleeWeapon.Step[] comboSteps = new ComboMeleeWeapon.Step[ComboActionSpecs.Length];
            for (int a = 0; a < ComboActionSpecs.Length; a++)
            {
                comboSteps[a] = BuildStep(
                    ComboActionSpecs[a],
                    defaultPose,
                    bodySheets,
                    baseAttackSheet,
                    epicAttackSheet,
                    legendaryAttackSheet,
                    hitSheet);
            }

            ComboMeleeWeapon.Step flurryStep = BuildStep(
                FlurryActionSpec,
                defaultPose,
                bodySheets,
                baseAttackSheet,
                epicAttackSheet,
                legendaryAttackSheet,
                hitSheet);

            // 6. 무기 프리팹 Katana.prefab 생성/갱신
            GameObject weaponPrefabObj = CreateOrUpdatePrefab(WeaponPrefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = tierVisuals[0].weaponSprite;
                sr.sharedMaterial = spearWeaponRenderer.sharedMaterial;
                sr.color = Color.white;
                sr.sortingLayerID = spearWeaponRenderer.sortingLayerID;
                sr.sortingOrder = spearWeaponRenderer.sortingOrder;
                sr.flipX = false;
                sr.flipY = false;

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = null;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;

                ComboMeleeWeapon combo = EnsureComponent<ComboMeleeWeapon>(root);
                SetPrivateField(combo, "weaponData", null);
                SetPrivateField(combo, "damageMultiplier", 1f);
                SetPrivateField(combo, "animator", animator);
                SetPrivateField(combo, "comboSteps", comboSteps);
                SetPrivateField(combo, "dashStep", new ComboMeleeWeapon.Step());
                SetPrivateField(combo, "comboResetTime", 0.5f);
                SetPrivateField(combo, "dashAttackWindow", 0.35f);
                SetPrivateField(combo, "lockedStepIndex", -1);
                SetPrivateField(combo, "flurrySteps", Array.Empty<ComboMeleeWeapon.Step>());
                SetPrivateField(combo, "constantSpinStep", new ComboMeleeWeapon.Step());
                SetPrivateField(combo, "waveStepIndices", Array.Empty<int>());
                SetPrivateField(combo, "wavePrefab", null);
                SetPrivateField(combo, "replacedStepIndex", 3);
                SetPrivateField(combo, "replacementStep", flurryStep);
                SetPrivateField(combo, "replacementDamagePerLevel", 0.05f);
                SetPrivateField(combo, "idlePose", defaultPose);
                SetPrivateField(combo, "handOffset", new Vector2(0f, -5f));
                SetPrivateField(combo, "recoverTime", 0.1f);
                SetPrivateField(combo, "hasSecondBlade", false);
                SetPrivateField(combo, "swingSounds", katanaSounds);
                SetPrivateField(combo, "elementEffects", elementEffects);
                SetPrivateField(combo, "referenceCooldown", 0.55f);
                SetPrivateField(combo, "maxPace", 3f);
                SetPrivateField(combo, "raritySizeMultipliers", (float[])RaritySizeMultipliers.Clone());
                SetPrivateField(combo, "maxSizeMultiplier", 2f);
                EditorUtility.SetDirty(combo);
            });

            ComboMeleeWeapon katanaCombo = weaponPrefabObj.GetComponent<ComboMeleeWeapon>();
            if (katanaCombo == null)
            {
                throw new InvalidOperationException("Katana.prefab에 ComboMeleeWeapon 컴포넌트가 없습니다.");
            }

            // 7. WeaponData (Katana.asset) 생성/갱신 (GUID 유지)
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.itemName_KR = KatanaNameKr;
            data.itemName_EN = KatanaNameEn;
            data.description_KR = KatanaDescKr;
            data.description_EN = KatanaDescEn;
            data.icon = tierVisuals[0].icon;
            data.isStackable = spearData.isStackable;
            data.maxStack = spearData.maxStack;
            data.unlockMilestoneID = spearData.unlockMilestoneID;
            data.baseValue = spearData.baseValue;
            data.equipmentType = spearData.equipmentType;
            data.useDiagonalIcon = spearData.useDiagonalIcon;
            data.iconRotationOffset = spearData.iconRotationOffset;
            data.iconSlotScale = spearData.iconSlotScale;
            data.inventoryIconScale = spearData.inventoryIconScale;
            data.inventoryIconSizeMultiplier = spearData.inventoryIconSizeMultiplier;

            data.damage = 15f;
            data.range = 3.5f;
            data.cooldown = 0.55f;
            data.weaponType = spearData.weaponType;
            data.minimumRarity = spearData.minimumRarity;
            data.isDisabled = false;

            data.weaponSprite = tierVisuals[0].weaponSprite;
            data.rarityWeaponSprites = Array.Empty<Sprite>();
            data.rarityIcons = Array.Empty<Sprite>();
            data.tierVisuals = tierVisuals;
            data.firePointOffset = Vector3.zero;
            data.spriteRotationOffset = 0f;
            data.visualPositionOffset = Vector3.zero;
            data.visualScale = 1f;
            data.sortingOrderOffset = spearData.sortingOrderOffset;
            data.useFixedFacingPose = false;
            data.useStaffRecoil = false;
            data.fireSound = spearData.fireSound;
            data.fireSoundVariants = Array.Empty<AudioClip>();
            data.fireSoundVolume = spearData.fireSoundVolume;
            data.projectileSpeed = spearData.projectileSpeed;
            data.maxChargeTime = spearData.maxChargeTime;
            data.chargeThresholdTime = spearData.chargeThresholdTime;
            data.requiredRelicId = string.Empty;
            data.hitEffectPrefab = hitVfxPrefab;
            data.weaponPrefab = katanaCombo;
            data.isArchivable = spearData.isArchivable;
            data.rarityCooldownMultipliers = ComputeCooldownMultipliers(data.cooldown, katanaCombo);

            SerializedObject dataSo = new SerializedObject(data);
            dataSo.FindProperty("uniqueID").stringValue = KatanaUniqueId;
            dataSo.FindProperty("_rarity").enumValueIndex = (int)Rarity.Common;
            dataSo.FindProperty("hasAppliedRarityStats").boolValue = false;
            dataSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 8. ItemDatabaseSO에 1회만 등록
            RegisterItemInDatabaseOnce(itemDatabase, data);

            // 9. 유물 TatamiRoll.asset 생성/갱신 (GUID 유지)
            RelicData tatamiRoll = AssetDatabase.LoadAssetAtPath<RelicData>(TatamiRollDataPath);
            if (tatamiRoll == null)
            {
                tatamiRoll = ScriptableObject.CreateInstance<RelicData>();
                AssetDatabase.CreateAsset(tatamiRoll, TatamiRollDataPath);
            }

            tatamiRoll.relicName = TatamiRollRelicName;
            tatamiRoll.koreanName = TatamiRollNameKr;
            tatamiRoll.englishName = TatamiRollNameEn;
            tatamiRoll.description_KR = TatamiRollDescKr;
            tatamiRoll.description_EN = TatamiRollDescEn;
            tatamiRoll.Image = tatamiRollSprite;
            tatamiRoll.rarity = Rarity.Epic;
            tatamiRoll.level = 1;
            tatamiRoll.isDisabled = false;
            tatamiRoll.saveOnly = false;
            tatamiRoll.preserveCustomInfluenceZones = false;
            tatamiRoll.shape = new List<Vector2Int> { Vector2Int.zero };
            tatamiRoll.effectModules = new List<RelicEffectModule>();
            tatamiRoll.unlockMilestoneID = string.Empty;
            tatamiRoll.synergySeriesId = AfterimageSeriesId;
            tatamiRoll.synergySetBonusData = afterimageSet;
            RelicInfluencePolicy.Normalize(tatamiRoll);

            EditorUtility.SetDirty(tatamiRoll);
            AssetDatabase.SaveAssetIfDirty(tatamiRoll);

            // 10. RelicDatabase, Epic_Relic 가챠 풀, 현지화 테이블에 등록 (기존 항목·순서 보존, SaveAssetIfDirty만 사용)
            RegisterRelicInDatabaseOnce(relicDatabase, tatamiRoll);
            RegisterRelicInGachaPoolOnce(epicRelicPool, tatamiRoll, EpicRelicGachaWeight);
            RegisterRelicLocalization(tatamiRoll);

            string summary = "PASS 카타나(Katana) 무기·다다미 묶음(TatamiRoll) 유물 에셋 생성 및 갱신 완료\n" +
                $"WeaponData={DataPath} (ID={data.ID})\n" +
                $"WeaponPrefab={WeaponPrefabPath}\n" +
                $"HitVFXPrefab={HitVfxPrefabPath}\n" +
                $"RelicData={TatamiRollDataPath} (relicName={tatamiRoll.relicName})\n" +
                $"CooldownMultipliers=[{string.Join(", ", data.rarityCooldownMultipliers.Select(v => v.ToString("F4", CultureInfo.InvariantCulture)))}]\n";
            Debug.Log("[KatanaWeaponSetup] " + summary, data);
        }

        private static ComboMeleeWeapon.Step BuildStep(
            ActionSpec spec,
            ComboMeleeWeapon.Pose defaultPose,
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite> baseAttackSheet,
            Dictionary<string, Sprite> epicAttackSheet,
            Dictionary<string, Sprite> legendaryAttackSheet,
            Dictionary<string, Sprite> hitSheet)
        {
            int tickCount = spec.bodyIndices.Length;
            ComboMeleeWeapon.Pose[] poses = new ComboMeleeWeapon.Pose[tickCount];
            for (int i = 0; i < tickCount; i++)
            {
                poses[i] = defaultPose;
            }

            ComboMeleeWeapon.BodyFrameSet[] bodyFrames = new ComboMeleeWeapon.BodyFrameSet[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string tierSuffix = TierSpecs[t].suffix;
                Sprite[] frames = new Sprite[tickCount];
                for (int i = 0; i < tickCount; i++)
                {
                    string key = $"KatanaBody_{tierSuffix}_{spec.bodyIndices[i]}";
                    if (!bodySheets[t].TryGetValue(key, out Sprite sprite) || sprite == null)
                    {
                        throw new InvalidOperationException("본체 스프라이트 누락: " + key);
                    }
                    frames[i] = sprite;
                }
                bodyFrames[t] = new ComboMeleeWeapon.BodyFrameSet { frames = frames };
            }

            ComboMeleeWeapon.EffectCue effectCue = new ComboMeleeWeapon.EffectCue
            {
                tick = spec.effectTick,
                offset = Vector2.zero,
                angle = 0f,
                frames = ExtractSequence(baseAttackSheet, $"KatanaAttack_Base_{spec.name}_", spec.effectFrameCount),
                epicFrames = ExtractSequence(epicAttackSheet, $"KatanaAttack_Epic_{spec.name}_", spec.effectFrameCount),
                legendaryFrames = ExtractSequence(legendaryAttackSheet, $"KatanaAttack_Legendary_{spec.name}_", spec.effectFrameCount),
                ground = false,
                groundCenter = 0f,
                groundPull = 0f,
                keepPlaying = true
            };

            ComboMeleeWeapon.HitCue[] hits = new ComboMeleeWeapon.HitCue[spec.hits.Length];
            for (int h = 0; h < spec.hits.Length; h++)
            {
                HitSpec hitSpec = spec.hits[h];
                hits[h] = new ComboMeleeWeapon.HitCue
                {
                    tick = hitSpec.tick,
                    activeTicks = 2,
                    damageRatio = hitSpec.damageRatio,
                    shape = ComboMeleeWeapon.HitShape.Line,
                    range = hitSpec.range,
                    forwardOffset = 0f,
                    arcCenter = 0f,
                    arcAngle = 180f,
                    lineWidth = hitSpec.lineWidth,
                    lineStart = -16f,
                    reverseHitEffect = false,
                    hitEffectPrefab = null,
                    hitEffectFrames = ExtractSequence(hitSheet, $"KatanaHit_{hitSpec.hitKey}_", HitFramesPerCue)
                };
            }

            int sheathTick = FindSheathTick(spec.bodyIndices);
            List<ComboMeleeWeapon.SoundCue> sounds = new List<ComboMeleeWeapon.SoundCue>(spec.drawSoundTicks.Length + 1);
            for (int s = 0; s < spec.drawSoundTicks.Length; s++)
            {
                sounds.Add(new ComboMeleeWeapon.SoundCue { tick = spec.drawSoundTicks[s], set = 0 });
            }
            sounds.Add(new ComboMeleeWeapon.SoundCue { tick = sheathTick, set = 1 });

            return new ComboMeleeWeapon.Step
            {
                name = spec.name,
                poses = poses,
                effects = new[] { effectCue },
                hits = hits,
                sounds = sounds.ToArray(),
                bodyFrames = bodyFrames,
                rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                bodyGrowTicks = 0,
                bodyShrinkTicks = 0,
                bodyFollowsPose = true
            };
        }

        private static int FindSheathTick(int[] bodyIndices)
        {
            for (int i = 1; i < bodyIndices.Length; i++)
            {
                if (bodyIndices[i - 1] == 1 && bodyIndices[i] == 0) return i;
            }
            throw new InvalidOperationException("칼이 닫히는 틱(1 -> 0)을 찾지 못했습니다.");
        }

        private static float[] ComputeCooldownMultipliers(float baseCooldown, ComboMeleeWeapon combo)
        {
            float baseHitsPerSec = ComputeHitsPerSec(combo, baseCooldown, out _, 1f);
            float[] result = new float[TargetHitsPerSec.Length];
            for (int i = 0; i < TargetHitsPerSec.Length; i++)
            {
                float raw = baseHitsPerSec / TargetHitsPerSec[i];
                result[i] = Mathf.Round(raw * 10000f) / 10000f;
            }
            return result;
        }

        private static float ComputeHitsPerSec(ComboMeleeWeapon combo, float effectiveCooldown, out float dps, float damage)
        {
            float refCd = GetPrivateFloat(combo, "referenceCooldown", 0.55f);
            float maxPace = GetPrivateFloat(combo, "maxPace", 3f);
            float safeCd = Mathf.Max(0.02f, effectiveCooldown);
            float pace = Mathf.Clamp(refCd / safeCd, MeleePaceFloor, maxPace);

            ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
            int totalPoses = 0;
            int totalHits = 0;
            float totalDamageRatio = 0f;
            if (steps != null)
            {
                foreach (ComboMeleeWeapon.Step step in steps)
                {
                    if (step == null || step.poses == null) continue;
                    totalPoses += step.poses.Length;
                    if (step.hits != null)
                    {
                        totalHits += step.hits.Length;
                        foreach (ComboMeleeWeapon.HitCue hit in step.hits)
                        {
                            totalDamageRatio += hit.damageRatio;
                        }
                    }
                }
            }

            float cycle = (totalPoses / 30f) / pace;
            dps = damage * totalDamageRatio / cycle;
            return totalHits / cycle;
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

        private static void RegisterItemInDatabaseOnce(ItemDatabaseSO database, WeaponData data)
        {
            if (database.allItems == null)
            {
                database.allItems = new List<ItemData>();
            }

            bool dirty = false;
            int count = database.allItems.Count(item => item == data);
            if (count == 0)
            {
                database.allItems.Add(data);
                dirty = true;
            }
            else if (count > 1)
            {
                bool keptFirst = false;
                database.allItems.RemoveAll(item =>
                {
                    if (item != data) return false;
                    if (!keptFirst)
                    {
                        keptFirst = true;
                        return false;
                    }
                    return true;
                });
                dirty = true;
            }

            if (dirty)
            {
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }
        }

        internal static void RegisterRelicInDatabaseOnce(RelicDatabaseSO database, RelicData relic)
        {
            if (database.allRelics == null)
            {
                database.allRelics = new List<RelicData>();
            }

            bool dirty = false;
            int count = database.allRelics.Count(r => r == relic);
            if (count == 0)
            {
                database.allRelics.Add(relic);
                dirty = true;
            }
            else if (count > 1)
            {
                bool keptFirst = false;
                database.allRelics.RemoveAll(r =>
                {
                    if (r != relic) return false;
                    if (!keptFirst)
                    {
                        keptFirst = true;
                        return false;
                    }
                    return true;
                });
                dirty = true;
            }

            if (dirty)
            {
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }
        }

        internal static void RegisterRelicInGachaPoolOnce(GachaPoolSO pool, RelicData relic, int weight)
        {
            if (pool.items == null)
            {
                pool.items = new List<GachaItemRate>();
            }

            bool dirty = false;
            int count = pool.items.Count(entry => entry != null && entry.item == relic);
            if (count == 0)
            {
                pool.items.Add(new GachaItemRate { item = relic, weight = weight });
                dirty = true;
            }
            else if (count > 1)
            {
                bool keptFirst = false;
                pool.items.RemoveAll(entry =>
                {
                    if (entry == null || entry.item != relic) return false;
                    if (!keptFirst)
                    {
                        keptFirst = true;
                        return false;
                    }
                    return true;
                });
                dirty = true;
            }

            if (dirty)
            {
                EditorUtility.SetDirty(pool);
                AssetDatabase.SaveAssetIfDirty(pool);
            }
        }

        internal static void RegisterRelicLocalization(RelicData relic)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (collection == null || collection.StringTables == null || relic == null) return;

            string nameKey = LocalizationKeys.RelicName(relic.relicName);
            string descKey = LocalizationKeys.RelicDescription(relic.relicName);
            bool anyChanged = false;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                bool tableChanged = false;
                tableChanged |= UpsertEntry(table, nameKey, isKo ? relic.koreanName : relic.EnglishName);
                tableChanged |= UpsertEntry(table, descKey, isKo ? relic.description_KR : relic.description_EN);
                if (tableChanged)
                {
                    EditorUtility.SetDirty(table);
                    AssetDatabase.SaveAssetIfDirty(table);
                    anyChanged = true;
                }
            }

            if (anyChanged && collection.SharedData != null)
            {
                EditorUtility.SetDirty(collection.SharedData);
                AssetDatabase.SaveAssetIfDirty(collection.SharedData);
            }
        }

        private static bool UpsertEntry(StringTable table, string key, string value)
        {
            StringTableEntry existing = table.GetEntry(key);
            if (existing != null)
            {
                if (existing.Value == value) return false;
                existing.Value = value;
                return true;
            }

            table.AddEntry(key, value);
            return true;
        }

        private static AudioClip[] LoadAudioClips(string prefix, int count)
        {
            AudioClip[] clips = new AudioClip[count];
            for (int i = 0; i < count; i++)
            {
                string path = $"{AudioFolder}/{prefix}{i + 1}.wav";
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip == null)
                {
                    throw new InvalidOperationException("오디오 클립 로드 실패: " + path);
                }
                clips[i] = clip;
            }
            return clips;
        }

        private static Sprite LoadSingleSprite(string path)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new InvalidOperationException("스프라이트 로드 실패: " + path);
            }
            return sprite;
        }

        private static Dictionary<string, Sprite> LoadSpriteMap(string path)
        {
            Dictionary<string, Sprite> map = TryLoadSpriteMap(path);
            if (map.Count == 0)
            {
                throw new InvalidOperationException("스프라이트 시트 로드 실패: " + path);
            }
            return map;
        }

        private static Dictionary<string, Sprite> TryLoadSpriteMap(string path)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            Dictionary<string, Sprite> map = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            if (all != null)
            {
                foreach (Object obj in all)
                {
                    if (obj is Sprite sprite)
                    {
                        map[sprite.name] = sprite;
                    }
                }
            }
            return map;
        }

        private static Sprite[] ExtractSequence(Dictionary<string, Sprite> map, string prefix, int count)
        {
            Sprite[] frames = TryExtractSequence(map, prefix, count);
            if (frames == null)
            {
                throw new InvalidOperationException($"스프라이트 누락: {prefix}0~{count - 1}");
            }
            return frames;
        }

        private static Sprite[] TryExtractSequence(Dictionary<string, Sprite> map, string prefix, int count)
        {
            Sprite[] frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string key = prefix + i;
                if (!map.TryGetValue(key, out Sprite sprite) || sprite == null)
                {
                    return null;
                }
                frames[i] = sprite;
            }
            return frames;
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            return comp != null ? comp : target.AddComponent<T>();
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
                type = type.BaseType;
            }
            throw new InvalidOperationException($"필드를 찾지 못했습니다: {target.GetType().Name}.{fieldName}");
        }

        private static float GetPrivateFloat(object target, string fieldName, float fallback)
        {
            if (target == null) return fallback;
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(float)) return (float)field.GetValue(target);
                type = type.BaseType;
            }
            return fallback;
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            if (target == null) return null;
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) return field.GetValue(target) as T;
                type = type.BaseType;
            }
            return null;
        }
    }
}

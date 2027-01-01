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
    [InitializeOnLoad]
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

        private const string OutputDir = "output/katana";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string SetupLogPath = OutputDir + "/setup.txt";
        private const string VerifyLogPath = OutputDir + "/verification.txt";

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

        internal sealed class DummyTarget : MonoBehaviour, IDamageable
        {
            public int HitCount;
            public float TotalDamage;

            public void ResetStats()
            {
                HitCount = 0;
                TotalDamage = 0f;
            }

            public void TakeDamage(float damage, bool isCritical = false)
            {
                HitCount++;
                TotalDamage += damage;
            }
        }

        static KatanaWeaponSetup() => EditorApplication.update += ProcessRequest;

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

            bool setupCompleted = false;
            try
            {
                if (request == "verify")
                {
                    VerifyAll();
                }
                else if (request == "all")
                {
                    CreateAssets();
                    setupCompleted = true;
                    VerifyAll();
                }
                else
                {
                    CreateAssets();
                }
            }
            catch (Exception error)
            {
                string targetLog = request == "verify" || (request == "all" && setupCompleted)
                    ? VerifyLogPath
                    : SetupLogPath;
                File.WriteAllText(targetLog, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Katana/카타나 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("카타나(Katana) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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
            File.WriteAllText(SetupLogPath, summary, Encoding.UTF8);
            Debug.Log("[KatanaWeaponSetup] " + summary, data);
        }

        [MenuItem("Tools/Nytherion/Katana/카타나 무기 검증")]
        public static void VerifyAll()
        {
            Directory.CreateDirectory(OutputDir);
            List<string> failures = new List<string>();
            List<string> notes = new List<string>();

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            GameObject prefabObj = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);
            ComboMeleeWeapon combo = prefabObj != null ? prefabObj.GetComponent<ComboMeleeWeapon>() : null;
            GameObject hitVfxObj = AssetDatabase.LoadAssetAtPath<GameObject>(HitVfxPrefabPath);
            MeleeElementEffectData elementEffects = AssetDatabase.LoadAssetAtPath<MeleeElementEffectData>(ElementEffectsPath);
            ItemDatabaseSO itemDatabase = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            RelicData tatamiRoll = AssetDatabase.LoadAssetAtPath<RelicData>(TatamiRollDataPath);
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO epicRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicGachaPoolPath);
            RelicSetBonusData afterimageSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AfterimageSetPath);

            Check(data != null, $"WeaponData 누락: {DataPath}", failures);
            Check(prefabObj != null && combo != null, $"Katana.prefab 또는 ComboMeleeWeapon 누락: {WeaponPrefabPath}", failures);
            Check(hitVfxObj != null, $"KatanaHitVFX.prefab 누락: {HitVfxPrefabPath}", failures);
            Check(elementEffects != null, $"KatanaElementEffects.asset 누락: {ElementEffectsPath}", failures);
            Check(itemDatabase != null, $"ItemDatabaseSO 누락: {ItemDatabasePath}", failures);
            Check(tatamiRoll != null, $"TatamiRoll.asset 누락: {TatamiRollDataPath}", failures);
            Check(relicDatabase != null, $"RelicDatabase.asset 누락: {RelicDatabasePath}", failures);
            Check(epicRelicPool != null, $"Epic_Relic.asset 누락: {EpicRelicGachaPoolPath}", failures);
            Check(afterimageSet != null, $"AfterimageSet.asset 누락: {AfterimageSetPath}", failures);

            if (data != null) CheckNoMissingReferences(data, failures);
            if (prefabObj != null) CheckNoMissingReferences(prefabObj, failures);
            if (hitVfxObj != null) CheckNoMissingReferences(hitVfxObj, failures);
            if (elementEffects != null) CheckNoMissingReferences(elementEffects, failures);
            if (tatamiRoll != null) CheckNoMissingReferences(tatamiRoll, failures);

            // 1. 스프라이트 시트 수 검증 (본체 등급마다 10, 공격 묶음마다 47, 피격 70)
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string tierPath = $"{WeaponSpriteFolder}/KatanaBody_{TierSpecs[t].suffix}.png";
                Dictionary<string, Sprite> map = TryLoadSpriteMap(tierPath);
                Check(map.Count == BodyFramesPerTier, $"[스프라이트] {tierPath} 수={map.Count} (기대 {BodyFramesPerTier})", failures);
            }

            string[] attackBundles = { "Base", "Epic", "Legendary" };
            foreach (string bundle in attackBundles)
            {
                string attackPath = $"{VfxSpriteFolder}/KatanaAttack_{bundle}.png";
                Dictionary<string, Sprite> map = TryLoadSpriteMap(attackPath);
                Check(map.Count == ExpectedAttackFramesPerBundle,
                    $"[스프라이트] {attackPath} 수={map.Count} (기대 {ExpectedAttackFramesPerBundle})", failures);
            }

            Dictionary<string, Sprite> hitSheet = TryLoadSpriteMap($"{VfxSpriteFolder}/KatanaHit.png");
            Check(hitSheet.Count == ExpectedTotalHitSprites,
                $"[스프라이트] KatanaHit.png 수={hitSheet.Count} (기대 {ExpectedTotalHitSprites})", failures);

            // 2. KatanaHitVFX.prefab 검증 (Animator 없음, MeleeHitFrameEffect, PooledVFXAnimationEvent)
            if (hitVfxObj != null)
            {
                Check(hitVfxObj.GetComponent<Animator>() == null, "[KatanaHitVFX] Animator가 남아 있음", failures);
                PooledVFXAnimationEvent pooled = hitVfxObj.GetComponent<PooledVFXAnimationEvent>();
                Check(pooled != null, "[KatanaHitVFX] PooledVFXAnimationEvent 누락", failures);
                if (pooled != null)
                {
                    SerializedObject pooledSo = new SerializedObject(pooled);
                    string tag = pooledSo.FindProperty("poolTag").stringValue;
                    Check(tag == "KatanaHitVFX", $"[KatanaHitVFX] poolTag={tag} (기대 KatanaHitVFX)", failures);
                    Check(pooled.UseUprightTravelDirection, "[KatanaHitVFX] useUprightTravelDirection=false", failures);
                }

                MeleeHitFrameEffect frameEffect = hitVfxObj.GetComponent<MeleeHitFrameEffect>();
                Check(frameEffect != null, "[KatanaHitVFX] MeleeHitFrameEffect 누락", failures);
                if (frameEffect != null)
                {
                    Sprite[] defaults = GetPrivateField<Sprite[]>(frameEffect, "defaultFrames");
                    int nonNull = defaults != null ? defaults.Count(s => s != null) : 0;
                    Check(nonNull == HitFramesPerCue, $"[KatanaHitVFX] defaultFrames 수={nonNull} (기대 {HitFramesPerCue})", failures);
                }
            }

            // 3. Katana.prefab 동작·본체·이펙트·타격·소리·속성 7종 검증
            if (combo != null)
            {
                MeleeElementEffectData assignedElement = GetPrivateField<MeleeElementEffectData>(combo, "elementEffects");
                Check(assignedElement == elementEffects, "Katana.prefab의 elementEffects가 KatanaElementEffects.asset와 연결되지 않음", failures);

                int replacedIdx = GetPrivateInt(combo, "replacedStepIndex", -1);
                Check(replacedIdx == 3, $"Katana.prefab replacedStepIndex={replacedIdx} (기대 3)", failures);

                ComboMeleeWeapon.SoundSet[] swingSounds = GetPrivateField<ComboMeleeWeapon.SoundSet[]>(combo, "swingSounds");
                Check(swingSounds != null && swingSounds.Length == 2,
                    $"Katana.prefab swingSounds 수={swingSounds?.Length ?? 0} (기대 2)", failures);
                if (swingSounds != null && swingSounds.Length == 2)
                {
                    int drawClipCount = swingSounds[0]?.clips != null ? swingSounds[0].clips.Count(c => c != null) : 0;
                    int sheathClipCount = swingSounds[1]?.clips != null ? swingSounds[1].clips.Count(c => c != null) : 0;
                    Check(drawClipCount == 4, $"Katana.prefab Draw 소리 클립 수={drawClipCount} (기대 4)", failures);
                    Check(sheathClipCount == 3, $"Katana.prefab Sheath 소리 클립 수={sheathClipCount} (기대 3)", failures);
                }

                ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
                ComboMeleeWeapon.Step replacementStep = GetPrivateField<ComboMeleeWeapon.Step>(combo, "replacementStep");
                Check(steps != null && steps.Length == ComboActionSpecs.Length,
                    $"comboSteps 수={steps?.Length ?? 0} (기대 {ComboActionSpecs.Length})", failures);
                Check(replacementStep != null, "replacementStep(Flurry) 누락", failures);

                if (steps != null && steps.Length == ComboActionSpecs.Length)
                {
                    for (int a = 0; a < ComboActionSpecs.Length; a++)
                    {
                        VerifyStep(steps[a], ComboActionSpecs[a], elementEffects, failures);
                    }
                }

                if (replacementStep != null)
                {
                    VerifyStep(replacementStep, FlurryActionSpec, elementEffects, failures);
                }

                // 피격 10종 × 7속성 대체 검증
                if (elementEffects != null && hitSheet.Count == ExpectedTotalHitSprites)
                {
                    foreach (string hitKey in AllHitKeyNames)
                    {
                        Sprite[] originalHit = TryExtractSequence(hitSheet, $"KatanaHit_{hitKey}_", HitFramesPerCue);
                        Check(originalHit != null, $"[피격 스프라이트] KatanaHit_{hitKey}_0~6 누락", failures);
                        if (originalHit != null)
                        {
                            VerifyElementOverrides(elementEffects, hitKey, "Hit", originalHit, failures);
                        }
                    }
                }
            }

            // 4. DB·가챠 풀·중복 ID/이름 검증
            if (itemDatabase != null && data != null)
            {
                int regCount = itemDatabase.allItems != null ? itemDatabase.allItems.Count(item => item == data) : 0;
                Check(regCount == 1, $"ItemDatabaseSO Katana 등록 수={regCount} (기대 1)", failures);
                Check(data.ID == KatanaUniqueId, $"Katana uniqueID={data.ID} (기대 {KatanaUniqueId})", failures);

                int idMatches = itemDatabase.allItems != null
                    ? itemDatabase.allItems.Count(item => item != null && item.ID == data.ID)
                    : 0;
                Check(idMatches == 1, $"ItemDatabaseSO uniqueID 중복 감지: count={idMatches}", failures);
            }

            if (tatamiRoll != null)
            {
                Check(tatamiRoll.relicName == TatamiRollRelicName, $"TatamiRoll relicName={tatamiRoll.relicName}", failures);
                Check(tatamiRoll.rarity == Rarity.Epic, $"TatamiRoll rarity={tatamiRoll.rarity} (기대 Epic)", failures);
                Check(tatamiRoll.Image != null, "TatamiRoll Image 누락", failures);
                Check(tatamiRoll.synergySeriesId == AfterimageSeriesId && tatamiRoll.synergySetBonusData == afterimageSet,
                    "TatamiRoll 잔상 세트 연결 오류", failures);
            }

            if (relicDatabase != null && tatamiRoll != null)
            {
                int regCount = relicDatabase.allRelics != null ? relicDatabase.allRelics.Count(r => r == tatamiRoll) : 0;
                Check(regCount == 1, $"RelicDatabase TatamiRoll 등록 수={regCount} (기대 1)", failures);

                int nameMatches = relicDatabase.allRelics != null
                    ? relicDatabase.allRelics.Count(r => r != null && r.relicName == tatamiRoll.relicName)
                    : 0;
                Check(nameMatches == 1, $"RelicDatabase relicName 중복 감지: count={nameMatches}", failures);
            }

            if (epicRelicPool != null && tatamiRoll != null)
            {
                int poolCount = epicRelicPool.items != null ? epicRelicPool.items.Count(i => i != null && i.item == tatamiRoll) : 0;
                Check(poolCount == 1, $"Epic_Relic 가챠 풀 TatamiRoll 등록 수={poolCount} (기대 1)", failures);
            }

            // 5. 5등급 초당 타격 목표 ±0.01 검증
            if (data != null && combo != null)
            {
                for (int i = 0; i < TierSpecs.Length; i++)
                {
                    Rarity rarity = TierSpecs[i].rarity;
                    WeaponData clone = Object.Instantiate(data);
                    try
                    {
                        clone.ApplyRarityStats(rarity);
                        float hitsPerSec = ComputeHitsPerSec(combo, clone.cooldown, out float dps, clone.damage);
                        float target = TargetHitsPerSec[i];
                        Check(Mathf.Abs(hitsPerSec - target) <= TargetHitsTolerance,
                            $"[템포] {rarity}: hits/s={hitsPerSec:F4}, target={target:F2} (±{TargetHitsTolerance:F2})", failures);
                        notes.Add($"{rarity}: hits/s={hitsPerSec:F3} (target {target:F2}), DPS={dps:F2}");
                    }
                    finally
                    {
                        Object.DestroyImmediate(clone);
                    }
                }
            }

            // 6. 런타임 검증: 미장착/장착(Lv1/Lv2), Cross 2회·Flurry 6회 적중, 잔상 피해 보너스
            if (data != null && tatamiRoll != null && afterimageSet != null)
            {
                VerifyRuntimeCombat(data, tatamiRoll, afterimageSet, failures, notes);
            }

            // 7. 기존 근접 7종 프리팹의 새 필드가 기본값인지 검증
            VerifyExistingMeleePrefabsDefaultFields(failures);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(failures.Count == 0
                ? "PASS 카타나(Katana) + 다다미 묶음(TatamiRoll) 전체 검증 통과"
                : $"FAIL 카타나(Katana) 검증 실패 ({failures.Count}건)");
            sb.AppendLine("=== 5등급 템포·DPS 및 런타임 요약 ===");
            foreach (string note in notes)
            {
                sb.AppendLine("- " + note);
            }
            if (failures.Count > 0)
            {
                sb.AppendLine("=== 실패 목록 ===");
                foreach (string fail in failures)
                {
                    sb.AppendLine("- " + fail);
                }
            }

            File.WriteAllText(VerifyLogPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[KatanaWeaponSetup] 검증 완료: {(failures.Count == 0 ? "PASS" : $"FAIL ({failures.Count}건)")} -> {VerifyLogPath}");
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

        private static void VerifyStep(
            ComboMeleeWeapon.Step step,
            ActionSpec spec,
            MeleeElementEffectData elementEffects,
            List<string> failures)
        {
            int expectedTicks = spec.bodyIndices.Length;
            int poseCount = step.poses != null ? step.poses.Length : 0;
            Check(poseCount == expectedTicks, $"[{spec.name}] poses 수={poseCount} (기대 {expectedTicks})", failures);
            Check(step.bodyFollowsPose, $"[{spec.name}] bodyFollowsPose=false", failures);
            Check(step.rewindFrames == null || step.rewindFrames.Length == 0, $"[{spec.name}] rewindFrames 비어 있지 않음", failures);

            Check(step.bodyFrames != null && step.bodyFrames.Length == TierSpecs.Length,
                $"[{spec.name}] bodyFrames 등급 수={step.bodyFrames?.Length ?? 0} (기대 {TierSpecs.Length})", failures);
            if (step.bodyFrames != null)
            {
                for (int t = 0; t < Mathf.Min(step.bodyFrames.Length, TierSpecs.Length); t++)
                {
                    Sprite[] frames = step.bodyFrames[t]?.frames;
                    int count = frames != null ? frames.Length : 0;
                    Check(count == poseCount, $"[{spec.name}][{TierSpecs[t].suffix}] bodyFrames 수={count} != poses 수={poseCount}", failures);
                    if (frames != null)
                    {
                        Check(frames.All(s => s != null), $"[{spec.name}][{TierSpecs[t].suffix}] bodyFrames에 null 포함", failures);
                    }
                }
            }

            Check(step.effects != null && step.effects.Length == 1, $"[{spec.name}] effects 수={step.effects?.Length ?? 0} (기대 1)", failures);
            if (step.effects != null)
            {
                foreach (ComboMeleeWeapon.EffectCue cue in step.effects)
                {
                    Check(cue != null && cue.tick >= 0 && cue.tick < poseCount,
                        $"[{spec.name}] 이펙트 tick={cue?.tick ?? -1} 범위 초과 (0~{poseCount - 1})", failures);
                    if (cue == null) continue;
                    Check(cue.keepPlaying, $"[{spec.name}] effect.keepPlaying=false", failures);

                    int bCount = cue.frames != null ? cue.frames.Count(s => s != null) : 0;
                    int eCount = cue.epicFrames != null ? cue.epicFrames.Count(s => s != null) : 0;
                    int lCount = cue.legendaryFrames != null ? cue.legendaryFrames.Count(s => s != null) : 0;
                    Check(bCount == spec.effectFrameCount && eCount == spec.effectFrameCount && lCount == spec.effectFrameCount,
                        $"[{spec.name}] 이펙트 프레임 수 불일치 (Base={bCount}, Epic={eCount}, Legendary={lCount}, 기대 {spec.effectFrameCount})", failures);

                    if (elementEffects != null)
                    {
                        VerifyElementOverrides(elementEffects, spec.name, "Base", cue.frames, failures);
                        VerifyElementOverrides(elementEffects, spec.name, "Epic", cue.epicFrames, failures);
                        VerifyElementOverrides(elementEffects, spec.name, "Legendary", cue.legendaryFrames, failures);
                    }
                }
            }

            Check(step.hits != null && step.hits.Length == spec.hits.Length,
                $"[{spec.name}] hits 수={step.hits?.Length ?? 0} (기대 {spec.hits.Length})", failures);
            if (step.hits != null)
            {
                foreach (ComboMeleeWeapon.HitCue hit in step.hits)
                {
                    Check(hit != null && hit.tick >= 0 && hit.tick < poseCount,
                        $"[{spec.name}] 타격 tick={hit?.tick ?? -1} 범위 초과 (0~{poseCount - 1})", failures);
                    if (hit == null) continue;
                    Check(hit.hitEffectPrefab == null, $"[{spec.name}] hit.hitEffectPrefab 비어 있지 않음", failures);
                    int hitFrameCount = hit.hitEffectFrames != null ? hit.hitEffectFrames.Count(s => s != null) : 0;
                    Check(hitFrameCount == HitFramesPerCue,
                        $"[{spec.name}] hit.hitEffectFrames 수={hitFrameCount} (기대 {HitFramesPerCue})", failures);
                }
            }

            Check(step.sounds != null && step.sounds.Length == spec.drawSoundTicks.Length + 1,
                $"[{spec.name}] sounds 수={step.sounds?.Length ?? 0} (기대 {spec.drawSoundTicks.Length + 1})", failures);
            if (step.sounds != null)
            {
                foreach (ComboMeleeWeapon.SoundCue sound in step.sounds)
                {
                    Check(sound.tick >= 0 && sound.tick < poseCount,
                        $"[{spec.name}] 소리 tick={sound.tick} 범위 초과 (0~{poseCount - 1})", failures);
                }
            }
        }

        private static void VerifyElementOverrides(
            MeleeElementEffectData elementEffects,
            string actionName,
            string bundleName,
            Sprite[] originalFrames,
            List<string> failures)
        {
            if (originalFrames == null || originalFrames.Length == 0 || originalFrames[0] == null) return;
            foreach (EquipmentTrait trait in AllElements)
            {
                Sprite[] replaced = elementEffects.GetFrames(trait, originalFrames);
                bool ok = replaced != null &&
                    replaced.Length == originalFrames.Length &&
                    replaced.All(s => s != null) &&
                    replaced[0] != originalFrames[0];
                Check(ok, $"[속성 이펙트] {trait} / {bundleName} / {actionName}: 대체 장수 불일치 또는 원본과 같음", failures);
            }
        }

        private static void VerifyRuntimeCombat(
            WeaponData katanaData,
            RelicData tatamiRollAsset,
            RelicSetBonusData afterimageSet,
            List<string> failures,
            List<string> notes)
        {
            using var sceneCleanup = new EditorSceneCleanupScope();
            List<Object> cleanupObjects = new List<Object>();
            RelicEffectController effectController = null;
            ComboMeleeWeapon katana = null;

            try
            {
                GameObject root = new GameObject("KatanaValidationRoot");
                root.hideFlags = HideFlags.HideAndDontSave;
                root.transform.position = new Vector3(1000f, 0f, 0f);
                cleanupObjects.Add(root);

                GameObject weaponPointObj = new GameObject("WeaponPoint");
                weaponPointObj.hideFlags = HideFlags.HideAndDontSave;
                weaponPointObj.transform.SetParent(root.transform, false);

                GameObject meleeWeaponPointObj = new GameObject("MeleeWeaponPoint");
                meleeWeaponPointObj.hideFlags = HideFlags.HideAndDontSave;
                meleeWeaponPointObj.transform.SetParent(root.transform, false);

                PlayerCombat playerCombat = root.AddComponent<PlayerCombat>();
                SetPrivateField(playerCombat, "weaponPoint", weaponPointObj.transform);
                SetPrivateField(playerCombat, "meleeWeaponPoint", meleeWeaponPointObj.transform);
                InvokeMethod(playerCombat, "Awake");

                PlayerRelicManager playerRelicManager = root.AddComponent<PlayerRelicManager>();
                InvokeMethod(playerRelicManager, "Awake");

                PlayerManager playerManager = root.AddComponent<PlayerManager>();
                PlayerData baseData = ScriptableObject.CreateInstance<PlayerData>();
                baseData.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(baseData);
                baseData.maxHealth = 100f;
                baseData.maxMana = 100f;
                baseData.manaRegenPerSecond = 5f;
                baseData.rangedDamage = 10f;
                baseData.rangedSpeed = 1f;
                baseData.moveSpeed = 5f;
                baseData.dashSpeed = 10f;
                baseData.dashDuration = 0.2f;
                baseData.dashCooldown = 1f;
                baseData.critChance = 0f;
                baseData.critDamageMultiplier = 2f;
                baseData.skillDamageMultiplier = 1f;
                baseData.skillCooldownMultiplier = 1f;
                baseData.projectileSizeMultiplier = 1f;

                SetPrivateField(playerManager, "basePlayerData", baseData);
                playerManager.Initialize();
                if (playerManager.currentPlayerData != null)
                {
                    playerManager.currentPlayerData.hideFlags = HideFlags.HideAndDontSave;
                    cleanupObjects.Add(playerManager.currentPlayerData);
                }

                effectController = root.AddComponent<RelicEffectController>();
                InvokeMethod(effectController, "Awake");
                InvokeMethod(effectController, "Start");

                GameObject enemyObj = new GameObject("KatanaDummyEnemy");
                enemyObj.hideFlags = HideFlags.HideAndDontSave;
                enemyObj.tag = "Enemy";
                enemyObj.transform.position = new Vector3(1001.2f, 0f, 0f);
                enemyObj.AddComponent<CircleCollider2D>().radius = 0.4f;
                DummyTarget enemy = enemyObj.AddComponent<DummyTarget>();
                cleanupObjects.Add(enemyObj);
                Physics2D.SyncTransforms();

                EquipWeaponSafe(playerCombat, katanaData);
                katana = playerCombat.currentWeapon as ComboMeleeWeapon;
                Check(katana != null, "[Runtime] Katana ComboMeleeWeapon 장착 실패", failures);
                if (katana == null) return;
                // 편집 모드에서는 WeaponFireAudio.Awake가 호출되지 않으므로 검증 인스턴스에서만 소리를 끕니다.
                SetPrivateField(katana, "swingSounds", Array.Empty<ComboMeleeWeapon.SoundSet>());

                // 1) 유물 미장착: 1~3타 Draw/Return/Cross(2회 적중), 4타 Great
                string[] baseNames = new string[4];
                int crossHits = 0;
                for (int i = 0; i < 4; i++)
                {
                    enemy.ResetStats();
                    katana.Attack(Vector2.right);
                    ComboMeleeWeapon.Step step = GetPrivateField<ComboMeleeWeapon.Step>(katana, "currentStep");
                    baseNames[i] = step != null ? step.name : "null";
                    AdvanceStepUntilEnded(katana);
                    if (i == 2) crossHits = enemy.HitCount;
                }

                Check(baseNames[0] == "Draw" && baseNames[1] == "Return" && baseNames[2] == "Cross" && baseNames[3] == "Great",
                    $"[Runtime] 유물 미장착 콤보 순서 오류: [{string.Join(", ", baseNames)}]", failures);
                Check(crossHits == 2, $"[Runtime] Cross 적중 횟수={crossHits} (기대 2)", failures);

                // 2) 다다미 묶음 Lv1 장착: 1~3타 그대로, 4타 Flurry(6회 적중, 피해 비율 합 2.95)
                RelicData tatamiClone = Object.Instantiate(tatamiRollAsset);
                tatamiClone.hideFlags = HideFlags.HideAndDontSave;
                tatamiClone.level = 1;
                cleanupObjects.Add(tatamiClone);
                playerRelicManager.AddRelic(tatamiClone);

                string[] lv1Names = new string[4];
                int flurryHitsLv1 = 0;
                float flurryDmgLv1 = 0f;
                float damageAtStartLv1 = 0f;
                for (int i = 0; i < 4; i++)
                {
                    enemy.ResetStats();
                    katana.Attack(Vector2.right);
                    ComboMeleeWeapon.Step step = GetPrivateField<ComboMeleeWeapon.Step>(katana, "currentStep");
                    lv1Names[i] = step != null ? step.name : "null";
                    if (i == 3) damageAtStartLv1 = GetPrivateFloat(katana, "damageAtStart", 0f);
                    AdvanceStepUntilEnded(katana);
                    if (i == 3)
                    {
                        flurryHitsLv1 = enemy.HitCount;
                        flurryDmgLv1 = enemy.TotalDamage;
                    }
                }

                Check(lv1Names[0] == "Draw" && lv1Names[1] == "Return" && lv1Names[2] == "Cross" && lv1Names[3] == "Flurry",
                    $"[Runtime] 다다미 묶음 Lv1 콤보 순서 오류: [{string.Join(", ", lv1Names)}]", failures);
                Check(flurryHitsLv1 == 6, $"[Runtime] Flurry Lv1 적중 횟수={flurryHitsLv1} (기대 6)", failures);
                float expectedLv1Damage = damageAtStartLv1 * 2.95f;
                Check(Mathf.Abs(flurryDmgLv1 - expectedLv1Damage) <= FloatTolerance * 10f,
                    $"[Runtime] Flurry Lv1 피해={flurryDmgLv1:F3} (기대 {expectedLv1Damage:F3}, 비율 2.95)", failures);

                // 3) 다다미 묶음 Lv2 + 잔상 6세트(2회마다 50% 잔상): 4타 Flurry 피해 비율 합 3.25 및 잔상 보너스 확인
                playerRelicManager.RemoveRelic(0);
                tatamiClone.level = 2;
                playerRelicManager.AddRelic(tatamiClone);

                AfterimageSetBonusEffect tier6 = afterimageSet.bonusModules != null && afterimageSet.bonusModules.Count >= 3
                    ? afterimageSet.bonusModules[2].effects?.OfType<AfterimageSetBonusEffect>().FirstOrDefault()
                    : null;
                Check(tier6 != null, "[Runtime] AfterimageSet 6세트 효과 로드 실패", failures);
                if (tier6 != null)
                {
                    tier6.ApplyEffect(playerManager, 1);
                }

                try
                {
                    int flurryHitsLv2 = 0;
                    float flurryDmgLv2 = 0f;
                    float damageAtStartLv2 = 0f;

                    // 1~3타 진행 후 잔상 정리
                    for (int i = 0; i < 3; i++)
                    {
                        katana.Attack(Vector2.right);
                        AdvanceStepUntilEnded(katana);
                    }
                    katana.ClearAfterimages();

                    // 4타 (6세트 기준 4회차이므로 잔상 50% 동시 예약)
                    enemy.ResetStats();
                    katana.Attack(Vector2.right);
                    ComboMeleeWeapon.Step lv2Step4 = GetPrivateField<ComboMeleeWeapon.Step>(katana, "currentStep");
                    damageAtStartLv2 = GetPrivateFloat(katana, "damageAtStart", 0f);
                    AdvanceStepUntilEnded(katana);
                    flurryHitsLv2 = enemy.HitCount;
                    flurryDmgLv2 = enemy.TotalDamage;

                    Check(lv2Step4 != null && lv2Step4.name == "Flurry",
                        $"[Runtime] 다다미 묶음 Lv2 4타={lv2Step4?.name ?? "null"} (기대 Flurry)", failures);
                    Check(flurryHitsLv2 == 6, $"[Runtime] Flurry Lv2 적중 횟수={flurryHitsLv2} (기대 6)", failures);
                    float expectedLv2Damage = damageAtStartLv2 * 3.25f;
                    Check(Mathf.Abs(flurryDmgLv2 - expectedLv2Damage) <= FloatTolerance * 10f,
                        $"[Runtime] Flurry Lv2 피해={flurryDmgLv2:F3} (기대 {expectedLv2Damage:F3}, 비율 3.25)", failures);

                    // 잔상 재생 (0.2초 지연 + Flurry 35틱 ≈ 1.4초 이상 여유 있게 진행)
                    enemy.ResetStats();
                    for (int f = 0; f < 180; f++)
                    {
                        katana.StepAfterimages(1f / 60f);
                    }
                    int afterimageHits = enemy.HitCount;
                    float afterimageDmg = enemy.TotalDamage;
                    float expectedAfterimageDamage = damageAtStartLv2 * 3.25f * 0.50f;
                    Check(afterimageHits == 6, $"[Runtime] Flurry Lv2 잔상 적중 횟수={afterimageHits} (기대 6)", failures);
                    Check(Mathf.Abs(afterimageDmg - expectedAfterimageDamage) <= FloatTolerance * 10f,
                        $"[Runtime] Flurry Lv2 잔상 피해={afterimageDmg:F3} (기대 {expectedAfterimageDamage:F3}, 3.25 x 50%)", failures);

                    notes.Add($"Runtime: Cross={crossHits}타, Flurry Lv1={flurryHitsLv1}타({flurryDmgLv1:F2}/{expectedLv1Damage:F2}), " +
                        $"Lv2={flurryHitsLv2}타({flurryDmgLv2:F2}/{expectedLv2Damage:F2}), 잔상={afterimageHits}타({afterimageDmg:F2}/{expectedAfterimageDamage:F2})");
                }
                finally
                {
                    if (tier6 != null)
                    {
                        tier6.RemoveEffect(playerManager, 1);
                    }
                }
            }
            finally
            {
                if (katana != null)
                {
                    InvokeMethodIfExists(katana, "OnDisable");
                    InvokeMethodIfExists(katana, "OnDestroy");
                }
                if (effectController != null)
                {
                    InvokeMethod(effectController, "OnDestroy");
                }
                for (int i = cleanupObjects.Count - 1; i >= 0; i--)
                {
                    if (cleanupObjects[i] != null)
                    {
                        Object.DestroyImmediate(cleanupObjects[i]);
                    }
                }
            }
        }

        private static void VerifyExistingMeleePrefabsDefaultFields(List<string> failures)
        {
            foreach (string name in ExistingMeleeWeaponNames)
            {
                string path = $"{ExistingMeleePrefabFolder}/{name}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                ComboMeleeWeapon combo = prefab != null ? prefab.GetComponent<ComboMeleeWeapon>() : null;
                Check(combo != null, $"[기존 근접] {name}.prefab 로드 실패: {path}", failures);
                if (combo == null) continue;

                int replacedIndex = GetPrivateInt(combo, "replacedStepIndex", -1);
                // 채찍은 세 번째 공격이 기본으로 휘감기로 바뀐다. 나머지 무기에는 동작을 바꾸는 유물이 없어야 합니다.
                bool isWhip = name == "Whip";
                int expectedIndex = isWhip ? 2 : -1;
                Check(replacedIndex == expectedIndex, $"[기존 근접] {name}.replacedStepIndex={replacedIndex} (기대 {expectedIndex})", failures);
                ComboMeleeWeapon.ChainHopSettings chainHop = GetPrivateField<ComboMeleeWeapon.ChainHopSettings>(combo, "chainHop");
                bool chainHopEnabled = chainHop != null && chainHop.enabled;
                Check(chainHopEnabled == isWhip, $"[기존 근접] {name}.chainHop.enabled={chainHopEnabled} (기대 {isWhip})", failures);

                CheckStepsDefaultNewFields(name, "comboSteps", GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps"), failures);
                CheckStepsDefaultNewFields(name, "flurrySteps", GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "flurrySteps"), failures);
                CheckStepDefaultNewFields(name, "dashStep", GetPrivateField<ComboMeleeWeapon.Step>(combo, "dashStep"), failures);
                CheckStepDefaultNewFields(name, "constantSpinStep", GetPrivateField<ComboMeleeWeapon.Step>(combo, "constantSpinStep"), failures);
                CheckStepDefaultNewFields(name, "replacementStep", GetPrivateField<ComboMeleeWeapon.Step>(combo, "replacementStep"), failures);
            }
        }

        private static void CheckStepsDefaultNewFields(string weaponName, string group, ComboMeleeWeapon.Step[] steps, List<string> failures)
        {
            if (steps == null) return;
            for (int i = 0; i < steps.Length; i++)
            {
                CheckStepDefaultNewFields(weaponName, $"{group}[{i}]", steps[i], failures);
            }
        }

        private static void CheckStepDefaultNewFields(string weaponName, string label, ComboMeleeWeapon.Step step, List<string> failures)
        {
            if (step == null) return;
            Check(!step.bodyFollowsPose, $"[기존 근접] {weaponName}.{label}.bodyFollowsPose=true", failures);
            if (step.hits != null)
            {
                for (int i = 0; i < step.hits.Length; i++)
                {
                    if (step.hits[i] != null)
                    {
                        Check(step.hits[i].hitEffectFrames == null || step.hits[i].hitEffectFrames.Length == 0,
                            $"[기존 근접] {weaponName}.{label}.hits[{i}].hitEffectFrames 비어 있지 않음", failures);
                    }
                }
            }
        }

        internal static void AdvanceStepUntilEnded(ComboMeleeWeapon weapon)
        {
            float dt = 1f / 30f;
            for (int guard = 0; guard < 120; guard++)
            {
                if (GetPrivateField<object>(weapon, "currentStep") == null) break;
                InvokeMethod(weapon, "AdvanceStep", dt);
            }
        }

        internal static void EquipWeaponSafe(PlayerCombat playerCombat, WeaponData weaponData)
        {
            if (playerCombat.currentWeapon != null)
            {
                GameObject previousObj = playerCombat.currentWeapon.gameObject;
                playerCombat.currentWeapon = null;
                Object.DestroyImmediate(previousObj);
            }

            if (weaponData == null)
            {
                playerCombat.EquipWeapon(null, null);
            }
            else
            {
                playerCombat.EquipWeapon(weaponData.weaponPrefab, weaponData);
                if (playerCombat.currentWeapon != null)
                {
                    playerCombat.currentWeapon.gameObject.hideFlags = HideFlags.HideAndDontSave;
                    InvokeMethodIfExists(playerCombat.currentWeapon, "Awake");
                    InvokeMethodIfExists(playerCombat.currentWeapon, "OnEnable");
                }
            }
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

        private static void Check(bool condition, string message, List<string> failures)
        {
            if (!condition) failures.Add(message);
        }

        private static void CheckNoMissingReferences(Object asset, List<string> failures)
        {
            if (asset is GameObject go)
            {
                foreach (Component component in go.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                    {
                        failures.Add($"누락된 스크립트 컴포넌트: {go.name}");
                        continue;
                    }
                    CheckSerializedObject(component, go.name + "/" + component.GetType().Name, failures);
                }
            }
            else if (asset != null)
            {
                CheckSerializedObject(asset, asset.name, failures);
            }
        }

        private static void CheckSerializedObject(Object target, string label, List<string> failures)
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
                    failures.Add($"깨진 참조(Missing): {label}.{prop.propertyPath}");
                }
            }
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

        private static int GetPrivateInt(object target, string fieldName, int fallback)
        {
            if (target == null) return fallback;
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(int)) return (int)field.GetValue(target);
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

        internal static object InvokeMethod(object target, string methodName, params object[] args)
        {
            Type type = target.GetType();
            while (type != null)
            {
                MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (method != null) return method.Invoke(target, args);
                type = type.BaseType;
            }
            throw new MissingMethodException(target.GetType().Name, methodName);
        }

        internal static void InvokeMethodIfExists(object target, string methodName, params object[] args)
        {
            Type type = target.GetType();
            while (type != null)
            {
                MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (method != null)
                {
                    method.Invoke(target, args);
                    return;
                }
                type = type.BaseType;
            }
        }
    }
}

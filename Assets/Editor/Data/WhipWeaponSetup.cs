using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class WhipWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Whip.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Whip.prefab";
        public const string ElementEffectsPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ElementEffects/WhipElementEffects.asset";

        private const string SpearDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Spear.asset";
        private const string SpearPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Spear.prefab";
        private const string SpearHitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/SpearHitVFX.prefab";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Whip";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Whip";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Whip";
        private const string HitVfxPrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string HitAnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/MeleeHit";
        private const string ExistingMeleePrefabFolder = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated";

        private const string OutputDir = "output/whip";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string SetupLogPath = OutputDir + "/setup.txt";
        private const string VerifyLogPath = OutputDir + "/verification.txt";

        private const string WhipUniqueId = "3c1f6a52-8d47-4e0b-9a7e-5b2f10c86d94";
        private const string WhipNameKr = "채찍";
        private const string WhipNameEn = "Whip";
        private const string WhipDescKr = "다섯 번 연달아 후려치는 채찍입니다. 세 번째 공격은 멀리 찌릅니다.";
        private const string WhipDescEn = "Lashes five times in a row. The third hit strikes far ahead.";

        private const float PixelsPerUnit = 32f;
        private const float HitClipFrameRate = 30f;
        private const int AttackFramesPerAction = 7;
        private const int HitFramesPerAction = 7;
        private const float MeleePaceFloor = 0.5f;
        private const float TargetHitsTolerance = 0.01f;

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

        private static readonly float[] TargetHitsPerSec = { 3.49f, 3.70f, 3.91f, 4.12f, 4.33f };
        private static readonly float[] RaritySizeMultipliers = { 1f, 1.04f, 1.08f, 1.12f, 1.16f };

        private static readonly string[] ExistingMeleeWeaponNames =
        {
            "BattleStaff",
            "GreatSword",
            "Hammer",
            "Hatchet",
            "Spear",
            "TwinDagger"
        };

        private readonly struct ActionSpec
        {
            public readonly string name;
            public readonly int bodyFrameCount;
            public readonly int rewindFrameCount;
            public readonly int bodyGrowTicks;
            public readonly int bodyShrinkTicks;
            public readonly int effectTick;
            public readonly int hitTick;
            public readonly float damageRatio;
            public readonly ComboMeleeWeapon.HitShape shape;
            public readonly float forwardOffset;
            public readonly float range;
            public readonly float arcAngle;
            public readonly float lineWidth;
            public readonly float lineStart;
            public readonly int soundSet;

            public ActionSpec(
                string name,
                int bodyFrameCount,
                int rewindFrameCount,
                int bodyGrowTicks,
                int bodyShrinkTicks,
                int effectTick,
                int hitTick,
                float damageRatio,
                ComboMeleeWeapon.HitShape shape,
                float forwardOffset,
                float range,
                float arcAngle,
                float lineWidth,
                float lineStart,
                int soundSet)
            {
                this.name = name;
                this.bodyFrameCount = bodyFrameCount;
                this.rewindFrameCount = rewindFrameCount;
                this.bodyGrowTicks = bodyGrowTicks;
                this.bodyShrinkTicks = bodyShrinkTicks;
                this.effectTick = effectTick;
                this.hitTick = hitTick;
                this.damageRatio = damageRatio;
                this.shape = shape;
                this.forwardOffset = forwardOffset;
                this.range = range;
                this.arcAngle = arcAngle;
                this.lineWidth = lineWidth;
                this.lineStart = lineStart;
                this.soundSet = soundSet;
            }
        }

        private static readonly ActionSpec[] ActionSpecs =
        {
            new ActionSpec("Swing",    9,  6, 4, 0, 4, 5, 1.0f, ComboMeleeWeapon.HitShape.Arc,   0f, 107f, 170f, 16f, -8f, 0),
            new ActionSpec("Return",   6,  6, 0, 0, 1, 2, 1.0f, ComboMeleeWeapon.HitShape.Arc,   0f, 107f, 170f, 16f, -8f, 0),
            new ActionSpec("Thrust",   6,  6, 0, 0, 1, 2, 1.3f, ComboMeleeWeapon.HitShape.Line,  0f, 170f, 180f, 26f,  0f, 1),
            new ActionSpec("Lash",     8,  6, 0, 0, 3, 4, 1.2f, ComboMeleeWeapon.HitShape.Arc,  75f,  80f, 360f, 16f, -8f, 1),
            new ActionSpec("LashBack", 14, 0, 0, 8, 1, 2, 1.5f, ComboMeleeWeapon.HitShape.Arc,  75f,  80f, 360f, 16f, -8f, 1)
        };

        static WhipWeaponSetup() => EditorApplication.update += ProcessRequest;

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

        [MenuItem("Tools/Nytherion/Whip/채찍 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("채찍(Whip) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            EnsureFolder(HitVfxPrefabFolder);
            EnsureFolder(HitAnimationFolder);
            EnsureFolder(Path.GetDirectoryName(WeaponPrefabPath).Replace('\\', '/'));

            WeaponData spearData = AssetDatabase.LoadAssetAtPath<WeaponData>(SpearDataPath);
            GameObject spearPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpearPrefabPath);
            GameObject spearHitVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpearHitVfxPrefabPath);
            MeleeElementEffectData elementEffects = AssetDatabase.LoadAssetAtPath<MeleeElementEffectData>(ElementEffectsPath);
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);

            if (spearData == null || spearPrefab == null || spearHitVfxPrefab == null || elementEffects == null || database == null)
            {
                throw new InvalidOperationException(
                    $"필수 참조 에셋 누락 (SpearData={spearData != null}, SpearPrefab={spearPrefab != null}, " +
                    $"SpearHitVFX={spearHitVfxPrefab != null}, WhipElementEffects={elementEffects != null}, ItemDatabase={database != null})");
            }

            ComboMeleeWeapon spearCombo = spearPrefab.GetComponent<ComboMeleeWeapon>();
            SpriteRenderer spearWeaponRenderer = spearPrefab.GetComponent<SpriteRenderer>();
            SpriteRenderer spearHitRenderer = spearHitVfxPrefab.GetComponent<SpriteRenderer>();
            PooledVFXAnimationEvent spearHitPooled = spearHitVfxPrefab.GetComponent<PooledVFXAnimationEvent>();
            if (spearCombo == null || spearWeaponRenderer == null || spearHitRenderer == null || spearHitPooled == null)
            {
                throw new InvalidOperationException("Spear.prefab 또는 SpearHitVFX.prefab의 필수 컴포넌트를 찾지 못했습니다.");
            }

            // 1. 등급별 무기 스프라이트·아이콘 로드 (임포트 설정 변경 없음)
            WeaponTierVisual[] tierVisuals = new WeaponTierVisual[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                Sprite held = LoadSingleSprite($"{WeaponSpriteFolder}/Whip_{suffix}.png");
                Sprite icon = LoadSingleSprite($"{WeaponIconFolder}/Whip_{suffix}_Icon.png");
                tierVisuals[t] = new WeaponTierVisual
                {
                    rarity = TierSpecs[t].rarity,
                    weaponSprite = held,
                    icon = icon
                };
            }

            // 2. 본체·되감기·공격 이펙트·피격 이펙트 스프라이트 이름으로 로드
            Dictionary<string, Sprite>[] bodySheets = new Dictionary<string, Sprite>[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                bodySheets[t] = LoadSpriteMap($"{WeaponSpriteFolder}/WhipBody_{TierSpecs[t].suffix}.png");
            }

            Dictionary<string, Sprite> baseAttackSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipAttack_Base.png");
            Dictionary<string, Sprite> epicAttackSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipAttack_Epic.png");
            Dictionary<string, Sprite> legendaryAttackSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipAttack_Legendary.png");
            Dictionary<string, Sprite> hitSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipHit.png");

            // 3. 피격 이펙트 5개 (애니메이션 클립, 컨트롤러, 프리팹) 생성/갱신
            GameObject[] hitPrefabs = new GameObject[ActionSpecs.Length];
            for (int a = 0; a < ActionSpecs.Length; a++)
            {
                ActionSpec spec = ActionSpecs[a];
                Sprite[] hitFrames = ExtractSequence(hitSheet, $"WhipHit_{spec.name}_", HitFramesPerAction);
                AnimatorController hitController = CreateOrUpdateHitAnimation($"WhipHit_{spec.name}", hitFrames);
                string hitPrefabPath = GetHitVfxPrefabPath(spec.name);
                string poolTag = $"WhipHitVFX_{spec.name}";

                hitPrefabs[a] = CreateOrUpdatePrefab(hitPrefabPath, root =>
                {
                    root.transform.localPosition = Vector3.zero;
                    root.transform.localRotation = Quaternion.identity;
                    root.transform.localScale = Vector3.one;

                    SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                    sr.sprite = hitFrames[0];
                    sr.sharedMaterial = spearHitRenderer.sharedMaterial;
                    sr.color = Color.white;
                    sr.sortingLayerID = spearHitRenderer.sortingLayerID;
                    sr.sortingOrder = spearHitRenderer.sortingOrder;
                    sr.flipX = false;
                    sr.flipY = false;

                    Animator animator = EnsureComponent<Animator>(root);
                    animator.runtimeAnimatorController = hitController;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.applyRootMotion = false;

                    PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                    SerializedObject so = new SerializedObject(pooled);
                    so.FindProperty("poolTag").stringValue = poolTag;
                    so.FindProperty("animationStates").arraySize = 0;
                    so.FindProperty("useUprightTravelDirection").boolValue = spearHitPooled.UseUprightTravelDirection;
                    so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                });
            }

            // 4. 콤보 동작 5개 구성
            ComboMeleeWeapon.Pose defaultPose = new ComboMeleeWeapon.Pose
            {
                angle = 0f,
                reach = 0f,
                flip = false,
                grip = 17f,
                secondAngle = 0f,
                secondReach = 0f,
                secondFlip = false
            };

            ComboMeleeWeapon.Step[] steps = new ComboMeleeWeapon.Step[ActionSpecs.Length];
            for (int a = 0; a < ActionSpecs.Length; a++)
            {
                ActionSpec spec = ActionSpecs[a];
                ComboMeleeWeapon.Pose[] poses = new ComboMeleeWeapon.Pose[spec.bodyFrameCount];
                for (int p = 0; p < poses.Length; p++)
                {
                    poses[p] = defaultPose;
                }

                ComboMeleeWeapon.BodyFrameSet[] bodyFrames = new ComboMeleeWeapon.BodyFrameSet[TierSpecs.Length];
                ComboMeleeWeapon.BodyFrameSet[] rewindFrames = spec.rewindFrameCount > 0
                    ? new ComboMeleeWeapon.BodyFrameSet[TierSpecs.Length]
                    : Array.Empty<ComboMeleeWeapon.BodyFrameSet>();

                for (int t = 0; t < TierSpecs.Length; t++)
                {
                    string tierSuffix = TierSpecs[t].suffix;
                    bodyFrames[t] = new ComboMeleeWeapon.BodyFrameSet
                    {
                        frames = ExtractSequence(bodySheets[t], $"WhipBody_{tierSuffix}_{spec.name}_", spec.bodyFrameCount)
                    };
                    if (spec.rewindFrameCount > 0)
                    {
                        rewindFrames[t] = new ComboMeleeWeapon.BodyFrameSet
                        {
                            frames = ExtractSequence(bodySheets[t], $"WhipBody_{tierSuffix}_{spec.name}Rewind_", spec.rewindFrameCount)
                        };
                    }
                }

                ComboMeleeWeapon.EffectCue effectCue = new ComboMeleeWeapon.EffectCue
                {
                    tick = spec.effectTick,
                    offset = Vector2.zero,
                    angle = 0f,
                    frames = ExtractSequence(baseAttackSheet, $"WhipAttack_Base_{spec.name}_", AttackFramesPerAction),
                    epicFrames = ExtractSequence(epicAttackSheet, $"WhipAttack_Epic_{spec.name}_", AttackFramesPerAction),
                    legendaryFrames = ExtractSequence(legendaryAttackSheet, $"WhipAttack_Legendary_{spec.name}_", AttackFramesPerAction),
                    ground = false,
                    groundCenter = 0f,
                    groundPull = 0f,
                    keepPlaying = true
                };

                ComboMeleeWeapon.HitCue hitCue = new ComboMeleeWeapon.HitCue
                {
                    tick = spec.hitTick,
                    activeTicks = 2,
                    damageRatio = spec.damageRatio,
                    shape = spec.shape,
                    range = spec.range,
                    forwardOffset = spec.forwardOffset,
                    arcCenter = 0f,
                    arcAngle = spec.arcAngle,
                    lineWidth = spec.lineWidth,
                    lineStart = spec.lineStart,
                    reverseHitEffect = false,
                    hitEffectPrefab = hitPrefabs[a]
                };

                ComboMeleeWeapon.SoundCue soundCue = new ComboMeleeWeapon.SoundCue
                {
                    tick = spec.effectTick,
                    set = spec.soundSet
                };

                steps[a] = new ComboMeleeWeapon.Step
                {
                    name = spec.name,
                    poses = poses,
                    effects = new[] { effectCue },
                    hits = new[] { hitCue },
                    sounds = new[] { soundCue },
                    bodyFrames = bodyFrames,
                    rewindFrames = rewindFrames,
                    bodyGrowTicks = spec.bodyGrowTicks,
                    bodyShrinkTicks = spec.bodyShrinkTicks
                };
            }

            ComboMeleeWeapon.SoundSet[] copiedSounds = CopySoundSets(spearCombo);

            // 5. 무기 프리팹 Whip.prefab 생성/갱신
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
                SetPrivateField(combo, "comboSteps", steps);
                SetPrivateField(combo, "dashStep", new ComboMeleeWeapon.Step());
                SetPrivateField(combo, "comboResetTime", 0.35f);
                SetPrivateField(combo, "dashAttackWindow", 0.35f);
                SetPrivateField(combo, "lockedStepIndex", -1);
                SetPrivateField(combo, "flurrySteps", Array.Empty<ComboMeleeWeapon.Step>());
                SetPrivateField(combo, "constantSpinStep", new ComboMeleeWeapon.Step());
                SetPrivateField(combo, "waveStepIndices", Array.Empty<int>());
                SetPrivateField(combo, "wavePrefab", null);
                SetPrivateField(combo, "idlePose", defaultPose);
                SetPrivateField(combo, "handOffset", new Vector2(0f, -2f));
                SetPrivateField(combo, "recoverTime", 0.2334f);
                SetPrivateField(combo, "hasSecondBlade", false);
                SetPrivateField(combo, "swingSounds", copiedSounds);
                SetPrivateField(combo, "elementEffects", elementEffects);
                SetPrivateField(combo, "referenceCooldown", 0.3f);
                SetPrivateField(combo, "maxPace", 3f);
                SetPrivateField(combo, "raritySizeMultipliers", (float[])RaritySizeMultipliers.Clone());
                SetPrivateField(combo, "maxSizeMultiplier", 2f);
                EditorUtility.SetDirty(combo);
            });

            ComboMeleeWeapon whipCombo = weaponPrefabObj.GetComponent<ComboMeleeWeapon>();
            if (whipCombo == null)
            {
                throw new InvalidOperationException("Whip.prefab에 ComboMeleeWeapon 컴포넌트가 없습니다.");
            }

            // 6. WeaponData (Whip.asset) 생성/갱신 (기존 GUID 유지)
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.itemName_KR = WhipNameKr;
            data.itemName_EN = WhipNameEn;
            data.description_KR = WhipDescKr;
            data.description_EN = WhipDescEn;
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

            data.damage = 6f;
            data.range = 170f / PixelsPerUnit;
            data.cooldown = 0.3f;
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
            data.hitEffectPrefab = hitPrefabs[0];
            data.weaponPrefab = whipCombo;
            data.isArchivable = spearData.isArchivable;
            data.rarityCooldownMultipliers = ComputeCooldownMultipliers(data.cooldown, whipCombo);

            SerializedObject dataSo = new SerializedObject(data);
            dataSo.FindProperty("uniqueID").stringValue = WhipUniqueId;
            dataSo.FindProperty("_rarity").enumValueIndex = (int)Rarity.Common;
            dataSo.FindProperty("hasAppliedRarityStats").boolValue = false;
            dataSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 7. ItemDatabaseSO에 1회만 등록 (근접 무기는 가챠 풀이 아닌 ItemDatabaseSO -> 상점 경로로 등장)
            RegisterInDatabaseOnce(database, data);

            string summary = "PASS 채찍(Whip) 무기 에셋·프리팹·피격 이펙트 생성 및 갱신 완료\n" +
                $"Data={DataPath} (ID={data.ID})\n" +
                $"WeaponPrefab={WeaponPrefabPath}\n" +
                $"HitPrefabs={hitPrefabs.Length}개 (WhipHitVFX_Swing~LashBack)\n" +
                $"CooldownMultipliers=[{string.Join(", ", data.rarityCooldownMultipliers.Select(v => v.ToString("F4", CultureInfo.InvariantCulture)))}]\n";
            File.WriteAllText(SetupLogPath, summary, Encoding.UTF8);
            Debug.Log("[WhipWeaponSetup] " + summary, data);
        }

        [MenuItem("Tools/Nytherion/Whip/채찍 무기 검증")]
        public static void VerifyAll()
        {
            Directory.CreateDirectory(OutputDir);
            List<string> failures = new List<string>();
            List<string> notes = new List<string>();

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            GameObject prefabObj = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);
            ComboMeleeWeapon combo = prefabObj != null ? prefabObj.GetComponent<ComboMeleeWeapon>() : null;
            MeleeElementEffectData elementEffects = AssetDatabase.LoadAssetAtPath<MeleeElementEffectData>(ElementEffectsPath);
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);

            Check(data != null, $"WeaponData 누락: {DataPath}", failures);
            Check(prefabObj != null && combo != null, $"Whip.prefab 또는 ComboMeleeWeapon 누락: {WeaponPrefabPath}", failures);
            Check(elementEffects != null, $"WhipElementEffects.asset 누락: {ElementEffectsPath}", failures);
            Check(database != null, $"ItemDatabaseSO 누락: {DatabasePath}", failures);

            if (data != null) CheckNoMissingReferences(data, failures);
            if (prefabObj != null) CheckNoMissingReferences(prefabObj, failures);
            if (elementEffects != null) CheckNoMissingReferences(elementEffects, failures);

            // 1. 피격 이펙트 5개 검증 (30fps, 7장, AnimationFinished, 고유 poolTag, useUprightTravelDirection)
            HashSet<string> poolTags = new HashSet<string>();
            int totalHitSprites = 0;
            for (int a = 0; a < ActionSpecs.Length; a++)
            {
                string action = ActionSpecs[a].name;
                string hitPath = GetHitVfxPrefabPath(action);
                GameObject hitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(hitPath);
                Check(hitPrefab != null, $"피격 프리팹 누락: {hitPath}", failures);
                if (hitPrefab == null) continue;

                CheckNoMissingReferences(hitPrefab, failures);

                PooledVFXAnimationEvent pooled = hitPrefab.GetComponent<PooledVFXAnimationEvent>();
                Check(pooled != null, $"[{action}] PooledVFXAnimationEvent 누락", failures);
                if (pooled != null)
                {
                    SerializedObject pooledSo = new SerializedObject(pooled);
                    string tag = pooledSo.FindProperty("poolTag").stringValue;
                    Check(!string.IsNullOrEmpty(tag), $"[{action}] poolTag 비어 있음", failures);
                    Check(poolTags.Add(tag), $"[{action}] poolTag 중복: {tag}", failures);
                    Check(pooled.UseUprightTravelDirection, $"[{action}] useUprightTravelDirection=false", failures);
                }

                string clipPath = $"{HitAnimationFolder}/WhipHit_{action}.anim";
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                Check(clip != null, $"[{action}] AnimationClip 누락: {clipPath}", failures);
                if (clip != null)
                {
                    Check(Mathf.Abs(clip.frameRate - HitClipFrameRate) < 0.01f, $"[{action}] clip.frameRate={clip.frameRate} (기대 30)", failures);
                    EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
                    ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
                    int nonNullSprites = keys != null ? keys.Count(k => k.value is Sprite) : 0;
                    totalHitSprites += nonNullSprites;
                    Check(nonNullSprites == HitFramesPerAction, $"[{action}] 피격 애니메이션 스프라이트 수={nonNullSprites} (기대 {HitFramesPerAction})", failures);
                    bool hasEndEvent = clip.events != null && clip.events.Any(e => e.functionName == nameof(PooledVFXAnimationEvent.AnimationFinished));
                    Check(hasEndEvent, $"[{action}] AnimationFinished 이벤트 누락", failures);
                }
            }
            Check(totalHitSprites == 35, $"피격 스프라이트 총 수={totalHitSprites} (기대 35)", failures);

            // 2. Whip.prefab 동작·본체·되감기·이펙트·타격·속성 이펙트 검증
            if (combo != null)
            {
                MeleeElementEffectData assignedElement = GetPrivateField<MeleeElementEffectData>(combo, "elementEffects");
                Check(assignedElement == elementEffects, "Whip.prefab의 elementEffects가 WhipElementEffects.asset와 연결되지 않음", failures);

                ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
                Check(steps != null && steps.Length == ActionSpecs.Length, $"comboSteps 수={steps?.Length ?? 0} (기대 {ActionSpecs.Length})", failures);

                if (steps != null && steps.Length == ActionSpecs.Length)
                {
                    int[] bodyCountsByTier = new int[TierSpecs.Length];
                    int[] rewindCountsByTier = new int[TierSpecs.Length];
                    int baseEffectCount = 0;
                    int epicEffectCount = 0;
                    int legendaryEffectCount = 0;

                    for (int a = 0; a < ActionSpecs.Length; a++)
                    {
                        ActionSpec spec = ActionSpecs[a];
                        ComboMeleeWeapon.Step step = steps[a];
                        Check(step != null, $"comboSteps[{a}] null", failures);
                        if (step == null) continue;

                        int poseCount = step.poses != null ? step.poses.Length : 0;
                        Check(poseCount == spec.bodyFrameCount, $"[{spec.name}] poses 수={poseCount} (기대 {spec.bodyFrameCount})", failures);

                        // 5등급 본체 그림 수 == poses 수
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
                                    int nonNull = frames.Count(s => s != null);
                                    Check(nonNull == count, $"[{spec.name}][{TierSpecs[t].suffix}] bodyFrames에 null 스프라이트 포함", failures);
                                    bodyCountsByTier[t] += nonNull;
                                }
                            }
                        }

                        // 되감기 그림 수
                        if (spec.rewindFrameCount > 0)
                        {
                            Check(step.rewindFrames != null && step.rewindFrames.Length == TierSpecs.Length,
                                $"[{spec.name}] rewindFrames 등급 수={step.rewindFrames?.Length ?? 0} (기대 {TierSpecs.Length})", failures);
                            if (step.rewindFrames != null)
                            {
                                for (int t = 0; t < Mathf.Min(step.rewindFrames.Length, TierSpecs.Length); t++)
                                {
                                    Sprite[] frames = step.rewindFrames[t]?.frames;
                                    int count = frames != null ? frames.Length : 0;
                                    Check(count == spec.rewindFrameCount,
                                        $"[{spec.name}][{TierSpecs[t].suffix}] rewindFrames 수={count} (기대 {spec.rewindFrameCount})", failures);
                                    if (frames != null)
                                    {
                                        int nonNull = frames.Count(s => s != null);
                                        Check(nonNull == count, $"[{spec.name}][{TierSpecs[t].suffix}] rewindFrames에 null 스프라이트 포함", failures);
                                        rewindCountsByTier[t] += nonNull;
                                    }
                                }
                            }
                        }
                        else
                        {
                            Check(step.rewindFrames == null || step.rewindFrames.Length == 0,
                                $"[{spec.name}] rewindFrames가 비어 있지 않음", failures);
                        }

                        // 이펙트 tick, keepPlaying, 3묶음 스프라이트, 7속성 대체 검증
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
                                Check(bCount == AttackFramesPerAction && eCount == AttackFramesPerAction && lCount == AttackFramesPerAction,
                                    $"[{spec.name}] 이펙트 프레임 수 불일치 (Base={bCount}, Epic={eCount}, Legendary={lCount})", failures);
                                baseEffectCount += bCount;
                                epicEffectCount += eCount;
                                legendaryEffectCount += lCount;

                                if (elementEffects != null)
                                {
                                    VerifyElementOverrides(elementEffects, spec.name, "Base", cue.frames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Epic", cue.epicFrames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Legendary", cue.legendaryFrames, failures);
                                }
                            }
                        }

                        // 타격 tick, hitEffectPrefab 검증
                        Check(step.hits != null && step.hits.Length == 1, $"[{spec.name}] hits 수={step.hits?.Length ?? 0} (기대 1)", failures);
                        if (step.hits != null)
                        {
                            foreach (ComboMeleeWeapon.HitCue hit in step.hits)
                            {
                                Check(hit != null && hit.tick >= 0 && hit.tick < poseCount,
                                    $"[{spec.name}] 타격 tick={hit?.tick ?? -1} 범위 초과 (0~{poseCount - 1})", failures);
                                Check(hit != null && hit.hitEffectPrefab != null,
                                    $"[{spec.name}] hit.hitEffectPrefab 누락", failures);
                            }
                        }
                    }

                    for (int t = 0; t < TierSpecs.Length; t++)
                    {
                        Check(bodyCountsByTier[t] == 43, $"[{TierSpecs[t].suffix}] 본체 스프라이트 수={bodyCountsByTier[t]} (기대 43)", failures);
                        Check(rewindCountsByTier[t] == 24, $"[{TierSpecs[t].suffix}] 되감기 스프라이트 수={rewindCountsByTier[t]} (기대 24)", failures);
                    }
                    Check(baseEffectCount == 35 && epicEffectCount == 35 && legendaryEffectCount == 35,
                        $"이펙트 스프라이트 수 불일치 (Base={baseEffectCount}, Epic={epicEffectCount}, Legendary={legendaryEffectCount}, 기대 각 35)", failures);
                }
            }

            // 3. ItemDatabase 등록 1회 및 uniqueID 중복 없음
            if (database != null && data != null)
            {
                int regCount = database.allItems != null ? database.allItems.Count(item => item == data) : 0;
                Check(regCount == 1, $"ItemDatabaseSO Whip 등록 수={regCount} (기대 1)", failures);
                Check(data.ID == WhipUniqueId, $"Whip uniqueID={data.ID} (기대 {WhipUniqueId})", failures);

                int idMatches = database.allItems != null
                    ? database.allItems.Count(item => item != null && item.ID == data.ID)
                    : 0;
                Check(idMatches == 1, $"ItemDatabaseSO uniqueID 중복 감지: count={idMatches}", failures);
            }

            // 4. 5등급 초당 타격 목표 ±0.01 검증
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

            // 5. 기존 근접 6종 프리팹에 새 필드 값이 들어가지 않아 기존 경로를 타는지 검증
            VerifyExistingMeleePrefabsUntouched(failures);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(failures.Count == 0
                ? "PASS 채찍(Whip) 전체 검증 통과"
                : $"FAIL 채찍(Whip) 검증 실패 ({failures.Count}건)");
            sb.AppendLine("=== 5등급 템포·DPS ===");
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
            Debug.Log($"[WhipWeaponSetup] 검증 완료: {(failures.Count == 0 ? "PASS" : $"FAIL ({failures.Count}건)")} -> {VerifyLogPath}");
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
                bool ok = replaced != null && replaced.Length > 0 && replaced[0] != null && replaced[0] != originalFrames[0];
                Check(ok, $"[속성 이펙트] {trait} / {bundleName} / {actionName}: 대체 첫 프레임이 원본과 같거나 누락됨", failures);
            }
        }

        private static void VerifyExistingMeleePrefabsUntouched(List<string> failures)
        {
            foreach (string name in ExistingMeleeWeaponNames)
            {
                string path = $"{ExistingMeleePrefabFolder}/{name}.prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                ComboMeleeWeapon combo = prefab != null ? prefab.GetComponent<ComboMeleeWeapon>() : null;
                Check(combo != null, $"[기존 근접] {name}.prefab 로드 실패: {path}", failures);
                if (combo == null) continue;

                CheckStepsUseLegacyPath(name, "comboSteps", GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps"), failures);
                CheckStepsUseLegacyPath(name, "flurrySteps", GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "flurrySteps"), failures);
                ComboMeleeWeapon.Step dash = GetPrivateField<ComboMeleeWeapon.Step>(combo, "dashStep");
                if (dash != null) CheckStepUsesLegacyPath(name, "dashStep", dash, failures);
                ComboMeleeWeapon.Step spin = GetPrivateField<ComboMeleeWeapon.Step>(combo, "constantSpinStep");
                if (spin != null) CheckStepUsesLegacyPath(name, "constantSpinStep", spin, failures);
            }
        }

        private static void CheckStepsUseLegacyPath(string weaponName, string group, ComboMeleeWeapon.Step[] steps, List<string> failures)
        {
            if (steps == null) return;
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i] != null) CheckStepUsesLegacyPath(weaponName, $"{group}[{i}]", steps[i], failures);
            }
        }

        private static void CheckStepUsesLegacyPath(string weaponName, string label, ComboMeleeWeapon.Step step, List<string> failures)
        {
            bool hasBody = step.bodyFrames != null && step.bodyFrames.Any(s => s != null && s.frames != null && s.frames.Length > 0);
            bool hasRewind = step.rewindFrames != null && step.rewindFrames.Any(s => s != null && s.frames != null && s.frames.Length > 0);
            Check(!hasBody, $"[기존 근접] {weaponName}.{label}에 bodyFrames가 설정됨", failures);
            Check(!hasRewind, $"[기존 근접] {weaponName}.{label}에 rewindFrames가 설정됨", failures);
            Check(step.bodyGrowTicks == 0, $"[기존 근접] {weaponName}.{label}에 bodyGrowTicks={step.bodyGrowTicks}", failures);
            Check(step.bodyShrinkTicks == 0, $"[기존 근접] {weaponName}.{label}에 bodyShrinkTicks={step.bodyShrinkTicks}", failures);

            if (step.effects != null)
            {
                for (int i = 0; i < step.effects.Length; i++)
                {
                    if (step.effects[i] != null)
                    {
                        Check(!step.effects[i].keepPlaying, $"[기존 근접] {weaponName}.{label}.effects[{i}].keepPlaying=true", failures);
                    }
                }
            }

            if (step.hits != null)
            {
                for (int i = 0; i < step.hits.Length; i++)
                {
                    if (step.hits[i] != null)
                    {
                        Check(step.hits[i].hitEffectPrefab == null, $"[기존 근접] {weaponName}.{label}.hits[{i}].hitEffectPrefab 설정됨", failures);
                    }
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
            float refCd = GetPrivateFloat(combo, "referenceCooldown", 0.3f);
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

        private static AnimatorController CreateOrUpdateHitAnimation(string name, Sprite[] frames)
        {
            string basePath = $"{HitAnimationFolder}/{name}";
            string clipPath = basePath + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = HitClipFrameRate;
            clip.wrapMode = WrapMode.Once;
            clip.ClearCurves();

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / HitClipFrameRate, value = frames[i] };
            }
            float endTime = frames.Length / HitClipFrameRate;
            keys[frames.Length] = new ObjectReferenceKeyframe { time = endTime, value = null };

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.startTime = 0f;
            settings.stopTime = (frames.Length + 1) / HitClipFrameRate;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent { time = endTime, functionName = nameof(PooledVFXAnimationEvent.AnimationFinished) }
            });

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            string controllerPath = basePath + ".controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == name)
                ?? stateMachine.states.Select(entry => entry.state).FirstOrDefault()
                ?? stateMachine.AddState(name);
            state.name = name;
            state.motion = clip;
            state.speed = 1f;
            stateMachine.defaultState = state;

            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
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

        private static void RegisterInDatabaseOnce(ItemDatabaseSO database, WeaponData data)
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

        private static ComboMeleeWeapon.SoundSet[] CopySoundSets(ComboMeleeWeapon source)
        {
            ComboMeleeWeapon.SoundSet[] original = GetPrivateField<ComboMeleeWeapon.SoundSet[]>(source, "swingSounds");
            if (original == null || original.Length == 0) return Array.Empty<ComboMeleeWeapon.SoundSet>();

            ComboMeleeWeapon.SoundSet[] copy = new ComboMeleeWeapon.SoundSet[original.Length];
            for (int i = 0; i < original.Length; i++)
            {
                ComboMeleeWeapon.SoundSet item = original[i];
                copy[i] = new ComboMeleeWeapon.SoundSet
                {
                    clips = item?.clips != null ? (AudioClip[])item.clips.Clone() : Array.Empty<AudioClip>(),
                    volume = item != null ? item.volume : 0.5f
                };
            }
            return copy;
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
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            Dictionary<string, Sprite> map = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (Object obj in all)
            {
                if (obj is Sprite sprite)
                {
                    map[sprite.name] = sprite;
                }
            }
            if (map.Count == 0)
            {
                throw new InvalidOperationException("스프라이트 시트 로드 실패: " + path);
            }
            return map;
        }

        private static Sprite[] ExtractSequence(Dictionary<string, Sprite> map, string prefix, int count)
        {
            Sprite[] frames = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string key = prefix + i;
                if (!map.TryGetValue(key, out Sprite sprite) || sprite == null)
                {
                    throw new InvalidOperationException("스프라이트 누락: " + key);
                }
                frames[i] = sprite;
            }
            return frames;
        }

        private static string GetHitVfxPrefabPath(string actionName) => $"{HitVfxPrefabFolder}/WhipHitVFX_{actionName}.prefab";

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
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return field != null && field.FieldType == typeof(float) ? (float)field.GetValue(target) : fallback;
        }

        private static T GetPrivateField<T>(object target, string fieldName) where T : class
        {
            if (target == null) return null;
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return field != null ? field.GetValue(target) as T : null;
        }
    }
}

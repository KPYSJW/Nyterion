using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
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
using UnityEditor.Animations;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class WhipWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Whip.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Whip.prefab";
        public const string ElementEffectsPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ElementEffects/WhipElementEffects.asset";

        public const string IronWeightDataPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/IronWeight.asset";

        private const string IronWeightSpritePath = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility/IronWeight.png";
        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string EpicRelicGachaPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset";
        private const string AfterimageSetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/AfterimageSet.asset";
        private const string IronWeightRelicName = "IronWeight";
        private const string IronWeightDescKr = "[채찍 전용]\n• 채찍 끝에 맞은 적이 100% 더 큰 피해를 받음\n• 추가 피해가 레벨당 +10% 증가 (2레벨부터)";
        private const string IronWeightDescEn = "[Whip Only]\n• Enemies struck by the whip's tip take 100% more damage\n• Bonus +10% per level from Lv2";
        private const int IronWeightGachaWeight = 100;
        private const int HopStepIndex = 2;
        private const int HopTicks = 12;
        private const int HopMaxTargets = 2;
        private const float HopFirstRange = 88f;
        private const float HopRange = 64f;
        private const float HopMaxReach = 88f;
        private const int RingVariants = 4;
        private const int RingFrames = 5;
        private const int LinkVariants = 8;
        private const int LinkFrames = 3;
        private const float HopDamageRatio = 1.3f;
        private const float TipStart = 0.75f;
        private const float TipDamageBonus = 0f;
        private const float TipRelicDamageBonus = 1.0f;
        private const float TipRelicDamagePerLevel = 0.1f;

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


        private const string WhipUniqueId = "3c1f6a52-8d47-4e0b-9a7e-5b2f10c86d94";
        private const string WhipNameKr = "채찍";
        private const string WhipNameEn = "Whip";
        private const string WhipDescKr = "다섯 번 연달아 후려치는 채찍입니다. 세 번째 공격은 가까운 적을 휘감고 옆의 적에게 옮겨 갑니다.";
        private const string WhipDescEn = "Lashes five times in a row. The third hit coils around a nearby enemy, then leaps to another.";

        private const float PixelsPerUnit = 32f;
        // 도트는 그대로 두고 표시 크기만 4/7로 줄인 배율입니다. 바꾸면 ActionSpecs의 거리와 GripPixels도 같은 비율로 맞춥니다.
        private const float BodyPixelsPerUnit = 56f;
        private const float EffectPixelsPerUnit = 35f;
        private const float GripPixels = 23.4f;
        private const float SizeTolerance = 0.01f;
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
            // 끝부분 판정 타원입니다. 색이 바뀌는 궤적 그림과 같은 모양이어야 합니다.
            public readonly Vector2 tipCenter;
            public readonly Vector2 tipRadii;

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
                int soundSet,
                float tipCenterX,
                float tipRadiusX,
                float tipRadiusY)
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
                tipCenter = new Vector2(tipCenterX, 0f);
                tipRadii = new Vector2(tipRadiusX, tipRadiusY);
            }
        }

        private static readonly ActionSpec[] ActionSpecs =
        {
            new ActionSpec("Swing",    9,  6, 4, 0, 4, 5, 1.0f, ComboMeleeWeapon.HitShape.Arc,   0f,  61f, 170f, 16f, -8f, 0, 0f, 61f, 61f),
            new ActionSpec("Return",   6,  6, 0, 0, 1, 2, 1.0f, ComboMeleeWeapon.HitShape.Arc,   0f,  61f, 170f, 16f, -8f, 0, 0f, 61f, 61f),
            new ActionSpec("Thrust",   6,  6, 0, 0, 1, 2, 1.3f, ComboMeleeWeapon.HitShape.Line,  0f,  97f, 180f, 17f,  0f, 1, 0f, 97f, 97f),
            new ActionSpec("Lash",     8,  6, 0, 0, 3, 4, 1.2f, ComboMeleeWeapon.HitShape.Arc,  43f,  45f, 360f, 16f, -8f, 1, 4.57f, 82.3f, 41.6f),
            new ActionSpec("LashBack", 14, 0, 0, 8, 1, 2, 1.5f, ComboMeleeWeapon.HitShape.Arc,  43f,  45f, 360f, 16f, -8f, 1, 4.57f, 82.3f, 41.6f)
        };

        [MenuItem("Tools/Nytherion/Whip/채찍 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("채찍(Whip) 에셋은 편집 모드에서 생성해 주세요.");
            }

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

            Sprite ironWeightSprite = LoadSingleSprite(IronWeightSpritePath);
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO epicRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicGachaPoolPath);
            if (relicDatabase == null || epicRelicPool == null)
                throw new InvalidOperationException("RelicDatabase 또는 Epic_Relic 가챠 풀을 찾지 못했습니다.");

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

            Dictionary<string, Sprite> basePlainSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipPlain_Base.png");
            Dictionary<string, Sprite> epicPlainSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipPlain_Epic.png");
            Dictionary<string, Sprite> legendaryPlainSheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipPlain_Legendary.png");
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

            // 끝부분 타격 이펙트: 그림은 동작·등급·속성별로 재생할 때 넘겨받습니다.
            string[] effectBundles = { "Base", "Epic", "Legendary" };
            Dictionary<string, Sprite>[] tipSheets = effectBundles.Select(n => LoadSpriteMap($"{VfxSpriteFolder}/WhipTip_{n}.png")).ToArray();
            GameObject tipHitPrefab = CreateTipHitPrefab(ExtractSequence(tipSheets[0], "WhipTip_Base_Swing_", HitFramesPerAction), spearHitRenderer);

            // 4. 콤보 동작 5개 구성
            ComboMeleeWeapon.Pose defaultPose = new ComboMeleeWeapon.Pose
            {
                angle = 0f,
                reach = 0f,
                flip = false,
                grip = GripPixels,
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
                    frames = ExtractSequence(basePlainSheet, $"WhipPlain_Base_{spec.name}_", AttackFramesPerAction),
                    epicFrames = ExtractSequence(epicPlainSheet, $"WhipPlain_Epic_{spec.name}_", AttackFramesPerAction),
                    legendaryFrames = ExtractSequence(legendaryPlainSheet, $"WhipPlain_Legendary_{spec.name}_", AttackFramesPerAction),
                    tipRelicFrames = ExtractSequence(baseAttackSheet, $"WhipAttack_Base_{spec.name}_", AttackFramesPerAction),
                    tipRelicEpicFrames = ExtractSequence(epicAttackSheet, $"WhipAttack_Epic_{spec.name}_", AttackFramesPerAction),
                    tipRelicLegendaryFrames = ExtractSequence(legendaryAttackSheet, $"WhipAttack_Legendary_{spec.name}_", AttackFramesPerAction),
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
                    hitEffectPrefab = hitPrefabs[a],
                    tipCenter = spec.tipCenter,
                    tipRadii = spec.tipRadii,
                    tipStart = TipStart,
                    tipDamageBonus = TipDamageBonus,
                    tipHitEffectPrefab = tipHitPrefab,
                    tipHitEffectRarityFrames = Enumerable.Range(0, TierSpecs.Length).Select(t => new ComboMeleeWeapon.BodyFrameSet
                    {
                        frames = ExtractSequence(tipSheets[GetBundleIndex(t)],
                            $"WhipTip_{effectBundles[GetBundleIndex(t)]}_{spec.name}_", HitFramesPerAction)
                    }).ToArray()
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

            // 기본 3타 옮겨 감기: 유물과 무관하게 최대 2명을 휘감습니다.
            ComboMeleeWeapon.Step hopStep = new ComboMeleeWeapon.Step
            {
                name = "Hop",
                poses = Enumerable.Repeat(defaultPose, HopTicks).ToArray(),
                effects = Array.Empty<ComboMeleeWeapon.EffectCue>(),
                hits = Array.Empty<ComboMeleeWeapon.HitCue>(),
                sounds = new[] { new ComboMeleeWeapon.SoundCue { tick = 1, set = 1 } },
                bodyFrames = Enumerable.Range(0, TierSpecs.Length).Select(t => new ComboMeleeWeapon.BodyFrameSet
                {
                    frames = ExtractSequence(bodySheets[t], $"WhipBody_{TierSpecs[t].suffix}_Hop_", HopTicks)
                }).ToArray(),
                rewindFrames = steps[HopStepIndex].rewindFrames
            };
            ComboMeleeWeapon.ChainHopSettings hopSettings = new ComboMeleeWeapon.ChainHopSettings
            {
                enabled = true,
                startTick = 2,
                maxTargets = HopMaxTargets,
                returnTick = 7,
                damageRatio = HopDamageRatio,
                firstRange = HopFirstRange,
                firstHalfAngle = 60f,
                hopRange = HopRange,
                maxReach = HopMaxReach,
                baseFrames = LoadHopFrames("Base"),
                epicFrames = LoadHopFrames("Epic"),
                legendaryFrames = LoadHopFrames("Legendary")
            };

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
                SetPrivateField(combo, "replacedStepIndex", HopStepIndex);
                SetPrivateField(combo, "replacementStep", hopStep);
                SetPrivateField(combo, "tipRelicDamageBonus", TipRelicDamageBonus);
                SetPrivateField(combo, "tipRelicDamagePerLevel", TipRelicDamagePerLevel);
                SetPrivateField(combo, "chainHop", hopSettings);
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
            data.range = ActionSpecs.Max(spec => spec.range) / PixelsPerUnit;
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
            RegisterItemLocalization(data);

            // 8. 쇠추 유물 생성/갱신과 등록
            CreateIronWeight(ironWeightSprite, relicDatabase, epicRelicPool);

            string summary = "PASS 채찍(Whip) 무기 에셋·프리팹·피격 이펙트 생성 및 갱신 완료\n" +
                $"Data={DataPath} (ID={data.ID})\n" +
                $"WeaponPrefab={WeaponPrefabPath}\n" +
                $"HitPrefabs={hitPrefabs.Length}개 (WhipHitVFX_Swing~LashBack), 끝부분={tipHitPrefab.name}\n" +
                $"RelicData={IronWeightDataPath}\n" +
                $"CooldownMultipliers=[{string.Join(", ", data.rarityCooldownMultipliers.Select(v => v.ToString("F4", CultureInfo.InvariantCulture)))}]\n";
            Debug.Log("[WhipWeaponSetup] " + summary, data);
        }

        private static int GetBundleIndex(int tier) =>
            TierSpecs[tier].rarity >= Rarity.Legendary ? 2 : TierSpecs[tier].rarity >= Rarity.Epic ? 1 : 0;

        private static ComboMeleeWeapon.ChainHopFrames LoadHopFrames(string bundle)
        {
            Dictionary<string, Sprite> sheet = LoadSpriteMap($"{VfxSpriteFolder}/WhipHop_{bundle}.png");
            ComboMeleeWeapon.BodyFrameSet[] Load(int variants, Func<int, string> part, int count) => Enumerable.Range(0, variants)
                .Select(i => new ComboMeleeWeapon.BodyFrameSet { frames = ExtractSequence(sheet, $"WhipHop_{bundle}_{part(i)}_", count) })
                .ToArray();
            return new ComboMeleeWeapon.ChainHopFrames
            {
                ringFront = Load(RingVariants, i => $"Ring{i}Front", RingFrames),
                ringBack = Load(RingVariants, i => $"Ring{i}Back", RingFrames),
                links = Load(LinkVariants, i => $"Link{i}", LinkFrames)
            };
        }

        private static GameObject CreateTipHitPrefab(Sprite[] defaultFrames, SpriteRenderer sourceRenderer)
        {
            return CreateOrUpdatePrefab(GetHitVfxPrefabPath("Tip"), root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = defaultFrames[0];
                sr.sharedMaterial = sourceRenderer.sharedMaterial;
                sr.color = Color.white;
                sr.sortingLayerID = sourceRenderer.sortingLayerID;
                sr.sortingOrder = sourceRenderer.sortingOrder;

                SerializedObject pooledSo = new SerializedObject(EnsureComponent<PooledVFXAnimationEvent>(root));
                pooledSo.FindProperty("poolTag").stringValue = "WhipHitVFX_Tip";
                pooledSo.FindProperty("animationStates").arraySize = 0;
                pooledSo.FindProperty("useUprightTravelDirection").boolValue = true;
                pooledSo.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                pooledSo.ApplyModifiedPropertiesWithoutUndo();

                MeleeHitFrameEffect frameEffect = EnsureComponent<MeleeHitFrameEffect>(root);
                SetPrivateField(frameEffect, "defaultFrames", defaultFrames);
                EditorUtility.SetDirty(frameEffect);
            });
        }

        private static void CreateIronWeight(Sprite sprite, RelicDatabaseSO relicDatabase, GachaPoolSO epicRelicPool)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(IronWeightDataPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                AssetDatabase.CreateAsset(relic, IronWeightDataPath);
            }

            relic.relicName = IronWeightRelicName;
            relic.koreanName = "쇠추";
            relic.englishName = "Iron Weight";
            relic.description_KR = IronWeightDescKr;
            relic.description_EN = IronWeightDescEn;
            relic.Image = sprite;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.preserveCustomInfluenceZones = false;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>();
            relic.unlockMilestoneID = string.Empty;
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            AssetDatabase.SaveAssetIfDirty(relic);

            KatanaWeaponSetup.RegisterRelicInDatabaseOnce(relicDatabase, relic);
            KatanaWeaponSetup.RegisterRelicInGachaPoolOnce(epicRelicPool, relic, IronWeightGachaWeight);
            KatanaWeaponSetup.RegisterRelicLocalization(relic);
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

        private static void RegisterItemLocalization(WeaponData data)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Items);
            if (collection == null || collection.StringTables == null || data == null) return;

            string nameKey = LocalizationKeys.ItemName(data.ID);
            string descKey = LocalizationKeys.ItemDescription(data.ID);
            bool anyChanged = false;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                bool tableChanged = false;
                tableChanged |= UpsertLocalizationEntry(table, nameKey, isKo ? data.itemName_KR : data.itemName_EN);
                tableChanged |= UpsertLocalizationEntry(table, descKey, isKo ? data.description_KR : data.description_EN);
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

        private static bool UpsertLocalizationEntry(StringTable table, string key, string value)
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

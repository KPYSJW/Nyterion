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
    [InitializeOnLoad]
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

        private const string OutputDir = "output/whip";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string SetupLogPath = OutputDir + "/setup.txt";
        private const string VerifyLogPath = OutputDir + "/verification.txt";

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
                                    $"[{spec.name}] 기본 이펙트 프레임 수 불일치 (Base={bCount}, Epic={eCount}, Legendary={lCount})", failures);
                                Check(cue.frames != null && cue.frames.All(s => s != null && s.name.StartsWith($"WhipPlain_Base_{spec.name}_", StringComparison.Ordinal)),
                                    $"[{spec.name}] 기본 Base 프레임이 WhipPlain이 아님", failures);
                                Check(cue.epicFrames != null && cue.epicFrames.All(s => s != null && s.name.StartsWith($"WhipPlain_Epic_{spec.name}_", StringComparison.Ordinal)),
                                    $"[{spec.name}] 기본 Epic 프레임이 WhipPlain이 아님", failures);
                                Check(cue.legendaryFrames != null && cue.legendaryFrames.All(s => s != null && s.name.StartsWith($"WhipPlain_Legendary_{spec.name}_", StringComparison.Ordinal)),
                                    $"[{spec.name}] 기본 Legendary 프레임이 WhipPlain이 아님", failures);

                                int tbCount = cue.tipRelicFrames != null ? cue.tipRelicFrames.Count(s => s != null) : 0;
                                int teCount = cue.tipRelicEpicFrames != null ? cue.tipRelicEpicFrames.Count(s => s != null) : 0;
                                int tlCount = cue.tipRelicLegendaryFrames != null ? cue.tipRelicLegendaryFrames.Count(s => s != null) : 0;
                                Check(tbCount == AttackFramesPerAction && teCount == AttackFramesPerAction && tlCount == AttackFramesPerAction,
                                    $"[{spec.name}] 쇠추 이펙트 프레임 수 불일치 (Base={tbCount}, Epic={teCount}, Legendary={tlCount})", failures);
                                Check(cue.tipRelicFrames != null && cue.tipRelicFrames.All(s => s != null && s.name.StartsWith($"WhipAttack_Base_{spec.name}_", StringComparison.Ordinal)),
                                    $"[{spec.name}] 쇠추 Base 프레임이 WhipAttack이 아님", failures);
                                Check(cue.tipRelicEpicFrames != null && cue.tipRelicEpicFrames.All(s => s != null && s.name.StartsWith($"WhipAttack_Epic_{spec.name}_", StringComparison.Ordinal)),
                                    $"[{spec.name}] 쇠추 Epic 프레임이 WhipAttack이 아님", failures);
                                Check(cue.tipRelicLegendaryFrames != null && cue.tipRelicLegendaryFrames.All(s => s != null && s.name.StartsWith($"WhipAttack_Legendary_{spec.name}_", StringComparison.Ordinal)),
                                    $"[{spec.name}] 쇠추 Legendary 프레임이 WhipAttack이 아님", failures);

                                baseEffectCount += bCount;
                                epicEffectCount += eCount;
                                legendaryEffectCount += lCount;

                                if (elementEffects != null)
                                {
                                    VerifyElementOverrides(elementEffects, spec.name, "Base", "WhipPlain", cue.frames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Epic", "WhipPlain", cue.epicFrames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Legendary", "WhipPlain", cue.legendaryFrames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Base", "WhipAttack", cue.tipRelicFrames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Epic", "WhipAttack", cue.tipRelicEpicFrames, failures);
                                    VerifyElementOverrides(elementEffects, spec.name, "Legendary", "WhipAttack", cue.tipRelicLegendaryFrames, failures);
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

            VerifySizes(data, combo, elementEffects, failures);
            VerifyTipHits(combo, elementEffects, failures);
            VerifyIronWeight(combo, elementEffects, failures);
            VerifyRuntimeCombat(data, failures, notes);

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

        /// <summary>끝부분 판정 값, 경계, 이펙트 그림을 검사합니다.</summary>
        private static void VerifyTipHits(ComboMeleeWeapon combo, MeleeElementEffectData elementEffects, List<string> failures)
        {
            GameObject tipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GetHitVfxPrefabPath("Tip"));
            Check(tipPrefab != null && tipPrefab.GetComponent<MeleeHitFrameEffect>() != null &&
                tipPrefab.TryGetComponent(out PooledVFXAnimationEvent pooled) && pooled.UseUprightTravelDirection,
                "[끝부분] WhipHitVFX_Tip 프리팹 구성 오류", failures);
            if (tipPrefab != null) CheckNoMissingReferences(tipPrefab, failures);

            ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
            if (steps == null || steps.Length != ActionSpecs.Length) return;
            for (int a = 0; a < ActionSpecs.Length; a++)
            {
                ActionSpec spec = ActionSpecs[a];
                ComboMeleeWeapon.HitCue hit = steps[a].hits[0];
                Check(hit.tipCenter == spec.tipCenter && hit.tipRadii == spec.tipRadii, $"[끝부분][{spec.name}] 판정 타원 불일치", failures);
                CheckSize($"[끝부분][{spec.name}] tipStart", hit.tipStart, TipStart, failures);
                CheckSize($"[끝부분][{spec.name}] tipDamageBonus", hit.tipDamageBonus, TipDamageBonus, failures);
                Check(hit.tipHitEffectPrefab == tipPrefab, $"[끝부분][{spec.name}] 이펙트 프리팹 불일치", failures);

                foreach ((float angle, float mirror, float size) in new[] { (0f, 1f, 1f), (90f, 1f, 1.16f), (180f, -1f, 1.5f) })
                {
                    bool At(float x, float y) => hit.IsTip(
                        Quaternion.Euler(0f, 0f, angle) * new Vector2(x, y * mirror) * (size / PixelsPerUnit), angle, mirror, size);
                    float front = spec.tipCenter.x;
                    Check(!At(front + spec.tipRadii.x * 0.74f, 0f) && At(front + spec.tipRadii.x * 0.76f, 0f),
                        $"[끝부분][{spec.name}] 앞쪽 경계 오류 (각도 {angle})", failures);
                    Check(!At(front, spec.tipRadii.y * 0.74f) && At(front, spec.tipRadii.y * 0.76f),
                        $"[끝부분][{spec.name}] 옆쪽 경계 오류 (각도 {angle})", failures);
                }

                for (int t = 0; t < TierSpecs.Length; t++)
                {
                    Sprite[] frames = hit.GetTipHitEffectFrames(TierSpecs[t].rarity);
                    CheckEffectFrames($"[끝부분][{spec.name}][{TierSpecs[t].suffix}]", frames, HitFramesPerAction, elementEffects, failures);
                }
            }
            Check(!new ComboMeleeWeapon.HitCue().IsTip(Vector2.right * 100f, 0f, 1f, 1f), "[끝부분] 값을 넣지 않은 무기에도 적용됨", failures);
        }

        private static void CheckEffectFrames(string label, Sprite[] frames, int count, MeleeElementEffectData elementEffects, List<string> failures)
        {
            bool valid = frames != null && frames.Length == count && frames.All(sprite => sprite != null);
            Check(valid, $"{label} 프레임 누락", failures);
            if (!valid) return;
            CheckPixelsPerUnit(label, frames, EffectPixelsPerUnit, failures);
            if (elementEffects == null) return;
            foreach (EquipmentTrait trait in AllElements)
            {
                Sprite[] replaced = elementEffects.GetFrames(trait, frames);
                Check(replaced != frames && replaced.Length == count && replaced.All(sprite => sprite != null), $"{label} {trait} 프레임 누락", failures);
                CheckPixelsPerUnit($"{label} {trait}", replaced, EffectPixelsPerUnit, failures);
            }
        }

        /// <summary>쇠추 유물의 데이터, 등록, 옮겨 감기 그림을 검사합니다.</summary>
        private static void VerifyIronWeight(ComboMeleeWeapon combo, MeleeElementEffectData elementEffects, List<string> failures)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(IronWeightDataPath);
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicGachaPoolPath);
            Check(relic != null, $"IronWeight.asset 누락: {IronWeightDataPath}", failures);
            if (relic != null)
            {
                CheckNoMissingReferences(relic, failures);
                Check(relic.relicName == IronWeightRelicName && relic.Image != null && relic.rarity == Rarity.Epic &&
                    relic.synergySetBonusData == null, "IronWeight.asset 값 오류", failures);
                Check(relic.description_KR == IronWeightDescKr && relic.description_EN == IronWeightDescEn,
                    "IronWeight.asset 설명 문구 불일치", failures);
                Check(relicDatabase != null && relicDatabase.allRelics.Count(r => r != null && r.relicName == IronWeightRelicName) == 1,
                    "RelicDatabase의 쇠추 등록 수가 1이 아님", failures);
                Check(pool != null && pool.items.Count(i => i != null && i.item == relic) == 1, "Epic_Relic 가챠 풀의 쇠추 등록 수가 1이 아님", failures);
            }

            WeaponData whipData = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (whipData != null)
            {
                Check(whipData.description_KR == WhipDescKr && whipData.description_EN == WhipDescEn,
                    "Whip.asset 설명 문구 불일치", failures);
            }

            if (combo == null) return;
            SerializedObject so = new SerializedObject(combo);
            Check(so.FindProperty("replacedStepIndex").intValue == HopStepIndex, "채찍의 replacedStepIndex 오류", failures);
            CheckSize("쇠추 1레벨 끝부분 추가 피해", so.FindProperty("tipRelicDamageBonus").floatValue, TipRelicDamageBonus, failures);
            CheckSize("쇠추 레벨당 끝부분 추가 피해", so.FindProperty("tipRelicDamagePerLevel").floatValue, TipRelicDamagePerLevel, failures);
            ComboMeleeWeapon.Step hop = GetPrivateField<ComboMeleeWeapon.Step>(combo, "replacementStep");
            Check(hop != null && hop.poses != null && hop.poses.Length == HopTicks && hop.bodyFrames != null && hop.bodyFrames.Length == TierSpecs.Length &&
                hop.bodyFrames.All(set => set.frames.Length == HopTicks && set.frames.All(sprite => sprite != null)), "옮겨 감기 본체 그림 오류", failures);
            ComboMeleeWeapon.ChainHopSettings settings = GetPrivateField<ComboMeleeWeapon.ChainHopSettings>(combo, "chainHop");
            Check(settings != null && settings.enabled, "옮겨 감기 설정 누락", failures);
            if (settings == null) return;
            Check(settings.maxTargets == HopMaxTargets, $"옮겨 감기 최대 인원={settings.maxTargets} (기대 {HopMaxTargets})", failures);
            CheckSize("옮겨 감기 firstRange", settings.firstRange, HopFirstRange, failures);
            CheckSize("옮겨 감기 hopRange", settings.hopRange, HopRange, failures);
            CheckSize("옮겨 감기 maxReach", settings.maxReach, HopMaxReach, failures);
            foreach (Rarity rarity in new[] { Rarity.Common, Rarity.Epic, Rarity.Legendary })
            {
                ComboMeleeWeapon.ChainHopFrames frames = settings.GetFrames(rarity);
                Check(frames.ringFront.Length == RingVariants && frames.ringBack.Length == RingVariants && frames.links.Length == LinkVariants,
                    $"[옮겨 감기][{rarity}] 그림 종류 수 오류", failures);
                foreach (ComboMeleeWeapon.BodyFrameSet set in frames.ringFront.Concat(frames.ringBack))
                    CheckEffectFrames($"[옮겨 감기][{rarity}] 고리", set.frames, RingFrames, elementEffects, failures);
                foreach (ComboMeleeWeapon.BodyFrameSet set in frames.links)
                    CheckEffectFrames($"[옮겨 감기][{rarity}] 줄", set.frames, LinkFrames, elementEffects, failures);
            }
        }

        /// <summary>더미 적으로 끝부분 추가 피해와 옮겨 감기를 실제로 진행해 봅니다.</summary>
        private static void VerifyRuntimeCombat(WeaponData data, List<string> failures, List<string> notes)
        {
            RelicData relicAsset = AssetDatabase.LoadAssetAtPath<RelicData>(IronWeightDataPath);
            if (data == null || relicAsset == null) return;

            using var sceneCleanup = new EditorSceneCleanupScope();
            List<Object> cleanupObjects = new List<Object>();
            RelicEffectController effectController = null;
            ComboMeleeWeapon whip = null;
            Vector3 center = new Vector3(1000f, 500f, 0f);

            GameObject NewObject(string name, Transform parent = null)
            {
                GameObject item = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
                if (parent != null) item.transform.SetParent(parent, false);
                else cleanupObjects.Add(item);
                return item;
            }

            try
            {
                GameObject root = NewObject("WhipValidationRoot");
                root.transform.position = center;
                PlayerCombat playerCombat = root.AddComponent<PlayerCombat>();
                SetPrivateField(playerCombat, "weaponPoint", NewObject("WeaponPoint", root.transform).transform);
                SetPrivateField(playerCombat, "meleeWeaponPoint", NewObject("MeleeWeaponPoint", root.transform).transform);
                KatanaWeaponSetup.InvokeMethod(playerCombat, "Awake");
                PlayerRelicManager relicManager = root.AddComponent<PlayerRelicManager>();
                KatanaWeaponSetup.InvokeMethod(relicManager, "Awake");
                PlayerManager playerManager = root.AddComponent<PlayerManager>();
                PlayerData baseData = ScriptableObject.CreateInstance<PlayerData>();
                baseData.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(baseData);
                baseData.maxHealth = 100f;
                baseData.maxMana = 100f;
                baseData.rangedDamage = 10f;
                baseData.rangedSpeed = 1f;
                baseData.moveSpeed = 5f;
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
                KatanaWeaponSetup.InvokeMethod(effectController, "Awake");
                KatanaWeaponSetup.InvokeMethod(effectController, "Start");

                KatanaWeaponSetup.DummyTarget[] enemies = new KatanaWeaponSetup.DummyTarget[6];
                for (int i = 0; i < enemies.Length; i++)
                {
                    GameObject enemyObject = NewObject("WhipDummyEnemy" + i);
                    enemyObject.tag = "Enemy";
                    enemyObject.AddComponent<CircleCollider2D>().radius = 0.25f;
                    enemies[i] = enemyObject.AddComponent<KatanaWeaponSetup.DummyTarget>();
                }

                void Place(params Vector2[] positions)
                {
                    for (int i = 0; i < enemies.Length; i++)
                    {
                        enemies[i].ResetStats();
                        enemies[i].gameObject.SetActive(i < positions.Length);
                        if (i < positions.Length) enemies[i].transform.position = center + (Vector3)positions[i];
                    }
                    Physics2D.SyncTransforms();
                }

                KatanaWeaponSetup.EquipWeaponSafe(playerCombat, data);
                whip = playerCombat.currentWeapon as ComboMeleeWeapon;
                Check(whip != null, "[Runtime] 채찍 장착 실패", failures);
                if (whip == null) return;
                SetPrivateField(whip, "swingSounds", Array.Empty<ComboMeleeWeapon.SoundSet>());

                // 지정한 번째 공격 하나만 진행하고 동작 이름과 걸린 틱 수를 돌려줍니다.
                (string name, int ticks, float damage) Strike(int index)
                {
                    SetPrivateField(whip, "nextStepIndex", index);
                    SetPrivateField(whip, "lastStepEndTime", Time.time);
                    whip.Attack(Vector2.right);
                    string stepName = GetPrivateField<ComboMeleeWeapon.Step>(whip, "currentStep")?.name ?? "null";
                    float startDamage = GetPrivateFloat(whip, "damageAtStart", 0f);
                    int ticks = 0;
                    while (GetPrivateField<object>(whip, "currentStep") != null && ticks < 60)
                    {
                        KatanaWeaponSetup.InvokeMethod(whip, "AdvanceStep", 1f / 30f);
                        ticks++;
                    }
                    return (stepName, ticks, startDamage);
                }

                void CheckDamage(string label, KatanaWeaponSetup.DummyTarget enemy, float expected) =>
                    Check(enemy.HitCount == 1 && Mathf.Abs(enemy.TotalDamage - expected) <= 0.01f,
                        $"[Runtime] {label}: {enemy.HitCount}타 {enemy.TotalDamage:F3} (기대 1타 {expected:F3})", failures);

                ComboMeleeWeapon.ChainHopSettings whipChainHop = GetPrivateField<ComboMeleeWeapon.ChainHopSettings>(whip, "chainHop");
                Vector2[] row = { new Vector2(1f, 0f), new Vector2(2f, 0.4f), new Vector2(3f, -0.4f), new Vector2(4f, 0.4f), new Vector2(5f, -0.4f), new Vector2(6f, 0f) };

                void DestroySpawnedHitEffects()
                {
                    foreach (PooledVFXAnimationEvent vfx in Object.FindObjectsOfType<PooledVFXAnimationEvent>())
                    {
                        if (vfx != null) Object.DestroyImmediate(vfx.gameObject);
                    }
                }

                string GetLastSpawnedHitEffectName()
                {
                    PooledVFXAnimationEvent[] effects = Object.FindObjectsOfType<PooledVFXAnimationEvent>();
                    return effects.Length > 0 ? effects[effects.Length - 1].name : string.Empty;
                }

                Sprite GetActiveStabFirstSprite()
                {
                    IList stabs = GetPrivateField<IList>(whip, "stabEffects");
                    if (stabs == null) return null;
                    for (int i = stabs.Count - 1; i >= 0; i--)
                    {
                        Sprite[] frames = GetPrivateField<Sprite[]>(stabs[i], "frames");
                        if (frames != null && frames.Length > 0 && frames[0] != null) return frames[0];
                    }
                    return null;
                }

                void VerifyTipAllSteps(string label, float expectedTipMultiplier, bool expectTipEffect, string expectedFramePrefix)
                {
                    for (int a = 0; a < ActionSpecs.Length; a++)
                    {
                        ActionSpec spec = ActionSpecs[a];
                        float far = spec.tipCenter.x + spec.tipRadii.x * 0.9f;
                        Place(new Vector2(0.9f, 0f), new Vector2(far / PixelsPerUnit, 0f));
                        bool savedEnabled = whipChainHop != null && whipChainHop.enabled;
                        if (a == HopStepIndex && whipChainHop != null) whipChainHop.enabled = false;
                        (string name, int _, float damage) strikeResult;
                        string spawnedTipVfxName = string.Empty;
                        Sprite observedEffectSprite = null;
                        try
                        {
                            DestroySpawnedHitEffects();
                            strikeResult = Strike(a);
                            observedEffectSprite = GetActiveStabFirstSprite();

                            // 끝부분 적 하나만 두고 타격 이펙트 종류를 정확히 확인합니다.
                            DestroySpawnedHitEffects();
                            Place(new Vector2(far / PixelsPerUnit, 0f));
                            Strike(a);
                            spawnedTipVfxName = GetLastSpawnedHitEffectName();
                            DestroySpawnedHitEffects();
                        }
                        finally
                        {
                            if (a == HopStepIndex && whipChainHop != null) whipChainHop.enabled = savedEnabled;
                        }
                        Check(strikeResult.name == spec.name, $"[Runtime] {label} {a + 1}타={strikeResult.name} (기대 {spec.name})", failures);
                        // 위에서 두 번째 Strike가 enemies[0]만 쳤으므로 첫 Strike 결과 검증을 위해 다시 2명 배치로 1회 확인
                        Place(new Vector2(0.9f, 0f), new Vector2(far / PixelsPerUnit, 0f));
                        if (a == HopStepIndex && whipChainHop != null) whipChainHop.enabled = false;
                        try
                        {
                            strikeResult = Strike(a);
                            DestroySpawnedHitEffects();
                        }
                        finally
                        {
                            if (a == HopStepIndex && whipChainHop != null) whipChainHop.enabled = savedEnabled;
                        }
                        CheckDamage($"{label} {spec.name} 가까운 적", enemies[0], strikeResult.damage * spec.damageRatio);
                        CheckDamage($"{label} {spec.name} 끝부분", enemies[1], strikeResult.damage * spec.damageRatio * expectedTipMultiplier);

                        string expectedSpriteName = $"{expectedFramePrefix}_Base_{spec.name}_0";
                        Check(observedEffectSprite != null && observedEffectSprite.name == expectedSpriteName,
                            $"[Runtime] {label} {spec.name} 궤적 첫 프레임={observedEffectSprite?.name ?? "null"} (기대 {expectedSpriteName})", failures);
                        string expectedVfxPrefix = expectTipEffect ? "WhipHitVFX_Tip" : $"WhipHitVFX_{spec.name}";
                        Check(spawnedTipVfxName.StartsWith(expectedVfxPrefix, StringComparison.Ordinal),
                            $"[Runtime] {label} {spec.name} 끝부분 피격 이펙트={spawnedTipVfxName} (기대 {expectedVfxPrefix})", failures);
                    }
                    notes.Add($"{label} 끝부분 배율: x{expectedTipMultiplier:F2} ({expectedFramePrefix}, {(expectTipEffect ? "TipVFX" : "DefaultVFX")})");
                }

                void VerifyChainHopReach(string label)
                {
                    // 손에서 88px(2.75) 안의 첫 적(2.0, 0)과 첫 적에서 64px(2.0) 안이지만 손에서 88px 밖인 적(3.3, 0)
                    Place(new Vector2(2.0f, 0f), new Vector2(3.3f, 0f));
                    Strike(HopStepIndex);
                    Check(enemies[0].HitCount == 1 && enemies[1].HitCount == 0,
                        $"[Runtime] {label} 손에서 88px 밖인 옮겨 갈 적이 맞음 (e0={enemies[0].HitCount}, e1={enemies[1].HitCount})", failures);

                    // 더 가까운 후보(3.3, 0)가 손 88px 밖이면 건너뛰고 사거리 안의 다음 후보(1.0, 0.5)를 고릅니다.
                    Place(new Vector2(2.2f, 0f), new Vector2(3.2f, 0f), new Vector2(1.0f, 0.5f));
                    Strike(HopStepIndex);
                    Check(enemies[0].HitCount == 1 && enemies[1].HitCount == 0 && enemies[2].HitCount == 1,
                        $"[Runtime] {label} 88px 밖 후보 건너뛰기 실패 (e0={enemies[0].HitCount}, e1={enemies[1].HitCount}, e2={enemies[2].HitCount})", failures);

                    // 첫 적이 손에서 88px 밖이면 찌르기가 나갑니다.
                    Place(new Vector2(3.1f, 0f));
                    Check(Strike(HopStepIndex).name == "Thrust",
                        $"[Runtime] {label} 88px 밖의 첫 적에 찌르기가 나오지 않음", failures);
                }

                void VerifyChainHop(string label)
                {
                    Place(row);
                    (string name, int fullTicks, float damage) = Strike(HopStepIndex);
                    Check(name == "Hop", $"[Runtime] {label} 3타={name} (기대 Hop)", failures);
                    for (int i = 0; i < HopMaxTargets; i++) CheckDamage($"{label} {i + 1}번째 적", enemies[i], damage * HopDamageRatio);
                    for (int i = HopMaxTargets; i < enemies.Length; i++)
                        Check(enemies[i].HitCount == 0, $"[Runtime] {label} 옮겨 감기가 최대 {HopMaxTargets}명을 넘김 ({i + 1}번째 적 {enemies[i].HitCount}타)", failures);

                    Place(row[0]);
                    (string _, int singleTicks, float singleDamage) = Strike(HopStepIndex);
                    CheckDamage($"{label} 한 명", enemies[0], singleDamage * HopDamageRatio);
                    Check(fullTicks - singleTicks == 1, $"[Runtime] {label} 한 명일 때 줄어든 틱={fullTicks - singleTicks} (기대 1)", failures);
                    notes.Add($"{label} 옮겨 감기: {HopMaxTargets}명 {fullTicks}틱, 1명 {singleTicks}틱, 한 명당 {damage * HopDamageRatio:F2}");

                    // 다음 적이 너무 멀면 옮겨 가지 않습니다.
                    Place(row[0], new Vector2(4.5f, 0f));
                    Strike(HopStepIndex);
                    Check(enemies[0].HitCount == 1 && enemies[1].HitCount == 0, $"[Runtime] {label} 범위 밖의 적에게 옮겨 감", failures);

                    VerifyChainHopReach(label);

                    // 근처에 적이 없거나 등 뒤에만 있으면 원래 찌르기를 냅니다.
                    Place();
                    Check(Strike(HopStepIndex).name == "Thrust", $"[Runtime] {label} 적이 없을 때 찌르기가 나오지 않음", failures);
                    Place(new Vector2(-1.5f, 0f));
                    Check(Strike(HopStepIndex).name == "Thrust" && enemies[0].HitCount == 0, $"[Runtime] {label} 등 뒤의 적을 휘감음", failures);
                    Place(row[0]);
                    Check(Strike(0).name == "Swing" && Strike(1).name == "Return" && Strike(3).name == "Lash", $"[Runtime] {label} 다른 동작까지 바꿈", failures);

                    // 프레임이 끊겨 여러 틱이 한꺼번에 처리돼도 같은 적을 한 번씩만 때립니다.
                    Place(row);
                    SetPrivateField(whip, "nextStepIndex", HopStepIndex);
                    whip.Attack(Vector2.right);
                    KatanaWeaponSetup.InvokeMethod(whip, "AdvanceStep", 0.3f);
                    KatanaWeaponSetup.AdvanceStepUntilEnded(whip);
                    Check(enemies.Take(HopMaxTargets).All(e => e.HitCount == 1) && enemies.Skip(HopMaxTargets).All(e => e.HitCount == 0),
                        $"[Runtime] {label} 프레임이 끊길 때 타격 횟수 오류", failures);
                }

                // 1) 유물 없음: 끝부분 1.0배(추가 피해·전용 이펙트 없음, WhipPlain), 기본 3타 옮겨 감기 최대 2명·130%
                float baseTipMultiplier = 1f + TipDamageBonus;
                VerifyTipAllSteps("유물 없음", baseTipMultiplier, expectTipEffect: false, expectedFramePrefix: "WhipPlain");
                VerifyChainHop("유물 없음");

                // 다다미 묶음을 장착해도 채찍 3타 옮겨 감기는 변하지 않습니다.
                RelicData tatamiAsset = AssetDatabase.LoadAssetAtPath<RelicData>(KatanaWeaponSetup.TatamiRollDataPath);
                Check(tatamiAsset != null, $"[Runtime] TatamiRoll.asset 누락: {KatanaWeaponSetup.TatamiRollDataPath}", failures);
                if (tatamiAsset != null)
                {
                    RelicData tatami = Object.Instantiate(tatamiAsset);
                    tatami.hideFlags = HideFlags.HideAndDontSave;
                    tatami.level = 2;
                    cleanupObjects.Add(tatami);
                    relicManager.AddRelic(tatami);
                    try
                    {
                        VerifyChainHop("다다미 묶음 Lv2");
                    }
                    finally
                    {
                        relicManager.RemoveRelic(0);
                    }
                }

                // 2) 쇠추 1레벨(끝부분 2.0배)과 2레벨(끝부분 2.1배), WhipAttack + TipVFX, 옮겨 감기는 그대로 2명·130%
                RelicData relic = Object.Instantiate(relicAsset);
                relic.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(relic);
                for (int level = 1; level <= 2; level++)
                {
                    relic.level = level;
                    relicManager.AddRelic(relic);
                    float expectedTipMultiplier = 1f + TipDamageBonus + TipRelicDamageBonus + TipRelicDamagePerLevel * (level - 1);
                    VerifyTipAllSteps($"쇠추 Lv{level}", expectedTipMultiplier, expectTipEffect: true, expectedFramePrefix: "WhipAttack");
                    VerifyChainHop($"쇠추 Lv{level}");
                    if (level == 1) relicManager.RemoveRelic(0);
                }

                Sprite RunAfterimageVisualCheck()
                {
                    Sprite observed = null;
                    for (int f = 0; f < 90; f++)
                    {
                        whip.StepAfterimages(1f / 60f);
                        if (observed != null) continue;
                        IList visuals = GetPrivateField<IList>(whip, "afterimageVisuals");
                        if (visuals == null) continue;
                        for (int i = 0; i < visuals.Count; i++)
                        {
                            Sprite[] frames = GetPrivateField<Sprite[]>(visuals[i], "frames");
                            if (frames != null && frames.Length > 0 && frames[0] != null)
                            {
                                observed = frames[0];
                                break;
                            }
                        }
                    }
                    return observed;
                }

                // 3) 잔상 6세트 (쇠추 Lv2 상태): 휘감기 잔상은 2명·50%·88px 제한, 1타 끝부분 잔상은 2.1배·50%·WhipAttack·TipVFX
                RelicSetBonusData afterimageSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AfterimageSetPath);
                AfterimageSetBonusEffect tier6 = afterimageSet != null && afterimageSet.bonusModules != null && afterimageSet.bonusModules.Count >= 3
                    ? afterimageSet.bonusModules[2].effects?.OfType<AfterimageSetBonusEffect>().FirstOrDefault()
                    : null;
                Check(tier6 != null, "[Runtime] 잔상 6세트 효과 로드 실패", failures);
                if (tier6 != null)
                {
                    tier6.ApplyEffect(playerManager, 1);
                    try
                    {
                        Place(row);
                        Strike(HopStepIndex);
                        whip.ClearAfterimages();
                        Place(row);
                        float damage = Strike(HopStepIndex).damage;
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        for (int f = 0; f < 90; f++) whip.StepAfterimages(1f / 60f);
                        for (int i = 0; i < HopMaxTargets; i++)
                            CheckDamage($"쇠추 Lv2 옮겨 감기 잔상 {i + 1}번째 적", enemies[i], damage * HopDamageRatio * 0.5f);
                        for (int i = HopMaxTargets; i < enemies.Length; i++)
                            Check(enemies[i].HitCount == 0, $"[Runtime] 쇠추 Lv2 옮겨 감기 잔상이 최대 {HopMaxTargets}명을 넘김", failures);

                        // 잔상 휘감기 사거리 제한(88px): (2.0, 0) 맞고 (3.3, 0) 안 맞음
                        Place(new Vector2(2.0f, 0f), new Vector2(3.3f, 0f));
                        Strike(HopStepIndex);
                        whip.ClearAfterimages();
                        Place(new Vector2(2.0f, 0f), new Vector2(3.3f, 0f));
                        Strike(HopStepIndex);
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        for (int f = 0; f < 90; f++) whip.StepAfterimages(1f / 60f);
                        Check(enemies[0].HitCount == 1 && enemies[1].HitCount == 0,
                            $"[Runtime] 쇠추 Lv2 옮겨 감기 잔상 88px 제한 실패 (e0={enemies[0].HitCount}, e1={enemies[1].HitCount})", failures);

                        // 잔상 휘감기 88px 밖 후보 건너뛰기
                        Place(new Vector2(2.2f, 0f), new Vector2(3.2f, 0f), new Vector2(1.0f, 0.5f));
                        Strike(HopStepIndex);
                        whip.ClearAfterimages();
                        Place(new Vector2(2.2f, 0f), new Vector2(3.2f, 0f), new Vector2(1.0f, 0.5f));
                        Strike(HopStepIndex);
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        for (int f = 0; f < 90; f++) whip.StepAfterimages(1f / 60f);
                        Check(enemies[0].HitCount == 1 && enemies[1].HitCount == 0 && enemies[2].HitCount == 1,
                            $"[Runtime] 쇠추 Lv2 옮겨 감기 잔상 건너뛰기 실패 (e0={enemies[0].HitCount}, e1={enemies[1].HitCount}, e2={enemies[2].HitCount})", failures);

                        ActionSpec swingSpec = ActionSpecs[0];
                        float swingFar = swingSpec.tipCenter.x + swingSpec.tipRadii.x * 0.9f;
                        Place(new Vector2(0.9f, 0f), new Vector2(swingFar / PixelsPerUnit, 0f));
                        Strike(0);
                        whip.ClearAfterimages();
                        Place(new Vector2(0.9f, 0f), new Vector2(swingFar / PixelsPerUnit, 0f));
                        float swingDamage = Strike(0).damage;
                        DestroySpawnedHitEffects();
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        Sprite afterimageSpriteWithRelic = RunAfterimageVisualCheck();
                        string[] afterimageVfxNamesWithRelic = Object.FindObjectsOfType<PooledVFXAnimationEvent>()
                            .Where(v => v != null)
                            .Select(v => v.name)
                            .ToArray();
                        DestroySpawnedHitEffects();
                        float lv2TipMultiplier = 1f + TipDamageBonus + TipRelicDamageBonus + TipRelicDamagePerLevel;
                        CheckDamage("쇠추 Lv2 Swing 잔상 가까운 적", enemies[0], swingDamage * swingSpec.damageRatio * 0.5f);
                        CheckDamage("쇠추 Lv2 Swing 잔상 끝부분", enemies[1], swingDamage * swingSpec.damageRatio * lv2TipMultiplier * 0.5f);
                        Check(afterimageSpriteWithRelic != null && afterimageSpriteWithRelic.name == "WhipAttack_Base_Swing_0",
                            $"[Runtime] 쇠추 Lv2 Swing 잔상 궤적={afterimageSpriteWithRelic?.name ?? "null"} (기대 WhipAttack_Base_Swing_0)", failures);
                        Check(afterimageVfxNamesWithRelic.Any(n => n.StartsWith("WhipHitVFX_Tip", StringComparison.Ordinal)) &&
                            afterimageVfxNamesWithRelic.Any(n => n.StartsWith("WhipHitVFX_Swing", StringComparison.Ordinal)),
                            $"[Runtime] 쇠추 Lv2 Swing 잔상 피격 이펙트=[{string.Join(", ", afterimageVfxNamesWithRelic)}] (기대 WhipHitVFX_Swing + WhipHitVFX_Tip)", failures);
                    }
                    finally
                    {
                        tier6.RemoveEffect(playerManager, 1);
                    }
                }

                // 4) 유물을 빼면 끝부분 배율은 1.0배(WhipPlain, 기본 이펙트)로 돌아오고, 옮겨 감기와 잔상은 그대로 최대 2명·88px 제한입니다.
                relicManager.RemoveRelic(0);
                VerifyTipAllSteps("쇠추 해제", baseTipMultiplier, expectTipEffect: false, expectedFramePrefix: "WhipPlain");

                if (tier6 != null)
                {
                    tier6.ApplyEffect(playerManager, 1);
                    try
                    {
                        Place(row);
                        Strike(HopStepIndex);
                        whip.ClearAfterimages();
                        Place(row);
                        float baseAfterimageDamage = Strike(HopStepIndex).damage;
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        for (int f = 0; f < 90; f++) whip.StepAfterimages(1f / 60f);
                        for (int i = 0; i < HopMaxTargets; i++)
                            CheckDamage($"기본 옮겨 감기 잔상 {i + 1}번째 적", enemies[i], baseAfterimageDamage * HopDamageRatio * 0.5f);
                        for (int i = HopMaxTargets; i < enemies.Length; i++)
                            Check(enemies[i].HitCount == 0, $"[Runtime] 기본 옮겨 감기 잔상이 최대 {HopMaxTargets}명을 넘김", failures);

                        // 쇠추 없음 잔상: 끝부분 1.0배, WhipPlain, 기본 피격 이펙트
                        ActionSpec swingSpec = ActionSpecs[0];
                        float swingFar = swingSpec.tipCenter.x + swingSpec.tipRadii.x * 0.9f;
                        Place(new Vector2(swingFar / PixelsPerUnit, 0f));
                        Strike(0);
                        whip.ClearAfterimages();
                        Place(new Vector2(swingFar / PixelsPerUnit, 0f));
                        float plainSwingDamage = Strike(0).damage;
                        DestroySpawnedHitEffects();
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        Sprite afterimageSpritePlain = RunAfterimageVisualCheck();
                        string afterimageVfxPlain = GetLastSpawnedHitEffectName();
                        DestroySpawnedHitEffects();
                        CheckDamage("기본 Swing 잔상 끝부분", enemies[0], plainSwingDamage * swingSpec.damageRatio * 0.5f);
                        Check(afterimageSpritePlain != null && afterimageSpritePlain.name == "WhipPlain_Base_Swing_0",
                            $"[Runtime] 기본 Swing 잔상 궤적={afterimageSpritePlain?.name ?? "null"} (기대 WhipPlain_Base_Swing_0)", failures);
                        Check(afterimageVfxPlain.StartsWith("WhipHitVFX_Swing", StringComparison.Ordinal),
                            $"[Runtime] 기본 Swing 잔상 끝부분 이펙트={afterimageVfxPlain} (기대 WhipHitVFX_Swing)", failures);

                        // 쇠추 없음 잔상 휘감기 88px 제한
                        Place(new Vector2(2.0f, 0f), new Vector2(3.3f, 0f));
                        Strike(HopStepIndex);
                        whip.ClearAfterimages();
                        Place(new Vector2(2.0f, 0f), new Vector2(3.3f, 0f));
                        Strike(HopStepIndex);
                        foreach (KatanaWeaponSetup.DummyTarget enemy in enemies) enemy.ResetStats();
                        for (int f = 0; f < 90; f++) whip.StepAfterimages(1f / 60f);
                        Check(enemies[0].HitCount == 1 && enemies[1].HitCount == 0,
                            $"[Runtime] 기본 옮겨 감기 잔상 88px 제한 실패 (e0={enemies[0].HitCount}, e1={enemies[1].HitCount})", failures);
                    }
                    finally
                    {
                        tier6.RemoveEffect(playerManager, 1);
                    }
                }
            }
            finally
            {
                if (whip != null)
                {
                    KatanaWeaponSetup.InvokeMethodIfExists(whip, "OnDisable");
                    KatanaWeaponSetup.InvokeMethodIfExists(whip, "OnDestroy");
                }
                if (effectController != null) KatanaWeaponSetup.InvokeMethod(effectController, "OnDestroy");
                for (int i = cleanupObjects.Count - 1; i >= 0; i--)
                    if (cleanupObjects[i] != null) Object.DestroyImmediate(cleanupObjects[i]);
            }
        }

        /// <summary>그림 배율과 피해 판정 거리가 서로 맞는지 검사합니다.</summary>
        private static void VerifySizes(WeaponData data, ComboMeleeWeapon combo, MeleeElementEffectData elementEffects, List<string> failures)
        {
            if (data != null)
            {
                CheckSize("data.range", data.range, ActionSpecs.Max(spec => spec.range) / PixelsPerUnit, failures);
                foreach (WeaponTierVisual visual in data.tierVisuals)
                {
                    CheckPixelsPerUnit($"{visual.rarity} 무기", new[] { visual.weaponSprite }, BodyPixelsPerUnit, failures);
                }
            }

            CheckPixelsPerUnit("피격 이펙트", LoadSpriteMap($"{VfxSpriteFolder}/WhipHit.png").Values, EffectPixelsPerUnit, failures);

            if (combo == null) return;
            CheckSize("idlePose.grip", new SerializedObject(combo).FindProperty("idlePose.grip").floatValue, GripPixels, failures);
            ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
            if (steps == null || steps.Length != ActionSpecs.Length) return;

            for (int a = 0; a < ActionSpecs.Length; a++)
            {
                ActionSpec spec = ActionSpecs[a];
                ComboMeleeWeapon.Step step = steps[a];
                foreach (ComboMeleeWeapon.Pose pose in step.poses) CheckSize($"[{spec.name}] grip", pose.grip, GripPixels, failures);
                foreach (ComboMeleeWeapon.HitCue hit in step.hits)
                {
                    CheckSize($"[{spec.name}] range", hit.range, spec.range, failures);
                    CheckSize($"[{spec.name}] forwardOffset", hit.forwardOffset, spec.forwardOffset, failures);
                    CheckSize($"[{spec.name}] lineWidth", hit.lineWidth, spec.lineWidth, failures);
                }
                foreach (ComboMeleeWeapon.BodyFrameSet set in step.bodyFrames.Concat(step.rewindFrames))
                {
                    CheckPixelsPerUnit($"[{spec.name}] 본체", set.frames, BodyPixelsPerUnit, failures);
                }
                foreach (ComboMeleeWeapon.EffectCue cue in step.effects)
                {
                    foreach (Sprite[] frames in new[]
                    {
                        cue.frames, cue.epicFrames, cue.legendaryFrames,
                        cue.tipRelicFrames, cue.tipRelicEpicFrames, cue.tipRelicLegendaryFrames
                    })
                    {
                        CheckPixelsPerUnit($"[{spec.name}] 공격 이펙트", frames, EffectPixelsPerUnit, failures);
                        if (elementEffects == null) continue;
                        foreach (EquipmentTrait trait in AllElements)
                        {
                            CheckPixelsPerUnit($"[{spec.name}] {trait} 이펙트", elementEffects.GetFrames(trait, frames), EffectPixelsPerUnit, failures);
                        }
                    }
                }
            }
        }

        private static void CheckSize(string label, float actual, float expected, List<string> failures) =>
            Check(Mathf.Abs(actual - expected) <= SizeTolerance, $"[크기] {label}={actual} (기대 {expected})", failures);

        private static void CheckPixelsPerUnit(string label, IEnumerable<Sprite> sprites, float expected, List<string> failures)
        {
            foreach (Sprite sprite in sprites)
            {
                if (sprite != null) CheckSize($"{label} {sprite.name} PPU", sprite.pixelsPerUnit, expected, failures);
            }
        }

        private static void VerifyElementOverrides(
            MeleeElementEffectData elementEffects,
            string actionName,
            string bundleName,
            string expectedPrefix,
            Sprite[] originalFrames,
            List<string> failures)
        {
            if (originalFrames == null || originalFrames.Length == 0 || originalFrames[0] == null) return;
            foreach (EquipmentTrait trait in AllElements)
            {
                Sprite[] replaced = elementEffects.GetFrames(trait, originalFrames);
                string expectedNamePrefix = $"{expectedPrefix}_{bundleName}_{trait}_{actionName}_";
                bool ok = replaced != null && replaced.Length > 0 && replaced[0] != null &&
                    replaced[0] != originalFrames[0] &&
                    replaced[0].name.StartsWith(expectedNamePrefix, StringComparison.Ordinal);
                Check(ok, $"[속성 이펙트] {trait} / {bundleName} / {actionName}: 대체 첫 프레임={replaced?[0]?.name ?? "null"} (기대 {expectedNamePrefix}*)", failures);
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

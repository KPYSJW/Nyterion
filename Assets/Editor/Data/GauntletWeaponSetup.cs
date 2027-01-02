using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class GauntletWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Gauntlet.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Gauntlet.prefab";
        public const string HitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/GauntletHitVFX.prefab";
        public const string ElementEffectsPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ElementEffects/GauntletElementEffects.asset";

        private const string SpearDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Spear.asset";
        private const string KatanaPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Katana.prefab";
        private const string KatanaHitVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/KatanaHitVFX.prefab";
        private const string BattleStaffPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/BattleStaff.prefab";
        private const string TwinDaggerPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/TwinDagger.prefab";
        private const string HammerPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Hammer.prefab";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string AfterimageSetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/AfterimageSet.asset";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Gauntlet";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Gauntlet";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Gauntlet";
        private const string ExistingMeleePrefabFolder = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated";


        private const string GauntletUniqueId = "11b80828-4b8e-481f-a1f0-a9233d92bc58";
        private const string GauntletNameKr = "건틀릿";
        private const string GauntletNameEn = "Gauntlet";
        private const string GauntletDescKr = "연달아 난타한 뒤 주먹을 날려 적을 꿰뚫습니다.";
        private const string GauntletDescEn = "After a flurry of punches, the fist launches forward and pierces enemies.";

        private const float PixelsPerUnit = 32f;
        // 주먹·허상 그림은 도트를 그대로 두고 화면 크기만 약 70%로 줄여 씁니다.
        private const float FistPixelsPerUnit = 45f;
        private const float DefaultGrip = 20f;
        private const int ExpectedBodySpritesPerTier = 8;
        private const int ExpectedAttackSpritesDefault = 41;
        private const int ExpectedAttackSpritesLegendary = 42;
        private const int ExpectedGhostSprites = 5;
        private const int DefaultHitJabFrameCount = 10;
        private const string ObliterationDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Obliteration.asset";
        private const float OneTwoFirstRatio = 0.7f;
        private const float OneTwoSecondRatio = 1.2f;
        private const float ChargedDamageRatio = 2.5f;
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

        private static readonly float[] TargetHitsPerSec = { 5.29f, 5.61f, 5.93f, 6.25f, 6.57f };
        private static readonly float[] RaritySizeMultipliers = { 1f, 1.04f, 1.08f, 1.12f, 1.16f };
        private static readonly float[] BarrageRaritySideScale = { 0.6f, 0.75f, 0.9f, 1f, 1f };

        private static readonly string[] ExistingMeleeWeaponNames =
        {
            "BattleStaff",
            "GreatSword",
            "Hammer",
            "Hatchet",
            "Katana",
            "Spear",
            "TwinDagger",
            "Whip"
        };

        private readonly struct MotionTick
        {
            public readonly float angle;
            public readonly float reach;
            public readonly float side;
            public readonly bool flip;
            public readonly bool glow;

            public MotionTick(float angle, float reach, float side, bool flip, bool glow)
            {
                this.angle = angle;
                this.reach = reach;
                this.side = side;
                this.flip = flip;
                this.glow = glow;
            }
        }

        // Jab (8틱): angle, reach, side, flip, glow
        private static readonly MotionTick[] JabMotion =
        {
            new MotionTick(0f, 9f, -3.2f, false, false),
            new MotionTick(0f, 2.2f, -1.4f, false, false),
            new MotionTick(0f, -1.8f, -0.4f, false, false),
            new MotionTick(0f, -3.2f, 0f, false, true),
            new MotionTick(0f, 8f, 1.2f, false, true),
            new MotionTick(0f, 41.6f, 4.8f, false, true),
            new MotionTick(0f, 44.8f, 4.8f, false, true),
            new MotionTick(0f, 26.4f, 0f, false, true),
        };

        // Cross (7틱): angle, reach, side, flip, glow
        private static readonly MotionTick[] CrossMotion =
        {
            new MotionTick(0f, 8f, -4.8f, false, true),
            new MotionTick(0f, 17.2f, -4.8f, false, true),
            new MotionTick(0f, 44.8f, -4.8f, false, true),
            new MotionTick(0f, 45.6f, -4.8f, false, true),
            new MotionTick(0f, 46.4f, -4.8f, false, true),
            new MotionTick(0f, 38.9f, -3.6f, false, false),
            new MotionTick(0f, 25.1f, -1.2f, false, false),
        };

        // Barrage (21틱): angle, reach, side, flip, glow
        private static readonly MotionTick[] BarrageMotion =
        {
            new MotionTick(0f, 17.6f, 0f, false, false),
            new MotionTick(0f, 17.6f, 0f, false, true),
            new MotionTick(0f, 28.8f, 0f, false, true),
            new MotionTick(0f, 36.8f, 9.6f, false, true),
            new MotionTick(0f, 25.6f, 9.6f, false, true),
            new MotionTick(0f, 17.6f, 9.6f, false, true),
            new MotionTick(0f, 28.8f, 9.6f, false, true),
            new MotionTick(0f, 36.8f, -8f, false, true),
            new MotionTick(0f, 25.6f, -8f, false, true),
            new MotionTick(0f, 17.6f, 0f, false, true),
            new MotionTick(0f, 28.8f, 0f, false, true),
            new MotionTick(0f, 36.8f, 9.6f, false, true),
            new MotionTick(0f, 25.6f, 9.6f, false, true),
            new MotionTick(0f, 17.6f, 9.6f, false, true),
            new MotionTick(0f, 28.8f, 9.6f, false, true),
            new MotionTick(0f, 36.8f, -8f, false, true),
            new MotionTick(0f, 25.6f, -8f, false, true),
            new MotionTick(0f, 17.6f, 0f, false, true),
            new MotionTick(0f, 28.8f, 0f, false, true),
            new MotionTick(0f, 17.6f, 0f, false, false),
            new MotionTick(1.3f, 5.7f, 1.4f, false, false),
        };

        // Launch (32틱): angle, reach, side, flip, glow
        private static readonly MotionTick[] LaunchMotion =
        {
            new MotionTick(2.1f, -2.8f, 2.4f, false, false),
            new MotionTick(2.7f, -7.9f, 3f, false, false),
            new MotionTick(2.9f, -10.2f, 3.2f, false, true),
            new MotionTick(2.9f, -9.7f, 3.2f, false, true),
            new MotionTick(2.9f, -11.6f, 3.2f, false, true),
            new MotionTick(2.9f, -11.1f, 3.2f, false, true),
            new MotionTick(2.9f, -13f, 3.2f, false, true),
            new MotionTick(2.9f, -12.5f, 3.2f, false, true),
            new MotionTick(2.9f, -14.4f, 3.2f, false, true),
            new MotionTick(2.9f, -13.8f, 3.2f, false, true),
            new MotionTick(0f, 19.2f, 0f, false, true),
            new MotionTick(0f, 64f, 0f, true, true),
            new MotionTick(0f, 105.6f, 0f, false, true),
            new MotionTick(0f, 106.6f, 0f, true, true),
            new MotionTick(0f, 107.4f, 0f, false, true),
            new MotionTick(0f, 108f, 0f, true, true),
            new MotionTick(0f, 108.4f, 0f, false, true),
            new MotionTick(0f, 108.7f, 0f, false, true),
            new MotionTick(0f, 108.8f, 0f, false, true),
            new MotionTick(0.6f, 105.2f, 1.9f, false, true),
            new MotionTick(2.2f, 96.4f, 6.6f, false, false),
            new MotionTick(4.3f, 84.8f, 12.8f, false, false),
            new MotionTick(6.4f, 73.2f, 19f, false, false),
            new MotionTick(8f, 64.4f, 23.7f, false, false),
            new MotionTick(8.6f, 60.8f, 25.6f, false, false),
            new MotionTick(6.3f, 47f, 18f, false, false),
            new MotionTick(4.4f, 35.4f, 11.5f, false, false),
            new MotionTick(2.8f, 25.9f, 6.2f, false, false),
            new MotionTick(1.6f, 18.5f, 2.1f, false, false),
            new MotionTick(0.7f, 13.2f, -0.8f, false, false),
            new MotionTick(0.2f, 10f, -2.6f, false, false),
            new MotionTick(0f, 9f, -3.2f, false, false),
        };

        // 대시 원투 (16틱): 짧은 잽 뒤에 반대 손 자리에서 깊은 스트레이트
        private static readonly MotionTick[] OneTwoMotion =
        {
            new MotionTick(0f, -6.4f, 8f, false, true),
            new MotionTick(0f, 28.8f, 6.4f, false, true),
            new MotionTick(0f, 35.2f, 6.4f, false, true),
            new MotionTick(0f, 35.2f, 6.4f, false, true),
            new MotionTick(4f, 8f, -4f, false, true),
            new MotionTick(5.7f, -9.6f, -9.6f, false, true),
            new MotionTick(5.7f, -16f, -9.6f, false, true),
            new MotionTick(0f, 38.4f, -4.8f, false, true),
            new MotionTick(0f, 51.2f, -3.2f, false, true),
            new MotionTick(0f, 52f, -3.2f, false, true),
            new MotionTick(0f, 52.4f, -3.2f, false, true),
            new MotionTick(0f, 52.6f, -3.2f, false, true),
            new MotionTick(0f, 52.8f, -3.2f, false, true),
            new MotionTick(0f, 46f, -3.2f, false, true),
            new MotionTick(0f, 33f, -3.2f, false, false),
            new MotionTick(0f, 20f, -3.2f, false, false),
        };

        // 차징 레이저 발사 (24틱): 무기 본체는 조금만 나갔다가 돌아옵니다.
        private static readonly MotionTick[] ChargedMotion =
        {
            new MotionTick(0f, 12.8f, -1.6f, false, true),
            new MotionTick(0f, 24f, 0f, false, true),
            new MotionTick(0f, 27.2f, 0f, false, true),
            new MotionTick(0f, 26.75f, 0f, false, true),
            new MotionTick(0f, 26.5f, 0f, false, true),
            new MotionTick(0f, 26.25f, 0f, false, true),
            new MotionTick(0f, 26f, 0f, false, true),
            new MotionTick(0f, 25.75f, 0f, false, true),
            new MotionTick(0f, 25.5f, 0f, false, true),
            new MotionTick(0f, 25.25f, 0f, false, true),
            new MotionTick(0f, 25f, 0f, false, true),
            new MotionTick(0f, 24.75f, 0f, false, true),
            new MotionTick(0f, 24.5f, 0f, false, true),
            new MotionTick(0f, 24.25f, 0f, false, true),
            new MotionTick(0f, 23.4f, -0.2f, false, true),
            new MotionTick(0f, 21.4f, -0.6f, false, true),
            new MotionTick(0f, 19f, -1.1f, false, true),
            new MotionTick(0f, 16.6f, -1.6f, false, false),
            new MotionTick(0f, 14.4f, -2.1f, false, false),
            new MotionTick(0f, 12.4f, -2.5f, false, false),
            new MotionTick(0f, 10.8f, -2.8f, false, false),
            new MotionTick(0f, 9.6f, -3f, false, false),
            new MotionTick(0f, 9f, -3.2f, false, false),
        };

        // 난타 허상: tick은 배열 번호와 같다. offset(x, y)
        private static readonly Vector2[] GhostOffsets =
        {
            new Vector2(-11.2f, 14.4f),
            new Vector2(-8f, -11.2f),
            new Vector2(-4.8f, 3.2f),
            new Vector2(-11.2f, -19.2f),
            new Vector2(-8f, 22.4f),
            new Vector2(-4.8f, -4.8f),
            new Vector2(-11.2f, -14.4f),
            new Vector2(-8f, 9.6f),
            new Vector2(-4.8f, -22.4f),
            new Vector2(-11.2f, 17.6f),
            new Vector2(-8f, 0f),
            new Vector2(-4.8f, -9.6f),
            new Vector2(-11.2f, 20.8f),
            new Vector2(-8f, -16f),
            new Vector2(-4.8f, 6.4f),
            new Vector2(-11.2f, -20.8f),
            new Vector2(-8f, 12.8f),
            new Vector2(-4.8f, -6.4f),
        };

        private static readonly (string key, int defaultCount, int legendaryCount)[] AttackSpriteKeys =
        {
            ("Jab", 4, 4),
            ("Charge", 8, 8),
            ("Drill", 7, 7),
            ("Ghost", 5, 5),
            ("HitJab", 10, 10),
            ("HitSmall", 4, 4),
            ("HitBig", 8, 9)
        };

        // 대시 원투·차징 레이저 그림: 시트 이름, 그림 이름, 장수, 픽셀 크기
        private static readonly (string sheet, string key, int count, float ppu)[] SpecialSpriteKeys =
        {
            ("GauntletSpecial", "CrossHit_", 7, 20f),
            ("GauntletSpecial", "Gather_", 12, 20f),
            ("GauntletBeam", "Start_", 9, 20f),
            ("GauntletBeam", "", 9, 20f),
            ("GauntletBeamHead", "", 5, 32f),
            ("GauntletBeamHead", "One_", 5, 32f),
            ("GauntletBeamHead", "Two_", 6, 32f),
            ("GauntletCharge", "", 7, FistPixelsPerUnit)
        };

        private static readonly (string name, MotionTick[] motion)[] StepMotions =
        {
            ("Jab", JabMotion),
            ("Cross", CrossMotion),
            ("Barrage", BarrageMotion),
            ("Launch", LaunchMotion)
        };

        [MenuItem("Tools/Nytherion/Gauntlet/건틀릿 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("건틀릿(Gauntlet) 에셋은 편집 모드에서 생성해 주세요.");
            }

            EnsureFolder(Path.GetDirectoryName(HitVfxPrefabPath).Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(WeaponPrefabPath).Replace('\\', '/'));
            EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));

            WeaponData spearData = AssetDatabase.LoadAssetAtPath<WeaponData>(SpearDataPath);
            GameObject katanaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KatanaPrefabPath);
            GameObject katanaHitVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KatanaHitVfxPrefabPath);
            GameObject battleStaffPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BattleStaffPrefabPath);
            GameObject twinDaggerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TwinDaggerPrefabPath);
            GameObject hammerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HammerPrefabPath);
            MeleeElementEffectData elementEffects = AssetDatabase.LoadAssetAtPath<MeleeElementEffectData>(ElementEffectsPath);
            ItemDatabaseSO itemDatabase = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);

            if (spearData == null || katanaPrefab == null || katanaHitVfxPrefab == null ||
                battleStaffPrefab == null || twinDaggerPrefab == null || hammerPrefab == null ||
                elementEffects == null || itemDatabase == null)
            {
                throw new InvalidOperationException(
                    $"필수 참조 에셋 누락 (SpearData={spearData != null}, KatanaPrefab={katanaPrefab != null}, " +
                    $"KatanaHitVFX={katanaHitVfxPrefab != null}, BattleStaff={battleStaffPrefab != null}, " +
                    $"TwinDagger={twinDaggerPrefab != null}, Hammer={hammerPrefab != null}, " +
                    $"GauntletElementEffects={elementEffects != null}, ItemDatabase={itemDatabase != null})");
            }

            SpriteRenderer katanaWeaponRenderer = katanaPrefab.GetComponent<SpriteRenderer>();
            SpriteRenderer katanaHitRenderer = katanaHitVfxPrefab.GetComponent<SpriteRenderer>();
            if (katanaWeaponRenderer == null || katanaHitRenderer == null)
            {
                throw new InvalidOperationException("Katana.prefab 또는 KatanaHitVFX.prefab의 SpriteRenderer를 찾지 못했습니다.");
            }

            // 1. 등급별 무기 스프라이트·아이콘 로드
            WeaponTierVisual[] tierVisuals = new WeaponTierVisual[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                Sprite held = LoadSingleSprite($"{WeaponSpriteFolder}/Gauntlet_{suffix}.png");
                Sprite icon = LoadSingleSprite($"{WeaponIconFolder}/Gauntlet_{suffix}_Icon.png");
                tierVisuals[t] = new WeaponTierVisual
                {
                    rarity = TierSpecs[t].rarity,
                    weaponSprite = held,
                    icon = icon
                };
            }

            // 2. 본체·공격 스프라이트 시트 로드
            Dictionary<string, Sprite>[] bodySheets = new Dictionary<string, Sprite>[TierSpecs.Length];
            Dictionary<string, Sprite>[] attackSheets = new Dictionary<string, Sprite>[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                bodySheets[t] = LoadSpriteMap($"{WeaponSpriteFolder}/GauntletBody_{suffix}.png");
                attackSheets[t] = LoadSpriteMap($"{VfxSpriteFolder}/GauntletAttack_{suffix}.png");
                AddSprites(attackSheets[t], LoadSpriteMap($"{VfxSpriteFolder}/GauntletGhost_{suffix}.png"));
                foreach (string sheet in SpecialSpriteKeys.Select(spec => spec.sheet).Distinct())
                    AddSprites(attackSheets[t], LoadSpriteMap($"{VfxSpriteFolder}/{sheet}_{suffix}.png"));
            }

            // 3. 기존 프리팹에서 휘두르기 소리 복사 (읽기 전용)
            ComboMeleeWeapon.SoundSet[] gauntletSounds =
            {
                CopySoundSet(battleStaffPrefab, 0, null),
                CopySoundSet(twinDaggerPrefab, 0, 0.25f),
                CopySoundSet(hammerPrefab, 1, null),
                BuildChargedSound()
            };

            // 4. GauntletHitVFX.prefab 생성/갱신 (Animator 없음, MeleeHitFrameEffect 사용)
            Sprite[] defaultHitFrames = ExtractSequence(attackSheets[0], "GauntletAttack_Common_HitJab_", DefaultHitJabFrameCount);
            GameObject hitVfxPrefab = CreateOrUpdatePrefab(HitVfxPrefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                Animator oldAnimator = root.GetComponent<Animator>();
                if (oldAnimator != null) Object.DestroyImmediate(oldAnimator);

                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = defaultHitFrames[0];
                sr.sharedMaterial = katanaHitRenderer.sharedMaterial;
                sr.color = Color.white;
                sr.sortingLayerID = katanaHitRenderer.sortingLayerID;
                sr.sortingOrder = katanaHitRenderer.sortingOrder;
                sr.flipX = false;
                sr.flipY = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject pooledSo = new SerializedObject(pooled);
                pooledSo.FindProperty("poolTag").stringValue = "GauntletHitVFX";
                pooledSo.FindProperty("animationStates").arraySize = 0;
                pooledSo.FindProperty("useUprightTravelDirection").boolValue = true;
                pooledSo.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                pooledSo.ApplyModifiedPropertiesWithoutUndo();

                MeleeHitFrameEffect frameEffect = EnsureComponent<MeleeHitFrameEffect>(root);
                SetPrivateField(frameEffect, "defaultFrames", defaultHitFrames);
                EditorUtility.SetDirty(frameEffect);
            });

            // 5. 콤보 동작 4개 구성
            // 평소에는 백익처럼 몸 바로 앞에 겹쳐 끼고 조준을 따라갑니다.
            ComboMeleeWeapon.Pose idlePose = new ComboMeleeWeapon.Pose
            {
                angle = 0f,
                reach = 9f,
                flip = false,
                grip = DefaultGrip,
                secondAngle = 0f,
                secondReach = 0f,
                secondFlip = false,
                side = -3.2f
            };

            ComboMeleeWeapon.Step[] comboSteps =
            {
                BuildJabStep(bodySheets, attackSheets),
                BuildCrossStep(bodySheets, attackSheets),
                BuildBarrageStep(bodySheets, attackSheets),
                BuildLaunchStep(bodySheets, attackSheets)
            };

            // 6. 무기 프리팹 Gauntlet.prefab 생성/갱신
            GameObject weaponPrefabObj = CreateOrUpdatePrefab(WeaponPrefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = tierVisuals[0].weaponSprite;
                sr.sharedMaterial = katanaWeaponRenderer.sharedMaterial;
                sr.color = Color.white;
                sr.sortingLayerID = katanaWeaponRenderer.sortingLayerID;
                sr.sortingOrder = katanaWeaponRenderer.sortingOrder;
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
                SetPrivateField(combo, "dashStep", BuildOneTwoStep(bodySheets, attackSheets));
                SetPrivateField(combo, "chargedAttack", BuildChargedAttack(bodySheets, attackSheets));
                SetPrivateField(combo, "comboResetTime", 0.5f);
                SetPrivateField(combo, "dashAttackWindow", 0.35f);
                SetPrivateField(combo, "lockedStepIndex", -1);
                SetPrivateField(combo, "flurrySteps", Array.Empty<ComboMeleeWeapon.Step>());
                SetPrivateField(combo, "constantSpinStep", new ComboMeleeWeapon.Step());
                SetPrivateField(combo, "waveStepIndices", Array.Empty<int>());
                SetPrivateField(combo, "wavePrefab", null);
                SetPrivateField(combo, "replacedStepIndex", -1);
                SetPrivateField(combo, "replacementStep", new ComboMeleeWeapon.Step());
                SetPrivateField(combo, "idlePose", idlePose);
                SetPrivateField(combo, "handOffset", Vector2.zero);
                SetPrivateField(combo, "recoverTime", 0.2f);
                SetPrivateField(combo, "hasSecondBlade", false);
                SetPrivateField(combo, "scaleWithRange", true);
                SetPrivateField(combo, "idleFloat", 0f);
                SetPrivateField(combo, "swingSounds", gauntletSounds);
                SetPrivateField(combo, "elementEffects", elementEffects);
                SetPrivateField(combo, "referenceCooldown", 0.3f);
                SetPrivateField(combo, "maxPace", 3f);
                SetPrivateField(combo, "raritySizeMultipliers", (float[])RaritySizeMultipliers.Clone());
                SetPrivateField(combo, "maxSizeMultiplier", 2f);
                EditorUtility.SetDirty(combo);
            });

            ComboMeleeWeapon gauntletCombo = weaponPrefabObj.GetComponent<ComboMeleeWeapon>();
            if (gauntletCombo == null)
            {
                throw new InvalidOperationException("Gauntlet.prefab에 ComboMeleeWeapon 컴포넌트가 없습니다.");
            }

            // 7. WeaponData (Gauntlet.asset) 생성/갱신 (GUID 유지)
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.itemName_KR = GauntletNameKr;
            data.itemName_EN = GauntletNameEn;
            data.description_KR = GauntletDescKr;
            data.description_EN = GauntletDescEn;
            data.icon = tierVisuals[0].icon;
            data.isStackable = spearData.isStackable;
            data.maxStack = spearData.maxStack;
            data.unlockMilestoneID = spearData.unlockMilestoneID;
            data.baseValue = spearData.baseValue;
            data.equipmentType = spearData.equipmentType;
            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1.15f;
            data.inventoryIconScale = spearData.inventoryIconScale;
            data.inventoryIconSizeMultiplier = spearData.inventoryIconSizeMultiplier;

            data.damage = 7f;
            data.range = 6f;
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
            data.hitEffectPrefab = hitVfxPrefab;
            data.weaponPrefab = gauntletCombo;
            data.isArchivable = spearData.isArchivable;
            data.rarityCooldownMultipliers = ComputeCooldownMultipliers(data.cooldown, gauntletCombo);

            SerializedObject dataSo = new SerializedObject(data);
            dataSo.FindProperty("uniqueID").stringValue = GauntletUniqueId;
            dataSo.FindProperty("_rarity").enumValueIndex = (int)Rarity.Common;
            dataSo.FindProperty("hasAppliedRarityStats").boolValue = false;
            dataSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 8. ItemDatabaseSO에 1회만 등록
            RegisterItemInDatabaseOnce(itemDatabase, data);

            string summary = "PASS 건틀릿(Gauntlet) 무기 에셋 생성 및 갱신 완료\n" +
                $"WeaponData={DataPath} (ID={data.ID})\n" +
                $"WeaponPrefab={WeaponPrefabPath}\n" +
                $"HitVFXPrefab={HitVfxPrefabPath}\n" +
                $"CooldownMultipliers=[{string.Join(", ", data.rarityCooldownMultipliers.Select(v => v.ToString("F4", CultureInfo.InvariantCulture)))}]\n";
            Debug.Log("[GauntletWeaponSetup] " + summary, data);
        }

        private static ComboMeleeWeapon.Step BuildJabStep(
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite>[] attackSheets)
        {
            return new ComboMeleeWeapon.Step
            {
                name = "Jab",
                poses = BuildPoses(JabMotion),
                effects = new[]
                {
                    BuildEffectCue(5, new Vector2(25.6f, 4.8f), "Jab", 4, 4, attackSheets)
                },
                hits = new[]
                {
                    BuildHitCue(5, 1.0f, 64f, 44f, "HitJab", 10, 10, attackSheets)
                },
                sounds = new[]
                {
                    new ComboMeleeWeapon.SoundCue { tick = 4, set = 0 }
                },
                bodyFrames = BuildBodyFrames("Jab", JabMotion, bodySheets),
                rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                bodyGrowTicks = 0,
                bodyShrinkTicks = 0,
                bodyFollowsPose = true,
                raritySideScale = Array.Empty<float>()
            };
        }

        private static ComboMeleeWeapon.Step BuildCrossStep(
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite>[] attackSheets)
        {
            return new ComboMeleeWeapon.Step
            {
                name = "Cross",
                poses = BuildPoses(CrossMotion),
                effects = new[]
                {
                    BuildEffectCue(2, new Vector2(25.6f, -4.8f), "Jab", 4, 4, attackSheets)
                },
                hits = new[]
                {
                    BuildHitCue(2, 1.0f, 64f, 44f, "HitJab", 10, 10, attackSheets)
                },
                sounds = new[]
                {
                    new ComboMeleeWeapon.SoundCue { tick = 1, set = 0 }
                },
                bodyFrames = BuildBodyFrames("Cross", CrossMotion, bodySheets),
                rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                bodyGrowTicks = 0,
                bodyShrinkTicks = 0,
                bodyFollowsPose = true,
                raritySideScale = Array.Empty<float>()
            };
        }

        private static ComboMeleeWeapon.Step BuildBarrageStep(
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite>[] attackSheets)
        {
            ComboMeleeWeapon.EffectCue[] effects = new ComboMeleeWeapon.EffectCue[GhostOffsets.Length];
            for (int i = 0; i < GhostOffsets.Length; i++)
            {
                effects[i] = BuildEffectCue(i, GhostOffsets[i], "Ghost", 5, 5, attackSheets);
            }

            int[] hitTicks = { 1, 3, 5, 7, 9, 11, 13, 15, 17 };
            ComboMeleeWeapon.HitCue[] hits = new ComboMeleeWeapon.HitCue[hitTicks.Length];
            for (int i = 0; i < hitTicks.Length; i++)
            {
                hits[i] = BuildHitCue(hitTicks[i], 0.35f, 70f, 76f, "HitSmall", 4, 4, attackSheets);
            }

            int[] soundTicks = { 1, 5, 9, 13, 17 };
            ComboMeleeWeapon.SoundCue[] sounds = new ComboMeleeWeapon.SoundCue[soundTicks.Length];
            for (int i = 0; i < soundTicks.Length; i++)
            {
                sounds[i] = new ComboMeleeWeapon.SoundCue { tick = soundTicks[i], set = 1 };
            }

            return new ComboMeleeWeapon.Step
            {
                name = "Barrage",
                poses = BuildPoses(BarrageMotion),
                effects = effects,
                hits = hits,
                sounds = sounds,
                bodyFrames = BuildBodyFrames("Barrage", BarrageMotion, bodySheets),
                rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                bodyGrowTicks = 0,
                bodyShrinkTicks = 0,
                bodyFollowsPose = true,
                raritySideScale = (float[])BarrageRaritySideScale.Clone()
            };
        }

        private static ComboMeleeWeapon.Step BuildLaunchStep(
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite>[] attackSheets)
        {
            return new ComboMeleeWeapon.Step
            {
                name = "Launch",
                poses = BuildPoses(LaunchMotion),
                effects = new[]
                {
                    BuildEffectCue(2, new Vector2(-32f, 3.2f), "Charge", 8, 8, attackSheets),
                    BuildEffectCue(10, new Vector2(70.4f, 0f), "Drill", 7, 7, attackSheets)
                },
                hits = new[]
                {
                    BuildHitCue(11, 3.0f, 120f, 48f, "HitBig", 8, 9, attackSheets)
                },
                sounds = new[]
                {
                    new ComboMeleeWeapon.SoundCue { tick = 10, set = 2 }
                },
                bodyFrames = BuildBodyFrames("Launch", LaunchMotion, bodySheets),
                rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                bodyGrowTicks = 0,
                bodyShrinkTicks = 0,
                bodyFollowsPose = true,
                raritySideScale = Array.Empty<float>()
            };
        }

        /// <summary>대시로 파고들며 치는 원투입니다. 주먹 한 개가 양손 자리를 번갈아 씁니다.</summary>
        private static ComboMeleeWeapon.Step BuildOneTwoStep(
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite>[] attackSheets)
        {
            // 주먹 실루엣이 실제 주먹을 감싸고 나와 앞으로 튑니다. 위치는 다 뻗은 주먹의 가운데이며, 무기와 플레이어 위에 그립니다.
            ComboMeleeWeapon.EffectCue lead = BuildEffectCue(1, new Vector2(35.2f, 6.4f), "Jab", 4, 4, attackSheets);
            lead.rarityFrames = BuildSpecialFrames("GauntletBeamHead", "One_", 5, attackSheets);
            lead.aboveWeapon = true;
            ComboMeleeWeapon.EffectCue straight = BuildEffectCue(7, new Vector2(51.2f, -3.2f), "Jab", 4, 4, attackSheets);
            straight.rarityFrames = BuildSpecialFrames("GauntletBeamHead", "Two_", 6, attackSheets);
            straight.aboveWeapon = true;
            ComboMeleeWeapon.HitCue straightHit = BuildHitCue(8, OneTwoSecondRatio, 72f, 48f, "HitJab", 10, 10, attackSheets);
            straightHit.hitEffectRarityFrames = BuildSpecialFrames("GauntletSpecial", "CrossHit_", 7, attackSheets);
            return new ComboMeleeWeapon.Step
            {
                name = "OneTwo",
                poses = BuildPoses(OneTwoMotion),
                effects = new[]
                {
                    lead,
                    straight
                },
                hits = new[]
                {
                    BuildHitCue(1, OneTwoFirstRatio, 64f, 44f, "HitJab", 10, 10, attackSheets),
                    straightHit
                },
                sounds = new[]
                {
                    new ComboMeleeWeapon.SoundCue { tick = 0, set = 0 },
                    new ComboMeleeWeapon.SoundCue { tick = 7, set = 2 }
                },
                bodyFrames = BuildBodyFrames("OneTwo", OneTwoMotion, bodySheets),
                rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                bodyFollowsPose = true,
                raritySideScale = Array.Empty<float>()
            };
        }

        /// <summary>마나 차저로 끝까지 모았을 때 나가는 건틀릿 레이저입니다.</summary>
        private static ComboMeleeWeapon.ChargedAttack BuildChargedAttack(
            Dictionary<string, Sprite>[] bodySheets,
            Dictionary<string, Sprite>[] attackSheets)
        {
            ComboMeleeWeapon.HitCue hit = BuildHitCue(1, ChargedDamageRatio, 120f, 44f, "HitBig", 8, 9, attackSheets);
            hit.activeTicks = 6;
            hit.lineStart = 0f;
            hit.followsBeam = true;
            return new ComboMeleeWeapon.ChargedAttack
            {
                step = new ComboMeleeWeapon.Step
                {
                    name = "Charged",
                    poses = BuildPoses(ChargedMotion),
                    effects = Array.Empty<ComboMeleeWeapon.EffectCue>(),
                    hits = new[] { hit },
                    sounds = new[] { new ComboMeleeWeapon.SoundCue { tick = 1, set = 3 } },
                    bodyFrames = BuildBodyFrames("Charged", ChargedMotion, bodySheets),
                    rewindFrames = Array.Empty<ComboMeleeWeapon.BodyFrameSet>(),
                    bodyFollowsPose = true,
                    raritySideScale = Array.Empty<float>()
                },
                minCharge = 0.99f,
                gatherFrames = BuildSpecialFrames("GauntletSpecial", "Gather_", 12, attackSheets),
                glowFrames = BuildSpecialFrames("GauntletCharge", "", 7, attackSheets),
                shake = 1.6f,
                beam = new ComboMeleeWeapon.BeamCue
                {
                    tick = 1,
                    // 주먹 앞 끝에 살짝 겹쳐 틈이 보이지 않게 합니다.
                    muzzle = 28f,
                    headFrames = BuildSpecialFrames("GauntletBeamHead", "", 5, attackSheets),
                    startFrames = BuildSpecialFrames("GauntletBeam", "Start_", 9, attackSheets),
                    bodyFrames = BuildSpecialFrames("GauntletBeam", "", 9, attackSheets)
                }
            };
        }

        private static ComboMeleeWeapon.BodyFrameSet[] BuildSpecialFrames(
            string sheet, string key, int count, Dictionary<string, Sprite>[] attackSheets)
        {
            return TierSpecs.Select((tier, t) => new ComboMeleeWeapon.BodyFrameSet
            {
                frames = ExtractSequence(attackSheets[t], $"{sheet}_{tier.suffix}_{key}", count)
            }).ToArray();
        }

        private static ComboMeleeWeapon.SoundSet BuildChargedSound()
        {
            WeaponData source = AssetDatabase.LoadAssetAtPath<WeaponData>(ObliterationDataPath);
            if (source == null || source.fireSound == null)
                throw new InvalidOperationException("차징 레이저에 쓸 소멸의 발사 소리를 찾지 못했습니다.");
            return new ComboMeleeWeapon.SoundSet { clips = new[] { source.fireSound }, volume = 0.5f };
        }

        private static ComboMeleeWeapon.Pose[] BuildPoses(MotionTick[] motion)
        {
            ComboMeleeWeapon.Pose[] poses = new ComboMeleeWeapon.Pose[motion.Length];
            for (int i = 0; i < motion.Length; i++)
            {
                poses[i] = new ComboMeleeWeapon.Pose
                {
                    angle = motion[i].angle,
                    reach = motion[i].reach,
                    flip = motion[i].flip,
                    grip = DefaultGrip,
                    secondAngle = 0f,
                    secondReach = 0f,
                    secondFlip = false,
                    side = motion[i].side
                };
            }
            return poses;
        }

        private static ComboMeleeWeapon.BodyFrameSet[] BuildBodyFrames(
            string stepName,
            MotionTick[] motion,
            Dictionary<string, Sprite>[] bodySheets)
        {
            ComboMeleeWeapon.BodyFrameSet[] sets = new ComboMeleeWeapon.BodyFrameSet[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                Sprite startSprite = RequireSprite(bodySheets[t], $"GauntletBody_{suffix}_{stepName}Start");
                Sprite glowSprite = RequireSprite(bodySheets[t], $"GauntletBody_{suffix}_Glow");
                Sprite idleSprite = RequireSprite(bodySheets[t], $"GauntletBody_{suffix}_Idle");

                Sprite[] frames = new Sprite[motion.Length];
                for (int i = 0; i < motion.Length; i++)
                {
                    frames[i] = i == 0 ? startSprite : (motion[i].glow ? glowSprite : idleSprite);
                }
                sets[t] = new ComboMeleeWeapon.BodyFrameSet { frames = frames };
            }
            return sets;
        }

        private static ComboMeleeWeapon.EffectCue BuildEffectCue(
            int tick,
            Vector2 offset,
            string spriteKey,
            int defaultCount,
            int legendaryCount,
            Dictionary<string, Sprite>[] attackSheets)
        {
            return new ComboMeleeWeapon.EffectCue
            {
                tick = tick,
                offset = offset,
                angle = 0f,
                frames = Array.Empty<Sprite>(),
                epicFrames = Array.Empty<Sprite>(),
                legendaryFrames = Array.Empty<Sprite>(),
                ground = false,
                groundCenter = 0f,
                groundPull = 0f,
                keepPlaying = true,
                rarityFrames = BuildRarityFrames(spriteKey, defaultCount, legendaryCount, attackSheets)
            };
        }

        private static ComboMeleeWeapon.HitCue BuildHitCue(
            int tick,
            float damageRatio,
            float range,
            float lineWidth,
            string spriteKey,
            int defaultCount,
            int legendaryCount,
            Dictionary<string, Sprite>[] attackSheets)
        {
            return new ComboMeleeWeapon.HitCue
            {
                tick = tick,
                activeTicks = 2,
                damageRatio = damageRatio,
                shape = ComboMeleeWeapon.HitShape.Line,
                range = range,
                forwardOffset = 0f,
                arcCenter = 0f,
                arcAngle = 180f,
                lineWidth = lineWidth,
                lineStart = -8f,
                reverseHitEffect = false,
                hitEffectPrefab = null,
                hitEffectFrames = Array.Empty<Sprite>(),
                hitEffectRarityFrames = BuildRarityFrames(spriteKey, defaultCount, legendaryCount, attackSheets)
            };
        }

        private static ComboMeleeWeapon.BodyFrameSet[] BuildRarityFrames(
            string spriteKey,
            int defaultCount,
            int legendaryCount,
            Dictionary<string, Sprite>[] attackSheets)
        {
            ComboMeleeWeapon.BodyFrameSet[] sets = new ComboMeleeWeapon.BodyFrameSet[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                int count = TierSpecs[t].rarity == Rarity.Legendary ? legendaryCount : defaultCount;
                sets[t] = new ComboMeleeWeapon.BodyFrameSet
                {
                    frames = ExtractSequence(attackSheets[t], $"GauntletAttack_{suffix}_{spriteKey}_", count)
                };
            }
            return sets;
        }

        private static ComboMeleeWeapon.SoundSet CopySoundSet(GameObject sourcePrefab, int index, float? overrideVolume)
        {
            ComboMeleeWeapon sourceCombo = sourcePrefab.GetComponent<ComboMeleeWeapon>();
            ComboMeleeWeapon.SoundSet[] sets = sourceCombo != null
                ? GetPrivateField<ComboMeleeWeapon.SoundSet[]>(sourceCombo, "swingSounds")
                : null;
            if (sets == null || index < 0 || index >= sets.Length || sets[index] == null ||
                sets[index].clips == null || sets[index].clips.Length == 0)
            {
                throw new InvalidOperationException($"소리 묶음을 복사할 수 없습니다: {sourcePrefab.name}[{index}]");
            }

            return new ComboMeleeWeapon.SoundSet
            {
                clips = (AudioClip[])sets[index].clips.Clone(),
                volume = overrideVolume ?? sets[index].volume
            };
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

        private static void AddSprites(Dictionary<string, Sprite> target, Dictionary<string, Sprite> source)
        {
            foreach (KeyValuePair<string, Sprite> pair in source)
            {
                target[pair.Key] = pair.Value;
            }
        }

        private static Sprite RequireSprite(Dictionary<string, Sprite> map, string name)
        {
            if (!map.TryGetValue(name, out Sprite sprite) || sprite == null)
            {
                throw new InvalidOperationException("스프라이트 누락: " + name);
            }
            return sprite;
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

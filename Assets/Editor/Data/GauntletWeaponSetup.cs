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
    [InitializeOnLoad]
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

        private const string OutputDir = "output/gauntlet";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string SetupLogPath = OutputDir + "/setup.txt";
        private const string VerifyLogPath = OutputDir + "/verification.txt";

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

        private sealed class DummyTarget : MonoBehaviour, IDamageable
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

        static GauntletWeaponSetup() => EditorApplication.update += ProcessRequest;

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

        [MenuItem("Tools/Nytherion/Gauntlet/건틀릿 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("건틀릿(Gauntlet) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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
            // 평소에는 아크 세라프처럼 몸 바로 앞에 겹쳐 끼고 조준을 따라갑니다.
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
            File.WriteAllText(SetupLogPath, summary, Encoding.UTF8);
            Debug.Log("[GauntletWeaponSetup] " + summary, data);
        }

        [MenuItem("Tools/Nytherion/Gauntlet/건틀릿 무기 검증")]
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
            RelicSetBonusData afterimageSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(AfterimageSetPath);

            Check(data != null, $"WeaponData 누락: {DataPath}", failures);
            Check(prefabObj != null && combo != null, $"Gauntlet.prefab 또는 ComboMeleeWeapon 누락: {WeaponPrefabPath}", failures);
            Check(hitVfxObj != null, $"GauntletHitVFX.prefab 누락: {HitVfxPrefabPath}", failures);
            Check(elementEffects != null, $"GauntletElementEffects.asset 누락: {ElementEffectsPath}", failures);
            Check(itemDatabase != null, $"ItemDatabaseSO 누락: {ItemDatabasePath}", failures);
            Check(afterimageSet != null, $"AfterimageSet.asset 누락: {AfterimageSetPath}", failures);

            if (data != null) CheckNoMissingReferences(data, failures);
            if (prefabObj != null) CheckNoMissingReferences(prefabObj, failures);
            if (hitVfxObj != null) CheckNoMissingReferences(hitVfxObj, failures);
            if (elementEffects != null) CheckNoMissingReferences(elementEffects, failures);

            // 1. 스프라이트 시트 수 검증 (본체 등급마다 6, 공격 등급마다 41, 전설 42, 허상 5)
            Dictionary<string, Sprite>[] bodySheets = new Dictionary<string, Sprite>[TierSpecs.Length];
            Dictionary<string, Sprite>[] attackSheets = new Dictionary<string, Sprite>[TierSpecs.Length];
            for (int t = 0; t < TierSpecs.Length; t++)
            {
                string suffix = TierSpecs[t].suffix;
                string bodyPath = $"{WeaponSpriteFolder}/GauntletBody_{suffix}.png";
                bodySheets[t] = TryLoadSpriteMap(bodyPath);
                Check(bodySheets[t].Count == ExpectedBodySpritesPerTier,
                    $"[스프라이트] {bodyPath} 수={bodySheets[t].Count} (기대 {ExpectedBodySpritesPerTier})", failures);

                string attackPath = $"{VfxSpriteFolder}/GauntletAttack_{suffix}.png";
                attackSheets[t] = TryLoadSpriteMap(attackPath);
                int expectedAttack = TierSpecs[t].rarity == Rarity.Legendary
                    ? ExpectedAttackSpritesLegendary
                    : ExpectedAttackSpritesDefault;
                Check(attackSheets[t].Count == expectedAttack,
                    $"[스프라이트] {attackPath} 수={attackSheets[t].Count} (기대 {expectedAttack})", failures);

                // 허상 주먹은 무기 그림과 픽셀 크기가 같아 시트가 따로 있습니다.
                string ghostPath = $"{VfxSpriteFolder}/GauntletGhost_{suffix}.png";
                Dictionary<string, Sprite> ghosts = TryLoadSpriteMap(ghostPath);
                Check(ghosts.Count == ExpectedGhostSprites,
                    $"[스프라이트] {ghostPath} 수={ghosts.Count} (기대 {ExpectedGhostSprites})", failures);
                AddSprites(attackSheets[t], ghosts);

                foreach (var group in SpecialSpriteKeys.GroupBy(spec => (spec.sheet, spec.ppu)))
                {
                    string specialPath = $"{VfxSpriteFolder}/{group.Key.sheet}_{suffix}.png";
                    Dictionary<string, Sprite> sprites = TryLoadSpriteMap(specialPath);
                    int expected = group.Sum(spec => spec.count);
                    Check(sprites.Count == expected, $"[스프라이트] {specialPath} 수={sprites.Count} (기대 {expected})", failures);
                    Check(sprites.Values.All(sprite => Mathf.Abs(sprite.pixelsPerUnit - group.Key.ppu) <= FloatTolerance),
                        $"[스프라이트] {specialPath} PPU 불일치 (기대 {group.Key.ppu})", failures);
                    AddSprites(attackSheets[t], sprites);
                }

                foreach (Sprite sprite in bodySheets[t].Values.Concat(ghosts.Values))
                {
                    Check(Mathf.Abs(sprite.pixelsPerUnit - FistPixelsPerUnit) <= FloatTolerance,
                        $"[스프라이트] {sprite.name} PPU={sprite.pixelsPerUnit} (기대 {FistPixelsPerUnit})", failures);
                }
            }

            // 2. GauntletHitVFX.prefab 검증
            if (hitVfxObj != null)
            {
                Check(hitVfxObj.GetComponent<Animator>() == null, "[GauntletHitVFX] Animator가 남아 있음", failures);
                PooledVFXAnimationEvent pooled = hitVfxObj.GetComponent<PooledVFXAnimationEvent>();
                Check(pooled != null, "[GauntletHitVFX] PooledVFXAnimationEvent 누락", failures);
                if (pooled != null)
                {
                    SerializedObject pooledSo = new SerializedObject(pooled);
                    string tag = pooledSo.FindProperty("poolTag").stringValue;
                    Check(tag == "GauntletHitVFX", $"[GauntletHitVFX] poolTag={tag} (기대 GauntletHitVFX)", failures);
                    Check(pooled.UseUprightTravelDirection, "[GauntletHitVFX] useUprightTravelDirection=false", failures);
                }

                MeleeHitFrameEffect frameEffect = hitVfxObj.GetComponent<MeleeHitFrameEffect>();
                Check(frameEffect != null, "[GauntletHitVFX] MeleeHitFrameEffect 누락", failures);
                if (frameEffect != null)
                {
                    Sprite[] defaults = GetPrivateField<Sprite[]>(frameEffect, "defaultFrames");
                    int nonNull = defaults != null ? defaults.Count(s => s != null) : 0;
                    Check(nonNull == DefaultHitJabFrameCount,
                        $"[GauntletHitVFX] defaultFrames 수={nonNull} (기대 {DefaultHitJabFrameCount})", failures);
                }
            }

            // 3. Gauntlet.prefab 동작·본체·이펙트·타격·소리·속성 7종 검증
            if (combo != null)
            {
                MeleeElementEffectData assignedElement = GetPrivateField<MeleeElementEffectData>(combo, "elementEffects");
                Check(assignedElement == elementEffects, "Gauntlet.prefab의 elementEffects가 GauntletElementEffects.asset와 연결되지 않음", failures);
                Check(GetPrivateBool(combo, "scaleWithRange", false), "Gauntlet.prefab scaleWithRange=false", failures);
                Check(Mathf.Abs(GetPrivateFloat(combo, "idleFloat", 0f)) <= FloatTolerance,
                    "Gauntlet.prefab idleFloat != 0", failures);

                ComboMeleeWeapon.SoundSet[] swingSounds = GetPrivateField<ComboMeleeWeapon.SoundSet[]>(combo, "swingSounds");
                Check(swingSounds != null && swingSounds.Length == 4,
                    $"Gauntlet.prefab swingSounds 수={swingSounds?.Length ?? 0} (기대 4)", failures);
                if (swingSounds != null && swingSounds.Length == 4)
                {
                    for (int s = 0; s < 4; s++)
                    {
                        int clipCount = swingSounds[s]?.clips != null ? swingSounds[s].clips.Count(c => c != null) : 0;
                        Check(clipCount > 0, $"Gauntlet.prefab swingSounds[{s}] 클립 누락", failures);
                    }
                    Check(Mathf.Abs(swingSounds[1].volume - 0.25f) <= FloatTolerance,
                        $"Gauntlet.prefab swingSounds[1].volume={swingSounds[1].volume} (기대 0.25)", failures);
                }

                ComboMeleeWeapon.Step[] steps = GetPrivateField<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
                Check(steps != null && steps.Length == StepMotions.Length,
                    $"comboSteps 수={steps?.Length ?? 0} (기대 {StepMotions.Length})", failures);

                if (steps != null && steps.Length == StepMotions.Length)
                {
                    for (int i = 0; i < StepMotions.Length; i++)
                    {
                        VerifyStep(steps[i], StepMotions[i].name, StepMotions[i].motion, bodySheets, elementEffects, failures);
                    }
                }

                // 대시 원투와 차징 레이저
                VerifyStep(GetPrivateField<ComboMeleeWeapon.Step>(combo, "dashStep"), "OneTwo", OneTwoMotion, bodySheets, elementEffects, failures);
                ComboMeleeWeapon.ChargedAttack charged = GetPrivateField<ComboMeleeWeapon.ChargedAttack>(combo, "chargedAttack");
                Check(charged != null && charged.step != null && charged.beam != null, "[Charged] 차징 공격 누락", failures);
                if (charged != null) VerifyStep(charged.step, "Charged", ChargedMotion, bodySheets, elementEffects, failures);
                if (elementEffects != null)
                {
                    for (int t = 0; t < TierSpecs.Length; t++)
                    {
                        string suffix = TierSpecs[t].suffix;
                        foreach (var spec in SpecialSpriteKeys)
                        {
                            Sprite[] original = TryExtractSequence(attackSheets[t], $"{spec.sheet}_{suffix}_{spec.key}", spec.count);
                            Check(original != null, $"[스프라이트] {spec.sheet}_{suffix}_{spec.key} {spec.count}장 누락", failures);
                            if (original != null)
                                VerifyElementEffectOverrides(elementEffects, suffix, spec.sheet + spec.key, original, failures);
                        }
                    }
                }

                // 속성 7종 × 5등급 × 이펙트/피격 7종 대체 검증
                if (elementEffects != null)
                {
                    for (int t = 0; t < TierSpecs.Length; t++)
                    {
                        string suffix = TierSpecs[t].suffix;
                        bool isLegendary = TierSpecs[t].rarity == Rarity.Legendary;
                        foreach ((string key, int defaultCount, int legendaryCount) spec in AttackSpriteKeys)
                        {
                            int count = isLegendary ? spec.legendaryCount : spec.defaultCount;
                            Sprite[] original = TryExtractSequence(attackSheets[t], $"GauntletAttack_{suffix}_{spec.key}_", count);
                            Check(original != null, $"[스프라이트] GauntletAttack_{suffix}_{spec.key}_0~{count - 1} 누락", failures);
                            if (original != null)
                            {
                                VerifyElementEffectOverrides(elementEffects, suffix, spec.key, original, failures);
                            }
                        }
                    }
                }
            }

            // 4. ItemDatabase 등록 1회, uniqueID 중복 없음
            if (itemDatabase != null && data != null)
            {
                int regCount = itemDatabase.allItems != null ? itemDatabase.allItems.Count(item => item == data) : 0;
                Check(regCount == 1, $"ItemDatabaseSO Gauntlet 등록 수={regCount} (기대 1)", failures);
                Check(data.ID == GauntletUniqueId, $"Gauntlet uniqueID={data.ID} (기대 {GauntletUniqueId})", failures);

                int idMatches = itemDatabase.allItems != null
                    ? itemDatabase.allItems.Count(item => item != null && item.ID == data.ID)
                    : 0;
                Check(idMatches == 1, $"ItemDatabaseSO uniqueID 중복 감지: count={idMatches}", failures);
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

            // 6. 런타임 검증: 콤보·판정(0/180도, 60px/110px), 범위 배율(1/1.5, Launch 12틱·회복), Barrage side 0.6배·중복 곱셈 없음, 잔상 등급별 무속성 그림
            if (data != null && afterimageSet != null)
            {
                VerifyRuntimeCombat(data, afterimageSet, attackSheets, failures, notes);
            }

            // 7. 기존 근접 8종 프리팹의 새 필드가 기본값인지 검증
            VerifyExistingMeleePrefabsDefaultFields(failures);

            StringBuilder sb = new StringBuilder();
            sb.AppendLine(failures.Count == 0
                ? "PASS 건틀릿(Gauntlet) 전체 검증 통과"
                : $"FAIL 건틀릿(Gauntlet) 검증 실패 ({failures.Count}건)");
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
            Debug.Log($"[GauntletWeaponSetup] 검증 완료: {(failures.Count == 0 ? "PASS" : $"FAIL ({failures.Count}건)")} -> {VerifyLogPath}");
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

        private static void VerifyStep(
            ComboMeleeWeapon.Step step,
            string expectedName,
            MotionTick[] motion,
            Dictionary<string, Sprite>[] bodySheets,
            MeleeElementEffectData elementEffects,
            List<string> failures)
        {
            Check(step != null, $"[{expectedName}] step null", failures);
            if (step == null) return;

            int poseCount = step.poses != null ? step.poses.Length : 0;
            Check(step.name == expectedName, $"[{expectedName}] step.name={step.name}", failures);
            Check(poseCount == motion.Length, $"[{expectedName}] poses 수={poseCount} (기대 {motion.Length})", failures);
            Check(step.bodyFollowsPose, $"[{expectedName}] bodyFollowsPose=false", failures);
            Check(step.rewindFrames == null || step.rewindFrames.Length == 0, $"[{expectedName}] rewindFrames 비어 있지 않음", failures);

            Check(step.bodyFrames != null && step.bodyFrames.Length == TierSpecs.Length,
                $"[{expectedName}] bodyFrames 등급 수={step.bodyFrames?.Length ?? 0} (기대 {TierSpecs.Length})", failures);
            if (step.bodyFrames != null)
            {
                for (int t = 0; t < Mathf.Min(step.bodyFrames.Length, TierSpecs.Length); t++)
                {
                    string suffix = TierSpecs[t].suffix;
                    Sprite[] frames = step.bodyFrames[t]?.frames;
                    int count = frames != null ? frames.Length : 0;
                    Check(count == poseCount, $"[{expectedName}][{suffix}] bodyFrames 수={count} != poses 수={poseCount}", failures);
                    if (frames == null || frames.Length != motion.Length) continue;
                    Check(frames.All(s => s != null), $"[{expectedName}][{suffix}] bodyFrames에 null 포함", failures);

                    if (elementEffects != null && bodySheets[t].TryGetValue($"GauntletBody_{suffix}_Idle", out Sprite idleSprite))
                    {
                        VerifyBodyElementOverrides(elementEffects, expectedName, suffix, motion, frames, idleSprite, failures);
                    }
                }
            }

            if (step.effects != null)
            {
                for (int i = 0; i < step.effects.Length; i++)
                {
                    ComboMeleeWeapon.EffectCue cue = step.effects[i];
                    Check(cue != null && cue.tick >= 0 && cue.tick < poseCount,
                        $"[{expectedName}] 이펙트[{i}] tick={cue?.tick ?? -1} 범위 초과 (0~{poseCount - 1})", failures);
                    if (cue == null) continue;
                    Check(cue.keepPlaying, $"[{expectedName}] 이펙트[{i}] keepPlaying=false", failures);
                    Check(cue.frames == null || cue.frames.Length == 0, $"[{expectedName}] 이펙트[{i}] frames 비어 있지 않음", failures);
                    Check(cue.epicFrames == null || cue.epicFrames.Length == 0, $"[{expectedName}] 이펙트[{i}] epicFrames 비어 있지 않음", failures);
                    Check(cue.legendaryFrames == null || cue.legendaryFrames.Length == 0, $"[{expectedName}] 이펙트[{i}] legendaryFrames 비어 있지 않음", failures);
                    Check(cue.rarityFrames != null && cue.rarityFrames.Length == TierSpecs.Length,
                        $"[{expectedName}] 이펙트[{i}] rarityFrames 등급 수 불일치", failures);
                }
            }

            if (step.hits != null)
            {
                for (int i = 0; i < step.hits.Length; i++)
                {
                    ComboMeleeWeapon.HitCue hit = step.hits[i];
                    Check(hit != null && hit.tick >= 0 && hit.tick < poseCount,
                        $"[{expectedName}] 타격[{i}] tick={hit?.tick ?? -1} 범위 초과 (0~{poseCount - 1})", failures);
                    if (hit == null) continue;
                    Check(hit.hitEffectPrefab == null, $"[{expectedName}] 타격[{i}] hitEffectPrefab 비어 있지 않음", failures);
                    Check(hit.hitEffectFrames == null || hit.hitEffectFrames.Length == 0,
                        $"[{expectedName}] 타격[{i}] hitEffectFrames 비어 있지 않음", failures);
                    Check(hit.hitEffectRarityFrames != null && hit.hitEffectRarityFrames.Length == TierSpecs.Length,
                        $"[{expectedName}] 타격[{i}] hitEffectRarityFrames 등급 수 불일치", failures);
                }
            }

            if (step.sounds != null)
            {
                foreach (ComboMeleeWeapon.SoundCue sound in step.sounds)
                {
                    Check(sound.tick >= 0 && sound.tick < poseCount,
                        $"[{expectedName}] 소리 tick={sound.tick} 범위 초과 (0~{poseCount - 1})", failures);
                }
            }
        }

        private static void VerifyElementEffectOverrides(
            MeleeElementEffectData elementEffects,
            string tierSuffix,
            string key,
            Sprite[] originalFrames,
            List<string> failures)
        {
            foreach (EquipmentTrait trait in AllElements)
            {
                Sprite[] replaced = elementEffects.GetFrames(trait, originalFrames);
                bool ok = replaced != null &&
                    replaced.Length == originalFrames.Length &&
                    replaced.All(s => s != null) &&
                    replaced[0] != originalFrames[0];
                Check(ok, $"[속성 이펙트] {trait} / {tierSuffix} / {key}: 대체 장수 불일치 또는 원본과 같음", failures);
            }
        }

        private static void VerifyBodyElementOverrides(
            MeleeElementEffectData elementEffects,
            string stepName,
            string tierSuffix,
            MotionTick[] motion,
            Sprite[] originalFrames,
            Sprite idleSprite,
            List<string> failures)
        {
            foreach (EquipmentTrait trait in AllElements)
            {
                Sprite[] replaced = elementEffects.GetFrames(trait, originalFrames);
                bool ok = replaced != null &&
                    replaced.Length == originalFrames.Length &&
                    replaced.All(s => s != null);
                if (ok)
                {
                    bool anyGlowDiff = false;
                    for (int i = 0; i < motion.Length; i++)
                    {
                        if (motion[i].glow)
                        {
                            if (replaced[i] == originalFrames[i] || replaced[i] == idleSprite)
                            {
                                ok = false;
                                break;
                            }
                            anyGlowDiff = true;
                        }
                        else if (replaced[i] != idleSprite)
                        {
                            ok = false;
                            break;
                        }
                    }
                    if (!anyGlowDiff) ok = false;
                }
                Check(ok, $"[속성 본체] {trait} / {tierSuffix} / {stepName}: glow 틱 대체 또는 비-glow Idle 유지 불일치", failures);
            }
        }

        private static void VerifyRuntimeCombat(
            WeaponData gauntletData,
            RelicSetBonusData afterimageSet,
            Dictionary<string, Sprite>[] attackSheets,
            List<string> failures,
            List<string> notes)
        {
            using var sceneCleanup = new EditorSceneCleanupScope();
            List<Object> cleanupObjects = new List<Object>();
            ComboMeleeWeapon gauntlet = null;

            try
            {
                GameObject root = new GameObject("GauntletValidationRoot");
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

                GameObject enemyObj = new GameObject("GauntletDummyEnemy");
                enemyObj.hideFlags = HideFlags.HideAndDontSave;
                enemyObj.tag = "Enemy";
                enemyObj.AddComponent<CircleCollider2D>().radius = 0.1f;
                DummyTarget enemy = enemyObj.AddComponent<DummyTarget>();
                cleanupObjects.Add(enemyObj);

                EquipWeaponSafe(playerCombat, gauntletData);
                gauntlet = playerCombat.currentWeapon as ComboMeleeWeapon;
                Check(gauntlet != null, "[Runtime] Gauntlet ComboMeleeWeapon 장착 실패", failures);
                if (gauntlet == null) return;
                SetPrivateField(gauntlet, "swingSounds", Array.Empty<ComboMeleeWeapon.SoundSet>());

                // 1) 0도 및 180도 조준에서 4동작 순서 + 60px(12회, 8.15) + 110px(Launch 1회, 3.0) 검증
                Vector2[] aimDirs = { Vector2.right, Vector2.left };
                foreach (Vector2 dir in aimDirs)
                {
                    string aimLabel = dir.x > 0f ? "0도" : "180도";
                    float sign = dir.x > 0f ? 1f : -1f;

                    // 60px 앞 적
                    enemyObj.transform.position = root.transform.position + new Vector3(sign * (60f / PixelsPerUnit), 0f, 0f);
                    Physics2D.SyncTransforms();

                    SetPrivateField(gauntlet, "nextStepIndex", 0);
                    string[] names60 = new string[4];
                    int totalHits60 = 0;
                    float totalDamage60 = 0f;
                    float damageAtStart = 0f;
                    for (int i = 0; i < 4; i++)
                    {
                        enemy.ResetStats();
                        gauntlet.Attack(dir);
                        ComboMeleeWeapon.Step step = GetPrivateField<ComboMeleeWeapon.Step>(gauntlet, "currentStep");
                        names60[i] = step != null ? step.name : "null";
                        damageAtStart = GetPrivateFloat(gauntlet, "damageAtStart", 0f);
                        AdvanceStepUntilEnded(gauntlet);
                        totalHits60 += enemy.HitCount;
                        totalDamage60 += enemy.TotalDamage;
                    }

                    Check(names60[0] == "Jab" && names60[1] == "Cross" && names60[2] == "Barrage" && names60[3] == "Launch",
                        $"[Runtime][{aimLabel}] 콤보 순서 오류: [{string.Join(", ", names60)}]", failures);
                    Check(totalHits60 == 12, $"[Runtime][{aimLabel}] 60px 적중 횟수={totalHits60} (기대 12)", failures);
                    float expectedDmg60 = damageAtStart * 8.15f;
                    Check(Mathf.Abs(totalDamage60 - expectedDmg60) <= FloatTolerance * 10f,
                        $"[Runtime][{aimLabel}] 60px 피해={totalDamage60:F3} (기대 {expectedDmg60:F3}, 비율 8.15)", failures);

                    // 110px 앞 적
                    enemyObj.transform.position = root.transform.position + new Vector3(sign * (110f / PixelsPerUnit), 0f, 0f);
                    Physics2D.SyncTransforms();

                    SetPrivateField(gauntlet, "nextStepIndex", 0);
                    int nonLaunchHitsFar = 0;
                    int launchHitsFar = 0;
                    float launchDmgFar = 0f;
                    for (int i = 0; i < 4; i++)
                    {
                        enemy.ResetStats();
                        gauntlet.Attack(dir);
                        damageAtStart = GetPrivateFloat(gauntlet, "damageAtStart", 0f);
                        AdvanceStepUntilEnded(gauntlet);
                        if (i < 3) nonLaunchHitsFar += enemy.HitCount;
                        else
                        {
                            launchHitsFar = enemy.HitCount;
                            launchDmgFar = enemy.TotalDamage;
                        }
                    }

                    Check(nonLaunchHitsFar == 0 && launchHitsFar == 1,
                        $"[Runtime][{aimLabel}] 110px 적중 횟수 nonLaunch={nonLaunchHitsFar}, launch={launchHitsFar} (기대 0, 1)", failures);
                    float expectedDmgFar = damageAtStart * 3.0f;
                    Check(Mathf.Abs(launchDmgFar - expectedDmgFar) <= FloatTolerance * 10f,
                        $"[Runtime][{aimLabel}] 110px Launch 피해={launchDmgFar:F3} (기대 {expectedDmgFar:F3}, 비율 3.0)", failures);
                }

                VerifySpecialAttacks(root, playerCombat, gauntlet, enemyObj, enemy, cleanupObjects, failures, notes);

                // 2) 범위 배율 1.0 및 1.5에서 Launch 12틱 거리 = reach * 배율 (0도, 180도) 및 회복 후 크기 1 복귀 검증
                float[] rangeMults = { 1f, 1.5f };
                foreach (float mult in rangeMults)
                {
                    playerManager.currentPlayerData.projectileSizeMultiplier = mult;
                    foreach (Vector2 dir in aimDirs)
                    {
                        string aimLabel = dir.x > 0f ? "0도" : "180도";
                        SetPrivateField(gauntlet, "nextStepIndex", 3); // Launch
                        gauntlet.Attack(dir);
                        AdvanceStepToTick(gauntlet, 12);
                        InvokeMethod(gauntlet, "DrawWeapon");

                        SpriteRenderer bodyRenderer = GetPrivateField<SpriteRenderer>(gauntlet, "bodyRenderer");
                        Check(bodyRenderer != null && bodyRenderer.enabled,
                            $"[Runtime][범위 {mult:F1}][{aimLabel}] Launch 12틱 bodyRenderer 비활성", failures);
                        if (bodyRenderer != null)
                        {
                            Vector2 handPos = root.transform.position;
                            float dist = Vector2.Distance(handPos, bodyRenderer.transform.position);
                            float expectedDist = LaunchMotion[12].reach / PixelsPerUnit * mult;
                            Check(Mathf.Abs(dist - expectedDist) <= 0.02f,
                                $"[Runtime][범위 {mult:F1}][{aimLabel}] Launch 12틱 거리={dist:F3} (기대 {expectedDist:F3})", failures);
                        }

                        AdvanceStepUntilEnded(gauntlet);
                        SetPrivateField(gauntlet, "recoverElapsed", 0.2f);
                        InvokeMethod(gauntlet, "DrawWeapon");
                        float recoveredSize = GetPrivateFloat(gauntlet, "shownSize", -1f);
                        Check(Mathf.Abs(recoveredSize - 1f) <= FloatTolerance &&
                              Mathf.Abs(gauntlet.transform.localScale.x - 1f) <= FloatTolerance,
                            $"[Runtime][범위 {mult:F1}][{aimLabel}] 회복 후 크기 복귀 실패 (shownSize={recoveredSize:F3}, scaleX={gauntlet.transform.localScale.x:F3})",
                            failures);
                    }
                }
                playerManager.currentPlayerData.projectileSizeMultiplier = 1f;

                // 3) 일반 등급 Barrage side 0.6배 및 다음 동작 첫 틱 중복 곱셈 없음 검증
                SetPrivateField(gauntlet, "nextStepIndex", 2); // Barrage
                gauntlet.Attack(Vector2.right);
                AdvanceStepToTick(gauntlet, 3);
                InvokeMethod(gauntlet, "DrawWeapon");
                ComboMeleeWeapon.Pose barragePose3 = GetPrivateValue<ComboMeleeWeapon.Pose>(gauntlet, "shownPose");
                float expectedBarrageSide3 = BarrageMotion[3].side * BarrageRaritySideScale[0];
                Check(Mathf.Abs(barragePose3.side - expectedBarrageSide3) <= FloatTolerance * 10f,
                    $"[Runtime][Barrage] 일반 3틱 side={barragePose3.side:F3} (기대 {expectedBarrageSide3:F3})", failures);

                AdvanceStepUntilEnded(gauntlet);
                float expectedBarrageEndSide = BarrageMotion[BarrageMotion.Length - 1].side * BarrageRaritySideScale[0];
                ComboMeleeWeapon.Pose barrageEndPose = GetPrivateValue<ComboMeleeWeapon.Pose>(gauntlet, "shownPose");
                Check(Mathf.Abs(barrageEndPose.side - expectedBarrageEndSide) <= FloatTolerance * 10f,
                    $"[Runtime][Barrage] 일반 종료 side={barrageEndPose.side:F3} (기대 {expectedBarrageEndSide:F3})", failures);

                // 다음 동작(raritySideScale=0.6인 Barrage 재시작) 첫 틱 progress=0에서 stepStartPose.side가 두 번 곱해지지 않아야 함
                SetPrivateField(gauntlet, "nextStepIndex", 2);
                gauntlet.Attack(Vector2.right);
                InvokeMethod(gauntlet, "AdvanceStep", 0f);
                SetPrivateField(gauntlet, "stepTime", 0f);
                InvokeMethod(gauntlet, "DrawWeapon");
                ComboMeleeWeapon.Pose nextStartPose = GetPrivateValue<ComboMeleeWeapon.Pose>(gauntlet, "shownPose");
                Check(Mathf.Abs(nextStartPose.side - expectedBarrageEndSide) <= FloatTolerance * 10f,
                    $"[Runtime][Barrage->Barrage] 첫 틱 시작 side={nextStartPose.side:F3} (기대 {expectedBarrageEndSide:F3}, 중복 곱셈 여부)", failures);
                AdvanceStepUntilEnded(gauntlet);

                // 4) 잔상이 해당 등급(Epic)의 속성 없는 그림을 쓰는지 검증
                AfterimageSetBonusEffect tier6 = afterimageSet.bonusModules != null && afterimageSet.bonusModules.Count >= 3
                    ? afterimageSet.bonusModules[2].effects?.OfType<AfterimageSetBonusEffect>().FirstOrDefault()
                    : null;
                Check(tier6 != null, "[Runtime] AfterimageSet 6세트 효과 로드 실패", failures);
                if (tier6 != null)
                {
                    WeaponData epicFireClone = Object.Instantiate(gauntletData);
                    epicFireClone.hideFlags = HideFlags.HideAndDontSave;
                    epicFireClone.ApplyRarityStats(Rarity.Epic);
                    epicFireClone.traits = new List<EquipmentTrait> { EquipmentTrait.Fire };
                    cleanupObjects.Add(epicFireClone);

                    tier6.ApplyEffect(playerManager, 1);
                    try
                    {
                        EquipWeaponSafe(playerCombat, epicFireClone);
                        gauntlet = playerCombat.currentWeapon as ComboMeleeWeapon;
                        SetPrivateField(gauntlet, "swingSounds", Array.Empty<ComboMeleeWeapon.SoundSet>());

                        // 1타(Jab) 후 2타(Cross, 6세트 기준 2회차 -> 잔상 예약)
                        gauntlet.Attack(Vector2.right);
                        AdvanceStepUntilEnded(gauntlet);
                        gauntlet.ClearAfterimages();

                        gauntlet.Attack(Vector2.right);
                        AdvanceStepUntilEnded(gauntlet);

                        // 0.2초 지연 + Cross 이펙트 틱(2) 이상 진행하여 잔상 비주얼 생성 확인
                        Sprite expectedEpicJab0 = attackSheets[3].TryGetValue("GauntletAttack_Epic_Jab_0", out Sprite ep) ? ep : null;
                        Sprite observedAfterimageSprite = null;
                        for (int f = 0; f < 45 && observedAfterimageSprite == null; f++)
                        {
                            gauntlet.StepAfterimages(1f / 60f);
                            IList visuals = GetPrivateField<IList>(gauntlet, "afterimageVisuals");
                            if (visuals != null)
                            {
                                foreach (object visual in visuals)
                                {
                                    Sprite[] vFrames = GetPrivateField<Sprite[]>(visual, "frames");
                                    if (vFrames != null && vFrames.Length > 0 && vFrames[0] != null)
                                    {
                                        observedAfterimageSprite = vFrames[0];
                                        break;
                                    }
                                }
                            }
                        }

                        Check(expectedEpicJab0 != null && observedAfterimageSprite == expectedEpicJab0,
                            $"[Runtime][잔상] Epic+Fire 잔상 첫 그림={observedAfterimageSprite?.name ?? "null"} (기대 {expectedEpicJab0?.name ?? "null"})",
                            failures);
                    }
                    finally
                    {
                        tier6.RemoveEffect(playerManager, 1);
                    }
                }

                gauntlet = CaptureSpecialAttacks(root, playerCombat, gauntletData, cleanupObjects, failures) ?? gauntlet;

                notes.Add("Runtime: 0/180도 60px(12타·8.15)·110px(1타·3.0), 범위 1.0/1.5 Launch 12틱·회복, Barrage 0.6배·중복없음, Epic 잔상 무속성 확인");
            }
            finally
            {
                if (gauntlet != null)
                {
                    InvokeMethodIfExists(gauntlet, "OnDisable");
                    InvokeMethodIfExists(gauntlet, "OnDestroy");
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

        /// <summary>대시 원투 2타, 끝까지 모은 레이저의 관통·벽 막힘·부분 충전, 모으는 동안의 그림을 확인합니다.</summary>
        private static void VerifySpecialAttacks(GameObject root, PlayerCombat playerCombat, ComboMeleeWeapon gauntlet,
            GameObject enemyObj, DummyTarget enemy, List<Object> cleanupObjects, List<string> failures, List<string> notes)
        {
            ComboMeleeWeapon.Step dash = GetPrivateField<ComboMeleeWeapon.Step>(gauntlet, "dashStep");
            ComboMeleeWeapon.ChargedAttack charged = GetPrivateField<ComboMeleeWeapon.ChargedAttack>(gauntlet, "chargedAttack");
            foreach (Vector2 dir in new[] { Vector2.right, Vector2.left, Vector2.up })
            {
                enemyObj.transform.position = root.transform.position + (Vector3)(dir * (60f / PixelsPerUnit));
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                // 앞서 쏜 차징의 배율을 지웁니다. 게임에서는 공격할 때마다 PlayerCombat이 지웁니다.
                gauntlet.ResetGenericChargeMultiplier();
                InvokeMethod(gauntlet, "BeginStep", dash, dir);
                float dashDamage = GetPrivateFloat(gauntlet, "damageAtStart", 0f);
                AdvanceStepUntilEnded(gauntlet);
                Check(enemy.HitCount == 2 && Mathf.Abs(enemy.TotalDamage - dashDamage * (OneTwoFirstRatio + OneTwoSecondRatio)) <= 0.01f,
                    $"[Runtime][원투][{dir}] 적중={enemy.HitCount}, 피해={enemy.TotalDamage:F2} (기대 2, {dashDamage * 1.9f:F2})", failures);

                // 레이저는 화면 끝 가까이(8칸)까지 한 번만 맞힙니다.
                enemyObj.transform.position = root.transform.position + (Vector3)(dir * (dir == Vector2.up ? 4f : 8f));
                Physics2D.SyncTransforms();
                enemy.ResetStats();
                gauntlet.AttackWithGenericCharge(dir, default, 1f);
                string chargedName = GetPrivateField<ComboMeleeWeapon.Step>(gauntlet, "currentStep")?.name;
                float chargedDamage = GetPrivateFloat(gauntlet, "damageAtStart", 0f);
                AdvanceStepUntilEnded(gauntlet);
                Check(chargedName == "Charged" && enemy.HitCount == 1 && Mathf.Abs(chargedDamage - dashDamage * 2f) <= 0.01f &&
                    Mathf.Abs(enemy.TotalDamage - chargedDamage * ChargedDamageRatio) <= 0.01f,
                    $"[Runtime][레이저][{dir}] 동작={chargedName}, 적중={enemy.HitCount}, 피해={enemy.TotalDamage:F2} (기대 Charged, 1, {dashDamage * 2f * ChargedDamageRatio:F2})", failures);
            }

            // 덜 모으면 원래 콤보가 나갑니다.
            SetPrivateField(gauntlet, "nextStepIndex", 0);
            gauntlet.AttackWithGenericCharge(Vector2.right, default, 0.6f);
            string partial = GetPrivateField<ComboMeleeWeapon.Step>(gauntlet, "currentStep")?.name;
            Check(partial == "Jab", $"[Runtime][레이저] 부분 충전 동작={partial} (기대 Jab)", failures);
            AdvanceStepUntilEnded(gauntlet);

            // 벽 뒤의 적은 맞지 않습니다.
            GameObject wall = new GameObject("GauntletDummyWall") { hideFlags = HideFlags.HideAndDontSave, layer = LayerMask.NameToLayer("Wall") };
            cleanupObjects.Add(wall);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 6f);
            wall.transform.position = root.transform.position + new Vector3(5f, 0f, 0f);
            enemyObj.transform.position = root.transform.position + new Vector3(8f, 0f, 0f);
            Physics2D.SyncTransforms();
            enemy.ResetStats();
            gauntlet.AttackWithGenericCharge(Vector2.right, default, 1f);
            AdvanceStepUntilEnded(gauntlet);
            Check(enemy.HitCount == 0, $"[Runtime][레이저] 벽 뒤 적중={enemy.HitCount} (기대 0)", failures);
            Object.DestroyImmediate(wall);
            enemyObj.transform.position = root.transform.position + new Vector3(50f, 0f, 0f);
            Physics2D.SyncTransforms();

            // 모으는 동안에는 빛이 모이고, 최대가 되면 떨립니다.
            SetPrivateField(playerCombat, "isGenericCharging", true);
            SetPrivateField(playerCombat, "genericChargeTime", 0.3f);
            DrawFrame(gauntlet);
            DrawFrame(gauntlet);
            Vector2 calm = GetPrivateValue<Vector2>(gauntlet, "chargeShake");
            SpriteRenderer glow = GetPrivateField<SpriteRenderer>(gauntlet, "chargeGlowRenderer");
            SpriteRenderer gather = GetPrivateField<SpriteRenderer>(gauntlet, "chargeGatherRenderer");
            Check(calm == Vector2.zero && glow != null && glow.enabled && gather != null && gather.enabled,
                $"[Runtime][모으기] 그림 또는 떨림 오류 (shake={calm})", failures);
            SetPrivateField(playerCombat, "genericChargeTime", 100f);
            DrawFrame(gauntlet);
            DrawFrame(gauntlet);
            Check(GetPrivateValue<Vector2>(gauntlet, "chargeShake") != Vector2.zero, "[Runtime][모으기] 최대에서 떨리지 않음", failures);
            SetPrivateField(playerCombat, "isGenericCharging", false);
            SetPrivateField(playerCombat, "genericChargeTime", 0f);

            // 발사 화면을 틱별로 저장하고, 끝난 뒤 모든 그림이 꺼지는지 봅니다.
            gauntlet.AttackWithGenericCharge(Vector2.right, default, 1f);
            for (int tick = 0; tick < 40; tick++)
            {
                if (GetPrivateField<object>(gauntlet, "currentStep") != null) InvokeMethod(gauntlet, "AdvanceStep", 1f / 30f);
                DrawFrame(gauntlet);
            }
            bool anyShown = root.GetComponentsInChildren<SpriteRenderer>(true).Any(item =>
                item.enabled && (item.name.StartsWith("Beam") || item.name.StartsWith("Charge")));
            Check(!anyShown, "[Runtime][레이저] 끝난 뒤에도 그림이 남아 있음", failures);

            notes.Add("Runtime: 대시 원투 2타·1.9배, 레이저 8칸 1타·5.0배(끝까지 모음), 부분 충전은 콤보, 벽 막힘, 모으기 빛·떨림 확인");
        }

        /// <summary>엔진에서 실제로 그려지는 모습을 눈으로 볼 수 있게 저장합니다. 앞선 검사의 이펙트가 없는 자리에서 찍습니다.</summary>
        private static ComboMeleeWeapon CaptureSpecialAttacks(GameObject root, PlayerCombat playerCombat, WeaponData gauntletData,
            List<Object> cleanupObjects, List<string> failures)
        {
            ComboMeleeWeapon weapon = null;
            (Rarity rarity, EquipmentTrait element, Vector2 aim, string label)[] shots =
            {
                (Rarity.Legendary, EquipmentTrait.None, Vector2.right, "legendary"),
                (Rarity.Epic, EquipmentTrait.Lightning, new Vector2(-1f, 0.5f), "epic-lightning")
            };
            for (int i = 0; i < shots.Length; i++)
            {
                WeaponData data = Object.Instantiate(gauntletData);
                data.hideFlags = HideFlags.HideAndDontSave;
                cleanupObjects.Add(data);
                data.ApplyRarityStats(shots[i].rarity);
                data.traits = shots[i].element == EquipmentTrait.None
                    ? new List<EquipmentTrait>() : new List<EquipmentTrait> { shots[i].element };
                root.transform.position = new Vector3(1000f, 500f * (i + 1), 0f);
                Physics2D.SyncTransforms();
                // 편집 모드에서는 OnDestroy가 불리지 않으므로 이전 무기의 그림을 직접 치웁니다.
                if (playerCombat.currentWeapon != null)
                {
                    InvokeMethodIfExists(playerCombat.currentWeapon, "OnDisable");
                    InvokeMethodIfExists(playerCombat.currentWeapon, "OnDestroy");
                }
                EquipWeaponSafe(playerCombat, data);
                weapon = playerCombat.currentWeapon as ComboMeleeWeapon;
                SetPrivateField(weapon, "swingSounds", Array.Empty<ComboMeleeWeapon.SoundSet>());

                SetPrivateField(playerCombat, "isGenericCharging", true);
                SetPrivateField(playerCombat, "genericChargeTime", 0.4f);
                for (int frame = 0; frame < 5; frame++) DrawFrame(weapon);
                SaveSpecialCapture(root, shots[i].label + "-charge-half", failures);
                SetPrivateField(playerCombat, "genericChargeTime", 100f);
                for (int frame = 0; frame < 4; frame++) DrawFrame(weapon);
                SaveSpecialCapture(root, shots[i].label + "-charge-full", failures);
                SetPrivateField(playerCombat, "isGenericCharging", false);
                SetPrivateField(playerCombat, "genericChargeTime", 0f);

                weapon.AttackWithGenericCharge(shots[i].aim, default, 1f);
                for (int tick = 0; tick < 40; tick++)
                {
                    if (GetPrivateField<object>(weapon, "currentStep") != null) InvokeMethod(weapon, "AdvanceStep", 1f / 30f);
                    DrawFrame(weapon);
                    if (tick == 1 || tick == 2 || tick == 4 || tick == 8 || tick == 14)
                        SaveSpecialCapture(root, $"{shots[i].label}-beam-{tick}", failures);
                }

                InvokeMethod(weapon, "BeginStep", GetPrivateField<ComboMeleeWeapon.Step>(weapon, "dashStep"), shots[i].aim);
                for (int tick = 0; tick < 24; tick++)
                {
                    if (GetPrivateField<object>(weapon, "currentStep") != null) InvokeMethod(weapon, "AdvanceStep", 1f / 30f);
                    InvokeMethod(weapon, "DrawWeapon");
                    InvokeMethod(weapon, "DrawStabEffects", 1f / 30f);
                    if (tick == 2 || tick == 8) SaveSpecialCapture(root, $"{shots[i].label}-onetwo-{tick}", failures);
                }
            }
            return weapon;
        }

        private static void DrawFrame(ComboMeleeWeapon weapon)
        {
            InvokeMethod(weapon, "UpdateChargeState", 1f / 30f);
            InvokeMethod(weapon, "DrawWeapon");
            InvokeMethod(weapon, "DrawChargedAttack", 1f / 30f, 1f / 30f);
        }

        /// <summary>게임과 같은 카메라 크기로 현재 모습을 그림 파일로 남깁니다.</summary>
        private static void SaveSpecialCapture(GameObject root, string name, List<string> failures)
        {
            GameObject cameraObj = new GameObject("GauntletCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture target = new RenderTexture(1280, 720, 24);
            Texture2D image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            // 빛이 없는 곳에서도 보이도록 캡처하는 동안만 조명을 받지 않는 재질을 씁니다.
            Material unlit = new Material(Shader.Find("Sprites/Default"));
            SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
            Material[] materials = renderers.Select(item => item.sharedMaterial).ToArray();
            try
            {
                foreach (SpriteRenderer item in renderers) item.sharedMaterial = unlit;
                Camera camera = cameraObj.AddComponent<Camera>();
                camera.transform.position = root.transform.position + new Vector3(0f, 0f, -10f);
                camera.orthographic = true;
                camera.orthographicSize = 4.94f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(58, 70, 62, 255);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                image.Apply();
                File.WriteAllBytes($"{OutputDir}/capture-{name}.png", image.EncodeToPNG());
                Check(image.GetPixels32().Any(pixel => pixel.r > 150 || pixel.b > 150), $"[캡처] {name} 화면이 비어 있음", failures);
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = materials[i];
                RenderTexture.active = previous;
                Object.DestroyImmediate(cameraObj);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(unlit);
                target.Release();
                Object.DestroyImmediate(target);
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

                Check(!GetPrivateBool(combo, "scaleWithRange", false), $"[기존 근접] {name}.scaleWithRange=true", failures);
                Check(Mathf.Abs(GetPrivateFloat(combo, "idleFloat", 0f)) <= FloatTolerance,
                    $"[기존 근접] {name}.idleFloat != 0", failures);
                ComboMeleeWeapon.Pose idle = GetPrivateValue<ComboMeleeWeapon.Pose>(combo, "idlePose");
                Check(Mathf.Abs(idle.side) <= FloatTolerance, $"[기존 근접] {name}.idlePose.side={idle.side}", failures);

                ComboMeleeWeapon.ChargedAttack charged = GetPrivateField<ComboMeleeWeapon.ChargedAttack>(combo, "chargedAttack");
                Check(charged?.step?.poses == null || charged.step.poses.Length == 0, $"[기존 근접] {name}.chargedAttack 비어 있지 않음", failures);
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
            Check(step.raritySideScale == null || step.raritySideScale.Length == 0,
                $"[기존 근접] {weaponName}.{label}.raritySideScale 비어 있지 않음", failures);
            if (step.poses != null)
            {
                for (int i = 0; i < step.poses.Length; i++)
                {
                    if (Mathf.Abs(step.poses[i].side) > FloatTolerance)
                    {
                        failures.Add($"[기존 근접] {weaponName}.{label}.poses[{i}].side={step.poses[i].side}");
                    }
                }
            }
            if (step.effects != null)
            {
                for (int i = 0; i < step.effects.Length; i++)
                {
                    if (step.effects[i] != null && step.effects[i].rarityFrames != null && step.effects[i].rarityFrames.Length > 0)
                    {
                        failures.Add($"[기존 근접] {weaponName}.{label}.effects[{i}].rarityFrames 비어 있지 않음");
                    }
                }
            }
            if (step.hits != null)
            {
                for (int i = 0; i < step.hits.Length; i++)
                {
                    if (step.hits[i] != null && step.hits[i].hitEffectRarityFrames != null && step.hits[i].hitEffectRarityFrames.Length > 0)
                    {
                        failures.Add($"[기존 근접] {weaponName}.{label}.hits[{i}].hitEffectRarityFrames 비어 있지 않음");
                    }
                }
            }
        }

        private static void AdvanceStepUntilEnded(ComboMeleeWeapon weapon)
        {
            float dt = 1f / 30f;
            for (int guard = 0; guard < 120; guard++)
            {
                if (GetPrivateField<object>(weapon, "currentStep") == null) break;
                InvokeMethod(weapon, "AdvanceStep", dt);
            }
        }

        private static void AdvanceStepToTick(ComboMeleeWeapon weapon, int targetTick)
        {
            float dt = 1f / 30f;
            for (int guard = 0; guard <= targetTick + 2; guard++)
            {
                if (GetPrivateField<object>(weapon, "currentStep") == null) break;
                int processed = GetPrivateInt(weapon, "processedTick", -1);
                if (processed >= targetTick) break;
                InvokeMethod(weapon, "AdvanceStep", dt);
            }
            // 해당 틱의 보간이 완료(progress = 1)되도록 stepTime을 틱 중앙으로 맞춥니다.
            SetPrivateField(weapon, "stepTime", (targetTick + 0.5f) / 30f);
        }

        private static void EquipWeaponSafe(PlayerCombat playerCombat, WeaponData weaponData)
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

        private static bool GetPrivateBool(object target, string fieldName, bool fallback)
        {
            if (target == null) return fallback;
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(bool)) return (bool)field.GetValue(target);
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

        private static T GetPrivateValue<T>(object target, string fieldName) where T : struct
        {
            Type type = target.GetType();
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null && field.FieldType == typeof(T)) return (T)field.GetValue(target);
                type = type.BaseType;
            }
            throw new InvalidOperationException($"필드를 찾지 못했습니다: {target.GetType().Name}.{fieldName}");
        }

        private static object InvokeMethod(object target, string methodName, params object[] args)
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

        private static void InvokeMethodIfExists(object target, string methodName, params object[] args)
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

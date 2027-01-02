using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ValkyrieStage2Setup
    {
        public const string WeaponDataPath = ValkyrieWeaponSetup.DataPath;
        public const string WeaponPrefabPath = ValkyrieWeaponSetup.WeaponPrefabPath;
        public const string MuzzlePrefabPath = ValkyrieWeaponSetup.MuzzlePrefabPath;

        public const string BombBotPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieBombBot.prefab";
        public const string BombExplosionPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieBombBotExplosion.prefab";
        public const string ShieldVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieShield.prefab";
        public const string LaserVfxPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieLaser.prefab";

        public const string ThrusterRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneThruster.asset";
        public const string BombBayRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneBombBay.asset";
        public const string ShieldCoreRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneShieldCore.asset";
        public const string FocusCrystalRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneFocusCrystal.asset";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie";
        private const string RelicIconFolder = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Valkyrie";

        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string RareRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Rare_Relic.asset";
        private const string EpicRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset";
        private const string ShieldBarSpritePath = "Assets/Nytherion/Art/UI/HUD/ShieldBarFill.png";
        private const string BubbleShieldHitPrefabPath = "Assets/Prefabs/Gameplay/Skills/BubbleShieldHit.prefab";
        private const string BubbleShieldImpactSoundPath = "Assets/Nytherion/Audio/Skills/BubbleShield_Impact.wav";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly float[] ExplosionFrameDurations =
        {
            0.055f, 0.055f, 0.055f, 0.055f, 0.055f,
            0.055f, 0.055f, 0.055f, 0.055f, 0.055f
        };

        [MenuItem("Tools/Nytherion/Valkyrie/06단계 레이저 발사부 및 수렴거리 반영")]
        public static void ApplyStep06UpdatesOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("06단계 반영은 편집 모드에서 실행해 주세요.");
            }

            // 1. Valkyrie_Laser_Muzzle.png 48x48 x 7프레임 재슬라이스 (GUID 보존)
            Sprite[] laserMuzzleFrames = ImportSheet(
                $"{VfxSpriteFolder}/Valkyrie_Laser_Muzzle.png",
                new Vector2Int(48, 48),
                CenterPivot,
                false);
            if (laserMuzzleFrames.Length != 7)
            {
                throw new InvalidOperationException($"Valkyrie_Laser_Muzzle 프레임 수 불일치: {laserMuzzleFrames.Length} != 7");
            }

            // 2. ValkyrieLaser.prefab 갱신 (SortingGroup, 내부 순서, 7프레임, 빔 시작 오프셋만 반영)
            GameObject laserContents = PrefabUtility.LoadPrefabContents(LaserVfxPrefabPath);
            try
            {
                SortingGroup group = EnsureComponent<SortingGroup>(laserContents);
                Transform beamT = laserContents.transform.Find("Beam");
                Transform impactT = laserContents.transform.Find("Impact");
                Transform muzzleT = laserContents.transform.Find("Muzzle");
                Transform chargeT = laserContents.transform.Find("Charge");
                if (beamT != null && beamT.TryGetComponent(out SpriteRenderer beamSr)) beamSr.sortingOrder = 0;
                if (impactT != null && impactT.TryGetComponent(out SpriteRenderer impactSr)) impactSr.sortingOrder = 1;
                if (muzzleT != null && muzzleT.TryGetComponent(out SpriteRenderer muzzleSr))
                {
                    muzzleSr.sprite = laserMuzzleFrames[0];
                    muzzleSr.sortingOrder = 2;
                }
                if (chargeT != null && chargeT.TryGetComponent(out SpriteRenderer chargeSr)) chargeSr.sortingOrder = 2;

                ValkyrieLaser laser = laserContents.GetComponent<ValkyrieLaser>();
                if (laser == null)
                {
                    throw new InvalidOperationException("ValkyrieLaser.prefab에서 ValkyrieLaser 컴포넌트를 찾을 수 없습니다.");
                }

                SerializedObject so = new SerializedObject(laser);
                so.FindProperty("sortingGroup").objectReferenceValue = group;
                SetObjectArray(so.FindProperty("muzzleFrames"), laserMuzzleFrames);
                so.FindProperty("beamVisualStartOffset").floatValue = 0.25f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(laserContents, LaserVfxPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("ValkyrieLaser.prefab 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(laserContents);
            }

            // 3. Valkyrie.prefab에 shotConvergeDistance 기본값(36f >= 사거리 32유닛)만 기록 (다른 필드 무변경)
            GameObject weaponContents = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                ValkyrieWeapon weapon = weaponContents.GetComponent<ValkyrieWeapon>();
                if (weapon == null)
                {
                    throw new InvalidOperationException("Valkyrie.prefab에서 ValkyrieWeapon 컴포넌트를 찾을 수 없습니다.");
                }

                SerializedObject so = new SerializedObject(weapon);
                so.FindProperty("shotConvergeDistance").floatValue = 36f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(weaponContents, WeaponPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("Valkyrie.prefab 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(weaponContents);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 06단계 반영 완료: Valkyrie_Laser_Muzzle 7프레임, ValkyrieLaser SortingGroup·내부순서·0.25f 오프셋, Valkyrie shotConvergeDistance=36f\n";
            Debug.Log("[ValkyrieStage2Setup] " + summary);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/8방향 시트 임포트 및 프리팹 배열 연결")]
        public static void ImportAndBindDir8Only()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("8방향 시트 임포트와 프리팹 연결은 편집 모드에서 실행해 주세요.");
            }

            // 새 22장 시트만 임포트 (96x96, 32PPU, Point, Uncompressed, BodyPivot)
            Sprite[] backDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] backUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] frontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] frontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            Sprite[] boostBackDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostBackUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            Sprite[] flameDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] flameUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            Sprite[] glowBaseBackDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseBackUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            Sprite[] dashGhostBaseDown = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBaseUp = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostDown = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostUp = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            if (backDown.Length != 5 || backUp.Length != 5 || frontDown.Length != 5 || frontUp.Length != 5 ||
                boostBackDown.Length != 5 || boostBackUp.Length != 5 || boostFrontDown.Length != 5 || boostFrontUp.Length != 5 ||
                flameDown.Length != 18 || flameUp.Length != 18 ||
                glowBaseBackDown.Length != 5 || glowBaseBackUp.Length != 5 || glowBaseFrontDown.Length != 5 || glowBaseFrontUp.Length != 5 ||
                glowBoostBackDown.Length != 5 || glowBoostBackUp.Length != 5 || glowBoostFrontDown.Length != 5 || glowBoostFrontUp.Length != 5 ||
                dashGhostBaseDown.Length != 5 || dashGhostBaseUp.Length != 5 || dashGhostBoostDown.Length != 5 || dashGhostBoostUp.Length != 5)
            {
                throw new InvalidOperationException("8방향 신규 시트 22장 프레임 수 불일치");
            }

            // 기존 프리팹의 다른 값·자식·DB·가챠·유물/무기 에셋·씬은 건드리지 않고 새 배열 22개만 연결합니다.
            GameObject contents = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                ValkyrieWeapon weapon = contents.GetComponent<ValkyrieWeapon>();
                if (weapon == null)
                {
                    throw new InvalidOperationException("Valkyrie.prefab에서 ValkyrieWeapon 컴포넌트를 찾을 수 없습니다.");
                }

                SerializedObject so = new SerializedObject(weapon);
                SetObjectArray(so.FindProperty("backDownFrames"), backDown);
                SetObjectArray(so.FindProperty("backUpFrames"), backUp);
                SetObjectArray(so.FindProperty("frontDownFrames"), frontDown);
                SetObjectArray(so.FindProperty("frontUpFrames"), frontUp);
                SetObjectArray(so.FindProperty("boostBackDownFrames"), boostBackDown);
                SetObjectArray(so.FindProperty("boostBackUpFrames"), boostBackUp);
                SetObjectArray(so.FindProperty("boostFrontDownFrames"), boostFrontDown);
                SetObjectArray(so.FindProperty("boostFrontUpFrames"), boostFrontUp);
                SetObjectArray(so.FindProperty("flameDownFrames"), flameDown);
                SetObjectArray(so.FindProperty("flameUpFrames"), flameUp);
                SetObjectArray(so.FindProperty("shieldGlowBaseBackDownFrames"), glowBaseBackDown);
                SetObjectArray(so.FindProperty("shieldGlowBaseBackUpFrames"), glowBaseBackUp);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontDownFrames"), glowBaseFrontDown);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontUpFrames"), glowBaseFrontUp);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackDownFrames"), glowBoostBackDown);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackUpFrames"), glowBoostBackUp);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontDownFrames"), glowBoostFrontDown);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontUpFrames"), glowBoostFrontUp);
                SetObjectArray(so.FindProperty("dashGhostBaseDownFrames"), dashGhostBaseDown);
                SetObjectArray(so.FindProperty("dashGhostBaseUpFrames"), dashGhostBaseUp);
                SetObjectArray(so.FindProperty("dashGhostBoostDownFrames"), dashGhostBoostDown);
                SetObjectArray(so.FindProperty("dashGhostBoostUpFrames"), dashGhostBoostUp);
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, WeaponPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("Valkyrie.prefab 8방향 배열 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 발키리 8방향 신규 시트 22장 임포트 및 Valkyrie.prefab 배열 연결 완료 (기존 값·에셋·씬 무변경)\n";
            Debug.Log("[ValkyrieStage2Setup] " + summary);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/2단계 유물 및 연출 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("발키리 2단계 에셋은 편집 모드에서 생성해 주세요.");
            }

            EnsureFolder(AnimationFolder);
            EnsureFolder("Assets/Prefabs/Gameplay/Combat/VFX");
            EnsureFolder("Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility");

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO rareRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RareRelicPoolPath);
            GachaPoolSO epicRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicPoolPath);
            if (spriteMaterial == null || relicDatabase == null || rareRelicPool == null || epicRelicPool == null)
            {
                throw new InvalidOperationException("Sprites-Default, RelicDatabase 또는 Rare/Epic 유물 가챠 풀을 찾을 수 없습니다.");
            }

            string[] originalRelicDbLines = File.ReadAllLines(RelicDatabasePath);
            string[] originalRarePoolLines = File.ReadAllLines(RareRelicPoolPath);
            string[] originalEpicPoolLines = File.ReadAllLines(EpicRelicPoolPath);

            // 1. A3 대시 이펙트 (2차 확정본: DashBurst 128x96 x 6, DashGhost 96x96 x 5)
            Sprite[] dashBurstBase = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashBurst_Base.png", new Vector2Int(128, 96), CenterPivot, false);
            Sprite[] dashBurstBoost = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashBurst_Boost.png", new Vector2Int(128, 96), CenterPivot, false);
            Sprite[] dashGhostBaseDown = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBaseDownRight = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBaseRight = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBaseUpRight = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBaseUp = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostDown = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostDownRight = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostRight = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostUpRight = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] dashGhostBoostUp = ImportSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            // 2. B1 추진기 몸체(Boost 96x96 x 5) 및 불꽃(Flame 96x96 x 18)
            Sprite[] boostBackDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostBackDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostBackRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostBackUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostBackUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] boostFrontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            Sprite[] flameDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] flameDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] flameRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] flameUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] flameUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            // 3. B2 폭탄 로봇(32x32 x 29) 및 폭발(80x80 x 10)
            Sprite[] bombBotFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_BombBot.png", new Vector2Int(32, 32), CenterPivot, false);
            Sprite[] bombExplosionFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_BombBot_Explosion.png", new Vector2Int(80, 80), CenterPivot, false);

            // 4. B3 보호막(128x128 x 23) 및 몸체 글로우 20시트(96x96 x 5)
            Sprite[] shieldNormalFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Shield_Normal.png", new Vector2Int(128, 128), CenterPivot, false);
            Sprite[] shieldBoostFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Shield_Boost.png", new Vector2Int(128, 128), CenterPivot, false);

            Sprite[] glowBaseBackDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseBackDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseBackRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseBackUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseBackUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBaseFrontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostBackUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Up.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Down.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_DownRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Right.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_UpRight.png", new Vector2Int(96, 96), BodyPivot, false);
            Sprite[] glowBoostFrontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Up.png", new Vector2Int(96, 96), BodyPivot, false);

            // 5. B4 집속 수정 레이저 (Charge 48x48 x 8, Beam 32x24 x 9 FullRect, Muzzle 48x48 x 7, Impact 64x64 x 6)
            Sprite[] laserChargeFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Charge.png", new Vector2Int(48, 48), CenterPivot, false);
            Sprite[] laserBeamFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Beam.png", new Vector2Int(32, 24), CenterPivot, forceFullRect: true);
            Sprite[] laserMuzzleFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Muzzle.png", new Vector2Int(48, 48), CenterPivot, false);
            Sprite[] laserImpactFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Impact.png", new Vector2Int(64, 64), CenterPivot, false);

            // 6. 유물 아이콘 4종 (32x32 Single, 32PPU/Point/Uncompressed)
            Sprite thrusterIcon = ImportSingle($"{RelicIconFolder}/DroneThruster.png");
            Sprite bombBayIcon = ImportSingle($"{RelicIconFolder}/DroneBombBay.png");
            Sprite shieldCoreIcon = ImportSingle($"{RelicIconFolder}/DroneShieldCore.png");
            Sprite focusCrystalIcon = ImportSingle($"{RelicIconFolder}/DroneFocusCrystal.png");

            ValidateImportedCounts(
                dashBurstBase, dashBurstBoost,
                dashGhostBaseDown, dashGhostBaseDownRight, dashGhostBaseRight, dashGhostBaseUpRight, dashGhostBaseUp,
                dashGhostBoostDown, dashGhostBoostDownRight, dashGhostBoostRight, dashGhostBoostUpRight, dashGhostBoostUp,
                boostBackDown, boostBackDownRight, boostBackRight, boostBackUpRight, boostBackUp,
                boostFrontDown, boostFrontDownRight, boostFrontRight, boostFrontUpRight, boostFrontUp,
                flameDown, flameDownRight, flameRight, flameUpRight, flameUp,
                bombBotFrames, bombExplosionFrames,
                shieldNormalFrames, shieldBoostFrames,
                glowBaseBackDown, glowBaseBackDownRight, glowBaseBackRight, glowBaseBackUpRight, glowBaseBackUp,
                glowBaseFrontDown, glowBaseFrontDownRight, glowBaseFrontRight, glowBaseFrontUpRight, glowBaseFrontUp,
                glowBoostBackDown, glowBoostBackDownRight, glowBoostBackRight, glowBoostBackUpRight, glowBoostBackUp,
                glowBoostFrontDown, glowBoostFrontDownRight, glowBoostFrontRight, glowBoostFrontUpRight, glowBoostFrontUp,
                laserChargeFrames, laserBeamFrames, laserMuzzleFrames, laserImpactFrames,
                thrusterIcon, bombBayIcon, shieldCoreIcon, focusCrystalIcon);

            // 7. 폭탄 폭발 애니메이션 및 프리팹 생성
            AnimatorController explosionController = CreateTimedAnimation(
                "ValkyrieBombBotExplosion",
                bombExplosionFrames,
                ExplosionFrameDurations,
                false,
                nameof(PooledVFXAnimationEvent.AnimationFinished));

            GameObject explosionPrefab = CreateOrUpdatePrefab(BombExplosionPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = bombExplosionFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = explosionController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "ValkyrieBombBotExplosion";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 8. 폭탄 로봇 프리팹 (물리 충돌 없음 -> 플레이어/적을 밀거나 막지 않음)
            GameObject bombBotPrefab = CreateOrUpdatePrefab(BombBotPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = bombBotFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = 2;

                ValkyrieBombBot bot = EnsureComponent<ValkyrieBombBot>(root);
                SerializedObject so = new SerializedObject(bot);
                so.FindProperty("spriteRenderer").objectReferenceValue = sr;
                SetObjectArray(so.FindProperty("frames"), bombBotFrames);
                so.FindProperty("fallFrameDuration").floatValue = 0.07f;
                so.FindProperty("landFrameDuration").floatValue = 0.06f;
                so.FindProperty("walkFrameDuration").floatValue = 0.07f;
                so.FindProperty("armFrameDuration").floatValue = 0.07f;
                so.FindProperty("idleFrameDuration").floatValue = 0.13f;
                so.FindProperty("moveSpeed").floatValue = 3.6f;
                so.FindProperty("detonationTriggerDistance").floatValue = 0.6f;
                so.FindProperty("separationRadius").floatValue = 0.55f;
                so.FindProperty("separationWeight").floatValue = 1.5f;
                so.FindProperty("obstacleCheckRadius").floatValue = 0.18f;
                so.FindProperty("stuckDurationThreshold").floatValue = 1.4f;
                so.FindProperty("stuckProgressThreshold").floatValue = 0.15f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 9. 보호막 버블 VFX 프리팹 (128x128 x 23, scale=1, 회전/반전 금지)
            GameObject shieldPrefab = CreateOrUpdatePrefab(ShieldVfxPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = shieldNormalFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.enabled = false;
                sr.sortingOrder = 6;

                ValkyrieShieldVFX vfx = EnsureComponent<ValkyrieShieldVFX>(root);
                SerializedObject so = new SerializedObject(vfx);
                so.FindProperty("spriteRenderer").objectReferenceValue = sr;
                SetObjectArray(so.FindProperty("normalFrames"), shieldNormalFrames);
                SetObjectArray(so.FindProperty("boostFrames"), shieldBoostFrames);
                so.FindProperty("spawnFrameDuration").floatValue = 0.06f;
                so.FindProperty("loopFrameDuration").floatValue = 0.11f;
                so.FindProperty("breakFrameDuration").floatValue = 0.05f;
                so.FindProperty("sortingOrderOffset").intValue = 4;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 10. 집속 수정 레이저 프리팹 (SortingGroup + Charge + Tiled Beam + Muzzle 7프레임 + Wall Impact)
            GameObject laserPrefab = CreateOrUpdatePrefab(LaserVfxPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SortingGroup laserGroup = EnsureComponent<SortingGroup>(root);

                Transform chargeT = EnsureChild(root.transform, "Charge");
                chargeT.localPosition = Vector3.zero;
                chargeT.localRotation = Quaternion.identity;
                chargeT.localScale = Vector3.one;
                SpriteRenderer chargeSr = EnsureComponent<SpriteRenderer>(chargeT.gameObject);
                chargeSr.sprite = laserChargeFrames[0];
                chargeSr.sharedMaterial = spriteMaterial;
                chargeSr.color = Color.white;
                chargeSr.sortingOrder = 2;
                chargeSr.enabled = false;

                Transform beamT = EnsureChild(root.transform, "Beam");
                beamT.localPosition = Vector3.zero;
                beamT.localRotation = Quaternion.identity;
                beamT.localScale = Vector3.one;
                SpriteRenderer beamSr = EnsureComponent<SpriteRenderer>(beamT.gameObject);
                beamSr.sprite = laserBeamFrames[0];
                beamSr.sharedMaterial = spriteMaterial;
                beamSr.color = Color.white;
                beamSr.drawMode = SpriteDrawMode.Tiled;
                beamSr.tileMode = SpriteTileMode.Continuous;
                beamSr.size = new Vector2(1f, 24f / 32f);
                beamSr.sortingOrder = 0;
                beamSr.enabled = false;

                Transform muzzleT = EnsureChild(root.transform, "Muzzle");
                muzzleT.localPosition = Vector3.zero;
                muzzleT.localRotation = Quaternion.identity;
                muzzleT.localScale = Vector3.one;
                SpriteRenderer muzzleSr = EnsureComponent<SpriteRenderer>(muzzleT.gameObject);
                muzzleSr.sprite = laserMuzzleFrames[0];
                muzzleSr.sharedMaterial = spriteMaterial;
                muzzleSr.color = Color.white;
                muzzleSr.sortingOrder = 2;
                muzzleSr.enabled = false;

                Transform impactT = EnsureChild(root.transform, "Impact");
                impactT.localPosition = Vector3.zero;
                impactT.localRotation = Quaternion.identity;
                impactT.localScale = Vector3.one;
                SpriteRenderer impactSr = EnsureComponent<SpriteRenderer>(impactT.gameObject);
                impactSr.sprite = laserImpactFrames[0];
                impactSr.sharedMaterial = spriteMaterial;
                impactSr.color = Color.white;
                impactSr.sortingOrder = 1;
                impactSr.enabled = false;

                ValkyrieLaser laser = EnsureComponent<ValkyrieLaser>(root);
                SerializedObject so = new SerializedObject(laser);
                so.FindProperty("sortingGroup").objectReferenceValue = laserGroup;
                so.FindProperty("chargeRenderer").objectReferenceValue = chargeSr;
                so.FindProperty("beamRenderer").objectReferenceValue = beamSr;
                so.FindProperty("muzzleRenderer").objectReferenceValue = muzzleSr;
                so.FindProperty("impactRenderer").objectReferenceValue = impactSr;
                SetObjectArray(so.FindProperty("chargeFrames"), laserChargeFrames);
                SetObjectArray(so.FindProperty("beamFrames"), laserBeamFrames);
                SetObjectArray(so.FindProperty("muzzleFrames"), laserMuzzleFrames);
                SetObjectArray(so.FindProperty("impactFrames"), laserImpactFrames);
                so.FindProperty("beamVisualStartOffset").floatValue = 0.25f;
                so.FindProperty("chargeFrameDuration").floatValue = 0.07f;
                so.FindProperty("beamStartFrameDuration").floatValue = 0.04f;
                so.FindProperty("beamLoopFrameDuration").floatValue = 0.06f;
                so.FindProperty("beamEndFrameDuration").floatValue = 0.05f;
                so.FindProperty("muzzleFrameDuration").floatValue = 0.06f;
                so.FindProperty("impactFrameDuration").floatValue = 0.05f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 11. 기존 Valkyrie.prefab 확장 (GUID 및 1단계 참조 보존, Flame/ShieldGlow/Boost/Dash 연결)
            UpdateValkyrieWeaponPrefab(
                spriteMaterial,
                boostBackDown, boostBackDownRight, boostBackRight, boostBackUpRight, boostBackUp,
                boostFrontDown, boostFrontDownRight, boostFrontRight, boostFrontUpRight, boostFrontUp,
                flameDown, flameDownRight, flameRight, flameUpRight, flameUp,
                glowBaseBackDown, glowBaseBackDownRight, glowBaseBackRight, glowBaseBackUpRight, glowBaseBackUp,
                glowBaseFrontDown, glowBaseFrontDownRight, glowBaseFrontRight, glowBaseFrontUpRight, glowBaseFrontUp,
                glowBoostBackDown, glowBoostBackDownRight, glowBoostBackRight, glowBoostBackUpRight, glowBoostBackUp,
                glowBoostFrontDown, glowBoostFrontDownRight, glowBoostFrontRight, glowBoostFrontUpRight, glowBoostFrontUp,
                dashBurstBase, dashBurstBoost,
                dashGhostBaseDown, dashGhostBaseDownRight, dashGhostBaseRight, dashGhostBaseUpRight, dashGhostBaseUp,
                dashGhostBoostDown, dashGhostBoostDownRight, dashGhostBoostRight, dashGhostBoostUpRight, dashGhostBoostUp);

            // 총구 화염 정렬 오프셋을 ShieldGlowFront(P+2) 위인 P+3(Shadow -2 + 5)으로 갱신
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MuzzlePrefabPath) != null)
            {
                CreateOrUpdatePrefab(MuzzlePrefabPath, root =>
                {
                    SpriteMuzzleFlashEffect flash = root.GetComponent<SpriteMuzzleFlashEffect>();
                    if (flash != null)
                    {
                        SerializedObject so = new SerializedObject(flash);
                        so.FindProperty("sortingOrderOffset").intValue = 5;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                });
            }

            // 12. 드론 유물 4종 RelicData 에셋 생성/갱신
            RelicData thrusterRelic = CreateOrUpdateThrusterRelic(thrusterIcon);
            RelicData bombBayRelic = CreateOrUpdateBombBayRelic(bombBayIcon, bombBotPrefab, explosionPrefab);
            RelicData shieldCoreRelic = CreateOrUpdateShieldCoreRelic(shieldCoreIcon, shieldPrefab);
            RelicData focusCrystalRelic = CreateOrUpdateFocusCrystalRelic(focusCrystalIcon, laserPrefab);

            // 13. RelicDatabase 및 등급별 가챠 풀 중복 없이 등록 (기존 줄 보존)
            RelicData[] allFour = { thrusterRelic, bombBayRelic, shieldCoreRelic, focusCrystalRelic };
            foreach (RelicData relic in allFour)
            {
                if (!relicDatabase.allRelics.Contains(relic))
                {
                    relicDatabase.allRelics.Add(relic);
                    EditorUtility.SetDirty(relicDatabase);
                }
            }

            RegisterInPoolIfMissing(rareRelicPool, thrusterRelic);
            RegisterInPoolIfMissing(epicRelicPool, bombBayRelic);
            RegisterInPoolIfMissing(epicRelicPool, shieldCoreRelic);
            RegisterInPoolIfMissing(epicRelicPool, focusCrystalRelic);

            AssetDatabase.SaveAssets();
            RestorePreservedLines(RelicDatabasePath, originalRelicDbLines);
            RestorePreservedLines(RareRelicPoolPath, originalRarePoolLines);
            RestorePreservedLines(EpicRelicPoolPath, originalEpicPoolLines);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 발키리 2단계 에셋·프리팹·유물 4종 생성 및 DB/가챠 풀 등록 완료\n" +
                $"Relics: {ThrusterRelicPath} (Rare), {BombBayRelicPath} (Epic), {ShieldCoreRelicPath} (Epic), {FocusCrystalRelicPath} (Epic)\n" +
                $"Prefabs: {BombBotPrefabPath}, {BombExplosionPrefabPath}, {ShieldVfxPrefabPath}, {LaserVfxPrefabPath}\n";
            Debug.Log("[ValkyrieStage2Setup] " + summary);
        }

        private static void UpdateValkyrieWeaponPrefab(
            Material spriteMaterial,
            Sprite[] boostBackDown, Sprite[] boostBackDownRight, Sprite[] boostBackRight, Sprite[] boostBackUpRight, Sprite[] boostBackUp,
            Sprite[] boostFrontDown, Sprite[] boostFrontDownRight, Sprite[] boostFrontRight, Sprite[] boostFrontUpRight, Sprite[] boostFrontUp,
            Sprite[] flameDown, Sprite[] flameDownRight, Sprite[] flameRight, Sprite[] flameUpRight, Sprite[] flameUp,
            Sprite[] glowBaseBackDown, Sprite[] glowBaseBackDownRight, Sprite[] glowBaseBackRight, Sprite[] glowBaseBackUpRight, Sprite[] glowBaseBackUp,
            Sprite[] glowBaseFrontDown, Sprite[] glowBaseFrontDownRight, Sprite[] glowBaseFrontRight, Sprite[] glowBaseFrontUpRight, Sprite[] glowBaseFrontUp,
            Sprite[] glowBoostBackDown, Sprite[] glowBoostBackDownRight, Sprite[] glowBoostBackRight, Sprite[] glowBoostBackUpRight, Sprite[] glowBoostBackUp,
            Sprite[] glowBoostFrontDown, Sprite[] glowBoostFrontDownRight, Sprite[] glowBoostFrontRight, Sprite[] glowBoostFrontUpRight, Sprite[] glowBoostFrontUp,
            Sprite[] dashBurstBase, Sprite[] dashBurstBoost,
            Sprite[] dashGhostBaseDown, Sprite[] dashGhostBaseDownRight, Sprite[] dashGhostBaseRight, Sprite[] dashGhostBaseUpRight, Sprite[] dashGhostBaseUp,
            Sprite[] dashGhostBoostDown, Sprite[] dashGhostBoostDownRight, Sprite[] dashGhostBoostRight, Sprite[] dashGhostBoostUpRight, Sprite[] dashGhostBoostUp)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                Transform shadowT = EnsureChild(contents.transform, "Shadow");
                Transform flameT = EnsureChild(contents.transform, "Flame");
                Transform backT = EnsureChild(contents.transform, "Back");
                Transform glowBackT = EnsureChild(contents.transform, "ShieldGlowBack");
                Transform frontT = EnsureChild(contents.transform, "Front");
                Transform glowFrontT = EnsureChild(contents.transform, "ShieldGlowFront");
                Transform leftMuzzleT = EnsureChild(contents.transform, "LeftMuzzle");
                Transform rightMuzzleT = EnsureChild(contents.transform, "RightMuzzle");

                // 자식 순서: Shadow(-2) -> Flame(-1) -> Back(-1) -> ShieldGlowBack(-1) -> Front(+1) -> ShieldGlowFront(+2)
                shadowT.SetSiblingIndex(0);
                flameT.SetSiblingIndex(1);
                backT.SetSiblingIndex(2);
                glowBackT.SetSiblingIndex(3);
                frontT.SetSiblingIndex(4);
                glowFrontT.SetSiblingIndex(5);
                leftMuzzleT.SetSiblingIndex(6);
                rightMuzzleT.SetSiblingIndex(7);

                SpriteRenderer flameSr = EnsureComponent<SpriteRenderer>(flameT.gameObject);
                flameSr.sprite = flameRight[0];
                flameSr.sharedMaterial = spriteMaterial;
                flameSr.color = Color.white;
                flameSr.sortingOrder = -1;
                flameSr.enabled = false;
                flameT.localPosition = Vector3.zero;
                flameT.localRotation = Quaternion.identity;
                flameT.localScale = Vector3.one;

                SpriteRenderer glowBackSr = EnsureComponent<SpriteRenderer>(glowBackT.gameObject);
                glowBackSr.sprite = glowBaseBackRight[0];
                glowBackSr.sharedMaterial = spriteMaterial;
                glowBackSr.color = Color.white;
                glowBackSr.sortingOrder = -1;
                glowBackSr.enabled = false;
                glowBackT.localPosition = Vector3.zero;
                glowBackT.localRotation = Quaternion.identity;
                glowBackT.localScale = Vector3.one;

                SpriteRenderer glowFrontSr = EnsureComponent<SpriteRenderer>(glowFrontT.gameObject);
                glowFrontSr.sprite = glowBaseFrontRight[0];
                glowFrontSr.sharedMaterial = spriteMaterial;
                glowFrontSr.color = Color.white;
                glowFrontSr.sortingOrder = 2;
                glowFrontSr.enabled = false;
                glowFrontT.localPosition = Vector3.zero;
                glowFrontT.localRotation = Quaternion.identity;
                glowFrontT.localScale = Vector3.one;

                ValkyrieWeapon weapon = EnsureComponent<ValkyrieWeapon>(contents);
                SerializedObject so = new SerializedObject(weapon);
                so.FindProperty("flameRenderer").objectReferenceValue = flameSr;
                so.FindProperty("shieldGlowBackRenderer").objectReferenceValue = glowBackSr;
                so.FindProperty("shieldGlowFrontRenderer").objectReferenceValue = glowFrontSr;

                SetObjectArray(so.FindProperty("boostBackDownFrames"), boostBackDown);
                SetObjectArray(so.FindProperty("boostBackDownRightFrames"), boostBackDownRight);
                SetObjectArray(so.FindProperty("boostBackRightFrames"), boostBackRight);
                SetObjectArray(so.FindProperty("boostBackUpRightFrames"), boostBackUpRight);
                SetObjectArray(so.FindProperty("boostBackUpFrames"), boostBackUp);
                SetObjectArray(so.FindProperty("boostFrontDownFrames"), boostFrontDown);
                SetObjectArray(so.FindProperty("boostFrontDownRightFrames"), boostFrontDownRight);
                SetObjectArray(so.FindProperty("boostFrontRightFrames"), boostFrontRight);
                SetObjectArray(so.FindProperty("boostFrontUpRightFrames"), boostFrontUpRight);
                SetObjectArray(so.FindProperty("boostFrontUpFrames"), boostFrontUp);
                SetObjectArray(so.FindProperty("flameDownFrames"), flameDown);
                SetObjectArray(so.FindProperty("flameDownRightFrames"), flameDownRight);
                SetObjectArray(so.FindProperty("flameRightFrames"), flameRight);
                SetObjectArray(so.FindProperty("flameUpRightFrames"), flameUpRight);
                SetObjectArray(so.FindProperty("flameUpFrames"), flameUp);
                so.FindProperty("flameFrameDuration").floatValue = 0.07f;

                SetObjectArray(so.FindProperty("shieldGlowBaseBackDownFrames"), glowBaseBackDown);
                SetObjectArray(so.FindProperty("shieldGlowBaseBackDownRightFrames"), glowBaseBackDownRight);
                SetObjectArray(so.FindProperty("shieldGlowBaseBackRightFrames"), glowBaseBackRight);
                SetObjectArray(so.FindProperty("shieldGlowBaseBackUpRightFrames"), glowBaseBackUpRight);
                SetObjectArray(so.FindProperty("shieldGlowBaseBackUpFrames"), glowBaseBackUp);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontDownFrames"), glowBaseFrontDown);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontDownRightFrames"), glowBaseFrontDownRight);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontRightFrames"), glowBaseFrontRight);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontUpRightFrames"), glowBaseFrontUpRight);
                SetObjectArray(so.FindProperty("shieldGlowBaseFrontUpFrames"), glowBaseFrontUp);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackDownFrames"), glowBoostBackDown);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackDownRightFrames"), glowBoostBackDownRight);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackRightFrames"), glowBoostBackRight);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackUpRightFrames"), glowBoostBackUpRight);
                SetObjectArray(so.FindProperty("shieldGlowBoostBackUpFrames"), glowBoostBackUp);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontDownFrames"), glowBoostFrontDown);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontDownRightFrames"), glowBoostFrontDownRight);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontRightFrames"), glowBoostFrontRight);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontUpRightFrames"), glowBoostFrontUpRight);
                SetObjectArray(so.FindProperty("shieldGlowBoostFrontUpFrames"), glowBoostFrontUp);

                SetObjectArray(so.FindProperty("dashBurstBaseFrames"), dashBurstBase);
                SetObjectArray(so.FindProperty("dashBurstBoostFrames"), dashBurstBoost);
                SetObjectArray(so.FindProperty("dashGhostBaseDownFrames"), dashGhostBaseDown);
                SetObjectArray(so.FindProperty("dashGhostBaseDownRightFrames"), dashGhostBaseDownRight);
                SetObjectArray(so.FindProperty("dashGhostBaseRightFrames"), dashGhostBaseRight);
                SetObjectArray(so.FindProperty("dashGhostBaseUpRightFrames"), dashGhostBaseUpRight);
                SetObjectArray(so.FindProperty("dashGhostBaseUpFrames"), dashGhostBaseUp);
                SetObjectArray(so.FindProperty("dashGhostBoostDownFrames"), dashGhostBoostDown);
                SetObjectArray(so.FindProperty("dashGhostBoostDownRightFrames"), dashGhostBoostDownRight);
                SetObjectArray(so.FindProperty("dashGhostBoostRightFrames"), dashGhostBoostRight);
                SetObjectArray(so.FindProperty("dashGhostBoostUpRightFrames"), dashGhostBoostUpRight);
                SetObjectArray(so.FindProperty("dashGhostBoostUpFrames"), dashGhostBoostUp);
                so.FindProperty("dashGhostFrameDuration").floatValue = 0.04f;
                so.FindProperty("dashBurstFrameDuration").floatValue = 0.028f;

                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, WeaponPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("Valkyrie.prefab 갱신 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static RelicData CreateOrUpdateThrusterRelic(Sprite icon)
        {
            RelicData relic = LoadOrCreateRelic(ThrusterRelicPath);
            relic.name = "DroneThruster";
            relic.relicName = "DroneThruster";
            relic.koreanName = "쌍발 추진기";
            relic.englishName = "Twin Thruster";
            relic.description_KR = "발키리 장착 시 이동 속도 +18% (레벨당 +2%p), 대시 재사용 대기시간 -8% (레벨당 -1.5%p), 대시 거리 +20%.";
            relic.description_EN = "While riding Valkyrie, gain +18% move speed (+2pp per level), -8% dash cooldown (-1.5pp per level), and +20% dash distance.";
            relic.Image = icon;
            relic.rarity = Rarity.Rare;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 이동 속도와 대시 성능을 강화합니다.",
                    description_EN = "Improves move speed and dash mobility while riding Valkyrie.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneThrusterRelicEffect
                        {
                            moveSpeedPercent = 0.08f,
                            moveSpeedPercentPerLevel = 0.02f,
                            dashCooldownReductionPercent = 0.08f,
                            dashCooldownReductionPercentPerLevel = 0.015f,
                            mountedMoveSpeedBonusPercent = 0.10f,
                            mountedDashDistanceBonusPercent = 0.20f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData CreateOrUpdateBombBayRelic(Sprite icon, GameObject botPrefab, GameObject explosionPrefab)
        {
            RelicData relic = LoadOrCreateRelic(BombBayRelicPath);
            relic.name = "DroneBombBay";
            relic.relicName = "DroneBombBay";
            relic.koreanName = "폭탄 투하기";
            relic.englishName = "Bomb Bay";
            relic.description_KR = "발키리 장착 시 전투 중 8초마다 공격력의 180% (레벨당 +20%p) 피해를 주는 폭탄 로봇을 투하합니다 (최대 3기).";
            relic.description_EN = "While riding Valkyrie, deploys a bomb bot every 8s during combat that deals 180% attack damage (+20pp per level), up to 3 active.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 전투 중 주기적으로 적을 추적해 폭발하는 폭탄 로봇을 투하합니다.",
                    description_EN = "While riding Valkyrie, periodically deploys bomb bots during combat that chase enemies and explode.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneBombBayRelicEffect
                        {
                            bombBotPrefab = botPrefab,
                            explosionVfxPrefab = explosionPrefab,
                            damageRatio = 1.8f,
                            damageRatioPerLevel = 0.2f,
                            spawnInterval = 8f,
                            botLifetime = 12f,
                            enemySearchRadius = 5f,
                            chaseLeashRadius = 7f,
                            followStartDistance = 1.6f,
                            followStopDistance = 0.9f,
                            explosionRadius = 1.2f,
                            armDuration = 0.55f,
                            maxActiveBots = 2,
                            mountedMaxActiveBots = 3
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData CreateOrUpdateShieldCoreRelic(Sprite icon, GameObject shieldPrefab)
        {
            Sprite shieldBarSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShieldBarSpritePath);
            BubbleShieldHitEffect hitEffectPrefab = AssetDatabase.LoadAssetAtPath<BubbleShieldHitEffect>(BubbleShieldHitPrefabPath);
            AudioClip hitSound = AssetDatabase.LoadAssetAtPath<AudioClip>(BubbleShieldImpactSoundPath);
            if (shieldBarSprite == null || hitEffectPrefab == null || hitSound == null)
            {
                throw new InvalidOperationException("보호막 발생기 HUD/피격 반응 에셋(ShieldBarFill, BubbleShieldHit, BubbleShield_Impact)을 찾을 수 없습니다.");
            }

            RelicData relic = LoadOrCreateRelic(ShieldCoreRelicPath);
            relic.name = "DroneShieldCore";
            relic.relicName = "DroneShieldCore";
            relic.koreanName = "보호막 발생기";
            relic.englishName = "Shield Projector";
            relic.description_KR = "발키리 장착 시 최대 체력의 22.5% (레벨당 +3%p) 피해를 흡수하는 보호막을 생성합니다. 파괴 후 7초 뒤 재생성됩니다.";
            relic.description_EN = "While riding Valkyrie, generates a shield absorbing 22.5% of max health (+3pp per level), regenerating 7s after breaking.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 최대 체력 비례 전용 보호막을 주기적으로 생성합니다.",
                    description_EN = "While riding Valkyrie, periodically generates a dedicated shield scaling with max health.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneShieldCoreRelicEffect
                        {
                            shieldVfxPrefab = shieldPrefab,
                            maxHealthShieldRatio = 0.15f,
                            maxHealthShieldRatioPerLevel = 0.02f,
                            mountedCapacityMultiplier = 1.5f,
                            baseRegenDelay = 10f,
                            mountedRegenDelay = 7f,
                            shieldBarSprite = shieldBarSprite,
                            hitEffectPrefab = hitEffectPrefab,
                            hitSound = hitSound,
                            hitSoundVolume = 0.46f,
                            hitSurfaceRadius = 0.21875f,
                            boostHitSurfaceRadius = 0.265625f,
                            hitEffectScale = 1.5f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData CreateOrUpdateFocusCrystalRelic(Sprite icon, GameObject laserPrefab)
        {
            RelicData relic = LoadOrCreateRelic(FocusCrystalRelicPath);
            relic.name = "DroneFocusCrystal";
            relic.relicName = "DroneFocusCrystal";
            relic.koreanName = "집속 수정";
            relic.englishName = "Focusing Crystal";
            relic.description_KR = "발키리 장착 시 공격하면 3.5초마다 예열 후 0.6초 동안 적을 관통하는 레이저를 발사해 0.1초마다 공격력의 43.75% (레벨당 +5%p) 피해를 줍니다.";
            relic.description_EN = "While riding Valkyrie, attacking every 3.5s charges and fires a piercing laser for 0.6s dealing 43.75% attack damage (+5pp per level) every 0.1s.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 공격하면 주기적으로 마우스 방향을 따라가는 관통 레이저를 발사합니다.",
                    description_EN = "While riding Valkyrie, periodically fires a piercing laser toward the cursor when attacking.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneFocusCrystalRelicEffect
                        {
                            laserVfxPrefab = laserPrefab,
                            baseCooldown = 5f,
                            mountedCooldown = 3.5f,
                            beamDuration = 0.6f,
                            tickInterval = 0.1f,
                            damageRatio = 0.35f,
                            damageRatioPerLevel = 0.04f,
                            mountedDamageMultiplier = 1.25f,
                            beamLength = 7f,
                            beamWidth = 0.4f,
                            unmountedOriginOffset = 0.4f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData LoadOrCreateRelic(string path)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
            if (relic != null) return relic;
            relic = ScriptableObject.CreateInstance<RelicData>();
            AssetDatabase.CreateAsset(relic, path);
            return relic;
        }

        private static void RegisterInPoolIfMissing(GachaPoolSO pool, RelicData relic)
        {
            if (pool == null || relic == null) return;
            if (pool.items == null) pool.items = new List<GachaItemRate>();
            if (!pool.items.Any(entry => entry.item == relic))
            {
                pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(pool);
            }
        }

        private static void ValidateImportedCounts(
            Sprite[] dashBurstBase, Sprite[] dashBurstBoost,
            Sprite[] dashGhostBaseD, Sprite[] dashGhostBaseDR, Sprite[] dashGhostBaseR, Sprite[] dashGhostBaseUR, Sprite[] dashGhostBaseU,
            Sprite[] dashGhostBoostD, Sprite[] dashGhostBoostDR, Sprite[] dashGhostBoostR, Sprite[] dashGhostBoostUR, Sprite[] dashGhostBoostU,
            Sprite[] boostBackD, Sprite[] boostBackDR, Sprite[] boostBackR, Sprite[] boostBackUR, Sprite[] boostBackU,
            Sprite[] boostFrontD, Sprite[] boostFrontDR, Sprite[] boostFrontR, Sprite[] boostFrontUR, Sprite[] boostFrontU,
            Sprite[] flameD, Sprite[] flameDR, Sprite[] flameR, Sprite[] flameUR, Sprite[] flameU,
            Sprite[] bombBot, Sprite[] bombExplosion,
            Sprite[] shieldNormal, Sprite[] shieldBoost,
            Sprite[] glowBaseBackD, Sprite[] glowBaseBackDR, Sprite[] glowBaseBackR, Sprite[] glowBaseBackUR, Sprite[] glowBaseBackU,
            Sprite[] glowBaseFrontD, Sprite[] glowBaseFrontDR, Sprite[] glowBaseFrontR, Sprite[] glowBaseFrontUR, Sprite[] glowBaseFrontU,
            Sprite[] glowBoostBackD, Sprite[] glowBoostBackDR, Sprite[] glowBoostBackR, Sprite[] glowBoostBackUR, Sprite[] glowBoostBackU,
            Sprite[] glowBoostFrontD, Sprite[] glowBoostFrontDR, Sprite[] glowBoostFrontR, Sprite[] glowBoostFrontUR, Sprite[] glowBoostFrontU,
            Sprite[] laserCharge, Sprite[] laserBeam, Sprite[] laserMuzzle, Sprite[] laserImpact,
            Sprite thrusterIcon, Sprite bombBayIcon, Sprite shieldCoreIcon, Sprite focusCrystalIcon)
        {
            if (dashBurstBase.Length != 6 || dashBurstBoost.Length != 6 ||
                dashGhostBaseD.Length != 5 || dashGhostBaseDR.Length != 5 || dashGhostBaseR.Length != 5 || dashGhostBaseUR.Length != 5 || dashGhostBaseU.Length != 5 ||
                dashGhostBoostD.Length != 5 || dashGhostBoostDR.Length != 5 || dashGhostBoostR.Length != 5 || dashGhostBoostUR.Length != 5 || dashGhostBoostU.Length != 5)
                throw new InvalidOperationException("A3 대시 스프라이트 프레임 수 불일치");

            if (boostBackD.Length != 5 || boostBackDR.Length != 5 || boostBackR.Length != 5 || boostBackUR.Length != 5 || boostBackU.Length != 5 ||
                boostFrontD.Length != 5 || boostFrontDR.Length != 5 || boostFrontR.Length != 5 || boostFrontUR.Length != 5 || boostFrontU.Length != 5 ||
                flameD.Length != 18 || flameDR.Length != 18 || flameR.Length != 18 || flameUR.Length != 18 || flameU.Length != 18)
                throw new InvalidOperationException("B1 추진기 스프라이트 프레임 수 불일치");

            if (bombBot.Length != 29 || bombExplosion.Length != 10)
                throw new InvalidOperationException("B2 폭탄 로봇/폭발 스프라이트 프레임 수 불일치");

            if (shieldNormal.Length != 23 || shieldBoost.Length != 23 ||
                glowBaseBackD.Length != 5 || glowBaseBackDR.Length != 5 || glowBaseBackR.Length != 5 || glowBaseBackUR.Length != 5 || glowBaseBackU.Length != 5 ||
                glowBaseFrontD.Length != 5 || glowBaseFrontDR.Length != 5 || glowBaseFrontR.Length != 5 || glowBaseFrontUR.Length != 5 || glowBaseFrontU.Length != 5 ||
                glowBoostBackD.Length != 5 || glowBoostBackDR.Length != 5 || glowBoostBackR.Length != 5 || glowBoostBackUR.Length != 5 || glowBoostBackU.Length != 5 ||
                glowBoostFrontD.Length != 5 || glowBoostFrontDR.Length != 5 || glowBoostFrontR.Length != 5 || glowBoostFrontUR.Length != 5 || glowBoostFrontU.Length != 5)
                throw new InvalidOperationException("B3 보호막/글로우 스프라이트 프레임 수 불일치");

            if (laserCharge.Length != 8 || laserBeam.Length != 9 || laserMuzzle.Length != 7 || laserImpact.Length != 6)
                throw new InvalidOperationException("B4 레이저 스프라이트 프레임 수 불일치");

            if (thrusterIcon == null || bombBayIcon == null || shieldCoreIcon == null || focusCrystalIcon == null)
                throw new InvalidOperationException("유물 아이콘 4종 중 일부 임포트 실패");
        }

        private static Sprite ImportSingle(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("이미지 임포터 누락: " + path);

            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            int requiredMaxSize = ComputeRequiredMaxTextureSize(Mathf.Max(sourceWidth, sourceHeight));

            ConfigureImporter(importer, SpriteImportMode.Single, false, requiredMaxSize);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = CenterPivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSheet(string path, Vector2Int cellSize, Vector2 pivot, bool forceFullRect)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("스프라이트 시트 임포터 로드 실패: " + path);
            }

            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            int requiredMaxSize = ComputeRequiredMaxTextureSize(Mathf.Max(sourceWidth, sourceHeight));
            ConfigureImporter(importer, SpriteImportMode.Multiple, forceFullRect, requiredMaxSize);

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null || texture.width != sourceWidth || texture.height != sourceHeight)
            {
                // maxTextureSize(예: 2944x128 보호막 시트 -> 4096) 반영 후 실제 크기를 다시 로드합니다.
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }

            if (texture == null)
            {
                throw new InvalidOperationException("스프라이트 시트 텍스처 로드 실패: " + path);
            }

            if (texture.width != sourceWidth || texture.height != sourceHeight)
            {
                throw new InvalidOperationException(
                    $"임포트된 시트 크기가 원본과 다릅니다: {path} (imported={texture.width}x{texture.height}, source={sourceWidth}x{sourceHeight}, maxSize={requiredMaxSize})");
            }

            if (texture.width % cellSize.x != 0 || texture.height % cellSize.y != 0)
            {
                throw new InvalidOperationException($"시트 크기가 셀 크기와 맞지 않습니다: {path} ({texture.width}x{texture.height})");
            }

            int columns = texture.width / cellSize.x;
            int rows = texture.height / cellSize.y;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);
            SpriteAlignment alignment = pivot == CenterPivot ? SpriteAlignment.Center : SpriteAlignment.Custom;

            for (int i = 0; i < rects.Length; i++)
            {
                Rect rect = new Rect((i % columns) * cellSize.x, (rows - 1 - (i / columns)) * cellSize.y, cellSize.x, cellSize.y);
                SpriteRect existing = previous.FirstOrDefault(entry => entry.rect == rect);
                rects[i] = new SpriteRect
                {
                    name = existing != null ? existing.name : $"{prefix}_{i}",
                    rect = rect,
                    alignment = alignment,
                    pivot = pivot,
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

        private static void ConfigureImporter(TextureImporter importer, SpriteImportMode mode, bool forceFullRect, int requiredMaxSize)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = Mathf.Max(2048, requiredMaxSize);

            TextureImporterPlatformSettings defaultPlatform = importer.GetDefaultPlatformTextureSettings();
            defaultPlatform.maxTextureSize = Mathf.Max(2048, requiredMaxSize);
            defaultPlatform.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(defaultPlatform);

            string activePlatform = GetTextureImporterPlatformName(EditorUserBuildSettings.activeBuildTarget);
            if (!string.IsNullOrEmpty(activePlatform))
            {
                TextureImporterPlatformSettings platformSettings = importer.GetPlatformTextureSettings(activePlatform);
                if (platformSettings.overridden || requiredMaxSize > 2048)
                {
                    platformSettings.overridden = true;
                    platformSettings.maxTextureSize = Mathf.Max(platformSettings.maxTextureSize, requiredMaxSize);
                    platformSettings.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.SetPlatformTextureSettings(platformSettings);
                }
            }

            if (forceFullRect)
            {
                TextureImporterSettings settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
            }
        }

        private static int ComputeRequiredMaxTextureSize(int maxDimension)
        {
            if (maxDimension <= 2048) return 2048;
            if (maxDimension <= 4096) return 4096;
            if (maxDimension <= 8192) return 8192;
            return 16384;
        }

        private static string GetTextureImporterPlatformName(BuildTarget target)
        {
            switch (target)
            {
                case BuildTarget.StandaloneWindows:
                case BuildTarget.StandaloneWindows64:
                case BuildTarget.StandaloneOSX:
                case BuildTarget.StandaloneLinux64:
                    return "Standalone";
                case BuildTarget.Android:
                    return "Android";
                case BuildTarget.iOS:
                    return "iPhone";
                case BuildTarget.WebGL:
                    return "WebGL";
                default:
                    BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(target);
                    return group == BuildTargetGroup.Unknown ? "Standalone" : group.ToString();
            }
        }

        private static AnimatorController CreateTimedAnimation(
            string name,
            Sprite[] frames,
            float[] durations,
            bool loop,
            string endEventMethod)
        {
            string basePath = $"{AnimationFolder}/{name}";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(basePath + ".anim");
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, basePath + ".anim");
            }

            clip.frameRate = 100f;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            clip.ClearCurves();

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
            float time = 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = time, value = frames[i] };
                time += i < durations.Length ? durations[i] : 0.05f;
            }
            keys[frames.Length] = new ObjectReferenceKeyframe
            {
                time = time,
                value = loop ? frames[0] : frames[frames.Length - 1]
            };

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = time;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (!loop && !string.IsNullOrEmpty(endEventMethod))
            {
                AnimationUtility.SetAnimationEvents(clip, new[]
                {
                    new AnimationEvent { time = time, functionName = endEventMethod }
                });
            }
            else
            {
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            }

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(basePath + ".controller");
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(basePath + ".controller");
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == name)
                ?? stateMachine.states.Select(entry => entry.state).FirstOrDefault()
                ?? stateMachine.AddState(name);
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

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            return comp != null ? comp : target.AddComponent<T>();
        }

        private static Transform EnsureChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        private static void SetObjectArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static void RestorePreservedLines(string assetPath, string[] originalLines)
        {
            string[] saved = File.ReadAllLines(assetPath);
            bool modified = false;
            int minLength = Mathf.Min(saved.Length, originalLines.Length);
            for (int i = 0; i < minLength; i++)
            {
                if (originalLines[i].Contains("guid:") && saved[i].Contains("{fileID: 0}"))
                {
                    saved[i] = originalLines[i];
                    modified = true;
                }
            }
            if (modified)
            {
                File.WriteAllLines(assetPath, saved);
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

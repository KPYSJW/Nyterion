using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Dungeon;
using Nytherion.GamePlay.Skills;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.Components;
using Nytherion.UI.Test;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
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
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string OutlawDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset";
        private const string ManaChargerRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/ManaCharger.asset";
        private const string ShieldBarSpritePath = "Assets/Nytherion/Art/UI/HUD/ShieldBarFill.png";
        private const string BubbleShieldHitPrefabPath = "Assets/Prefabs/Gameplay/Skills/BubbleShieldHit.prefab";
        private const string BubbleShieldImpactSoundPath = "Assets/Nytherion/Audio/Skills/BubbleShield_Impact.wav";

        private const string OutputDir = "output/valkyrie2";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string PostCompileRequestFile = OutputDir + "/verify_r4.request";
        private const string VerifyR7RequestFile = OutputDir + "/verify_r7.request";
        private const string Dir8RequestFile = OutputDir + "/dir8.request";
        private const string Step06RequestFile = OutputDir + "/step06.request";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly float[] ExplosionFrameDurations =
        {
            0.055f, 0.055f, 0.055f, 0.055f, 0.055f,
            0.055f, 0.055f, 0.055f, 0.055f, 0.055f
        };

        static ValkyrieStage2Setup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string activeRequestFile = File.Exists(RequestFile)
                ? RequestFile
                : (File.Exists(Step06RequestFile)
                    ? Step06RequestFile
                    : (File.Exists(Dir8RequestFile)
                        ? Dir8RequestFile
                        : (File.Exists(VerifyR7RequestFile)
                            ? VerifyR7RequestFile
                            : (File.Exists(PostCompileRequestFile) ? PostCompileRequestFile : null))));
            if (activeRequestFile == null)
            {
                return;
            }

            string request = File.ReadAllText(activeRequestFile).Trim();
            File.Delete(activeRequestFile);
            Directory.CreateDirectory(OutputDir);

            bool setupCompleted = false;
            try
            {
                if (activeRequestFile == Step06RequestFile || request == "step06")
                {
                    ApplyStep06UpdatesOnly();
                    setupCompleted = true;
                    VerifyAll();
                }
                else if (activeRequestFile == Dir8RequestFile || request == "dir8")
                {
                    ImportAndBindDir8Only();
                    setupCompleted = true;
                    VerifyAll();
                }
                else if (activeRequestFile == VerifyR7RequestFile || request == "verify")
                {
                    setupCompleted = true;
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
                    setupCompleted = true;
                }
            }
            catch (Exception error)
            {
                string targetLog = setupCompleted
                    ? OutputDir + "/verification.txt"
                    : OutputDir + "/setup.txt";
                File.WriteAllText(targetLog, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Valkyrie/06단계 레이저 발사부 및 수렴거리 반영")]
        public static void ApplyStep06UpdatesOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("06단계 반영은 편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);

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
            File.WriteAllText(OutputDir + "/step06_setup.txt", summary, Encoding.UTF8);
            Debug.Log("[ValkyrieStage2Setup] " + summary);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/8방향 시트 임포트 및 프리팹 배열 연결")]
        public static void ImportAndBindDir8Only()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("8방향 시트 임포트와 프리팹 연결은 편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);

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
            File.WriteAllText(OutputDir + "/dir8_setup.txt", summary, Encoding.UTF8);
            Debug.Log("[ValkyrieStage2Setup] " + summary);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/2단계 유물 및 연출 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("발키리 2단계 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[ValkyrieStage2Setup] " + summary);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/2단계 전체 검증 (1단계 12항목 재검증 포함)")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
            {
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            List<string> results = new List<string>();

            VerifyAssetsAndRegistrations(results);
            VerifyStage2GameplayAndRelics(results);

            // 1단계 검증 12항목 재통과 확인 (앞선 항목이 실패해도 계속 실행)
            RunVerificationStep(results, "1단계 재검증", () =>
            {
                ValkyrieWeaponSetup.VerifyAll();
                string stage1Report = File.ReadAllText("output/valkyrie/verification.txt", Encoding.UTF8);
                string[] stage1Lines = stage1Report.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (stage1Lines.Length < 12 || stage1Lines.Any(line => !line.StartsWith("PASS", StringComparison.Ordinal)))
                {
                    throw new InvalidOperationException("1단계 검증 재통과 실패:\n" + stage1Report);
                }
                results.Add($"PASS 1단계 재검증: output/valkyrie/verification.txt {stage1Lines.Length}개 항목 전체 PASS 재확인");
            });

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);

            int failCount = results.Count(line => line.StartsWith("FAIL", StringComparison.Ordinal));
            if (failCount > 0)
            {
                Debug.LogError($"[ValkyrieStage2Setup] 검증 완료 (FAIL {failCount}건 / 총 {results.Count}건):\n" + report);
            }
            else
            {
                Debug.Log($"[ValkyrieStage2Setup] 검증 완료 (전체 {results.Count}건 PASS):\n" + report);
            }
        }

        private static bool RunVerificationStep(List<string> results, string stepLabel, Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception ex)
            {
                Exception root = ex is TargetInvocationException tie && tie.InnerException != null
                    ? tie.InnerException
                    : ex;
                string detail = root != ex
                    ? $"{ex.GetType().Name} -> Inner {root.GetType().Name}: {root.Message}\n{root.StackTrace}"
                    : $"{ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
                results.Add($"FAIL {stepLabel}: {detail}");
                Debug.LogException(root);
                return false;
            }
        }

        private static Vector3 FindClearPhysicsOrigin(Vector3 startOrigin)
        {
            Vector3 candidate = startOrigin;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            List<Collider2D> overlap = new List<Collider2D>(4);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                overlap.Clear();
                if (Physics2D.OverlapCircle(candidate, 30f, filter, overlap) == 0)
                {
                    return candidate;
                }
                candidate += new Vector3(10000f, 0f, 0f);
            }
            return candidate;
        }

        private static void InvokeOptionalLifecycle(Component component, string methodName)
        {
            if (component == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            MethodInfo method = component.GetType().GetMethod(methodName, flags, null, Type.EmptyTypes, null);
            method?.Invoke(component, null);
        }

        private static void SyncDroneSorting(ValkyrieWeapon drone, PlayerCombat combat)
        {
            if (drone == null) return;
            WeaponSortingOrderSync sortSync = drone.GetComponent<WeaponSortingOrderSync>();
            if (sortSync != null)
            {
                InvokeOptionalLifecycle(sortSync, "Awake");
                InvokeOptionalLifecycle(sortSync, "LateUpdate");
            }
            if (combat != null)
            {
                InvokeOptionalLifecycle(combat, "UpdateWeaponSortingOrder");
            }
        }

        private static void VerifyAssetsAndRegistrations(List<string> results)
        {
            RunVerificationStep(results, "유물 DB/가챠 풀 등록", () =>
            {
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
                GachaPoolSO rarePool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RareRelicPoolPath);
                GachaPoolSO epicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicPoolPath);

                RelicData thruster = AssetDatabase.LoadAssetAtPath<RelicData>(ThrusterRelicPath);
                RelicData bombBay = AssetDatabase.LoadAssetAtPath<RelicData>(BombBayRelicPath);
                RelicData shieldCore = AssetDatabase.LoadAssetAtPath<RelicData>(ShieldCoreRelicPath);
                RelicData focusCrystal = AssetDatabase.LoadAssetAtPath<RelicData>(FocusCrystalRelicPath);
                if (thruster == null || bombBay == null || shieldCore == null || focusCrystal == null)
                    throw new InvalidOperationException("드론 유물 4종 에셋 중 일부를 찾을 수 없습니다.");

                RelicData[] relics = { thruster, bombBay, shieldCore, focusCrystal };
                foreach (RelicData relic in relics)
                {
                    int dbCount = relicDb.allRelics.Count(r => r == relic);
                    if (dbCount != 1) throw new InvalidOperationException($"RelicDatabase 등록 횟수 오류: {relic.relicName}={dbCount}");
                    if (relic.Image == null || !string.IsNullOrEmpty(relic.synergySeriesId) ||
                        relic.synergySetBonusData != null || !string.IsNullOrEmpty(relic.unlockMilestoneID))
                    {
                        throw new InvalidOperationException($"유물 기본 속성 검증 실패: {relic.relicName}");
                    }
                    AssertNoMissingObjectReferences(relic);
                }

                if (rarePool.items.Count(e => e.item == thruster) != 1 ||
                    epicPool.items.Count(e => e.item == bombBay) != 1 ||
                    epicPool.items.Count(e => e.item == shieldCore) != 1 ||
                    epicPool.items.Count(e => e.item == focusCrystal) != 1)
                {
                    throw new InvalidOperationException("Rare/Epic 유물 가챠 풀 등록 횟수가 1회가 아닙니다.");
                }

                DroneShieldCoreRelicEffect shieldCoreEffect = shieldCore.effectModules != null &&
                    shieldCore.effectModules.Count > 0 &&
                    shieldCore.effectModules[0].effects != null &&
                    shieldCore.effectModules[0].effects.Count > 0
                        ? shieldCore.effectModules[0].effects[0] as DroneShieldCoreRelicEffect
                        : null;
                if (shieldCoreEffect == null ||
                    shieldCoreEffect.shieldBarSprite == null ||
                    shieldCoreEffect.hitEffectPrefab == null ||
                    shieldCoreEffect.hitSound == null ||
                    shieldCoreEffect.hitSurfaceRadius <= 0f ||
                    shieldCoreEffect.boostHitSurfaceRadius <= 0f ||
                    shieldCoreEffect.hitEffectScale <= 0f)
                {
                    throw new InvalidOperationException("DroneShieldCore.asset의 실드바 스프라이트 또는 피격 반응 참조가 누락되었습니다.");
                }
                results.Add("PASS 유물 DB/가챠 풀 등록: RelicDatabase 4종 각 1회, Rare_Relic(DroneThruster 1회), Epic_Relic(BombBay/ShieldCore/FocusCrystal 각 1회), DroneShieldCore HUD·피격 참조 Missing 0개, 세트·해금조건 없음");
            });

            RunVerificationStep(results, "2단계 임포트 및 참조 검증", () =>
            {
                GameObject weaponPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath);
                GameObject bombPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BombBotPrefabPath);
                GameObject explosionPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BombExplosionPrefabPath);
                GameObject shieldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShieldVfxPrefabPath);
                GameObject laserPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LaserVfxPrefabPath);

                foreach (Object asset in new Object[] { weaponPrefab, bombPrefab, explosionPrefab, shieldPrefab, laserPrefab })
                {
                    if (asset == null) throw new InvalidOperationException("2단계 프리팹 누락");
                    AssertNoMissingObjectReferences(asset);
                }

                string[] iconPaths =
                {
                    $"{RelicIconFolder}/DroneThruster.png",
                    $"{RelicIconFolder}/DroneBombBay.png",
                    $"{RelicIconFolder}/DroneShieldCore.png",
                    $"{RelicIconFolder}/DroneFocusCrystal.png"
                };
                foreach (string iconPath in iconPaths)
                {
                    AssertImporterSettings(iconPath);
                }

                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashBurst_Base.png", 6, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashBurst_Boost.png", 6, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Down.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_DownRight.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Right.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_UpRight.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Base_Up.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Down.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_DownRight.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Right.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_UpRight.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_DashGhost_Boost_Up.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Down.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_DownRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Right.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_UpRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Back_Up.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Down.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_DownRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Right.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_UpRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Boost_Front_Up.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Down.png", 18, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_DownRight.png", 18, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Right.png", 18, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_UpRight.png", 18, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_Flame_Up.png", 18, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_BombBot.png", 29, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_BombBot_Explosion.png", 10, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Shield_Normal.png", 23, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Shield_Boost.png", 23, CenterPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Down.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_DownRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Right.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_UpRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Back_Up.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Down.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_DownRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Right.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_UpRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Base_Front_Up.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Down.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_DownRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Right.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_UpRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Back_Up.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Down.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_DownRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Right.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_UpRight.png", 5, BodyPivot);
                AssertSheet($"{WeaponSpriteFolder}/Valkyrie_ShieldGlow_Boost_Front_Up.png", 5, BodyPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Charge.png", 8, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Beam.png", 9, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Muzzle.png", 7, CenterPivot);
                AssertSheet($"{VfxSpriteFolder}/Valkyrie_Laser_Impact.png", 6, CenterPivot);

                if (File.Exists($"{VfxSpriteFolder}/Valkyrie_Dash_Base.png") ||
                    File.Exists($"{VfxSpriteFolder}/Valkyrie_Dash_Boost.png"))
                {
                    throw new InvalidOperationException("폐기된 이전 Valkyrie_Dash_Base/Boost.png 파일이 남아 있습니다.");
                }

                results.Add("PASS 2단계 임포트 및 참조 검증: 프리팹/유물 누락 참조 0건, 아이콘 4종·시트 55장(대시12/추진몸체10/불꽃5/폭탄로봇2/실드2[2944x128]/글로우20/레이저4) 원본=임포트 크기·32PPU·Point·Uncompressed·피벗 일치");
            });
        }

        private static void VerifyStage2GameplayAndRelics(List<string> results)
        {
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            // 기본 Physics2D 씬을 사용하는 임시 Additive 씬을 열고, 열린 사용자 씬은 저장·dirty 없이 그대로 유지합니다.
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene testScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(testScene);
            Vector3 testOrigin = FindClearPhysicsOrigin(new Vector3(50000f, 50000f, 0f));

            WeaponData droneData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponData>(WeaponDataPath));
            WeaponData outlawSource = AssetDatabase.LoadAssetAtPath<WeaponData>(OutlawDataPath);
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            RelicData thrusterData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RelicData>(ThrusterRelicPath));
            RelicData bombBayData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RelicData>(BombBayRelicPath));
            RelicData shieldCoreData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RelicData>(ShieldCoreRelicPath));
            RelicData focusCrystalData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RelicData>(FocusCrystalRelicPath));
            RelicData manaChargerSource = AssetDatabase.LoadAssetAtPath<RelicData>(ManaChargerRelicPath);

            GameObject poolRoot = null;
            PlayerManager pm = null;
            ValkyrieWeapon drone = null;
            ValkyrieRelicRuntime runtime = null;
            List<EnemyData> createdEnemyData = new List<EnemyData>();

            try
            {
                droneData.cooldown = 0f;
                droneData.fireEffectPrefab = null;
                droneData.fireSound = null;

                // 1. ObjectPoolManager 준비 + 편집 모드에서 Awake가 자동 호출되지 않는 풀 오브젝트 수동 초기화
                poolRoot = new GameObject("Stage2VerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, testScene);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                InvokeOptionalLifecycle(pool, "Awake");
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = droneData.projectilePrefab.name, prefab = droneData.projectilePrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = droneData.hitEffectPrefab.name, prefab = droneData.hitEffectPrefab, size = 8 },
                    new ObjectPoolManager.Pool { tag = "ValkyrieBombBot", prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BombBotPrefabPath), size = 6 },
                    new ObjectPoolManager.Pool { tag = "ValkyrieBombBotExplosion", prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BombExplosionPrefabPath), size = 6 }
                };
                pool.Initialize();
                foreach (CollisionObject proj in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                {
                    InvokeOptionalLifecycle(proj, "Awake");
                }
                foreach (PooledVFXAnimationEvent pooledVfx in poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true))
                {
                    InvokeOptionalLifecycle(pooledVfx, "Awake");
                }

                // 2. Player 배치 및 초기화 (열린 씬 콜라이더와 섞이지 않게 멀리 떨어진 testOrigin 사용)
                GameObject playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, testScene);
                playerObj.transform.position = testOrigin;

                pm = playerObj.GetComponent<PlayerManager>();
                PlayerCombat combat = playerObj.GetComponent<PlayerCombat>();
                PlayerHealth health = playerObj.GetComponent<PlayerHealth>();
                PlayerEightDirectionSprite eightDir = playerObj.GetComponent<PlayerEightDirectionSprite>();
                PlayerRelicManager relicMgr = playerObj.GetComponent<PlayerRelicManager>();
                RelicEffectController relicCtrl = playerObj.GetComponent<RelicEffectController>();
                DashAfterimageVFX dashVfx = playerObj.GetComponent<DashAfterimageVFX>();
                SpriteRenderer playerSprite = playerObj.GetComponent<SpriteRenderer>();
                Transform weaponPoint = playerObj.transform.Find("WeaponPoint");

                InvokeOptionalLifecycle(combat, "Awake");
                InvokeOptionalLifecycle(health, "Awake");
                InvokeOptionalLifecycle(eightDir, "Awake");
                InvokeOptionalLifecycle(relicMgr, "Awake");
                InvokeOptionalLifecycle(relicCtrl, "Awake");

                pm.Initialize();
                playerSprite.sortingOrder = 2;

                // 런타임 PlayerCombat과 동일하게 OverrideRotation 탑승 무기 기준 WeaponPoint를 원점으로 정렬합니다.
                weaponPoint.localPosition = Vector3.zero;
                weaponPoint.localRotation = Quaternion.identity;
                weaponPoint.localScale = Vector3.one;

                GameObject droneObj = (GameObject)PrefabUtility.InstantiatePrefab(droneData.weaponPrefab.gameObject, testScene);
                droneObj.transform.SetParent(weaponPoint, false);
                drone = droneObj.GetComponent<ValkyrieWeapon>();
                InvokeOptionalLifecycle(drone, "Awake");
                drone.Initialize(droneData);
                combat.currentWeapon = drone;
                SyncDroneSorting(drone, combat);

                // ===== A1: 탑승 자세 고정 프레임 (대기 프레임 진행·눈 깜빡임 없음) =====
                RunVerificationStep(results, "A1 탑승 고정 프레임", () =>
                {
                    eightDir.StepMountPose(0f, false);
                    Sprite mountedBaseFrame0 = eightDir.CurrentBaseSprite;
                    for (int i = 0; i < 80; i++)
                    {
                        eightDir.StepMountPose(0.05f, false);
                        if (eightDir.CurrentBaseSprite != mountedBaseFrame0)
                        {
                            throw new InvalidOperationException($"A1 탑승 중 대기/깜빡임 프레임이 변함: {eightDir.CurrentBaseSprite?.name} != {mountedBaseFrame0?.name}");
                        }
                    }
                    results.Add($"PASS A1 탑승 고정 프레임: 4.0초 진행 동안 대기 첫 프레임({mountedBaseFrame0.name}) 고정·깜빡임 차단·둥실거림 유지 확인");
                });

                // ===== A2: 차징 비활성 (ManaCharger 포함) =====
                RunVerificationStep(results, "A2 차징 공격 제외", () =>
                {
                    if (drone.SupportsGenericCharging)
                        throw new InvalidOperationException("A2 SupportsGenericCharging이 false가 아닙니다.");
                    if (manaChargerSource != null)
                    {
                        relicMgr.AddRelic(manaChargerSource);
                    }
                    MethodInfo shouldChargeMethod = typeof(PlayerCombat).GetMethod("ShouldUseGenericCharging", privateInstance);
                    bool droneUsesGenericCharge = (bool)shouldChargeMethod.Invoke(combat, null);
                    if (droneUsesGenericCharge)
                        throw new InvalidOperationException("A2 ManaCharger 활성 상태에서 드론이 공용 차징 대상으로 판정됨");

                    if (outlawSource != null && outlawSource.weaponPrefab != null)
                    {
                        // 편집 모드 DestroyImmediate는 OnDisable을 호출하지 않으므로 OnPlayerDied 구독을 명시 해제합니다.
                        InvokeOptionalLifecycle(drone, "OnDisable");
                        Object.DestroyImmediate(drone.gameObject);
                        combat.currentWeapon = null;
                        combat.EquipWeapon(outlawSource.weaponPrefab, outlawSource);
                        typeof(PlayerCombat).GetField("isGenericCharging", privateInstance).SetValue(combat, true);
                        typeof(PlayerCombat).GetField("isGenericChargePending", privateInstance).SetValue(combat, true);
                        if (combat.currentWeapon != null)
                        {
                            InvokeOptionalLifecycle(combat.currentWeapon, "OnDisable");
                            Object.DestroyImmediate(combat.currentWeapon.gameObject);
                            combat.currentWeapon = null;
                        }
                        combat.EquipWeapon(droneData.weaponPrefab, droneData);
                        if (combat.IsGenericCharging)
                            throw new InvalidOperationException("A2 차징 도중 드론 교체 후 IsGenericCharging이 남았습니다.");
                        drone = combat.currentWeapon as ValkyrieWeapon;
                        InvokeOptionalLifecycle(drone, "Awake");
                        drone.Initialize(droneData);
                        SyncDroneSorting(drone, combat);
                    }
                    results.Add("PASS A2 차징 공격 제외: SupportsGenericCharging=false, ManaCharger 활성 중 차징 차단 및 차징 중 드론 교체 시 상태 정리 확인");
                });

                // A2 이후 drone 참조가 혹시 비어 있으면 복구
                if (drone == null)
                {
                    GameObject fallbackDroneObj = (GameObject)PrefabUtility.InstantiatePrefab(droneData.weaponPrefab.gameObject, testScene);
                    fallbackDroneObj.transform.SetParent(weaponPoint, false);
                    drone = fallbackDroneObj.GetComponent<ValkyrieWeapon>();
                    InvokeOptionalLifecycle(drone, "Awake");
                    drone.Initialize(droneData);
                    combat.currentWeapon = drone;
                }
                SyncDroneSorting(drone, combat);

                // ===== A4: 분신 좌우 교대 총구 (본체 순서 불변) =====
                RunVerificationStep(results, "A4 분신 교대 총구", () =>
                {
                    playerObj.transform.position = testOrigin;
                    combat.currentWeapon = drone;
                    bool ownerNextBeforeClone = drone.NextFireLeft;
                    GameObject cloneObj = (GameObject)PrefabUtility.InstantiatePrefab(droneData.weaponPrefab.gameObject, testScene);
                    try
                    {
                        cloneObj.transform.SetParent(weaponPoint, false);
                        ValkyrieWeapon clone = cloneObj.GetComponent<ValkyrieWeapon>();
                        clone.IsCloneWeapon = true;
                        clone.firePoint = drone.firePoint;
                        clone.BindCloneMuzzleOwner(drone);
                        foreach (SpriteRenderer sr in clone.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = false;
                        InvokeOptionalLifecycle(clone, "Awake");
                        clone.Initialize(droneData);

                        Transform[] expectedCloneMuzzles = { drone.LeftMuzzle, drone.RightMuzzle, drone.LeftMuzzle, drone.RightMuzzle };
                        for (int i = 0; i < 4; i++)
                        {
                            ResetWeaponCooldown(clone);
                            clone.Attack(Vector2.right, testOrigin + new Vector3(5f, 0f, 0f));
                            if (clone.firePoint != expectedCloneMuzzles[i])
                            {
                                throw new InvalidOperationException($"A4 분신 {i + 1}회차 총구 불일치: {clone.firePoint?.name} != {expectedCloneMuzzles[i]?.name}");
                            }
                        }
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                        if (drone.NextFireLeft != ownerNextBeforeClone ||
                            clone.GetComponentsInChildren<SpriteRenderer>(true).Any(r => r.enabled))
                        {
                            throw new InvalidOperationException("A4 분신 발사가 본체 교대 순서를 바꾸거나 분신 렌더러를 켰습니다.");
                        }
                    }
                    finally
                    {
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                        if (cloneObj != null) Object.DestroyImmediate(cloneObj);
                    }
                    results.Add("PASS A4 분신 교대 총구: 분신 4발(왼→오른→왼→오른) 본체 좌우 총구 교대 사용, 본체 NextFireLeft 불변·분신 렌더러 꺼짐 유지 확인");
                });

                // ===== A3 + B1 공통 준비 =====
                float baseMoveSpeed = pm.currentPlayerData.moveSpeed;
                float baseDashCooldown = pm.currentPlayerData.dashCooldown;
                float baseDashDistance = pm.EffectiveDashDistance;
                DroneThrusterRelicEffect thrusterEffect = thrusterData.effectModules[0].effects[0] as DroneThrusterRelicEffect;
                DroneShieldCoreRelicEffect shieldEffect = shieldCoreData.effectModules[0].effects[0] as DroneShieldCoreRelicEffect;
                DroneBombBayRelicEffect bombEffect = bombBayData.effectModules[0].effects[0] as DroneBombBayRelicEffect;
                DroneFocusCrystalRelicEffect crystalEffect = focusCrystalData.effectModules[0].effects[0] as DroneFocusCrystalRelicEffect;

                // ===== A3: 기본 탑승 대시 이펙트 =====
                RunVerificationStep(results, "A3 기본 탑승 대시 이펙트", () =>
                {
                    combat.currentWeapon = drone;
                    playerObj.transform.position = testOrigin;
                    dashVfx.Play(Vector2.right, 3f, 0.25f);
                    if (drone.DashEffectHost == null || drone.DashEffectHost.ActiveBurstCount != 1 ||
                        drone.DashEffectHost.ActiveGhostCount != 1 ||
                        !drone.DashEffectHost.LastBurstSpriteName.Contains("Base") ||
                        !drone.DashEffectHost.LastGhostSpriteName.Contains("Base") ||
                        drone.DashEffectHost.LastGhostSortingOrder <= drone.DashEffectHost.LastBurstSortingOrder)
                    {
                        throw new InvalidOperationException("A3 기본 탑승 대시 시작(Base Burst + 0지점 Ghost + Burst<Ghost 순서) 실패");
                    }
                    int ghost0Order = drone.DashEffectHost.LastGhostSortingOrder;
                    playerObj.transform.position = testOrigin + new Vector3(1.1f, 0f, 0f);
                    drone.StepDashEffectForVerification(0.02f);
                    int ghost1Order = drone.DashEffectHost.LastGhostSortingOrder;
                    dashVfx.Stop();
                    playerObj.transform.position = testOrigin + new Vector3(2.5f, 0f, 0f);
                    drone.StepDashEffectForVerification(0.02f);
                    if (drone.DashEffectHost.ActiveGhostCount != 2 || ghost1Order <= ghost0Order)
                    {
                        throw new InvalidOperationException($"A3 대시 중단 미생성 또는 잔상 순서 실패: ghosts={drone.DashEffectHost.ActiveGhostCount}");
                    }
                    drone.StepDashEffectForVerification(0.30f);
                    if (drone.DashEffectHost.TotalActiveCount != 0)
                        throw new InvalidOperationException("A3 대시 이펙트 재생 완료 후 정리 실패");
                    results.Add($"PASS A3 기본 대시 이펙트: Base 시트 선택, Burst<Ghost0<Ghost1 순서, 중간 막힘 시 미지나간 잔상 미생성, 재생 완료 정리 확인 (Ghost={drone.DashGhostFrameDuration:F3}s, Burst={drone.DashBurstFrameDuration:F3}s)");
                });

                // ===== B1: 쌍발 추진기 (기본 + 탑승 강화 + 무기 교체 즉시 토글 + 레벨 변경 비중복 + Boost 대시/몸체/불꽃) =====
                RunVerificationStep(results, "B1 쌍발 추진기 & Boost 대시", () =>
                {
                    combat.currentWeapon = drone;
                    playerObj.transform.position = testOrigin;
                    thrusterEffect.ApplyEffect(pm, 1);
                    runtime = ValkyrieRelicRuntime.GetOrCreate(pm);
                    runtime.FlushPendingRemovals();

                    float mountedMove = pm.currentPlayerData.moveSpeed;
                    float mountedDashCd = pm.currentPlayerData.dashCooldown;
                    float mountedDashDist = pm.EffectiveDashDistance;
                    if (Mathf.Abs(mountedMove - Mathf.Min(8f, baseMoveSpeed * 1.18f)) > 0.02f ||
                        Mathf.Abs(mountedDashCd - Mathf.Max(0.2f, baseDashCooldown * 0.92f)) > 0.01f ||
                        Mathf.Abs(mountedDashDist - baseDashDistance * 1.20f) > 0.02f)
                    {
                        throw new InvalidOperationException($"B1 탑승 중 추진기 스탯 불일치: move={mountedMove}, cd={mountedDashCd}, dist={mountedDashDist}");
                    }
                    if (!drone.IsThrusterVisualActive || !drone.BackRenderer.sprite.name.Contains("Boost") || !drone.FlameRenderer.enabled)
                    {
                        throw new InvalidOperationException("B1 탑승 중 Boost 몸체 또는 Flame 렌더러 미활성");
                    }

                    dashVfx.Play(Vector2.left, 3f, 0.25f);
                    if (!drone.DashEffectHost.LastBurstSpriteName.Contains("Boost") ||
                        !drone.DashEffectHost.LastGhostSpriteName.Contains("Boost"))
                    {
                        throw new InvalidOperationException("A3/B1 추진기+탑승 대시 Boost 시트 선택 실패");
                    }
                    runtime.HandleRoomTransitionCleanup();
                    if (drone.DashEffectHost.TotalActiveCount != 0)
                        throw new InvalidOperationException("A3 방 이동 정리 후 대시 잔상이 남음");

                    thrusterEffect.RemoveEffect(pm, 1);
                    thrusterEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    float level2MountedMove = pm.currentPlayerData.moveSpeed;
                    if (Mathf.Abs(level2MountedMove - Mathf.Min(8f, baseMoveSpeed * 1.20f)) > 0.02f)
                    {
                        throw new InvalidOperationException($"B1 레벨 2 재적용 스탯 불일치: {level2MountedMove}");
                    }

                    combat.currentWeapon = null;
                    runtime.StepSimulation(0f);
                    float unmountedMove = pm.currentPlayerData.moveSpeed;
                    float unmountedDashCd = pm.currentPlayerData.dashCooldown;
                    float unmountedDashDist = pm.EffectiveDashDistance;
                    if (Mathf.Abs(unmountedMove - baseMoveSpeed) > 0.02f ||
                        Mathf.Abs(unmountedDashCd - baseDashCooldown) > 0.01f ||
                        Mathf.Abs(unmountedDashDist - baseDashDistance) > 0.02f)
                    {
                        throw new InvalidOperationException($"B1 비탑승 전환 시 스탯 완전 해제 실패: move={unmountedMove}, cd={unmountedDashCd}, dist={unmountedDashDist}");
                    }
                    combat.currentWeapon = drone;
                    runtime.StepSimulation(0f);
                    results.Add($"PASS B1 쌍발 추진기 & Boost 대시: 탑승 전용 스탯(이속 {baseMoveSpeed:F2}->{level2MountedMove:F2}, 대시거리 {baseDashDistance:F2}->{mountedDashDist:F2}), 비탑승 시 완전 해제({unmountedMove:F2}/{unmountedDashDist:F2}), Boost 몸체·Flame·Boost 대시/방이동 정리 확인");
                });

                runtime = ValkyrieRelicRuntime.GetOrCreate(pm);
                MethodInfo runtimeUpdateMethod = typeof(ValkyrieRelicRuntime).GetMethod("Update", privateInstance);
                MethodInfo runtimeOnDisableMethod = typeof(ValkyrieRelicRuntime).GetMethod("OnDisable", privateInstance);
                MethodInfo runtimeOnEnableMethod = typeof(ValkyrieRelicRuntime).GetMethod("OnEnable", privateInstance);

                Action resetMountedBaseline = () =>
                {
                    if (!runtime.enabled)
                    {
                        runtime.enabled = true;
                        runtimeOnEnableMethod.Invoke(runtime, null);
                    }
                    playerObj.transform.position = testOrigin;
                    weaponPoint.localPosition = Vector3.zero;
                    weaponPoint.localRotation = Quaternion.identity;
                    weaponPoint.localScale = Vector3.one;
                    combat.currentWeapon = drone;
                    eightDir.ClearAimOverrideForVerification();
                    eightDir.SetMountPose(drone, true, drone.BobAmplitude, drone.BobPeriod);
                    drone.ApplyDirectionIndex(2);
                    SyncDroneSorting(drone, combat);
                    thrusterEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(0f);
                    pm.currentPlayerData.defense = 0f;
                };

                // ===== B3: 보호막 발생기 (이중 보정 방지 + 탑승/해제 10회 비율·진행도 유지 포함) =====
                RunVerificationStep(results, "B3 보호막 발생기", () =>
                {
                    resetMountedBaseline();
                    shieldEffect.RemoveEffect(pm, 1);
                    shieldEffect.RemoveEffect(pm, 2);
                    runtime.FlushPendingRemovals();

                    pm.currentPlayerData.defense = 0f;
                    health.InitializeHealth(100f);
                    health.ApplyShield(10f, pm);
                    health.TakeDamage(15f);
                    if (Mathf.Abs(health.CurrentShield) > 0.01f || Mathf.Abs(health.CurrentHealth - 95f) > 0.01f || health.DamageAbsorbCount != 0)
                    {
                        throw new InvalidOperationException($"B3 흡수기 미등록 기본 동작 변형: shield={health.CurrentShield}, hp={health.CurrentHealth}");
                    }

                    health.InitializeHealth(100f);
                    shieldEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    if (runtime.IsShieldUp || Mathf.Abs(runtime.ShieldRegenRemaining - 7f) > 0.05f || drone.IsShieldGlowActive)
                    {
                        throw new InvalidOperationException($"B3 장착 직후 대기 규칙 위반: up={runtime.IsShieldUp}, remain={runtime.ShieldRegenRemaining}");
                    }

                    runtime.StepSimulation(7.05f);
                    if (!runtime.IsShieldUp || Mathf.Abs(runtime.CurrentShield - 22.5f) > 0.05f ||
                        !drone.IsShieldGlowActive || runtime.ShieldVfxInstance == null ||
                        !runtime.ShieldVfxInstance.IsUsingBoostSheet ||
                        runtime.ShieldVfxInstance.transform.localScale != Vector3.one ||
                        runtime.ShieldVfxInstance.Renderer.flipX)
                    {
                        throw new InvalidOperationException($"B3 실드 생성/비주얼 검증 실패: shield={runtime.CurrentShield}, glow={drone.IsShieldGlowActive}");
                    }

                    health.ApplyShield(5f, pm);
                    int absorbBefore = health.DamageAbsorbCount;
                    health.TakeDamage(10f);
                    if (Mathf.Abs(runtime.CurrentShield - 12.5f) > 0.05f ||
                        Mathf.Abs(health.CurrentShield - 5f) > 0.05f ||
                        Mathf.Abs(health.CurrentHealth - 100f) > 0.05f ||
                        health.DamageAbsorbCount != absorbBefore + 1)
                    {
                        throw new InvalidOperationException("B3 부분 흡수 또는 CurrentShield 미혼합 검증 실패");
                    }

                    // 탑승/해제 10회 반복 시 비탑승에서는 흡수·VFX가 즉시 중단되고 실드 잔량(12.5/22.5)은 변동 없이 보존되어야 합니다.
                    for (int cycle = 0; cycle < 10; cycle++)
                    {
                        combat.currentWeapon = null;
                        runtime.StepSimulation(0f);
                        if (runtime.IsShieldUp ||
                            (runtime.ShieldVfxInstance != null && runtime.ShieldVfxInstance.State != ValkyrieShieldVisualState.Hidden) ||
                            Mathf.Abs(runtime.MaxShield - 22.5f) > 0.05f ||
                            Mathf.Abs(runtime.CurrentShield - 12.5f) > 0.05f)
                        {
                            throw new InvalidOperationException(
                                $"B3 무기 해제 {cycle + 1}회차 실드 중단/잔량 보존 실패: up={runtime.IsShieldUp}, {runtime.CurrentShield:F4}/{runtime.MaxShield:F2}");
                        }

                        combat.currentWeapon = drone;
                        runtime.StepSimulation(0f);
                        if (!runtime.IsShieldUp ||
                            Mathf.Abs(runtime.MaxShield - 22.5f) > 0.05f ||
                            Mathf.Abs(runtime.CurrentShield - 12.5f) > 0.05f)
                        {
                            throw new InvalidOperationException(
                                $"B3 무기 재탑승 {cycle + 1}회차 실드 잔량 복원 실패: up={runtime.IsShieldUp}, {runtime.CurrentShield:F4}/{runtime.MaxShield:F2}");
                        }
                    }

                    pm.currentPlayerData.defense = 0f;
                    health.TakeDamage(20f);
                    if (runtime.IsShieldUp || drone.IsShieldGlowActive ||
                        Mathf.Abs(runtime.ShieldRegenRemaining - 7f) > 0.05f ||
                        Mathf.Abs(health.CurrentShield) > 0.05f ||
                        Mathf.Abs(health.CurrentHealth - 97.5f) > 0.05f)
                    {
                        throw new InvalidOperationException($"B3 초과 피해 전달/파괴 실패: up={runtime.IsShieldUp}, glow={drone.IsShieldGlowActive}, cs={health.CurrentShield}, hp={health.CurrentHealth}");
                    }

                    // 재생 대기 진행 중에도 탑승/해제 10회 반복 시 남은 시간(4.0초)이 멈춘 채 보존되어야 합니다.
                    runtime.StepSimulation(3f);
                    float expectedRemain = 4f;
                    for (int cycle = 0; cycle < 10; cycle++)
                    {
                        combat.currentWeapon = null;
                        runtime.StepSimulation(0.5f);
                        if (Mathf.Abs(runtime.ShieldRegenRemaining - expectedRemain) > 0.08f)
                        {
                            throw new InvalidOperationException(
                                $"B3 재생 대기 중 해제 {cycle + 1}회차 타이머 정지/보존 실패: remain={runtime.ShieldRegenRemaining:F3} (기대 {expectedRemain:F3})");
                        }

                        combat.currentWeapon = drone;
                        runtime.StepSimulation(0f);
                        if (Mathf.Abs(runtime.ShieldRegenRemaining - expectedRemain) > 0.08f)
                        {
                            throw new InvalidOperationException(
                                $"B3 재생 대기 중 재탑승 {cycle + 1}회차 타이머 복원 실패: remain={runtime.ShieldRegenRemaining:F3} (기대 {expectedRemain:F3})");
                        }
                    }

                    float remainBeforeReapply = runtime.ShieldRegenRemaining;
                    shieldEffect.RemoveEffect(pm, 1);
                    shieldEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    if (Mathf.Abs(runtime.ShieldRegenRemaining - remainBeforeReapply) > 0.1f)
                    {
                        throw new InvalidOperationException("B3 레벨 변경 재적용 시 재생 대기 시간이 초기화되었습니다.");
                    }
                    results.Add("PASS B3 보호막 발생기: 흡수기 미등록 시 기존 동일, 장착 초기 대기, 흡수·CurrentShield 미혼합·초과피해 전달·파괴/글로우 즉시소등·탑승/해제 10회 실드비율 및 재생진행도 유지·레벨변경 타이머보존 확인");
                });

                // ===== B3-HUD & 피격 반응: 실드바 합산/숨김/복원/제거 + 피격 이펙트/파괴 타격 =====
                RunVerificationStep(results, "B3 실드바 HUD 및 피격 반응", () =>
                {
                    resetMountedBaseline();
                    shieldEffect.RemoveEffect(pm, 1);
                    shieldEffect.RemoveEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    health.InitializeHealth(100f);

                    GameObject uiRoot = new GameObject("VerifyHPBarRoot", typeof(RectTransform));
                    SceneManager.MoveGameObjectToScene(uiRoot, testScene);
                    int displayEventCount = 0;
                    Action<float, float> onDisplayChanged = (_, __) => displayEventCount++;
                    health.CustomShieldDisplayChanged += onDisplayChanged;
                    try
                    {
                        GameObject hpFillObj = new GameObject("HPFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        hpFillObj.transform.SetParent(uiRoot.transform, false);
                        Image hpFillImage = hpFillObj.GetComponent<Image>();
                        hpFillImage.type = Image.Type.Filled;

                        GameObject hpTextObj = new GameObject("HPText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                        hpTextObj.transform.SetParent(uiRoot.transform, false);
                        TextMeshProUGUI hpText = hpTextObj.GetComponent<TextMeshProUGUI>();

                        HPBarUI hpBar = uiRoot.AddComponent<HPBarUI>();
                        FieldInfo hpFillField = typeof(HPBarUI).GetField("hpFillImage", privateInstance);
                        FieldInfo hpTextField = typeof(HPBarUI).GetField("hpText", privateInstance);
                        FieldInfo shieldFillField = typeof(HPBarUI).GetField("shieldFillImage", privateInstance);
                        hpFillField.SetValue(hpBar, hpFillImage);
                        hpTextField.SetValue(hpBar, hpText);
                        hpBar.Construct(health);
                        InvokeOptionalLifecycle(hpBar, "OnEnable");

                        Func<Image> getShieldBar = () => shieldFillField.GetValue(hpBar) as Image;

                        // 1. 유물 장착 후 생성 시 표시값 확인
                        shieldEffect.ApplyEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        Image shieldBar = getShieldBar();
                        if (shieldBar == null || shieldBar.gameObject.activeSelf || hpText.text != "100")
                        {
                            throw new InvalidOperationException($"생성 전 실드바 상태 불일치: active={shieldBar?.gameObject.activeSelf}, text={hpText.text}");
                        }

                        runtime.StepSimulation(7.05f);
                        shieldBar = getShieldBar();
                        if (Mathf.Abs(health.CustomShieldCurrent - 22.5f) > 0.05f ||
                            Mathf.Abs(health.CustomShieldMax - 22.5f) > 0.05f ||
                            Mathf.Abs(health.CurrentShield) > 0.01f ||
                            !shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount - 1f) > 0.01f ||
                            shieldBar.sprite != shieldEffect.shieldBarSprite ||
                            hpText.text != "22.5")
                        {
                            throw new InvalidOperationException(
                                $"생성 시 실드바 불일치: custom={health.CustomShieldCurrent}/{health.CustomShieldMax}, active={shieldBar.gameObject.activeSelf}, fill={shieldBar.fillAmount}, text={hpText.text}");
                        }

                        // 값이 바뀌지 않는 시뮬레이션 스텝에서는 이벤트가 중복 발생하지 않아야 함
                        int eventsBeforeIdle = displayEventCount;
                        runtime.StepSimulation(0.05f);
                        if (displayEventCount != eventsBeforeIdle)
                        {
                            throw new InvalidOperationException($"값 미변경 스텝에서 CustomShieldDisplayChanged 중복 발생: +{displayEventCount - eventsBeforeIdle}");
                        }

                        // 2. 부분 흡수 1회 -> 표시값 갱신 + 피격 이펙트 1회 (오른쪽 방향)
                        int hitPlaysBefore = runtime.ShieldHitEffectPlayCount;
                        Vector2 rightHit = (Vector2)playerObj.transform.position + Vector2.right * 1.2f;
                        health.TakeDamage(10f, rightHit);
                        if (runtime.ShieldHitEffectPlayCount != hitPlaysBefore + 1 ||
                            runtime.ShieldHitEffects.Count != 1 ||
                            !runtime.ShieldHitEffects[0].gameObject.activeSelf ||
                            runtime.ShieldHitEffects[0].transform.position.x <= runtime.ShieldVfxInstance.transform.position.x + 0.1f ||
                            Mathf.Abs(health.CustomShieldCurrent - 12.5f) > 0.05f ||
                            !shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount - (12.5f / 22.5f)) > 0.01f ||
                            hpText.text != "12.5")
                        {
                            throw new InvalidOperationException(
                                $"부분 흡수 HUD/이펙트 불일치: plays={runtime.ShieldHitEffectPlayCount - hitPlaysBefore}, fill={shieldBar.fillAmount}, text={hpText.text}");
                        }

                        // 3. hitPoint == 플레이어 중심이면 위쪽 방향 + 비활성 인스턴스 재활용
                        runtime.ShieldHitEffects[0].gameObject.SetActive(false);
                        health.TakeDamage(2.5f, playerObj.transform.position);
                        if (runtime.ShieldHitEffectPlayCount != hitPlaysBefore + 2 ||
                            runtime.ShieldHitEffects.Count != 1 ||
                            !runtime.ShieldHitEffects[0].gameObject.activeSelf ||
                            runtime.ShieldHitEffects[0].transform.position.y <= runtime.ShieldVfxInstance.transform.position.y + 0.1f ||
                            Mathf.Abs(health.CustomShieldCurrent - 10f) > 0.05f ||
                            hpText.text != "10")
                        {
                            throw new InvalidOperationException(
                                $"중심 타격 방향/재활용 불일치: count={runtime.ShieldHitEffects.Count}, y={runtime.ShieldHitEffects[0].transform.position.y}, shieldY={runtime.ShieldVfxInstance.transform.position.y}, text={hpText.text}");
                        }

                        // 4. 무기 해제 시 숨김 & 재탑승 시 복원
                        combat.currentWeapon = null;
                        runtime.StepSimulation(0f);
                        if (Mathf.Abs(health.CustomShieldCurrent) > 0.01f ||
                            shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount) > 0.01f ||
                            hpText.text != "100")
                        {
                            throw new InvalidOperationException(
                                $"무기 해제 시 실드바 숨김 실패: custom={health.CustomShieldCurrent}, active={shieldBar.gameObject.activeSelf}, text={hpText.text}");
                        }

                        combat.currentWeapon = drone;
                        runtime.StepSimulation(0f);
                        if (Mathf.Abs(health.CustomShieldCurrent - 10f) > 0.05f ||
                            !shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount - (10f / 22.5f)) > 0.01f ||
                            hpText.text != "10")
                        {
                            throw new InvalidOperationException(
                                $"무기 재탑승 시 실드바 복원 실패: custom={health.CustomShieldCurrent}, active={shieldBar.gameObject.activeSelf}, fill={shieldBar.fillAmount}, text={hpText.text}");
                        }

                        // 5. 기존 실드(CurrentShield)와 동시 보유 시 합산 표시 (CurrentShield 분리는 유지)
                        health.ApplyShield(10f, pm);
                        float expectedCombinedFill = (10f + 10f) / (10f + 22.5f);
                        if (Mathf.Abs(health.CurrentShield - 10f) > 0.01f ||
                            Mathf.Abs(health.CustomShieldCurrent - 10f) > 0.05f ||
                            !shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount - expectedCombinedFill) > 0.01f ||
                            hpText.text != "20")
                        {
                            throw new InvalidOperationException(
                                $"기존+전용 실드 합산 불일치: fill={shieldBar.fillAmount} (기대 {expectedCombinedFill}), text={hpText.text}");
                        }

                        // 6. 파괴되는 타격 처리: 피격 이펙트 1회 + 기존 파괴 연출(Breaking) 유지 + 전용 표시값 0 + 기존 실드만 남음
                        int playsBeforeBreak = runtime.ShieldHitEffectPlayCount;
                        health.TakeDamage(10f, (Vector2)playerObj.transform.position + Vector2.left);
                        if (runtime.ShieldHitEffectPlayCount != playsBeforeBreak + 1 ||
                            runtime.ShieldVfxInstance.State != ValkyrieShieldVisualState.Breaking ||
                            Mathf.Abs(health.CustomShieldCurrent) > 0.01f ||
                            Mathf.Abs(health.CurrentShield - 10f) > 0.01f ||
                            !shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount - 1f) > 0.01f ||
                            hpText.text != "10")
                        {
                            throw new InvalidOperationException(
                                $"파괴 타격 처리 불일치: state={runtime.ShieldVfxInstance.State}, plays={runtime.ShieldHitEffectPlayCount - playsBeforeBreak}, custom={health.CustomShieldCurrent}, base={health.CurrentShield}, text={hpText.text}");
                        }

                        // 기존 실드 해제 시 바 완전 비활성화
                        health.ClearShield(pm);
                        if (shieldBar.gameObject.activeSelf || Mathf.Abs(shieldBar.fillAmount) > 0.01f || hpText.text != "100")
                        {
                            throw new InvalidOperationException($"실드 모두 소진 후 숨김 실패: active={shieldBar.gameObject.activeSelf}, text={hpText.text}");
                        }

                        // 7. 재생성 후 유물 제거 시 0 및 숨김
                        runtime.StepSimulation(7.05f);
                        if (!shieldBar.gameObject.activeSelf || hpText.text != "22.5")
                        {
                            throw new InvalidOperationException($"재생성 후 실드바 표시 실패: active={shieldBar.gameObject.activeSelf}, text={hpText.text}");
                        }
                        shieldEffect.RemoveEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                        if (Mathf.Abs(health.CustomShieldCurrent) > 0.01f ||
                            shieldBar.gameObject.activeSelf ||
                            Mathf.Abs(shieldBar.fillAmount) > 0.01f ||
                            hpText.text != "100")
                        {
                            throw new InvalidOperationException(
                                $"유물 제거 시 실드바 초기화 실패: custom={health.CustomShieldCurrent}, active={shieldBar.gameObject.activeSelf}, text={hpText.text}");
                        }
                    }
                    finally
                    {
                        health.CustomShieldDisplayChanged -= onDisplayChanged;
                        Object.DestroyImmediate(uiRoot);
                    }
                    results.Add("PASS B3 실드바 HUD 및 피격 반응: 생성/부분흡수/중심타격 위쪽방향·인스턴스재활용/해제숨김·재탑승복원/기존실드합산/파괴타격 Breaking유지+이펙트1회/유물제거0 및 실제 HPBarUI 활성·fillAmount·숫자·스프라이트 검증 완료");
                });

                // ===== B2: 폭탄 투하기 & 폭탄 로봇 =====
                GameObject enemyObj = CreateMockEnemy(testScene, testOrigin + new Vector3(3f, 0f, 0f), 500f, createdEnemyData);
                EnemyBase mockEnemy = enemyObj.GetComponent<EnemyBase>();
                Physics2D.SyncTransforms();

                RunVerificationStep(results, "B2 폭탄 투하기 & 폭탄 로봇", () =>
                {
                    resetMountedBaseline();
                    bombEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.HandleRoomTransitionCleanup();

                    enemyObj.transform.position = testOrigin + new Vector3(3f, 0f, 0f);
                    enemyObj.SetActive(false);
                    Physics2D.SyncTransforms();
                    if (runtime.TrySpawnBombBot(false) != null)
                        throw new InvalidOperationException("B2 적이 없는데 폭탄 로봇이 투하되었습니다.");
                    enemyObj.SetActive(true);
                    Physics2D.SyncTransforms();

                    ValkyrieBombBot bot1 = runtime.TrySpawnBombBot(false);
                    ValkyrieBombBot bot2 = runtime.TrySpawnBombBot(false);
                    ValkyrieBombBot bot3 = runtime.TrySpawnBombBot(false);
                    ValkyrieBombBot bot4 = runtime.TrySpawnBombBot(false);
                    if (bot1 == null || bot2 == null || bot3 == null || bot4 != null || runtime.ActiveBombBotCount != 3)
                        throw new InvalidOperationException($"B2 탑승 최대 3기 제한 실패: count={runtime.ActiveBombBotCount}");

                    float enemyHpBeforeDespawn = mockEnemy.CurrentHealth;
                    runtime.HandleRoomTransitionCleanup();
                    if (runtime.ActiveBombBotCount != 0 || Mathf.Abs(mockEnemy.CurrentHealth - enemyHpBeforeDespawn) > 0.01f)
                        throw new InvalidOperationException("B2 방 이동 정리 시 폭발 없이 해제 실패");

                    enemyObj.SetActive(false);
                    ValkyrieBombBot stateBot = runtime.TrySpawnBombBot(forceIgnoreCombatCheck: true);
                    if (stateBot.State != ValkyrieBombBotState.Fall) throw new InvalidOperationException("B2 초기 Fall 상태 불일치");
                    stateBot.Step(0.16f);
                    if (stateBot.State != ValkyrieBombBotState.Land) throw new InvalidOperationException($"B2 Land 전이 실패: {stateBot.State}");
                    stateBot.Step(0.20f);
                    if (stateBot.State != ValkyrieBombBotState.Idle) throw new InvalidOperationException($"B2 Idle 전이 실패: {stateBot.State}");

                    playerObj.transform.position = testOrigin + new Vector3(2.5f, 0f, 0f);
                    stateBot.Step(0.05f);
                    if (stateBot.State != ValkyrieBombBotState.FollowPlayer) throw new InvalidOperationException($"B2 FollowPlayer 전이 실패: {stateBot.State}");
                    playerObj.transform.position = stateBot.transform.position + new Vector3(0.5f, 0f, 0f);
                    stateBot.Step(0.05f);
                    if (stateBot.State != ValkyrieBombBotState.Idle) throw new InvalidOperationException($"B2 Idle 복귀(히스테리시스) 실패: {stateBot.State}");

                    enemyObj.SetActive(true);
                    enemyObj.transform.position = stateBot.transform.position + new Vector3(1.2f, 0f, 0f);
                    Physics2D.SyncTransforms();
                    stateBot.Step(0.05f);
                    if (stateBot.State != ValkyrieBombBotState.ChaseEnemy) throw new InvalidOperationException($"B2 ChaseEnemy 전이 실패: {stateBot.State}");

                    float hpPlayerBeforeBlast = health.CurrentHealth;
                    float hpEnemyBeforeBlast = mockEnemy.CurrentHealth;
                    for (int s = 0; s < 40 && stateBot.gameObject.activeSelf; s++)
                    {
                        stateBot.Step(0.05f);
                    }
                    if (stateBot.gameObject.activeSelf || mockEnemy.CurrentHealth >= hpEnemyBeforeBlast ||
                        Mathf.Abs(health.CurrentHealth - hpPlayerBeforeBlast) > 0.01f)
                    {
                        throw new InvalidOperationException($"B2 Arm→Explode 또는 아군 무피해 실패: enemyHp={mockEnemy.CurrentHealth}/{hpEnemyBeforeBlast}, playerHp={health.CurrentHealth}/{hpPlayerBeforeBlast}");
                    }

                    combat.currentWeapon = null;
                    runtime.StepSimulation(0f);
                    if (runtime.EffectiveMaxBombBots != 0 || runtime.TrySpawnBombBot(forceIgnoreCombatCheck: true) != null)
                        throw new InvalidOperationException($"B2 비탑승 시 투하 차단 실패: max={runtime.EffectiveMaxBombBots}");
                    combat.currentWeapon = drone;
                    runtime.StepSimulation(0f);
                    results.Add($"PASS B2 폭탄 투하기 & 로봇: 탑승 전용 최대 3기/비탑승 0기·투하 차단, Fall→Land→Idle→Follow→Idle→Chase→Arm→Explode 전이, 적 피해({hpEnemyBeforeBlast - mockEnemy.CurrentHealth:F1})/플레이어 무피해, 방 이동 무폭발 정리 확인");
                });

                // ===== B4: 집속 수정 레이저 =====
                GameObject enemy2Obj = CreateMockEnemy(testScene, testOrigin + new Vector3(4.2f, 0f, 0f), 500f, createdEnemyData);
                EnemyBase mockEnemy2 = enemy2Obj.GetComponent<EnemyBase>();

                GameObject wallObj = new GameObject("LaserVerifyWall");
                SceneManager.MoveGameObjectToScene(wallObj, testScene);
                wallObj.tag = "Wall";
                wallObj.transform.position = testOrigin + new Vector3(5.5f, 0f, 0f);
                BoxCollider2D wallCol = wallObj.AddComponent<BoxCollider2D>();
                wallCol.size = new Vector2(0.5f, 4f);

                RunVerificationStep(results, "B4 집속 수정 레이저", () =>
                {
                    resetMountedBaseline();
                    enemyObj.SetActive(true);
                    enemyObj.transform.position = testOrigin + new Vector3(2.5f, 0f, 0f);
                    enemy2Obj.SetActive(true);
                    enemy2Obj.transform.position = testOrigin + new Vector3(4.2f, 0f, 0f);
                    wallObj.transform.position = testOrigin + new Vector3(5.5f, 0f, 0f);
                    Physics2D.SyncTransforms();

                    crystalEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(4f);

                    float e1HpBefore = mockEnemy.CurrentHealth;
                    float e2HpBefore = mockEnemy2.CurrentHealth;
                    int firesBefore = runtime.LaserFireCount;

                    drone.ApplyDirectionIndex(3); // UpRight
                    if (!runtime.TriggerFocusLaser(Vector2.right))
                        throw new InvalidOperationException("B4 집속 수정 레이저 발사 실패");
                    if (Mathf.Abs(runtime.LaserCooldownRemaining - 3.5f) > 0.05f)
                        throw new InvalidOperationException($"B4 탑승 중 쿨타임(3.5초) 불일치: {runtime.LaserCooldownRemaining}");
                    if (runtime.LaserInstance.CurrentSortingOrder >= drone.BackRenderer.sortingOrder)
                        throw new InvalidOperationException($"B4 UpRight 방향에서 레이저가 몸체 뒤에 그려지지 않음 (laser={runtime.LaserInstance.CurrentSortingOrder}, back={drone.BackRenderer.sortingOrder})");

                    drone.ApplyDirectionIndex(2); // Right
                    bool verifiedTiledAndWall = false;
                    for (int s = 0; s < 35; s++)
                    {
                        runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                        if (runtime.LaserInstance.State == ValkyrieLaserState.Firing && !verifiedTiledAndWall)
                        {
                            if (runtime.LaserInstance.BeamRenderer.drawMode != SpriteDrawMode.Tiled ||
                                runtime.LaserInstance.BeamRenderer.transform.localScale != Vector3.one ||
                                !runtime.LaserInstance.HitWall ||
                                !runtime.LaserInstance.ImpactRenderer.enabled ||
                                runtime.LaserInstance.CurrentLength >= 6.5f)
                            {
                                throw new InvalidOperationException(
                                    $"B4 타일링/벽정지/충돌이펙트 실패: mode={runtime.LaserInstance.BeamRenderer.drawMode}, hitWall={runtime.LaserInstance.HitWall}, len={runtime.LaserInstance.CurrentLength}");
                            }
                            verifiedTiledAndWall = true;
                        }
                    }

                    if (!verifiedTiledAndWall || runtime.LaserInstance.TotalDamageTicks != 6 ||
                        mockEnemy.CurrentHealth >= e1HpBefore || mockEnemy2.CurrentHealth >= e2HpBefore ||
                        runtime.LaserFireCount != firesBefore + 1)
                    {
                        throw new InvalidOperationException(
                            $"B4 관통/틱수/재귀차단 검증 실패: ticks={runtime.LaserInstance.TotalDamageTicks}, e1Dmg={e1HpBefore - mockEnemy.CurrentHealth}, e2Dmg={e2HpBefore - mockEnemy2.CurrentHealth}, fires={runtime.LaserFireCount}");
                    }

                    float cdBeforeReapply = runtime.LaserCooldownRemaining;
                    crystalEffect.RemoveEffect(pm, 1);
                    crystalEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    if (Mathf.Abs(runtime.LaserCooldownRemaining - cdBeforeReapply) > 0.05f)
                    {
                        throw new InvalidOperationException("B4 레벨 변경 재적용 시 레이저 쿨타임이 초기화되었습니다.");
                    }
                    results.Add($"PASS B4 집속 수정 레이저: 예열→타일링 빔(Tiled/scale=1)→벽 정지·벽 적중 VFX, 관통 2적 6틱 피해(재귀 발동 0회), UpRight 몸체 뒤 정렬, 탑승 3.5초 쿨타임 및 레벨변경 보존 확인");
                });

                // ===== 리뷰 수정 검증 R1~R7 (각 단계가 자체 초기화 후 독립 실행) =====
                FieldInfo currentRoomField = typeof(DungeonManager).GetField("currentPlayerRoom", privateInstance);
                FieldInfo enteredRoomEventField = typeof(DungeonManager).GetField("PlayerEnteredRoom", privateInstance);
                FieldInfo resolverField = typeof(PlayerManager).GetField("objectResolver", privateInstance);

                GameObject dungeonObj1 = new GameObject("Stage2MockDungeon1");
                SceneManager.MoveGameObjectToScene(dungeonObj1, testScene);
                DungeonManager dm1 = dungeonObj1.AddComponent<DungeonManager>();

                GameObject dungeonObj2 = new GameObject("Stage2MockDungeon2");
                SceneManager.MoveGameObjectToScene(dungeonObj2, testScene);
                DungeonManager dm2 = dungeonObj2.AddComponent<DungeonManager>();

                Vector2Int originGrid = Vector2Int.FloorToInt((Vector2)testOrigin);
                RoomFirstDungeonGenerator.Room roomA = new RoomFirstDungeonGenerator.Room(originGrid + new Vector2Int(-4, -4), new Vector2Int(8, 8))
                {
                    id = 1,
                    center = (Vector2)testOrigin
                };
                RoomFirstDungeonGenerator.Room roomB = new RoomFirstDungeonGenerator.Room(originGrid + new Vector2Int(16, -4), new Vector2Int(8, 8))
                {
                    id = 2,
                    center = (Vector2)testOrigin + new Vector2(20f, 0f)
                };
                currentRoomField.SetValue(dm1, roomA);
                currentRoomField.SetValue(dm2, roomA);

                RunVerificationStep(results, "R1 늦은 DungeonManager 구독 및 교체", () =>
                {
                    resetMountedBaseline();
                    bombEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    var builder1 = new ContainerBuilder();
                    builder1.RegisterInstance(dm1);
                    builder1.RegisterInstance(pool);
                    IObjectResolver resolver1 = builder1.Build();
                    IObjectResolver resolver2 = null;
                    try
                    {
                        runtime.HandleRoomTransitionCleanup();
                        resolverField.SetValue(pm, resolver1);
                        runtime.StepSimulation(0f);
                        ValkyrieBombBot lateDmBot = runtime.TrySpawnBombBot(forceIgnoreCombatCheck: true);
                        if (lateDmBot == null || runtime.ActiveBombBotCount != 1)
                            throw new InvalidOperationException("R1 늦은 DungeonManager 검증용 로봇 생성 실패");

                        var dm1EnterDelegate = enteredRoomEventField.GetValue(dm1) as Action<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room>;
                        if (dm1EnterDelegate == null)
                            throw new InvalidOperationException("R1 늦은 DungeonManager에 PlayerEnteredRoom 구독이 등록되지 않았습니다.");
                        dm1EnterDelegate.Invoke(roomB, roomA);
                        if (runtime.ActiveBombBotCount != 0)
                            throw new InvalidOperationException("R1 늦은 DungeonManager PlayerEnteredRoom 호출 후 로봇이 정리되지 않았습니다.");

                        var builder2 = new ContainerBuilder();
                        builder2.RegisterInstance(dm2);
                        builder2.RegisterInstance(pool);
                        resolver2 = builder2.Build();
                        resolverField.SetValue(pm, resolver2);
                        runtime.StepSimulation(0f);

                        ValkyrieBombBot swapDmBot = runtime.TrySpawnBombBot(forceIgnoreCombatCheck: true);
                        if (swapDmBot == null || runtime.ActiveBombBotCount != 1)
                            throw new InvalidOperationException("R1 DungeonManager 교체 검증용 로봇 생성 실패");

                        var oldDm1Delegate = enteredRoomEventField.GetValue(dm1) as Action<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room>;
                        oldDm1Delegate?.Invoke(roomB, roomA);
                        if (runtime.ActiveBombBotCount != 1)
                            throw new InvalidOperationException("R1 교체된 이전 DungeonManager 구독이 해제되지 않았습니다.");

                        var dm2EnterDelegate = enteredRoomEventField.GetValue(dm2) as Action<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room>;
                        if (dm2EnterDelegate == null)
                            throw new InvalidOperationException("R1 새 DungeonManager 구독이 등록되지 않았습니다.");
                        dm2EnterDelegate.Invoke(roomB, roomA);
                        if (runtime.ActiveBombBotCount != 0)
                            throw new InvalidOperationException("R1 새 DungeonManager PlayerEnteredRoom 정리 실패");
                    }
                    finally
                    {
                        resolverField.SetValue(pm, null);
                        runtime.SetDungeonManager(null);
                        resolver1?.Dispose();
                        resolver2?.Dispose();
                    }
                    results.Add("PASS R1 늦은 DungeonManager 구독·교체: BindOwner 이후 늦은 DungeonManager 구독 및 교체 시 이전 대상 구독 해제 확인");
                });

                RunVerificationStep(results, "R4 현재 방 전투 판정", () =>
                {
                    resetMountedBaseline();
                    bombEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    var builder = new ContainerBuilder();
                    builder.RegisterInstance(dm2);
                    builder.RegisterInstance(pool);
                    IObjectResolver resolver = builder.Build();
                    try
                    {
                        runtime.HandleRoomTransitionCleanup();
                        resolverField.SetValue(pm, resolver);
                        runtime.StepSimulation(0f);

                        playerObj.transform.position = testOrigin;
                        enemyObj.SetActive(true);
                        enemy2Obj.SetActive(false);
                        mockEnemy.homeRoom = null;

                        // 먼저 같은 적이 현재 방 범위 안에서 정상 감지·투하되는지 확인(미감지 위양성 방지)
                        enemyObj.transform.position = testOrigin + new Vector3(2f, 0f, 0f);
                        Physics2D.SyncTransforms();
                        ValkyrieBombBot inRoomExtraBot = runtime.TrySpawnBombBot(false);
                        if (inRoomExtraBot == null)
                            throw new InvalidOperationException("R4 현재 방 범위 안의 추가 적(소환/허수아비)을 전투 대상으로 인정하지 않았습니다.");
                        runtime.HandleRoomTransitionCleanup();

                        // 이제 같은 적을 현재 방(8x8) 밖 옆방(거리 10, 18유닛 이내)으로 옮겨 미투하 확인
                        enemyObj.transform.position = testOrigin + new Vector3(10f, 0f, 0f);
                        Physics2D.SyncTransforms();
                        if (runtime.TrySpawnBombBot(false) != null)
                            throw new InvalidOperationException("R4 빈 현재 방에서 옆방 적(거리 10) 때문에 폭탄 로봇이 투하되었습니다.");

                        // homeRoom이 옆방(roomB)인 적은 경계 근처여도 미투하 확인
                        mockEnemy.homeRoom = roomB;
                        enemyObj.transform.position = testOrigin + new Vector3(2f, 0f, 0f);
                        Physics2D.SyncTransforms();
                        if (runtime.TrySpawnBombBot(false) != null)
                            throw new InvalidOperationException("R4 homeRoom이 옆방인 적 때문에 현재 방에서 폭탄 로봇이 투하되었습니다.");
                    }
                    finally
                    {
                        mockEnemy.homeRoom = null;
                        enemy2Obj.SetActive(true);
                        resolverField.SetValue(pm, null);
                        runtime.SetDungeonManager(null);
                        runtime.HandleRoomTransitionCleanup();
                        resolver?.Dispose();
                    }
                    results.Add("PASS R4 현재 방 전투 판정: 같은 적의 방 안 감지 선행 확인 후, 옆방 적(거리 10) 및 타 방 소속 적 미투하 확인");
                });

                RunVerificationStep(results, "R5 같은 방 순간이동 유지 및 보조 정리", () =>
                {
                    resetMountedBaseline();
                    bombEffect.ApplyEffect(pm, 1);
                    crystalEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    var builder = new ContainerBuilder();
                    builder.RegisterInstance(dm2);
                    builder.RegisterInstance(pool);
                    IObjectResolver resolver = builder.Build();
                    try
                    {
                        // R5 검증 동안 적을 꺼 자동 투하로 인한 로봇 수 증가를 차단합니다.
                        enemyObj.SetActive(false);
                        enemy2Obj.SetActive(false);
                        Physics2D.SyncTransforms();

                        runtime.HandleRoomTransitionCleanup();
                        resolverField.SetValue(pm, resolver);
                        playerObj.transform.position = testOrigin;
                        runtime.StepSimulation(4f);
                        runtime.HandleRoomTransitionCleanup();

                        ValkyrieBombBot teleBot = runtime.TrySpawnBombBot(forceIgnoreCombatCheck: true);
                        bool laserStartedForTele = runtime.TriggerFocusLaser(Vector2.right);
                        if (teleBot == null || !laserStartedForTele)
                            throw new InvalidOperationException("R5 같은 방 순간이동 검증 준비 실패");

                        runtimeUpdateMethod.Invoke(runtime, null);
                        playerObj.transform.position = testOrigin + new Vector3(7f, 0f, 0f);
                        runtimeUpdateMethod.Invoke(runtime, null);
                        bool teleBotActive = teleBot != null && teleBot.gameObject.activeInHierarchy;
                        bool teleBotTracked = teleBotActive && runtime.ActiveBombBots.Contains(teleBot);
                        ValkyrieLaserState laserState = runtime.LaserInstance != null ? runtime.LaserInstance.State : ValkyrieLaserState.Idle;
                        if (runtime.ActiveBombBotCount != 1 || !teleBotTracked || runtime.LaserInstance == null || !runtime.LaserInstance.IsBusy)
                        {
                            throw new InvalidOperationException(
                                $"R5 DungeonManager가 있는데 같은 방 7유닛 순간이동 후 유지 실패: count={runtime.ActiveBombBotCount}, teleBotActive={teleBotActive}, laserState={laserState}");
                        }

                        resolverField.SetValue(pm, null);
                        runtime.SetDungeonManager(null);
                        playerObj.transform.position = testOrigin + new Vector3(14f, 0f, 0f);
                        runtimeUpdateMethod.Invoke(runtime, null);
                        bool teleBotActiveAfterFallback = teleBot != null && teleBot.gameObject.activeInHierarchy;
                        ValkyrieLaserState laserStateAfterFallback = runtime.LaserInstance != null ? runtime.LaserInstance.State : ValkyrieLaserState.Idle;
                        if (runtime.ActiveBombBotCount != 0 || teleBotActiveAfterFallback || (runtime.LaserInstance != null && runtime.LaserInstance.IsBusy))
                        {
                            throw new InvalidOperationException(
                                $"R5 DungeonManager가 없을 때 6유닛 순간이동 보조 정리가 동작하지 않았습니다: count={runtime.ActiveBombBotCount}, teleBotActive={teleBotActiveAfterFallback}, laserState={laserStateAfterFallback}");
                        }
                    }
                    finally
                    {
                        enemyObj.SetActive(true);
                        enemy2Obj.SetActive(true);
                        Physics2D.SyncTransforms();
                        playerObj.transform.position = testOrigin;
                        resolverField.SetValue(pm, null);
                        runtime.SetDungeonManager(null);
                        runtime.HandleRoomTransitionCleanup();
                        resolver?.Dispose();
                    }
                    results.Add("PASS R5 순간이동 정리 분리: DungeonManager 존재 시 같은 방 7유닛 이동 후 teleBot·레이저 유지, 부재 시 6유닛 보조 정리 동작 확인");
                });

                RunVerificationStep(results, "R2 비활성/재활성 복구 및 실드 공짜 충전 차단", () =>
                {
                    resetMountedBaseline();
                    shieldEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();

                    health.InitializeHealth(100f);
                    pm.currentPlayerData.defense = 0f;
                    if (!runtime.IsShieldUp) runtime.StepSimulation(10f);
                    health.TakeDamage(runtime.CurrentShield + 1f);
                    runtime.StepSimulation(2f);
                    if (runtime.IsShieldUp || runtime.ShieldRegenRemaining <= 0.1f)
                        throw new InvalidOperationException($"R2 사전 조건(실드 재생 대기) 불일치: shieldUp={runtime.IsShieldUp}, regen={runtime.ShieldRegenRemaining}");
                    float regenBeforeDisable = runtime.ShieldRegenRemaining;
                    float moveSpeedBeforeDisable = pm.currentPlayerData.moveSpeed;

                    runtime.enabled = false;
                    runtimeOnDisableMethod.Invoke(runtime, null);
                    if (Mathf.Abs(pm.currentPlayerData.moveSpeed - baseMoveSpeed) > 0.02f || drone.IsThrusterVisualActive)
                        throw new InvalidOperationException(
                            $"R2 OnDisable 시 추진기 스탯/비주얼 해제가 누락되었습니다: move={pm.currentPlayerData.moveSpeed:F3}/{baseMoveSpeed:F3}, thrusterVis={drone.IsThrusterVisualActive}");

                    runtime.enabled = true;
                    runtimeOnEnableMethod.Invoke(runtime, null);
                    if (Mathf.Abs(pm.currentPlayerData.moveSpeed - moveSpeedBeforeDisable) > 0.02f ||
                        !drone.IsThrusterVisualActive ||
                        runtime.IsShieldUp ||
                        Mathf.Abs(runtime.ShieldRegenRemaining - regenBeforeDisable) > 0.1f ||
                        drone.IsShieldGlowActive)
                    {
                        throw new InvalidOperationException(
                            $"R2 비활성→재활성 복구 실패 또는 실드 공짜 충전 발생: move={pm.currentPlayerData.moveSpeed:F3}/{moveSpeedBeforeDisable:F3}, thrusterVis={drone.IsThrusterVisualActive}, shieldUp={runtime.IsShieldUp}, regen={runtime.ShieldRegenRemaining:F3}/{regenBeforeDisable:F3}, glow={drone.IsShieldGlowActive}, currentWeapon={combat.currentWeapon?.name}");
                    }

                    health.InitializeHealth(100f);
                    pm.currentPlayerData.defense = 0f;
                    runtime.StepSimulation(10f);
                    if (!runtime.IsShieldUp || !drone.IsShieldGlowActive)
                        throw new InvalidOperationException($"R2 실드 재생 실패: up={runtime.IsShieldUp}, glow={drone.IsShieldGlowActive}");
                    float shieldBeforeDisable = runtime.CurrentShield;
                    runtime.enabled = false;
                    runtimeOnDisableMethod.Invoke(runtime, null);
                    runtime.enabled = true;
                    runtimeOnEnableMethod.Invoke(runtime, null);
                    if (!runtime.IsShieldUp || !drone.IsShieldGlowActive || Mathf.Abs(runtime.CurrentShield - shieldBeforeDisable) > 0.01f)
                        throw new InvalidOperationException(
                            $"R2 실드 활성 상태 비활성→재활성 복구 실패: up={runtime.IsShieldUp}, glow={drone.IsShieldGlowActive}, shield={runtime.CurrentShield:F3}/{shieldBeforeDisable:F3}");
                    pm.currentPlayerData.defense = 0f;
                    health.TakeDamage(5f);
                    if (Mathf.Abs(runtime.CurrentShield - (shieldBeforeDisable - 5f)) > 0.05f || Mathf.Abs(health.CurrentHealth - 100f) > 0.01f)
                        throw new InvalidOperationException(
                            $"R2 재활성 후 전용 실드 흡수기가 복구되지 않았습니다: shield={runtime.CurrentShield:F3}/{shieldBeforeDisable - 5f:F3}, hp={health.CurrentHealth:F3}");
                    results.Add("PASS R2 비활성/재활성 복구: 추진기 스탯·비주얼·구독·흡수기 복구 및 꺼진 실드 공짜 충전 차단 확인");
                });

                RunVerificationStep(results, "R3 사망 처리 후 체력 재초기화", () =>
                {
                    resetMountedBaseline();
                    shieldEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();

                    health.InitializeHealth(100f);
                    pm.currentPlayerData.defense = 0f;
                    runtime.StepSimulation(10f);
                    if (!runtime.IsShieldUp || !drone.IsShieldGlowActive)
                        throw new InvalidOperationException("R3 사망 전 실드 준비 실패");
                    typeof(PlayerHealth).GetMethod("Die", privateInstance).Invoke(health, null);
                    if (runtime.IsShieldUp || runtime.CurrentShield > 0f || runtime.ShieldRegenRemaining <= 0.1f || drone.IsShieldGlowActive)
                    {
                        throw new InvalidOperationException(
                            $"R3 사망 시 실드/글로우 해제 실패: up={runtime.IsShieldUp}, cur={runtime.CurrentShield}, regen={runtime.ShieldRegenRemaining}, glow={drone.IsShieldGlowActive}");
                    }
                    health.InitializeHealth(100f);
                    pm.currentPlayerData.defense = 0f;
                    health.TakeDamage(10f);
                    if (Mathf.Abs(health.CurrentHealth - 90f) > 0.01f)
                        throw new InvalidOperationException($"R3 사망 후 재초기화된 체력이 보이지 않는 실드에 막혔습니다: hp={health.CurrentHealth}");
                    results.Add("PASS R3 사망 처리: 사망 시 실드 해제·재생 대기 시작·글로우 소등 및 재초기화 후 피해 정상 적용 확인");
                });

                RunVerificationStep(results, "R6 실드 피격 이벤트 분리", () =>
                {
                    resetMountedBaseline();
                    shieldEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();

                    health.InitializeHealth(100f);
                    pm.currentPlayerData.defense = 0f;
                    runtime.StepSimulation(10f);
                    health.ApplyShield(10f, pm);

                    int shieldHitCount = 0;
                    int customShieldHitCount = 0;
                    Action<Vector2> onShieldHit = _ => shieldHitCount++;
                    Action<Vector2> onCustomShieldHit = _ => customShieldHitCount++;
                    health.ShieldHit += onShieldHit;
                    health.CustomShieldHit += onCustomShieldHit;
                    try
                    {
                        health.TakeDamage(5f);
                        if (customShieldHitCount != 1 || shieldHitCount != 0)
                            throw new InvalidOperationException($"R6 전용 실드 단독 흡수 이벤트 불일치: custom={customShieldHitCount}, shield={shieldHitCount}");

                        float remainingDroneShield = runtime.CurrentShield;
                        health.TakeDamage(remainingDroneShield + 4f);
                        if (customShieldHitCount != 2 || shieldHitCount != 1 ||
                            Mathf.Abs(health.CurrentShield - 6f) > 0.05f || Mathf.Abs(health.CurrentHealth - 100f) > 0.05f)
                        {
                            throw new InvalidOperationException(
                                $"R6 두 실드 동시 흡수 이벤트 불일치: custom={customShieldHitCount}, shield={shieldHitCount}, cs={health.CurrentShield}, hp={health.CurrentHealth}");
                        }
                    }
                    finally
                    {
                        health.ShieldHit -= onShieldHit;
                        health.CustomShieldHit -= onCustomShieldHit;
                    }
                    results.Add("PASS R6 실드 피격 이벤트 분리: 전용 실드 단독 흡수 시 ShieldHit=0/CustomShieldHit=1, 동시 분할 흡수 시 ShieldHit=1회 확인");
                });

                RunVerificationStep(results, "R7 레이저 20개 트리거 뒤 벽 감지", () =>
                {
                    resetMountedBaseline();
                    crystalEffect.ApplyEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    wallObj.transform.position = testOrigin + new Vector3(5.5f, 0f, 0f);
                    var extraLaserTriggers = new List<GameObject>(20);
                    try
                    {
                        for (int i = 0; i < 20; i++)
                        {
                            GameObject trigObj = new GameObject($"LaserOverflowTrigger_{i}");
                            SceneManager.MoveGameObjectToScene(trigObj, testScene);
                            trigObj.transform.position = testOrigin + new Vector3(1.0f + i * 0.18f, 0f, 0f);
                            BoxCollider2D trigCol = trigObj.AddComponent<BoxCollider2D>();
                            trigCol.size = new Vector2(0.15f, 1.2f);
                            trigCol.isTrigger = true;
                            extraLaserTriggers.Add(trigObj);
                        }
                        Physics2D.SyncTransforms();

                        runtime.StepSimulation(4f);
                        if (!runtime.TriggerFocusLaser(Vector2.right))
                            throw new InvalidOperationException("R7 20개 트리거 테스트용 레이저 발사 실패");

                        bool hitWallWith20Triggers = false;
                        for (int s = 0; s < 25; s++)
                        {
                            runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                            if (runtime.LaserInstance.State == ValkyrieLaserState.Firing)
                            {
                                if (!runtime.LaserInstance.HitWall || runtime.LaserInstance.CurrentLength >= 5.6f)
                                {
                                    throw new InvalidOperationException(
                                        $"R7 경로에 20개 트리거가 있을 때 벽을 놓쳤습니다: hitWall={runtime.LaserInstance.HitWall}, len={runtime.LaserInstance.CurrentLength}");
                                }
                                hitWallWith20Triggers = true;
                                break;
                            }
                        }
                        if (!hitWallWith20Triggers)
                            throw new InvalidOperationException("R7 레이저가 Firing 단계에 도달하지 못했습니다.");
                        runtime.LaserInstance.CancelImmediate();
                    }
                    finally
                    {
                        for (int i = 0; i < extraLaserTriggers.Count; i++)
                        {
                            if (extraLaserTriggers[i] != null) Object.DestroyImmediate(extraLaserTriggers[i]);
                        }
                        Physics2D.SyncTransforms();
                    }
                    results.Add("PASS R7 레이저 벽 감지: 경로에 트리거 20개(>16) 존재 시에도 뒤쪽 벽 정상 차단 확인");
                });

                // ===== 8방향 탑승 확장(Down/Up) 및 위쪽 추진 불꽃 정렬 검증 (독립 4단계) =====
                MethodInfo eightDirAimMethod = typeof(PlayerEightDirectionSprite).GetMethod("UpdateDirectionFromAim", privateInstance);
                FieldInfo eightDirIdleField = typeof(PlayerEightDirectionSprite).GetField("idleSprites", privateInstance);
                FieldInfo eightDirBlinkField = typeof(PlayerEightDirectionSprite).GetField("blinkSprites", privateInstance);

                // (1) 탑승 중 8방향 시트·플레이어 첫 프레임·위쪽 추진 불꽃 앞/뒤 정렬 및 왕복 복원
                RunVerificationStep(results, "8방향 (1) 탑승 시트·플레이어·불꽃 순서", () =>
                {
                    resetMountedBaseline();
                    Sprite[] playerIdleSprites = eightDirIdleField?.GetValue(eightDir) as Sprite[];
                    if (eightDirAimMethod == null || playerIdleSprites == null || playerIdleSprites.Length < 8)
                    {
                        throw new InvalidOperationException("8방향 검증용 PlayerEightDirectionSprite 리플렉션 준비 실패");
                    }

                    var eightDirCases = new (int dir, Vector2 aim, ValkyrieFacing facing, bool flipX, string suffix, bool flameInFront)[]
                    {
                        (0, new Vector2(0f, -1f),  ValkyrieFacing.Down,      false, "Down_",      false),
                        (1, new Vector2(1f, -1f),  ValkyrieFacing.DownRight, false, "DownRight_", false),
                        (2, new Vector2(1f, 0f),   ValkyrieFacing.Right,     false, "Right_",     false),
                        (3, new Vector2(1f, 1f),   ValkyrieFacing.UpRight,   false, "UpRight_",   true),
                        (4, new Vector2(0f, 1f),   ValkyrieFacing.Up,        false, "Up_",        true),
                        (5, new Vector2(-1f, 1f),  ValkyrieFacing.UpRight,   true,  "UpRight_",   true),
                        (6, new Vector2(-1f, 0f),  ValkyrieFacing.Right,     true,  "Right_",     false),
                        (7, new Vector2(-1f, -1f), ValkyrieFacing.DownRight, true,  "DownRight_", false)
                    };

                    if (eightDir.UsesSixDirections)
                    {
                        throw new InvalidOperationException("탑승 중 PlayerEightDirectionSprite.UsesSixDirections가 false여야 합니다.");
                    }

                    // 기본(프리팹 기준) Flame sortingOrder 확인 (Right 방향에서 Back과 동일, Y > Back.Y)
                    drone.ApplyDirectionIndex(2);
                    SyncDroneSorting(drone, combat);
                    int baseFlameOrder = drone.FlameRenderer.sortingOrder;
                    if (baseFlameOrder != drone.BackRenderer.sortingOrder)
                    {
                        throw new InvalidOperationException($"기본 Flame 정렬 순서 불일치: flame={baseFlameOrder}, back={drone.BackRenderer.sortingOrder}");
                    }

                    foreach (bool boost in new[] { false, true })
                    {
                        drone.SetThrusterVisualActive(boost);
                        string backPrefixBase = boost ? "Valkyrie_Boost_Back_" : "Valkyrie_Back_";
                        string frontPrefixBase = boost ? "Valkyrie_Boost_Front_" : "Valkyrie_Front_";

                        foreach (var c in eightDirCases)
                        {
                            eightDirAimMethod.Invoke(eightDir, new object[] { c.aim });
                            eightDir.StepMountPose(0f, false);
                            drone.SyncPoseAndVisuals(0f);
                            SyncDroneSorting(drone, combat);

                            int expectedPlayerDir = playerSprite.flipX ? (8 - c.dir) % 8 : c.dir;
                            Sprite expectedPlayerSprite = playerIdleSprites[expectedPlayerDir];
                            if (eightDir.DirectionIndex != c.dir ||
                                eightDir.CurrentBaseSprite != expectedPlayerSprite ||
                                drone.CurrentFacing != c.facing ||
                                drone.CurrentFlipX != c.flipX ||
                                drone.BackRenderer.flipX != c.flipX ||
                                drone.FrontRenderer.flipX != c.flipX ||
                                drone.BackRenderer.sprite.texture.name != backPrefixBase + c.suffix.TrimEnd('_') ||
                                drone.FrontRenderer.sprite.texture.name != frontPrefixBase + c.suffix.TrimEnd('_'))
                            {
                                throw new InvalidOperationException(
                                    $"8방향 검증 실패(boost={boost}, dir={c.dir}): actualDir={eightDir.DirectionIndex}, facing={drone.CurrentFacing}, flipX={drone.CurrentFlipX}, back={drone.BackRenderer.sprite?.name}, front={drone.FrontRenderer.sprite?.name}, player={eightDir.CurrentBaseSprite?.name}/{expectedPlayerSprite?.name}");
                            }

                            int topFrontOrder = Mathf.Max(drone.FrontRenderer.sortingOrder, drone.ShieldGlowFrontRenderer.sortingOrder);
                            if (c.flameInFront)
                            {
                                if (drone.FlameRenderer.sortingOrder <= topFrontOrder)
                                {
                                    throw new InvalidOperationException(
                                        $"위쪽 방향(dir={c.dir}) 불꽃이 몸체 앞에 있지 않음: flame={drone.FlameRenderer.sortingOrder}, frontTop={topFrontOrder}");
                                }
                            }
                            else
                            {
                                if (drone.FlameRenderer.sortingOrder != baseFlameOrder ||
                                    drone.FlameRenderer.sortingOrder != drone.BackRenderer.sortingOrder ||
                                    drone.FlameRenderer.transform.localPosition.y <= drone.BackRenderer.transform.localPosition.y)
                                {
                                    throw new InvalidOperationException(
                                        $"비위쪽 방향(dir={c.dir}) 불꽃 순서 복원 실패: flameOrder={drone.FlameRenderer.sortingOrder}/{baseFlameOrder}, flameY={drone.FlameRenderer.transform.localPosition.y:F5}, backY={drone.BackRenderer.transform.localPosition.y:F5}");
                                }
                            }
                        }
                    }

                    // 방향을 여러 번 왕복해도 불꽃 정렬 순서가 드리프트 없이 복원되는지 확인
                    int[] toggleSequence = { 4, 0, 3, 2, 5, 6, 4, 1, 5, 7, 2 };
                    foreach (int dir in toggleSequence)
                    {
                        drone.ApplyDirectionIndex(dir);
                        SyncDroneSorting(drone, combat);
                        bool expectFront = dir == 3 || dir == 4 || dir == 5;
                        int topFrontOrder = Mathf.Max(drone.FrontRenderer.sortingOrder, drone.ShieldGlowFrontRenderer.sortingOrder);
                        if (expectFront && drone.FlameRenderer.sortingOrder <= topFrontOrder)
                            throw new InvalidOperationException($"불꽃 왕복 전환(dir={dir}) 앞 배치 실패");
                        if (!expectFront && drone.FlameRenderer.sortingOrder != baseFlameOrder)
                            throw new InvalidOperationException($"불꽃 왕복 전환(dir={dir}) 기본 순서 복원 실패: {drone.FlameRenderer.sortingOrder} != {baseFlameOrder}");
                    }

                    results.Add("PASS 8방향 (1) 탑승 시트·플레이어·불꽃 순서: Base/Boost 8방향 facing·flipX·Back/Front·플레이어 0프레임 일치, 위쪽(3/4/5) 불꽃 전면 배치 및 왕복 복원 확인");
                });

                // (2) 비탑승 6방향(1/3/5/7)·수직 데드존 유지 및 탑승 해제 순간 0/4 즉시 정리
                RunVerificationStep(results, "8방향 (2) 비탑승 6방향·해제 정리", () =>
                {
                    resetMountedBaseline();
                    Sprite[] playerIdleSprites = eightDirIdleField?.GetValue(eightDir) as Sprite[];
                    Sprite[] playerBlinkSprites = eightDirBlinkField?.GetValue(eightDir) as Sprite[];
                    if (eightDirAimMethod == null || playerIdleSprites == null || playerIdleSprites.Length < 16 ||
                        playerBlinkSprites == null || playerBlinkSprites.Length < 8)
                    {
                        throw new InvalidOperationException("비탑승 6방향 검증용 스프라이트 배열 준비 실패");
                    }

                    try
                    {
                        var dismountCases = new (Vector2 prevSideAim, Vector2 verticalAim, int expectedMountedDir, int expectedDismountDir)[]
                        {
                            (new Vector2(-1f, 0f), new Vector2(0f, -1f), 0, 7), // 좌 -> 아래 -> 해제 시 좌하(7)
                            (new Vector2(1f, 0f),  new Vector2(0f, -1f), 0, 1), // 우 -> 아래 -> 해제 시 우하(1)
                            (new Vector2(-1f, 0f), new Vector2(0f, 1f),  4, 5), // 좌 -> 위 -> 해제 시 좌상(5)
                            (new Vector2(1f, 0f),  new Vector2(0f, 1f),  4, 3)  // 우 -> 위 -> 해제 시 우상(3)
                        };
                        foreach (var dc in dismountCases)
                        {
                            eightDir.SetMountPose(drone, true, drone.BobAmplitude, drone.BobPeriod);
                            eightDirAimMethod.Invoke(eightDir, new object[] { dc.prevSideAim });
                            eightDirAimMethod.Invoke(eightDir, new object[] { dc.verticalAim });
                            eightDir.StepMountPose(0f, false);
                            if (eightDir.DirectionIndex != dc.expectedMountedDir)
                                throw new InvalidOperationException($"탑승 중 수직 조준 실패: {eightDir.DirectionIndex} != {dc.expectedMountedDir}");

                            // 해제 순간 즉시 6방향으로 정리되고 해당 방향의 대기(0/1) 또는 깜빡임 스프라이트로 갱신됨을 확인
                            eightDir.SetMountPose(drone, false);
                            int expectedPlayerDir = playerSprite.flipX ? (8 - dc.expectedDismountDir) % 8 : dc.expectedDismountDir;
                            Sprite actualBase = eightDir.CurrentBaseSprite;
                            bool matchesExpectedDirSprite = actualBase != null && (
                                actualBase == playerIdleSprites[expectedPlayerDir] ||
                                actualBase == playerIdleSprites[8 + expectedPlayerDir] ||
                                actualBase == playerBlinkSprites[expectedPlayerDir]);
                            if (!eightDir.UsesSixDirections ||
                                eightDir.DirectionIndex != dc.expectedDismountDir ||
                                !matchesExpectedDirSprite ||
                                playerSprite.sprite != actualBase)
                            {
                                throw new InvalidOperationException(
                                    $"탑승 해제 순간 0/4 정리 실패: uses6={eightDir.UsesSixDirections}, dir={eightDir.DirectionIndex}/{dc.expectedDismountDir}, base={actualBase?.name}, rendered={playerSprite.sprite?.name}, expectedDir={expectedPlayerDir}");
                            }
                        }

                        // 비탑승 상태에서 위/아래 조준 및 수직 데드존 좌우 유지 확인
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(0.25f, -1f) });
                        if (eightDir.DirectionIndex != 1) throw new InvalidOperationException($"비탑승 우하 조준 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(0f, -1f) }); // 수직 데드존: 우측 유지(1)
                        if (eightDir.DirectionIndex != 1) throw new InvalidOperationException($"비탑승 아래 데드존 우측 유지 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(-0.25f, -1f) });
                        if (eightDir.DirectionIndex != 7) throw new InvalidOperationException($"비탑승 좌하 조준 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(0f, -1f) }); // 수직 데드존: 좌측 유지(7)
                        if (eightDir.DirectionIndex != 7) throw new InvalidOperationException($"비탑승 아래 데드존 좌측 유지 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(-0.25f, 1f) });
                        if (eightDir.DirectionIndex != 5) throw new InvalidOperationException($"비탑승 좌상 조준 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(0f, 1f) }); // 수직 데드존: 좌측 유지(5)
                        if (eightDir.DirectionIndex != 5) throw new InvalidOperationException($"비탑승 위 데드존 좌측 유지 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(0.25f, 1f) });
                        if (eightDir.DirectionIndex != 3) throw new InvalidOperationException($"비탑승 우상 조준 실패: {eightDir.DirectionIndex}");
                        eightDirAimMethod.Invoke(eightDir, new object[] { new Vector2(0f, 1f) }); // 수직 데드존: 우측 유지(3)
                        if (eightDir.DirectionIndex != 3) throw new InvalidOperationException($"비탑승 위 데드존 우측 유지 실패: {eightDir.DirectionIndex}");
                    }
                    finally
                    {
                        eightDir.SetMountPose(drone, true, drone.BobAmplitude, drone.BobPeriod);
                        eightDir.StepMountPose(0f, false);
                    }

                    results.Add("PASS 8방향 (2) 비탑승 6방향·해제 정리: 해제 순간 0/4 직전 좌우 기준 1/3/5/7 즉시 정리·스프라이트 반영 및 비탑승 수직 데드존 유지 확인");
                });

                // (3) Down/Up 총구·레이저 좌표, 왼→오른 교대·반동 프레임, 원/근거리 탄환 방향
                RunVerificationStep(results, "8방향 (3) Down/Up 총구·반동·탄환", () =>
                {
                    resetMountedBaseline();
                    ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                    var verticalFireCases = new (int dir, ValkyrieFacing facing, Vector2 aimDir, Vector2 leftMuzzleExp, Vector2 rightMuzzleExp, Vector2 laserLocalExp, bool laserBehindExp, float closeDist)[]
                    {
                        (0, ValkyrieFacing.Down, Vector2.down, new Vector2(0.3375f, -0.4986f), new Vector2(-0.3375f, -0.4986f), new Vector2(0f, -0.343f), false, 0.35f),
                        (4, ValkyrieFacing.Up,   Vector2.up,   new Vector2(-0.3375f, 0.1748f), new Vector2(0.3375f, 0.1748f),  new Vector2(0f, 0.180f),  true,  0.15f)
                    };

                    try
                    {
                        foreach (var vc in verticalFireCases)
                        {
                            drone.SetThrusterVisualActive(false);
                            eightDirAimMethod.Invoke(eightDir, new object[] { vc.aimDir });
                            eightDir.StepMountPose(0f, false);
                            drone.SyncPoseAndVisuals(0f);

                            ValkyrieWeapon.GetMuzzleLocalOffsets(vc.facing, false, out Vector2 staticLeft, out Vector2 staticRight);
                            Vector2 expectedLeftLocal = vc.leftMuzzleExp + new Vector2(0f, drone.CurrentVerticalOffset);
                            Vector2 expectedRightLocal = vc.rightMuzzleExp + new Vector2(0f, drone.CurrentVerticalOffset);
                            if (Vector2.Distance(staticLeft, vc.leftMuzzleExp) > 0.0005f ||
                                Vector2.Distance(staticRight, vc.rightMuzzleExp) > 0.0005f ||
                                Vector2.Distance(drone.LeftMuzzle.localPosition, expectedLeftLocal) > 0.0005f ||
                                Vector2.Distance(drone.RightMuzzle.localPosition, expectedRightLocal) > 0.0005f)
                            {
                                throw new InvalidOperationException(
                                    $"{vc.facing} 총구 좌표 불일치: L={drone.LeftMuzzle.localPosition}, R={drone.RightMuzzle.localPosition}");
                            }

                            Vector2 laserLocal = ValkyrieWeapon.GetLaserLocalOffset(vc.facing, false);
                            Vector2 laserWorld = drone.GetLaserOriginWorldPosition(out bool drawBehind);
                            Vector2 expectedLaserWorld = drone.transform.TransformPoint(new Vector3(vc.laserLocalExp.x, vc.laserLocalExp.y + drone.CurrentVerticalOffset, 0f));
                            if (Vector2.Distance(laserLocal, vc.laserLocalExp) > 0.0005f ||
                                Vector2.Distance(laserWorld, expectedLaserWorld) > 0.001f ||
                                drawBehind != vc.laserBehindExp)
                            {
                                throw new InvalidOperationException(
                                    $"{vc.facing} 레이저 시작점/앞뒤 불일치: local={laserLocal}, behind={drawBehind}");
                            }

                            // 왼총부터 시작하도록 정렬
                            if (!drone.NextFireLeft)
                            {
                                ResetWeaponCooldown(drone);
                                drone.Attack(vc.aimDir, testOrigin + (Vector3)(vc.aimDir * 5f));
                                drone.StepRecoil(0.2f);
                                ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                            }

                            // 왼->오른 교대, 반동(1->2->0 / 3->4->0), 원거리 탄환 방향
                            Transform[] expMuzzles = { drone.LeftMuzzle, drone.RightMuzzle };
                            int[] expStartFrames = { 1, 3 };
                            for (int shot = 0; shot < 2; shot++)
                            {
                                ResetWeaponCooldown(drone);
                                drone.Attack(vc.aimDir, testOrigin + (Vector3)(vc.aimDir * 5f));
                                if (drone.firePoint != expMuzzles[shot] ||
                                    drone.CurrentFrameIndex != expStartFrames[shot] ||
                                    !drone.BackRenderer.sprite.name.EndsWith($"_{expStartFrames[shot]}", StringComparison.Ordinal) ||
                                    !drone.FrontRenderer.sprite.name.EndsWith($"_{expStartFrames[shot]}", StringComparison.Ordinal))
                                {
                                    throw new InvalidOperationException($"{vc.facing} {shot + 1}회차 교대/반동 1단계 불일치");
                                }
                                CollisionObject farBullet = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(c => c.gameObject.activeSelf);
                                Vector2 farVel = farBullet.GetComponent<Rigidbody2D>().velocity.normalized;
                                if (Vector2.Dot(farVel, vc.aimDir) < 0.95f)
                                {
                                    throw new InvalidOperationException($"{vc.facing} 원거리 탄환 방향 이탈: vel={farVel}");
                                }
                                ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);

                                drone.StepRecoil(0.05f);
                                int secondFrame = expStartFrames[shot] + 1;
                                if (drone.CurrentFrameIndex != secondFrame ||
                                    !drone.BackRenderer.sprite.name.EndsWith($"_{secondFrame}", StringComparison.Ordinal) ||
                                    !drone.FrontRenderer.sprite.name.EndsWith($"_{secondFrame}", StringComparison.Ordinal))
                                {
                                    throw new InvalidOperationException($"{vc.facing} {shot + 1}회차 반동 2단계 불일치");
                                }
                                drone.StepRecoil(0.06f);
                                if (drone.CurrentFrameIndex != 0)
                                    throw new InvalidOperationException($"{vc.facing} {shot + 1}회차 반동 복귀 실패");
                            }

                            // 근거리 직선 조준 시 탄환이 뒤로 가거나 심하게 꺾이지 않는지 확인
                            ResetWeaponCooldown(drone);
                            drone.Attack(vc.aimDir, testOrigin + (Vector3)(vc.aimDir * vc.closeDist));
                            CollisionObject closeBullet = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(c => c.gameObject.activeSelf);
                            Vector2 closeVel = closeBullet.GetComponent<Rigidbody2D>().velocity.normalized;
                            ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                            if (Vector2.Dot(closeVel, vc.aimDir) < 0.999f)
                            {
                                throw new InvalidOperationException($"{vc.facing} 근거리 탄환 방향 보정 실패: vel={closeVel}");
                            }
                        }
                    }
                    finally
                    {
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                    }

                    results.Add("PASS 8방향 (3) Down/Up 총구·반동·탄환: Down/Up 총구·레이저 좌표, 왼→오른 교대·반동(1→2/3→4→0), 원/근거리 탄환 방향 확인");
                });

                // (4) Down/Up 불꽃·보호막 글로우·대시 잔상 시트 선택 및 레이저 앞뒤 정렬
                RunVerificationStep(results, "8방향 (4) Down/Up 글로우·잔상·레이저", () =>
                {
                    resetMountedBaseline();
                    crystalEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.HandleRoomTransitionCleanup();

                    var verticalVisualCases = new (ValkyrieFacing facing, Vector2 aimDir, string suffix, bool laserBehindExp)[]
                    {
                        (ValkyrieFacing.Down, Vector2.down, "Down_", false),
                        (ValkyrieFacing.Up,   Vector2.up,   "Up_",   true)
                    };

                    try
                    {
                        foreach (var vc in verticalVisualCases)
                        {
                            eightDir.SetAimOverrideForVerification(vc.aimDir);
                            eightDirAimMethod.Invoke(eightDir, new object[] { vc.aimDir });
                            eightDir.StepMountPose(0f, false);

                            // Base 보호막 글로우 + Base 대시 잔상
                            drone.SetThrusterVisualActive(false);
                            drone.SetShieldGlowActive(true);
                            drone.SyncPoseAndVisuals(0f);
                            string vcDir = vc.suffix.TrimEnd('_');
                            if (drone.ShieldGlowBackRenderer.sprite.texture.name != "Valkyrie_ShieldGlow_Base_Back_" + vcDir ||
                                drone.ShieldGlowFrontRenderer.sprite.texture.name != "Valkyrie_ShieldGlow_Base_Front_" + vcDir)
                            {
                                throw new InvalidOperationException($"{vc.facing} Base 보호막 글로우 시트 불일치");
                            }
                            dashVfx.Play(vc.aimDir, 3f, 0.25f);
                            if (!drone.DashEffectHost.LastGhostSpriteName.Contains("_DashGhost_Base_" + vc.suffix))
                            {
                                throw new InvalidOperationException($"{vc.facing} Base 대시 잔상 시트 불일치: {drone.DashEffectHost.LastGhostSpriteName}");
                            }
                            drone.ClearDashEffects();

                            // Boost 불꽃 + Boost 보호막 글로우 + Boost 대시 잔상
                            drone.SetThrusterVisualActive(true);
                            drone.SetShieldGlowActive(true);
                            drone.SyncPoseAndVisuals(0f);
                            if (drone.FlameRenderer.sprite.texture.name != "Valkyrie_Flame_" + vcDir ||
                                drone.FlameRenderer.flipX ||
                                drone.ShieldGlowBackRenderer.sprite.texture.name != "Valkyrie_ShieldGlow_Boost_Back_" + vcDir ||
                                drone.ShieldGlowFrontRenderer.sprite.texture.name != "Valkyrie_ShieldGlow_Boost_Front_" + vcDir)
                            {
                                throw new InvalidOperationException(
                                    $"{vc.facing} Boost 불꽃/보호막 글로우 시트 불일치: flame={drone.FlameRenderer.sprite?.name}, glowB={drone.ShieldGlowBackRenderer.sprite?.name}, glowF={drone.ShieldGlowFrontRenderer.sprite?.name}");
                            }
                            dashVfx.Play(vc.aimDir, 3f, 0.25f);
                            if (!drone.DashEffectHost.LastGhostSpriteName.Contains("_DashGhost_Boost_" + vc.suffix))
                            {
                                throw new InvalidOperationException($"{vc.facing} Boost 대시 잔상 시트 불일치: {drone.DashEffectHost.LastGhostSpriteName}");
                            }
                            drone.ClearDashEffects();

                            // 레이저 앞/뒤 정렬 순서 (Up -> Back 뒤, Down -> Front 앞)
                            SyncDroneSorting(drone, combat);
                            runtime.StepSimulation(4f);
                            if (!runtime.TriggerFocusLaser(vc.aimDir))
                                throw new InvalidOperationException($"{vc.facing} 레이저 발동 실패");
                            if (vc.laserBehindExp)
                            {
                                if (runtime.LaserInstance.CurrentSortingOrder >= drone.BackRenderer.sortingOrder)
                                    throw new InvalidOperationException($"{vc.facing} 레이저가 몸체 뒤에 그려지지 않음: laser={runtime.LaserInstance.CurrentSortingOrder}, back={drone.BackRenderer.sortingOrder}");
                            }
                            else
                            {
                                if (runtime.LaserInstance.CurrentSortingOrder <= drone.FrontRenderer.sortingOrder)
                                    throw new InvalidOperationException($"{vc.facing} 레이저가 몸체 앞에 그려지지 않음: laser={runtime.LaserInstance.CurrentSortingOrder}, front={drone.FrontRenderer.sortingOrder}");
                            }
                            runtime.HandleRoomTransitionCleanup();
                        }
                    }
                    finally
                    {
                        eightDir.ClearAimOverrideForVerification();
                        drone.ClearDashEffects();
                        drone.SetShieldGlowActive(false);
                        runtime.HandleRoomTransitionCleanup();
                    }

                    results.Add("PASS 8방향 (4) Down/Up 글로우·잔상·레이저: Down/Up 불꽃·Base/Boost 보호막 글로우·대시 잔상 시트 및 레이저 앞(Down)/뒤(Up) 정렬 확인");
                });

                // ===== 06단계 검증 (독립 3단계): 레이저 발사부 / 총 탄도 / 대시 시선·불꽃 =====
                RunVerificationStep(results, "06단계 (1) 레이저 발사부·오프셋·정렬·소멸", () =>
                {
                    resetMountedBaseline();
                    crystalEffect.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.HandleRoomTransitionCleanup();

                    Vector3 origWallPos = wallObj.transform.position;
                    try
                    {
                        enemyObj.SetActive(true);
                        enemyObj.transform.position = testOrigin + new Vector3(2.5f, 0f, 0f);
                        enemy2Obj.SetActive(false);
                        wallObj.transform.position = testOrigin + new Vector3(5.5f, 0f, 0f);
                        Physics2D.SyncTransforms();

                        eightDirAimMethod.Invoke(eightDir, new object[] { Vector2.right });
                        eightDir.StepMountPose(0f, false);
                        drone.SyncPoseAndVisuals(0f);
                        SyncDroneSorting(drone, combat);

                        float hpBefore = mockEnemy.CurrentHealth;
                        runtime.StepSimulation(4f);
                        if (!runtime.TriggerFocusLaser(Vector2.right))
                            throw new InvalidOperationException("06단계 레이저 발사 실패");

                        ValkyrieLaser laser = runtime.LaserInstance;
                        if (laser == null || laser.RootSortingGroup == null ||
                            laser.RootSortingGroup.sortingOrder != laser.CurrentSortingOrder ||
                            laser.BeamRenderer.sortingOrder != 0 ||
                            laser.ImpactRenderer.sortingOrder != 1 ||
                            laser.MuzzleRenderer.sortingOrder != 2 ||
                            laser.ChargeRenderer.sortingOrder != 2 ||
                            Mathf.Abs(laser.BeamVisualStartOffset - 0.25f) > 0.0005f)
                        {
                            throw new InvalidOperationException(
                                $"06단계 레이저 SortingGroup/내부순서/오프셋 불일치: group={laser?.RootSortingGroup != null}, beam={laser?.BeamRenderer?.sortingOrder}, impact={laser?.ImpactRenderer?.sortingOrder}, muzzle={laser?.MuzzleRenderer?.sortingOrder}, charge={laser?.ChargeRenderer?.sortingOrder}, offset={laser?.BeamVisualStartOffset}");
                        }

                        // Charging -> Firing 진입
                        for (int s = 0; s < 20 && laser.State == ValkyrieLaserState.Charging; s++)
                        {
                            runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                        }
                        if (laser.State != ValkyrieLaserState.Firing)
                            throw new InvalidOperationException($"06단계 레이저 Firing 미진입: {laser.State}");

                        float beamStart = laser.BeamRenderer.transform.localPosition.x - laser.BeamRenderer.size.x * 0.5f;
                        float beamEnd = laser.BeamRenderer.transform.localPosition.x + laser.BeamRenderer.size.x * 0.5f;
                        if (!laser.MuzzleRenderer.enabled ||
                            laser.MuzzleRenderer.transform.localPosition != Vector3.zero ||
                            !laser.BeamRenderer.enabled ||
                            Mathf.Abs(beamStart - 0.25f) > 0.002f ||
                            Mathf.Abs(beamEnd - laser.CurrentLength) > 0.002f)
                        {
                            throw new InvalidOperationException(
                                $"06단계 빔 시작 오프셋/끝점 또는 발사부 위치 불일치: muzzlePos={laser.MuzzleRenderer.transform.localPosition}, beamStart={beamStart:F4}, beamEnd={beamEnd:F4}, len={laser.CurrentLength:F4}");
                        }

                        // Firing 중 발사부 0~3 반복 후 Ending 진입
                        bool enteredEnding = false;
                        for (int s = 0; s < 20; s++)
                        {
                            if (laser.State == ValkyrieLaserState.Firing)
                            {
                                string mName = laser.MuzzleRenderer.sprite != null ? laser.MuzzleRenderer.sprite.name : string.Empty;
                                if (!mName.EndsWith("_0") && !mName.EndsWith("_1") && !mName.EndsWith("_2") && !mName.EndsWith("_3"))
                                    throw new InvalidOperationException($"06단계 Firing 중 발사부 프레임 범위 이탈: {mName}");
                            }
                            runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                            if (laser.State == ValkyrieLaserState.Ending)
                            {
                                enteredEnding = true;
                                break;
                            }
                        }
                        if (!enteredEnding || !laser.MuzzleRenderer.enabled ||
                            !laser.MuzzleRenderer.sprite.name.EndsWith("_4", StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException(
                                $"06단계 Ending 진입 시 발사부 소멸 4번 프레임 미표시: ending={enteredEnding}, enabled={laser.MuzzleRenderer.enabled}, sprite={laser.MuzzleRenderer.sprite?.name}");
                        }

                        runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                        if (!laser.MuzzleRenderer.enabled || !laser.MuzzleRenderer.sprite.name.EndsWith("_5", StringComparison.Ordinal))
                            throw new InvalidOperationException($"06단계 Ending 발사부 5번 프레임 불일치: {laser.MuzzleRenderer.sprite?.name}");

                        runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                        if (!laser.MuzzleRenderer.enabled || !laser.MuzzleRenderer.sprite.name.EndsWith("_6", StringComparison.Ordinal))
                            throw new InvalidOperationException($"06단계 Ending 발사부 6번 프레임 불일치: {laser.MuzzleRenderer.sprite?.name}");

                        runtime.StepSimulation(0.06f, overrideLaserAim: Vector2.right);
                        if (laser.State != ValkyrieLaserState.Idle || laser.MuzzleRenderer.enabled || laser.BeamRenderer.enabled)
                            throw new InvalidOperationException($"06단계 Ending 종료 정리 실패: state={laser.State}, muzzle={laser.MuzzleRenderer.enabled}, beam={laser.BeamRenderer.enabled}");

                        if (laser.TotalDamageTicks != 6 || mockEnemy.CurrentHealth >= hpBefore)
                            throw new InvalidOperationException($"06단계 피해 틱/피해량 변형: ticks={laser.TotalDamageTicks}, dmg={hpBefore - mockEnemy.CurrentHealth}");

                        // 가까운 벽(< 0.25유닛): 빔 렌더러 꺼짐(음수/뒤집힌 크기 없음), 발사부 유지
                        Vector2 laserOrigin = drone.GetLaserOriginWorldPosition(out _);
                        wallObj.transform.position = new Vector3(laserOrigin.x + 0.15f + 0.25f, laserOrigin.y, 0f);
                        Physics2D.SyncTransforms();
                        runtime.StepSimulation(4f);
                        if (!runtime.TriggerFocusLaser(Vector2.right))
                            throw new InvalidOperationException("06단계 근접 벽 레이저 발사 실패");
                        for (int s = 0; s < 20 && laser.State == ValkyrieLaserState.Charging; s++)
                        {
                            runtime.StepSimulation(0.05f, overrideLaserAim: Vector2.right);
                        }
                        if (!laser.HitWall || laser.CurrentLength >= 0.25f || laser.BeamRenderer.enabled || !laser.MuzzleRenderer.enabled)
                        {
                            throw new InvalidOperationException(
                                $"06단계 근접 벽 처리 실패: hitWall={laser.HitWall}, len={laser.CurrentLength:F4}, beamEnabled={laser.BeamRenderer.enabled}, muzzleEnabled={laser.MuzzleRenderer.enabled}");
                        }
                        runtime.HandleRoomTransitionCleanup();
                    }
                    finally
                    {
                        wallObj.transform.position = origWallPos;
                        enemy2Obj.SetActive(true);
                        Physics2D.SyncTransforms();
                        runtime.HandleRoomTransitionCleanup();
                    }

                    results.Add("PASS 06단계 (1) 레이저 발사부·오프셋·정렬·소멸: 7프레임·원점 위치·0.25f 시작 오프셋/끝점 불변·근접 벽 빔 숨김·SortingGroup(0/1/2/2)·Ending 4→5→6 소멸·6틱 피해 불변 확인");
                });

                RunVerificationStep(results, "06단계 (2) 총 탄도 수렴거리(교차 없음)", () =>
                {
                    resetMountedBaseline();
                    ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);

                    const float bulletRange = 32f; // AutoReturnToPool.returnDelay(2s) * projectileSpeed(16)
                    if (drone.ShotConvergeDistance < bulletRange)
                    {
                        throw new InvalidOperationException($"06단계 shotConvergeDistance가 탄환 사거리(32유닛)보다 작음: {drone.ShotConvergeDistance}");
                    }

                    Vector2[] eightAims =
                    {
                        new Vector2(0f, -1f),
                        new Vector2(1f, -1f).normalized,
                        new Vector2(1f, 0f),
                        new Vector2(1f, 1f).normalized,
                        new Vector2(0f, 1f),
                        new Vector2(-1f, 1f).normalized,
                        new Vector2(-1f, 0f),
                        new Vector2(-1f, -1f).normalized
                    };
                    float[] distances = { 0.3f, 1f, 3f, 8f };

                    GameObject cloneObj = null;
                    try
                    {
                        foreach (Vector2 aimDir in eightAims)
                        {
                            eightDirAimMethod.Invoke(eightDir, new object[] { aimDir });
                            eightDir.StepMountPose(0f, false);
                            drone.SyncPoseAndVisuals(0f);

                            foreach (float dist in distances)
                            {
                                Vector3 target = testOrigin + (Vector3)(aimDir * dist);

                                if (!drone.NextFireLeft)
                                {
                                    ResetWeaponCooldown(drone);
                                    drone.Attack(aimDir, target);
                                    ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                                }

                                ResetWeaponCooldown(drone);
                                drone.Attack(aimDir, target);
                                Vector2 posL = drone.LeftMuzzle.position;
                                Vector2 dirL = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                                    .First(c => c.gameObject.activeSelf).GetComponent<Rigidbody2D>().velocity.normalized;
                                ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);

                                ResetWeaponCooldown(drone);
                                drone.Attack(aimDir, target);
                                Vector2 posR = drone.RightMuzzle.position;
                                Vector2 dirR = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                                    .First(c => c.gameObject.activeSelf).GetComponent<Rigidbody2D>().velocity.normalized;
                                ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);

                                if (Vector2.Dot(dirL, aimDir) < 0.9f || Vector2.Dot(dirR, aimDir) < 0.9f)
                                {
                                    throw new InvalidOperationException(
                                        $"06단계 탄환 후방/이탈 발사(aim={aimDir}, dist={dist}): dirL={dirL}, dirR={dirR}");
                                }

                                float det = dirL.x * dirR.y - dirL.y * dirR.x;
                                if (Mathf.Abs(det) > 1e-5f)
                                {
                                    Vector2 diff = posR - posL;
                                    float tL = (diff.x * dirR.y - diff.y * dirR.x) / det;
                                    float tR = (diff.x * dirL.y - diff.y * dirL.x) / det;
                                    if (tL > 0f && tR > 0f && tL < bulletRange - 0.1f && tR < bulletRange - 0.1f)
                                    {
                                        throw new InvalidOperationException(
                                            $"06단계 사거리({bulletRange}) 내 탄도 교차 감지(aim={aimDir}, dist={dist}): tL={tL:F2}, tR={tR:F2}");
                                    }
                                }
                            }
                        }

                        // 분신도 본체 좌우 총구 중점 기준으로 동일한 탄도 규칙 적용 확인
                        eightDirAimMethod.Invoke(eightDir, new object[] { Vector2.right });
                        eightDir.StepMountPose(0f, false);
                        drone.SyncPoseAndVisuals(0f);
                        if (!drone.NextFireLeft)
                        {
                            ResetWeaponCooldown(drone);
                            drone.Attack(Vector2.right, testOrigin + new Vector3(3f, 0f, 0f));
                            ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                        }

                        ResetWeaponCooldown(drone);
                        drone.Attack(Vector2.right, testOrigin + new Vector3(3f, 0f, 0f));
                        Vector2 ownerLeftDir = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                            .First(c => c.gameObject.activeSelf).GetComponent<Rigidbody2D>().velocity.normalized;
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);

                        cloneObj = (GameObject)PrefabUtility.InstantiatePrefab(droneData.weaponPrefab.gameObject, testScene);
                        cloneObj.transform.SetParent(weaponPoint, false);
                        ValkyrieWeapon clone = cloneObj.GetComponent<ValkyrieWeapon>();
                        clone.IsCloneWeapon = true;
                        clone.firePoint = drone.LeftMuzzle;
                        clone.BindCloneMuzzleOwner(drone);
                        foreach (SpriteRenderer sr in clone.GetComponentsInChildren<SpriteRenderer>(true)) sr.enabled = false;
                        InvokeOptionalLifecycle(clone, "Awake");
                        clone.Initialize(droneData);
                        ResetWeaponCooldown(clone);
                        clone.Attack(Vector2.right, testOrigin + new Vector3(3f, 0f, 0f));
                        Vector2 cloneLeftDir = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                            .First(c => c.gameObject.activeSelf).GetComponent<Rigidbody2D>().velocity.normalized;
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);

                        if (Vector2.Dot(ownerLeftDir, cloneLeftDir) < 0.9999f)
                        {
                            throw new InvalidOperationException($"06단계 분신 탄도 불일치: owner={ownerLeftDir}, clone={cloneLeftDir}");
                        }

                        // 근거리 경계각(Right +28.5도, 거리 0.86)에서 15도 안전장치 동작 확인
                        eightDirAimMethod.Invoke(eightDir, new object[] { Vector2.right });
                        eightDir.StepMountPose(0f, false);
                        drone.SyncPoseAndVisuals(0f);
                        float edgeRad = 28.5f * Mathf.Deg2Rad;
                        Vector2 edgeAim = new Vector2(Mathf.Cos(edgeRad), Mathf.Sin(edgeRad));
                        Vector3 edgeTarget = testOrigin + (Vector3)(edgeAim * 0.86f);
                        ResetWeaponCooldown(drone);
                        drone.Attack(edgeAim, edgeTarget);
                        Vector2 clampedDir = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                            .First(c => c.gameObject.activeSelf).GetComponent<Rigidbody2D>().velocity.normalized;
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                        float clampedAngle = Vector2.Angle(edgeAim, clampedDir);
                        if (clampedAngle > 16f)
                        {
                            throw new InvalidOperationException($"06단계 근거리 15도 편차 제한 실패: angle={clampedAngle:F2}deg");
                        }
                    }
                    finally
                    {
                        ReturnAllActiveByType<CollisionObject>(poolRoot, pool, droneData.projectilePrefab.name);
                        if (cloneObj != null) Object.DestroyImmediate(cloneObj);
                    }

                    results.Add($"PASS 06단계 (2) 총 탄도 수렴거리: shotConvergeDistance={drone.ShotConvergeDistance:F1}(>=사거리 32유닛), 8방향×4거리(0.3/1/3/8) 교차·후방발사 0건 및 분신 동일 탄도 확인");
                });

                RunVerificationStep(results, "06단계 (3) 탑승 대시 시선·분사·불꽃 단계", () =>
                {
                    resetMountedBaseline();
                    PlayerController playerCtrl = playerObj.GetComponent<PlayerController>();
                    Rigidbody2D playerRb = playerObj.GetComponent<Rigidbody2D>();
                    MethodInfo updateDirMethod = typeof(PlayerEightDirectionSprite).GetMethod("UpdateDirection", privateInstance);
                    if (playerCtrl == null || playerRb == null || updateDirMethod == null)
                        throw new InvalidOperationException("06단계 대시 시선 검증용 컴포넌트/메서드 누락");

                    try
                    {
                        // 탑승 중 마우스=오른쪽(dir 2) 고정 상태에서 오른쪽/위/왼쪽 대시
                        eightDir.SetAimOverrideForVerification(Vector2.right);
                        eightDirAimMethod.Invoke(eightDir, new object[] { Vector2.right });
                        eightDir.StepMountPose(0f, false);
                        drone.SetThrusterVisualActive(true);
                        drone.SyncPoseAndVisuals(0f);

                        var dashCases = new (string label, Vector2 dashDir, float expectedBurstDeg, int expectedFlameBand)[]
                        {
                            ("전방(오른쪽)", Vector2.right, 0f,   12), // dot=+1.0 > 0.3 -> Dash
                            ("측면(위쪽)",   Vector2.up,    90f,  6),  // dot=0.0 (-0.3~0.3) -> Move
                            ("후방(왼쪽)",   Vector2.left,  180f, 0)   // dot=-1.0 < -0.3 -> Idle
                        };

                        foreach (var dc in dashCases)
                        {
                            playerCtrl.IsDashing = true;
                            playerRb.velocity = dc.dashDir * 10f;
                            updateDirMethod.Invoke(eightDir, new object[] { true });
                            if (eightDir.DirectionIndex != 2)
                                throw new InvalidOperationException($"06단계 탑승 중 {dc.label} 대시에서 시선이 바뀜: dir={eightDir.DirectionIndex}");

                            dashVfx.Play(dc.dashDir, 3f, 0.25f);
                            if (drone.CurrentFacing != ValkyrieFacing.Right || drone.CurrentFlipX ||
                                !drone.DashEffectHost.LastGhostSpriteName.Contains("_DashGhost_Boost_Right_"))
                            {
                                throw new InvalidOperationException(
                                    $"06단계 탑승 {dc.label} 대시 첫 잔상 시선 불일치: facing={drone.CurrentFacing}, flipX={drone.CurrentFlipX}, ghost={drone.DashEffectHost.LastGhostSpriteName}");
                            }

                            SpriteRenderer burstSr = drone.DashEffectHost.GetComponentsInChildren<SpriteRenderer>(false)
                                .FirstOrDefault(sr => sr.sprite != null && sr.sprite.name.Contains("DashBurst"));
                            if (burstSr == null)
                                throw new InvalidOperationException($"06단계 {dc.label} 대시 분사 렌더러 미생성");
                            float burstAngle = burstSr.transform.eulerAngles.z;
                            if (Mathf.Abs(Mathf.DeltaAngle(burstAngle, dc.expectedBurstDeg)) > 1f)
                                throw new InvalidOperationException($"06단계 {dc.label} 대시 분사 각도 불일치: {burstAngle:F1} != {dc.expectedBurstDeg:F1}");

                            int flameBand = drone.CurrentFlameStateBand;
                            string flameName = drone.FlameRenderer.sprite != null ? drone.FlameRenderer.sprite.name : string.Empty;
                            int lastUnderscore = flameName.LastIndexOf('_');
                            int flameIdx = lastUnderscore >= 0 && int.TryParse(flameName.Substring(lastUnderscore + 1), out int parsed) ? parsed : -1;
                            if (flameBand != dc.expectedFlameBand || flameIdx < dc.expectedFlameBand || flameIdx >= dc.expectedFlameBand + 6)
                            {
                                throw new InvalidOperationException(
                                    $"06단계 {dc.label} 대시 불꽃 단계 불일치: band={flameBand}/{dc.expectedFlameBand}, sprite={flameName}");
                            }

                            drone.ClearDashEffects();
                        }

                        // 정지 시 불꽃 Idle 확인
                        playerCtrl.IsDashing = false;
                        playerRb.velocity = Vector2.zero;
                        drone.SyncPoseAndVisuals(0f);
                        if (drone.CurrentFlameStateBand != 0)
                            throw new InvalidOperationException($"06단계 정지 시 불꽃 Idle 불일치: band={drone.CurrentFlameStateBand}");

                        // 비탑승 대시는 기존대로 이동 방향을 바라봄 확인
                        eightDir.SetMountPose(drone, false);
                        eightDirAimMethod.Invoke(eightDir, new object[] { Vector2.right });
                        if (eightDir.DirectionIndex != 2)
                            throw new InvalidOperationException($"06단계 비탑승 초기 방향 불일치: {eightDir.DirectionIndex}");
                        playerCtrl.IsDashing = true;
                        playerRb.velocity = Vector2.left * 10f;
                        updateDirMethod.Invoke(eightDir, new object[] { true });
                        if (eightDir.DirectionIndex != 6)
                            throw new InvalidOperationException($"06단계 비탑승 왼쪽 대시 이동 방향 전환 실패: dir={eightDir.DirectionIndex}");
                    }
                    finally
                    {
                        eightDir.ClearAimOverrideForVerification();
                        playerCtrl.IsDashing = false;
                        playerRb.velocity = Vector2.zero;
                        drone.ClearDashEffects();
                        eightDir.SetMountPose(drone, true, drone.BobAmplitude, drone.BobPeriod);
                        eightDir.StepMountPose(0f, false);
                    }

                    results.Add("PASS 06단계 (3) 탑승 대시 시선·분사·불꽃: 마우스 오른쪽 기준 전방/측면/후방 대시 시선·잔상 유지, 분사 각도=이동 방향(0/90/180도), 불꽃 Dash/Move/Idle 및 정지 Idle, 비탑승 대시 이동 방향 전환 확인");
                });

                RunVerificationStep(results, "유물 4종 해제 정리", () =>
                {
                    resetMountedBaseline();
                    thrusterEffect.RemoveEffect(pm, 2);
                    bombEffect.RemoveEffect(pm, 1);
                    shieldEffect.RemoveEffect(pm, 2);
                    crystalEffect.RemoveEffect(pm, 2);
                    runtime.FlushPendingRemovals();
                    if (runtime.IsThrusterActive || runtime.IsBombBayActive || runtime.IsShieldEquipped ||
                        runtime.ActiveBombBotCount != 0 || drone.IsThrusterVisualActive || drone.IsShieldGlowActive)
                    {
                        throw new InvalidOperationException("유물 4종 해제 후 상태가 완전히 정리되지 않았습니다.");
                    }
                    results.Add("PASS 유물 4종 해제 정리: 스탯·로봇·실드·레이저·몸체 비주얼 전체 정리 확인");
                });

                // ===== C: F12 디버그 패널 "드론 유물 4종" 버튼 지급 검증 =====
                RunVerificationStep(results, "C F12 드론 유물 4종 버튼", () =>
                {
                    GameObject relicMgrObj = new GameObject("Stage2VerifyRelicManager");
                    SceneManager.MoveGameObjectToScene(relicMgrObj, testScene);
                    RelicManager globalRelicMgr = relicMgrObj.AddComponent<RelicManager>();
                    typeof(RelicManager).GetField("relicDatabaseSO", privateInstance).SetValue(
                        globalRelicMgr, AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath));
                    InvokeOptionalLifecycle(globalRelicMgr, "Awake");
                    globalRelicMgr.Initialize();

                    GameObject debugObj = new GameObject("Stage2VerifyDebugPanel");
                    SceneManager.MoveGameObjectToScene(debugObj, testScene);
                    DebugPanelUI debugPanel = debugObj.AddComponent<DebugPanelUI>();
                    TextMeshProUGUI statusText = new GameObject("StatusText").AddComponent<TextMeshProUGUI>();
                    SceneManager.MoveGameObjectToScene(statusText.gameObject, testScene);
                    typeof(DebugPanelUI).GetField("relicManager", privateInstance).SetValue(debugPanel, globalRelicMgr);
                    typeof(DebugPanelUI).GetField("statusText", privateInstance).SetValue(debugPanel, statusText);

                    debugPanel.AddDroneRelics();
                    if (!globalRelicMgr.HasRelicOwned("DroneThruster") ||
                        !globalRelicMgr.HasRelicOwned("DroneBombBay") ||
                        !globalRelicMgr.HasRelicOwned("DroneShieldCore") ||
                        !globalRelicMgr.HasRelicOwned("DroneFocusCrystal"))
                    {
                        throw new InvalidOperationException("F12 드론 유물 4종 지급 실패");
                    }
                    string firstGrantMsg = statusText.text;
                    debugPanel.AddDroneRelics();
                    results.Add($"PASS C F12 드론 유물 4종 버튼: 4종 일괄 지급('{firstGrantMsg}') 및 중복 클릭 안전 처리('{statusText.text}') 확인");
                });
            }
            finally
            {
                // 정적 이벤트(PlayerHealth.OnPlayerDied) 및 ObjectPoolManager.Instance가 1단계 재검증에 누수되지 않게 명시 정리
                InvokeOptionalLifecycle(runtime, "OnDisable");
                InvokeOptionalLifecycle(runtime, "OnDestroy");
                InvokeOptionalLifecycle(drone, "OnDisable");
                InvokeOptionalLifecycle(pm, "OnDisable");
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);

                for (int i = 0; i < createdEnemyData.Count; i++)
                {
                    if (createdEnemyData[i] != null) Object.DestroyImmediate(createdEnemyData[i]);
                }
                Object.DestroyImmediate(droneData);
                Object.DestroyImmediate(thrusterData);
                Object.DestroyImmediate(bombBayData);
                Object.DestroyImmediate(shieldCoreData);
                Object.DestroyImmediate(focusCrystalData);

                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
                if (testScene.IsValid() && testScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(testScene, true);
                }
            }
        }

        private static GameObject CreateMockEnemy(Scene scene, Vector3 pos, float maxHp, List<EnemyData> createdEnemyData)
        {
            GameObject obj = new GameObject("Stage2MockEnemy");
            SceneManager.MoveGameObjectToScene(obj, scene);
            obj.tag = "Enemy";
            obj.layer = LayerMask.NameToLayer("Enemy") >= 0 ? LayerMask.NameToLayer("Enemy") : 0;
            obj.transform.position = pos;

            BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.8f, 0.8f);
            col.isTrigger = false;
            obj.AddComponent<SpriteRenderer>();

            EnemyBase enemy = obj.AddComponent<EnemyBase>();
            EnemyData enemyData = ScriptableObject.CreateInstance<EnemyData>();
            enemyData.maxHealth = maxHp;
            createdEnemyData?.Add(enemyData);
            InvokeOptionalLifecycle(enemy, "Awake");
            InvokeOptionalLifecycle(enemy.GetComponent<EnemyDeathDissolve>(), "Awake");
            InvokeOptionalLifecycle(enemy.GetComponent<StatusEffectManager>(), "Awake");
            enemy.Initialize(enemyData);
            return obj;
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
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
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
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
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
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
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
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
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

        private static void AssertImporterSettings(string pngPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
            if (importer == null || texture == null ||
                Mathf.Abs(importer.spritePixelsPerUnit - PixelsPerUnit) > 0.01f ||
                importer.filterMode != FilterMode.Point ||
                importer.mipmapEnabled ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                throw new InvalidOperationException($"임포트 설정 불일치: {pngPath}");
            }

            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            if (texture.width != sourceWidth || texture.height != sourceHeight)
            {
                throw new InvalidOperationException(
                    $"임포트 크기 불일치(축소됨): {pngPath} (imported={texture.width}x{texture.height}, source={sourceWidth}x{sourceHeight})");
            }
        }

        private static void AssertSheet(string pngPath, int expectedCount, Vector2 expectedPivot)
        {
            AssertImporterSettings(pngPath);
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(pngPath).OfType<Sprite>().ToArray();
            if (sprites.Length != expectedCount)
                throw new InvalidOperationException($"프레임 수 불일치: {pngPath} ({sprites.Length} != {expectedCount})");
            foreach (Sprite sp in sprites)
            {
                Vector2 normPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                if (Mathf.Abs(normPivot.x - expectedPivot.x) > 0.001f || Mathf.Abs(normPivot.y - expectedPivot.y) > 0.001f)
                    throw new InvalidOperationException($"피벗 불일치: {sp.name} ({normPivot.x:F4}, {normPivot.y:F4})");
            }
        }

        private static void ResetWeaponCooldown(WeaponBase weapon)
        {
            FieldInfo field = typeof(WeaponBase).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(weapon, Time.time - 10f);
        }

        private static void ReturnAllActiveByType<T>(GameObject poolRoot, ObjectPoolManager pool, string tag) where T : Component
        {
            foreach (T comp in poolRoot.GetComponentsInChildren<T>(true))
            {
                if (comp != null && comp.gameObject.activeSelf)
                {
                    pool.ReturnToPool(tag, comp.gameObject);
                }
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

        private static void AssertNoMissingObjectReferences(Object asset)
        {
            if (asset is GameObject go)
            {
                foreach (Component component in go.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) throw new InvalidOperationException($"누락된 스크립트 컴포넌트: {go.name}");
                    CheckSerializedObject(component, go.name + "/" + component.GetType().Name);
                }
            }
            else if (asset != null)
            {
                CheckSerializedObject(asset, asset.name);
            }
        }

        private static void CheckSerializedObject(Object target, string label)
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
                    throw new InvalidOperationException($"깨진 참조(Missing) 발견: {label}.{prop.propertyPath}");
                }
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

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Arms = Nytherion.Editor.ValkyrieArmsRelicSetup;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 발키리 전설 유물 "비상 버튼(DroneEmergencyButton)"의 에셋·프리팹·임포트 설정 생성 및 전체 검증·캡처를 수행합니다.
    /// output/valkyrie_emergency/setup.request 에 all / verify / setup 을 쓰면 자동 실행됩니다.
    /// </summary>
    [InitializeOnLoad]
    public static class ValkyrieEmergencyRelicSetup
    {
        public const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneEmergencyButton.asset";
        public const string PistolDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ValkyrieEmergencyPistol.asset";
        public const string PistolPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/ValkyrieEmergencyPistol.prefab";
        public const string RescueBarPrefabPath = "Assets/Prefabs/UI/HUD/ValkyrieRescueBar.prefab";

        private const string RelicIconPath = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility/DroneEmergencyButton.png";
        private const string PistolSpritePath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie/Valkyrie_EmergencyPistol.png";
        private const string WreckSheetPath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie/Valkyrie_Wreck.png";
        private const string VfxFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie/";
        private const string HudFolder = "Assets/Nytherion/Art/UI/HUD/Valkyrie/";
        private const string ExplosionSheetPath = VfxFolder + "Valkyrie_Wreck_Explosion.png";
        private const string ChunkSheetPath = VfxFolder + "Valkyrie_Wreck_Chunk.png";
        private const string PlayerParachuteSheetPath = VfxFolder + "Valkyrie_Parachute_Player.png";
        private const string DroneParachuteSheetPath = VfxFolder + "Valkyrie_Parachute_Drone.png";
        private const string HeatSmokeSheetPath = VfxFolder + "Valkyrie_Heat_Smoke.png";
        private const string RescueBarSheetPath = HudFolder + "Valkyrie_Rescue_Bar.png";
        private const string RescueBarFlashSheetPath = HudFolder + "Valkyrie_Rescue_Bar_Flash.png";
        private const string ShadowSpritePath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie/Valkyrie_Shadow.png";

        private const string EscortProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieEscortProj.prefab";
        private const string EscortMuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieEscortMuzzle.prefab";
        private const string EscortHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieEscortHit.prefab";

        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string LegendaryRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Legendary_Relic.asset";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string OutlawDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset";

        private const string OutputDir = "output/valkyrie_emergency";
        private const string CaptureDir = OutputDir + "/capture";
        private const string RequestFile = OutputDir + "/setup.request";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 PistolPivot = new Vector2(4.5f / 16f, (10f - 6f) / 10f);
        private static readonly Vector3 PistolMuzzleLocalOffset = new Vector3((16f - 4.5f) / 32f, (6f - 3f) / 32f, 0f);
        private static readonly Vector2 ExplosionPivot = new Vector2(64f / 128f, (104f - 84f) / 104f);
        private static readonly Vector2 PlayerParachutePivot = new Vector2(40f / 80f, (72f - 62f) / 72f);
        private static readonly Vector2 DroneParachutePivot = new Vector2(52f / 104f, (84f - 76f) / 84f);

        static ValkyrieEmergencyRelicSetup() => EditorApplication.update += ProcessRequest;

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

            bool setupCompleted = request == "verify";
            try
            {
                if (request == "verify")
                {
                    VerifyAll();
                }
                else if (request == "setup")
                {
                    CreateAssets();
                }
                else
                {
                    CreateAssets();
                    setupCompleted = true;
                    VerifyAll();
                }
            }
            catch (Exception error)
            {
                File.WriteAllText(OutputDir + (setupCompleted ? "/verification.txt" : "/setup.txt"), "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        /// <summary>
        /// Unity 배치 모드(-executeMethod Nytherion.Editor.ValkyrieEmergencyRelicSetup.RunBatchAll) 단일 실행 진입점입니다.
        /// 셋업 + 비상 버튼 검증/캡처 + 기존 6종 검증을 한 번에 실행하고 성공(0)/실패(1) 종료 코드를 반환합니다.
        /// </summary>
        public static void RunBatchAll()
        {
            Directory.CreateDirectory(OutputDir);
            // 배치 모드 기본 무제(untitled) 씬에서는 Additive 씬 생성이 거부되므로 저장된 씬을 먼저 엽니다.
            if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Boot.unity", OpenSceneMode.Single);
            }
            var summary = new List<string>();
            bool allPassed = true;

            void RunStep(string label, Action action, string reportPath)
            {
                try
                {
                    action();
                    bool reportHasFail = !string.IsNullOrEmpty(reportPath) && File.Exists(reportPath) &&
                        File.ReadAllLines(reportPath).Any(line => line.StartsWith("FAIL", StringComparison.Ordinal));
                    if (reportHasFail)
                    {
                        allPassed = false;
                        summary.Add($"FAIL {label}: {reportPath}에 FAIL 항목 존재");
                    }
                    else
                    {
                        summary.Add($"PASS {label}");
                    }
                }
                catch (Exception ex)
                {
                    allPassed = false;
                    summary.Add($"FAIL {label}: {ex.GetType().Name} - {ex.Message}");
                    Debug.LogException(ex);
                }
            }

            RunStep("valkyrie_emergency setup", CreateAssets, OutputDir + "/setup.txt");
            RunStep("valkyrie_emergency verify+capture", VerifyAll, OutputDir + "/verification.txt");
            RunStep("valkyrie_airforce", ValkyrieAirForceSetSetup.VerifyAll, "output/valkyrie_airforce/verification.txt");
            RunStep("valkyrie_arms", ValkyrieArmsRelicSetup.VerifyAll, "output/valkyrie_arms/verification.txt");
            RunStep("valkyrie_ammo", ValkyrieAmmoRelicSetup.VerifyAll, "output/valkyrie_ammo/verification.txt");
            RunStep("valkyrie2", ValkyrieStage2Setup.VerifyAll, "output/valkyrie2/verification.txt");
            RunStep("wild-outlaw", () =>
            {
                MethodInfo validate = typeof(WildOutlawRelicSetup).GetMethod("ValidateAll", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (validate == null) throw new InvalidOperationException("WildOutlawRelicSetup.ValidateAll 메서드를 찾지 못했습니다.");
                validate.Invoke(null, null);
            }, "output/wild-outlaw/validation.txt");
            RunStep("relic-window", RelicWindowSetup.VerifyOnly, "output/relic-window/verification.txt");

            string text = string.Join("\n", summary) + "\n";
            File.WriteAllText(OutputDir + "/batch_summary.txt", text, Encoding.UTF8);
            Debug.Log("[ValkyrieEmergencyRelicSetup.RunBatchAll]\n" + text);
            EditorApplication.Exit(allPassed ? 0 : 1);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/비상 버튼 유물 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(OutputDir);
            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO legendaryPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(LegendaryRelicPoolPath);
            WeaponData valkyrieData = AssetDatabase.LoadAssetAtPath<WeaponData>(ValkyrieWeaponSetup.DataPath);
            GameObject valkyriePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyrieWeaponSetup.WeaponPrefabPath);
            GameObject escortProj = AssetDatabase.LoadAssetAtPath<GameObject>(EscortProjPrefabPath);
            GameObject escortMuzzle = AssetDatabase.LoadAssetAtPath<GameObject>(EscortMuzzlePrefabPath);
            GameObject escortHit = AssetDatabase.LoadAssetAtPath<GameObject>(EscortHitPrefabPath);

            if (spriteMaterial == null || relicDb == null || legendaryPool == null ||
                valkyrieData == null || valkyriePrefab == null ||
                escortProj == null || escortMuzzle == null || escortHit == null)
            {
                throw new InvalidOperationException("필수 참조(DB, 전설 가챠 풀, 발키리 또는 호위 드론 프리팹)가 누락되었습니다.");
            }

            // 1. 스프라이트 임포트 (이름·GUID 유지)
            Sprite relicIcon = ImportSingleWithPivot(RelicIconPath, CenterPivot);
            Sprite pistolSprite = ImportSingleWithPivot(PistolSpritePath, PistolPivot);
            Sprite shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShadowSpritePath);

            Sprite[] wreckFrames = Arms.ImportSheet(WreckSheetPath, new Vector2Int(96, 96), BodyPivot);
            EnsureMaxTextureSize(ExplosionSheetPath, 4096);
            Sprite[] explosionFrames = Arms.ImportSheet(ExplosionSheetPath, new Vector2Int(128, 104), ExplosionPivot);
            EnsureMaxTextureSize(ExplosionSheetPath, 4096);
            explosionFrames = LoadAllSpritesOrdered(ExplosionSheetPath);
            Sprite[] chunkFrames = Arms.ImportSheet(ChunkSheetPath, new Vector2Int(8, 8), CenterPivot);
            Sprite[] playerParachuteFrames = Arms.ImportSheet(PlayerParachuteSheetPath, new Vector2Int(80, 72), PlayerParachutePivot);
            Sprite[] droneParachuteFrames = Arms.ImportSheet(DroneParachuteSheetPath, new Vector2Int(104, 84), DroneParachutePivot);
            Sprite[] rescueBarFrames = Arms.ImportSheet(RescueBarSheetPath, new Vector2Int(40, 9), CenterPivot);
            Sprite[] rescueBarFlashFrames = Arms.ImportSheet(RescueBarFlashSheetPath, new Vector2Int(40, 9), CenterPivot);
            Sprite[] heatSmokeFrames = LoadAllSpritesOrdered(HeatSmokeSheetPath);

            if (relicIcon == null || pistolSprite == null || shadowSprite == null ||
                wreckFrames.Length != 5 || explosionFrames.Length != 18 || chunkFrames.Length != 5 ||
                playerParachuteFrames.Length != 6 || droneParachuteFrames.Length != 4 ||
                rescueBarFrames.Length != 33 || rescueBarFlashFrames.Length != 2 || heatSmokeFrames.Length < 14)
            {
                throw new InvalidOperationException(
                    $"스프라이트 임포트 오류: wreck={wreckFrames.Length}, exp={explosionFrames.Length}, chunk={chunkFrames.Length}, " +
                    $"pPara={playerParachuteFrames.Length}, dPara={droneParachuteFrames.Length}, bar={rescueBarFrames.Length}, " +
                    $"flash={rescueBarFlashFrames.Length}, smoke={heatSmokeFrames.Length}");
            }

            // 강하하는 새 드론 본체 스프라이트(아래 방향 기본 대기 프레임)
            SerializedObject valkSo = new SerializedObject(valkyriePrefab.GetComponent<ValkyrieWeapon>());
            Sprite descendingBack = valkSo.FindProperty("backDownFrames").GetArrayElementAtIndex(0).objectReferenceValue as Sprite;
            Sprite descendingFront = valkSo.FindProperty("frontDownFrames").GetArrayElementAtIndex(0).objectReferenceValue as Sprite;

            // 2. 비상 권총 프리팹 & WeaponData (뽑기·상점·드롭·ItemDatabase·도감 제외)
            GameObject pistolPrefab = Arms.CreateOrUpdatePrefab(PistolPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = Arms.EnsureComponent<SpriteRenderer>(root);
                sr.sprite = pistolSprite;
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;

                Transform firePoint = root.transform.Find("FirePoint");
                if (firePoint == null)
                {
                    firePoint = new GameObject("FirePoint").transform;
                    firePoint.SetParent(root.transform, false);
                }
                firePoint.localPosition = PistolMuzzleLocalOffset;
                firePoint.localRotation = Quaternion.identity;
                firePoint.localScale = Vector3.one;

                ValkyrieEmergencyPistolWeapon pistolComp = Arms.EnsureComponent<ValkyrieEmergencyPistolWeapon>(root);
                pistolComp.firePoint = firePoint;
                pistolComp.projectileSpeed = valkyrieData.projectileSpeed;
            });

            WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);
            if (pistolData == null)
            {
                pistolData = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(pistolData, PistolDataPath);
            }
            pistolData.name = "ValkyrieEmergencyPistol";
            pistolData.itemName_KR = "비상 권총";
            pistolData.itemName_EN = "Emergency Pistol";
            pistolData.description_KR = "발키리 비상 탈출 중 사용하는 임시 권총입니다.";
            pistolData.description_EN = "A temporary pistol used after ejecting from Valkyrie.";
            pistolData.icon = pistolSprite;
            pistolData.weaponSprite = pistolSprite;
            pistolData.weaponType = WeaponType.Ranged;
            pistolData.damage = 3.75f; // 기본 발키리(4.5 / 0.18 = 25 DPS)의 50% = 12.5 DPS -> 0.3초당 3.75
            pistolData.cooldown = 0.30f;
            pistolData.range = 10f;
            pistolData.projectileSpeed = valkyrieData.projectileSpeed;
            pistolData.firePointOffset = PistolMuzzleLocalOffset;
            pistolData.visualPositionOffset = Vector3.zero;
            pistolData.visualScale = 1f;
            pistolData.sortingOrderOffset = 1;
            pistolData.fireEffectPrefab = escortMuzzle;
            pistolData.projectilePrefab = escortProj;
            pistolData.hitEffectPrefab = escortHit;
            pistolData.fireSound = valkyrieData.fireSound;
            pistolData.fireSoundVolume = 0.22f; // 발키리(0.4)보다 낮은 볼륨
            pistolData.weaponPrefab = pistolPrefab.GetComponent<ValkyrieEmergencyPistolWeapon>();
            pistolData.isDisabled = false;
            pistolData.isArchivable = false;
            pistolData.minimumRarity = Rarity.Legendary;
            EditorUtility.SetDirty(pistolData);

            // 프리팹의 weaponData도 연결
            Arms.CreateOrUpdatePrefab(PistolPrefabPath, root =>
            {
                root.GetComponent<ValkyrieEmergencyPistolWeapon>().weaponData = pistolData;
            });

            // 3. 구출 게이지 바 프리팹 (ValkyrieHeatBar 컴포넌트 재사용)
            GameObject rescueBarPrefab = Arms.CreateOrUpdatePrefab(RescueBarPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * 0.6f;

                Transform barTr = root.transform.Find("Bar") ?? new GameObject("Bar").transform;
                barTr.SetParent(root.transform, false);
                barTr.localPosition = Vector3.zero;
                barTr.localRotation = Quaternion.identity;
                barTr.localScale = Vector3.one;
                SpriteRenderer barSr = Arms.EnsureComponent<SpriteRenderer>(barTr.gameObject);
                barSr.sprite = rescueBarFrames[0];
                barSr.sharedMaterial = spriteMaterial;
                barSr.color = Color.white;
                barSr.sortingOrder = 50;

                Transform flashTr = root.transform.Find("Flash") ?? new GameObject("Flash").transform;
                flashTr.SetParent(root.transform, false);
                flashTr.localPosition = Vector3.zero;
                flashTr.localRotation = Quaternion.identity;
                flashTr.localScale = Vector3.one;
                SpriteRenderer flashSr = Arms.EnsureComponent<SpriteRenderer>(flashTr.gameObject);
                flashSr.sprite = rescueBarFlashFrames[0];
                flashSr.sharedMaterial = spriteMaterial;
                flashSr.color = Color.white;
                flashSr.sortingOrder = 51;
                flashSr.enabled = false;

                ValkyrieHeatBar bar = Arms.EnsureComponent<ValkyrieHeatBar>(root);
                SerializedObject so = new SerializedObject(bar);
                so.FindProperty("barRenderer").objectReferenceValue = barSr;
                so.FindProperty("flashRenderer").objectReferenceValue = flashSr;
                Arms.SetObjectArray(so.FindProperty("barFrames"), rescueBarFrames);
                Arms.SetObjectArray(so.FindProperty("flashFrames"), rescueBarFlashFrames);
                so.FindProperty("flashFrameDuration").floatValue = 0.05f;
                so.FindProperty("flashTotalDuration").floatValue = 0.25f;
                so.FindProperty("barScale").floatValue = 0.6f;
                so.FindProperty("baseHeightOffset").floatValue = 0.5f;
                so.FindProperty("chargeBarClearance").floatValue = 0.08f;
                so.FindProperty("sortingOrderOffset").intValue = 20;
                so.FindProperty("fallbackSortingOrder").intValue = 50;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 4. 비상 버튼 유물 에셋 생성/갱신
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            relic.name = "DroneEmergencyButton";
            relic.relicName = "DroneEmergencyButton";
            relic.koreanName = "비상 버튼";
            relic.englishName = "Emergency Button";
            relic.description_KR = "발키리 탑승 중 죽을 피해를 받으면 피해를 막고 비상 탈출합니다. 최대 체력의 20%로 살아남아 권총으로 싸우며, 게이지가 차면 새 드론에 다시 탑승하고 체력을 20% 회복합니다.\n재사용 대기시간은 다시 탑승한 뒤 120초이며, 레벨이 오르면 짧아집니다.";
            relic.description_EN = "When taking fatal damage while riding Valkyrie, blocks the fatal hit and ejects to safety. Survive at 20% max HP fighting with a pistol, then board a new drone and heal 20% HP once the gauge fills.\nCooldown is 120s after reboarding and decreases with level.";
            relic.Image = relicIcon;
            relic.rarity = Rarity.Legendary;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.keywords = RelicKeyword.Health | RelicKeyword.WeaponSpecific;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.preserveCustomInfluenceZones = true;
            relic.influenceZones = new List<InfluenceZone>
            {
                new InfluenceZone { offset = new Vector2Int(0, 1), type = InfluenceType.LevelUp, levelAmount = 2 },
                new InfluenceZone { offset = new Vector2Int(1, 0), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(0, -1), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(-1, 0), type = InfluenceType.LevelDown, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(-1, 1), type = InfluenceType.LevelDown, levelAmount = 1 }
            };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 탑승 중 치명 피해를 막고 비상 탈출한 뒤 게이지를 채워 새 드론에 재탑승합니다.",
                    description_EN = "Prevents fatal damage while riding Valkyrie, ejects with a pistol, and reboards a new drone when the gauge fills.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneEmergencyButtonRelicEffect
                        {
                            cooldownByLevel = new[] { 120f, 115f, 110f, 105f, 100f, 95f, 90f },
                            surviveHealthRatio = 0.20f,
                            ejectInvulnerabilitySeconds = 1.0f,
                            ejectDuration = 0.90f,
                            retreatDistance = 1.9f,
                            ejectPeakHeight = 1.4f,
                            parachuteOpenProgress = 0.16f,
                            wreckDropDuration = 0.25f,
                            wreckDropDistance = 0.15f,
                            wreckExplosionDelay = 0.45f,
                            wreckExplosionFrameDuration = 0.05f,
                            wreckBurstFrameNumber = 6,
                            wreckChunkLifetime = 1.0f,
                            wreckExplosionOffsetY = -0.58f,
                            wreckChunkGroundOffsetY = -0.55f,
                            wreckShadowOffsetY = -0.50f,
                            descendingShadowOffsetY = -0.50f,
                            remountSmokeOffsetY = -0.50f,
                            ejectPlayerShadowOffsetY = -0.40f,
                            onFootMoveSpeedBonus = 0.10f,
                            passiveGaugeFillSeconds = 20f,
                            targetPistolHitFillSeconds = 9f,
                            minGaugeFillSeconds = 6f,
                            remountDescentDuration = 0.80f,
                            remountHopDuration = 0.25f,
                            remountHealRatio = 0.20f,
                            remountInvulnerabilitySeconds = 0.5f,
                            emergencyPistolData = pistolData,
                            rescueBarPrefab = rescueBarPrefab,
                            wreckFrames = wreckFrames,
                            wreckExplosionFrames = explosionFrames,
                            wreckChunkFrames = chunkFrames,
                            playerParachuteFrames = playerParachuteFrames,
                            droneParachuteFrames = droneParachuteFrames,
                            smokeFrames = heatSmokeFrames,
                            shadowSprite = shadowSprite,
                            descendingDroneBackSprite = descendingBack,
                            descendingDroneFrontSprite = descendingFront
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);

            // 5. RelicDatabase 및 Legendary_Relic 등록 (중복 방지, 기존 줄 보존)
            if (!relicDb.allRelics.Contains(relic))
            {
                relicDb.allRelics.Add(relic);
                EditorUtility.SetDirty(relicDb);
            }
            if (!legendaryPool.items.Any(e => e.item == relic))
            {
                legendaryPool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(legendaryPool);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            File.WriteAllText(OutputDir + "/setup.txt",
                "PASS 비상 버튼 유물·비상 권총·구출 게이지 바 생성, 공군 세트 연결, RelicDatabase/Legendary_Relic 등록 완료\n",
                Encoding.UTF8);
        }

        private static void EnsureMaxTextureSize(string path, int minMaxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("텍스처 임포터 누락: " + path);
            if (importer.maxTextureSize < minMaxSize || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, minMaxSize);
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }
        }

        private static Sprite ImportSingleWithPivot(string path, Vector2 pivot)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("텍스처 임포터 누락: " + path);

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);

            bool dirty = importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit) ||
                importer.filterMode != FilterMode.Point ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.mipmapEnabled ||
                settings.spriteAlignment != (int)SpriteAlignment.Custom ||
                (settings.spritePivot - pivot).sqrMagnitude > 0.00001f;

            if (dirty)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = PixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = pivot;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] LoadAllSpritesOrdered(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s =>
                {
                    int idx = s.name.LastIndexOf('_');
                    return idx >= 0 && int.TryParse(s.name.Substring(idx + 1), out int n) ? n : 0;
                })
                .ToArray();
        }

        private static void RestorePreservedLines(string assetPath, string[] originalLines)
        {
            if (!File.Exists(assetPath) || originalLines == null) return;
            string[] currentLines = File.ReadAllLines(assetPath);
            if (currentLines.Length < originalLines.Length) return;
            bool changed = false;
            for (int i = 0; i < originalLines.Length; i++)
            {
                if (currentLines[i] != originalLines[i] && originalLines[i].TrimStart().StartsWith("- "))
                {
                    currentLines[i] = originalLines[i];
                    changed = true;
                }
            }
            if (changed) File.WriteAllLines(assetPath, currentLines);
        }

        // ============================================================
        // 검증 및 캡처
        // ============================================================
        [MenuItem("Tools/Nytherion/Valkyrie/비상 버튼 전체 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");

            Directory.CreateDirectory(OutputDir);
            Directory.CreateDirectory(CaptureDir);
            var results = new List<string>();
            VerifyAssets(results);
            VerifyBehaviorAndCapture(results);

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);
            if (results.Any(line => line.StartsWith("FAIL"))) Debug.LogError("[ValkyrieEmergency] 검증 실패\n" + report);
            else Debug.Log("[ValkyrieEmergency] 검증 완료\n" + report);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void VerifyAssets(List<string> results)
        {
            Arms.RunVerificationStep(results, "에셋·임포트·등록·공군 9종·비상 권총 비노출", () =>
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
                WeaponData pistolData = AssetDatabase.LoadAssetAtPath<WeaponData>(PistolDataPath);
                GameObject pistolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPrefabPath);
                GameObject rescueBarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RescueBarPrefabPath);
                RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
                GachaPoolSO legPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(LegendaryRelicPoolPath);
                ItemDatabaseSO itemDb = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);

                Require(relic != null && pistolData != null && pistolPrefab != null && rescueBarPrefab != null, "핵심 에셋 누락");
                foreach (Object obj in new Object[] { relic, pistolData, pistolPrefab, rescueBarPrefab })
                    Arms.AssertNoMissingObjectReferences(obj);

                Require(relic.koreanName == "비상 버튼" && relic.englishName == "Emergency Button" &&
                    relic.rarity == Rarity.Legendary &&
                    relic.keywords == (RelicKeyword.Health | RelicKeyword.WeaponSpecific), "유물 메타/키워드 오류");
                Require(relic.synergySeriesId == ValkyrieAirForceSetSetup.SeriesId &&
                    relic.synergySetBonusData != null, "공군 세트 연결 누락");
                Require(RelicInfluencePolicy.TryValidateInfluenceZones(relic.influenceZones, out string zoneErr), "영향 구역 오류: " + zoneErr);

                Require(relicDb.allRelics.Count(r => r == relic) == 1, "RelicDatabase 등록 수 오류");
                Require(legPool.items.Count(e => e.item == relic && e.weight == 100) == 1, "Legendary_Relic 등록 오류");

                // 비상 권총은 ItemDatabase·도감·가챠에 절대 노출되지 않아야 함
                Require(!pistolData.isArchivable, "비상 권총이 도감 대상(isArchivable=true)임");
                Require(!itemDb.allItems.Contains(pistolData), "비상 권총이 ItemDatabase에 포함됨");
                foreach (string guid in AssetDatabase.FindAssets("t:GachaPoolSO"))
                {
                    GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(AssetDatabase.GUIDToAssetPath(guid));
                    Require(pool == null || !pool.items.Any(e => e.item == pistolData), "비상 권총이 가챠 풀에 포함됨: " + pool?.name);
                }

                // 스프라이트 시트 검증
                Arms.AssertSheet(WreckSheetPath, 5, BodyPivot);
                Arms.AssertSheet(ExplosionSheetPath, 18, ExplosionPivot);
                Arms.AssertSheet(ChunkSheetPath, 5, CenterPivot);
                Arms.AssertSheet(PlayerParachuteSheetPath, 6, PlayerParachutePivot);
                Arms.AssertSheet(DroneParachuteSheetPath, 4, DroneParachutePivot);
                Arms.AssertSheet(RescueBarSheetPath, 33, CenterPivot);
                Arms.AssertSheet(RescueBarFlashSheetPath, 2, CenterPivot);

                var effect = relic.effectModules[0].effects[0] as DroneEmergencyButtonRelicEffect;
                Require(effect != null && effect.cooldownByLevel.Length == 7, "레벨별 쿨타임 배열 오류");
                for (int lv = 1; lv <= 7; lv++)
                {
                    Require(Mathf.Approximately(effect.EvaluateCooldown(lv), 120f - (lv - 1) * 5f), $"Lv{lv} 쿨타임 오류");
                }

                results.Add("PASS 에셋·임포트·등록·공군 9종·비상 권총 비노출: 전설 유물, 7시트, DB/전설 가챠 각 1회, 권총 비노출");
            });
        }

        private static void VerifyBehaviorAndCapture(List<string> results)
        {
            Scene previousScene = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            Vector3 origin = new Vector3(850f, -850f, 0f);

            RelicData emergencyRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            var emergencyEffect = emergencyRelic.effectModules[0].effects[0] as DroneEmergencyButtonRelicEffect;
            RelicSetBonusData airForceSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(ValkyrieAirForceSetSetup.SetAssetPath);
            var airForceTier6 = airForceSet.bonusModules[2].effects[0] as AirForceSetBonusEffect;
            var rotary = AssetDatabase.LoadAssetAtPath<RelicData>(Arms.RotaryBarrelRelicPath).effectModules[0].effects[0] as DroneRotaryBarrelRelicEffect;
            var thruster = AssetDatabase.LoadAssetAtPath<RelicData>(ValkyrieStage2Setup.ThrusterRelicPath).effectModules[0].effects[0] as DroneThrusterRelicEffect;
            var missile = AssetDatabase.LoadAssetAtPath<RelicData>(Arms.GuidedMissileRelicPath).effectModules[0].effects[0] as DroneGuidedMissileRelicEffect;

            WeaponData valkyrieData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponData>(ValkyrieWeaponSetup.DataPath));
            valkyrieData.fireSound = null;
            valkyrieData.fireSoundVariants = null;
            WeaponData outlawData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponData>(OutlawDataPath));
            outlawData.fireSound = null;

            GameObject poolRoot = null;
            PlayerManager pm = null;
            ValkyrieRelicRuntime relicRuntime = null;
            ValkyrieEmergencyRuntime emergencyRuntime = null;
            Camera captureCam = null;

            try
            {
                poolRoot = new GameObject("EmergencyVerifyPool");
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                Arms.InvokeOptionalLifecycle(pool, "Awake");
                pool.pools = new[]
                {
                    airForceTier6.escortProjectilePrefab, airForceTier6.escortPlasmaProjectilePrefab,
                    airForceTier6.escortMuzzlePrefab, airForceTier6.escortPlasmaMuzzlePrefab,
                    valkyrieData.projectilePrefab, rotary.gatlingProjectilePrefab, rotary.gatlingMuzzlePrefab,
                    emergencyEffect.emergencyPistolData.hitEffectPrefab
                }.Where(p => p != null).Distinct()
                 .Select(p => new ObjectPoolManager.Pool { tag = p.name, prefab = p, size = 32 }).ToList();
                pool.Initialize();
                foreach (CollisionObject col in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                    Arms.InvokeOptionalLifecycle(col, "Awake");

                EventManager events = new GameObject("EmergencyVerifyEvents").AddComponent<EventManager>();
                EquipmentDataManager equipMgr = new GameObject("EmergencyVerifyEquip").AddComponent<EquipmentDataManager>();
                equipMgr.Initialize();

                GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), origin, Quaternion.identity);
                pm = player.GetComponent<PlayerManager>();
                PlayerCombat combat = player.GetComponent<PlayerCombat>();
                PlayerHealth health = player.GetComponent<PlayerHealth>();
                PlayerController controller = player.GetComponent<PlayerController>();
                PlayerEightDirectionSprite eightDir = player.GetComponent<PlayerEightDirectionSprite>();
                Arms.InvokeOptionalLifecycle(eightDir, "Awake");
                Arms.InvokeOptionalLifecycle(combat, "Awake");
                Arms.InvokeOptionalLifecycle(health, "Awake");
                pm.Initialize();
                typeof(PlayerManager).GetField("eventManager", PrivateInstance)?.SetValue(pm, events);
                typeof(PlayerManager).GetField("equipmentDataManager", PrivateInstance)?.SetValue(pm, equipMgr);
                typeof(PlayerManager).GetField("objectPool", PrivateInstance)?.SetValue(pm, pool);
                pm.currentPlayerData.rangedSpeed = 1f;
                pm.currentPlayerData.projectileSizeMultiplier = 1f;
                pm.currentPlayerData.extraProjectiles = 0f;
                health.InitializeHealth(100f);
                Transform canvas = player.transform.Find("WorldSpaceCanvas");
                if (canvas != null) canvas.gameObject.SetActive(false);

                equipMgr.SetEquipment(EquipmentSlotType.Weapon, valkyrieData, false);
                combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                Arms.InvokeOptionalLifecycle(combat.currentWeapon, "Awake");
                combat.currentWeapon.Initialize(valkyrieData);

                relicRuntime = ValkyrieRelicRuntime.GetOrCreate(pm);
                emergencyRuntime = ValkyrieEmergencyRuntime.GetOrCreate(pm);

                GameObject camObj = new GameObject("EmergencyCaptureCam");
                captureCam = camObj.AddComponent<Camera>();
                captureCam.orthographic = true;
                captureCam.orthographicSize = 2.6f;
                captureCam.clearFlags = CameraClearFlags.SolidColor;
                captureCam.backgroundColor = new Color(0.11f, 0.13f, 0.18f, 1f);
                captureCam.nearClipPlane = -10f;
                captureCam.farClipPlane = 10f;

                void StepBoth(float dt)
                {
                    relicRuntime.StepSimulation(dt);
                    emergencyRuntime.StepSimulation(dt);
                }

                void ClearEditModeHitFlash()
                {
                    // 편집 모드에서는 HitFlashRoutine 코루틴의 yield return null 이후가 진행되지 않아 빨간 번쩍임이 남으므로 캡처 전 해제합니다.
                    typeof(PlayerHealth).GetMethod("StopHitFlash", PrivateInstance)?.Invoke(health, null);
                }

                // 1. 발동 조건·우선순위·미소모·체력·무적·지속 피해·폭발 무피해
                Arms.RunVerificationStep(results, "발동 조건·우선순위·체력·무적·지속피해·폭발 무피해", () =>
                {
                    // 불멸의 인장을 먼저 등록해도 비상 버튼이 우선 판정되어야 함
                    var revive = new DeathPreventionReviveEffect { reviveHealthRatio = 0.3f, cooldownSeconds = 60f };
                    revive.ApplyEffect(pm, 1);
                    var lastReviveField = typeof(DeathPreventionReviveEffect).GetField("lastReviveTime", PrivateInstance);
                    Require(float.IsNegativeInfinity((float)lastReviveField.GetValue(revive)), "부활 초기 상태 오류");

                    // 유물 미장착 시 발동 안 함
                    Require(!emergencyRuntime.CanTriggerEmergency(), "미장착 상태에서 발동 가능");

                    emergencyEffect.ApplyEffect(pm, 1);
                    Require(emergencyRuntime.CanTriggerEmergency(), "탑승+장착 상태에서 발동 불가");

                    // 비탑승 시 발동 불가
                    combat.EquipWeapon(outlawData.weaponPrefab, outlawData);
                    Require(!emergencyRuntime.CanTriggerEmergency(), "비탑승 상태에서 발동 가능");
                    combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                    Arms.InvokeOptionalLifecycle(combat.currentWeapon, "Awake");
                    combat.currentWeapon.Initialize(valkyrieData);

                    // 폭발 무피해 검증용 더미 적 배치
                    GameObject dummyEnemy = new GameObject("ExplosionDummyEnemy");
                    dummyEnemy.transform.position = origin + new Vector3(0.2f, 0f, 0f);
                    int enemyLayer = LayerMask.NameToLayer("Enemy");
                    if (enemyLayer >= 0) dummyEnemy.layer = enemyLayer;
                    BoxCollider2D dummyCol = dummyEnemy.AddComponent<BoxCollider2D>();
                    dummyCol.size = new Vector2(0.8f, 0.8f);
                    Vector3 dummyStartPos = dummyEnemy.transform.position;

                    // 공군 6세트·추진기·회전 총열·유도 미사일 장착
                    airForceTier6.ApplyEffect(pm, 1);
                    thruster.ApplyEffect(pm, 1);
                    rotary.ApplyEffect(pm, 1);
                    missile.ApplyEffect(pm, 1);
                    StepBoth(0.02f);
                    Require(relicRuntime.ActiveEscortDroneCount == 2, "호위 드론 2대 생성 실패");
                    ValkyrieEscortDrone escort0 = relicRuntime.ActiveEscortDrones[0];
                    ValkyrieEscortDrone escort1 = relicRuntime.ActiveEscortDrones[1];

                    // 지속 피해(DoT) 치명타로 발동 검증
                    emergencyRuntime.SetVerificationAimOverride(Vector2.right);
                    health.TakeDamageOverTime(999f);
                    ClearEditModeHitFlash();

                    Require(emergencyRuntime.State == ValkyrieEmergencyState.Ejecting, "치명 DoT에 비상 탈출 미발동");
                    Require(Mathf.Abs(health.CurrentHealth - 20f) < 0.01f, $"생존 체력 오류: {health.CurrentHealth}");
                    Require(health.IsInvulnerable, "탈출 무적 1초 미적용");
                    Require(float.IsNegativeInfinity((float)lastReviveField.GetValue(revive)), "뒤의 불멸의 인장이 소모됨");
                    Require(controller.IsExternalControlLocked, "탈출 중 입력 잠금 미적용");
                    Require(combat.currentWeapon is ValkyrieEmergencyPistolWeapon, "비상 권총 미장착");
                    Require(emergencyRuntime.RescueBarInstance == null || !emergencyRuntime.RescueBarInstance.IsVisible, "탈출 중 게이지 바가 표시됨");
                    Require(equipMgr.GetEquipment(EquipmentSlotType.Weapon) == valkyrieData, "장비 칸 발키리가 유지되지 않음");
                    Require(relicRuntime.ActiveEscortDroneCount == 2 &&
                        relicRuntime.ActiveEscortDrones[0] == escort0 &&
                        relicRuntime.ActiveEscortDrones[1] == escort1, "탈출 순간 호위 드론이 재생성/소멸됨");

                    // 캡처 1: 탈출 중 낙하산 + 부서진 드론 연기
                    for (int i = 0; i < 15; i++) StepBoth(0.02f); // t=0.30s (낙하산 펴짐, 기체 낙하+연기)
                    Require(emergencyRuntime.IsPlayerParachuteVisible, "낙하산 미표시");
                    Require(emergencyRuntime.IsWreckBodyVisible, "부서진 드론 미표시");
                    Require(emergencyRuntime.RescueBarInstance == null || !emergencyRuntime.RescueBarInstance.IsVisible, "탈출 중 게이지 바가 숨겨지지 않음");
                    CaptureFrame(captureCam, (player.transform.position + origin) * 0.5f + new Vector3(0f, 0.45f, 0f), 2.5f, CaptureDir + "/01_eject_parachute.png");
                    CaptureFrame(captureCam, origin + new Vector3(0f, -0.05f, 0f), 2.0f, CaptureDir + "/02_explosion_1_wreck_smoke.png");

                    // t=0.50s (폭발 2번째 칸: 기체 왼쪽 아래·오른쪽 아래 불꽃 확인)
                    for (int i = 0; i < 10; i++) StepBoth(0.02f);
                    Require(emergencyRuntime.IsWreckExplosionPlaying, "폭발 시트 미재생");
                    CaptureFrame(captureCam, origin + new Vector3(0f, -0.05f, 0f), 2.2f, CaptureDir + "/02_explosion_2_start.png");

                    // t=0.72s (폭발 6번째 칸 -> 기체 숨김 + 파편 5개)
                    for (int i = 0; i < 11; i++) StepBoth(0.02f);
                    Require(!emergencyRuntime.IsWreckBodyVisible, "폭발 6번째 칸에서 기체가 숨겨지지 않음");
                    Require(emergencyRuntime.ActiveChunkCount == 5, $"파편 수 오류: {emergencyRuntime.ActiveChunkCount}");
                    CaptureFrame(captureCam, origin + new Vector3(0f, -0.05f, 0f), 2.4f, CaptureDir + "/02_explosion_3_burst_chunks.png");

                    // t=0.92s (착지 완료, 입력 잠금 해제, 게이지 바 표시 시작, 폭발 후반)
                    for (int i = 0; i < 10; i++) StepBoth(0.02f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.OnFoot, "착지 후 OnFoot 미전환");
                    Require(!controller.IsExternalControlLocked, "착지 후 입력 잠금 미해제");
                    Require(emergencyRuntime.RescueBarInstance != null && emergencyRuntime.RescueBarInstance.IsVisible, "착지 후 게이지 바 미표시");
                    Require(Vector3.Distance(dummyEnemy.transform.position, dummyStartPos) < 0.001f, "폭발이 적을 밀침");
                    CaptureFrame(captureCam, origin + new Vector3(0f, -0.05f, 0f), 2.4f, CaptureDir + "/02_explosion_4_fade.png");

                    // 부서진 드론/폭발/파편에 콜라이더가 없는지 확인
                    GameObject visualRoot = GameObject.Find("ValkyrieEmergencyVisuals");
                    Require(visualRoot != null && visualRoot.GetComponentsInChildren<Collider2D>(true).Length == 0, "비상 연출에 콜라이더 존재");
                    Object.DestroyImmediate(dummyEnemy);

                    // 맨몸 이동 속도(+10% + 공군 +8%, 추진기는 정지) 확인
                    float expectedMove = pm.BaseMoveSpeed * (1f + 0.10f + 0.08f);
                    Require(Mathf.Abs(pm.currentPlayerData.moveSpeed - expectedMove) < 0.05f,
                        $"맨몸 이동 속도 오류: {pm.currentPlayerData.moveSpeed} != {expectedMove}");

                    // 호위 드론 유지 + 맨몸 전투 캡처 (PlayerCombat 실제 조준 경로 사용)
                    Vector3 aimWorldRight = player.transform.position + Vector3.right * 5f;
                    eightDir.SetAimOverrideForVerification(Vector2.right);
                    eightDir.SyncDirectionNow(Vector2.right);
                    SpriteRenderer playerSrMain = player.GetComponent<SpriteRenderer>();
                    if (playerSrMain != null) playerSrMain.flipX = false;
                    eightDir.StepMountPose(0f, false);
                    combat.UpdateAimForWorldPosition(aimWorldRight, immediate: true);
                    relicRuntime.SetEscortVerificationOverrides(true, aimWorldRight);
                    // 폭발 잔여 연기가 끝난 뒤 맨몸 전투를 깔끔하게 촬영
                    for (int i = 0; i < 35; i++) StepBoth(0.02f);
                    combat.UpdateAimForWorldPosition(aimWorldRight, immediate: true);
                    CaptureFrame(captureCam, player.transform.position + new Vector3(0f, 0.25f, 0f), 2.2f, CaptureDir + "/04_onfoot_with_escorts.png");
                    relicRuntime.SetEscortVerificationOverrides(null, null);
                    eightDir.ClearAimOverrideForVerification();

                    // 권총 초당 피해 50% 확인 (드론 유물 배율 제외, 스탯 변화 반영)
                    var pistol = combat.currentWeapon as ValkyrieEmergencyPistolWeapon;
                    Require(pistol != null, "비상 권총 누락");
                    float valkDps = (valkyrieData.damage * pm.GetWeaponDamageMultiplier(valkyrieData)) / valkyrieData.cooldown;
                    Require(Mathf.Abs(pistol.CurrentPistolDps - valkDps * 0.5f) < 0.05f,
                        $"권총 DPS 50% 오류: {pistol.CurrentPistolDps} != {valkDps * 0.5f}");

                    // 권총 8방향 캡처 (폭발·호위 드론 방해 없이 플레이어와 권총만 깔끔하게 촬영)
                    Vector3 savedPlayerPos = player.transform.position;
                    player.transform.position = origin + new Vector3(12f, 0f, 0f);
                    CapturePistol8Directions(captureCam, player, combat, eightDir, CaptureDir + "/03_pistol_8dir.png");
                    player.transform.position = savedPlayerPos;

                    // SynchronizeWeapon이 임시 권총을 발키리로 되돌리지 않음
                    typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                    Require(combat.currentWeapon is ValkyrieEmergencyPistolWeapon, "SynchronizeWeapon이 권총을 발키리로 되돌림");

                    // 유물 뺐다 끼기 / Remove→Apply 재계산으로 게이지가 초기화되지 않음
                    float gaugeBefore = emergencyRuntime.RescueGauge;
                    emergencyEffect.RemoveEffect(pm, 1);
                    emergencyRuntime.FlushPendingRemovals();
                    StepBoth(0.5f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.OnFoot && emergencyRuntime.RescueGauge > gaugeBefore,
                        "유물 해제 후 비상 상태가 유지되지 않음");
                    emergencyEffect.ApplyEffect(pm, 1);

                    // 무기 교체 꼼수 방지: 다른 무기로 바꾸면 구출 바 숨김, 발키리로 돌아오면 권총 복귀
                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, outlawData, false);
                    typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                    Require(combat.currentWeapon.weaponData == outlawData, "다른 무기 장착 실패");
                    Require(emergencyRuntime.RescueBarInstance == null || !emergencyRuntime.RescueBarInstance.IsVisible, "다른 무기 장착 시 구출 바 미숨김");
                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, valkyrieData, false);
                    typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                    Require(combat.currentWeapon is ValkyrieEmergencyPistolWeapon, "발키리 재장착 꼼수로 드론을 되찾음");

                    // 저장 데이터에 발키리가 유지되는지 확인
                    SaveData saveData = new SaveData();
                    equipMgr.PopulateSaveData(saveData);
                    Require(saveData.equippedItemsData.Any(e => e.slotType == EquipmentSlotType.Weapon && e.itemId == valkyrieData.ID),
                        "저장 데이터에 발키리가 유지되지 않음");

                    // 강하 & 재탑승 (게이지 가득 채움)
                    for (int i = 0; i < 400 && emergencyRuntime.State == ValkyrieEmergencyState.OnFoot; i++)
                        StepBoth(0.05f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.Remounting, "게이지 만충 후 강하 미시작");

                    // 강하 중간 캡처 (권총 조준을 대각선으로 둔 상태에서 강하 -> 재탑승 즉시 프레임 회전 0 검증)
                    for (int i = 0; i < 16; i++) StepBoth(0.025f); // t=0.40s
                    combat.UpdateAimForWorldPosition(player.transform.position + new Vector3(-3f, -3f, 0f), immediate: true);
                    Require(emergencyRuntime.IsDescendingDroneVisible && emergencyRuntime.IsDroneParachuteVisible &&
                        emergencyRuntime.DroneParachuteAlpha > 0.99f, "강하 드론/낙하산 미표시");
                    CaptureFrame(captureCam, player.transform.position + new Vector3(0f, 1.55f, 0f), 3.6f, CaptureDir + "/05_drone_descent.png");

                    // 강하 완료 -> 재탑승 (교체한 그 프레임에 드론 회전=0, 위치=플레이어 일치 검증)
                    float hpBeforeRemount = health.CurrentHealth;
                    for (int i = 0; i < 20 && emergencyRuntime.State == ValkyrieEmergencyState.Remounting; i++) StepBoth(0.025f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.Ready, "재탑승 완료 후 Ready 미전환");
                    var remountedDrone = combat.currentWeapon as ValkyrieWeapon;
                    Require(remountedDrone != null, "재탑승 후 발키리 미장착");
                    Require(Quaternion.Angle(remountedDrone.transform.rotation, Quaternion.identity) < 0.01f &&
                        Vector3.Distance(remountedDrone.transform.position, player.transform.position) < 0.001f,
                        $"재탑승 즉시 프레임 드론 정렬 오류: rot={remountedDrone.transform.eulerAngles}, pos={remountedDrone.transform.position} vs {player.transform.position}");
                    Require(Mathf.Abs(health.CurrentHealth - (hpBeforeRemount + 20f)) < 0.05f, $"재탑승 회복 오류: {health.CurrentHealth}");
                    Require(Mathf.Abs(emergencyRuntime.CooldownRemaining - 120f) < 1f, $"재탑승 쿨타임 오류: {emergencyRuntime.CooldownRemaining}");
                    Require(!relicRuntime.IsRotaryOverheated && relicRuntime.RotaryHeat <= 0.001f, "재탑승 후 과열 미초기화");
                    // 재탑승 직후 캡처 (교체 프레임 + 0.2초 뒤)
                    Arms.InvokeOptionalLifecycle(remountedDrone, "Awake");
                    remountedDrone.Initialize(valkyrieData);
                    CaptureFrame(captureCam, player.transform.position + new Vector3(0f, 0.25f, 0f), 2.4f, CaptureDir + "/06_remount_after.png");
                    for (int i = 0; i < 10; i++) StepBoth(0.02f);
                    CaptureFrame(captureCam, player.transform.position + new Vector3(0f, 0.25f, 0f), 2.4f, CaptureDir + "/06_remount_after_02s.png");

                    // 쿨타임 중 재발동 불가
                    Require(!emergencyRuntime.CanTriggerEmergency(), "쿨타임 중 재발동 가능");

                    // 레벨 7 쿨타임(90초) 반영 확인
                    emergencyEffect.ApplyEffect(pm, 7);
                    Require(Mathf.Abs(emergencyRuntime.CooldownDuration - 90f) < 0.01f &&
                        emergencyRuntime.CooldownRemaining <= 90.01f, "레벨 7 쿨타임 상한 반영 오류");

                    revive.RemoveEffect(pm, 1);
                    airForceTier6.RemoveEffect(pm, 1);
                    thruster.RemoveEffect(pm, 1);
                    rotary.RemoveEffect(pm, 1);
                    missile.RemoveEffect(pm, 1);
                    relicRuntime.FlushPendingRemovals();
                    results.Add("PASS 발동·우선순위·체력·무적·DoT·폭발무피해·호위유지·권총DPS·꼼수방지·재탑승·쿨타임");
                });

                // 2. 게이지 충전 시간 검증 (20초 / 약 9초 / 최소 6초) + 맨몸 사망 + 방 이동 정리
                Arms.RunVerificationStep(results, "게이지 시간(20초/9초/6초)·맨몸 사망·방 이동 정리", () =>
                {
                    // (a) 가만히 있을 때 20초
                    float SimulateGaugeTime(float damagePerShot, float shotInterval, float statsDamageBonus)
                    {
                        emergencyRuntime.HandlePlayerDied();
                        StatModifier mod = null;
                        if (statsDamageBonus > 0f)
                        {
                            mod = new StatModifier { stat = StatType.RangedDamage, value = statsDamageBonus, isPercentage = true };
                            pm.AddTemporaryStatModifier(mod);
                        }
                        combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                        Arms.InvokeOptionalLifecycle(combat.currentWeapon, "Awake");
                        combat.currentWeapon.Initialize(valkyrieData);
                        health.InitializeHealth(100f);
                        emergencyEffect.ApplyEffect(pm, 1);
                        health.TakeDamage(999f);
                        for (int i = 0; i < 60 && emergencyRuntime.State == ValkyrieEmergencyState.Ejecting; i++)
                            StepBoth(0.02f);

                        float elapsed = 0f;
                        float shotTimer = 0f;
                        var pistol = combat.currentWeapon as ValkyrieEmergencyPistolWeapon;
                        float actualShotDmg = damagePerShot < 0f ? pistol.CurrentPistolShotDamage : damagePerShot;
                        while (emergencyRuntime.State == ValkyrieEmergencyState.OnFoot && elapsed < 30f)
                        {
                            const float Dt = 0.02f;
                            StepBoth(Dt);
                            elapsed += Dt;
                            if (shotInterval > 0f)
                            {
                                shotTimer += Dt;
                                if (shotTimer >= shotInterval)
                                {
                                    shotTimer -= shotInterval;
                                    events.TriggerEnemyDamagedByPlayer(actualShotDmg);
                                }
                            }
                        }
                        if (mod != null) pm.RemoveTemporaryStatModifier(mod);
                        return elapsed;
                    }

                    float passiveTime = SimulateGaugeTime(0f, 0f, 0f);
                    float pistolBaseTime = SimulateGaugeTime(-1f, 0.30f, 0f);
                    float pistolBuffedTime = SimulateGaugeTime(-1f, 0.30f, 1.5f); // 공격력 +150%여도 동일 ~9초
                    float extremeTime = SimulateGaugeTime(9999f, 0.05f, 0f); // 아무리 강해도 최소 6초

                    Require(Mathf.Abs(passiveTime - 20f) < 0.25f, $"패시브 게이지 시간 오류: {passiveTime:F2}s");
                    Require(Mathf.Abs(pistolBaseTime - 9f) < 0.45f, $"권총 연속 적중 게이지 시간 오류: {pistolBaseTime:F2}s");
                    Require(Mathf.Abs(pistolBuffedTime - 9f) < 0.45f, $"고스탯 권총 게이지 시간 오류: {pistolBuffedTime:F2}s");
                    Require(extremeTime >= 5.95f && extremeTime <= 6.3f, $"최소 6초 제한 오류: {extremeTime:F2}s");

                    // (b) 맨몸 사망 시 비상 버튼은 막지 않고 OnPlayerDied 발생
                    emergencyRuntime.HandlePlayerDied();
                    combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                    Arms.InvokeOptionalLifecycle(combat.currentWeapon, "Awake");
                    combat.currentWeapon.Initialize(valkyrieData);
                    health.InitializeHealth(100f);
                    emergencyEffect.ApplyEffect(pm, 1);
                    health.TakeDamage(999f);
                    for (int i = 0; i < 60 && emergencyRuntime.State == ValkyrieEmergencyState.Ejecting; i++)
                        StepBoth(0.02f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.OnFoot, "맨몸 진입 실패");
                    // 무적 만료 후 사망 유도
                    typeof(PlayerHealth).GetField("timedInvulnerableUntil", PrivateInstance)?.SetValue(health, -999f);
                    bool diedFired = false;
                    Action onDied = () => diedFired = true;
                    PlayerHealth.OnPlayerDied += onDied;
                    try { health.TakeDamage(999f); }
                    finally { PlayerHealth.OnPlayerDied -= onDied; }
                    Require(diedFired && emergencyRuntime.State == ValkyrieEmergencyState.Ready, "맨몸 사망 처리 오류");

                    // (c) 탈출 중 방 이동 시 즉시 착지 완료 & 연출 정리
                    combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                    Arms.InvokeOptionalLifecycle(combat.currentWeapon, "Awake");
                    combat.currentWeapon.Initialize(valkyrieData);
                    health.InitializeHealth(100f);
                    emergencyEffect.ApplyEffect(pm, 1);
                    health.TakeDamage(999f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.Ejecting, "탈출 시작 실패");
                    emergencyRuntime.HandleRoomTransition();
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.OnFoot && !controller.IsExternalControlLocked && !emergencyRuntime.IsWreckSequenceActive,
                        "방 이동 시 탈출 즉시 완료/정리 실패");

                    results.Add($"PASS 게이지·맨몸사망·방이동: 패시브={passiveTime:F2}s, 권총={pistolBaseTime:F2}s(고스탯={pistolBuffedTime:F2}s), 상한={extremeTime:F2}s");
                });

                // 3. 리뷰 회귀 검증: 2회 연속 발동·재탑승(낙하산 알파 복원), 강하/탈출 중 무기 교체·빈 슬롯·다른 발키리, 타 무기 EquipWeapon
                Arms.RunVerificationStep(results, "2회 연속 재탑승·강하/탈출 중 무기 교체·타 무기 EquipWeapon", () =>
                {
                    // (a) 2회 연속 발동·재탑승 시 두 번째 강하에서도 큰 낙하산이 알파 1로 표시되어야 함
                    emergencyRuntime.HandlePlayerDied();
                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, valkyrieData, false);
                    combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                    Arms.InvokeOptionalLifecycle(combat.currentWeapon, "Awake");
                    combat.currentWeapon.Initialize(valkyrieData);
                    health.InitializeHealth(100f);
                    emergencyEffect.ApplyEffect(pm, 1);

                    for (int cycle = 1; cycle <= 2; cycle++)
                    {
                        health.TakeDamage(999f);
                        ClearEditModeHitFlash();
                        for (int i = 0; i < 60 && emergencyRuntime.State == ValkyrieEmergencyState.Ejecting; i++) StepBoth(0.02f);
                        for (int i = 0; i < 450 && emergencyRuntime.State == ValkyrieEmergencyState.OnFoot; i++) StepBoth(0.05f);
                        Require(emergencyRuntime.State == ValkyrieEmergencyState.Remounting, $"{cycle}회차 강하 시작 실패");
                        StepBoth(0.20f);
                        Require(emergencyRuntime.IsDroneParachuteVisible && emergencyRuntime.DroneParachuteAlpha > 0.99f,
                            $"{cycle}회차 강하 중 큰 낙하산 투명/미표시: visible={emergencyRuntime.IsDroneParachuteVisible}, alpha={emergencyRuntime.DroneParachuteAlpha:F2}");
                        for (int i = 0; i < 40 && emergencyRuntime.State == ValkyrieEmergencyState.Remounting; i++) StepBoth(0.025f);
                        Require(emergencyRuntime.State == ValkyrieEmergencyState.Ready && combat.currentWeapon is ValkyrieWeapon, $"{cycle}회차 재탑승 실패");
                        // 분리된 낙하산이 알파 0까지 완전히 사라질 때까지 진행 + 쿨타임 경과
                        for (int i = 0; i < 30; i++) StepBoth(0.05f);
                        if (cycle == 1)
                        {
                            StepBoth(125f);
                            typeof(PlayerHealth).GetField("timedInvulnerableUntil", PrivateInstance)?.SetValue(health, -999f);
                        }
                    }

                    // (b) 강하 중 다른 무기(Outlaw)로 교체 -> 강하 취소, 만충 OnFoot, 방 이동으로도 발키리 덮어쓰지 않음 -> 발키리 재장착 시 강하 처음부터 시작
                    StepBoth(125f);
                    typeof(PlayerHealth).GetField("timedInvulnerableUntil", PrivateInstance)?.SetValue(health, -999f);
                    health.TakeDamage(999f);
                    ClearEditModeHitFlash();
                    for (int i = 0; i < 60 && emergencyRuntime.State == ValkyrieEmergencyState.Ejecting; i++) StepBoth(0.02f);
                    for (int i = 0; i < 450 && emergencyRuntime.State == ValkyrieEmergencyState.OnFoot; i++) StepBoth(0.05f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.Remounting, "강하 교체 테스트 진입 실패");
                    StepBoth(0.30f);

                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, outlawData, false);
                    typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.OnFoot && emergencyRuntime.RescueGauge >= 0.999f, "강하 중 타 무기 교체 시 만충 OnFoot 전환 실패");
                    Require(!emergencyRuntime.IsDescendingDroneVisible && !emergencyRuntime.IsDroneParachuteVisible, "강하 취소 후 드론/낙하산이 남음");
                    Require(combat.currentWeapon.weaponData == outlawData, "타 무기가 유지되지 않음");
                    StepBoth(1.0f);
                    emergencyRuntime.HandleRoomTransition();
                    Require(combat.currentWeapon.weaponData == outlawData, "강하 취소 후 방 이동/진행으로 발키리가 덮어씌워짐");

                    // 장비 칸이 비었을 때도 발키리를 강제로 장착하지 않음
                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, null, false);
                    typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                    StepBoth(0.5f);
                    emergencyRuntime.HandleRoomTransition();
                    Require(combat.currentWeapon == null, "빈 장비 칸에 발키리가 강제 장착됨");

                    // 다른 발키리 인스턴스로 교체해 장착하면 새 발키리(valkyrieData2)를 태워야 함
                    WeaponData valkyrieData2 = Object.Instantiate(valkyrieData);
                    try
                    {
                        valkyrieData2.damage = valkyrieData.damage * 1.5f;
                        equipMgr.SetEquipment(EquipmentSlotType.Weapon, valkyrieData2, false);
                        typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                        Require(emergencyRuntime.State == ValkyrieEmergencyState.Remounting, "발키리 재장착 시 강하 재시작 실패");
                        for (int i = 0; i < 40 && emergencyRuntime.State == ValkyrieEmergencyState.Remounting; i++) StepBoth(0.025f);
                        Require(combat.currentWeapon is ValkyrieWeapon && combat.currentWeapon.weaponData == valkyrieData2,
                            "현재 장비 칸의 새 발키리가 아닌 이전 발키리가 장착됨");
                    }
                    finally
                    {
                        Object.DestroyImmediate(valkyrieData2);
                    }

                    // (c) 탈출(Ejecting) 중 다른 무기로 교체 시 타 무기 유지 + 정상 착지
                    StepBoth(125f);
                    typeof(PlayerHealth).GetField("timedInvulnerableUntil", PrivateInstance)?.SetValue(health, -999f);
                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, valkyrieData, false);
                    combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                    health.TakeDamage(999f);
                    ClearEditModeHitFlash();
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.Ejecting, "탈출 중 교체 테스트 진입 실패");
                    equipMgr.SetEquipment(EquipmentSlotType.Weapon, outlawData, false);
                    typeof(PlayerManager).GetMethod("SynchronizeWeapon", PrivateInstance)?.Invoke(pm, null);
                    Require(combat.currentWeapon.weaponData == outlawData, "탈출 중 타 무기 교체 실패");
                    for (int i = 0; i < 60 && emergencyRuntime.State == ValkyrieEmergencyState.Ejecting; i++) StepBoth(0.02f);
                    Require(emergencyRuntime.State == ValkyrieEmergencyState.OnFoot && combat.currentWeapon.weaponData == outlawData,
                        "탈출 완료 후 타 무기가 유지되지 않음");

                    // (d) PlayerCombat.EquipWeapon 변경 회귀: 무법자(HandPivot), 홍련(레이저), 발키리(OverrideRotation) 전환 검증
                    emergencyRuntime.HandlePlayerDied();
                    combat.EquipWeapon(outlawData.weaponPrefab, outlawData);
                    combat.UpdateAimForWorldPosition(player.transform.position + new Vector3(4f, 2f, 0f), immediate: true);
                    Transform wp = typeof(PlayerCombat).GetField("weaponPoint", PrivateInstance)?.GetValue(combat) as Transform;
                    Require(combat.currentWeapon is OutlawWeapon && wp != null && Vector3.Distance(wp.position, player.transform.position) > 0.1f, "무법자 장착/손조준 오류");

                    WeaponData crimsonData = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/CrimsonLotus.asset");
                    if (crimsonData != null && crimsonData.weaponPrefab != null)
                    {
                        combat.EquipWeapon(crimsonData.weaponPrefab, crimsonData);
                        combat.UpdateAimForWorldPosition(player.transform.position + new Vector3(4f, 0f, 0f), immediate: true);
                        Require(combat.currentWeapon is CrimsonLotusWeapon, "홍련 장착 오류");
                    }

                    combat.EquipWeapon(valkyrieData.weaponPrefab, valkyrieData);
                    Require(combat.currentWeapon is ValkyrieWeapon &&
                        Quaternion.Angle(wp.localRotation, Quaternion.identity) < 0.01f &&
                        wp.localPosition.sqrMagnitude < 0.0001f &&
                        Vector3.Distance(wp.localScale, Vector3.one) < 0.001f, "발키리 장착 즉시 weaponPoint 초기화 실패");

                    results.Add("PASS 2회 연속 재탑승·강하/탈출 중 무기 교체·빈 슬롯·새 발키리·타 무기 EquipWeapon");
                });
            }
            finally
            {
                try { if (emergencyRuntime != null) Arms.InvokeOptionalLifecycle(emergencyRuntime, "OnDisable"); } catch { }
                try { if (relicRuntime != null) Arms.InvokeOptionalLifecycle(relicRuntime, "OnDisable"); } catch { }
                if (pm != null)
                {
                    try { Arms.InvokeOptionalLifecycle(pm, "OnDisable"); } catch { }
                    Object.DestroyImmediate(pm.gameObject);
                }
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);
                if (captureCam != null) Object.DestroyImmediate(captureCam.gameObject);
                Object.DestroyImmediate(valkyrieData);
                Object.DestroyImmediate(outlawData);
                SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void CapturePistol8Directions(Camera cam, GameObject player, PlayerCombat combat, PlayerEightDirectionSprite eightDir, string path)
        {
            const int CellSize = 192;
            Texture2D sheet = new Texture2D(CellSize * 4, CellSize * 2, TextureFormat.RGBA32, false);

            for (int dir = 0; dir < 8; dir++)
            {
                float rad = (dir * 45f - 90f) * Mathf.Deg2Rad;
                Vector2 aim = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                eightDir.SetAimOverrideForVerification(aim);
                eightDir.SyncDirectionNow(aim);

                bool facingRight = aim.x >= -0.01f;
                SpriteRenderer playerSr = player.GetComponent<SpriteRenderer>();
                if (playerSr != null) playerSr.flipX = !facingRight;
                eightDir.StepMountPose(0f, false);

                // PlayerCombat의 실제 조준 갱신 경로를 통해 손 위치·각도·반전을 반영합니다.
                combat.UpdateAimForWorldPosition(player.transform.position + (Vector3)(aim * 5f), immediate: true);

                Texture2D cellTex = RenderToTexture(cam, player.transform.position + new Vector3(0f, 0.1f, 0f), 1.15f, CellSize, CellSize);
                int col = dir % 4;
                int row = 1 - (dir / 4);
                sheet.SetPixels(col * CellSize, row * CellSize, CellSize, CellSize, cellTex.GetPixels());
                Object.DestroyImmediate(cellTex);
            }

            eightDir.ClearAimOverrideForVerification();
            sheet.Apply();
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
        }

        private static void CaptureFrame(Camera cam, Vector3 center, float orthoSize, string path)
        {
            Texture2D tex = RenderToTexture(cam, center, orthoSize, 512, 512);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static Texture2D RenderToTexture(Camera cam, Vector3 center, float orthoSize, int width, int height)
        {
            cam.transform.position = new Vector3(center.x, center.y, -10f);
            cam.orthographicSize = orthoSize;
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = prev;
            rt.Release();
            Object.DestroyImmediate(rt);
            return tex;
        }
    }
}

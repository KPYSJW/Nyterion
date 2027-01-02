using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEngine;
using Arms = Nytherion.Editor.ValkyrieArmsRelicSetup;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 발키리 전설 유물 "비상 버튼(DroneEmergencyButton)"의 에셋·프리팹·임포트 설정 생성 및 전체 검증·캡처를 수행합니다.
    /// output/valkyrie_emergency/setup.request 에 all / verify / setup 을 쓰면 자동 실행됩니다.
    /// </summary>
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

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 PistolPivot = new Vector2(4.5f / 16f, (10f - 6f) / 10f);
        private static readonly Vector3 PistolMuzzleLocalOffset = new Vector3((16f - 4.5f) / 32f, (6f - 3f) / 32f, 0f);
        private static readonly Vector2 ExplosionPivot = new Vector2(64f / 128f, (104f - 84f) / 104f);
        private static readonly Vector2 PlayerParachutePivot = new Vector2(40f / 80f, (72f - 62f) / 72f);
        private static readonly Vector2 DroneParachutePivot = new Vector2(52f / 104f, (84f - 76f) / 84f);

        [MenuItem("Tools/Nytherion/Valkyrie/비상 버튼 유물 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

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
    }
}

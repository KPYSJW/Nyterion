using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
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
    public static class ReactionRelicsSetup
    {
        public const string OutputDir = "output/reaction-relics";
        public const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/ReactionRelics";
        public const string SpriteFolder = "Assets/Nytherion/Art/Relics/Sprites/ReactionRelics";
        public const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        public const string GachaPoolFolder = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic";
        public const string ThermalShockTranscendencePath =
            "Assets/Nytherion/Data/ScriptableObjects/Relics/ThermalShockTranscendence.asset";
        public const string CorrosiveFlameTranscendencePath =
            "Assets/Nytherion/Data/ScriptableObjects/Relics/CorrosiveFlameTranscendence.asset";

        private const BindingFlags NonPublicInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        private sealed class RelicSpec
        {
            public readonly string Id;
            public readonly string KoreanName;
            public readonly string EnglishName;
            public readonly Rarity Rarity;
            public readonly string DescriptionKr;
            public readonly string DescriptionEn;
            public readonly Func<RelicEffectModule> CreateModule;

            public RelicSpec(
                string id,
                string koreanName,
                string englishName,
                Rarity rarity,
                string descriptionKr,
                string descriptionEn,
                Func<RelicEffectModule> createModule)
            {
                Id = id;
                KoreanName = koreanName;
                EnglishName = englishName;
                Rarity = rarity;
                DescriptionKr = descriptionKr;
                DescriptionEn = descriptionEn;
                CreateModule = createModule;
            }
        }

        static ReactionRelicsSetup()
        {
            EditorApplication.update += Update;
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            string setupRequest = OutputDir + "/setup.request";
            if (File.Exists(setupRequest))
            {
                File.Delete(setupRequest);
                try
                {
                    CreateAssets();
                    ValidateAll();
                }
                catch (Exception error)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/validation.txt", "FAIL: " + error, Encoding.UTF8);
                    Debug.LogException(error);
                }
                return;
            }

            string validateRequest = OutputDir + "/validate.request";
            if (File.Exists(validateRequest))
            {
                File.Delete(validateRequest);
                try
                {
                    ValidateAll();
                }
                catch (Exception error)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/validation.txt", "FAIL: " + error, Encoding.UTF8);
                    Debug.LogException(error);
                }
            }
        }

        private static List<RelicSpec> BuildSpecs(ThermalShockExplosionVFX thermalExplosionPrefab)
        {
            return new List<RelicSpec>
            {
                new RelicSpec(
                    "Thermometer",
                    "온도계",
                    "Thermometer",
                    Rarity.Epic,
                    "[화상·냉기 동시 적중 시]\n• 화상과 냉기를 소모해 폭발\n• 주변 적 최대 4명에게 적중 피해의 80% 피해 (레벨당 +10%)\n• 같은 적에게는 1.5초마다 발동",
                    "[Hit with both Burn and Ice]\n• Consumes both to trigger an explosion\n• Deals 80% of hit damage to up to 4 nearby enemies (+10% / Lv)\n• Once every 1.5s per enemy",
                    () => new RelicEffectModule
                    {
                        description_KR = string.Empty,
                        description_EN = string.Empty,
                        condition = null,
                        effects = new List<RelicEffectBase>
                        {
                            new ThermalShockEffect
                            {
                                damageRatio = 0.8f,
                                damageRatioPerLevel = 0.1f,
                                explosionRadius = 1f,
                                maxTargets = 4,
                                explosionEffectPrefab = thermalExplosionPrefab,
                                consumeStatuses = true,
                                perTargetCooldown = 1.5f
                            }
                        }
                    }),
                new RelicSpec(
                    "RustyLantern",
                    "녹슨 등잔",
                    "Rusty Lantern",
                    Rarity.Epic,
                    "[화상·중독 동시 상태]\n• 화상·중독 지속 피해 +25% (레벨당 +5%)\n• 피해 간격 -25%",
                    "[Burning and Poisoned]\n• Burn and Poison damage +25% (+5% / Lv)\n• Damage interval -25%",
                    () => new RelicEffectModule
                    {
                        description_KR = string.Empty,
                        description_EN = string.Empty,
                        condition = null,
                        effects = new List<RelicEffectBase>
                        {
                            new CorrosiveFlameEffect
                            {
                                tickDamageMultiplier = 1.25f,
                                tickDamageMultiplierPerLevel = 0.05f,
                                tickIntervalMultiplier = 0.75f
                            }
                        }
                    })
            };
        }

        [MenuItem("Tools/Nytherion/유물/반응 유물 2종 생성")]
        public static void CreateAssets()
        {
            Directory.CreateDirectory(OutputDir);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            EnsureFolder(RelicFolder);

            ThermalShockExplosionVFX thermalExplosionPrefab = LoadThermalExplosionPrefab();
            if (thermalExplosionPrefab == null)
            {
                throw new InvalidOperationException("ThermalShockTranscendence.asset의 explosionEffectPrefab을 찾지 못했습니다.");
            }

            List<RelicSpec> specs = BuildSpecs(thermalExplosionPrefab);

            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (!File.Exists(spritePath))
                {
                    throw new InvalidOperationException("아이콘 PNG 누락: " + spritePath);
                }
            }

            bool reimportedAny = false;
            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                if (ConfigureIconImporter(spritePath))
                {
                    reimportedAny = true;
                }
            }
            if (reimportedAny)
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            if (database == null)
            {
                throw new InvalidOperationException("RelicDatabase.asset 누락: " + DatabasePath);
            }
            if (database.allRelics == null)
            {
                database.allRelics = new List<RelicData>();
            }

            StringTableCollection localizationCollection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            List<string> createdOrUpdated = new List<string>();

            foreach (RelicSpec spec in specs)
            {
                string spritePath = SpriteFolder + "/" + spec.Id + ".png";
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                if (icon == null)
                {
                    throw new InvalidOperationException("스프라이트 로드 실패: " + spritePath);
                }

                string assetPath = RelicFolder + "/" + spec.Id + ".asset";
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
                if (relic == null)
                {
                    relic = ScriptableObject.CreateInstance<RelicData>();
                    AssetDatabase.CreateAsset(relic, assetPath);
                }

                relic.relicName = spec.Id;
                relic.koreanName = spec.KoreanName;
                relic.englishName = spec.EnglishName;
                relic.description_KR = spec.DescriptionKr;
                relic.description_EN = spec.DescriptionEn;
                relic.Image = icon;
                relic.rarity = spec.Rarity;
                relic.level = 1;
                relic.isDisabled = false;
                relic.saveOnly = false;
                relic.preserveCustomInfluenceZones = false;
                relic.synergySeriesId = string.Empty;
                relic.synergySetBonusData = null;
                relic.unlockMilestoneID = string.Empty;
                relic.shape = new List<Vector2Int> { Vector2Int.zero };
                relic.effectModules = new List<RelicEffectModule> { spec.CreateModule() };

                RelicInfluencePolicy.Normalize(relic);
                EditorUtility.SetDirty(relic);

                int existingIndex = database.allRelics.IndexOf(relic);
                if (existingIndex < 0)
                {
                    database.allRelics.Add(relic);
                    EditorUtility.SetDirty(database);
                }
                else
                {
                    for (int i = database.allRelics.Count - 1; i > existingIndex; i--)
                    {
                        if (database.allRelics[i] == relic)
                        {
                            database.allRelics.RemoveAt(i);
                            EditorUtility.SetDirty(database);
                        }
                    }
                }

                RegisterLocalizationEntry(localizationCollection, relic);
                createdOrUpdated.Add(spec.Id);
            }

            if (localizationCollection != null)
            {
                EditorUtility.SetDirty(localizationCollection.SharedData);
            }

            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);

            File.WriteAllText(
                OutputDir + "/setup.txt",
                $"PASS: 반응 유물 {createdOrUpdated.Count}종 생성/갱신 완료: " + string.Join(", ", createdOrUpdated),
                Encoding.UTF8);
            Debug.Log("[ReactionRelicsSetup] 반응 유물 2종 설정 완료");
        }

        [MenuItem("Tools/Nytherion/유물/반응 유물 2종 검증")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            List<string> failures = new List<string>();
            StringBuilder report = new StringBuilder();

            ThermalShockExplosionVFX thermalPrefab = LoadThermalExplosionPrefab();
            List<RelicSpec> specs = BuildSpecs(thermalPrefab);

            ValidateAssetsDbGachaLocalization(specs, thermalPrefab, failures, report);
            ValidateLevelScalingAndEffects(failures, report);
            ValidateSaveLoadRestoration(failures, report);

            string summary = failures.Count == 0
                ? "PASS: 반응 유물 2종(온도계·녹슨 등잔) 전체 검증 통과"
                : $"FAIL: {failures.Count}건 실패";

            StringBuilder output = new StringBuilder();
            output.AppendLine(summary);
            output.Append(report);
            if (failures.Count > 0)
            {
                output.AppendLine("--- Failures ---");
                foreach (string failure in failures)
                {
                    output.AppendLine(failure);
                }
            }

            File.WriteAllText(OutputDir + "/validation.txt", output.ToString(), Encoding.UTF8);
            Debug.Log("[ReactionRelicsSetup] " + summary);
        }

        private static void ValidateAssetsDbGachaLocalization(
            List<RelicSpec> specs,
            ThermalShockExplosionVFX expectedExplosionPrefab,
            List<string> failures,
            StringBuilder report)
        {
            int before = failures.Count;
            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            Check(database != null && database.allRelics != null, "[DB] RelicDatabase.asset 로드 실패", failures);

            // 전체 DB 내 ID·이름 중복 검사
            if (database != null && database.allRelics != null)
            {
                List<RelicData> validRelics = database.allRelics.Where(r => r != null).ToList();
                foreach (RelicSpec spec in specs)
                {
                    Check(validRelics.Count(r => r.relicName == spec.Id) == 1,
                        $"[DB] ID 중복 또는 누락: {spec.Id}", failures);
                    Check(validRelics.Count(r => r.koreanName == spec.KoreanName) == 1,
                        $"[DB] 한국어 이름 중복 또는 누락: {spec.KoreanName}", failures);
                    Check(validRelics.Count(r => r.englishName == spec.EnglishName) == 1,
                        $"[DB] 영어 이름 중복 또는 누락: {spec.EnglishName}", failures);
                }
            }

            Dictionary<Rarity, GachaPoolSO> gachaPools = new Dictionary<Rarity, GachaPoolSO>();
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>($"{GachaPoolFolder}/{rarity}_Relic.asset");
                if (pool != null) gachaPools[rarity] = pool;
            }

            StringTableCollection localization = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (localization == null)
            {
                report.AppendLine("[Localization] Relics StringTableCollection 미존재(프로젝트 미구성 상태) — RelicData KR/EN 폴백 필드로 검증");
            }

            foreach (RelicSpec spec in specs)
            {
                string path = RelicFolder + "/" + spec.Id + ".asset";
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                Check(relic != null, $"[Asset] 누락: {path}", failures);
                if (relic == null) continue;

                Check(relic.relicName == spec.Id, $"[{spec.Id}] relicName 불일치", failures);
                Check(relic.koreanName == spec.KoreanName, $"[{spec.Id}] koreanName 불일치", failures);
                Check(relic.englishName == spec.EnglishName, $"[{spec.Id}] englishName 불일치", failures);
                Check(relic.description_KR == spec.DescriptionKr, $"[{spec.Id}] description_KR 불일치", failures);
                Check(relic.description_EN == spec.DescriptionEn, $"[{spec.Id}] description_EN 불일치", failures);
                Check(relic.rarity == spec.Rarity, $"[{spec.Id}] rarity 불일치", failures);
                Check(string.IsNullOrEmpty(relic.synergySeriesId) && relic.synergySetBonusData == null,
                    $"[{spec.Id}] 세트 소속이 비어있어야 함", failures);
                Check(string.IsNullOrEmpty(relic.unlockMilestoneID),
                    $"[{spec.Id}] 해금 조건이 비어있어야 함", failures);
                Check(relic.Image != null, $"[{spec.Id}] 아이콘 참조 누락", failures);
                Check(relic.effectModules != null && relic.effectModules.Count == 1,
                    $"[{spec.Id}] effectModules 수 오류", failures);

                if (relic.effectModules != null && relic.effectModules.Count == 1)
                {
                    RelicEffectModule mod = relic.effectModules[0];
                    Check(mod != null && mod.condition == null, $"[{spec.Id}] condition은 null이어야 함", failures);
                    if (spec.Id == "Thermometer")
                    {
                        ThermalShockEffect fx = mod?.effects?.OfType<ThermalShockEffect>().FirstOrDefault();
                        Check(fx != null &&
                              Mathf.Approximately(fx.damageRatio, 0.8f) &&
                              Mathf.Approximately(fx.damageRatioPerLevel, 0.1f) &&
                              Mathf.Approximately(fx.explosionRadius, 1f) &&
                              fx.maxTargets == 4 &&
                              fx.explosionEffectPrefab == expectedExplosionPrefab &&
                              fx.consumeStatuses &&
                              Mathf.Approximately(fx.perTargetCooldown, 1.5f),
                            "[Thermometer] ThermalShockEffect 값/프리팹 참조 불일치", failures);
                    }
                    else if (spec.Id == "RustyLantern")
                    {
                        CorrosiveFlameEffect fx = mod?.effects?.OfType<CorrosiveFlameEffect>().FirstOrDefault();
                        Check(fx != null &&
                              Mathf.Approximately(fx.tickDamageMultiplier, 1.25f) &&
                              Mathf.Approximately(fx.tickDamageMultiplierPerLevel, 0.05f) &&
                              Mathf.Approximately(fx.tickIntervalMultiplier, 0.75f),
                            "[RustyLantern] CorrosiveFlameEffect 값 불일치", failures);
                    }
                }

                // 가챠 풀 등록 확인
                foreach (KeyValuePair<Rarity, GachaPoolSO> pair in gachaPools)
                {
                    int count = pair.Value.items != null ? pair.Value.items.Count(i => i != null && i.item == relic) : 0;
                    int expected = pair.Key == spec.Rarity ? 1 : 0;
                    Check(count == expected, $"[{spec.Id}] {pair.Key}_Relic 가챠 풀 등록 횟수={count} (기대 {expected})", failures);
                }

                // 현지화 KR/EN 확인
                if (localization != null)
                {
                    foreach (StringTable table in localization.StringTables)
                    {
                        if (table == null) continue;
                        string code = table.LocaleIdentifier.Code;
                        bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                        bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                        if (!isKo && !isEn) continue;

                        StringTableEntry nameEntry = table.GetEntry(LocalizationKeys.RelicName(spec.Id));
                        StringTableEntry descEntry = table.GetEntry(LocalizationKeys.RelicDescription(spec.Id));
                        Check(nameEntry != null && nameEntry.Value == (isKo ? spec.KoreanName : spec.EnglishName),
                            $"[{spec.Id}] 현지화 이름 불일치 ({code})", failures);
                        Check(descEntry != null && descEntry.Value == (isKo ? spec.DescriptionKr : spec.DescriptionEn),
                            $"[{spec.Id}] 현지화 설명 불일치 ({code})", failures);
                    }
                }
            }

            report.AppendLine($"[Assets/DB/Gacha/Localization] {(failures.Count == before ? "PASS" : "FAIL")} (2종 에셋·아이콘·프리팹·DB·가챠·현지화·중복 검사)");
        }

        private static void ValidateLevelScalingAndEffects(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicData thermometerAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/Thermometer.asset");
            RelicData lanternAsset = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + "/RustyLantern.asset");
            RelicTranscendenceData thermalTranscendence = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(ThermalShockTranscendencePath);
            RelicTranscendenceData corrosiveTranscendence = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(CorrosiveFlameTranscendencePath);

            if (thermometerAsset == null || lanternAsset == null || thermalTranscendence == null || corrosiveTranscendence == null)
            {
                failures.Add("[Runtime] 테스트 대상 에셋 로드 실패");
                report.AppendLine("[Runtime] FAIL");
                return;
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            List<Object> createdAssets = new List<Object>();
            try
            {
                GameObject eventObj = CreateInPreview(preview, "[반응유물 검증] EventManager");
                EventManager events = eventObj.AddComponent<EventManager>();

                GameObject poolObj = CreateInPreview(preview, "[반응유물 검증] ObjectPoolManager");
                ObjectPoolManager pool = poolObj.AddComponent<ObjectPoolManager>();

                GameObject playerObj = CreateInPreview(preview, "[반응유물 검증] Player");
                PlayerManager player = playerObj.AddComponent<PlayerManager>();
                PlayerRelicManager playerRelicManager = playerObj.AddComponent<PlayerRelicManager>();
                RelicEffectController controller = playerObj.AddComponent<RelicEffectController>();

                PlayerData playerData = ScriptableObject.CreateInstance<PlayerData>();
                createdAssets.Add(playerData);
                playerData.critChance = -1f;
                playerData.projectileSizeMultiplier = 1f;
                player.currentPlayerData = playerData;
                player.Construct(null, null, events, null);
                typeof(PlayerManager).GetField("playerRelicManager", BindingFlags.Public | BindingFlags.Instance)
                    ?.SetValue(player, playerRelicManager);
                typeof(RelicEffectController).GetField("playerManager", NonPublicInstance)?.SetValue(controller, player);
                typeof(RelicEffectController).GetField("relicManager", NonPublicInstance)?.SetValue(controller, playerRelicManager);

                StatusEffectDatabase statusDb = ScriptableObject.CreateInstance<StatusEffectDatabase>();
                createdAssets.Add(statusDb);

                EnemyData enemyData = ScriptableObject.CreateInstance<EnemyData>();
                createdAssets.Add(enemyData);
                enemyData.maxHealth = 10000f;

                GameObject targetObj = CreateInPreview(preview, "[반응유물 검증] Target");
                TrainingDummy target = targetObj.AddComponent<TrainingDummy>();
                target.Construct(events, null, player);
                target.Initialize(enemyData);
                StatusEffectManager targetStatus = targetObj.GetComponent<StatusEffectManager>()
                    ?? targetObj.AddComponent<StatusEffectManager>();
                typeof(StatusEffectManager).GetField("owner", NonPublicInstance)?.SetValue(targetStatus, target);
                typeof(EnemyBase).GetField("statusEffectManager", NonPublicInstance)?.SetValue(target, targetStatus);
                targetStatus.Construct(statusDb);
                targetStatus.ConfigureCombatContext(player);

                // 1. 온도계 레벨 1/2/5 배율 및 레벨 변경/해제 누적·잔류 없음
                RelicData thermometer = Object.Instantiate(thermometerAsset);
                createdAssets.Add(thermometer);
                ThermalShockEffect thermEffect = (ThermalShockEffect)thermometer.effectModules[0].effects[0];
                FieldInfo appliedRatioField = typeof(ThermalShockEffect).GetField("appliedDamageRatio", NonPublicInstance);

                (int lv, float expectedRatio)[] thermCases = { (1, 0.8f), (2, 0.9f), (5, 1.2f), (1, 0.8f) };
                foreach (var c in thermCases)
                {
                    ApplyThermalWithPool(thermEffect, player, c.lv, pool);
                    float actual = (float)appliedRatioField.GetValue(thermEffect);
                    Check(Mathf.Approximately(actual, c.expectedRatio),
                        $"[Thermometer] Lv{c.lv} appliedDamageRatio={actual} (기대 {c.expectedRatio})", failures);
                }
                thermEffect.RemoveEffect(player, 1);
                Check(Mathf.Approximately((float)appliedRatioField.GetValue(thermEffect), 0f),
                    "[Thermometer] RemoveEffect 후 appliedDamageRatio 미초기화", failures);

                // 2. 온도계: 발동 시 상태 소모 + 1.5초 대기 적용
                ResetExplosionPool(pool);
                targetStatus.ClearAllEffects();
                ApplyThermalWithPool(thermEffect, player, 1, pool);

                FireEffect multiFire = new FireEffect(10f, 5f);
                multiFire.ApplySetBonus(1f, 1f, 1f, 5);
                targetStatus.ApplyEffect(multiFire);
                targetStatus.ApplyEffect(new FireEffect(10f, 5f));
                targetStatus.ApplyEffect(new IceEffect(5f));

                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, target, false, false);
                Check(CountActiveExplosions(pool) == 1,
                    $"[Thermometer] 1차 발동 실패 (count={CountActiveExplosions(pool)})", failures);
                Check(!targetStatus.TryGetEffect(out FireEffect _) && !targetStatus.TryGetEffect(out IceEffect _),
                    "[Thermometer] 발동 시 화상·냉기 상태 미소모", failures);

                // 1.5초 대기 중 재타격 -> 미발동, 상태 유지
                targetStatus.ApplyEffect(new FireEffect(10f, 5f));
                targetStatus.ApplyEffect(new IceEffect(5f));
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, target, false, false);
                Check(CountActiveExplosions(pool) == 1,
                    $"[Thermometer] 1.5초 대기 중 재발동됨 (count={CountActiveExplosions(pool)})", failures);
                Check(targetStatus.TryGetEffect(out FireEffect _) && targetStatus.TryGetEffect(out IceEffect _),
                    "[Thermometer] 대기 중 상태가 소모됨", failures);

                // 만료 후 재발동
                ExpireTargetCooldown(thermEffect, target);
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, target, false, false);
                Check(CountActiveExplosions(pool) == 2,
                    $"[Thermometer] 대기 만료 후 재발동 실패 (count={CountActiveExplosions(pool)})", failures);
                thermEffect.RemoveEffect(player, 1);

                // 3. 온도계: 비활성 유물(isDisabled = true)이면 RelicEffectController에서 미발동
                ResetExplosionPool(pool);
                targetStatus.ClearAllEffects();
                thermometer.isDisabled = true;
                playerRelicManager.equippedRelics.Clear();
                playerRelicManager.equippedRelics.Add(thermometer);
                controller.ReevaluateAllConditions();
                typeof(ThermalShockEffect).GetField("effectPool", NonPublicInstance)?.SetValue(thermEffect, pool);

                targetStatus.ApplyEffect(new FireEffect(10f, 5f));
                targetStatus.ApplyEffect(new IceEffect(5f));
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, target, false, false);
                Check(CountActiveExplosions(pool) == 0,
                    $"[Thermometer:Disabled] isDisabled=true인데 발동됨 (count={CountActiveExplosions(pool)})", failures);
                Check(targetStatus.TryGetEffect(out FireEffect _) && targetStatus.TryGetEffect(out IceEffect _),
                    "[Thermometer:Disabled] isDisabled=true인데 상태가 소모됨", failures);
                playerRelicManager.equippedRelics.Clear();
                controller.ReevaluateAllConditions();

                // 4. 녹슨 등잔: 레벨 1/2/5 배율, 레벨 변경·해제 누적/잔류 없음, 화상+중독 동시 적용 및 단독 원복, 초월 동시 활성 비중복
                RelicData lantern = Object.Instantiate(lanternAsset);
                createdAssets.Add(lantern);
                CorrosiveFlameEffect lanternEffect = (CorrosiveFlameEffect)lantern.effectModules[0].effects[0];
                CorrosiveFlameEffect transcendenceCorrosive = (CorrosiveFlameEffect)corrosiveTranscendence.effectModules[0].effects[0];

                (int lv, float expectedDmg)[] lanternCases = { (1, 1.25f), (2, 1.30f), (5, 1.45f), (1, 1.25f) };
                foreach (var c in lanternCases)
                {
                    lanternEffect.ApplyEffect(player, c.lv);
                    CorrosiveFlameRuntime rt = playerObj.GetComponent<CorrosiveFlameRuntime>();
                    Check(rt != null &&
                          Mathf.Approximately(rt.TickDamageMultiplier, c.expectedDmg) &&
                          Mathf.Approximately(rt.TickIntervalMultiplier, 0.75f),
                        $"[RustyLantern] Lv{c.lv} runtime=({rt?.TickDamageMultiplier}, {rt?.TickIntervalMultiplier}) (기대 {c.expectedDmg}, 0.75)", failures);
                }

                // 화상 단독 -> 강화 없음, 중독 추가 -> 강화 적용, 중독 제거 -> 원복
                targetStatus.ClearAllEffects();
                FireEffect burn = new FireEffect(100f, 10f);
                targetStatus.ApplyEffect(burn);
                Check(Mathf.Approximately(burn.TickDamage, 100f) && Mathf.Approximately(burn.TickInterval, 1.5f),
                    $"[RustyLantern] 화상 단독 강화 오류 (dmg={burn.TickDamage}, int={burn.TickInterval})", failures);

                PoisonEffect poison = new PoisonEffect(80f, 10f);
                targetStatus.ApplyEffect(poison);
                Check(Mathf.Approximately(burn.TickDamage, 125f) && Mathf.Approximately(burn.TickInterval, 1.125f) &&
                      Mathf.Approximately(poison.TickDamage, 100f) && Mathf.Approximately(poison.TickInterval, 0.75f),
                    $"[RustyLantern] 화상+중독 동시 적용 실패 (burn={burn.TickDamage}/{burn.TickInterval}, poison={poison.TickDamage}/{poison.TickInterval})", failures);

                targetStatus.RemoveEffect<PoisonEffect>();
                Check(Mathf.Approximately(burn.TickDamage, 100f) && Mathf.Approximately(burn.TickInterval, 1.5f),
                    $"[RustyLantern] 중독 제거 후 화상 원복 실패 (dmg={burn.TickDamage}, int={burn.TickInterval})", failures);

                // 부식성 화염 초월과 동시 활성 시 곱 중복 없음 (최댓값 적용)
                transcendenceCorrosive.ApplyEffect(player, 1); // 1.25x
                lanternEffect.ApplyEffect(player, 1); // 1.25x
                CorrosiveFlameRuntime combinedCorrosive = playerObj.GetComponent<CorrosiveFlameRuntime>();
                Check(Mathf.Approximately(combinedCorrosive.TickDamageMultiplier, 1.25f) &&
                      Mathf.Approximately(combinedCorrosive.TickIntervalMultiplier, 0.75f),
                    $"[RustyLantern+Transcendence] Lv1 동시 활성 배율={combinedCorrosive.TickDamageMultiplier} (기대 1.25)", failures);

                lanternEffect.ApplyEffect(player, 5); // 1.45x vs 초월 1.25x -> 1.45x
                Check(Mathf.Approximately(combinedCorrosive.TickDamageMultiplier, 1.45f) &&
                      Mathf.Approximately(combinedCorrosive.TickIntervalMultiplier, 0.75f),
                    $"[RustyLantern+Transcendence] Lv5 동시 활성 배율={combinedCorrosive.TickDamageMultiplier} (기대 1.45)", failures);

                lanternEffect.RemoveEffect(player, 5);
                transcendenceCorrosive.RemoveEffect(player, 1);
                Check(Mathf.Approximately(combinedCorrosive.TickDamageMultiplier, 1f) &&
                      Mathf.Approximately(combinedCorrosive.TickIntervalMultiplier, 1f),
                    "[RustyLantern] 해제 후 CorrosiveFlameRuntime 원복 실패", failures);

                // 5. 온도계 + 열충격 초월 동시 활성 시 폭발 횟수 측정 (보고 전용, 수정 없음)
                ThermalShockEffect transcendenceThermal = (ThermalShockEffect)thermalTranscendence.effectModules[0].effects[0];
                int explosionsTranscendenceFirst = MeasureThermalOverlap(
                    player, events, pool, target, targetStatus, transcendenceThermal, thermEffect, true, out bool statusesRemainingTFirst);
                int explosionsThermometerFirst = MeasureThermalOverlap(
                    player, events, pool, target, targetStatus, transcendenceThermal, thermEffect, false, out bool statusesRemainingMFirst);

                report.AppendLine($"[Runtime/Scaling/Effects] {(failures.Count == before ? "PASS" : "FAIL")} (Lv1/2/5 배율, 누적/잔류 없음, 온도계 소모·1.5초 대기·비활성, 녹슨 등잔 동시/단독/초월 비중복)");
                report.AppendLine($"[Observation:Thermometer+ThermalShockTranscendence] 초월 먼저 등록 시 1타격 폭발={explosionsTranscendenceFirst}회(타격 후 상태잔존={statusesRemainingTFirst}), 온도계 먼저 등록 시 1타격 폭발={explosionsThermometerFirst}회(타격 후 상태잔존={statusesRemainingMFirst})");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (Object asset in createdAssets)
                {
                    if (asset != null) Object.DestroyImmediate(asset);
                }
            }
        }

        private static int MeasureThermalOverlap(
            PlayerManager player,
            EventManager events,
            ObjectPoolManager pool,
            EnemyBase target,
            StatusEffectManager status,
            ThermalShockEffect transcendence,
            ThermalShockEffect thermometer,
            bool transcendenceFirst,
            out bool anyStatusRemaining)
        {
            ResetExplosionPool(pool);
            status.ClearAllEffects();

            if (transcendenceFirst)
            {
                ApplyThermalWithPool(transcendence, player, 1, pool);
                ApplyThermalWithPool(thermometer, player, 1, pool);
            }
            else
            {
                ApplyThermalWithPool(thermometer, player, 1, pool);
                ApplyThermalWithPool(transcendence, player, 1, pool);
            }

            status.ApplyEffect(new FireEffect(10f, 5f));
            status.ApplyEffect(new IceEffect(5f));
            events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, target, false, false);

            int count = CountActiveExplosions(pool);
            anyStatusRemaining = status.TryGetEffect(out FireEffect _) || status.TryGetEffect(out IceEffect _);

            thermometer.RemoveEffect(player, 1);
            transcendence.RemoveEffect(player, 1);
            return count;
        }

        private static void ValidateSaveLoadRestoration(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            if (database == null)
            {
                failures.Add("[SaveLoad] RelicDatabase.asset 누락");
                report.AppendLine("[SaveLoad] FAIL");
                return;
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject mgrObj = CreateInPreview(preview, "[반응유물 검증] RelicManager");
                RelicManager relicManager = mgrObj.AddComponent<RelicManager>();
                typeof(RelicManager).GetField("relicDatabaseSO", NonPublicInstance)?.SetValue(relicManager, database);
                typeof(RelicManager).GetMethod("Awake", NonPublicInstance)?.Invoke(relicManager, null);
                typeof(RelicManager).GetMethod("OnInitializeInternal", NonPublicInstance)?.Invoke(relicManager, null);

                SaveData saveData = new SaveData();
                saveData.relicData = new RelicGridState
                {
                    placedBlocks = new List<RelicGridState.SavedRelicBlock>
                    {
                        new RelicGridState.SavedRelicBlock { relicId = "Thermometer", gridRow = -1, gridCol = -1, rotationState = 0 },
                        new RelicGridState.SavedRelicBlock { relicId = "RustyLantern", gridRow = -1, gridCol = -1, rotationState = 0 }
                    }
                };

                relicManager.LoadFromSaveData(saveData);

                SaveData roundTrip = new SaveData();
                relicManager.PopulateSaveData(roundTrip);
                List<string> restoredIds = roundTrip.relicData?.placedBlocks?.Select(b => b.relicId).ToList() ?? new List<string>();
                Check(restoredIds.Contains("Thermometer") && restoredIds.Contains("RustyLantern"),
                    $"[SaveLoad] 저장/복원 실패: restored=[{string.Join(", ", restoredIds)}]", failures);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }

            report.AppendLine($"[SaveLoad] {(failures.Count == before ? "PASS" : "FAIL")} (Thermometer/RustyLantern ID 기반 저장·로드 복원 확인)");
        }

        private static ThermalShockExplosionVFX LoadThermalExplosionPrefab()
        {
            RelicTranscendenceData data = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(ThermalShockTranscendencePath);
            ThermalShockEffect effect = data?.effectModules?
                .Where(m => m != null && m.effects != null)
                .SelectMany(m => m.effects)
                .OfType<ThermalShockEffect>()
                .FirstOrDefault();
            return effect?.explosionEffectPrefab;
        }

        private static bool ConfigureIconImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            }
            if (importer == null)
            {
                throw new InvalidOperationException("TextureImporter를 찾지 못했습니다: " + assetPath);
            }

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, 32f)) { importer.spritePixelsPerUnit = 32f; changed = true; }
            if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }

            if (changed)
            {
                importer.SaveAndReimport();
            }

            return changed;
        }

        private static void RegisterLocalizationEntry(StringTableCollection collection, RelicData relic)
        {
            if (collection == null || relic == null) return;

            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code;
                bool isKo = code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool isEn = code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!isKo && !isEn) continue;

                SetOrUpdateEntry(table, LocalizationKeys.RelicName(relic.relicName), isKo ? relic.koreanName : relic.englishName);
                SetOrUpdateEntry(table, LocalizationKeys.RelicDescription(relic.relicName), isKo ? relic.description_KR : relic.description_EN);
                EditorUtility.SetDirty(table);
            }
        }

        private static void SetOrUpdateEntry(StringTable table, string key, string value)
        {
            StringTableEntry existing = table.GetEntry(key);
            if (existing != null)
            {
                existing.Value = value;
            }
            else
            {
                table.AddEntry(key, value);
            }
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace("\\", "/");
            string name = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, name);
        }

        private static void ApplyThermalWithPool(ThermalShockEffect effect, PlayerManager player, int level, ObjectPoolManager pool)
        {
            effect.ApplyEffect(player, level);
            typeof(ThermalShockEffect).GetField("effectPool", NonPublicInstance)?.SetValue(effect, pool);
        }

        private static int CountActiveExplosions(ObjectPoolManager pool)
        {
            return pool.GetComponentsInChildren<ThermalShockExplosionVFX>(false).Length;
        }

        private static void ResetExplosionPool(ObjectPoolManager pool)
        {
            foreach (ThermalShockExplosionVFX vfx in pool.GetComponentsInChildren<ThermalShockExplosionVFX>(true))
            {
                if (vfx != null && vfx.gameObject.activeSelf)
                {
                    if (pool.TryGetPoolTag(vfx.gameObject, out string tag))
                    {
                        pool.ReturnToPool(tag, vfx.gameObject);
                    }
                    else
                    {
                        vfx.gameObject.SetActive(false);
                    }
                }
            }
        }

        private static void ExpireTargetCooldown(ThermalShockEffect effect, EnemyBase target)
        {
            Dictionary<EnemyBase, float> map = (Dictionary<EnemyBase, float>)typeof(ThermalShockEffect)
                .GetField("targetCooldownEndTimes", NonPublicInstance)
                ?.GetValue(effect);
            if (map != null && map.ContainsKey(target))
            {
                map[target] = Time.time - 0.01f;
            }
        }

        private static GameObject CreateInPreview(Scene preview, string name)
        {
            GameObject go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, preview);
            return go;
        }

        private static void Check(bool condition, string message, List<string> failures)
        {
            if (!condition)
            {
                failures.Add(message);
            }
        }
    }
}

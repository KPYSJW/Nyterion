using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class FrostSevenSetSetup
    {
        private const string OutputDir = "output/frost-seven";
        private const string FrostSetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/FrostWardenSet.asset";
        private const string IceSplinterPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/IceSplinterTranscendence.asset";
        private const string ThermalShockPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/ThermalShockTranscendence.asset";

        private const string Tier7DescriptionKr =
            "공격에 냉기를 부여하고 확률적으로 냉기를 소모해 추가 피해를 주며, 소모할 때 서리 파편을 발사합니다.";
        private const string Tier7DescriptionEn =
            "Attacks apply Ice and can consume it to deal additional damage, firing frost shards when consumed.";

        private const BindingFlags NonPublicInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        static FrostSevenSetSetup()
        {
            EditorApplication.update += ProcessRequests;
        }

        private static void ProcessRequests()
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
                    Apply();
                    ValidateAll();
                }
                catch (Exception error)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/validation.txt", "FAIL: " + error);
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
                    File.WriteAllText(OutputDir + "/validation.txt", "FAIL: " + error);
                    Debug.LogException(error);
                }
            }
        }

        [MenuItem("Tools/Nytherion/유물/만년서리 7세트 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            RelicSetBonusData frostSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(FrostSetPath);
            if (frostSet == null)
            {
                throw new InvalidOperationException("FrostWardenSet.asset을 찾지 못했습니다.");
            }

            RelicTranscendenceData iceSplinterData = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(IceSplinterPath);
            if (iceSplinterData == null)
            {
                throw new InvalidOperationException("IceSplinterTranscendence.asset을 찾지 못했습니다.");
            }

            if (frostSet.bonusModules == null || frostSet.bonusModules.Count < 2)
            {
                throw new InvalidOperationException("만년서리 3·5세트 모듈이 먼저 존재해야 합니다.");
            }

            RelicEffectModule tier5Module = frostSet.bonusModules.FirstOrDefault(module =>
                module?.condition is ChainSynergyCondition cond && cond.requiredChainLength == 5);
            if (tier5Module == null)
            {
                throw new InvalidOperationException("만년서리 5세트 모듈을 찾지 못했습니다.");
            }

            ChainSynergyCondition tier5Condition = (ChainSynergyCondition)tier5Module.condition;
            FrostSetBonusEffect tier5FrostEffect = tier5Module.effects?.OfType<FrostSetBonusEffect>().FirstOrDefault();
            if (tier5FrostEffect == null)
            {
                throw new InvalidOperationException("만년서리 5세트의 FrostSetBonusEffect를 찾지 못했습니다.");
            }

            IceSplinterEffect sourceSplinter = iceSplinterData.effectModules?
                .Where(module => module != null && module.effects != null)
                .SelectMany(module => module.effects)
                .OfType<IceSplinterEffect>()
                .FirstOrDefault();
            if (sourceSplinter == null)
            {
                throw new InvalidOperationException("IceSplinterTranscendence.asset의 IceSplinterEffect를 찾지 못했습니다.");
            }

            // 기존 3·5단계 모듈과 rid는 그대로 두고, 7단계 모듈만 새 인스턴스로 구성합니다.
            RelicEffectModule tier7Module = new RelicEffectModule
            {
                description_KR = Tier7DescriptionKr,
                description_EN = Tier7DescriptionEn,
                condition = new ChainSynergyCondition
                {
                    targetSeriesId = frostSet.synergySeriesId,
                    measure = tier5Condition.measure,
                    requiredChainLength = 7
                },
                effects = new List<RelicEffectBase>
                {
                    new FrostSetBonusEffect
                    {
                        chillDuration = tier5FrostEffect.chillDuration,
                        shatterChance = tier5FrostEffect.shatterChance,
                        enableShatter = tier5FrostEffect.enableShatter,
                        shatterDamageRatio = tier5FrostEffect.shatterDamageRatio,
                        shatterRadius = tier5FrostEffect.shatterRadius,
                        maxShatterTargets = tier5FrostEffect.maxShatterTargets,
                        shatterEffectPrefab = tier5FrostEffect.shatterEffectPrefab,
                        shardTexture = tier5FrostEffect.shardTexture,
                        shardHitEffect = tier5FrostEffect.shardHitEffect
                    },
                    new IceSplinterEffect
                    {
                        projectileTexture = sourceSplinter.projectileTexture,
                        shardDamageRatio = 0.35f,
                        maxShardTargets = 2,
                        searchRadius = 7f
                    }
                }
            };

            int existingTier7Index = frostSet.bonusModules.FindIndex(module =>
                module?.condition is ChainSynergyCondition cond && cond.requiredChainLength == 7);
            if (existingTier7Index >= 0)
            {
                frostSet.bonusModules[existingTier7Index] = tier7Module;
            }
            else
            {
                frostSet.bonusModules.Add(tier7Module);
            }

            EditorUtility.SetDirty(frostSet);
            AssetDatabase.SaveAssetIfDirty(frostSet);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[FrostSevenSetSetup] 만년서리 7세트 모듈을 적용했습니다.", frostSet);
        }

        [MenuItem("Tools/Nytherion/유물/만년서리 7세트 및 열충격 검증")]
        public static void ValidateAll()
        {
            Directory.CreateDirectory(OutputDir);
            List<string> failures = new List<string>();
            StringBuilder report = new StringBuilder();

            ValidateAssetSetup(failures, report);
            ValidateTierActivationAndIceSplinter(failures, report);
            ValidateThermalShockConsumeStatuses(failures, report);

            string summary = failures.Count == 0
                ? "PASS: 만년서리 7세트 및 열충격 상태 소모 전체 검증 통과"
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
            Debug.Log("[FrostSevenSetSetup] " + summary);
        }

        private static void ValidateAssetSetup(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;

            RelicSetBonusData frostSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(FrostSetPath);
            RelicTranscendenceData iceSplinterData = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(IceSplinterPath);
            RelicTranscendenceData thermalShockData = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(ThermalShockPath);

            Check(frostSet != null, "[Asset] FrostWardenSet.asset 로드 실패", failures);
            Check(iceSplinterData != null, "[Asset] IceSplinterTranscendence.asset 로드 실패", failures);
            Check(thermalShockData != null, "[Asset] ThermalShockTranscendence.asset 로드 실패", failures);
            if (frostSet == null || iceSplinterData == null || thermalShockData == null)
            {
                report.AppendLine("[AssetSetup] FAIL");
                return;
            }

            Check(frostSet.bonusModules != null && frostSet.bonusModules.Count == 3,
                $"[Asset] bonusModules 수 오류: {frostSet.bonusModules?.Count ?? 0} (기대 3)", failures);

            if (frostSet.bonusModules != null && frostSet.bonusModules.Count == 3)
            {
                RelicEffectModule tier3 = frostSet.bonusModules[0];
                RelicEffectModule tier5 = frostSet.bonusModules[1];
                RelicEffectModule tier7 = frostSet.bonusModules[2];

                ChainSynergyCondition cond3 = tier3?.condition as ChainSynergyCondition;
                ChainSynergyCondition cond5 = tier5?.condition as ChainSynergyCondition;
                ChainSynergyCondition cond7 = tier7?.condition as ChainSynergyCondition;

                Check(cond3 != null && cond3.requiredChainLength == 3, "[Asset] 3세트 조건 누락/변경", failures);
                Check(cond5 != null && cond5.requiredChainLength == 5, "[Asset] 5세트 조건 누락/변경", failures);
                Check(cond7 != null &&
                      cond7.targetSeriesId == "FrostWardenSeries" &&
                      cond5 != null && cond7.measure == cond5.measure &&
                      cond7.requiredChainLength == 7,
                    "[Asset] 7세트 ChainSynergyCondition 불일치", failures);

                Check(tier7.description_KR == Tier7DescriptionKr, "[Asset] 7세트 KR 설명 불일치", failures);
                Check(tier7.description_EN == Tier7DescriptionEn, "[Asset] 7세트 EN 설명 불일치", failures);
                Check(tier7.effects != null && tier7.effects.Count == 2,
                    $"[Asset] 7세트 효과 개수 오류: {tier7.effects?.Count ?? 0} (기대 2)", failures);

                FrostSetBonusEffect frost5 = tier5?.effects?.OfType<FrostSetBonusEffect>().FirstOrDefault();
                FrostSetBonusEffect frost7 = tier7?.effects?.OfType<FrostSetBonusEffect>().FirstOrDefault();
                IceSplinterEffect splinterTranscendence = iceSplinterData.effectModules?
                    .SelectMany(m => m.effects).OfType<IceSplinterEffect>().FirstOrDefault();
                IceSplinterEffect splinter7 = tier7?.effects?.OfType<IceSplinterEffect>().FirstOrDefault();

                Check(frost5 != null && frost7 != null && !ReferenceEquals(frost5, frost7),
                    "[Asset] 7세트 FrostSetBonusEffect 인스턴스 분리 실패", failures);
                if (frost5 != null && frost7 != null)
                {
                    bool frostMatch =
                        Mathf.Approximately(frost7.chillDuration, frost5.chillDuration) &&
                        Mathf.Approximately(frost7.shatterChance, frost5.shatterChance) &&
                        frost7.enableShatter == frost5.enableShatter &&
                        Mathf.Approximately(frost7.shatterDamageRatio, frost5.shatterDamageRatio) &&
                        Mathf.Approximately(frost7.shatterRadius, frost5.shatterRadius) &&
                        frost7.maxShatterTargets == frost5.maxShatterTargets &&
                        frost7.shatterEffectPrefab == frost5.shatterEffectPrefab &&
                        frost7.shardTexture == frost5.shardTexture &&
                        frost7.shardHitEffect == frost5.shardHitEffect;
                    Check(frostMatch, "[Asset] 7세트 FrostSetBonusEffect 값/참조가 5세트와 불일치", failures);
                }

                Check(splinterTranscendence != null && splinter7 != null && !ReferenceEquals(splinterTranscendence, splinter7),
                    "[Asset] 7세트 IceSplinterEffect 인스턴스 분리 실패", failures);
                if (splinterTranscendence != null && splinter7 != null)
                {
                    bool splinterMatch =
                        splinter7.projectileTexture == splinterTranscendence.projectileTexture &&
                        Mathf.Approximately(splinter7.shardDamageRatio, 0.35f) &&
                        splinter7.maxShardTargets == 2 &&
                        Mathf.Approximately(splinter7.searchRadius, 7f) &&
                        Mathf.Approximately(splinter7.shardDamageRatio, splinterTranscendence.shardDamageRatio) &&
                        splinter7.maxShardTargets == splinterTranscendence.maxShardTargets &&
                        Mathf.Approximately(splinter7.searchRadius, splinterTranscendence.searchRadius);
                    Check(splinterMatch, "[Asset] 7세트 IceSplinterEffect 값/텍스처 불일치", failures);
                }
            }

            // 기존 3·5세트 SerializeReference rid 유지 확인
            string assetYaml = File.ReadAllText(FrostSetPath);
            Check(assetYaml.Contains("rid: 3001") && assetYaml.Contains("rid: 3002") &&
                  assetYaml.Contains("rid: 5001") && assetYaml.Contains("rid: 5002"),
                "[Asset] 기존 3·5세트 rid(3001, 3002, 5001, 5002) 보존 실패", failures);

            // 기존 열충격 초월 에셋은 consumeStatuses == false, perTargetCooldown == 0 유지
            ThermalShockEffect thermalAssetEffect = thermalShockData.effectModules?
                .SelectMany(m => m.effects).OfType<ThermalShockEffect>().FirstOrDefault();
            Check(thermalAssetEffect != null && !thermalAssetEffect.consumeStatuses &&
                  Mathf.Approximately(thermalAssetEffect.perTargetCooldown, 0f),
                "[Asset] ThermalShockTranscendence.asset의 기본값(consumeStatuses=false, perTargetCooldown=0) 불일치", failures);

            report.AppendLine($"[AssetSetup] {(failures.Count == before ? "PASS" : "FAIL")} (3·5세트 rid 보존, 7세트 모듈/효과/설명 및 열충격 기본값 확인)");
        }

        private static void ValidateTierActivationAndIceSplinter(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            RelicSetBonusData frostSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(FrostSetPath);
            RelicTranscendenceData iceSplinterData = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(IceSplinterPath);
            if (frostSet == null || iceSplinterData == null)
            {
                report.AppendLine("[TierAndIceSplinter] FAIL (에셋 누락)");
                return;
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            List<Object> createdAssets = new List<Object>();
            try
            {
                GameObject eventObj = CreateInPreview(preview, "[만년서리 검증] EventManager");
                EventManager events = eventObj.AddComponent<EventManager>();

                GameObject playerObj = CreateInPreview(preview, "[만년서리 검증] Player");
                PlayerManager player = playerObj.AddComponent<PlayerManager>();
                PlayerRelicManager playerRelicManager = playerObj.AddComponent<PlayerRelicManager>();
                RelicEffectController controller = playerObj.AddComponent<RelicEffectController>();

                PlayerData playerData = ScriptableObject.CreateInstance<PlayerData>();
                createdAssets.Add(playerData);
                playerData.critChance = -1f;
                player.currentPlayerData = playerData;
                player.Construct(null, null, events, null);
                typeof(PlayerManager).GetField("playerRelicManager", BindingFlags.Public | BindingFlags.Instance)
                    ?.SetValue(player, playerRelicManager);
                typeof(RelicEffectController).GetField("playerManager", NonPublicInstance)?.SetValue(controller, player);
                typeof(RelicEffectController).GetField("relicManager", NonPublicInstance)?.SetValue(controller, playerRelicManager);

                // 1. 유물 수 2/3/4/5/6/7/8일 때 활성 단계가 없음/3/3/5/5/7/7인지 확인
                (int count, int expectedTier)[] cases =
                {
                    (2, 0), (3, 3), (4, 3), (5, 5), (6, 5), (7, 7), (8, 7)
                };

                FieldInfo activeLevelsField = typeof(RelicEffectController).GetField("activeModuleLevels", NonPublicInstance);

                // 5단계와 7단계의 FrostSetBonusRuntime 값 비교용
                FrostRuntimeSnapshot tier5Snapshot = default;
                FrostRuntimeSnapshot tier7Snapshot = default;

                foreach (var testCase in cases)
                {
                    controller.SetDebugSetBonus(frostSet, testCase.count);
                    Dictionary<RelicEffectModule, int> activeLevels =
                        (Dictionary<RelicEffectModule, int>)activeLevelsField.GetValue(controller);

                    List<int> activeFrostTiers = activeLevels.Keys
                        .Where(m => frostSet.bonusModules.Contains(m) && m.condition is ChainSynergyCondition)
                        .Select(m => ((ChainSynergyCondition)m.condition).requiredChainLength)
                        .ToList();

                    int actualTier = activeFrostTiers.Count == 1 ? activeFrostTiers[0] : (activeFrostTiers.Count == 0 ? 0 : -1);
                    Check(actualTier == testCase.expectedTier,
                        $"[Tier] 유물 {testCase.count}개 활성 단계={actualTier} (기대 {testCase.expectedTier})", failures);

                    if (testCase.count == 5)
                    {
                        FrostSetBonusRuntime frostRuntime = playerObj.GetComponent<FrostSetBonusRuntime>();
                        Check(frostRuntime != null && frostRuntime.AppliesChill, "[Tier5] FrostSetBonusRuntime 미활성", failures);
                        if (frostRuntime != null) tier5Snapshot = CaptureFrostRuntime(frostRuntime);
                    }
                    else if (testCase.count == 7)
                    {
                        FrostSetBonusRuntime frostRuntime = playerObj.GetComponent<FrostSetBonusRuntime>();
                        IceSplinterRuntime splinterRuntime = playerObj.GetComponent<IceSplinterRuntime>();
                        Check(frostRuntime != null && frostRuntime.AppliesChill, "[Tier7] FrostSetBonusRuntime 미활성", failures);
                        if (frostRuntime != null) tier7Snapshot = CaptureFrostRuntime(frostRuntime);
                        Check(splinterRuntime != null && splinterRuntime.IsActive,
                            "[Tier7] IceSplinterRuntime.IsActive가 true여야 함", failures);
                        Check(splinterRuntime != null && Mathf.Approximately(splinterRuntime.ShardDamageRatio, 0.35f),
                            $"[Tier7] ShardDamageRatio={splinterRuntime?.ShardDamageRatio} (기대 0.35)", failures);
                    }
                }

                Check(tier5Snapshot.Equals(tier7Snapshot),
                    $"[Tier5vs7] 냉기 부여·소모 값 불일치: tier5=({tier5Snapshot}), tier7=({tier7Snapshot})", failures);

                // 2. 7개 -> 6개로 내려가면 IceSplinterRuntime.IsActive == false
                controller.SetDebugSetBonus(frostSet, 6);
                IceSplinterRuntime splinterAfterDrop = playerObj.GetComponent<IceSplinterRuntime>();
                Check(splinterAfterDrop != null && !splinterAfterDrop.IsActive,
                    "[Tier7->6] 6개로 내려가면 IceSplinterRuntime.IsActive가 false여야 함", failures);

                // 3. 7단계 + 서리 파편 초월 동시 활성 시 파편 피해·발수 중복 없음 확인
                controller.SetDebugSetBonus(frostSet, 7);
                controller.SetDebugTranscendence(iceSplinterData, true);
                IceSplinterRuntime combinedSplinter = playerObj.GetComponent<IceSplinterRuntime>();
                Check(combinedSplinter != null && combinedSplinter.IsActive &&
                      Mathf.Approximately(combinedSplinter.ShardDamageRatio, 0.35f),
                    $"[Overlap] 7세트+초월 동시 활성 시 ShardDamageRatio={combinedSplinter?.ShardDamageRatio} (기대 0.35)", failures);

                // 실제 냉기 소모 발동 시 투사체 발수(3발) 및 피해(hitDamage * 0.35) 중복 없음 확인
                GameObject targetObj = CreateInPreview(preview, "[만년서리 검증] Target");
                TrainingDummy target = targetObj.AddComponent<TrainingDummy>();
                EnemyData enemyData = ScriptableObject.CreateInstance<EnemyData>();
                createdAssets.Add(enemyData);
                enemyData.maxHealth = 10000f;
                target.Construct(events, null, player);
                target.Initialize(enemyData);

                StatusEffectDatabase statusDb = ScriptableObject.CreateInstance<StatusEffectDatabase>();
                createdAssets.Add(statusDb);
                StatusEffectManager targetStatus = AttachStatusEffectManager(target, statusDb, player);

                // shatterChance가 0.5이므로 냉기 소모가 발동할 때까지 최대 20회 시도(실제 발동 1회 검증)
                bool shatterTriggered = false;
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    targetStatus.ClearAllEffects();
                    targetStatus.ApplyEffect(new IceEffect(5f));
                    events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, target, false, false, null, true, false);
                    if (!targetStatus.TryGetEffect(out IceEffect _))
                    {
                        shatterTriggered = true;
                        break;
                    }
                }

                Check(shatterTriggered, "[Overlap] 냉기 소모 발동 확인 실패", failures);
                if (shatterTriggered && combinedSplinter != null)
                {
                    List<IceSplinterProjectile> projectiles = (List<IceSplinterProjectile>)typeof(IceSplinterRuntime)
                        .GetField("projectiles", NonPublicInstance)
                        .GetValue(combinedSplinter);
                    int activeCount = projectiles.Count(p => p != null && p.gameObject.activeSelf);
                    Check(activeCount == 3,
                        $"[Overlap] 7세트+초월 동시 활성 시 서리 파편 발수={activeCount} (기대 3)", failures);

                    FieldInfo projDamageField = typeof(IceSplinterProjectile).GetField("damage", NonPublicInstance);
                    foreach (IceSplinterProjectile proj in projectiles.Where(p => p != null && p.gameObject.activeSelf))
                    {
                        float projDamage = (float)projDamageField.GetValue(proj);
                        Check(Mathf.Approximately(projDamage, 35f),
                            $"[Overlap] 파편 피해={projDamage} (기대 35 = 100 * 0.35)", failures);
                    }
                }

                controller.ResetDebugEffects();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (Object asset in createdAssets)
                {
                    if (asset != null) Object.DestroyImmediate(asset);
                }
            }

            report.AppendLine($"[TierAndIceSplinter] {(failures.Count == before ? "PASS" : "FAIL")} (2~8개 단계 전환, 5/7단계 값 일치, 7->6 비활성화, 7단계+초월 비중복 확인)");
        }

        private static void ValidateThermalShockConsumeStatuses(List<string> failures, StringBuilder report)
        {
            int before = failures.Count;
            GameObject explosionPrefabObj = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Gameplay/Combat/VFX/ThermalShockExplosionVFX.prefab");
            ThermalShockExplosionVFX explosionPrefab = explosionPrefabObj != null
                ? explosionPrefabObj.GetComponent<ThermalShockExplosionVFX>()
                : null;
            Check(explosionPrefab != null, "[ThermalShock] ThermalShockExplosionVFX 프리팹 로드 실패", failures);
            if (explosionPrefab == null)
            {
                report.AppendLine("[ThermalShock] FAIL (폭발 프리팹 누락)");
                return;
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            List<Object> createdAssets = new List<Object>();
            try
            {
                GameObject eventObj = CreateInPreview(preview, "[열충격 검증] EventManager");
                EventManager events = eventObj.AddComponent<EventManager>();

                GameObject poolObj = CreateInPreview(preview, "[열충격 검증] ObjectPoolManager");
                ObjectPoolManager pool = poolObj.AddComponent<ObjectPoolManager>();

                GameObject playerObj = CreateInPreview(preview, "[열충격 검증] Player");
                PlayerManager player = playerObj.AddComponent<PlayerManager>();
                PlayerData playerData = ScriptableObject.CreateInstance<PlayerData>();
                createdAssets.Add(playerData);
                playerData.critChance = -1f;
                playerData.projectileSizeMultiplier = 1f;
                player.currentPlayerData = playerData;
                player.Construct(null, null, events, null);

                StatusEffectDatabase statusDb = ScriptableObject.CreateInstance<StatusEffectDatabase>();
                createdAssets.Add(statusDb);

                EnemyData enemyData = ScriptableObject.CreateInstance<EnemyData>();
                createdAssets.Add(enemyData);
                enemyData.maxHealth = 10000f;

                TrainingDummy enemyA = CreateDummyEnemy(preview, "[열충격 검증] EnemyA", events, player, enemyData, statusDb, out StatusEffectManager statusA);
                TrainingDummy enemyB = CreateDummyEnemy(preview, "[열충격 검증] EnemyB", events, player, enemyData, statusDb, out StatusEffectManager statusB);

                // Case 1: consumeStatuses = false, perTargetCooldown = 0 (기존과 동일하게 매번 발동, 상태 유지)
                ResetExplosionPool(pool);
                ThermalShockEffect keepEffect = new ThermalShockEffect
                {
                    damageRatio = 0.8f,
                    explosionRadius = 0.75f,
                    maxTargets = 4,
                    explosionEffectPrefab = explosionPrefab,
                    consumeStatuses = false,
                    perTargetCooldown = 0f
                };
                ApplyThermalShock(keepEffect, player, pool);

                FireEffect stackedFire = new FireEffect(10f, 5f);
                stackedFire.ApplySetBonus(1f, 1f, 1f, 5);
                statusA.ApplyEffect(stackedFire);
                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new IceEffect(5f));

                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 1,
                    $"[ThermalShock:cd0,false] 1차 발동 실패 (count={CountActiveExplosions(pool)})", failures);
                Check(statusA.TryGetEffect(out FireEffect keptFire) && keptFire.StackCount == 2,
                    "[ThermalShock:cd0,false] 화상 상태가 유지되지 않음", failures);
                Check(statusA.TryGetEffect(out IceEffect _),
                    "[ThermalShock:cd0,false] 냉기 상태가 유지되지 않음", failures);

                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 2,
                    $"[ThermalShock:cd0,false] 대기시간 0에서 2차 발동 실패 (count={CountActiveExplosions(pool)})", failures);
                keepEffect.RemoveEffect(player, 1);

                // Case 2: consumeStatuses = true, perTargetCooldown = 0 (1회 발동 후 화상 전체 중첩 + 냉기 제거, 재집합 시 재발동)
                ResetExplosionPool(pool);
                statusA.ClearAllEffects();

                ThermalShockEffect consumeEffect = new ThermalShockEffect
                {
                    damageRatio = 0.8f,
                    explosionRadius = 0.75f,
                    maxTargets = 4,
                    explosionEffectPrefab = explosionPrefab,
                    consumeStatuses = true,
                    perTargetCooldown = 0f
                };
                ApplyThermalShock(consumeEffect, player, pool);

                FireEffect multiFire = new FireEffect(10f, 5f);
                multiFire.ApplySetBonus(1f, 1f, 1f, 5);
                statusA.ApplyEffect(multiFire);
                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new IceEffect(5f));
                Check(statusA.TryGetEffect(out FireEffect beforeFire) && beforeFire.StackCount == 3,
                    "[ThermalShock:true] 사전 화상 3중첩 세팅 실패", failures);

                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 1,
                    $"[ThermalShock:true] 1차 발동 실패 (count={CountActiveExplosions(pool)})", failures);
                Check(!statusA.TryGetEffect(out FireEffect _),
                    "[ThermalShock:true] 발동 후 화상(전체 중첩) 미제거", failures);
                Check(!statusA.TryGetEffect(out IceEffect _),
                    "[ThermalShock:true] 발동 후 냉기 미제거", failures);

                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 1,
                    $"[ThermalShock:true] 상태 없음에서 재발동됨 (count={CountActiveExplosions(pool)})", failures);

                statusA.ApplyEffect(new FireEffect(10f, 5f));
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 1,
                    $"[ThermalShock:true] 화상 단독에서 재발동됨 (count={CountActiveExplosions(pool)})", failures);

                statusA.ApplyEffect(new IceEffect(5f));
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 2,
                    $"[ThermalShock:true] 두 상태 재집합 시 재발동 실패 (count={CountActiveExplosions(pool)})", failures);
                Check(!statusA.TryGetEffect(out FireEffect _) && !statusA.TryGetEffect(out IceEffect _),
                    "[ThermalShock:true] 재발동 후 두 상태 미제거", failures);
                consumeEffect.RemoveEffect(player, 1);

                // Case 3: perTargetCooldown > 0 + 조합 A (화염+냉기 이중 속성 공격)
                ResetExplosionPool(pool);
                statusA.ClearAllEffects();
                EquipmentTrait[] dualTraits = { EquipmentTrait.Fire, EquipmentTrait.Ice };

                ThermalShockEffect cooldownEffect = new ThermalShockEffect
                {
                    damageRatio = 0.8f,
                    explosionRadius = 0.75f,
                    maxTargets = 4,
                    explosionEffectPrefab = explosionPrefab,
                    consumeStatuses = true,
                    perTargetCooldown = 1.5f
                };
                ApplyThermalShock(cooldownEffect, player, pool);

                // 1차 이중 속성 타격: 발동(소모) 후 무기 속성 부여로 화상·냉기 재부여 시뮬레이션
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false, dualTraits);
                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new IceEffect(5f));
                Check(CountActiveExplosions(pool) == 1,
                    $"[Cooldown:DualTrait] 1차 발동 실패 (count={CountActiveExplosions(pool)})", failures);

                // 대기 중 2차 이중 속성 타격: 재발동 없음 + 상태 유지
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false, dualTraits);
                Check(CountActiveExplosions(pool) == 1,
                    $"[Cooldown:DualTrait] 대기 중 재발동됨 (count={CountActiveExplosions(pool)})", failures);
                Check(statusA.TryGetEffect(out FireEffect _) && statusA.TryGetEffect(out IceEffect _),
                    "[Cooldown:DualTrait] 대기 중 상태가 소모됨", failures);

                // 시간 경과 시뮬레이션 후 3차 타격: 재발동 + 상태 소모
                ExpireTargetCooldown(cooldownEffect, enemyA);
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false, dualTraits);
                Check(CountActiveExplosions(pool) == 2,
                    $"[Cooldown:DualTrait] 만료 후 재발동 실패 (count={CountActiveExplosions(pool)})", failures);
                Check(!statusA.TryGetEffect(out FireEffect _) && !statusA.TryGetEffect(out IceEffect _),
                    "[Cooldown:DualTrait] 만료 후 재발동 시 상태 미소모", failures);
                cooldownEffect.RemoveEffect(player, 1);

                // Case 4: perTargetCooldown > 0 + 조합 B (화염 속성 공격 + 만년서리 세트), 두 리스너 등록 순서 모두 검증
                EquipmentTrait[] fireTrait = { EquipmentTrait.Fire };
                for (int order = 0; order < 2; order++)
                {
                    bool frostFirst = order == 0;
                    string tag = frostFirst ? "FrostFirst" : "ThermalFirst";
                    ResetExplosionPool(pool);
                    statusA.ClearAllEffects();

                    FrostSetBonusEffect frostEffect = new FrostSetBonusEffect
                    {
                        chillDuration = 5f,
                        shatterChance = 0f,
                        enableShatter = false
                    };
                    ThermalShockEffect thermal = new ThermalShockEffect
                    {
                        damageRatio = 0.8f,
                        explosionRadius = 0.75f,
                        maxTargets = 4,
                        explosionEffectPrefab = explosionPrefab,
                        consumeStatuses = true,
                        perTargetCooldown = 1.5f
                    };

                    if (frostFirst)
                    {
                        frostEffect.ApplyEffect(player, 1);
                        ApplyThermalShock(thermal, player, pool);
                    }
                    else
                    {
                        ApplyThermalShock(thermal, player, pool);
                        frostEffect.ApplyEffect(player, 1);
                    }

                    // 1차 화염 타격 (사전 냉기 보유 상태에서 발동 -> 직후 화염 무기 속성으로 FireEffect 재부여)
                    statusA.ApplyEffect(new IceEffect(5f));
                    events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false, fireTrait);
                    statusA.ApplyEffect(new FireEffect(10f, 5f));
                    Check(CountActiveExplosions(pool) == 1,
                        $"[Cooldown:Fire+Frost:{tag}] 1차 발동 실패 (count={CountActiveExplosions(pool)})", failures);

                    // 대기 중 2차 화염 타격: FrostSetBonusRuntime이 냉기를 걸더라도 열충격은 재발동 없음 + 두 상태 유지
                    events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false, fireTrait);
                    statusA.ApplyEffect(new FireEffect(10f, 5f));
                    Check(CountActiveExplosions(pool) == 1,
                        $"[Cooldown:Fire+Frost:{tag}] 대기 중 재발동됨 (count={CountActiveExplosions(pool)})", failures);
                    Check(statusA.TryGetEffect(out FireEffect _) && statusA.TryGetEffect(out IceEffect _),
                        $"[Cooldown:Fire+Frost:{tag}] 대기 중 상태가 유지되지 않음", failures);

                    // 시간 경과 후 3차 화염 타격: 재발동
                    ExpireTargetCooldown(thermal, enemyA);
                    events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false, fireTrait);
                    Check(CountActiveExplosions(pool) == 2,
                        $"[Cooldown:Fire+Frost:{tag}] 만료 후 재발동 실패 (count={CountActiveExplosions(pool)})", failures);

                    thermal.RemoveEffect(player, 1);
                    frostEffect.RemoveEffect(player, 1);
                }

                // Case 5: 서로 다른 두 적 독립 발동 + RemoveEffect 후 재적용 시 기록 초기화 + 풀 재사용(OnEnemySpawned) 초기화
                ResetExplosionPool(pool);
                statusA.ClearAllEffects();
                statusB.ClearAllEffects();

                ThermalShockEffect multiTargetEffect = new ThermalShockEffect
                {
                    damageRatio = 0.8f,
                    explosionRadius = 0.75f,
                    maxTargets = 4,
                    explosionEffectPrefab = explosionPrefab,
                    consumeStatuses = true,
                    perTargetCooldown = 5f
                };
                ApplyThermalShock(multiTargetEffect, player, pool);

                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new IceEffect(5f));
                statusB.ApplyEffect(new FireEffect(10f, 5f));
                statusB.ApplyEffect(new IceEffect(5f));

                // 적 A 발동 -> 적 A는 대기 중, 적 B는 독립 발동
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 1, "[Cooldown:MultiTarget] 적 A 1차 발동 실패", failures);

                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new IceEffect(5f));
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 1, "[Cooldown:MultiTarget] 적 A 대기 중 재발동됨", failures);

                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyB, false, false);
                Check(CountActiveExplosions(pool) == 2, "[Cooldown:MultiTarget] 적 B 독립 발동 실패", failures);

                // RemoveEffect 후 재적용 시 기록 초기화
                multiTargetEffect.RemoveEffect(player, 1);
                ApplyThermalShock(multiTargetEffect, player, pool);
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 3, "[Cooldown:Reapply] RemoveEffect 후 재적용 시 기록 미초기화", failures);

                // 풀 재사용(OnEnemySpawned) 시 이전 대기시간 미상속
                events.TriggerEnemySpawned(enemyA);
                statusA.ApplyEffect(new FireEffect(10f, 5f));
                statusA.ApplyEffect(new IceEffect(5f));
                events.TriggerEnemyDamagedByPlayerWithCrit(100f, false, enemyA, false, false);
                Check(CountActiveExplosions(pool) == 4, "[Cooldown:PoolReuse] 풀 재사용(OnEnemySpawned) 후 대기시간 미초기화", failures);

                multiTargetEffect.RemoveEffect(player, 1);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                foreach (Object asset in createdAssets)
                {
                    if (asset != null) Object.DestroyImmediate(asset);
                }
            }

            report.AppendLine($"[ThermalShock] {(failures.Count == before ? "PASS" : "FAIL")} (consumeStatuses false/true, perTargetCooldown 0/이중속성/화염+만년서리 양순서/2적 독립/재적용/풀재사용 확인)");
            report.AppendLine("[Unverified] ThermalShockEffect.DamageNearby의 Physics2D.OverlapCircleAll 주변 피해 탐색은 PreviewScene 물리 씬 분리로 미검증(발동 횟수·소모·대기시간은 ThermalShockExplosionVFX 풀 스폰 및 StatusEffectManager로 검증)");
        }

        private static TrainingDummy CreateDummyEnemy(
            Scene preview,
            string name,
            EventManager events,
            PlayerManager player,
            EnemyData enemyData,
            StatusEffectDatabase statusDb,
            out StatusEffectManager status)
        {
            GameObject obj = CreateInPreview(preview, name);
            TrainingDummy enemy = obj.AddComponent<TrainingDummy>();
            enemy.Construct(events, null, player);
            enemy.Initialize(enemyData);
            status = AttachStatusEffectManager(enemy, statusDb, player);
            return enemy;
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

        private static void ApplyThermalShock(ThermalShockEffect effect, PlayerManager player, ObjectPoolManager pool)
        {
            effect.ApplyEffect(player, 1);
            typeof(ThermalShockEffect).GetField("effectPool", NonPublicInstance)?.SetValue(effect, pool);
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

        private readonly struct FrostRuntimeSnapshot : IEquatable<FrostRuntimeSnapshot>
        {
            public readonly bool AppliesChill;
            public readonly float ChillDuration;
            public readonly float ShatterChance;
            public readonly bool EnableShatter;
            public readonly float ShatterDamageRatio;
            public readonly float ShatterRadius;
            public readonly int MaxShatterTargets;

            public FrostRuntimeSnapshot(
                bool appliesChill,
                float chillDuration,
                float shatterChance,
                bool enableShatter,
                float shatterDamageRatio,
                float shatterRadius,
                int maxShatterTargets)
            {
                AppliesChill = appliesChill;
                ChillDuration = chillDuration;
                ShatterChance = shatterChance;
                EnableShatter = enableShatter;
                ShatterDamageRatio = shatterDamageRatio;
                ShatterRadius = shatterRadius;
                MaxShatterTargets = maxShatterTargets;
            }

            public bool Equals(FrostRuntimeSnapshot other)
            {
                return AppliesChill == other.AppliesChill &&
                       Mathf.Approximately(ChillDuration, other.ChillDuration) &&
                       Mathf.Approximately(ShatterChance, other.ShatterChance) &&
                       EnableShatter == other.EnableShatter &&
                       Mathf.Approximately(ShatterDamageRatio, other.ShatterDamageRatio) &&
                       Mathf.Approximately(ShatterRadius, other.ShatterRadius) &&
                       MaxShatterTargets == other.MaxShatterTargets;
            }

            public override string ToString()
            {
                return $"AppliesChill={AppliesChill}, ChillDuration={ChillDuration}, ShatterChance={ShatterChance}, " +
                       $"EnableShatter={EnableShatter}, ShatterDamageRatio={ShatterDamageRatio}, " +
                       $"ShatterRadius={ShatterRadius}, MaxShatterTargets={MaxShatterTargets}";
            }
        }

        private static FrostRuntimeSnapshot CaptureFrostRuntime(FrostSetBonusRuntime runtime)
        {
            Type type = typeof(FrostSetBonusRuntime);
            return new FrostRuntimeSnapshot(
                runtime.AppliesChill,
                (float)type.GetProperty("ChillDuration", NonPublicInstance).GetValue(runtime),
                (float)type.GetProperty("ShatterChance", NonPublicInstance).GetValue(runtime),
                (bool)type.GetProperty("EnableShatter", NonPublicInstance).GetValue(runtime),
                (float)type.GetProperty("ShatterDamageRatio", NonPublicInstance).GetValue(runtime),
                (float)type.GetProperty("ShatterRadius", NonPublicInstance).GetValue(runtime),
                (int)type.GetProperty("MaxShatterTargets", NonPublicInstance).GetValue(runtime));
        }

        private static StatusEffectManager AttachStatusEffectManager(
            EnemyBase enemy,
            StatusEffectDatabase statusDb,
            PlayerManager player)
        {
            StatusEffectManager status = enemy.GetComponent<StatusEffectManager>()
                ?? enemy.gameObject.AddComponent<StatusEffectManager>();
            typeof(StatusEffectManager).GetField("owner", NonPublicInstance)?.SetValue(status, enemy);
            typeof(EnemyBase).GetField("statusEffectManager", NonPublicInstance)?.SetValue(enemy, status);
            status.Construct(statusDb);
            status.ConfigureCombatContext(player);
            return status;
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

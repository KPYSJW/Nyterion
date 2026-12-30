using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Skills;
using UnityEngine;
using VContainer.Unity;

namespace Nytherion.Core.Systems
{
    /// <summary>
    /// GameScene 수명 동안 전투·던전·유물 이벤트를 구독해 업적 조건을 판정한다.
    /// 씬 재진입 시 중복 집계가 없도록 Initialize/Dispose에서 모든 구독을 관리한다.
    /// </summary>
    public sealed class AchievementTracker : IInitializable, IDisposable
    {
        private const float LowHealthThresholdRatio = 0.1f;
        private const float LowHealthEpsilon = 0.0001f;

        private readonly IProgressionManager progressionManager;
        private readonly EventManager eventManager;
        private readonly RelicManager relicManager;
        private readonly EquipmentDataManager equipmentDataManager;
        private readonly StageManager stageManager;
        private readonly PlayerHealth playerHealth;
        private readonly PlayerSkillManager playerSkillManager;

        private readonly List<MilestoneData> bossMilestones = new List<MilestoneData>();
        private readonly HashSet<EnemyData> bossEnemySet = new HashSet<EnemyData>();
        private readonly HashSet<string> seriesIdBuffer = new HashSet<string>(StringComparer.Ordinal);

        private EnemyData knightEnemyData;
        private EnemyData gameMasterEnemyData;

        private EnemyBase activeBossEnemy;
        private bool bossHitTaken;
        private bool trackingKnightNoRelic;
        private bool knightNoRelicValid;
        private bool isInitialized;

        public AchievementTracker(
            IProgressionManager progressionManager,
            EventManager eventManager,
            RelicManager relicManager,
            EquipmentDataManager equipmentDataManager,
            StageManager stageManager,
            PlayerHealth playerHealth,
            PlayerSkillManager playerSkillManager)
        {
            this.progressionManager = progressionManager;
            this.eventManager = eventManager;
            this.relicManager = relicManager;
            this.equipmentDataManager = equipmentDataManager;
            this.stageManager = stageManager;
            this.playerHealth = playerHealth;
            this.playerSkillManager = playerSkillManager;
        }

        public void Initialize()
        {
            if (isInitialized) return;
            isInitialized = true;

            CacheTargetBosses();

            if (eventManager != null)
            {
                eventManager.OnEnemySpawned += HandleEnemySpawned;
                eventManager.OnEnemyDied += HandleEnemyDied;
                eventManager.OnStatueTrialCompleted += HandleStatueTrialCompleted;
                eventManager.OnCrystalDefenseSucceeded += HandleCrystalDefenseSucceeded;
            }

            if (playerHealth != null)
            {
                playerHealth.DamageTaken += HandlePlayerHealthDamaged;
                playerHealth.ShieldHit += HandlePlayerShieldDamaged;
                playerHealth.CustomShieldHit += HandlePlayerShieldDamaged;
            }

            if (playerSkillManager != null)
            {
                playerSkillManager.SkillUseSucceeded += HandleSkillUseSucceeded;
            }

            if (relicManager != null)
            {
                relicManager.OnRelicStateChanged += HandleRelicStateChanged;
                relicManager.OnRelicEquippedStateChanged += HandleRelicEquippedStateChanged;
            }

            if (stageManager != null)
            {
                stageManager.OnRunReset += HandleRunReset;
            }

            EvaluateRelicEquipmentAchievements();
        }

        public void Dispose()
        {
            if (!isInitialized) return;
            isInitialized = false;

            if (eventManager != null)
            {
                eventManager.OnEnemySpawned -= HandleEnemySpawned;
                eventManager.OnEnemyDied -= HandleEnemyDied;
                eventManager.OnStatueTrialCompleted -= HandleStatueTrialCompleted;
                eventManager.OnCrystalDefenseSucceeded -= HandleCrystalDefenseSucceeded;
            }

            if (playerHealth != null)
            {
                playerHealth.DamageTaken -= HandlePlayerHealthDamaged;
                playerHealth.ShieldHit -= HandlePlayerShieldDamaged;
                playerHealth.CustomShieldHit -= HandlePlayerShieldDamaged;
            }

            if (playerSkillManager != null)
            {
                playerSkillManager.SkillUseSucceeded -= HandleSkillUseSucceeded;
            }

            if (relicManager != null)
            {
                relicManager.OnRelicStateChanged -= HandleRelicStateChanged;
                relicManager.OnRelicEquippedStateChanged -= HandleRelicEquippedStateChanged;
            }

            if (stageManager != null)
            {
                stageManager.OnRunReset -= HandleRunReset;
            }

            ResetBossEncounterState();
        }

        private void CacheTargetBosses()
        {
            bossMilestones.Clear();
            bossEnemySet.Clear();
            knightEnemyData = null;
            gameMasterEnemyData = null;

            if (progressionManager == null) return;

            List<MilestoneData> allMilestones = progressionManager.GetAllMilestones();
            if (allMilestones == null) return;

            for (int i = 0; i < allMilestones.Count; i++)
            {
                MilestoneData milestone = allMilestones[i];
                if (milestone == null) continue;

                if (milestone.progressionType == ProgressionType.DefeatBoss && milestone.targetEnemy != null)
                {
                    bossMilestones.Add(milestone);
                    bossEnemySet.Add(milestone.targetEnemy);
                }
                else if (milestone.progressionType == ProgressionType.DefeatKnightNoRelic && milestone.targetEnemy != null)
                {
                    knightEnemyData = milestone.targetEnemy;
                    bossEnemySet.Add(milestone.targetEnemy);
                }
                else if (milestone.progressionType == ProgressionType.ClearWithOneWeapon && milestone.targetEnemy != null)
                {
                    gameMasterEnemyData = milestone.targetEnemy;
                    bossEnemySet.Add(milestone.targetEnemy);
                }
            }
        }

        private void ResetBossEncounterState()
        {
            activeBossEnemy = null;
            bossHitTaken = false;
            trackingKnightNoRelic = false;
            knightNoRelicValid = false;
        }

        private void HandleEnemySpawned(EnemyBase enemy)
        {
            if (enemy == null || enemy is TrainingDummy || enemy.enemyData == null) return;
            if (!bossEnemySet.Contains(enemy.enemyData)) return;

            activeBossEnemy = enemy;
            bossHitTaken = false;

            if (knightEnemyData != null && enemy.enemyData == knightEnemyData)
            {
                trackingKnightNoRelic = true;
                knightNoRelicValid = relicManager != null && relicManager.EquippedRelicCount == 0;
            }
            else
            {
                trackingKnightNoRelic = false;
                knightNoRelicValid = false;
            }
        }

        private void HandlePlayerHealthDamaged(float damage)
        {
            if (activeBossEnemy != null && damage > 0f)
            {
                bossHitTaken = true;
            }
        }

        private void HandlePlayerShieldDamaged(Vector2 _)
        {
            if (activeBossEnemy != null)
            {
                bossHitTaken = true;
            }
        }

        private void HandleRelicStateChanged()
        {
            if (trackingKnightNoRelic && relicManager != null && relicManager.EquippedRelicCount > 0)
            {
                knightNoRelicValid = false;
            }

            EvaluateRelicEquipmentAchievements();
        }

        private void HandleRelicEquippedStateChanged(RelicData _, bool equipped)
        {
            if (trackingKnightNoRelic && (equipped || (relicManager != null && relicManager.EquippedRelicCount > 0)))
            {
                knightNoRelicValid = false;
            }
        }

        private void EvaluateRelicEquipmentAchievements()
        {
            if (relicManager == null || progressionManager == null) return;

            progressionManager.SetBestProgress(ProgressionType.MaxEquippedRelics, relicManager.EquippedRelicCount);

            int maxSeriesCount = 0;
            seriesIdBuffer.Clear();
            foreach (RelicData relic in relicManager.GetEquippedRelics())
            {
                if (relic != null && !string.IsNullOrEmpty(relic.synergySeriesId) && seriesIdBuffer.Add(relic.synergySeriesId))
                {
                    int count = relicManager.GetEquippedSeriesRelicCount(relic.synergySeriesId);
                    if (count > maxSeriesCount) maxSeriesCount = count;
                }
            }

            progressionManager.SetBestProgress(ProgressionType.MaxEquippedSameSetRelics, maxSeriesCount);
        }

        private void HandleSkillUseSucceeded(SkillBase _)
        {
            progressionManager?.IncrementRunSkillUseCount();
        }

        private void HandleStatueTrialCompleted()
        {
            progressionManager?.ProcessAction(ProgressionType.CompleteStatueTrial, 1);
        }

        private void HandleCrystalDefenseSucceeded()
        {
            progressionManager?.ProcessAction(ProgressionType.CompleteCrystalDefense, 1);
        }

        private void HandleRunReset()
        {
            ResetBossEncounterState();
            progressionManager?.ResetRunProgress();
        }

        private void HandleEnemyDied(EnemyBase enemy)
        {
            if (enemy == null || enemy is TrainingDummy || progressionManager == null) return;

            // 일반 처치 누적 (사냥꾼)
            progressionManager.ProcessAction(ProgressionType.KillEnemy, 1);

            // 처치 순간 장착 무기 기록 (한 우물)
            EquipmentData equipped = equipmentDataManager?.GetEquipment(EquipmentSlotType.Weapon);
            if (equipped is WeaponData weapon && !string.IsNullOrEmpty(weapon.ID))
            {
                progressionManager.RecordRunKillWeapon(weapon.ID);
            }

            EnemyData deadData = enemy.enemyData;
            if (deadData == null || !bossEnemySet.Contains(deadData)) return;

            // 대상 보스 처치
            for (int i = 0; i < bossMilestones.Count; i++)
            {
                MilestoneData bossMilestone = bossMilestones[i];
                if (bossMilestone != null && bossMilestone.targetEnemy == deadData &&
                    progressionManager.IsMilestoneAvailable(bossMilestone))
                {
                    progressionManager.AddProgress(bossMilestone, 1);
                }
            }

            // 벼랑 끝: 생존 상태 && 현재 체력 <= 최대 체력 10%
            if (playerHealth != null && playerHealth.MaxHealth > 0f &&
                playerHealth.CurrentHealth > 0f &&
                playerHealth.CurrentHealth <= playerHealth.MaxHealth * LowHealthThresholdRatio + LowHealthEpsilon)
            {
                progressionManager.ProcessAction(ProgressionType.DefeatBossLowHealth, 1);
            }

            // 무상처: 보스 등장부터 사망까지 체력·보호막 피격 0회
            if (activeBossEnemy == enemy && !bossHitTaken)
            {
                progressionManager.ProcessAction(ProgressionType.DefeatBossNoHit, 1);
            }

            // 빈손: 기사 등장부터 사망까지 장착 유물 0개 유지
            if (knightEnemyData != null && deadData == knightEnemyData)
            {
                if (trackingKnightNoRelic && knightNoRelicValid &&
                    relicManager != null && relicManager.EquippedRelicCount == 0)
                {
                    progressionManager.ProcessAction(ProgressionType.DefeatKnightNoRelic, 1);
                }

                trackingKnightNoRelic = false;
                knightNoRelicValid = false;
            }

            // 한 우물: 게임 마스터 사망 시 판정 후 판 단위 상태 초기화
            if (gameMasterEnemyData != null && deadData == gameMasterEnemyData)
            {
                if (!string.IsNullOrEmpty(progressionManager.RunFirstKillWeaponId) &&
                    !progressionManager.RunWeaponChanged)
                {
                    progressionManager.ProcessAction(ProgressionType.ClearWithOneWeapon, 1);
                }

                progressionManager.ResetRunProgress();
            }

            if (activeBossEnemy == enemy)
            {
                activeBossEnemy = null;
                bossHitTaken = false;
            }
        }
    }
}

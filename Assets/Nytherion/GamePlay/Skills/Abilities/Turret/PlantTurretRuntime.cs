using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Gameplay.Relics.Modules;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 플레이어에 붙어 장착된 모든 식물 유물의 투척 타이머와 전체 최대 수 제한, 식물 강화 유물을 관리합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlantTurretRuntime : MonoBehaviour
    {
        public const int BaseMaxPlantCount = 4;

        private sealed class PlantEntry
        {
            public PlantRelicEffect Source;
            public PlantTurretData Data;
            public int Level;
            public float CooldownRemaining;
            public int ThrowCount;
            public bool RemovalPending;
        }

        private static readonly Collider2D[] EnemySearchBuffer = new Collider2D[24];

        private readonly List<PlantEntry> entries = new List<PlantEntry>(4);
        private readonly List<PlantTurretController> activePlants = new List<PlantTurretController>(8);

        private readonly HashSet<PlantUpgradeRelicEffect> upgrades = new HashSet<PlantUpgradeRelicEffect>();

        private PlayerManager playerManager;
        private SceneTransitionManager subscribedTransitions;
        private int additionalMaxPlants;
        private int bonusSeedInterval;
        private int bonusSeedCount;
        private float bonusSeedSpacing;

        /// <summary>식물이 공격을 실행할 때마다 발행됩니다(거울 난초 등 후속 유물 연동용).</summary>
        public event Action<PlantAttackEventArgs> OnPlantAttacked;

        public int MaxPlantCount => BaseMaxPlantCount + additionalMaxPlants;
        public int ActivePlantCount => activePlants.Count;
        public IReadOnlyList<PlantTurretController> ActivePlants => activePlants;

        private void Awake()
        {
            playerManager = GetComponent<PlayerManager>();
        }

        private void OnEnable()
        {
            SceneTransitionManager.OnRoomTransitioned += HandleAreaChanged;
            subscribedTransitions = SceneTransitionManager.Instance;
            if (subscribedTransitions != null) subscribedTransitions.OnSceneStartLoading.AddListener(HandleAreaChanged);
            PlayerHealth.OnPlayerDied += ReturnAllPlants;
        }

        private void OnDisable()
        {
            SceneTransitionManager.OnRoomTransitioned -= HandleAreaChanged;
            if (subscribedTransitions != null) subscribedTransitions.OnSceneStartLoading.RemoveListener(HandleAreaChanged);
            subscribedTransitions = null;
            PlayerHealth.OnPlayerDied -= ReturnAllPlants;
        }

        public void SetPlant(PlantRelicEffect source, PlantTurretData data, int level)
        {
            if (source == null || data == null) return;
            if (playerManager == null) playerManager = GetComponent<PlayerManager>();

            int safeLevel = Mathf.Max(1, level);
            for (int i = 0; i < entries.Count; i++)
            {
                if (ReferenceEquals(entries[i].Source, source))
                {
                    entries[i].Data = data;
                    entries[i].Level = safeLevel;
                    entries[i].RemovalPending = false;
                    UpdateActivePlantLevels(data, safeLevel);
                    return;
                }
            }

            entries.Add(new PlantEntry
            {
                Source = source,
                Data = data,
                Level = safeLevel,
                CooldownRemaining = 0f // 장착 직후 적이 있으면 바로 1개 던질 수 있도록 준비
            });
        }

        /// <summary>
        /// 레벨 변경은 같은 프레임에 해제와 장착이 이어지므로 바로 지우지 않고, 다시 장착되지 않은 것만 다음 갱신에서 정리합니다.
        /// </summary>
        public void RemovePlant(PlantRelicEffect source)
        {
            if (source == null) return;
            for (int i = 0; i < entries.Count; i++)
            {
                if (ReferenceEquals(entries[i].Source, source)) entries[i].RemovalPending = true;
            }
        }

        public void SetUpgrade(PlantUpgradeRelicEffect upgrade)
        {
            if (upgrade != null && upgrades.Add(upgrade)) RecalculateUpgrades();
        }

        public void RemoveUpgrade(PlantUpgradeRelicEffect upgrade)
        {
            if (upgrades.Remove(upgrade)) RecalculateUpgrades();
        }

        private void RecalculateUpgrades()
        {
            additionalMaxPlants = bonusSeedInterval = bonusSeedCount = 0;
            bonusSeedSpacing = 0f;
            foreach (PlantUpgradeRelicEffect upgrade in upgrades)
            {
                int count = Mathf.Max(0, upgrade.additionalCount);
                switch (upgrade.upgradeType)
                {
                    case PlantUpgradeType.MaxPlantCount:
                        additionalMaxPlants += count;
                        break;
                    case PlantUpgradeType.BonusSeed:
                        int interval = Mathf.Max(1, upgrade.throwsPerBonus);
                        bonusSeedInterval = bonusSeedInterval == 0 ? interval : Mathf.Min(bonusSeedInterval, interval);
                        bonusSeedCount += count;
                        bonusSeedSpacing = Mathf.Max(bonusSeedSpacing, upgrade.bonusSeedSpacing);
                        break;
                }
            }
        }

        /// <summary>해제된 식물 유물과 줄어든 최대 수를 반영합니다.</summary>
        private void ApplyPendingChanges()
        {
            CleanupDeadReferences();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (!entries[i].RemovalPending) continue;
                PlantTurretData removedData = entries[i].Data;
                entries.RemoveAt(i);
                if (!HasEntryWithData(removedData)) DespawnPlantsWithData(removedData);
            }
            DespawnOldestUntil(MaxPlantCount);
        }

        // 같은 식물 데이터를 제공하는 다른 유물이 남아 있으면 그 식물은 유지합니다.
        private bool HasEntryWithData(PlantTurretData data)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].RemovalPending && entries[i].Data == data) return true;
            }
            return false;
        }

        private void DespawnPlantsWithData(PlantTurretData data)
        {
            for (int i = activePlants.Count - 1; i >= 0; i--)
            {
                PlantTurretController plant = activePlants[i];
                if (plant == null || plant.Data != data) continue;
                activePlants.RemoveAt(i);
                plant.BeginDespawn();
            }
        }

        private void DespawnOldestUntil(int allowedCount)
        {
            while (activePlants.Count > Mathf.Max(0, allowedCount))
            {
                PlantTurretController oldest = activePlants[0];
                activePlants.RemoveAt(0);
                if (oldest != null) oldest.BeginDespawn();
            }
        }

        /// <summary>방 이동·층 이동 시 이전 장소의 식물을 거두고, 새 장소에서 바로 던질 수 있게 준비합니다.</summary>
        private void HandleAreaChanged()
        {
            ReturnAllPlants();
            for (int i = 0; i < entries.Count; i++) entries[i].CooldownRemaining = 0f;
        }

        private void ReturnAllPlants()
        {
            for (int i = activePlants.Count - 1; i >= 0; i--)
            {
                // 반환 알림이 목록을 먼저 줄일 수 있으므로 범위를 다시 확인합니다.
                if (i >= activePlants.Count) continue;
                PlantTurretController plant = activePlants[i];
                if (plant != null && plant.gameObject.activeInHierarchy) plant.ReturnToPool();
            }
            activePlants.Clear();
        }

        public void NotifyPlantDespawning(PlantTurretController plant)
        {
            activePlants.Remove(plant);
        }

        public void NotifyPlantReturned(PlantTurretController plant)
        {
            activePlants.Remove(plant);
        }

        public void NotifyPlantAttacked(in PlantAttackEventArgs args)
        {
            OnPlantAttacked?.Invoke(args);
        }

        private void Update()
        {
            // 보드를 연 동안에도 해제·최대 수 변경은 바로 반영합니다.
            ApplyPendingChanges();
            if (Time.timeScale <= 0f) return;
            if (playerManager != null && playerManager.playerHealth != null &&
                playerManager.playerHealth.CurrentHealth <= 0f) return;
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            ApplyPendingChanges();
            if (entries.Count == 0) return;

            for (int i = 0; i < entries.Count; i++)
            {
                PlantEntry entry = entries[i];
                if (entry.Data == null) continue;

                if (entry.CooldownRemaining > 0f)
                {
                    entry.CooldownRemaining = Mathf.Max(0f, entry.CooldownRemaining - dt);
                }

                if (entry.CooldownRemaining > 0f) continue;

                // 주변에 적이 없으면 0초(준비 상태)로 기다리며, 적이 나타나도 한 번만 던집니다.
                float detectRadius = entry.Data.maxThrowDistance + entry.Data.attackRange;
                Transform closestEnemy = PlantPlacementUtility.FindClosestEnemy(transform.position, detectRadius, EnemySearchBuffer);
                if (closestEnemy == null) continue;

                if (TryThrowSeeds(entry, closestEnemy.position))
                {
                    entry.CooldownRemaining = Mathf.Max(0.1f, entry.Data.throwInterval);
                }
            }
        }

        private bool TryThrowSeeds(PlantEntry entry, Vector3 enemyPosition)
        {
            PlantTurretData data = entry.Data;
            if (data.turretPrefab == null) return false;

            // 실제로 던진 것만 식물 유물마다 따로 셉니다.
            bool isBonusThrow = bonusSeedInterval > 0 && (entry.ThrowCount + 1) % bonusSeedInterval == 0;
            int seedCount = isBonusThrow ? 1 + bonusSeedCount : 1;

            Vector3 origin = transform.position;
            Vector3 landing = FindLandingPosition(data, origin, enemyPosition);
            Vector3 aim = enemyPosition - origin;
            aim.z = 0f;
            Vector3 side = aim.sqrMagnitude > 0.0001f ? new Vector3(-aim.y, aim.x, 0f).normalized : Vector3.up;

            bool thrown = false;
            for (int i = 0; i < seedCount; i++)
            {
                // 여러 개를 던질 때는 착지 지점 좌우로 나란히 놓습니다.
                Vector3 destination = seedCount == 1
                    ? landing
                    : FindLandingPosition(data, origin, landing + side * ((i - (seedCount - 1) * 0.5f) * bonusSeedSpacing));
                thrown |= SpawnPlant(entry, origin, destination);
            }
            if (thrown) entry.ThrowCount++;
            return thrown;
        }

        private static Vector3 FindLandingPosition(PlantTurretData data, Vector3 origin, Vector3 aimPosition)
        {
            return PlantPlacementUtility.FindAimedLandingPosition(
                origin,
                aimPosition,
                data.minThrowDistance,
                data.maxThrowDistance,
                data.floorAreaName);
        }

        private bool SpawnPlant(PlantEntry entry, Vector3 origin, Vector3 destination)
        {
            PlantTurretData data = entry.Data;
            ObjectPoolManager pool = ObjectPoolManager.Instance;
            string poolTag = data.turretPrefab.name;
            GameObject instance = pool != null
                ? pool.SpawnFromPool(data.turretPrefab, origin, Quaternion.identity, BaseMaxPlantCount)
                : Instantiate(data.turretPrefab, origin, Quaternion.identity);
            if (instance == null) return false;

            if (!instance.TryGetComponent(out PlantTurretController controller))
                controller = instance.AddComponent<PlantTurretController>();

            // 전체 최대 수를 넘으면 가장 오래된 식물부터 역재생으로 소멸시키고 최대 수에서 제외합니다.
            CleanupDeadReferences();
            DespawnOldestUntil(MaxPlantCount - 1);

            controller.Initialize(data, this, playerManager, entry.Level, pool, poolTag);
            activePlants.Add(controller);
            controller.Deploy(origin, destination);
            return true;
        }

        private void UpdateActivePlantLevels(PlantTurretData data, int level)
        {
            for (int i = 0; i < activePlants.Count; i++)
            {
                PlantTurretController plant = activePlants[i];
                if (plant != null && plant.Data == data) plant.UpdateLevel(level);
            }
        }

        private void CleanupDeadReferences()
        {
            for (int i = activePlants.Count - 1; i >= 0; i--)
            {
                PlantTurretController plant = activePlants[i];
                if (plant == null || !plant.gameObject.activeInHierarchy || plant.IsDespawning)
                {
                    activePlants.RemoveAt(i);
                }
            }
        }

        private void OnDestroy()
        {
            ReturnAllPlants();
            entries.Clear();
            upgrades.Clear();
        }
    }
}

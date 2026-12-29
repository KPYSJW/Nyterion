using System;
using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 차징 공격 피해 증가와 선택적 차징 시간 감소(고정치)를 부여합니다.
    /// 새총, 주전자 유물이 공용으로 사용합니다.
    /// </summary>
    [Serializable, RelicDisplayName("차징 공격 피해 강화")]
    public sealed class ChargedAttackDamageEffect : RelicEffectBase
    {
        [Min(0f)] public float bonusDamageRatio = 0.10f;
        [Min(0f)] public float bonusDamageRatioPerLevel = 0.02f;
        [Range(0f, 0.75f)] public float flatChargeTimeReduction = 0f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private ChargedAttackBonusRuntime appliedRuntime;
        [NonSerialized] private StatModifier chargeReductionModifier;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedRuntime = ChargedAttackBonusRuntime.GetOrCreate(playerManager);
            float effectiveBonus = Mathf.Max(0f, bonusDamageRatio + bonusDamageRatioPerLevel * Mathf.Max(0, level - 1));
            appliedRuntime.SetChargedDamageBonus(this, effectiveBonus);

            if (flatChargeTimeReduction > 0f)
            {
                chargeReductionModifier = new StatModifier
                {
                    stat = StatType.ChargeTimeReduction,
                    value = flatChargeTimeReduction,
                    valuePerLevel = 0f,
                    isPercentage = false
                };
                cachedPlayerManager.AddTemporaryStatModifier(chargeReductionModifier);
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (appliedRuntime == null && playerManager != null)
            {
                appliedRuntime = playerManager.GetComponent<ChargedAttackBonusRuntime>();
            }
            appliedRuntime?.RemoveChargedDamageBonus(this);
            appliedRuntime = null;

            PlayerManager targetPlayer = cachedPlayerManager != null ? cachedPlayerManager : playerManager;
            if (targetPlayer != null && chargeReductionModifier != null)
            {
                targetPlayer.RemoveTemporaryStatModifier(chargeReductionModifier);
            }
            chargeReductionModifier = null;
            cachedPlayerManager = null;
        }
    }

    /// <summary>
    /// 차징 공격의 효과 범위를 충전 비율에 비례해 증가시킵니다(풍선).
    /// </summary>
    [Serializable, RelicDisplayName("차징 공격 효과 범위 강화")]
    public sealed class ChargedAttackSizeEffect : RelicEffectBase
    {
        [Min(0f)] public float maxSizeBonusRatio = 0.30f;
        [Min(0f)] public float maxSizeBonusRatioPerLevel = 0.05f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private ChargedAttackBonusRuntime appliedRuntime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedRuntime = ChargedAttackBonusRuntime.GetOrCreate(playerManager);
            float effectiveBonus = Mathf.Max(0f, maxSizeBonusRatio + maxSizeBonusRatioPerLevel * Mathf.Max(0, level - 1));
            appliedRuntime.SetChargedSizeBonus(this, effectiveBonus);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (appliedRuntime == null && playerManager != null)
            {
                appliedRuntime = playerManager.GetComponent<ChargedAttackBonusRuntime>();
            }
            appliedRuntime?.RemoveChargedSizeBonus(this);
            appliedRuntime = null;
            cachedPlayerManager = null;
        }
    }

    /// <summary>
    /// 대시마다 스택을 쌓고, 다음 차징 공격 시 모든 스택을 소모해 피해를 증가시킵니다(탄산음료).
    /// </summary>
    [Serializable, RelicDisplayName("대시 스택 다음 차징 공격 강화")]
    public sealed class DashChargeNextChargedAttackEffect : RelicEffectBase
    {
        [Min(1)] public int maxStacks = 3;
        [Min(0f)] public float bonusDamageRatioPerStack = 0.15f;
        [Min(0f)] public float bonusDamageRatioPerLevel = 0.03f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private ChargedAttackBonusRuntime appliedRuntime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedRuntime = ChargedAttackBonusRuntime.GetOrCreate(playerManager);
            float effectivePerStack = Mathf.Max(0f, bonusDamageRatioPerStack + bonusDamageRatioPerLevel * Mathf.Max(0, level - 1));
            appliedRuntime.SetDashChargeSource(this, Mathf.Max(1, maxStacks), effectivePerStack);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (appliedRuntime == null && playerManager != null)
            {
                appliedRuntime = playerManager.GetComponent<ChargedAttackBonusRuntime>();
            }
            appliedRuntime?.RemoveDashChargeSource(this);
            appliedRuntime = null;
            cachedPlayerManager = null;
        }
    }

    /// <summary>
    /// 최대 충전 공격이 적중하면 공격당 한 번 폭발해 주변 다른 적에게 추가 피해를 줍니다(폭죽).
    /// </summary>
    [Serializable, RelicDisplayName("최대 충전 적중 폭발")]
    public sealed class FullChargeExplosionEffect : RelicEffectBase
    {
        [Min(0.1f)] public float explosionRadius = 2.5f;
        [Min(0f)] public float explosionDamageRatio = 0.40f;
        [Min(0f)] public float explosionDamageRatioPerLevel = 0.06f;
        public GameObject explosionVfxPrefab;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private ChargedAttackBonusRuntime appliedRuntime;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager != null ? cachedPlayerManager : playerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            appliedRuntime = ChargedAttackBonusRuntime.GetOrCreate(playerManager);
            float effectiveRatio = Mathf.Max(0f, explosionDamageRatio + explosionDamageRatioPerLevel * Mathf.Max(0, level - 1));
            appliedRuntime.SetFullChargeExplosionSource(this, Mathf.Max(0.1f, explosionRadius), effectiveRatio, explosionVfxPrefab);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (appliedRuntime == null && playerManager != null)
            {
                appliedRuntime = playerManager.GetComponent<ChargedAttackBonusRuntime>();
            }
            appliedRuntime?.RemoveFullChargeExplosionSource(this);
            appliedRuntime = null;
            cachedPlayerManager = null;
        }
    }

    public readonly struct ChargedAttackContext
    {
        public static readonly ChargedAttackContext None = new ChargedAttackContext(1f, 1f, 0);

        public readonly float DamageMultiplier;
        public readonly float EffectSizeMultiplier;
        public readonly int FullChargeAttackId;

        public ChargedAttackContext(float damageMultiplier, float effectSizeMultiplier, int fullChargeAttackId)
        {
            DamageMultiplier = damageMultiplier;
            EffectSizeMultiplier = effectSizeMultiplier;
            FullChargeAttackId = fullChargeAttackId;
        }
    }

    /// <summary>
    /// 플레이어의 차징 공격 관련 보너스(피해, 효과 범위, 대시 스택, 최대 충전 폭발)를 공통으로 관리합니다.
    /// </summary>
    public sealed class ChargedAttackBonusRuntime : MonoBehaviour
    {
        public const float FullChargeThreshold = 0.999f;
        private const int MaxTrackedFullChargeAttackIds = 64;

        private sealed class DashChargeEntry
        {
            public int MaxStacks;
            public float BonusPerStack;
            public int CurrentStacks;
        }

        private readonly struct FullChargeExplosionEntry
        {
            public readonly float Radius;
            public readonly float DamageRatio;
            public readonly GameObject VfxPrefab;

            public FullChargeExplosionEntry(float radius, float damageRatio, GameObject vfxPrefab)
            {
                Radius = radius;
                DamageRatio = damageRatio;
                VfxPrefab = vfxPrefab;
            }
        }

        private readonly Dictionary<object, float> chargedDamageBonuses = new Dictionary<object, float>();
        private readonly Dictionary<object, float> chargedSizeBonuses = new Dictionary<object, float>();
        private readonly Dictionary<object, DashChargeEntry> dashChargeSources = new Dictionary<object, DashChargeEntry>();
        private readonly Dictionary<object, FullChargeExplosionEntry> explosionSources = new Dictionary<object, FullChargeExplosionEntry>();
        private readonly HashSet<int> pendingFullChargeAttackIds = new HashSet<int>();
        private readonly HashSet<EnemyBase> explosionTargets = new HashSet<EnemyBase>();

        private PlayerManager playerManager;
        private PlayerHealth playerHealth;
        private EventManager subscribedEvents;
        private bool subscribedDash;
        private bool subscribedHit;
        private int nextFullChargeAttackId;
        private int activeHitFullChargeAttackId;

        public float TotalChargedDamageBonus { get; private set; }
        public float TotalMaxChargedSizeBonus { get; private set; }

        public static ChargedAttackBonusRuntime GetOrCreate(PlayerManager playerManager)
        {
            if (playerManager == null) return null;
            ChargedAttackBonusRuntime runtime = playerManager.GetComponent<ChargedAttackBonusRuntime>();
            if (runtime == null)
            {
                runtime = playerManager.gameObject.AddComponent<ChargedAttackBonusRuntime>();
            }
            runtime.BindPlayer(playerManager);
            return runtime;
        }

        private void Awake()
        {
            BindPlayer(GetComponent<PlayerManager>());
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
            chargedDamageBonuses.Clear();
            chargedSizeBonuses.Clear();
            dashChargeSources.Clear();
            explosionSources.Clear();
            pendingFullChargeAttackIds.Clear();
        }

        private void BindPlayer(PlayerManager manager)
        {
            if (manager == null) return;
            if (playerManager != manager)
            {
                UnsubscribeAll();
                playerManager = manager;
                playerHealth = manager.playerHealth != null ? manager.playerHealth : manager.GetComponent<PlayerHealth>();
            }
            RefreshSubscriptions();
        }

        public void SetChargedDamageBonus(object source, float bonusRatio)
        {
            if (source == null) return;
            chargedDamageBonuses[source] = Mathf.Max(0f, bonusRatio);
            RecalculateDamageBonus();
        }

        public void RemoveChargedDamageBonus(object source)
        {
            if (source == null || !chargedDamageBonuses.Remove(source)) return;
            RecalculateDamageBonus();
        }

        public void SetChargedSizeBonus(object source, float maxBonusRatio)
        {
            if (source == null) return;
            chargedSizeBonuses[source] = Mathf.Max(0f, maxBonusRatio);
            RecalculateSizeBonus();
        }

        public void RemoveChargedSizeBonus(object source)
        {
            if (source == null || !chargedSizeBonuses.Remove(source)) return;
            RecalculateSizeBonus();
        }

        public void SetDashChargeSource(object source, int maxStacks, float bonusPerStack)
        {
            if (source == null) return;
            dashChargeSources[source] = new DashChargeEntry
            {
                MaxStacks = Mathf.Max(1, maxStacks),
                BonusPerStack = Mathf.Max(0f, bonusPerStack),
                CurrentStacks = 0
            };
            RefreshSubscriptions();
        }

        public void RemoveDashChargeSource(object source)
        {
            if (source == null || !dashChargeSources.Remove(source)) return;
            RefreshSubscriptions();
        }

        public void SetFullChargeExplosionSource(object source, float radius, float damageRatio, GameObject vfxPrefab)
        {
            if (source == null) return;
            explosionSources[source] = new FullChargeExplosionEntry(
                Mathf.Max(0.1f, radius),
                Mathf.Max(0f, damageRatio),
                vfxPrefab);
            RefreshSubscriptions();
        }

        public void RemoveFullChargeExplosionSource(object source)
        {
            if (source == null || !explosionSources.Remove(source)) return;
            if (explosionSources.Count == 0)
            {
                pendingFullChargeAttackIds.Clear();
            }
            RefreshSubscriptions();
        }

        public int GetDashChargeStacks(object source)
        {
            return source != null && dashChargeSources.TryGetValue(source, out DashChargeEntry entry)
                ? entry.CurrentStacks
                : 0;
        }

        /// <summary>
        /// 차징 공격 발사 시 호출합니다. chargePercent가 0 이하이면 일반 공격으로 간주하고 보너스를 적용하거나 스택을 소모하지 않습니다.
        /// </summary>
        public ChargedAttackContext ConsumeChargedAttack(float chargePercent)
        {
            if (chargePercent <= 0f)
            {
                return ChargedAttackContext.None;
            }

            float clampedCharge = Mathf.Clamp01(chargePercent);
            float dashBonus = ConsumeDashChargeBonus();
            float damageMultiplier = 1f + TotalChargedDamageBonus + dashBonus;
            float sizeMultiplier = 1f + TotalMaxChargedSizeBonus * clampedCharge;

            int fullChargeId = 0;
            if (clampedCharge >= FullChargeThreshold && explosionSources.Count > 0)
            {
                fullChargeId = ++nextFullChargeAttackId;
                pendingFullChargeAttackIds.Add(fullChargeId);
                PrunePendingFullChargeAttackIds();
            }

            return new ChargedAttackContext(damageMultiplier, sizeMultiplier, fullChargeId);
        }

        public int BeginHitScope(int fullChargeAttackId)
        {
            int previous = activeHitFullChargeAttackId;
            if (fullChargeAttackId > 0)
            {
                activeHitFullChargeAttackId = fullChargeAttackId;
            }
            return previous;
        }

        public void EndHitScope(int previousFullChargeAttackId)
        {
            activeHitFullChargeAttackId = previousFullChargeAttackId;
        }

        private float ConsumeDashChargeBonus()
        {
            if (dashChargeSources.Count == 0) return 0f;

            float totalBonus = 0f;
            foreach (DashChargeEntry entry in dashChargeSources.Values)
            {
                if (entry.CurrentStacks <= 0) continue;
                totalBonus += entry.CurrentStacks * entry.BonusPerStack;
                entry.CurrentStacks = 0;
            }
            return totalBonus;
        }

        private void HandleDashStarted()
        {
            if (playerHealth != null && playerHealth.CurrentHealth <= 0f) return;
            foreach (DashChargeEntry entry in dashChargeSources.Values)
            {
                entry.CurrentStacks = Mathf.Min(entry.MaxStacks, entry.CurrentStacks + 1);
            }
        }

        private void HandleEnemyDamaged(PlayerDamageEventData hit)
        {
            if (hit.IsChainDamage || hit.IsDamageOverTime || hit.Target == null || hit.DamageAmount <= 0f) return;
            if (activeHitFullChargeAttackId <= 0 || explosionSources.Count == 0) return;
            if (!pendingFullChargeAttackIds.Remove(activeHitFullChargeAttackId)) return;

            Vector3 center = hit.Target.transform.position;
            foreach (FullChargeExplosionEntry source in explosionSources.Values)
            {
                TriggerExplosion(hit.Target, center, hit.DamageAmount * source.DamageRatio, source.Radius, source.VfxPrefab);
            }
        }

        private void TriggerExplosion(EnemyBase primaryTarget, Vector3 center, float explosionDamage, float radius, GameObject vfxPrefab)
        {
            if (vfxPrefab != null)
            {
                GameObject vfx = ObjectPoolManager.Instance != null
                    ? ObjectPoolManager.Instance.SpawnFromPool(vfxPrefab, center, Quaternion.identity)
                    : Instantiate(vfxPrefab, center, Quaternion.identity);
                if (vfx != null)
                {
                    foreach (Animator anim in vfx.GetComponentsInChildren<Animator>())
                    {
                        anim.Rebind();
                        anim.Play(0, 0, 0f);
                        anim.Update(0f);
                    }
                }
            }

            if (explosionDamage <= 0f) return;

            explosionTargets.Clear();
            Collider2D[] hits = Physics2D.OverlapCircleAll(center, radius);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i];
                if (col == null) continue;
                EnemyBase enemy = col.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy == primaryTarget || enemy.isDead) continue;
                if (explosionTargets.Add(enemy))
                {
                    enemy.TakeDamage(explosionDamage, true);
                }
            }
            explosionTargets.Clear();
        }

        private void PrunePendingFullChargeAttackIds()
        {
            if (pendingFullChargeAttackIds.Count <= MaxTrackedFullChargeAttackIds) return;
            int minKeepId = nextFullChargeAttackId - MaxTrackedFullChargeAttackIds;
            pendingFullChargeAttackIds.RemoveWhere(id => id < minKeepId);
        }

        private void RecalculateDamageBonus()
        {
            float total = 0f;
            foreach (float bonus in chargedDamageBonuses.Values) total += bonus;
            TotalChargedDamageBonus = total;
        }

        private void RecalculateSizeBonus()
        {
            float total = 0f;
            foreach (float bonus in chargedSizeBonuses.Values) total += bonus;
            TotalMaxChargedSizeBonus = total;
        }

        private void RefreshSubscriptions()
        {
            EventManager currentEvents = playerManager != null ? playerManager.EventManager : null;
            if (subscribedEvents != currentEvents)
            {
                UnsubscribeAll();
                subscribedEvents = currentEvents;
            }

            if (subscribedEvents == null) return;

            bool needDash = dashChargeSources.Count > 0;
            if (needDash && !subscribedDash)
            {
                subscribedEvents.OnPlayerDashStarted += HandleDashStarted;
                subscribedDash = true;
            }
            else if (!needDash && subscribedDash)
            {
                subscribedEvents.OnPlayerDashStarted -= HandleDashStarted;
                subscribedDash = false;
            }

            bool needHit = explosionSources.Count > 0;
            if (needHit && !subscribedHit)
            {
                subscribedEvents.OnEnemyDamagedByPlayerDetailed += HandleEnemyDamaged;
                subscribedHit = true;
            }
            else if (!needHit && subscribedHit)
            {
                subscribedEvents.OnEnemyDamagedByPlayerDetailed -= HandleEnemyDamaged;
                subscribedHit = false;
            }
        }

        private void UnsubscribeAll()
        {
            if (subscribedEvents != null)
            {
                if (subscribedDash) subscribedEvents.OnPlayerDashStarted -= HandleDashStarted;
                if (subscribedHit) subscribedEvents.OnEnemyDamagedByPlayerDetailed -= HandleEnemyDamaged;
            }
            subscribedEvents = null;
            subscribedDash = false;
            subscribedHit = false;
        }
    }
}

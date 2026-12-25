using System;
using System.Collections;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 제자리에 멈춰 서 있을 때 방어력과 피해 감소를 부여합니다.
    /// </summary>
    [Serializable, RelicDisplayName("정지 시 방어력 및 피해 감소")]
    public sealed class StationaryDefenseEffect : RelicEffectBase
    {
        [Min(0f)] public float defenseBonus = 12f;
        [Min(0f)] public float defenseBonusPerLevel = 3f;
        [Range(0f, 0.8f)] public float damageReductionRatio = 0.15f;
        [Min(0f)] public float stationaryDelaySeconds = 0.6f;

        [NonSerialized] private PlayerManager cachedPlayerManager;
        [NonSerialized] private PlayerHealth health;
        [NonSerialized] private Coroutine monitorCoroutine;
        [NonSerialized] private StatModifier activeDefenseModifier;
        [NonSerialized] private float appliedDamageMultiplier;
        [NonSerialized] private float effectiveDefense;

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            RemoveEffect(cachedPlayerManager, level);
            if (playerManager == null) return;

            cachedPlayerManager = playerManager;
            health = playerManager.playerHealth != null ? playerManager.playerHealth : playerManager.GetComponent<PlayerHealth>();
            effectiveDefense = Mathf.Max(0f, defenseBonus + defenseBonusPerLevel * Mathf.Max(0, level - 1));
            monitorCoroutine = cachedPlayerManager.StartCoroutine(MonitorMovementRoutine());
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (cachedPlayerManager != null && monitorCoroutine != null)
            {
                cachedPlayerManager.StopCoroutine(monitorCoroutine);
            }
            monitorCoroutine = null;
            DeactivateBuff();
            cachedPlayerManager = null;
            health = null;
        }

        private IEnumerator MonitorMovementRoutine()
        {
            const float checkInterval = 0.15f;
            WaitForSeconds wait = new WaitForSeconds(checkInterval);
            Vector3 lastPos = cachedPlayerManager.transform.position;
            float stillTimer = 0f;

            while (cachedPlayerManager != null)
            {
                yield return wait;
                if (cachedPlayerManager == null) break;

                Vector3 currentPos = cachedPlayerManager.transform.position;
                bool isStill = (currentPos - lastPos).sqrMagnitude < 0.0004f;
                lastPos = currentPos;

                if (isStill)
                {
                    stillTimer += checkInterval;
                    if (stillTimer >= stationaryDelaySeconds)
                    {
                        ActivateBuff();
                    }
                }
                else
                {
                    stillTimer = 0f;
                    DeactivateBuff();
                }
            }
        }

        private void ActivateBuff()
        {
            if (cachedPlayerManager == null || activeDefenseModifier != null) return;

            activeDefenseModifier = new StatModifier
            {
                stat = StatType.Defense,
                value = effectiveDefense,
                valuePerLevel = 0f,
                isPercentage = false
            };
            cachedPlayerManager.AddTemporaryStatModifier(activeDefenseModifier);

            if (health != null && damageReductionRatio > 0f)
            {
                appliedDamageMultiplier = Mathf.Clamp01(1f - damageReductionRatio);
                health.AddIncomingDamageMultiplier(appliedDamageMultiplier);
            }
        }

        private void DeactivateBuff()
        {
            if (cachedPlayerManager != null && activeDefenseModifier != null)
            {
                cachedPlayerManager.RemoveTemporaryStatModifier(activeDefenseModifier);
                activeDefenseModifier = null;
            }

            if (health != null && appliedDamageMultiplier > 0f)
            {
                health.RemoveIncomingDamageMultiplier(appliedDamageMultiplier);
                appliedDamageMultiplier = 0f;
            }
        }
    }
}

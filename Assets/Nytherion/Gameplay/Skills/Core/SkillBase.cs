using Nytherion.Data.ScriptableObjects.Skill;
using UnityEngine;
using Nytherion.GamePlay.Characters.Player;
using System.Collections.Generic;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 게임 내 모든 스킬의 뼈대가 되는 추상 기본 클래스
    /// 스킬의 데이터 참조, 시전자 정보, 쿨다운 관리 및 기본 실행 흐름을 담당
    /// </summary>
    public abstract class SkillBase : MonoBehaviour
    {
        /// <summary> 스킬의 기본 정보와 능력치를 담고 있는 데이터/// </summary>
        public SkillData skillData;

        private SkillAudio skillAudio;
        protected SkillAudio Sounds => skillAudio != null ? skillAudio :
            skillAudio = gameObject.AddComponent<SkillAudio>();

        protected void NotifySkillUsed()
        {
            if (skillData.castSound != null) Sounds.PlayCast();
            ManaOwner?.NotifySkillUsed(this);
        }

        /// <summary>현재 지속 버프가 실제로 적용 중인지 HUD에 알립니다.</summary>
        public virtual bool IsBuffActive => false;

        public float BuffDuration { get; private set; }
        public float RemainingBuffTime => IsBuffActive ? Mathf.Max(0f, buffEndTime - Time.time) : 0f;
        private float buffEndTime;

        // 실제 효과를 적용하거나 지속 시간을 갱신하는 시점에 호출합니다.
        protected void StartBuffTimer(float duration)
        {
            BuffDuration = Mathf.Max(0f, duration);
            buffEndTime = Time.time + BuffDuration;
        }

        private readonly List<SpriteRenderer> activationWeaponRenderers = new List<SpriteRenderer>();

        // 무기의 본체와 자식 스프라이트보다 사용 이펙트를 앞에 그립니다.
        protected void SortActivationEffectAboveWeapon(SpriteRenderer effect, SpriteRenderer body)
        {
            if (body == null) return;
            int order = body.sortingOrder;
            PlayerCombat combat = caster != null ? caster.GetComponentInParent<PlayerCombat>()
                : GetComponentInParent<PlayerCombat>();
            if (combat != null && combat.currentWeapon != null)
            {
                combat.currentWeapon.GetComponentsInChildren<SpriteRenderer>(true, activationWeaponRenderers);
                foreach (SpriteRenderer weaponRenderer in activationWeaponRenderers)
                {
                    if (weaponRenderer.sortingLayerID == body.sortingLayerID)
                        order = Mathf.Max(order, weaponRenderer.sortingOrder);
                }
                activationWeaponRenderers.Clear();
            }
            effect.sortingLayerID = body.sortingLayerID;
            effect.sortingOrder = order + 1;
        }

        protected float EffectSizeMultiplier
        {
            get
            {
                var player = caster != null ? caster.GetComponentInParent<Nytherion.Core.Managers.PlayerManager>()
                    : GetComponentInParent<Nytherion.Core.Managers.PlayerManager>();
                return player != null && player.currentPlayerData != null
                    ? Mathf.Max(0.01f, player.currentPlayerData.projectileSizeMultiplier) : 1f;
            }
        }

        /// <summary> 스킬을 시전 한 주체의 Transform/// </summary>
        [System.NonSerialized] public Transform caster;

        /// <summary> 발사체 기반  스킬인 경우 발사되는 기준 위치/// </summary>
        [System.NonSerialized] public Transform firePoint;

        /// <summary> 마지막으로 스킬을 사용한 시간 (초기값은 게임 시작 즉시 사용 가능하도록 음수 무한대로 설정/// </summary>
        [System.NonSerialized] private float lastUseTime = -Mathf.Infinity;

        // 테스트 감소율은 스킬 에셋이나 저장 데이터에 기록하지 않습니다.
        public float DebugCooldownReduction { get; private set; }

        public virtual void SetDebugCooldownReduction(float reduction)
        {
            if (float.IsNaN(reduction) || float.IsInfinity(reduction)) return;
            DebugCooldownReduction = Mathf.Clamp01(reduction);
        }

        protected Nytherion.Core.Managers.PlayerManager SkillOwner => caster != null
            ? caster.GetComponentInParent<Nytherion.Core.Managers.PlayerManager>()
            : GetComponentInParent<Nytherion.Core.Managers.PlayerManager>();

        protected int CurrentSkillLevel
        {
            get
            {
                var owner = SkillOwner;
                return owner != null ? owner.GetSkillLevel(skillData) : Mathf.Max(1, skillData.skillLevel);
            }
        }

        protected float SkillDamageMultiplier => SkillOwner != null && SkillOwner.currentPlayerData != null
            ? Mathf.Max(0f, SkillOwner.currentPlayerData.skillDamageMultiplier) : 1f;

        protected float ApplySkillDamage(float damage) => Mathf.Max(0f, damage) * SkillDamageMultiplier;

        protected float ApplyDebugCooldownReduction(float duration) =>
            Mathf.Max(0f, duration) * (1f - DebugCooldownReduction) *
            (SkillOwner != null && SkillOwner.currentPlayerData != null
                ? Mathf.Max(0f, SkillOwner.currentPlayerData.skillCooldownMultiplier) : 1f);

        /// <summary>장착 해제 중에도 게임 시간 기준으로 유지되는 쿨타임 상태.</summary>
        public class CooldownState
        {
            public float LastUseTime = -Mathf.Infinity;
        }

        public virtual CooldownState CaptureCooldownState() => new CooldownState { LastUseTime = lastUseTime };

        public virtual void RestoreCooldownState(CooldownState state)
        {
            if (state != null) lastUseTime = state.LastUseTime;
        }


        /// <summary>
        ///  스킬 사용을 시도. 사용 가능하다면 스킬을 활성화하고 쿨다운을 초기화
        /// </summary>
        /// <returns></returns>
        public virtual bool CanUse() => skillData != null && skillData.IsRuntimeAvailable &&
            HasRequiredMana() && Time.time >= lastUseTime + GetCooldownTime();

        private PlayerSkillManager ManaOwner => caster != null
            ? caster.GetComponentInParent<PlayerSkillManager>() : GetComponentInParent<PlayerSkillManager>();

        private Nytherion.Data.ScriptableObjects.Relics.MagicBoltBonus BoltBonus
        {
            get
            {
                if (skillData == null || skillData.Category != SkillCategory.MagicBolt) return default;
                var owner = SkillOwner;
                return owner != null && owner.playerRelicManager != null
                    ? owner.playerRelicManager.CombatModifiers.MagicBolt : default;
            }
        }

        private MagicBoltCast activeBoltCast;

        internal MagicBoltCast CreateBoltCast() => activeBoltCast ?? new MagicBoltCast(BoltBonus, ManaOwner);

        private void ExecuteWithSharedBoltCast(MagicBoltCast sharedCast)
        {
            MagicBoltCast previous = activeBoltCast;
            activeBoltCast = sharedCast;
            try
            {
                Activate();
            }
            finally
            {
                activeBoltCast = previous;
            }
        }

        private System.Collections.IEnumerator DelayedDoubleCastRoutine(MagicBoltCast sharedCast, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            if (!isActiveAndEnabled || skillData == null || !skillData.IsRuntimeAvailable)
            {
                yield break;
            }

            PlayerHealth health = caster != null
                ? caster.GetComponentInParent<PlayerHealth>()
                : GetComponentInParent<PlayerHealth>();
            if (health != null && health.CurrentHealth <= 0f)
            {
                yield break;
            }

            if (skillData.castSound != null)
            {
                Sounds.PlayCast();
            }

            ExecuteWithSharedBoltCast(sharedCast);
        }

        private int GetEffectiveManaCost()
        {
            if (skillData == null) return 0;
            int baseCost = skillData.GetManaCost(BoltBonus.manaDiscount);
            return ManaOwner != null ? ManaOwner.GetAdjustedManaCost(baseCost) : baseCost;
        }

        protected bool HasRequiredMana()
        {
            if (skillData == null) return false;
            int cost = GetEffectiveManaCost();
            return cost == 0 || (ManaOwner != null && ManaOwner.HasMana(cost));
        }

        protected bool TrySpendMana()
        {
            if (skillData == null) return false;
            int cost = GetEffectiveManaCost();
            return cost == 0 || (ManaOwner != null && ManaOwner.TrySpendMana(cost));
        }

        /// <summary>
        /// 실제 스킬의 효과나 로직이 구현되는 메서드
        /// </summary>
        /// <returns>스킬 사용 성공 여부</returns>
        public virtual bool TryUse()
        {
            if (!CanUse())
            {
                return false;
            }

            int spentCost = GetEffectiveManaCost();
            if (spentCost > 0 && (ManaOwner == null || !ManaOwner.TrySpendMana(spentCost)))
            {
                return false;
            }

            Nytherion.Data.ScriptableObjects.Relics.MagicBoltBonus bonus = BoltBonus;
            bool isDoubleCastBolt = skillData != null &&
                skillData.Category == SkillCategory.MagicBolt &&
                bonus.doubleCast;

            if (isDoubleCastBolt)
            {
                MagicBoltCast sharedCast = new MagicBoltCast(bonus, ManaOwner);
                ExecuteWithSharedBoltCast(sharedCast);
                lastUseTime = Time.time;
                NotifySkillUsed();

                int extraCost = Mathf.RoundToInt(spentCost * Mathf.Max(0f, bonus.doubleCastManaRatio));
                if (extraCost == 0 || (ManaOwner != null && ManaOwner.TrySpendMana(extraCost)))
                {
                    StartCoroutine(DelayedDoubleCastRoutine(sharedCast, bonus.doubleCastDelay));
                }

                return true;
            }

            Activate();
            lastUseTime = Time.time;
            NotifySkillUsed();
            return true;
        }

        /// <summary>
        /// 실제 스킬의 효과나 로직이 구현되는 메서드
        /// </summary>
        protected abstract void Activate();

        /// <summary>
        /// 스킬의 전체 쿨다운 시간을 반환
        /// </summary>
        public virtual float GetCooldownTime() => ApplyDebugCooldownReduction(skillData.coolDown);

        /// <summary>
        /// 스킬이 다시 사용 가능해질 때까지 남은 시간을 반환
        /// </summary>
        /// <returns>남은 쿨다운 시간(최소 0초)</returns>
        public virtual float GetRemainingCooldown()
        {
            float remaining = (lastUseTime + GetCooldownTime()) - Time.time;
            return Mathf.Max(0f, remaining);
        }

        /// <summary>
        /// 진행 중인 재사용 대기시간을 지정한 초만큼 줄입니다.
        /// 대기 중이 아닌 스킬에는 영향이 없으며 남은 시간은 0 아래로 내려가지 않습니다.
        /// </summary>
        /// <returns>실제로 남은 대기시간이 줄었으면 true</returns>
        public virtual bool ReduceRemainingCooldown(float seconds)
        {
            if (skillData == null || float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f)
                return false;

            float cooldown = GetCooldownTime();
            float remaining = (lastUseTime + cooldown) - Time.time;
            if (remaining <= 0f) return false;

            if (seconds >= remaining)
            {
                lastUseTime = -Mathf.Infinity;
            }
            else
            {
                lastUseTime -= seconds;
            }

            return true;
        }
    }
}


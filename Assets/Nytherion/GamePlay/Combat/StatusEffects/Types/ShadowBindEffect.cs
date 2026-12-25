using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>등장 연출 뒤 이동을 속박하고, 해제 시 남은 연출을 재생합니다.</summary>
    public sealed class ShadowBindEffect : StatusEffect
    {
        public override string EffectId => "ShadowBind";
        public bool IsBinding { get; private set; }
        public bool IsRemoved { get; private set; }
        public float Elapsed => Mathf.Max(0f, Duration - Timer);

        private readonly ShadowBindSkillData data;
        private readonly ObjectPoolManager pool;
        private float openingDuration;
        private EnemyMovementLock movementLock;
        private ShadowBindVFX visual;

        public ShadowBindEffect(ShadowBindSkillData skill, ObjectPoolManager effectPool, int level = 1)
        {
            data = skill;
            pool = effectPool;
            openingDuration = skill.OpeningDuration;
            Duration = openingDuration + Mathf.Max(0.01f, skill.GetBindDuration(level));
        }

        public override void OnApply()
        {
            if (target == null) return;
            if (data.effectPrefab != null)
            {
                GameObject instance = pool != null
                    ? pool.SpawnFromPool(data.effectPrefab.gameObject, target.transform.position, Quaternion.identity, 2)
                    : Object.Instantiate(data.effectPrefab.gameObject, target.transform.position, Quaternion.identity);
                visual = instance.GetComponent<ShadowBindVFX>();
                visual.Begin(data, target, this, pool);
            }
        }

        public override void OnUpdate(float deltaTime)
        {
            if (IsRemoved || IsBinding || Timer <= 0f || Elapsed < openingDuration || target == null || target.isDead) return;
            movementLock = target.GetComponent<EnemyMovementLock>();
            if (movementLock == null) movementLock = target.gameObject.AddComponent<EnemyMovementLock>();
            movementLock.Acquire(this);
            IsBinding = true;
        }

        public override void OnStack(StatusEffect newEffect)
        {
            if (!(newEffect is ShadowBindEffect next)) return;
            // 이미 속박 중이면 등장 연출을 반복하지 않고 유지 시간만 갱신합니다.
            openingDuration = IsBinding ? 0f : next.openingDuration;
            ModifyDuration(openingDuration + Mathf.Max(0.01f, next.Duration - next.openingDuration));
        }

        public override void OnRemove()
        {
            if (IsRemoved) return;
            IsRemoved = true;
            IsBinding = false;
            movementLock?.Release(this);
            if (visual != null) visual.Release();
        }
    }
}

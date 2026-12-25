using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    public sealed class ShadowBindSkill : SkillBase
    {
        private readonly HashSet<EnemyBase> targets = new HashSet<EnemyBase>();
        private readonly List<Collider2D> hits = new List<Collider2D>();

        public override bool CanUse() => base.CanUse() && caster != null && caster.gameObject.activeInHierarchy &&
            skillData is ShadowBindSkillData data && data.effectPrefab != null && data.HasValidFrames && CollectTargets(data) > 0;

        public static bool CanBind(EnemyBase enemy, Vector3 center, float radius)
        {
            return enemy != null && !enemy.isDead && enemy.gameObject.activeInHierarchy &&
                ((Vector2)(enemy.transform.position - center)).sqrMagnitude <= radius * radius &&
                enemy.TryGetComponent(out StatusEffectManager statuses) &&
                statuses.TryGetEffect(out DemonicEffect darkness) && darkness.Timer > 0f;
        }

        private int CollectTargets(ShadowBindSkillData data)
        {
            targets.Clear();
            float radius = Mathf.Max(0f, data.range);
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(data.targetLayers);
            hits.Clear();
            Physics2D.SyncTransforms();
            caster.gameObject.scene.GetPhysicsScene2D().OverlapCircle(caster.position, radius, filter, hits);
            foreach (Collider2D hit in hits)
            {
                EnemyBase enemy = hit != null ? hit.GetComponentInParent<EnemyBase>() : null;
                // 큰 감지 콜라이더가 닿아도 실제 대상 위치가 범위 밖이면 제외합니다.
                if (CanBind(enemy, caster.position, radius)) targets.Add(enemy);
            }
            return targets.Count;
        }

        protected override void Activate()
        {
            ShadowBindSkillData data = (ShadowBindSkillData)skillData;
            CollectTargets(data);
            int level = CurrentSkillLevel;
            foreach (EnemyBase enemy in targets)
            {
                StatusEffectManager statuses = enemy.GetComponent<StatusEffectManager>();
                statuses.ConfigureCombatContext(SkillOwner);
                statuses.ApplyEffect(new ShadowBindEffect(data, SkillOwner != null ? SkillOwner.ObjectPool : null, level));
            }
        }
    }
}

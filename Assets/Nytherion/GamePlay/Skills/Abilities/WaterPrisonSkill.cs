using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    public sealed class WaterPrisonSkill : SkillBase
    {
        private readonly List<Collider2D> hits = new List<Collider2D>();
        private readonly HashSet<StatusEffectManager> targets = new HashSet<StatusEffectManager>();

        public override bool CanUse()
        {
            targets.Clear();
            if (!base.CanUse() || caster == null || !caster.gameObject.activeInHierarchy ||
                !(skillData is WaterPrisonSkillData data) || data.frames == null || data.frames.Length == 0)
                return false;
            foreach (Sprite frame in data.frames)
                if (frame == null) return false;

            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(data.targetLayers);
            Vector2 center = caster.position;
            Physics2D.SyncTransforms();
            caster.gameObject.scene.GetPhysicsScene2D().OverlapCircle(center, data.range, filter, hits);
            foreach (Collider2D hit in hits)
            {
                EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy != null && !enemy.isDead && enemy.BodyRenderer != null &&
                    ((Vector2)enemy.transform.position - center).sqrMagnitude <= data.range * data.range &&
                    enemy.TryGetComponent(out StatusEffectManager statuses))
                    targets.Add(statuses);
            }
            return targets.Count > 0;
        }

        protected override void Activate()
        {
            int level = CurrentSkillLevel;
            foreach (StatusEffectManager statuses in targets)
            {
                statuses.ConfigureCombatContext(SkillOwner);
                statuses.ApplyEffect(new WaterPrisonEffect((WaterPrisonSkillData)skillData, level));
            }
            targets.Clear();
        }
    }
}

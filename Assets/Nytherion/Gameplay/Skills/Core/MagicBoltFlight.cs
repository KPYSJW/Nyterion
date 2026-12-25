using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    // 한 번에 발사된 모든 마탄이 회복 한도를 공유합니다.
    internal sealed class MagicBoltCast
    {
        public readonly MagicBoltBonus Bonus;
        private readonly PlayerSkillManager owner;
        private int remaining;

        public MagicBoltCast(MagicBoltBonus bonus, PlayerSkillManager owner)
        {
            Bonus = bonus;
            this.owner = owner;
            remaining = bonus.manaPerCastCap;
        }

        public void OnHit()
        {
            if (owner == null || remaining <= 0 || Bonus.manaPerHit <= 0) return;
            int amount = Mathf.Min(remaining, Bonus.manaPerHit);
            remaining -= amount;
            owner.RestoreMana(amount);
        }
    }

    internal enum BoltHit { Stop, Pierce, Bounce }

    internal sealed class MagicBoltFlight
    {
        private readonly HashSet<EnemyBase> struck = new HashSet<EnemyBase>();
        private MagicBoltCast cast;
        private int pierces, bounces;
        private bool homing, targetWasAhead;
        private float turnSpeed, delay;
        private Collider2D target;
        private EnemyBase enemy;

        public void Begin(MagicBoltCast source, Vector2 origin, Vector2 direction,
            bool debugHoming = false, float degreesPerSecond = 180f, float straightTime = 0f)
        {
            struck.Clear();
            cast = source;
            pierces = cast.Bonus.pierces;
            bounces = cast.Bonus.bounces;
            homing = cast.Bonus.homing || debugHoming;
            turnSpeed = debugHoming ? Mathf.Max(0f, degreesPerSecond) : 480f;
            delay = debugHoming ? Mathf.Max(0f, straightTime) : 0f;
            target = null;
            enemy = null;
            if (homing) Acquire(origin, direction, 10f);
        }

        private void Acquire(Vector2 origin, Vector2 direction, float radius)
        {
            target = HomingProj.FindClosestEnemy(origin, radius, excluded: struck);
            enemy = target != null ? target.GetComponentInParent<EnemyBase>() : null;
            targetWasAhead = target != null && Vector2.Dot(direction, (Vector2)target.bounds.center - origin) >= 0f;
        }

        public void Steer(Transform body, ref Vector2 direction, float step)
        {
            if (!homing || target == null || step <= 0f) return;
            if (!target.enabled || !target.gameObject.activeInHierarchy || enemy == null ||
                !enemy.isActiveAndEnabled || enemy.isDead)
            {
                Acquire(body.position, direction, 10f);
                if (target == null) return;
            }
            if (delay > 0f) { delay -= step; return; }
            Vector2 desired = target.bounds.center - body.position;
            if (desired.sqrMagnitude < 0.0001f) return;
            bool ahead = Vector2.Dot(direction, desired) >= 0f;
            if (targetWasAhead && !ahead) { target = null; return; }
            targetWasAhead |= ahead;
            float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg,
                Mathf.Atan2(desired.y, desired.x) * Mathf.Rad2Deg, turnSpeed * step);
            body.rotation = Quaternion.Euler(0f, 0f, angle);
            direction = body.right;
        }

        public bool TryHit(EnemyBase victim) => victim.isActiveAndEnabled && !victim.isDead && struck.Add(victim);

        public BoltHit Resolve(Vector2 contact, Transform body, ref Vector2 direction, ref float damage)
        {
            cast.OnHit();
            if (pierces > 0)
            {
                pierces--;
                if (homing) Acquire(contact, direction, 10f);
                return BoltHit.Pierce;
            }
            if (bounces <= 0) return BoltHit.Stop;
            Acquire(contact, direction, 5f);
            if (target == null) return BoltHit.Stop;

            bounces--;
            damage *= 1f - Mathf.Clamp01(cast.Bonus.bounceDamageLoss);
            Vector2 next = (Vector2)target.bounds.center - contact;
            if (next.sqrMagnitude > 0.0001f) direction = next.normalized;
            body.SetPositionAndRotation(new Vector3(contact.x, contact.y, body.position.z),
                Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
            targetWasAhead = true;
            return BoltHit.Bounce;
        }
    }
}

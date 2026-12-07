using UnityEngine;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Dungeon;
using Nytherion.GamePlay.Characters.Enemy;
using System.Collections.Generic;

namespace Nytherion.GamePlay.Combat
{
    public abstract class MeleeWeapon : WeaponBase
    {
        [Header("Melee Settings")]
        [Tooltip("무기의 시각적 표현을 담당하는 스프라이트 렌더러")]

        public Collider2D col;
        private readonly HashSet<IDamageable> hitTargets = new();
        public void Collider(bool value)
        {
            col.enabled = value;
        }
        public virtual void EnableHitbox()
        {
            if (col != null)
            {
                col.enabled = true;
            }
        }

        public virtual void DisableHitbox()
        {
            if (col != null)
            {
                col.enabled = false;
            }
            ResetHitTargets();
        }

         public void ResetHitTargets()
        {
            hitTargets.Clear();
        }
        public void RayCast()
        {
            RaycastHit2D[] hits = Physics2D.CircleCastAll(
               transform.position,
               weaponData.range * EffectSizeMultiplier,
               Vector2.zero);

            foreach (RaycastHit2D hit in hits)
            {
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                
                if (target is DestructibleObstacle obstacle)
                {
                    HitObstacle(obstacle, hit.collider);
                    continue;
                }
                // A pillar has a solid body and an attack trigger; count it once per swing.
                if (target is BossWitchIcePillarHazard pillar &&
                    (!pillar.CanTakeHit || !pillar.IsAttackHitbox(hit.collider) || !hitTargets.Add(pillar))) continue;
                if (target != null)
                {
                    DealAttackDamage(target, weaponData.damage * EffectiveDamageMultiplier,
                        hit.collider.ClosestPoint(transform.position));
                    ApplyStatusEffects(target);
                    if (weaponData != null)
                    {
                        Vector3 hitPoint = (Vector3)hit.point;
                        Vector3 attackDir = (hitPoint - transform.position).normalized;
                        WeaponVFXHelper.PlayHitEffect(weaponData.hitEffectPrefab, hitPoint, direction: attackDir);
                    }
                }
            }

        }

        public virtual void Start()
        {
            DisableHitbox();
            WeaponAniRelay weaponAniRelay=GetComponentInParent<WeaponAniRelay>();
            //if(weaponAniRelay!=null)Debug.Log("가나다라마사바");
            weaponAniRelay.currentWeapon=this;
        }

        private void HitObstacle(DestructibleObstacle obstacle, Collider2D collision)
        {
            if (obstacle.IsBroken || !hitTargets.Add(obstacle)) return;

            // Capture contact before the final hit disables the prop collider.
            Vector2 hitPoint = collision.ClosestPoint(transform.position);
            if (col != null)
            {
                ColliderDistance2D distance = col.Distance(collision);
                if (distance.isValid) hitPoint = distance.pointB;
            }

            obstacle.RegisterHit();
            if (weaponData != null)
            {
                Vector3 attackDirection = ((Vector3)hitPoint - transform.position).normalized;
                WeaponVFXHelper.PlayHitEffect(weaponData.hitEffectPrefab, hitPoint, direction: attackDirection);
            }
        }

         private void OnTriggerEnter2D(Collider2D collision)
        {
            IDamageable target = collision.GetComponentInParent<IDamageable>();
            if (target is DestructibleObstacle obstacle)
            {
                HitObstacle(obstacle, collision);
                return;
            }
            if (!collision.CompareTag("Enemy") || target == null) return;
            
            if (hitTargets.Contains(target)) return;
            hitTargets.Add(target);
            Vector2 hitPoint = collision.ClosestPoint(transform.position);
            if (col != null)
            {
                ColliderDistance2D dist = col.Distance(collision);
                if (dist.isValid) hitPoint = dist.pointB;
            }
            DealAttackDamage(target, weaponData.damage * EffectiveDamageMultiplier, hitPoint);
            ApplyStatusEffects(target);
            if (weaponData != null)
            {
                Vector3 attackDir = ((Vector3)hitPoint - transform.position).normalized;
                WeaponVFXHelper.PlayHitEffect(weaponData.hitEffectPrefab, hitPoint, direction: attackDir);
            }
        }
    }
}

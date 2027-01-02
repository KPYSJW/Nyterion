using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    [RequireComponent(typeof(SpriteRenderer))]
    public class IceShotProjectile : MonoBehaviour
    {
        private const float MaxTrailWaitSeconds = 0.5f;

        [Header("서리 꼬리 설정")]
        [SerializeField] private Texture2D trailTexture;
        [SerializeField, Min(0f)] private float trailParticlesPerUnit = 2.5f;
        [SerializeField, Min(0.01f)] private float trailLifetime = 0.32f;
        [SerializeField, Min(0.01f)] private float trailSize = 0.9f;
        [SerializeField, Min(0f)] private float trailSpread = 0.08f;
        [SerializeField, Min(0f)] private float trailDriftSpeed = 0.18f;
        [SerializeField] private Vector2 trailLocalOffset = new Vector2(-0.3f, 0f);
        [SerializeField] private Color trailColor = new Color(0.8f, 0.95f, 1f, 1f);

        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private readonly FrostParticleTrail frostTrail = new FrostParticleTrail();
        internal SkillAudio Sounds { private get; set; }
        private IceShotSkillData data;
        private SpriteRenderer spriteRenderer;
        private Vector2 direction;
        private float damage, size, flightTime, hitTime, trailWaitTime;
        private bool impacting;
        private bool waitingForTrail;
        private readonly MagicBoltFlight flight = new MagicBoltFlight();

        internal void Begin(MagicBoltCast cast, IceShotSkillData skill, Vector3 origin, Vector2 aim, float castDamage, float castSize,
            bool testHoming = false, float turnSpeed = 180f, float straightTime = 0f)
        {
            data = skill;
            direction = aim.normalized;
            damage = castDamage;
            size = Mathf.Max(0.01f, castSize);
            flightTime = 0f;
            hitTime = 0f;
            trailWaitTime = 0f;
            impacting = false;
            waitingForTrail = false;
            flight.Begin(cast, origin, direction, testHoming, turnSpeed, straightTime);

            // 위치 이동 전에 이전 입자를 먼저 비워 이전 자리에서 새 자리로 줄이 그어지지 않게 합니다.
            frostTrail.Stop(true);

            transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
            transform.localScale = Vector3.one * (size * Mathf.Max(0.01f, data.visualScale));
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.enabled = true;
            spriteRenderer.sprite = data.projectileFrames[0];
            gameObject.SetActive(true);

            if (trailTexture != null)
            {
                frostTrail.EnsureCreated(
                    gameObject,
                    spriteRenderer,
                    trailTexture,
                    trailParticlesPerUnit,
                    trailLifetime,
                    trailSize,
                    trailSpread,
                    trailDriftSpeed,
                    trailLocalOffset,
                    trailColor);
                frostTrail.Play();
            }
        }

        private void Update()
        {
            if (impacting)
            {
                if (waitingForTrail)
                {
                    trailWaitTime += Time.deltaTime;
                    if (!frostTrail.IsAlive || trailWaitTime >= MaxTrailWaitSeconds)
                    {
                        waitingForTrail = false;
                        gameObject.SetActive(false);
                    }
                    return;
                }

                hitTime += Time.deltaTime;
                int frame = Mathf.FloorToInt(hitTime * data.hitFps);
                if (frame >= data.hitFrames.Length)
                {
                    if (frostTrail.IsAlive)
                    {
                        spriteRenderer.enabled = false;
                        waitingForTrail = true;
                        trailWaitTime = 0f;
                    }
                    else
                    {
                        gameObject.SetActive(false);
                    }
                    return;
                }
                spriteRenderer.sprite = data.hitFrames[frame];
                return;
            }
            float step = Mathf.Min(Time.deltaTime, Mathf.Max(0f, data.projectileLifetime - flightTime));
            spriteRenderer.sprite = data.projectileFrames[Mathf.FloorToInt(flightTime * data.projectileFps) % data.projectileFrames.Length];
            flight.Steer(transform, ref direction, step);
            float distance = Mathf.Max(0f, data.speed) * step;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(data.collisionLayers);
            hits.Clear();
            Physics2D.CircleCast(transform.position, data.collisionRadius * size, direction, filter, hits, distance);
            foreach (RaycastHit2D hit in hits)
            {
                if (hit.collider == null || Nytherion.GamePlay.Dungeon.TilemapVisualizer.IsProjectilePassThroughWall(hit.collider)) continue;
                EnemyBase enemy = hit.collider.GetComponentInParent<EnemyBase>();
                if (enemy != null)
                {
                    if (!flight.TryHit(enemy)) continue;
                    if (Sounds != null) Sounds.PlayImpact();
                    ((IDamageable)enemy).TakeDamage(damage);
                    if (!enemy.isDead && enemy.isActiveAndEnabled && enemy.TryGetComponent(out StatusEffectManager status))
                        status.ApplyEffect(new IceEffect(5f));
                    BoltHit result = flight.Resolve(hit.centroid, transform, ref direction, ref damage);
                    if (result == BoltHit.Pierce) continue;
                    if (result == BoltHit.Bounce)
                    {
                        flightTime += step;
                        return;
                    }
                    StartImpact(hit.point);
                    return;
                }
                int layer = hit.collider.gameObject.layer;
                if (layer == LayerMask.NameToLayer("Wall") || layer == LayerMask.NameToLayer("Obstacle"))
                { StartImpact(hit.point); return; }
            }
            transform.position += (Vector3)(direction * distance);
            flightTime += step;
            if (flightTime >= data.projectileLifetime) StartImpact(transform.position);
        }

        private void StartImpact(Vector2 position)
        {
            // 충돌점으로 옮기기 전에 방출을 멈춰 새 입자가 찍히지 않게 하고 기존 입자는 유지합니다.
            frostTrail.Stop(false);

            // 스프라이트의 위쪽을 진행 방향에 맞추고 아래쪽 피벗을 타격 위치에 둡니다.
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            transform.SetPositionAndRotation(new Vector3(position.x, position.y, transform.position.z), Quaternion.Euler(0f, 0f, angle));
            transform.localScale = Vector3.one * (size * Mathf.Max(0.01f, data.hitVisualScale));
            impacting = true;
            waitingForTrail = false;
            hitTime = 0f;
            trailWaitTime = 0f;
            spriteRenderer.enabled = true;
            spriteRenderer.sprite = data.hitFrames[0];
        }

        private void OnDisable()
        {
            frostTrail.Stop(true);
            waitingForTrail = false;
            trailWaitTime = 0f;
        }

        private void OnDestroy()
        {
            frostTrail.Dispose();
        }
    }
}

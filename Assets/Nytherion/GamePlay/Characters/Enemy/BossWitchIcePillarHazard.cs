using System.Collections;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    public sealed class BossWitchIcePillarHazard : MonoBehaviour, IDamageable
    {
        [SerializeField] private SpriteRenderer pillarVisual;
        [SerializeField] private Material warningMaterial;
        [SerializeField, Min(1f)] private float framesPerSecond = 14f;
        [SerializeField, Min(0.1f)] private float hitRadius = 0.85f;
        [SerializeField, Min(0.01f)] private float visualScale = 0.75f;
        [Header("Rise Knockback")]
        [SerializeField, Min(0f)] private float knockbackSpeed = 10f;
        [SerializeField, Min(0.01f)] private float knockbackDuration = 0.25f;
        [SerializeField] private Sprite[] riseSprites;
        [SerializeField] private Sprite standingSprite;
        [SerializeField] private Sprite[] breakSprites;

        [Header("Player Attacks")]
        [SerializeField, Min(1)] private int hitsToBreak = 3;
        [Tooltip("피격과 이동 차단에 함께 사용하는 고정 모양입니다. 이미지와 같은 배율로 확대됩니다.")]
        [SerializeField] private Vector2[] attackHitOutline =
        {
            new Vector2(-0.9f, 0.15f),
            new Vector2(0.85f, 0.23f),
            new Vector2(0.73f, 2.42f),
            new Vector2(0.46f, 2.15f),
            new Vector2(-0.38f, 1f)
        };
        [Header("Hit Flash")]
        [SerializeField] private Color hitColor = Color.red;
        [SerializeField, Min(0f)] private float hitFlashDuration = 0.08f;
        [SerializeField, Range(0f, 1f)] private float hitFlashStrength = 0.9f;
        [SerializeField, Min(0f)] private float hitFlashHoldDuration = 0.03f;

        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static Material sharedHitFlashMaterial;

        private readonly BossWitchTornadoTimeline timeline = new BossWitchTornadoTimeline();
        private readonly Collider2D[] hits = new Collider2D[64];
        private readonly HashSet<int> damaged = new HashSet<int>();
        private EnemyBase owner;
        private float damage;
        private bool initialized;
        private bool rose;
        private bool breaking;
        private float brokenAt;
        private PolygonCollider2D solid;
        private PolygonCollider2D attackHitbox;
        private LineRenderer warning;
        private Coroutine hitFlashCoroutine;
        private MaterialPropertyBlock hitFlashProperties;
        private Material materialBeforeHitFlash;
        private Color originalColor;
        private Color flashColorBeforeHit;
        private float flashAmountBeforeHit;
        private bool hitFlashMaterialApplied;

        public int RemainingHits { get; private set; }
        public bool IsAttackHitbox(Collider2D collider) => collider == attackHitbox;
        public bool CanTakeHit => initialized && !breaking && OwnerAlive &&
            timeline.GetPhase(Time.time) == BossWitchTornadoTimeline.Phase.Active;
        private float BreakDuration => breakSprites != null ? breakSprites.Length / framesPerSecond : 0f;

        public void Initialize(EnemyBase source, float warningSeconds, float duration,
            float damageRadius, float obstacleRadius, float damageAmount, float warningDelay = 0f,
            int sortingOrderOffset = 1)
        {
            owner = source;
            RemainingHits = Mathf.Max(1, hitsToBreak);
            breaking = false;
            rose = false;
            originalColor = pillarVisual.color;
            hitFlashProperties = new MaterialPropertyBlock();
            hitRadius = Mathf.Max(0.1f, damageRadius);
            damage = Mathf.Max(0f, damageAmount);
            timeline.Start(Time.time + Mathf.Max(0f, warningDelay), warningSeconds, duration,
                breakSprites != null ? breakSprites.Length / framesPerSecond : 0f, 1f);
            // Keep the spawn signature compatible; obstacleRadius is now only used by pattern placement.
            GameObject blockerObject = new GameObject("Ice Pillar Blocker");
            blockerObject.transform.SetParent(pillarVisual.transform, false);
            blockerObject.layer = gameObject.layer;
            solid = blockerObject.AddComponent<PolygonCollider2D>();
            solid.isTrigger = false;
            solid.enabled = false;
            solid.pathCount = 1;
            solid.SetPath(0, attackHitOutline);
            // The solid remains PlayerOnlyObstacle; only player attacks target the Enemy-layer trigger.
            GameObject hitboxObject = new GameObject("Ice Pillar Hitbox");
            hitboxObject.transform.SetParent(pillarVisual.transform, false);
            hitboxObject.layer = LayerMask.NameToLayer("Enemy");
            hitboxObject.tag = "Enemy";
            attackHitbox = hitboxObject.AddComponent<PolygonCollider2D>();
            attackHitbox.isTrigger = true;
            attackHitbox.enabled = false;
            attackHitbox.pathCount = 1;
            attackHitbox.SetPath(0, attackHitOutline);
            // PlayerOnlyObstacle collides with the player body, without carving enemy navigation.
            pillarVisual.transform.localScale = Vector3.one * visualScale;
            SpriteRenderer body = owner.GetComponent<SpriteRenderer>();
            if (body != null)
            {
                pillarVisual.sortingLayerID = body.sortingLayerID;
                pillarVisual.sortingOrder = body.sortingOrder + sortingOrderOffset;
            }
            GameObject warningObject = new GameObject("Ice Pillar Warning");
            warningObject.transform.SetParent(transform, false);
            warning = warningObject.AddComponent<LineRenderer>();
            warning.sharedMaterial = warningMaterial;
            warning.useWorldSpace = true;
            warning.loop = true;
            warning.positionCount = 64;
            warning.widthMultiplier = 0.05f;
            warning.startColor = warning.endColor = new Color(0.2f, 0.8f, 1f, 0.95f);
            warning.sortingLayerID = pillarVisual.sortingLayerID;
            warning.sortingOrder = pillarVisual.sortingOrder - 2;
            for (int i = 0; i < 64; i++)
            {
                float a = i * Mathf.PI * 2f / 64;
                warning.SetPosition(i, transform.position + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * hitRadius);
            }
            initialized = true;
            UpdateVisuals();
        }

        private bool OwnerAlive => owner != null && owner.isActiveAndEnabled && !owner.isDead;

        private void Update()
        {
            if (!initialized) return;
            bool finished = breaking ? Time.time >= brokenAt + BreakDuration :
                timeline.GetPhase(Time.time) == BossWitchTornadoTimeline.Phase.Finished;
            if (!OwnerAlive || finished)
            { Cancel(); return; }
            UpdateVisuals();
        }

        private void FixedUpdate()
        {
            if (!initialized) return;
            if (!OwnerAlive) { Cancel(); return; }
            if (!CanTakeHit)
            { DisableBlocker(); return; }
            if (!rose)
            {
                rose = true;
                ApplyRiseDamage();
            }
            EnableBlocker();
            attackHitbox.enabled = true;
        }

        public void TakeDamage(float damageAmount, bool isChain = false)
        {
            if (damageAmount <= 0f || !CanTakeHit) return;
            RemainingHits = Mathf.Max(0, RemainingHits - 1);
            PlayHitFlash();
            if (RemainingHits > 0) return;

            breaking = true;
            brokenAt = Time.time;
            DisableBlocker();
            UpdateVisuals();
        }

        private int Overlaps(float radius)
        {
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(Physics2D.AllLayers);
            filter.useTriggers = true;
            return Physics2D.OverlapCircle(transform.position, radius, filter, hits);
        }

        private void ApplyRiseDamage()
        {
            int count = Overlaps(hitRadius);
            damaged.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = hits[i];
                if (collider == null) continue;
                DecoyDummy dummy = collider.GetComponentInParent<DecoyDummy>();
                PlayerHealth player = dummy == null ? collider.GetComponentInParent<PlayerHealth>() : null;
                if (dummy != null && !dummy.IsAlive) continue;
                if (dummy == null && player == null) continue;
                int id = dummy != null ? dummy.GetInstanceID() : player.GetInstanceID();
                if (!damaged.Add(id)) continue;
                EnemyAttackTarget.TryDamage(collider, damage, collider.ClosestPoint(transform.position));
                if (player != null)
                {
                    PlayerController controller = collider.GetComponentInParent<PlayerController>();
                    if (controller != null)
                    {
                        Vector2 direction = player.transform.position - transform.position;
                        if (direction.sqrMagnitude < 0.0001f && owner != null)
                            direction = player.transform.position - owner.transform.position;
                        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
                        controller.ApplyKnockback(direction.normalized, knockbackSpeed, knockbackDuration);
                    }
                }
            }
        }

        private void EnableBlocker()
        {
            if (solid.enabled) return;
            // Rise damage and knockback are applied first; the pillar becomes solid immediately.
            solid.enabled = true;
        }

        private void DisableBlocker()
        {
            if (solid != null) solid.enabled = false;
            if (attackHitbox != null) attackHitbox.enabled = false;
        }

        private void UpdateVisuals()
        {
            if (breaking)
            {
                warning.enabled = false;
                pillarVisual.enabled = true;
                ShowBreakFrame(Time.time - brokenAt);
                return;
            }
            BossWitchTornadoTimeline.Phase phase = timeline.GetPhase(Time.time);
            bool warningPhase = phase == BossWitchTornadoTimeline.Phase.Warning;
            warning.enabled = warningPhase;
            bool beforeRise = warningPhase || phase == BossWitchTornadoTimeline.Phase.Pending;
            pillarVisual.enabled = !beforeRise;
            if (beforeRise) return;
            if (phase == BossWitchTornadoTimeline.Phase.Active)
            {
                int frame = Mathf.Max(0, Mathf.FloorToInt((Time.time - timeline.ActiveAt) * framesPerSecond));
                pillarVisual.sprite = riseSprites != null && frame < riseSprites.Length ? riseSprites[frame] : standingSprite;
            }
            else
            {
                DisableBlocker();
                ShowBreakFrame(Time.time - timeline.ExpiresAt);
            }
        }

        private void ShowBreakFrame(float elapsed)
        {
            int frame = Mathf.Max(0, Mathf.FloorToInt(elapsed * framesPerSecond));
            if (breakSprites != null && breakSprites.Length > 0)
                pillarVisual.sprite = breakSprites[Mathf.Min(frame, breakSprites.Length - 1)];
        }

        private void PlayHitFlash()
        {
            StopHitFlash();
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            Shader shader = Shader.Find("Custom/SpriteFlash");
            if (shader != null)
            {
                if (sharedHitFlashMaterial == null || sharedHitFlashMaterial.shader != shader)
                    sharedHitFlashMaterial = new Material(shader)
                    {
                        name = "Shared Ice Pillar Hit Flash",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                materialBeforeHitFlash = pillarVisual.sharedMaterial;
                pillarVisual.GetPropertyBlock(hitFlashProperties);
                flashColorBeforeHit = hitFlashProperties.GetColor(FlashColorId);
                flashAmountBeforeHit = hitFlashProperties.GetFloat(FlashAmountId);
                pillarVisual.sharedMaterial = sharedHitFlashMaterial;
                hitFlashMaterialApplied = true;
            }

            float duration = Mathf.Max(0f, hitFlashDuration);
            float hold = Mathf.Min(duration, Mathf.Max(0f, hitFlashHoldDuration));
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float progress = elapsed <= hold ? 0f : (elapsed - hold) / Mathf.Max(0.0001f, duration - hold);
                float amount = Mathf.Clamp01(hitFlashStrength) * (1f - Mathf.SmoothStep(0f, 1f, progress));
                if (hitFlashMaterialApplied)
                {
                    // Preserve animation texture changes while updating only the flash properties.
                    pillarVisual.GetPropertyBlock(hitFlashProperties);
                    hitFlashProperties.SetColor(FlashColorId, hitColor);
                    hitFlashProperties.SetFloat(FlashAmountId, amount);
                    pillarVisual.SetPropertyBlock(hitFlashProperties);
                }
                else
                {
                    Color tint = Color.Lerp(originalColor, hitColor, amount);
                    tint.a = originalColor.a;
                    pillarVisual.color = tint;
                }
                yield return null;
                elapsed += Time.deltaTime;
            }
            RestoreHitFlash();
            hitFlashCoroutine = null;
        }

        private void StopHitFlash()
        {
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = null;
            RestoreHitFlash();
        }

        private void RestoreHitFlash()
        {
            if (pillarVisual == null) return;
            if (hitFlashMaterialApplied)
            {
                pillarVisual.sharedMaterial = materialBeforeHitFlash;
                pillarVisual.GetPropertyBlock(hitFlashProperties);
                hitFlashProperties.SetColor(FlashColorId, flashColorBeforeHit);
                hitFlashProperties.SetFloat(FlashAmountId, flashAmountBeforeHit);
                pillarVisual.SetPropertyBlock(hitFlashProperties);
                materialBeforeHitFlash = null;
                hitFlashMaterialApplied = false;
            }
            if (initialized) pillarVisual.color = originalColor;
        }

        public void Cancel()
        {
            StopHitFlash();
            initialized = false;
            DisableBlocker();
            if (warning != null) warning.enabled = false;
            if (pillarVisual != null) pillarVisual.enabled = false;
            Destroy(gameObject);
        }

        private void OnDisable()
        {
            DisableBlocker();
            StopHitFlash();
        }

        private void OnDrawGizmosSelected()
        {
            Color color = Gizmos.color;
            Matrix4x4 matrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = Color.red;
            Vector3 previous = transform.position + Vector3.right * hitRadius;
            for (int i = 1; i <= 64; i++)
            {
                float angle = i * Mathf.PI * 2f / 64;
                Vector3 next = transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * hitRadius;
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
            if (pillarVisual != null && attackHitOutline != null && attackHitOutline.Length >= 3)
            {
                Gizmos.color = Color.green;
                Transform visual = pillarVisual.transform;
                Gizmos.matrix = initialized ? visual.localToWorldMatrix :
                    visual.parent.localToWorldMatrix * Matrix4x4.TRS(
                        visual.localPosition, visual.localRotation, Vector3.one * visualScale);
                for (int i = 0; i < attackHitOutline.Length; i++)
                    Gizmos.DrawLine(attackHitOutline[i], attackHitOutline[(i + 1) % attackHitOutline.Length]);
            }
            Gizmos.color = color;
            Gizmos.matrix = matrix;
        }
    }
}

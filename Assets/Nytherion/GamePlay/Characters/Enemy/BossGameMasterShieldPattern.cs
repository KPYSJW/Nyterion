using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent]
    public sealed class BossGameMasterShieldPattern : MonoBehaviour, IBossGameMasterPattern
    {
        [Header("Shield Counter / 보호막 반격")]
        [SerializeField, Min(0.1f)] private float shieldDuration = 6f;
        [SerializeField, Range(0f, 1f)] private float damageReduction = 0.5f;
        [SerializeField, Min(0.01f)] private float damagePerProjectile = 1f;
        [SerializeField, Range(0f, 180f)] private float spreadAngle = 60f;
        [SerializeField] private Vector2 centerOffset = new Vector2(0f, 1.8f);
        [SerializeField, Min(0.1f)] private float shieldScale = 2.5f;
        [Tooltip("이미지의 투명 여백을 제외한 원형 피격 반경 비율입니다.")]
        [SerializeField, Range(0.1f, 1f)] private float shieldHitRadiusRatio = 0.92f;
        [SerializeField, Min(1f)] private float shieldFramesPerSecond = 24f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 7f;
        [SerializeField, Min(0.1f)] private float projectileScale = 1.5f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.12f;
        [SerializeField, Min(0f)] private float projectileDamage = 1f;
        [SerializeField, Min(0.1f)] private float projectileLifetime = 7f;
        [SerializeField, Min(1f)] private float projectileFramesPerSecond = 16f;
        [SerializeField] private LayerMask wallLayers = (1 << 9) | (1 << 11);
        [Header("Visuals / 이미지")]
        [SerializeField] private Sprite[] shieldFrames, projectileFrames;
        [SerializeField] private Sprite[] shieldRaiseFrames, shieldBreakFrames, shieldHitFrames;
        [SerializeField] private Material effectMaterial;
        private BossGameMasterEnemy owner;
        private EnemyAIController ai;
        private SpriteRenderer shield;
        private GameObject root;
        private CapsuleCollider2D hitBody, movementBlocker;
        private Vector2 savedBodySize, savedBodyOffset;
        private CapsuleDirection2D savedBodyDirection;
        private bool bodySwitched, savedBodyTrigger;
        private int projectileSortingOrder, shieldHitSortingOrder;
        private readonly List<BossGameMasterHomingProjectile> projectiles = new List<BossGameMasterHomingProjectile>();
        private float beganAt;
        private double damageRemainder;
        private sealed class CounterVolley
        {
            public Vector2 HitDirection;
            public double Remaining;
        }
        private readonly Queue<CounterVolley> pendingVolleys = new();
        private sealed class ShieldHitVisual
        {
            public SpriteRenderer Renderer;
            public float BeganAt;
        }
        private readonly List<ShieldHitVisual> hitVisuals = new();
        private float ShieldBreakDuration => shieldBreakFrames != null ?
            shieldBreakFrames.Length / Mathf.Max(1f, shieldFramesPerSecond) : 0f;
        public BossGameMasterPatternType PatternType => BossGameMasterPatternType.ShieldCounter;
        public bool HasStarted => root != null;
        public bool IsShieldActive => root != null && isActiveAndEnabled && owner != null && owner.isActiveAndEnabled &&
            !owner.isDead && !owner.IsUpgrading && Time.time - beganAt < Mathf.Max(0.1f, shieldDuration);

        public bool CanStart()
        {
            if (owner == null) owner = GetComponent<BossGameMasterEnemy>();
            if (ai == null) ai = GetComponent<EnemyAIController>();
            if (!isActiveAndEnabled || owner == null || owner.isDead || owner.IsUpgrading || ai == null ||
                ai.CurrentTarget == null || effectMaterial == null || shieldFrames == null || shieldFrames.Length == 0 ||
                projectileFrames == null || projectileFrames.Length == 0 ||
                shieldRaiseFrames == null || shieldRaiseFrames.Length == 0 ||
                shieldBreakFrames == null || shieldBreakFrames.Length == 0 ||
                shieldHitFrames == null || shieldHitFrames.Length == 0) return false;
            foreach (Sprite frame in shieldFrames) if (frame == null) return false;
            foreach (Sprite frame in projectileFrames) if (frame == null) return false;
            foreach (Sprite frame in shieldRaiseFrames) if (frame == null) return false;
            foreach (Sprite frame in shieldBreakFrames) if (frame == null) return false;
            foreach (Sprite frame in shieldHitFrames) if (frame == null) return false;
            return true;
        }

        public void Begin()
        {
            Clear();
            if (!CanStart()) return;
            beganAt = Time.time;
            root = new GameObject("GameMaster Shield Counter");
            GameObject bubble = new GameObject("Shield");
            bubble.transform.SetParent(root.transform, false);
            shield = bubble.AddComponent<SpriteRenderer>();
            shield.sharedMaterial = effectMaterial;
            shield.sprite = shieldRaiseFrames[0];
            SpriteRenderer body = GetComponent<SpriteRenderer>();
            shield.sortingLayerID = body != null ? body.sortingLayerID : 0;
            shield.sortingOrder = body != null ? body.sortingOrder - 1 : 19;
            shieldHitSortingOrder = Mathf.Max(shield.sortingOrder, body != null ? body.sortingOrder : 0) + 1;
            projectileSortingOrder = body != null ? body.sortingOrder + 6 : 26;
            SwitchToShieldHitBody();
            UpdateShield();
        }

        private void SwitchToShieldHitBody()
        {
            hitBody = GetComponent<CapsuleCollider2D>();
            if (hitBody == null || !hitBody.enabled) return;
            savedBodySize = hitBody.size;
            savedBodyOffset = hitBody.offset;
            savedBodyDirection = hitBody.direction;
            savedBodyTrigger = hitBody.isTrigger;
            bodySwitched = true;
            // A separate physical body has no damageable ancestor; only the root shield receives attacks.
            GameObject blocker = new GameObject("GameMaster Movement Body");
            blocker.transform.SetParent(root.transform, false);
            blocker.layer = LayerMask.NameToLayer("PlayerOnlyObstacle");
            Rigidbody2D rigidbody = blocker.AddComponent<Rigidbody2D>();
            rigidbody.bodyType = RigidbodyType2D.Kinematic;
            rigidbody.gravityScale = 0f;
            movementBlocker = blocker.AddComponent<CapsuleCollider2D>();
            movementBlocker.size = savedBodySize;
            movementBlocker.offset = savedBodyOffset;
            movementBlocker.direction = savedBodyDirection;
            movementBlocker.isTrigger = savedBodyTrigger;
            movementBlocker.sharedMaterial = hitBody.sharedMaterial;
            hitBody.isTrigger = true;
        }

        private void UpdateHitBody()
        {
            if (!bodySwitched) return;
            if (!IsShieldActive) { RestoreHitBody(); return; }
            Vector3 scale = transform.lossyScale;
            float diameter = ShieldHitDiameter;
            hitBody.size = new Vector2(diameter / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                diameter / Mathf.Max(0.001f, Mathf.Abs(scale.y)));
            hitBody.offset = centerOffset;
            if (movementBlocker != null)
            {
                movementBlocker.transform.SetPositionAndRotation(transform.position, transform.rotation);
                movementBlocker.transform.localScale = scale;
            }
        }

        private void RestoreHitBody()
        {
            if (!bodySwitched) return;
            if (hitBody != null)
            {
                hitBody.size = savedBodySize;
                hitBody.offset = savedBodyOffset;
                hitBody.direction = savedBodyDirection;
                hitBody.isTrigger = savedBodyTrigger;
            }
            if (movementBlocker != null)
            {
                movementBlocker.gameObject.SetActive(false);
                Destroy(movementBlocker.gameObject);
            }
            movementBlocker = null;
            bodySwitched = false;
        }

        // Keep collision size fixed while the raise and break images change.
        private float ShieldHitDiameter => Mathf.Min(shieldFrames[0].bounds.size.x, shieldFrames[0].bounds.size.y) *
            Mathf.Max(0.1f, shieldScale) * Mathf.Clamp(shieldHitRadiusRatio, 0.1f, 1f);

        // Called after critical/status multipliers, before the shared damage event and health subtraction.
        public float ReceiveDamage(float amount, Vector2? hitPoint = null)
        {
            if (!IsShieldActive || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return amount;
            Vector2 center = transform.TransformPoint(centerOffset);
            Vector2 hitDirection = hitPoint.HasValue ? (hitPoint.Value - center).normalized : Vector2.zero;
            PlayShieldHit(hitDirection);
            damageRemainder += amount;
            double threshold = Mathf.Max(0.01f, damagePerProjectile);
            double count = System.Math.Floor((damageRemainder + threshold * 0.000001) / threshold);
            if (count > 0)
            {
                pendingVolleys.Enqueue(new CounterVolley { HitDirection = hitDirection, Remaining = count });
                damageRemainder = System.Math.Max(0d, damageRemainder - count * threshold);
            }
            return amount * (1f - Mathf.Clamp01(damageReduction));
        }

        private void UpdateShield()
        {
            if (shield == null) return;
            shield.transform.position = transform.TransformPoint(centerOffset);
            shield.transform.localScale = Vector3.one * Mathf.Max(0.1f, shieldScale);
            float elapsed = Mathf.Max(0f, Time.time - beganAt);
            float fps = Mathf.Max(1f, shieldFramesPerSecond);
            if (IsShieldActive)
            {
                shield.enabled = true;
                int raiseFrame = Mathf.FloorToInt(elapsed * fps);
                if (raiseFrame < shieldRaiseFrames.Length) shield.sprite = shieldRaiseFrames[raiseFrame];
                else
                {
                    float loopElapsed = Mathf.Max(0f, elapsed - shieldRaiseFrames.Length / fps);
                    shield.sprite = shieldFrames[Mathf.FloorToInt(loopElapsed * fps) % shieldFrames.Length];
                }
            }
            else
            {
                int breakFrame = Mathf.FloorToInt((elapsed - Mathf.Max(0.1f, shieldDuration)) * fps);
                shield.enabled = breakFrame >= 0 && breakFrame < shieldBreakFrames.Length;
                if (shield.enabled) shield.sprite = shieldBreakFrames[breakFrame];
            }
            UpdateShieldHits();
            UpdateHitBody();
        }

        private void PlayShieldHit(Vector2 hitDirection)
        {
            if (hitDirection.sqrMagnitude < 0.0001f && ai != null && ai.CurrentTarget != null)
                hitDirection = (Vector2)(ai.CurrentTarget.position - transform.TransformPoint(centerOffset));
            if (hitDirection.sqrMagnitude < 0.0001f) hitDirection = Vector2.right;
            ShieldHitVisual effect = hitVisuals.Find(item => !item.Renderer.enabled);
            if (effect == null)
            {
                GameObject node = new GameObject("Shield Hit Overlay");
                node.transform.SetParent(shield.transform, false);
                SpriteRenderer renderer = node.AddComponent<SpriteRenderer>();
                renderer.sharedMaterial = effectMaterial;
                renderer.sortingLayerID = shield.sortingLayerID;
                renderer.sortingOrder = shieldHitSortingOrder + hitVisuals.Count;
                effect = new ShieldHitVisual { Renderer = renderer };
                hitVisuals.Add(effect);
            }
            // Source impact is in the upper-right quadrant (+45 degrees from the center).
            float rotation = Mathf.Atan2(hitDirection.y, hitDirection.x) * Mathf.Rad2Deg - 45f;
            effect.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            effect.BeganAt = Time.time;
            effect.Renderer.sprite = shieldHitFrames[0];
            effect.Renderer.enabled = true;
        }

        private void UpdateShieldHits()
        {
            foreach (ShieldHitVisual effect in hitVisuals)
            {
                if (!effect.Renderer.enabled) continue;
                int frame = Mathf.Max(0, Mathf.FloorToInt((Time.time - effect.BeganAt) * Mathf.Max(1f, shieldFramesPerSecond)));
                if (frame >= shieldHitFrames.Length) effect.Renderer.enabled = false;
                else effect.Renderer.sprite = shieldHitFrames[frame];
            }
        }

        private void FireCounter(Vector2 hitDirection)
        {
            Vector3 origin = transform.TransformPoint(centerOffset);
            if (hitDirection.sqrMagnitude < 0.0001f)
                hitDirection = ((Vector2)(ai.CurrentTarget.position - origin)).normalized;
            if (hitDirection.sqrMagnitude < 0.0001f) hitDirection = Vector2.right;
            origin += (Vector3)(hitDirection * (ShieldHitDiameter * 0.5f));
            Vector2 aim = ai.CurrentTarget.position - origin;
            float angle = (Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + Random.Range(-spreadAngle * 0.5f, spreadAngle * 0.5f)) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            GameObject node = new GameObject("Shield Counter Projectile");
            node.layer = 2;
            node.transform.SetParent(root.transform, false);
            node.transform.position = origin;
            BossGameMasterHomingProjectile shot = node.AddComponent<BossGameMasterHomingProjectile>();
            shot.Initialize(owner, ai, projectileSpeed, 0f, 0f, projectileLifetime, projectileScale, hitRadius, projectileDamage,
                projectileFramesPerSecond, 0f, wallLayers, projectileFrames, effectMaterial, shield.sortingLayerID, projectileSortingOrder);
            shot.FireInDirection(direction);
            projectiles.Add(shot);
        }

        public bool Tick()
        {
            if (root == null || owner == null || !owner.isActiveAndEnabled || owner.isDead || owner.IsUpgrading) { Clear(); return true; }
            UpdateShield();
            // Spread only exceptionally large hit bursts across frames; never discard earned counter shots.
            if (ai != null && ai.CurrentTarget != null)
                for (int i = 0; i < 16 && pendingVolleys.Count > 0; i++)
                {
                    CounterVolley volley = pendingVolleys.Peek();
                    FireCounter(volley.HitDirection);
                    if (--volley.Remaining < 1d) pendingVolleys.Dequeue();
                }
            projectiles.RemoveAll(shot => shot == null || shot.IsFinished);
            bool playingShieldVisual = Time.time - beganAt < Mathf.Max(0.1f, shieldDuration) + ShieldBreakDuration;
            if (playingShieldVisual || pendingVolleys.Count > 0 || projectiles.Count > 0 ||
                hitVisuals.Exists(item => item.Renderer.enabled)) return false;
            Clear();
            return true;
        }

        private void LateUpdate()
        {
            if (root != null && owner != null) UpdateShield();
        }

        private void FixedUpdate()
        {
            if (root != null && owner != null) UpdateShield();
        }

        public void Clear()
        {
            RestoreHitBody();
            foreach (BossGameMasterHomingProjectile shot in projectiles) if (shot != null) shot.Cancel();
            projectiles.Clear();
            if (root != null) { root.SetActive(false); Destroy(root); }
            root = null; shield = null;
            hitVisuals.Clear();
            damageRemainder = 0d;
            pendingVolleys.Clear();
        }

        private void OnDisable() => Clear();
    }
}

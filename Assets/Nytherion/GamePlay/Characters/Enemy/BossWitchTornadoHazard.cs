using System.Collections.Generic;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    public sealed class BossWitchTornadoHazard : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer tornadoVisual;
        [Tooltip("토네이도 배치 간격 계산에 사용하는 반경입니다. 피해 판정은 고정 사다리꼴을 사용합니다.")]
        [SerializeField, Min(0.1f)] private float hitRadius = 1.55f;
        [Header("Fixed Trapezoid Hit Area")]
        [SerializeField, Min(0.1f)] private float hitBottomWidth = 1.1f;
        [SerializeField, Min(0.1f)] private float hitTopWidth = 2.5f;
        [SerializeField, Min(0.1f)] private float hitHeight = 2.6f;
        [SerializeField] private float hitBottomOffset = 0.1f;
        [Tooltip("이미지와 사다리꼴 피해 판정 크기를 함께 조절합니다.")]
        [SerializeField, Min(0.01f)] private float visualScale = 1f;
        [SerializeField, Min(1f)] private float framesPerSecond = 14f;
        [SerializeField] private Sprite[] spawnSprites;
        [SerializeField] private Sprite[] loopSprites;
        [SerializeField] private Sprite[] dissipateSprites;

        private readonly BossWitchTornadoTimeline timeline = new BossWitchTornadoTimeline();
        private readonly Collider2D[] hits = new Collider2D[64];
        private readonly HashSet<int> damagedTargets = new HashSet<int>();
        private PolygonCollider2D hitArea;
        private LineRenderer warningRing;
        private EnemyBase owner;
        private float damage;
        private bool initialized;
        public float Radius => hitRadius;

        public void Initialize(EnemyBase source, float radius, float warningDuration,
            float duration, float tickInterval, float damagePerTick, float warningDelay = 0f)
        {
            owner = source;
            hitRadius = Mathf.Max(0.1f, radius);
            damage = Mathf.Max(0f, damagePerTick);
            float dissipateDuration = dissipateSprites != null ? dissipateSprites.Length / framesPerSecond : 0f;
            timeline.Start(Time.time + Mathf.Max(0f, warningDelay), warningDuration, duration, dissipateDuration, tickInterval);
            if (tornadoVisual != null)
            {
                tornadoVisual.transform.localScale = Vector3.one * visualScale;
                SpriteRenderer body = owner != null ? owner.GetComponent<SpriteRenderer>() : null;
                if (body != null)
                {
                    tornadoVisual.sortingLayerID = body.sortingLayerID;
                    tornadoVisual.sortingOrder = body.sortingOrder + 1;
                }
            }
            BuildHitArea();
            BuildWarningRing();
            initialized = true;
            UpdateVisuals();
        }

        private bool OwnerAlive => owner != null && owner.isActiveAndEnabled && !owner.isDead;

        private void Update()
        {
            if (!initialized) return;
            if (!OwnerAlive || timeline.GetPhase(Time.time) == BossWitchTornadoTimeline.Phase.Finished)
            {
                Cancel();
                return;
            }
            UpdateVisuals();
        }

        private void FixedUpdate()
        {
            if (!initialized || hitArea == null) return;
            if (!OwnerAlive) { Cancel(); return; }
            if (!timeline.TryDamageTick(Time.time)) return;
            ContactFilter2D filter = new ContactFilter2D();
            filter.SetLayerMask(Physics2D.AllLayers);
            filter.useTriggers = true;
            // Query only during damage ticks so the shape cannot generate trigger events.
            hitArea.enabled = true;
            int count;
            try
            {
                Physics2D.SyncTransforms();
                count = hitArea.OverlapCollider(filter, hits);
            }
            finally
            {
                hitArea.enabled = false;
            }
            damagedTargets.Clear();
            for (int i = 0; i < count; i++)
            {
                Collider2D collider = hits[i];
                if (collider == null) continue;
                DecoyDummy dummy = collider.GetComponentInParent<DecoyDummy>();
                PlayerHealth player = dummy == null ? collider.GetComponentInParent<PlayerHealth>() : null;
                if (dummy != null && !dummy.IsAlive) continue;
                if (dummy == null && player == null) continue;
                int id = dummy != null ? dummy.GetInstanceID() : player.GetInstanceID();
                if (damagedTargets.Add(id))
                    EnemyAttackTarget.TryDamage(collider, damage, collider.ClosestPoint(transform.position));
            }
        }

        private void UpdateVisuals()
        {
            BossWitchTornadoTimeline.Phase phase = timeline.GetPhase(Time.time);
            bool warning = phase == BossWitchTornadoTimeline.Phase.Warning;
            bool active = phase == BossWitchTornadoTimeline.Phase.Active;
            if (warningRing != null) warningRing.enabled = warning;
            if (tornadoVisual == null) return;
            // Preserve the preparation delay before playing the full growth sequence.
            if (warning || phase == BossWitchTornadoTimeline.Phase.Pending)
            {
                tornadoVisual.enabled = false;
                return;
            }
            tornadoVisual.enabled = true;
            tornadoVisual.color = Color.white;
            if (active)
            {
                float elapsed = Time.time - timeline.ActiveAt;
                float spawnDuration = spawnSprites != null ? spawnSprites.Length / framesPerSecond : 0f;
                if (elapsed < spawnDuration) ShowFrame(spawnSprites, elapsed, false);
                else ShowFrame(loopSprites, elapsed - spawnDuration, true);
            }
            else ShowFrame(dissipateSprites, Time.time - timeline.ExpiresAt, false);
        }

        private void ShowFrame(Sprite[] sprites, float elapsed, bool loop)
        {
            if (sprites == null || sprites.Length == 0) { tornadoVisual.enabled = false; return; }
            int index = Mathf.Max(0, Mathf.FloorToInt(elapsed * framesPerSecond));
            tornadoVisual.sprite = sprites[loop ? index % sprites.Length : Mathf.Min(index, sprites.Length - 1)];
        }

        private Vector2[] GetHitOutline()
        {
            float bottomHalfWidth = Mathf.Max(0.1f, hitBottomWidth) * 0.5f;
            float topHalfWidth = Mathf.Max(0.1f, hitTopWidth) * 0.5f;
            float top = hitBottomOffset + Mathf.Max(0.1f, hitHeight);
            return new[]
            {
                new Vector2(-bottomHalfWidth, hitBottomOffset),
                new Vector2(bottomHalfWidth, hitBottomOffset),
                new Vector2(topHalfWidth, top),
                new Vector2(-topHalfWidth, top)
            };
        }

        private void BuildHitArea()
        {
            if (tornadoVisual == null) return;
            hitArea = tornadoVisual.gameObject.AddComponent<PolygonCollider2D>();
            hitArea.enabled = false;
            hitArea.isTrigger = true;
            hitArea.pathCount = 1;
            hitArea.SetPath(0, GetHitOutline());
        }

        private void BuildWarningRing()
        {
            if (tornadoVisual == null) return;
            const int segments = 64;
            GameObject ringObject = new GameObject("Tornado Base Warning");
            ringObject.transform.SetParent(tornadoVisual.transform, false);
            warningRing = ringObject.AddComponent<LineRenderer>();
            warningRing.enabled = false;
            warningRing.sharedMaterial = tornadoVisual.sharedMaterial;
            warningRing.useWorldSpace = false;
            warningRing.loop = true;
            warningRing.widthMultiplier = 0.04f;
            warningRing.startColor = warningRing.endColor = new Color(1f, 0.2f, 0.05f, 0.95f);
            warningRing.sortingLayerID = tornadoVisual.sortingLayerID;
            warningRing.sortingOrder = tornadoVisual.sortingOrder - 1;
            warningRing.positionCount = segments;
            // Match the base width and inherit the visual's scale; this is not the damage shape.
            float radius = Mathf.Max(0.1f, hitBottomWidth) * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                warningRing.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
        }

        public void Cancel()
        {
            initialized = false;
            if (tornadoVisual != null) tornadoVisual.enabled = false;
            if (hitArea != null) hitArea.enabled = false;
            if (warningRing != null) warningRing.enabled = false;
            Destroy(gameObject);
        }

        private void OnDrawGizmosSelected()
        {
            if (tornadoVisual == null) return;
            Color previous = Gizmos.color;
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Gizmos.matrix = tornadoVisual.transform.localToWorldMatrix *
                Matrix4x4.Scale(Vector3.one * (initialized ? 1f : visualScale));
            Gizmos.color = Color.red;
            Vector2[] outline = GetHitOutline();
            for (int i = 0; i < outline.Length; i++)
                Gizmos.DrawLine(outline[i], outline[(i + 1) % outline.Length]);
            Gizmos.color = previous;
            Gizmos.matrix = previousMatrix;
        }
    }
}

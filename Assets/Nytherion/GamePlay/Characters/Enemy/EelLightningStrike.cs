using System.Collections.Generic;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent]
    public sealed class EelLightningStrike : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer strikeVisual;
        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(1f)] private float framesPerSecond = 20f;
        [SerializeField, Min(0.01f)] private float hitRadius = 0.6f;
        [SerializeField, Min(0f)] private float warningDuration = 0.6f;
        [SerializeField] private Material warningMaterial;
        private float elapsed;
        private bool initialized;
        private bool struck;
        private EnemyBase source;
        private Vector2 impactCenter;
        private float impactDamage;
        private float impactDelay;
        private float warningDelay;
        private GameObject warningObject;
        private Mesh warningMesh;

        public void Initialize(EnemyBase owner, Vector3 hitCenter, float damage, float additionalWarningDelay = 0f)
        {
            // Guard against a second Initialize applying damage again to the same strike.
            if (initialized) return;
            initialized = true;
            if (strikeVisual == null) strikeVisual = GetComponent<SpriteRenderer>();
            if (owner == null || owner.isDead || !owner.isActiveAndEnabled ||
                strikeVisual == null || frames == null || frames.Length == 0)
            {
                Destroy(gameObject);
                return;
            }
            elapsed = 0f;
            source = owner;
            // The bolt, warning circle and damage circle share this fixed ground position.
            impactCenter = hitCenter;
            impactDamage = Mathf.Max(0f, damage);
            warningDelay = Mathf.Max(0f, additionalWarningDelay);
            impactDelay = warningDelay + Mathf.Max(0f, warningDuration);
            strikeVisual.sprite = frames[0];
            strikeVisual.enabled = false;
            if (owner.BodyRenderer != null) strikeVisual.sortingLayerID = owner.BodyRenderer.sortingLayerID;
            BuildWarning();
            warningObject.SetActive(warningDelay <= 0f);
            if (impactDelay <= 0f) BeginImpact();
        }

        private void BuildWarning()
        {
            const int segments = 64;
            float radius = Mathf.Max(0.01f, hitRadius);
            warningObject = new GameObject("Eel Lightning Warning");
            warningObject.transform.SetParent(transform, false);
            LineRenderer ring = warningObject.AddComponent<LineRenderer>();
            ring.sharedMaterial = warningMaterial;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = segments;
            ring.widthMultiplier = 0.04f;
            ring.startColor = ring.endColor = new Color(1f, 0.25f, 0.15f, 0.95f);
            ring.sortingLayerID = strikeVisual.sortingLayerID;
            ring.sortingOrder = -1;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(warningObject.transform, false);
            MeshFilter filter = fill.AddComponent<MeshFilter>();
            MeshRenderer renderer = fill.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = warningMaterial;
            renderer.sortingLayerID = ring.sortingLayerID;
            renderer.sortingOrder = ring.sortingOrder - 1;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", new Color(1f, 0.15f, 0.05f, 0.2f));
            renderer.SetPropertyBlock(properties);
            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            var colors = new Color[segments + 1];
            var uv = new Vector2[segments + 1];
            colors[0] = Color.white;
            uv[0] = Vector2.one * 0.5f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector3 point = direction * radius;
                ring.SetPosition(i, point);
                vertices[i + 1] = point;
                colors[i + 1] = Color.white;
                uv[i + 1] = direction * 0.5f + uv[0];
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % segments + 1;
            }
            warningMesh = new Mesh { name = "Eel Lightning Warning Fill" };
            warningMesh.vertices = vertices;
            warningMesh.colors = colors;
            warningMesh.uv = uv;
            warningMesh.triangles = triangles;
            warningMesh.RecalculateBounds();
            filter.sharedMesh = warningMesh;
        }

        private void BeginImpact()
        {
            if (struck) return;
            struck = true;
            elapsed = 0f;
            if (warningObject != null) warningObject.SetActive(false);
            strikeVisual.enabled = true;
            strikeVisual.sprite = frames[0];

            // Resolve the entire impact once. Multiple colliders on one target count as one hit.
            Physics2D.SyncTransforms();
            Collider2D[] hits = Physics2D.OverlapCircleAll(impactCenter, Mathf.Max(0.01f, hitRadius));
            var damaged = new HashSet<int>();
            foreach (Collider2D hit in hits)
            {
                DecoyDummy dummy = hit.GetComponentInParent<DecoyDummy>();
                PlayerHealth player = dummy == null ? hit.GetComponentInParent<PlayerHealth>() : null;
                var crystal = hit.GetComponentInParent<Nytherion.GamePlay.Dungeon.CrystalDefenseEncounter>();
                if (dummy != null && !dummy.IsAlive) continue;
                if (dummy == null && player == null && (crystal == null || !crystal.IsDefending)) continue;
                int id = crystal != null ? crystal.GetInstanceID() :
                    dummy != null ? dummy.GetInstanceID() : player.GetInstanceID();
                if (damaged.Add(id))
                    EnemyAttackTarget.TryDamage(hit, impactDamage, hit.ClosestPoint(impactCenter));
            }
        }

        private void Update()
        {
            if (!initialized) return;
            if (source == null || source.isDead || !source.isActiveAndEnabled)
            {
                Destroy(gameObject);
                return;
            }
            elapsed += Time.deltaTime;
            if (!struck)
            {
                if (elapsed >= warningDelay && warningObject != null && !warningObject.activeSelf)
                    warningObject.SetActive(true);
                if (elapsed >= impactDelay) BeginImpact();
                return;
            }
            int frame = Mathf.FloorToInt(elapsed * Mathf.Max(1f, framesPerSecond));
            if (frames == null || frame >= frames.Length) { Destroy(gameObject); return; }
            if (strikeVisual != null) strikeVisual.sprite = frames[frame];
        }

        private void OnDestroy()
        {
            if (warningMesh != null) Destroy(warningMesh);
        }
    }
}

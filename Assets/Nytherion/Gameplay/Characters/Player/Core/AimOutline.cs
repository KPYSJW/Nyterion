using System.Collections.Generic;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Player
{
    internal sealed class AimOutline
    {
        private static readonly Vector3[] Offsets = { Vector3.left, Vector3.right, Vector3.up, Vector3.down };
        private static readonly int OutlineEnabled = Shader.PropertyToID("_OutlineEnabled");
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
        private readonly SpriteRenderer[] edges = new SpriteRenderer[4];
        private MaterialPropertyBlock properties;
        private Material silhouette;
        private GameObject root;

        public void Update(EnemyBase target)
        {
            SpriteRenderer body = target != null ? target.BodyRenderer : null;
            if (body == null || !body.enabled || !body.gameObject.activeInHierarchy ||
                !body.isVisible || body.sprite == null || body.color.a <= 0f ||
                HasPatternOutline(body) || !EnsureRenderers())
            {
                Hide();
                return;
            }

            // 원본 머티리얼과 피격 효과는 그대로 두고 몸체 뒤에 한 픽셀씩 옮긴 실루엣을 그립니다.
            Transform source = body.transform;
            root.transform.SetPositionAndRotation(source.position, source.rotation);
            root.transform.localScale = source.lossyScale;
            float pixel = 1f / body.sprite.pixelsPerUnit;
            for (int i = 0; i < edges.Length; i++)
            {
                SpriteRenderer edge = edges[i];
                edge.transform.localPosition = Offsets[i] * pixel;
                edge.gameObject.layer = body.gameObject.layer;
                edge.sprite = body.sprite;
                edge.flipX = body.flipX;
                edge.flipY = body.flipY;
                edge.color = new Color(1f, 1f, 1f, body.color.a);
                edge.sortingLayerID = body.sortingLayerID;
                edge.sortingOrder = body.sortingOrder - 1;
                edge.maskInteraction = body.maskInteraction;
            }
            if (!root.activeSelf) root.SetActive(true);
        }

        public EnemyBase FindTarget(WeaponBase weapon, Vector2 direction)
        {
            var data = weapon.weaponData;
            if (data == null) return null;
            Vector2 origin;
            float distance;
            if (weapon is RangedWeapon ranged)
            {
                if (ranged.firePoint == null || data.hasHomingProjectiles ||
                    data.usePlayerCircleSpawn || data.useHomingLaunchAngles) return null;
                origin = ranged.firePoint.position;
                if (weapon is ObliterationWeapon beam) direction = beam.CurrentFireDirection;
                // 일반 탄환은 무기 데이터의 사거리와 무관하게 진행합니다.
                distance = weapon is ObliterationWeapon || weapon is FrostStreamWeapon
                    ? data.range : Mathf.Infinity;
            }
            else if (weapon is MeleeWeapon)
            {
                origin = weapon.transform.position;
                distance = data.range * weapon.EffectSizeMultiplier;
            }
            else return null;

            Collider2D hit = FindBody(origin, direction, distance);
            return hit != null ? hit.GetComponentInParent<EnemyBase>() : null;
        }

        public Collider2D FindBody(Vector2 origin, Vector2 direction, float distance, Vector2? cursor = null)
        {
            if (distance <= 0f || direction.sqrMagnitude < 0.0001f) return null;
            Collider2D first = null;
            Camera camera = cursor.HasValue ? Camera.main : null;
            var filter = new ContactFilter2D { useTriggers = true };
            Physics2D.Raycast(origin, direction, filter, hits, distance);
            // 가까운 충돌부터 검사하되 감지용 트리거와 사망한 적은 건너뜁니다.
            foreach (RaycastHit2D hit in hits)
            {
                Collider2D collider = hit.collider;
                for (Transform t = collider.transform; t != null; t = t.parent)
                {
                    if (t.CompareTag("Wall") || (!collider.isTrigger &&
                        (CollisionObject.ObstacleMask & (1 << t.gameObject.layer)) != 0)) return first;
                }
                if (!CollisionObject.IsEnemyCollider(collider)) continue;
                EnemyBase enemy = collider.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.isDead || !enemy.isActiveAndEnabled) continue;
                if (!cursor.HasValue) return collider;
                // 커서 너머로 연장된 조준선이 화면 밖의 적을 먼저 잡지 않도록 합니다.
                if (!HomingProj.IsInView(camera, collider)) continue;
                // 유도탄은 조준선 위의 적 중 커서가 직접 가리키는 적을 우선합니다.
                if (collider.OverlapPoint(cursor.Value)) return collider;
                if (first == null) first = collider;
            }
            return first;
        }

        private bool HasPatternOutline(SpriteRenderer body)
        {
            properties ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(properties);
            if (properties.HasFloat(OutlineEnabled)) return properties.GetFloat(OutlineEnabled) > 0.5f;
            Material material = body.sharedMaterial;
            return material != null && material.HasProperty(OutlineEnabled) &&
                   material.GetFloat(OutlineEnabled) > 0.5f;
        }

        private bool EnsureRenderers()
        {
            if (root != null) return true;
            Shader shader = Shader.Find("Custom/SpriteFlash");
            if (shader == null) return false;
            silhouette = new Material(shader) { name = "조준 외곽선" };
            silhouette.SetColor("_FlashColor", Color.white);
            silhouette.SetFloat("_FlashAmount", 1f);
            root = new GameObject("조준 외곽선");
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = new GameObject("실루엣").AddComponent<SpriteRenderer>();
                edge.transform.SetParent(root.transform, false);
                edge.sharedMaterial = silhouette;
                edges[i] = edge;
            }
            return true;
        }

        public void Hide()
        {
            if (root != null && root.activeSelf) root.SetActive(false);
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
            if (silhouette != null) Object.Destroy(silhouette);
        }
    }
}

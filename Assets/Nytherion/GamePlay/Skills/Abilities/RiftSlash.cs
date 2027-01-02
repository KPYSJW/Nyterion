using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.GamePlay.Skills
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class RiftSlash : MonoBehaviour
    {
        private const int FrontSlashFrameCount = 4;
        private const int FieldSortingOrder = -2;

        private readonly List<Collider2D> hits = new List<Collider2D>(32);
        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        private readonly List<RiftHitEffect> hitEffects = new List<RiftHitEffect>();
        private SpriteRenderer spriteRenderer;
        private int slashSortingOrder;
        private bool hasSortingOrder;
        private RiftSkillData data;
        private Transform owner;
        private ContactFilter2D filter;
        private float startedAt;
        private float damage;
        private bool slashWindowSampled;
        private int currentSlashFrame;
        private float fieldDamage;
        private float effectSize;
        private bool isField;
        private bool isClosing;
        private bool flipY;
        private int appliedFieldTicks;

        public void Begin(RiftSkillData skill, Transform caster, Vector3 target, Quaternion rotation,
            float castDamage, float castFieldDamage, float sizeMultiplier)
        {
            data = skill;
            owner = caster;
            damage = castDamage;
            fieldDamage = castFieldDamage;
            effectSize = Mathf.Max(0.01f, sizeMultiplier);
            slashWindowSampled = false;
            currentSlashFrame = 0;
            isField = false;
            isClosing = false;
            appliedFieldTicks = 0;
            hits.Clear();
            damagedTargets.Clear();
            // 세 시트 모두 지속 균열 방향(틈이 세로, +X가 조준 방향)이므로 시전 순간부터 90도 회전을 적용합니다.
            transform.SetPositionAndRotation(target, rotation * Quaternion.Euler(0f, 0f, 90f));
            transform.localScale = Vector3.one * Mathf.Max(0.01f, data.visualScale * sizeMultiplier);
            // 왼쪽 조준(조준 방향 X < 0)일 때 로컬 Y를 뒤집어 항상 위→아래로 열리게 합니다.
            flipY = transform.right.x < -0.001f;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (!hasSortingOrder)
            {
                slashSortingOrder = spriteRenderer.sortingOrder;
                hasSortingOrder = true;
            }
            spriteRenderer.sortingOrder = slashSortingOrder;
            spriteRenderer.flipY = flipY;
            spriteRenderer.sprite = data.frames[0];
            spriteRenderer.enabled = true;
            filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(data.targetLayers);
            startedAt = Time.time;
            gameObject.SetActive(true);
            Update();
        }

        private void Update()
        {
            if (data == null) return;
            if (owner == null || !owner.gameObject.activeInHierarchy)
            { gameObject.SetActive(false); return; }
            Advance(Time.time - startedAt);
        }

        private void Advance(float elapsed)
        {
            int lastSlashFrame = data.LastFrameIndex;
            currentSlashFrame = Mathf.Clamp(Mathf.FloorToInt(elapsed * Mathf.Max(1f, data.framesPerSecond)), 0, lastSlashFrame);
            if (!isField && elapsed >= data.DamageDelay && elapsed < data.DamageWindowEnd)
            {
                // 타격 구간 동안 새로 닿는 적을 검사하고, 시전당 한 번만 타격합니다.
                slashWindowSampled = true;
                Rect hitRect = GetAdjustedHitRect(currentSlashFrame);
                ApplyDamage(hitRect.center, hitRect.size, damage);
                if (data == null) return;
            }
            else if (!isField && !slashWindowSampled && elapsed >= data.DamageWindowEnd)
            {
                // 구간 전체가 저프레임으로 생략된 경우 타격 구간 각 프레임을 한 번씩 검사합니다.
                slashWindowSampled = true;
                for (int frame = Mathf.Clamp(data.damageFrame, 0, lastSlashFrame); frame <= data.LastDamageFrame; frame++)
                {
                    Rect hitRect = GetAdjustedHitRect(frame);
                    ApplyDamage(hitRect.center, hitRect.size, damage);
                    if (data == null) return;
                }
            }
            if (elapsed < data.Duration)
            {
                spriteRenderer.sortingOrder = currentSlashFrame < FrontSlashFrameCount ? slashSortingOrder : FieldSortingOrder;
                spriteRenderer.sprite = data.frames[currentSlashFrame];
                return;
            }

            if (!data.HasValidFieldFrames) { gameObject.SetActive(false); return; }
            if (!isField)
            {
                isField = true;
                // 바닥(-10) 위, 적 몸체(0)와 그림자(-1) 아래에 지속 균열을 그립니다.
                spriteRenderer.sortingOrder = FieldSortingOrder;
                transform.localScale = Vector3.one * Mathf.Max(0.01f, data.fieldVisualScale * effectSize);
            }
            float fieldElapsed = elapsed - data.Duration;
            float lifetime = Mathf.Max(0.01f, data.fieldDuration);
            float interval = Mathf.Max(0.01f, data.fieldTickInterval);
            // 생성 즉시 중복 피해를 주지 않고 첫 간격 후부터 판정합니다. 종료 시각 이후와 닫힘 중에는 피해를 주지 않습니다.
            if (!isClosing)
            {
                int dueTicks = Mathf.FloorToInt((Mathf.Min(fieldElapsed, lifetime) + 0.00001f) / interval);
                while (appliedFieldTicks < dueTicks)
                {
                    appliedFieldTicks++;
                    ApplyDamage(Vector2.zero, data.fieldHitSize, fieldDamage);
                    if (data == null) return;
                }
            }
            if (fieldElapsed >= lifetime)
            {
                if (!data.HasValidCloseFrames) { gameObject.SetActive(false); return; }
                isClosing = true;
                float closeElapsed = fieldElapsed - lifetime;
                int closeFrame = Mathf.FloorToInt(closeElapsed * Mathf.Max(1f, data.closeFramesPerSecond));
                if (closeFrame >= data.closeFrames.Length) { gameObject.SetActive(false); return; }
                spriteRenderer.sortingOrder = FieldSortingOrder;
                spriteRenderer.sprite = data.closeFrames[closeFrame];
                return;
            }
            int fieldFrame = Mathf.FloorToInt(fieldElapsed * Mathf.Max(1f, data.fieldFramesPerSecond)) % data.fieldFrames.Length;
            spriteRenderer.sprite = data.fieldFrames[fieldFrame];
        }

        private void ApplyDamage(Vector2 offset, Vector2 hitSize, float hitDamage)
        {
            Vector2 center = transform.TransformPoint(offset);
            Vector2 size = new Vector2(Mathf.Max(0.01f, hitSize.x), Mathf.Max(0.01f, hitSize.y)) * transform.localScale.x;
            hits.Clear();
            // 검기는 활성 프레임 전체에서 기록을 유지하고, 지속 균열은 틱마다 새로 판정합니다.
            if (isField) damagedTargets.Clear();
            Physics2D.SyncTransforms();
            gameObject.scene.GetPhysicsScene2D().OverlapBox(center, size, transform.eulerAngles.z, filter, hits);
            foreach (Collider2D hit in hits)
            {
                if (hit == null || hit.transform == owner || hit.transform.IsChildOf(owner)) continue;
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                // 적의 탐지·공격 콜라이더가 균열에 닿아도 몸체가 밖에 있으면 피해를 주지 않습니다.
                if (target is IGroundDamageable groundTarget &&
                    (!groundTarget.TryGetGroundHitBounds(out Bounds body) || !OverlapsBody(center, size, body))) continue;
                if (target is Component component && component.gameObject.activeInHierarchy && damagedTargets.Add(target))
                {
                    // 사망 처리로 몸체가 꺼지기 전에 실제 스프라이트 위치를 잡습니다.
                    if (isField && hitDamage > 0f) PlayFieldHit(component);
                    target.TakeDamage(hitDamage);
                    if (data == null) return;
                }
            }
        }

        private void PlayFieldHit(Component target)
        {
            if (data.hitEffectPrefab == null || !data.HasValidHitFrames) return;
            EnemyBase enemy = target as EnemyBase;
            SpriteRenderer body = enemy != null ? enemy.BodyRenderer : target.GetComponentInChildren<SpriteRenderer>();
            if (body == null || body.sprite == null || !body.enabled) return;
            RiftHitEffect effect = hitEffects.Find(item => item != null && !item.gameObject.activeSelf);
            if (effect == null)
            {
                effect = Instantiate(data.hitEffectPrefab);
                SceneManager.MoveGameObjectToScene(effect.gameObject, gameObject.scene);
                hitEffects.Add(effect);
            }
            effect.Play(data, body, effectSize);
        }

        private void OnDestroy()
        {
            foreach (RiftHitEffect effect in hitEffects)
            {
                if (effect == null) continue;
                if (Application.isPlaying) Destroy(effect.gameObject);
                else DestroyImmediate(effect.gameObject);
            }
            hitEffects.Clear();
        }

        private bool OverlapsBody(Vector2 center, Vector2 size, Bounds body)
        {
            Vector2 delta = (Vector2)body.center - center;
            Vector2 right = transform.right;
            Vector2 up = transform.up;
            Vector2 half = size * 0.5f;
            Vector2 extent = body.extents;
            // 회전 사각형과 몸체 사각형의 네 축을 검사해 대각선 균열도 같은 폭으로 판정합니다.
            return Mathf.Abs(delta.x) <= half.x * Mathf.Abs(right.x) + half.y * Mathf.Abs(up.x) + extent.x &&
                Mathf.Abs(delta.y) <= half.x * Mathf.Abs(right.y) + half.y * Mathf.Abs(up.y) + extent.y &&
                Mathf.Abs(Vector2.Dot(delta, right)) <= half.x + extent.x * Mathf.Abs(right.x) + extent.y * Mathf.Abs(right.y) &&
                Mathf.Abs(Vector2.Dot(delta, up)) <= half.y + extent.x * Mathf.Abs(up.x) + extent.y * Mathf.Abs(up.y);
        }

        private Rect GetAdjustedHitRect(int frame)
        {
            Rect rect = data.GetHitRect(frame);
            if (!flipY) return rect;
            Vector2 center = rect.center;
            center.y = -center.y;
            return new Rect(center - rect.size * 0.5f, rect.size);
        }

        private void OnDisable()
        {
            data = null;
            isField = false;
            isClosing = false;
            flipY = false;
            appliedFieldTicks = 0;
            owner = null;
            hits.Clear();
            damagedTargets.Clear();
            if (spriteRenderer != null)
            {
                spriteRenderer.flipY = false;
                spriteRenderer.enabled = false;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (data == null) return;
            Gizmos.color = Color.magenta;
            Gizmos.matrix = transform.localToWorldMatrix;
            Rect hitRect = GetAdjustedHitRect(currentSlashFrame);
            Gizmos.DrawWireCube(isField ? Vector2.zero : hitRect.center, isField ? data.fieldHitSize : hitRect.size);
        }
    }
}

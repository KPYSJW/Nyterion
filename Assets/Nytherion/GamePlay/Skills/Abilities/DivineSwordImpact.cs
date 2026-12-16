using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    public sealed class DivineSwordImpact : MonoBehaviour
    {
        private readonly List<Collider2D> hits = new List<Collider2D>();
        private readonly HashSet<IDamageable> damaged = new HashSet<IDamageable>();
        private readonly SpriteRenderer[] blades = new SpriteRenderer[3];
        private readonly List<DivineSwordHitEffect> hitEffects = new List<DivineSwordHitEffect>();
        private SpriteRenderer flash;
        internal SkillAudio Sounds { private get; set; }
        private DivineSwordSkillData data;
        private Vector3 target;
        private float elapsed, damage, size;
        private bool impacted;
        private int spawnFrame;
        private EnemyBase anchorEnemy;

        public void Begin(DivineSwordSkillData skill, Vector3 position, float castDamage, float sizeMultiplier, SpriteRenderer body,
            EnemyBase enemy = null)
        {
            data = skill;
            target = position;
            anchorEnemy = enemy;
            damage = castDamage;
            size = Mathf.Max(0.01f, sizeMultiplier);
            elapsed = 0f;
            impacted = false;
            damaged.Clear();
            spawnFrame = Time.frameCount;
            for (int i = 0; i < blades.Length; i++)
            {
                if (blades[i] == null) blades[i] = CreateRenderer("Sword" + i);
                // 가운데 검을 양옆 검보다 앞에 그립니다.
                ConfigureRenderer(blades[i], body, i == 1 ? 2 : i / 2);
                blades[i].transform.localRotation = Quaternion.Euler(0f, 0f, (1 - i) * data.sideAngle);
            }
            if (flash == null) flash = CreateRenderer("ImpactFlash");
            ConfigureRenderer(flash, body, 3);
            gameObject.SetActive(true);
            UpdateVisual();
        }

        private SpriteRenderer CreateRenderer(string label)
        {
            GameObject visual = new GameObject(label);
            visual.transform.SetParent(transform, false);
            return visual.AddComponent<SpriteRenderer>();
        }

        private static void ConfigureRenderer(SpriteRenderer renderer, SpriteRenderer body, int order)
        {
            renderer.sortingLayerID = body != null ? body.sortingLayerID : 0;
            renderer.sortingOrder = (body != null ? body.sortingOrder : 0) + 10 + order;
            renderer.color = Color.white;
            renderer.enabled = true;
        }

        private void LateUpdate()
        {
            if (data == null || spawnFrame == Time.frameCount) return;
            Advance(Time.deltaTime);
        }

        private void Advance(float deltaTime)
        {
            if (data == null) return;
            float fps = Mathf.Max(1f, data.framesPerSecond);
            elapsed += Mathf.Max(0f, deltaTime);
            if (!impacted && elapsed >= 2f / fps)
            {
                // 큰 deltaTime에도 3프레임과 섬광을 한 번 표시한 뒤 다음 프레임으로 진행합니다.
                elapsed = 2f / fps;
                impacted = true;
                if (Sounds != null) Sounds.PlayImpact();
                UpdateVisual();
                ApplyDamage();
                return;
            }
            if (elapsed >= data.frames.Length / fps)
            {
                flash.enabled = false;
                foreach (SpriteRenderer blade in blades) blade.enabled = false;
                // 적중 애니메이션이 더 길어도 끝까지 재생한 뒤 이 인스턴스를 회수합니다.
                if (!hitEffects.Exists(effect => effect != null && effect.gameObject.activeSelf)) gameObject.SetActive(false);
                return;
            }
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            // 착탄 프레임까지 적의 실제 이미지 바닥을 따라가며 최종 위치를 확정합니다.
            if (anchorEnemy != null && elapsed <= 2f / Mathf.Max(1f, data.framesPerSecond))
                target = GetImpactPosition(anchorEnemy, data, size);
            // 부모가 이동·회전·반전되어도 시전 시의 월드 좌표와 크기를 고정합니다.
            transform.SetPositionAndRotation(target, Quaternion.identity);
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            float scale = Mathf.Max(0.01f, data.visualScale) * size;
            transform.localScale = new Vector3(scale / SafeScale(parentScale.x), scale / SafeScale(parentScale.y), 1f);
            int frame = Mathf.Clamp(Mathf.FloorToInt(elapsed * Mathf.Max(1f, data.framesPerSecond) + 0.00001f), 0, 7);
            float fallProgress = Mathf.Clamp01(elapsed * Mathf.Max(1f, data.framesPerSecond) / 2f);
            // 1~2프레임에 검의 축을 따라 가속 낙하하고, 3프레임에는 공통 착탄점에 도달합니다.
            float fallOffset = Mathf.Max(0f, data.fallDistance) * (1f - fallProgress * fallProgress) /
                Mathf.Max(0.01f, data.visualScale);
            float alpha = frame < 3 ? 1f : 1f - (frame - 2f) / 6f;
            foreach (SpriteRenderer blade in blades)
            {
                blade.transform.localPosition = blade.transform.localRotation * (Vector3.up * fallOffset);
                blade.sprite = data.frames[frame];
                blade.color = new Color(1f, 1f, 1f, alpha);
            }
            flash.enabled = frame >= 2 && frame <= 5;
            if (flash.enabled) flash.sprite = data.impactFrames[frame - 2];
        }

        private static float SafeScale(float scale) => Mathf.Abs(scale) < 0.001f ? 0.001f : scale;

        public static Vector3 GetImpactPosition(EnemyBase enemy, DivineSwordSkillData skill, float sizeMultiplier)
        {
            Vector3 feet = enemy.GetFootPosition();
            SpriteRenderer renderer = enemy.BodyRenderer;
            if (renderer != null && renderer.sprite != null)
            {
                // 압축 텍스처의 미세한 알파 잔여와 GPU 읽기 지연을 피하도록 원본 픽셀 경계를 우선합니다.
                Bounds local = skill.TryGetSourceSpriteBounds(renderer.sprite, out Bounds sourceBounds)
                    ? sourceBounds : HolyVisibleSpriteBounds.GetLocalBounds(renderer.sprite);
                Vector3 center = local.center;
                if (renderer.flipX) center.x = -center.x;
                if (renderer.flipY) center.y = -center.y;
                Bounds world = new Bounds(renderer.transform.TransformPoint(center), Vector3.zero);
                for (int i = 0; i < 4; i++)
                    world.Encapsulate(renderer.transform.TransformPoint(center + new Vector3(
                        (i % 2 == 0 ? -1f : 1f) * local.extents.x,
                        (i < 2 ? -1f : 1f) * local.extents.y, 0f)));
                feet = new Vector3(world.center.x, world.min.y, enemy.transform.position.z);
            }
            else if (enemy.TryGetGroundHitBounds(out Bounds bounds))
                feet = new Vector3(bounds.center.x, bounds.min.y, enemy.transform.position.z);
            // 가운데 검 끝을 적의 실제 이미지 최하단에 맞춥니다. 섬광은 지면 아래로도 퍼집니다.
            return feet - Vector3.up * (skill.impactBottomOffset * Mathf.Max(0.01f, skill.visualScale) * Mathf.Max(0.01f, sizeMultiplier));
        }

        private void ApplyDamage()
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(data.targetLayers);
            float radius = Mathf.Max(0.01f, data.impactRadius) * size;
            hits.Clear();
            Physics2D.SyncTransforms();
            gameObject.scene.GetPhysicsScene2D().OverlapCircle(target, radius, filter, hits);
            foreach (Collider2D hit in hits)
            {
                if (hit == null) continue;
                IDamageable enemy = hit.GetComponentInParent<IDamageable>();
                if (!(enemy is Component component) || !component.gameObject.activeInHierarchy) continue;
                // 탐지 트리거만 범위에 들어온 적은 실제 몸체 영역으로 다시 검사합니다.
                if (enemy is IGroundDamageable ground && (!ground.TryGetGroundHitBounds(out Bounds bounds) ||
                    ((Vector2)bounds.ClosestPoint(target) - (Vector2)target).sqrMagnitude > radius * radius)) continue;
                if (damaged.Add(enemy))
                {
                    // 사망·풀 반환으로 몸체가 꺼지기 전에 실제 이미지 중심을 기록합니다.
                    if (damage > 0f && enemy is EnemyBase targetEnemy) PlayHit(targetEnemy);
                    enemy.TakeDamage(damage);
                }
            }
        }

        private void PlayHit(EnemyBase enemy)
        {
            if (!data.HasValidHitFrames || enemy.BodyRenderer == null || enemy.BodyRenderer.sprite == null) return;
            DivineSwordHitEffect effect = hitEffects.Find(item => item != null && !item.gameObject.activeSelf);
            if (effect == null)
            {
                GameObject root = new GameObject("DivineSwordHitEffect");
                root.SetActive(false);
                root.transform.SetParent(transform, false);
                effect = root.AddComponent<DivineSwordHitEffect>();
                hitEffects.Add(effect);
            }
            effect.Play(data, enemy, size);
        }

        private void OnDisable()
        {
            if (flash != null) flash.enabled = false;
            foreach (DivineSwordHitEffect effect in hitEffects)
                if (effect != null) effect.gameObject.SetActive(false);
            data = null;
            anchorEnemy = null;
            hits.Clear();
            damaged.Clear();
        }
    }
}

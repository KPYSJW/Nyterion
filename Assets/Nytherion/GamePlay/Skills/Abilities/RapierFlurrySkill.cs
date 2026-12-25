using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Data.ScriptableObjects.Skill;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Nytherion.GamePlay.Skills
{
    public sealed class RapierFlurrySkill : SkillBase
    {
        // 원본 시트에서 검 끝이 뻗는 프레임을 0부터 셉니다.
        private static readonly int[] StrikeFrames = { 1, 3, 5, 7 };
        private static readonly int[] EnhancedStrikeFrames = { 0, 1, 2, 3, 4, 5, 6, 7 };
        public static int GetHitCount(bool enhanced) => enhanced ? EnhancedStrikeFrames.Length : StrikeFrames.Length;
        private Sprite[] activeFrames;
        private int[] activeStrikes;
        private int castLevel;
        private bool enhanced;
        private readonly List<Collider2D> hits = new List<Collider2D>();
        private readonly HashSet<IDamageable> damaged = new HashSet<IDamageable>();
        private RapierFlurrySkillData Data => (RapierFlurrySkillData)skillData;
        private SpriteRenderer effect;
        private readonly RapierFlurryImpact impacts = new RapierFlurryImpact();
        private Vector2 direction;
        private float started, reach, offset, damage;
        private int nextStrike;
        private bool running;

        public override bool CanUse()
        {
            if (!base.CanUse() || running || caster == null || !caster.gameObject.activeInHierarchy ||
                Camera.main == null || Mouse.current == null || !(skillData is RapierFlurrySkillData data) ||
                data.framesPerSecond <= 0f || data.range <= 0f)
                return false;

            // 시전 중 설정이 바뀌어도 이번 공격의 연출과 타격 수는 유지합니다.
            castLevel = SkillOwner != null ? SkillOwner.GetSkillLevel(data) : data.skillLevel;
            var skills = caster.GetComponentInParent<PlayerSkillManager>();
            enhanced = data.IsEnhanced(castLevel, skills != null ? skills.DebugRapierEnhanced : null);
            activeFrames = enhanced ? data.enhancedFrames : data.frames;
            activeStrikes = enhanced ? EnhancedStrikeFrames : StrikeFrames;
            if (activeFrames == null || activeFrames.Length != 16) return false;
            foreach (Sprite frame in activeFrames)
                if (frame == null) return false;

            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!new Plane(Vector3.forward, caster.position).Raycast(ray, out float distance)) return false;
            direction = ((Vector2)(ray.GetPoint(distance) - caster.position)).normalized;
            return direction != Vector2.zero;
        }

        protected override void Activate()
        {
            float size = EffectSizeMultiplier;
            reach = Data.range * size;
            offset = Data.forwardOffset * size;
            damage = ApplySkillDamage(Data.GetDamage(castLevel));
            if (effect == null) effect = new GameObject("RapierFlurry").AddComponent<SpriteRenderer>();
            SortActivationEffectAboveWeapon(effect, caster.GetComponent<SpriteRenderer>());
            effect.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            // 피벗부터 검 끝까지 기본은 48픽셀, 강화는 68픽셀입니다.
            float bladePixels = enhanced ? 68f : 48f;
            effect.transform.localScale = Vector3.one * (reach * activeFrames[0].pixelsPerUnit / bladePixels);
            effect.sprite = activeFrames[0];
            effect.enabled = true;
            started = Time.time;
            nextStrike = 0;
            running = true;
            effect.transform.position = Origin;
        }

        private Vector3 Origin => caster.position + (Vector3)(direction * offset);

        private void LateUpdate()
        {
            impacts.Tick();
            if (!running) return;
            if (caster == null || !caster.gameObject.activeInHierarchy) { StopAttack(); return; }

            Vector3 origin = Origin;
            effect.transform.position = origin;
            int frame = Mathf.FloorToInt((Time.time - started) * Data.framesPerSecond);
            // 렌더링 프레임이 건너뛰어도 지나간 타격은 각각 한 번만 처리합니다.
            while (running && nextStrike < activeStrikes.Length && frame >= activeStrikes[nextStrike])
            {
                nextStrike++;
                Strike(origin);
            }
            if (frame >= activeFrames.Length) StopAttack();
            else if (running) effect.sprite = activeFrames[frame];
        }

        private void Strike(Vector2 origin)
        {
            damaged.Clear();
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(Data.targetLayers);
            caster.gameObject.scene.GetPhysicsScene2D().OverlapCircle(origin, reach, filter, hits);
            float halfAngle = Data.sectorAngle * 0.5f * Mathf.Deg2Rad;
            Vector2 edge = new Vector2(Mathf.Cos(halfAngle), Mathf.Sin(halfAngle));
            foreach (Collider2D hit in hits)
            {
                if (hit == null || !hit.isActiveAndEnabled) continue;
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null || damaged.Contains(target)) continue;
                Vector2 center = hit.bounds.center;
                float radius = 0f;
                if (target is IGroundDamageable ground && !ground.TryGetGroundHitCircle(out center, out radius))
                    continue;
                if (!IntersectsSector(center - origin, radius, edge)) continue;
                damaged.Add(target);
                // 피해 처리로 적이 풀에 반환되기 전에 현재 프레임의 위치를 기록합니다.
                if (target is EnemyBase enemy)
                    impacts.Play(enemy.BodyRenderer, Data, enhanced);
                target.TakeDamage(damage);
            }
        }

        private bool IntersectsSector(Vector2 delta, float radius, Vector2 edge)
        {
            // 좌우를 접어 한쪽 경계만 검사합니다. 각도 밖의 몸체는 경계 선분에 닿아야 합니다.
            float forward = Vector2.Dot(direction, delta);
            float side = Mathf.Abs(direction.x * delta.y - direction.y * delta.x);
            if (side * edge.x <= forward * edge.y)
                return delta.sqrMagnitude <= (reach + radius) * (reach + radius);
            Vector2 local = new Vector2(forward, side);
            Vector2 nearest = edge * Mathf.Clamp(Vector2.Dot(local, edge), 0f, reach);
            return (local - nearest).sqrMagnitude <= radius * radius;
        }

        private void StopAttack()
        {
            running = false;
            if (effect != null) effect.enabled = false;
        }

        private void OnDisable()
        {
            StopAttack();
            impacts.StopAll();
        }

        private void OnDestroy()
        {
            impacts.Dispose();
            if (effect != null) Destroy(effect.gameObject);
        }
    }
}

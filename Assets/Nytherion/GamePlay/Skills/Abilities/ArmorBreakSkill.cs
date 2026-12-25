using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Nytherion.GamePlay.Skills
{
    public sealed class ArmorBreakSkill : SkillBase
    {
        private readonly List<Collider2D> hits = new List<Collider2D>();
        private EnemyBase target;
        private EnemyBase visualTarget;
        private StatusEffectManager statuses;
        private SpriteRenderer slash, shield;
        private float started;
        private ArmorBreakSkillData Data => (ArmorBreakSkillData)skillData;

        public override bool CanUse()
        {
            target = null;
            statuses = null;
            if (!base.CanUse() || caster == null || !caster.gameObject.activeInHierarchy ||
                !(skillData is ArmorBreakSkillData data) || Mouse.current == null) return false;

            Camera camera = Camera.main;
            if (camera == null) return false;
            Ray ray = camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!new Plane(Vector3.forward, caster.position).Raycast(ray, out float distance)) return false;
            Vector2 cursor = ray.GetPoint(distance);
            var filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(data.targetLayers);
            Physics2D.SyncTransforms();
            caster.gameObject.scene.GetPhysicsScene2D().OverlapCircle(caster.position, data.range, filter, hits);
            float best = float.PositiveInfinity;
            foreach (Collider2D hit in hits)
            {
                EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy == null || enemy.isDead || enemy.BodyRenderer == null ||
                    !enemy.BodyRenderer.enabled || !enemy.BodyRenderer.gameObject.activeInHierarchy ||
                    enemy.BodyRenderer.sprite == null || enemy.BodyRenderer.color.a <= 0f ||
                    ((Vector2)(enemy.transform.position - caster.position)).sqrMagnitude > data.range * data.range)
                    continue;

                // 감지용 콜라이더를 제외하고 커서가 몸체 위에 있는 적 중 중심이 가장 가까운 적을 고릅니다.
                Bounds outer = enemy.BodyRenderer.bounds;
                if (!outer.Contains(new Vector3(cursor.x, cursor.y, outer.center.z))) continue;
                Bounds bounds = HolyVisibleSpriteBounds.GetWorldBounds(enemy.BodyRenderer);
                Vector2 delta = cursor - (Vector2)bounds.center;
                if (Mathf.Abs(delta.x) > bounds.extents.x || Mathf.Abs(delta.y) > bounds.extents.y ||
                    delta.sqrMagnitude >= best || !enemy.TryGetComponent(out StatusEffectManager manager)) continue;
                best = delta.sqrMagnitude;
                target = enemy;
                statuses = manager;
            }
            return target != null;
        }

        private static bool Valid(Sprite[] frames)
        {
            if (frames == null || frames.Length == 0) return false;
            foreach (Sprite frame in frames)
                if (frame == null) return false;
            return true;
        }

        protected override void Activate()
        {
            visualTarget = target;
            SpriteRenderer body = target.BodyRenderer;
            if (slash == null) slash = new GameObject("ArmorBreakSlash").AddComponent<SpriteRenderer>();
            if (shield == null) shield = new GameObject("ArmorBreakShield").AddComponent<SpriteRenderer>();
            started = Time.time;
            Prepare(slash, body, Data.attackFrames, Data.attackWidth, 2);
            Prepare(shield, body, Data.impactFrames, Data.impactWidth, 1);
            Follow(body);

            int level = SkillOwner != null ? SkillOwner.GetSkillLevel(Data) : Data.skillLevel;
            statuses.ConfigureCombatContext(SkillOwner);
            statuses.ApplyEffect(new ArmorBreakEffect(Data.duration, Data.damageTakenBonus));
            target.TakeDamage(ApplySkillDamage(Data.GetDamage(level)));
            if (target == null || target.isDead) visualTarget = null;
        }

        private void Prepare(SpriteRenderer visual, SpriteRenderer body, Sprite[] frames, float width, int order)
        {
            // 프레임 참조가 누락되어도 다른 연출과 피해 판정은 유지합니다.
            if (!Valid(frames))
            {
                visual.enabled = false;
                Debug.LogWarning($"방어 파괴 이펙트의 프레임 참조를 확인하세요. ({visual.name})", Data);
                return;
            }
            Sprite first = frames[0];
            visual.sprite = first;
            visual.sortingLayerID = body.sortingLayerID;
            visual.sortingOrder = body.sortingOrder + order;
            visual.transform.localScale = Vector3.one * (width * EffectSizeMultiplier * first.pixelsPerUnit / first.rect.width);
            visual.enabled = true;
        }

        private void Follow(SpriteRenderer body)
        {
            slash.transform.position = shield.transform.position = HolyVisibleSpriteBounds.GetWorldBounds(body).center;
        }

        private void LateUpdate()
        {
            if (slash == null || (!slash.enabled && !shield.enabled)) return;
            // 처치로 대상이 풀에 돌아가면 마지막 타격 위치에서 연출을 마칩니다.
            if (visualTarget != null && !visualTarget.isDead && visualTarget.gameObject.activeInHierarchy &&
                visualTarget.BodyRenderer != null)
                Follow(visualTarget.BodyRenderer);
            else visualTarget = null;
            int frame = Mathf.FloorToInt((Time.time - started) * Data.framesPerSecond);
            if (slash.enabled && frame < Data.attackFrames.Length) slash.sprite = Data.attackFrames[frame];
            else slash.enabled = false;
            if (shield.enabled && frame < Data.impactFrames.Length) shield.sprite = Data.impactFrames[frame];
            else shield.enabled = false;
        }

        private void OnDisable()
        {
            if (slash != null) slash.enabled = false;
            if (shield != null) shield.enabled = false;
        }

        private void OnDestroy()
        {
            if (slash != null) Destroy(slash.gameObject);
            if (shield != null) Destroy(shield.gameObject);
        }
    }
}

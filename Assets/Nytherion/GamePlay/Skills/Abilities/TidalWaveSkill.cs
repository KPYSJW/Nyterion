using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.GamePlay.Skills
{
    public sealed class TidalWaveSkill : SkillBase
    {
        private const int SpacingFrame = 4;
        private const int ApproachFrames = 5;
        // 원본 시트에서 물결 아래쪽 타원의 중심은 하단에서 약 5픽셀 위입니다.
        private const float RippleCenterPixels = 5f;
        private const float Skin = 0.01f;

        private sealed class Wave
        {
            public SpriteRenderer renderer;
            public readonly HashSet<IDamageable> damaged = new HashSet<IDamageable>();
            public Rect lane, previous;
            public float startX, scale, damage, elapsed;
            public bool blocked;
        }

        private readonly List<Wave> waves = new List<Wave>();
        private readonly List<Rect> lanes = new List<Rect>();
        private readonly List<Collider2D> hits = new List<Collider2D>();
        private readonly RaycastHit2D[] wallHit = new RaycastHit2D[1];
        private ContactFilter2D walls, enemies;
        private PhysicsScene2D physics;
        private float scale, startX;

        public override bool CanUse()
        {
            if (!base.CanUse() || caster == null || Camera.main == null ||
                !(skillData is TidalWaveSkillData data) || data.frames == null ||
                data.frames.Length <= SpacingFrame || data.travelDistance <= 0f || data.framesPerSecond <= 0f)
                return false;
            scale = EffectSizeMultiplier;
            Vector2 maxSize = Vector2.zero;
            foreach (Sprite frame in data.frames)
            {
                if (frame == null) return false;
                maxSize = Vector2.Max(maxSize, frame.bounds.size * scale);
            }

            float height = data.frames[SpacingFrame].bounds.size.y * scale;
            int count = data.GetWaveCount(SkillOwner != null ? SkillOwner.GetSkillLevel(data) : data.skillLevel);
            physics = caster.gameObject.scene.GetPhysicsScene2D();
            walls = new ContactFilter2D { useTriggers = false };
            walls.SetLayerMask(data.wallLayers);
            enemies = new ContactFilter2D { useTriggers = true };
            enemies.SetLayerMask(data.targetLayers);
            Physics2D.SyncTransforms();
            lanes.Clear();
            if (!TryFindTarget(data, Camera.main, out Vector2 target)) return false;

            float halfTravel = data.travelDistance * 0.5f;
            startX = target.x - halfTravel;
            float rippleOffset = RippleCenterPixels * scale / data.frames[SpacingFrame].pixelsPerUnit;
            // 타원 중심을 기준으로 벽 검사와 그림의 높이를 맞춥니다.
            target.y += height * 0.5f - rippleOffset;
            float reach = Mathf.Max(halfTravel, data.rightOffset) + maxSize.x * 0.5f;
            for (int i = 0; i < count; i++)
            {
                int row = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1);
                if (row != 0 && physics.Raycast(target, row > 0 ? Vector2.up : Vector2.down,
                    Mathf.Abs(row) * height, walls, wallHit) > 0) continue;
                Vector2 center = new Vector2(target.x, target.y + row * height);
                float bottom = center.y - height * 0.5f;
                float top = bottom + maxSize.y;
                // 위아래 벽에 붙은 대상도 맞도록 해당 줄의 높이만 줄입니다.
                if (physics.Raycast(center, Vector2.down, center.y - bottom, walls, wallHit) > 0)
                    bottom = wallHit[0].point.y + Skin;
                if (physics.Raycast(center, Vector2.up, top - center.y, walls, wallHit) > 0)
                    top = wallHit[0].point.y - Skin;
                if (top <= bottom) continue;
                Vector2 anchor = new Vector2(target.x, (bottom + top) * 0.5f);
                // 대상에서 양쪽으로 검사해 각 줄이 이동할 수 있는 벽 안쪽 구간을 정합니다.
                Vector2 probe = new Vector2(Skin * 2f, top - bottom);
                float left = target.x - reach;
                float right = target.x + reach;
                if (physics.BoxCast(anchor, probe, 0f, Vector2.left, reach, walls, wallHit) > 0)
                {
                    if (wallHit[0].distance <= 0f) continue;
                    left = wallHit[0].centroid.x;
                }
                if (physics.BoxCast(anchor, probe, 0f, Vector2.right, reach, walls, wallHit) > 0)
                {
                    if (wallHit[0].distance <= 0f) continue;
                    right = wallHit[0].centroid.x;
                }
                lanes.Add(new Rect(left, bottom, right - left, top - bottom));
            }
            return lanes.Count > 0;
        }

        private bool TryFindTarget(TidalWaveSkillData data, Camera camera, out Vector2 target)
        {
            target = default;
            Vector2 origin = caster.position;
            float nearest = data.range * data.range;
            bool found = false;
            physics.OverlapCircle(origin, data.range, enemies, hits);
            foreach (Collider2D hit in hits)
            {
                EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy == null || !enemy.isActiveAndEnabled || enemy.isDead ||
                    !enemy.TryGetGroundHitBounds(out Bounds body)) continue;
                Vector2 offset = (Vector2)body.center - origin;
                if (offset.sqrMagnitude > nearest) continue;
                Vector3 view = camera.WorldToViewportPoint(body.center);
                if (view.z <= 0f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f ||
                    (camera.cullingMask & (1 << enemy.gameObject.layer)) == 0) continue;
                if (physics.Raycast(origin, offset.normalized, offset.magnitude, walls, wallHit) > 0) continue;
                SpriteRenderer renderer = enemy.BodyRenderer;
                Bounds visible = body;
                if (renderer != null && renderer.sprite != null)
                {
                    // 원본 알파 경계가 있는 프레임은 첫 시전부터 투명 여백을 제외합니다.
                    visible = data.enemySpriteBoundsSource != null &&
                        data.enemySpriteBoundsSource.TryGetSourceSpriteBounds(renderer.sprite, out Bounds local)
                        ? HolyVisibleSpriteBounds.GetWorldBounds(renderer, local)
                        : HolyVisibleSpriteBounds.GetWorldBounds(renderer);
                }
                target = new Vector2(visible.center.x, visible.min.y);
                nearest = offset.sqrMagnitude;
                found = true;
            }
            return found;
        }

        protected override void Activate()
        {
            var data = (TidalWaveSkillData)skillData;
            foreach (Rect lane in lanes)
            {
                Wave wave = waves.Find(item => !item.renderer.gameObject.activeSelf);
                if (wave == null)
                {
                    wave = new Wave { renderer = new GameObject("TidalWave").AddComponent<SpriteRenderer>() };
                    SceneManager.MoveGameObjectToScene(wave.renderer.gameObject, caster.gameObject.scene);
                    wave.renderer.sortingOrder = 20;
                    waves.Add(wave);
                }
                wave.damaged.Clear();
                wave.lane = lane;
                wave.startX = startX;
                wave.scale = scale;
                wave.damage = ApplySkillDamage(data.damage);
                wave.elapsed = 0f;
                wave.blocked = false;
                wave.renderer.gameObject.SetActive(true);
                wave.previous = Show(wave, data, 0, 0f);
            }
        }

        private static Rect Show(Wave wave, TidalWaveSkillData data, int frame, float progress)
        {
            Sprite sprite = data.frames[frame];
            Vector2 size = sprite.bounds.size * wave.scale;
            // 그림과 타격 영역은 같은 벽 안쪽 구간을 사용합니다.
            size = Vector2.Min(size, wave.lane.size);
            // 시작점은 유지하고 적 중심을 조금 지난 곳에서 가라앉습니다.
            float centerX = wave.startX + (data.travelDistance * 0.5f + data.rightOffset) * progress;
            float x = centerX - size.x * 0.5f;
            // 충돌 뒤에도 프레임 폭이 변하므로 오른쪽 끝을 계속 벽면에 맞춥니다.
            if (x + size.x >= wave.lane.xMax) wave.blocked = true;
            x = wave.blocked ? wave.lane.xMax - size.x : Mathf.Max(x, wave.lane.xMin);
            Rect area = new Rect(x, wave.lane.yMin, size.x, size.y);
            wave.renderer.sprite = sprite;
            wave.renderer.transform.localScale = new Vector3(size.x / sprite.bounds.size.x,
                size.y / sprite.bounds.size.y, 1f);
            wave.renderer.transform.position = area.center;
            return area;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || !(skillData is TidalWaveSkillData data)) return;
            foreach (Wave wave in waves)
            {
                if (!wave.renderer.gameObject.activeSelf) continue;
                wave.elapsed += Time.deltaTime;
                float time = wave.elapsed * data.framesPerSecond;
                int frame = Mathf.Min(Mathf.FloorToInt(time), data.frames.Length - 1);
                // 5프레임까지 접근하고 6프레임부터는 가라앉는 위치를 유지합니다.
                float progress = Mathf.Clamp01(time / ApproachFrames);
                Rect area = Show(wave, data, frame, progress);
                // 이전 위치부터 현재 위치까지 훑어 프레임 사이의 적도 한 번만 타격합니다.
                float left = Mathf.Min(wave.previous.xMin, area.xMin);
                float right = Mathf.Max(wave.previous.xMax, area.xMax);
                Damage(wave, new Rect(left, area.yMin, right - left, Mathf.Max(wave.previous.height, area.height)));
                wave.previous = area;
                if (time >= data.frames.Length) wave.renderer.gameObject.SetActive(false);
            }
        }

        private void Damage(Wave wave, Rect area)
        {
            physics.OverlapBox(area.center, area.size, 0f, enemies, hits);
            foreach (Collider2D hit in hits)
            {
                if (hit == null) continue;
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (!(target is Component body) || !body.gameObject.activeInHierarchy || wave.damaged.Contains(target))
                    continue;
                if (target is IGroundDamageable ground && (!ground.TryGetGroundHitBounds(out Bounds bounds) ||
                    !area.Overlaps(new Rect(bounds.min, bounds.size)))) continue;
                wave.damaged.Add(target);
                target.TakeDamage(wave.damage);
            }
        }

        private void OnDisable()
        {
            foreach (Wave wave in waves)
                if (wave.renderer != null) wave.renderer.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (Wave wave in waves)
                if (wave.renderer != null) Destroy(wave.renderer.gameObject);
        }
    }
}

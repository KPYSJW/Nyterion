using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Player;
using TMPro;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    public sealed class HealingSpringSkill : SkillBase
    {
        // 바닥 타일(-10) 위, 적의 그림자(-5)와 전투 이펙트 아래에 표시합니다.
        private const int GroundOrder = -8;
        private const float SurfaceRadiusX = 28f;
        private const float SurfaceRadiusY = 9f;
        private SpriteRenderer spring;
        private SpriteRenderer playerSprite;
        private SpriteRenderer sparkles;
        private float sparkleStartedAt;
        private PlayerHealth health;
        private Collider2D body;
        private float castStartedAt;
        private int healsPerSecond;
        private int processedTicks;

        // 최고 레벨에서 초당 12회 회복하므로 0.6초 동안 최대 8개를 돌려 씁니다.
        private const float NumberLifetime = 0.6f;
        private readonly HealNumber[] numbers = new HealNumber[8];
        private int numberIndex;

        private struct HealNumber
        {
            public TextMeshPro label;
            public Vector3 origin;
            public float start;
        }

        public override bool CanUse()
        {
            if (!base.CanUse() || caster == null || !caster.gameObject.activeInHierarchy ||
                !(skillData is HealingSpringSkillData data) || data.frames == null ||
                data.frames.Length == 0 || data.duration <= 0f)
                return false;

            foreach (Sprite frame in data.frames)
                if (frame == null) return false;
            if (data.castFrames != null)
                foreach (Sprite frame in data.castFrames)
                    if (frame == null) return false;

            return caster.TryGetComponent(out health) && health.CurrentHealth > 0f &&
                   caster.TryGetComponent(out body);
        }

        private Vector3 FootPosition()
        {
            Bounds bounds = body.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, caster.position.z);
        }

        protected override void Activate()
        {
            var data = (HealingSpringSkillData)skillData;
            if (spring == null)
            {
                spring = new GameObject("치유의 샘").AddComponent<SpriteRenderer>();
                spring.sortingOrder = GroundOrder;
            }

            float offsetY = data.spawnOffsetYPixels / data.frames[0].pixelsPerUnit;
            spring.transform.position = FootPosition() + Vector3.up * offsetY;
            spring.sprite = data.castFrames != null && data.castFrames.Length > 0 ? data.castFrames[0] : data.frames[0];
            spring.transform.localScale = Vector3.one * (data.range * data.frames[0].pixelsPerUnit / SurfaceRadiusX);
            castStartedAt = Time.time;
            playerSprite = caster.GetComponent<SpriteRenderer>();
            if (sparkles != null) sparkles.enabled = false;
            var owner = SkillOwner;
            healsPerSecond = data.GetHealingPerSecond(owner != null ? owner.GetSkillLevel(data) : data.skillLevel);
            processedTicks = 0;
        }

        private void LateUpdate()
        {
            UpdateHealNumbers();
            if (spring == null) return;
            if (caster == null || health == null || body == null || health.CurrentHealth <= 0f)
            {
                ClearSpring();
                return;
            }

            var data = (HealingSpringSkillData)skillData;
            float elapsed = Time.time - castStartedAt;
            if (data.castFrames != null && data.castFrames.Length > 0)
            {
                float fps = Mathf.Max(1f, data.castFramesPerSecond);
                int frame = Mathf.FloorToInt(elapsed * fps);
                if (frame < data.castFrames.Length)
                {
                    spring.sprite = data.castFrames[frame];
                    return;
                }

                // 시전 연출이 끝난 순간부터 샘의 지속시간과 회복 횟수를 계산합니다.
                elapsed -= data.castFrames.Length / fps;
            }
            spring.sprite = data.frames[Mathf.FloorToInt(elapsed * data.framesPerSecond) % data.frames.Length];
            Vector2 offset = body.bounds.center - spring.transform.position;
            float unitsPerPixel = data.range / SurfaceRadiusX;
            float radiusX = (SurfaceRadiusX + data.healingPaddingPixels) * unitsPerPixel;
            float radiusY = (SurfaceRadiusY + data.healingPaddingPixels +
                (offset.y < 0f ? data.extraBottomPaddingPixels : 0f)) * unitsPerPixel;
            bool inside = OverlapsEllipse(offset.x, offset.y, radiusX, radiusY, data.playerCheckRadius);

            // 경과 시간으로 횟수를 계산해 프레임이 늦어져도 마지막 회복까지 처리합니다.
            int dueTicks = Mathf.FloorToInt(Mathf.Min(elapsed, data.duration) * healsPerSecond);
            if (dueTicks > processedTicks)
            {
                int count = dueTicks - processedTicks;
                processedTicks = dueTicks;
                if (inside && health.CurrentHealth < health.MaxHealth)
                {
                    float before = health.CurrentHealth;
                    for (int i = 0; i < count && health.CurrentHealth < health.MaxHealth; i++)
                        health.Heal(1f);
                    float recovered = health.CurrentHealth - before;
                    if (recovered > 0f) ShowHealNumber(recovered);
                }
            }

            if (elapsed >= data.duration) ClearSpring();
            else UpdateSparkles(data, inside);
        }

        private static bool OverlapsEllipse(float x, float y, float radiusX, float radiusY, float circleRadius)
        {
            // 경계에 정확히 닿았을 때 월드 좌표의 반올림 오차를 허용합니다.
            circleRadius += 0.00001f;
            if (Mathf.Abs(x) > radiusX + circleRadius || Mathf.Abs(y) > radiusY + circleRadius)
                return false;

            float a2 = radiusX * radiusX;
            float b2 = radiusY * radiusY;
            if (x * x * b2 + y * y * a2 <= a2 * b2) return true;

            // 중심이 바깥이면 타원 위의 최근접점을 이분 탐색해 원이 닿는지 확인합니다.
            float low = 0f;
            float high = Mathf.Abs(radiusX * x) + Mathf.Abs(radiusY * y);
            for (int i = 0; i < 22; i++)
            {
                float t = (low + high) * 0.5f;
                float u = radiusX * x / (a2 + t);
                float v = radiusY * y / (b2 + t);
                if (u * u + v * v > 1f) low = t;
                else high = t;
            }

            float dx = x * low / (a2 + low);
            float dy = y * low / (b2 + low);
            return dx * dx + dy * dy <= circleRadius * circleRadius;
        }

        private void UpdateSparkles(HealingSpringSkillData data, bool inside)
        {
            if (!inside || playerSprite == null || data.healingFrames == null || data.healingFrames.Length == 0)
            {
                if (sparkles != null) sparkles.enabled = false;
                return;
            }

            if (sparkles == null || !sparkles.enabled)
            {
                if (sparkles == null)
                    sparkles = new GameObject("치유의 샘 회복").AddComponent<SpriteRenderer>();
                sparkles.enabled = true;
                sparkles.sortingLayerID = playerSprite.sortingLayerID;
                sparkles.sortingOrder = playerSprite.sortingOrder + 1;
                sparkleStartedAt = Time.time;
            }

            sparkles.transform.position = playerSprite.bounds.center + Vector3.up * 0.15f;
            int frame = Mathf.FloorToInt((Time.time - sparkleStartedAt) * data.healingFramesPerSecond);
            sparkles.sprite = data.healingFrames[frame % data.healingFrames.Length];
        }

        private void ShowHealNumber(float amount)
        {
            int slot = numberIndex;
            numberIndex = (numberIndex + 1) % numbers.Length;
            ref HealNumber number = ref numbers[slot];
            if (number.label == null)
            {
                var label = new GameObject("치유의 샘 회복량").AddComponent<TextMeshPro>();
                label.fontSize = 3.2f;
                label.alignment = TextAlignmentOptions.Center;
                label.enableWordWrapping = false;
                label.rectTransform.sizeDelta = new Vector2(2f, 0.5f);
                label.color = new Color32(110, 255, 144, 255);
                label.outlineColor = new Color32(12, 46, 32, 255);
                label.outlineWidth = 0.18f;
                number.label = label;
            }

            Bounds bounds = body.bounds;
            float shift = slot % 2 == 0 ? -0.23f : 0.23f;
            number.origin = new Vector3(bounds.center.x + shift, bounds.max.y + 0.25f, caster.position.z);
            number.start = Time.time;
            var text = number.label;
            text.transform.position = number.origin;
            text.sortingLayerID = playerSprite != null ? playerSprite.sortingLayerID : 0;
            text.sortingOrder = playerSprite != null ? playerSprite.sortingOrder + 10 : 10;
            text.text = amount == 1f ? "+1" : $"+{amount:0.##}";
            text.alpha = 1f;
            text.gameObject.SetActive(true);
        }

        private void UpdateHealNumbers()
        {
            foreach (var number in numbers)
            {
                var text = number.label;
                if (text == null || !text.gameObject.activeSelf) continue;
                float progress = (Time.time - number.start) / NumberLifetime;
                if (progress >= 1f)
                {
                    text.gameObject.SetActive(false);
                    continue;
                }
                text.transform.position = number.origin + Vector3.up * (progress * 0.95f);
                text.alpha = 1f - Mathf.InverseLerp(0.5f, 1f, progress);
            }
        }

        private void OnDisable()
        {
            ClearSpring();
            foreach (var number in numbers)
                if (number.label != null) Destroy(number.label.gameObject);
        }

        private void ClearSpring()
        {
            if (spring != null) Destroy(spring.gameObject);
            if (sparkles != null) Destroy(sparkles.gameObject);
            sparkles = null;
            spring = null;
        }
    }
}

using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    public sealed class WaterPrisonEffect : StatusEffect
    {
        public override string EffectId => "WaterPrison";
        private const float LiftTime = 0.15f;
        private const float LandingTime = 0.15f;
        private readonly WaterPrisonSkillData data;
        private EnemyMovementLock movement;
        private Animator animator;
        private float previousSpeed;
        private SpriteRenderer bubble;
        private WaterPrisonBurst burst;
        private bool burstStarted;
        private int appliedFrame;

        public WaterPrisonEffect(WaterPrisonSkillData data, int level = 1)
        {
            this.data = data;
            Duration = data.GetDuration(level);
        }

        public override void OnApply()
        {
            appliedFrame = Time.frameCount;
            movement = target.GetComponent<EnemyMovementLock>();
            if (movement == null) movement = target.gameObject.AddComponent<EnemyMovementLock>();
            movement.Acquire(this);
            animator = target.TryGetComponent(out EnemyAIController ai) && ai.animator != null
                ? ai.animator : target.GetComponent<Animator>();
            if (animator != null)
            {
                previousSpeed = animator.speed;
                animator.speed = 0f;
            }

            // 적과 함께 풀에 반환하고 다음 감금 시 같은 렌더러를 재사용합니다.
            Transform existing = target.transform.Find("WaterPrison");
            if (existing == null)
            {
                bubble = new GameObject("WaterPrison").AddComponent<SpriteRenderer>();
                bubble.transform.SetParent(target.transform, false);
            }
            else
            {
                bubble = existing.GetComponent<SpriteRenderer>();
                burst = existing.GetComponent<WaterPrisonBurst>();
                if (burst != null) burst.enabled = false;
            }
            bubble.enabled = true;
            OnUpdate(0f);
        }

        public override void OnStack(StatusEffect newEffect)
        {
            if (newEffect is WaterPrisonEffect next) ModifyDuration(next.Duration);
        }

        public override void ResetDuration()
        {
            base.ResetDuration();
            appliedFrame = Time.frameCount;
            if (burst != null) burst.enabled = false;
            burstStarted = false;
            bubble.enabled = true;
        }

        public override void UpdateTimer(float deltaTime)
        {
            // 시전 프레임의 경과 시간은 감금 전에 흘렀으므로 제외합니다.
            if (Time.frameCount != appliedFrame) base.UpdateTimer(deltaTime);
        }

        public override void OnUpdate(float deltaTime)
        {
            float elapsed = Duration - Timer;
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(elapsed / LiftTime, Timer / LandingTime));
            movement.SetLift(this, lift * data.liftHeight);

            // 감금 시간 안에서 공중 파열을 끝낸 뒤 마지막 구간에만 착지합니다.
            float burstDuration = (data.burstFrames?.Length ?? 0) / Mathf.Max(1f, data.burstFramesPerSecond);
            if (Timer <= LandingTime)
            {
                if (burst != null) burst.enabled = false;
                bubble.enabled = false;
                return;
            }
            if (Timer <= LandingTime + burstDuration && elapsed >= LiftTime)
            {
                if (!burstStarted) PlayBurst(LandingTime + burstDuration - Timer);
                return;
            }

            // 감금 시간과 관계없이 시트를 1초에 한 번 재생합니다.
            int index = Mathf.FloorToInt(elapsed * data.frames.Length) % data.frames.Length;
            SpriteRenderer body = target.BodyRenderer;
            Bounds bounds = HolyVisibleSpriteBounds.GetWorldBounds(body);
            bubble.sprite = data.frames[index];
            bubble.sortingLayerID = body.sortingLayerID;
            bubble.sortingOrder = body.sortingOrder + 1;
            bubble.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
            // 64픽셀 프레임에서 물방울 안쪽 지름은 약 40픽셀입니다.
            float scale = bounds.size.magnitude * bubble.sprite.pixelsPerUnit / 40f;
            Vector3 parentScale = target.transform.lossyScale;
            bubble.transform.localScale = new Vector3(scale / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)), 1f);
        }

        public override void OnRemove()
        {
            // 조기 해제 시에도 착지 전 위치에서 한 번만 재생합니다.
            if (!burstStarted && Timer > LandingTime && bubble != null) PlayBurst(0f);
            if (animator != null) animator.speed = previousSpeed;
            if (movement != null) movement.Release(this);
        }

        private void PlayBurst(float elapsed)
        {
            burstStarted = true;
            if (!bubble.gameObject.activeInHierarchy || data.burstFrames == null || data.burstFrames.Length == 0)
            {
                bubble.enabled = false;
                return;
            }

            if (burst == null) burst = bubble.gameObject.AddComponent<WaterPrisonBurst>();
            burst.Play(bubble, data.burstFrames, data.burstFramesPerSecond, elapsed);
        }
    }
}

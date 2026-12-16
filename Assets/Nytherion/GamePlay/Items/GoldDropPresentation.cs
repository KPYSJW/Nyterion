using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Items
{
    [DisallowMultipleComponent]
    public sealed class GoldDropPresentation : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visual;
        [Tooltip("Top row, right to left. Played once when the coin appears.")]
        [SerializeField] private Sprite[] spawnFrames;
        [Tooltip("Bottom row, left to right. Loops after the spawn animation.")]
        [SerializeField] private Sprite[] loopFrames;
        [SerializeField, Min(1f)] private float spawnFramesPerSecond = 14f;
        [SerializeField, Min(1f)] private float loopFramesPerSecond = 12f;
        [SerializeField, Min(0.01f)] private float dropDuration = 0.4f;
        [SerializeField, Min(0f)] private float jumpHeight = 0.9f;
        [SerializeField, Range(0.01f, 0.99f)] private float secondBounceHeightRatio = 0.4f;
        [SerializeField, Range(0.1f, 1f)] private float secondBounceDurationRatio = 0.6f;
        [SerializeField, Min(0.01f)] private float landingSquashDuration = 0.06f;
        [SerializeField, Range(0f, 0.5f)] private float landingSquashStrength = 0.15f;
        [SerializeField, Min(0f)] private float minimumScatterRadius = 0.2f;
        [SerializeField, Min(0f)] private float scatterRadius = 0.6f;
        [SerializeField, Min(0f)] private float groundRadius = 0.12f;

        [Header("Absorption Visual")]
        [SerializeField, Range(0f, 0.99f)] private float absorptionShrinkStart = 0.75f;
        [SerializeField, Range(0.05f, 1f)] private float absorptionEndScale = 1f;

        private readonly List<RaycastHit2D> landingHits = new List<RaycastHit2D>();
        private Vector3 visualRestPosition;
        private Vector3 visualRestScale;
        private Vector3 startPosition;
        private Vector3 landingPosition;
        private float elapsed;
        private bool isAttracting;
        private bool isCollecting;
        private float collectionElapsed;
        private Transform collectionTarget;
        private SpriteRenderer collectionTargetBody;

        private float TotalDropDuration => Mathf.Max(0.01f, dropDuration) *
            (1f + Mathf.Clamp(secondBounceDurationRatio, 0.1f, 1f));

        public bool CanCollect => elapsed >= Mathf.Max(TotalDropDuration,
            (spawnFrames?.Length ?? 0) / Mathf.Max(1f, spawnFramesPerSecond));

        private void Awake()
        {
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            if (visual != null)
            {
                visualRestPosition = visual.transform.localPosition;
                visualRestScale = visual.transform.localScale;
            }
        }

        private void OnEnable()
        {
            elapsed = 0f;
            isAttracting = false;
            isCollecting = false;
            collectionElapsed = 0f;
            collectionTarget = null;
            collectionTargetBody = null;
            startPosition = transform.position;
            float maximumDistance = Mathf.Max(0f, scatterRadius);
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float scatterDistance = Random.Range(Mathf.Clamp(minimumScatterRadius, 0f, maximumDistance), maximumDistance);
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * scatterDistance;
            float distance = offset.magnitude;
            if (distance > 0.0001f)
            {
                ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
                filter.SetLayerMask(LayerMask.GetMask("Wall", "Obstacle"));
                landingHits.Clear();
                Physics2D.CircleCast(startPosition, groundRadius, offset / distance,
                    filter, landingHits, distance);
                foreach (RaycastHit2D hit in landingHits)
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.02f));
                offset = offset.normalized * distance;
            }
            landingPosition = startPosition + (Vector3)offset;
            if (visual != null)
            {
                visual.transform.localPosition = visualRestPosition;
                visual.transform.localScale = visualRestScale;
            }
            UpdateSprite();
        }

        private void Update()
        {
            if (isCollecting)
            {
                UpdateCollection(Time.deltaTime);
                return;
            }
            elapsed += Time.deltaTime;
            if (isAttracting)
            {
                // ItemPickup owns movement now; keep the rotating frames without snapping back to the floor.
                UpdateSprite();
                return;
            }
            float progress = Mathf.Clamp01(elapsed / TotalDropDuration);
            // Only the graphic rises; the pickup collider follows the coin's floor position.
            transform.position = Vector3.Lerp(startPosition, landingPosition, progress);
            if (visual != null && visual.transform != transform)
            {
                visual.transform.localPosition = visualRestPosition + Vector3.up *
                    GetBounceHeight(elapsed, dropDuration, jumpHeight,
                        secondBounceHeightRatio, secondBounceDurationRatio);
                float squash = landingSquashStrength * GetLandingSquash(elapsed, dropDuration,
                    secondBounceDurationRatio, landingSquashDuration);
                visual.transform.localScale = Vector3.Scale(visualRestScale,
                    new Vector3(1f + squash, 1f - squash, 1f));
            }
            UpdateSprite();
        }

        public void BeginAttraction()
        {
            if (!CanCollect) return;
            isAttracting = true;
            if (visual != null)
            {
                visual.transform.localPosition = visualRestPosition;
                visual.transform.localScale = visualRestScale;
            }
        }

        public void SetAbsorptionProgress(float progress)
        {
            if (!isAttracting || visual == null) return;
            visual.transform.localScale = visualRestScale *
                GetAbsorptionScale(progress, absorptionShrinkStart, absorptionEndScale);
        }

        public void PlayCollection(Transform target, SpriteRenderer targetBody)
        {
            if (isCollecting) return;
            isCollecting = true;
            collectionElapsed = 0f;
            collectionTarget = target;
            collectionTargetBody = targetBody;
            foreach (Collider2D pickupCollider in GetComponentsInChildren<Collider2D>())
                pickupCollider.enabled = false;
            UpdateCollection(0f);
        }

        private void UpdateCollection(float deltaTime)
        {
            if (collectionTarget != null && collectionTarget.gameObject.activeInHierarchy)
            {
                Vector3 targetPosition = collectionTargetBody != null && collectionTargetBody.sprite != null
                    ? collectionTargetBody.bounds.center : collectionTarget.position;
                targetPosition.z = transform.position.z;
                transform.position = targetPosition;
            }
            collectionElapsed += deltaTime;
            int index = GetCollectionFrameIndex(collectionElapsed, spawnFrames?.Length ?? 0, spawnFramesPerSecond);
            if (index < 0 || visual == null)
            {
                Destroy(gameObject);
                return;
            }
            // Spawn is top row right-to-left; collection is that same sequence in reverse.
            visual.sprite = spawnFrames[index];
        }

        public static int GetCollectionFrameIndex(float time, int frameCount, float framesPerSecond)
        {
            if (frameCount <= 0) return -1;
            float fps = Mathf.Max(1f, framesPerSecond);
            if (time >= frameCount / fps) return -1;
            return frameCount - 1 - Mathf.Min(frameCount - 1, Mathf.FloorToInt(Mathf.Max(0f, time) * fps));
        }

        public static float GetAbsorptionScale(float progress, float shrinkStart, float endScale)
        {
            float start = Mathf.Clamp(shrinkStart, 0f, 0.99f);
            float amount = Mathf.Clamp01((progress - start) / (1f - start));
            return Mathf.SmoothStep(1f, Mathf.Clamp(endScale, 0.05f, 1f), amount);
        }

        public static float GetLandingSquash(float time, float firstDuration, float secondDurationRatio,
            float recoveryDuration)
        {
            firstDuration = Mathf.Max(0.01f, firstDuration);
            float secondLanding = firstDuration * (1f + Mathf.Clamp(secondDurationRatio, 0.1f, 1f));
            recoveryDuration = Mathf.Max(0.01f, recoveryDuration);
            if (time >= secondLanding)
                return 0.5f * (1f - Mathf.Clamp01((time - secondLanding) / recoveryDuration));
            if (time >= firstDuration)
                return 1f - Mathf.Clamp01((time - firstDuration) / recoveryDuration);
            return 0f;
        }

        public static float GetBounceHeight(float time, float firstDuration, float firstHeight,
            float secondHeightRatio, float secondDurationRatio)
        {
            time = Mathf.Max(0f, time);
            firstDuration = Mathf.Max(0.01f, firstDuration);
            float height = Mathf.Max(0f, firstHeight);
            float duration = firstDuration;
            if (time >= firstDuration)
            {
                time -= firstDuration;
                duration *= Mathf.Clamp(secondDurationRatio, 0.1f, 1f);
                height *= Mathf.Clamp(secondHeightRatio, 0.01f, 0.99f);
            }
            float progress = Mathf.Clamp01(time / duration);
            return 4f * height * progress * (1f - progress);
        }

        private void UpdateSprite()
        {
            if (visual == null) return;
            int spawnCount = spawnFrames?.Length ?? 0;
            int index = GetFrameIndex(elapsed, spawnCount, loopFrames?.Length ?? 0,
                spawnFramesPerSecond, loopFramesPerSecond);
            if (index >= 0)
                visual.sprite = index < spawnCount ? spawnFrames[index] : loopFrames[index - spawnCount];
        }

        public static int GetFrameIndex(float time, int spawnCount, int loopCount, float spawnFps, float loopFps)
        {
            time = Mathf.Max(0f, time);
            float spawnDuration = spawnCount / Mathf.Max(1f, spawnFps);
            if (time < spawnDuration)
                return Mathf.Min(spawnCount - 1, Mathf.FloorToInt(time * Mathf.Max(1f, spawnFps)));
            if (loopCount > 0)
                return spawnCount + Mathf.FloorToInt((time - spawnDuration) * Mathf.Max(1f, loopFps)) % loopCount;
            return spawnCount - 1;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent]
    public sealed class BossGameMasterDeathSequence : MonoBehaviour
    {
        [Serializable]
        public sealed class EffectClip
        {
            public Sprite[] frames;
            public Vector2 visibleSize = Vector2.one;
        }

        [SerializeField] private EffectClip[] effects;
        [SerializeField] private Sprite deathPose;
        [SerializeField, Min(0.5f)] private float duration = 5f;
        [SerializeField, Min(1f)] private float framesPerSecond = 20f;
        [SerializeField] private Vector2 spawnInterval = new Vector2(0.015f, 0.025f);
        [SerializeField, Range(0.05f, 1.5f)] private float relativeEffectSize = 0.4f;
        [SerializeField, Min(0.05f)] private float initialSpeedMultiplier = 0.06f;
        [SerializeField, Min(0.05f)] private float finalSpeedMultiplier = 1.65f;
        [SerializeField, Min(0f)] private float slowStartDuration = 1.5f;
        [SerializeField, Min(1f)] private float accelerationPower = 2.5f;
        [SerializeField, Range(0f, 1f)] private float explosionSpread = 0.7f;

        private sealed class Burst
        {
            public SpriteRenderer Renderer;
            public EffectClip Clip;
            public float StartedAt;
        }

        private readonly List<Burst> bursts = new List<Burst>();
        private readonly List<Collider2D> colliders = new List<Collider2D>();
        private readonly List<bool> colliderEnabled = new List<bool>();
        private readonly List<int> clipBag = new List<int>();
        private SpriteRenderer body;
        private Sprite originalSprite;
        private Color originalColor;
        private bool originalRendererEnabled;
        private Animator animator;
        private float animatorSpeed;
        private bool animatorEnabled;
        private Rigidbody2D physicsBody;
        private bool originalSimulated;
        private Coroutine routine;
        private bool playing;
        private Vector3 frozenPosition;
        private Quaternion frozenRotation;
        private Vector2[] vertices;
        private ushort[] triangles;
        private float[] areas;
        private float totalArea;

        public bool HasEffects
        {
            get
            {
                if (effects == null) return false;
                foreach (var clip in effects)
                    if (clip != null && clip.frames != null && clip.frames.Length > 0) return true;
                return false;
            }
        }

        public void Play(SpriteRenderer renderer, Action onComplete)
        {
            ResetForReuse();
            body = renderer;
            if (body == null || body.sprite == null || !HasEffects)
            {
                onComplete?.Invoke();
                return;
            }
            originalColor = body.color;
            originalSprite = body.sprite;
            originalRendererEnabled = body.enabled;
            animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animatorSpeed = animator.speed;
                animatorEnabled = animator.enabled;
                animator.speed = 0f;
                animator.enabled = false;
            }
            // Set the final pose after disabling the animator, before measuring its mesh.
            // A pending attack/idle transition must not replace the sprite on the next frame.
            if (deathPose != null) body.sprite = deathPose;
            body.color = originalColor;
            physicsBody = GetComponent<Rigidbody2D>();
            if (physicsBody != null) { originalSimulated = physicsBody.simulated; physicsBody.simulated = false; }
            foreach (var collider in GetComponentsInChildren<Collider2D>(true))
            {
                colliders.Add(collider);
                colliderEnabled.Add(collider.enabled);
                collider.enabled = false;
            }
            frozenPosition = transform.position;
            frozenRotation = transform.rotation;
            playing = true;
            CacheBodyMesh();
            routine = StartCoroutine(Run(onComplete));
        }

        private void CacheBodyMesh()
        {
            vertices = body.sprite.vertices;
            triangles = body.sprite.triangles;
            areas = new float[triangles.Length / 3];
            totalArea = 0f;
            for (int i = 0; i < areas.Length; i++)
            {
                Vector2 a = vertices[triangles[i * 3]];
                Vector2 b = vertices[triangles[i * 3 + 1]];
                Vector2 c = vertices[triangles[i * 3 + 2]];
                totalArea += Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) * 0.5f;
                areas[i] = totalArea;
            }
        }

        private Vector3 RandomBodyPoint()
        {
            if (areas.Length == 0 || totalArea <= 0f) return body.bounds.center;
            float target = Random.value * totalArea;
            int triangle = 0;
            while (triangle < areas.Length - 1 && areas[triangle] < target) triangle++;
            Vector2 a = vertices[triangles[triangle * 3]];
            Vector2 b = vertices[triangles[triangle * 3 + 1]];
            Vector2 c = vertices[triangles[triangle * 3 + 2]];
            float root = Mathf.Sqrt(Random.value);
            float mix = Random.value;
            Vector2 local = a * (1f - root) + b * (root * (1f - mix)) + c * (root * mix);
            if (body.flipX) local.x = -local.x;
            if (body.flipY) local.y = -local.y;
            Vector3 point = body.transform.TransformPoint(local);
            return Vector3.Lerp(body.bounds.center, point, Mathf.Clamp01(explosionSpread));
        }

        private EffectClip NextClip()
        {
            if (clipBag.Count == 0)
                for (int i = 0; i < effects.Length; i++)
                    if (effects[i] != null && effects[i].frames != null && effects[i].frames.Length > 0) clipBag.Add(i);
            int choice = Random.Range(0, clipBag.Count);
            int index = clipBag[choice];
            clipBag.RemoveAt(choice);
            return effects[index];
        }

        private void SpawnBurst(float elapsed)
        {
            var clip = NextClip();
            var effect = new GameObject("GameMaster Death Burst");
            effect.transform.SetParent(transform, false);
            effect.transform.position = RandomBodyPoint();
            effect.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-35f, 35f));
            float bodySize = Mathf.Min(body.bounds.size.x, body.bounds.size.y);
            float visibleSize = Mathf.Max(0.01f, clip.visibleSize.x, clip.visibleSize.y);
            effect.transform.localScale = Vector3.one * (Mathf.Max(0.1f, bodySize) * relativeEffectSize * Random.Range(0.8f, 1.35f) / visibleSize);
            var visual = effect.AddComponent<SpriteRenderer>();
            visual.sprite = clip.frames[0];
            visual.sortingLayerID = body.sortingLayerID;
            visual.sortingOrder = body.sortingOrder + 10;
            bursts.Add(new Burst { Renderer = visual, Clip = clip, StartedAt = elapsed });
        }

        private IEnumerator Run(Action onComplete)
        {
            float elapsed = 0f;
            float nextBurst = 0f;
            float length = Mathf.Max(0.5f, duration);
            float fps = Mathf.Max(1f, framesPerSecond);
            float longestClip = 0f;
            foreach (var clip in effects)
                if (clip != null && clip.frames != null) longestClip = Mathf.Max(longestClip, clip.frames.Length / fps);
            float spawnUntil = Mathf.Max(0f, length - longestClip);
            float minimumInterval = Mathf.Max(0.005f, Mathf.Min(spawnInterval.x, spawnInterval.y));
            float maximumInterval = Mathf.Max(minimumInterval, Mathf.Max(spawnInterval.x, spawnInterval.y));
            while (elapsed < length || bursts.Count > 0)
            {
                // Start one burst at a time rather than releasing a backlog together.
                if (elapsed <= spawnUntil && elapsed >= nextBurst)
                {
                    SpawnBurst(elapsed);
                    float speed = GetBurstSpeed(elapsed, spawnUntil);
                    float interval = Random.Range(minimumInterval, maximumInterval) / speed;
                    // Carry fractional timing forward without spawning twice in one frame or while paused.
                    nextBurst = Mathf.Max(nextBurst + interval, elapsed + 0.001f);
                }
                for (int i = bursts.Count - 1; i >= 0; i--)
                {
                    var burst = bursts[i];
                    int frame = Mathf.FloorToInt((elapsed - burst.StartedAt) * fps);
                    if (frame >= burst.Clip.frames.Length)
                    {
                        Destroy(burst.Renderer.gameObject);
                        bursts.RemoveAt(i);
                    }
                    else burst.Renderer.sprite = burst.Clip.frames[frame];
                }
                float alpha = 1f - Mathf.InverseLerp(length - 0.45f, length, elapsed);
                Color bodyColor = elapsed < 1.5f ? originalColor : Color.black;
                bodyColor.a = originalColor.a * alpha;
                body.color = bodyColor;
                elapsed += Time.deltaTime;
                yield return null;
            }
            body.enabled = false;
            routine = null;
            onComplete?.Invoke();
        }

        private float GetBurstSpeed(float elapsed, float spawnUntil)
        {
            float slowEnd = Mathf.Clamp(slowStartDuration, 0f, spawnUntil);
            float progress = spawnUntil > slowEnd ? Mathf.Clamp01((elapsed - slowEnd) / (spawnUntil - slowEnd)) : 1f;
            float acceleration = Mathf.Pow(progress, Mathf.Max(1f, accelerationPower));
            return Mathf.Max(0.05f, Mathf.Lerp(initialSpeedMultiplier, finalSpeedMultiplier, acceleration));
        }

        private void LateUpdate()
        {
            if (playing) transform.SetPositionAndRotation(frozenPosition, frozenRotation);
        }

        public void ResetForReuse()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            foreach (var burst in bursts)
                if (burst.Renderer != null) { burst.Renderer.gameObject.SetActive(false); Destroy(burst.Renderer.gameObject); }
            bursts.Clear();
            clipBag.Clear();
            if (playing)
            {
                if (body != null)
                {
                    body.sprite = originalSprite;
                    body.color = originalColor;
                    body.enabled = originalRendererEnabled;
                }
                if (animator != null)
                {
                    animator.speed = animatorSpeed;
                    animator.enabled = animatorEnabled;
                }
                if (physicsBody != null) physicsBody.simulated = originalSimulated;
                for (int i = 0; i < colliders.Count; i++)
                    if (colliders[i] != null) colliders[i].enabled = colliderEnabled[i];
            }
            colliders.Clear();
            colliderEnabled.Clear();
            playing = false;
        }

        private void OnDisable() => ResetForReuse();
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Player
{
    /// <summary>
    /// 플레이어의 대시 출발 먼지와 달리기 먼지를 월드 고정 스프라이트로 재생합니다.
    /// 생성한 SpriteRenderer를 풀로 재사용하며 비활성화·파괴·씬 전환 시 모두 정리합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerDustVFX : MonoBehaviour
    {
        private const int SortingOrderOffset = -1;
        private const float DashDustDownOffset = 4f / 32f;
        private const float RunDustBackOffset = 0.18f;
        private const float RunDustDownOffset = 5f / 32f;
        private const float VelocityThresholdSqr = 0.01f;

        [Header("참조")]
        [SerializeField] private SpriteRenderer sourceRenderer;
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private PlayerEightDirectionSprite eightDirectionSprite;

        [Header("대시 출발 먼지")]
        [SerializeField] private Sprite[] dashDustFrames;
        [SerializeField, Min(0.01f)] private float dashDustFrameDuration = 0.05f;

        [Header("달리기 먼지")]
        [SerializeField] private Sprite[] runDustFrames;
        [SerializeField, Min(0.01f)] private float runDustFrameDuration = 0.06f;
        [SerializeField, Min(0.05f)] private float runDustInterval = 0.4f;

        private readonly List<DustInstance> activeDusts = new List<DustInstance>();
        private readonly Stack<DustInstance> inactiveDusts = new Stack<DustInstance>();

        private Transform dustRoot;
        private bool wasRunning;
        private float runDustTimer;

        private sealed class DustInstance
        {
            public readonly GameObject root;
            public readonly SpriteRenderer renderer;
            public Sprite[] frames;
            public float frameDuration;
            public float elapsed;
            public Vector3 worldPosition;
            public Quaternion worldRotation;

            public DustInstance(GameObject root, SpriteRenderer renderer)
            {
                this.root = root;
                this.renderer = renderer;
            }
        }

        private void Awake()
        {
            CacheReferences();
        }

        private void Update()
        {
            Step(Time.deltaTime);
        }

        private void LateUpdate()
        {
            SyncWorldPoses();
        }

        /// <summary>대시 시작 순간에 출발 먼지를 1회 재생합니다.</summary>
        public void PlayDashDust(Vector2 direction)
        {
            CacheReferences();
            if (sourceRenderer == null || dashDustFrames == null || dashDustFrames.Length == 0) return;
            if (eightDirectionSprite != null && (!eightDirectionSprite.IsActive || eightDirectionSprite.IsMountPoseActive)) return;

            Vector2 dir = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : (sourceRenderer.flipX ? Vector2.left : Vector2.right);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Vector3 spawnPos = new Vector3(
                transform.position.x,
                transform.position.y - DashDustDownOffset,
                sourceRenderer.transform.position.z);

            SpawnDust(dashDustFrames, dashDustFrameDuration, spawnPos, Quaternion.Euler(0f, 0f, angle), flipX: false);
        }

        /// <summary>달리기 먼지를 지정한 이동 방향으로 1회 즉시 재생합니다.</summary>
        public void PlayRunDust(Vector2 moveDirection)
        {
            CacheReferences();
            if (sourceRenderer == null || runDustFrames == null || runDustFrames.Length == 0) return;
            if (eightDirectionSprite != null &&
                (!eightDirectionSprite.IsActive || eightDirectionSprite.IsMountPoseActive ||
                 eightDirectionSprite.ExternalVerticalOffset > 0.0001f))
            {
                return;
            }

            Vector2 dir = moveDirection.sqrMagnitude > 0.0001f ? moveDirection.normalized : Vector2.right;
            Vector3 spawnPos = new Vector3(
                transform.position.x - dir.x * RunDustBackOffset,
                transform.position.y - dir.y * RunDustBackOffset - RunDustDownOffset,
                sourceRenderer.transform.position.z);
            bool flipX = dir.x < -0.01f;

            SpawnDust(runDustFrames, runDustFrameDuration, spawnPos, Quaternion.identity, flipX);
        }

        /// <summary>검증 등에서 지정한 시간만큼 먼지 애니메이션을 진행합니다.</summary>
        public void StepForVerification(float deltaTime)
        {
            UpdateActiveDusts(deltaTime);
            SyncWorldPoses();
        }

        private void Step(float deltaTime)
        {
            UpdateActiveDusts(deltaTime);
            UpdateRunDust(deltaTime);
        }

        private void UpdateRunDust(float deltaTime)
        {
            CacheReferences();
            bool canEmitRunDust = CanEmitRunDust(out Vector2 velocity);
            if (!canEmitRunDust)
            {
                wasRunning = false;
                runDustTimer = 0f;
                return;
            }

            if (!wasRunning)
            {
                wasRunning = true;
                runDustTimer = Mathf.Max(0.05f, runDustInterval);
                PlayRunDust(velocity);
                return;
            }

            runDustTimer -= deltaTime;
            if (runDustTimer <= 0f)
            {
                PlayRunDust(velocity);
                runDustTimer += Mathf.Max(0.05f, runDustInterval);
            }
        }

        private bool CanEmitRunDust(out Vector2 velocity)
        {
            velocity = Vector2.zero;
            if (sourceRenderer == null || runDustFrames == null || runDustFrames.Length == 0) return false;
            if (rb == null) return false;
            if (playerController != null && (playerController.IsDashing || playerController.IsKnockedBack)) return false;
            if (eightDirectionSprite != null &&
                (!eightDirectionSprite.IsActive || eightDirectionSprite.IsMountPoseActive ||
                 eightDirectionSprite.ExternalVerticalOffset > 0.0001f))
            {
                return false;
            }

            velocity = rb.velocity;
            return velocity.sqrMagnitude > VelocityThresholdSqr;
        }

        private void SpawnDust(Sprite[] frames, float frameDuration, Vector3 worldPos, Quaternion worldRot, bool flipX)
        {
            EnsureDustRoot();
            DustInstance dust = inactiveDusts.Count > 0 ? inactiveDusts.Pop() : CreateDust();
            dust.frames = frames;
            dust.frameDuration = Mathf.Max(0.01f, frameDuration);
            dust.elapsed = 0f;
            dust.worldPosition = worldPos;
            dust.worldRotation = worldRot;

            dust.renderer.sprite = frames[0];
            dust.renderer.flipX = flipX;
            dust.renderer.flipY = false;
            dust.renderer.color = Color.white;
            dust.renderer.sortingLayerID = sourceRenderer.sortingLayerID;
            dust.renderer.sortingOrder = sourceRenderer.sortingOrder + SortingOrderOffset;
            if (sourceRenderer.sharedMaterial != null)
            {
                dust.renderer.sharedMaterial = sourceRenderer.sharedMaterial;
            }

            ApplyDustWorldPose(dust);
            dust.root.SetActive(true);
            activeDusts.Add(dust);
        }

        private void UpdateActiveDusts(float deltaTime)
        {
            for (int i = activeDusts.Count - 1; i >= 0; i--)
            {
                DustInstance dust = activeDusts[i];
                dust.elapsed += deltaTime;
                int frame = Mathf.FloorToInt(dust.elapsed / dust.frameDuration);
                if (dust.frames == null || frame >= dust.frames.Length)
                {
                    dust.frames = null;
                    dust.root.SetActive(false);
                    activeDusts.RemoveAt(i);
                    inactiveDusts.Push(dust);
                    continue;
                }

                dust.renderer.sprite = dust.frames[frame];
            }
        }

        private void SyncWorldPoses()
        {
            for (int i = 0; i < activeDusts.Count; i++)
            {
                ApplyDustWorldPose(activeDusts[i]);
            }
        }

        private static void ApplyDustWorldPose(DustInstance dust)
        {
            Transform t = dust.root.transform;
            t.SetPositionAndRotation(dust.worldPosition, dust.worldRotation);
            Transform parent = t.parent;
            if (parent != null)
            {
                Vector3 ps = parent.lossyScale;
                t.localScale = new Vector3(
                    Mathf.Abs(ps.x) > 0.0001f ? 1f / ps.x : 1f,
                    Mathf.Abs(ps.y) > 0.0001f ? 1f / ps.y : 1f,
                    1f);
            }
            else
            {
                t.localScale = Vector3.one;
            }
        }

        private void CacheReferences()
        {
            if (sourceRenderer == null) sourceRenderer = GetComponent<SpriteRenderer>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (eightDirectionSprite == null) eightDirectionSprite = GetComponent<PlayerEightDirectionSprite>();
        }

        private void EnsureDustRoot()
        {
            if (dustRoot != null) return;
            GameObject root = new GameObject("Player Dust VFX");
            dustRoot = root.transform;
            dustRoot.SetParent(transform, false);
        }

        private DustInstance CreateDust()
        {
            GameObject root = new GameObject("Dust");
            root.transform.SetParent(dustRoot, false);
            SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
            root.SetActive(false);
            return new DustInstance(root, renderer);
        }

        private void OnDisable()
        {
            wasRunning = false;
            runDustTimer = 0f;
            for (int i = 0; i < activeDusts.Count; i++)
            {
                DustInstance dust = activeDusts[i];
                dust.frames = null;
                if (dust.root != null) dust.root.SetActive(false);
                inactiveDusts.Push(dust);
            }
            activeDusts.Clear();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < activeDusts.Count; i++)
            {
                DestroyObject(activeDusts[i].root);
            }
            activeDusts.Clear();

            while (inactiveDusts.Count > 0)
            {
                DestroyObject(inactiveDusts.Pop().root);
            }

            if (dustRoot != null)
            {
                DestroyObject(dustRoot.gameObject);
                dustRoot = null;
            }
        }

        private static void DestroyObject(GameObject obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}

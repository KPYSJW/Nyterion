using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    public enum RideDroneShieldVisualState
    {
        Hidden = 0,
        Spawning = 1,
        Looping = 2,
        Breaking = 3
    }

    /// <summary>
    /// 보호막 발생기(DroneShieldCore)의 128x128 23프레임 실드 연출입니다.
    /// 크기(1,1,1), 회전(0), 좌우 반전(false)을 항상 고정하고 드론·캐릭터 앞에 그립니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RideDroneShieldVFX : MonoBehaviour
    {
        private const int SpawnStartFrame = 0;
        private const int SpawnFrameCount = 6;
        private const int LoopStartFrame = 6;
        private const int LoopFrameCount = 8;
        private const int BreakStartFrame = 14;
        private const int BreakFrameCount = 9;

        [Header("렌더러 및 스프라이트 (23프레임: 생성 0-5, 유지 6-13, 파괴 14-22)")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Sprite[] normalFrames;
        [SerializeField] private Sprite[] boostFrames;

        [Header("프레임 시간(초)")]
        [SerializeField, Min(0.01f)] private float spawnFrameDuration = 0.06f;
        [SerializeField, Min(0.01f)] private float loopFrameDuration = 0.11f;
        [SerializeField, Min(0.01f)] private float breakFrameDuration = 0.05f;
        [SerializeField] private int sortingOrderOffset = 4;

        private RideDroneShieldVisualState state = RideDroneShieldVisualState.Hidden;
        private bool useBoostSheet;
        private float elapsed;

        public RideDroneShieldVisualState State => state;
        public bool IsUsingBoostSheet => useBoostSheet;
        public int CurrentFrameIndex { get; private set; }
        public SpriteRenderer Renderer => spriteRenderer;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            HideImmediate();
        }

        public void PlaySpawn(bool boost)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            useBoostSheet = boost;
            state = RideDroneShieldVisualState.Spawning;
            elapsed = 0f;
            if (spriteRenderer != null) spriteRenderer.enabled = true;
            ApplyFixedTransformAndFrame(SpawnStartFrame);
        }

        public void PlayBreak(bool boost)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            useBoostSheet = boost;
            state = RideDroneShieldVisualState.Breaking;
            elapsed = 0f;
            if (spriteRenderer != null) spriteRenderer.enabled = true;
            ApplyFixedTransformAndFrame(BreakStartFrame);
        }

        public void SetBoostStyle(bool boost)
        {
            if (useBoostSheet == boost) return;
            useBoostSheet = boost;
            if (state != RideDroneShieldVisualState.Hidden)
            {
                ApplyFixedTransformAndFrame(CurrentFrameIndex);
            }
        }

        public void HideImmediate()
        {
            state = RideDroneShieldVisualState.Hidden;
            elapsed = 0f;
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = false;
                spriteRenderer.sprite = null;
            }
        }

        public void SyncFollowAndSorting(Vector3 worldCenter, SpriteRenderer playerSprite)
        {
            transform.position = new Vector3(worldCenter.x, worldCenter.y, 0f);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (spriteRenderer != null && playerSprite != null)
            {
                spriteRenderer.sortingLayerID = playerSprite.sortingLayerID;
                spriteRenderer.sortingOrder = playerSprite.sortingOrder + sortingOrderOffset;
                spriteRenderer.flipX = false;
                spriteRenderer.flipY = false;
            }
        }

        public void Step(float deltaTime)
        {
            if (state == RideDroneShieldVisualState.Hidden || deltaTime <= 0f) return;

            elapsed += deltaTime;
            switch (state)
            {
                case RideDroneShieldVisualState.Spawning:
                {
                    int offset = Mathf.FloorToInt(elapsed / spawnFrameDuration);
                    if (offset >= SpawnFrameCount)
                    {
                        state = RideDroneShieldVisualState.Looping;
                        elapsed = 0f;
                        ApplyFixedTransformAndFrame(LoopStartFrame);
                    }
                    else
                    {
                        ApplyFixedTransformAndFrame(SpawnStartFrame + offset);
                    }
                    break;
                }
                case RideDroneShieldVisualState.Looping:
                {
                    int offset = Mathf.FloorToInt(elapsed / loopFrameDuration) % LoopFrameCount;
                    ApplyFixedTransformAndFrame(LoopStartFrame + offset);
                    break;
                }
                case RideDroneShieldVisualState.Breaking:
                {
                    int offset = Mathf.FloorToInt(elapsed / breakFrameDuration);
                    if (offset >= BreakFrameCount)
                    {
                        HideImmediate();
                    }
                    else
                    {
                        ApplyFixedTransformAndFrame(BreakStartFrame + offset);
                    }
                    break;
                }
            }
        }

        private void ApplyFixedTransformAndFrame(int frameIndex)
        {
            CurrentFrameIndex = frameIndex;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (spriteRenderer == null) return;
            spriteRenderer.flipX = false;
            spriteRenderer.flipY = false;

            Sprite[] activeFrames = useBoostSheet && boostFrames != null && boostFrames.Length > 0
                ? boostFrames
                : normalFrames;
            if (activeFrames == null || activeFrames.Length == 0) return;

            int safe = Mathf.Clamp(frameIndex, 0, activeFrames.Length - 1);
            if (activeFrames[safe] != null)
            {
                spriteRenderer.sprite = activeFrames[safe];
            }
        }
    }
}

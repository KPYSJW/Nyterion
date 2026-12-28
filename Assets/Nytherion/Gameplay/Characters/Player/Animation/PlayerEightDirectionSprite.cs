using Nytherion.GamePlay.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nytherion.GamePlay.Characters.Player
{
    /// <summary>
    /// 상자 캐릭터를 마우스 방향에 따라 6방향 또는 8방향으로 표시합니다.
    /// 기존 Animator는 그대로 재생되고, 그 뒤에 스프라이트만 덮어씁니다.
    /// useBoxCharacter를 해제하면 기존 캐릭터와 기존 대쉬 이펙트로 돌아갑니다.
    /// </summary>
    [DefaultExecutionOrder(-100)] // 무기 정렬과 분신이 같은 프레임의 방향을 읽도록 먼저 실행합니다.
    [DisallowMultipleComponent]
    public class PlayerEightDirectionSprite : MonoBehaviour
    {
        private const int DirectionCount = 8;
        private const int IdleFrameCount = 2;
        private const int RunFrameCount = 4;
        private const float DirectionAngle = 360f / DirectionCount;
        // 방향 경계에서 떨리지 않도록 현재 방향을 조금 더 유지합니다.
        private const float DirectionHoldAngle = 6f;
        // 수직에 이만큼 가까우면 좌우를 새로 정하지 않고 보고 있던 쪽을 유지합니다.
        private const float VerticalDeadZone = 0.02f;
        private const float BlinkDuration = 0.12f;

        [Tooltip("해제하면 기존 캐릭터와 기존 대쉬 이펙트를 사용합니다.")]
        [SerializeField] private bool useBoxCharacter = true;
        [Tooltip("켜면 정면 위와 아래 없이 6방향으로 표시합니다. 해제하면 8방향으로 표시합니다.")]
        [SerializeField] private bool useSixDirections = true;

        [Header("참조")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private PlayerController playerController;

        [Header("스프라이트 (아래, 오른쪽 아래, 오른쪽, 오른쪽 위, 위, 왼쪽 위, 왼쪽, 왼쪽 아래 순서)")]
        [Tooltip("8방향 × 2프레임")]
        [SerializeField] private Sprite[] idleSprites;
        [Tooltip("8방향 × 1프레임")]
        [SerializeField] private Sprite[] blinkSprites;
        [Tooltip("8방향 × 4프레임")]
        [SerializeField] private Sprite[] runSprites;
        [Tooltip("8방향 × 1프레임")]
        [SerializeField] private Sprite[] dashSprites;

        [Header("재생 속도")]
        [SerializeField, Min(0.1f)] private float idleFramesPerSecond = 3f;
        [SerializeField, Min(0.1f)] private float runFramesPerSecond = 10f;
        [SerializeField, Min(0.5f)] private float blinkInterval = 3f;

        private int directionIndex = 1;
        private bool wasRunning;
        private float stateTime;

        public bool IsActive => useBoxCharacter && isActiveAndEnabled && spriteRenderer != null &&
            HasSprites(idleSprites, IdleFrameCount) && HasSprites(blinkSprites, 1) &&
            HasSprites(runSprites, RunFrameCount) && HasSprites(dashSprites, 1);

        /// <summary>정면 위와 아래를 빼고 6방향으로 표시하는지 여부입니다.</summary>
        public bool UsesSixDirections => useSixDirections;

        /// <summary>오른쪽 위, 위, 왼쪽 위를 바라보는지 여부입니다.</summary>
        public bool IsFacingUp => directionIndex >= 3 && directionIndex <= 5;

        private void Awake()
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<Animator>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
            if (playerController == null) playerController = GetComponent<PlayerController>();
        }

        private void LateUpdate()
        {
            if (!IsActive) return;

            bool isDashing = playerController != null && playerController.IsDashing;
            if (Time.timeScale > 0f) UpdateDirection(isDashing);

            spriteRenderer.sprite = isDashing
                ? GetSprite(dashSprites, 0)
                : GetLocomotionSprite();
        }

        /// <summary>
        /// 위쪽을 볼 때는 무기를 몸 뒤에, 나머지 방향에서는 몸 앞에 표시합니다.
        /// 자세가 고정된 무기는 무기 데이터의 순서를 그대로 사용합니다.
        /// </summary>
        public int ResolveWeaponSortingOffset(WeaponBase weapon, int defaultOffset)
        {
            if (!IsActive || weapon == null || weapon.OverrideRotation) return defaultOffset;
            return IsFacingUp ? -1 : Mathf.Max(1, defaultOffset);
        }

        private void UpdateDirection(bool isDashing)
        {
            if (isDashing)
            {
                // 대쉬 중에는 마우스가 아니라 이동 방향을 바라봅니다.
                if (rb != null && rb.velocity.sqrMagnitude > 0.01f)
                    directionIndex = ResolveDirection(GetAngle(rb.velocity));
                return;
            }

            Camera mainCamera = Camera.main;
            if (mainCamera == null || Mouse.current == null) return;

            Vector2 mousePosition = Mouse.current.position.ReadValue();
            Vector2 aim = mainCamera.ScreenToWorldPoint(mousePosition) - transform.position;
            if (aim.sqrMagnitude < 0.0001f) return;

            float angle = GetAngle(aim);
            if (ResolveDirection(angle - DirectionHoldAngle) == directionIndex ||
                ResolveDirection(angle + DirectionHoldAngle) == directionIndex) return;
            directionIndex = ResolveDirection(angle);
        }

        private Sprite GetLocomotionSprite()
        {
            bool isRunning = rb != null && rb.velocity.sqrMagnitude > 0.01f &&
                (playerController == null || !playerController.IsKnockedBack);
            if (isRunning != wasRunning)
            {
                wasRunning = isRunning;
                stateTime = 0f;
            }
            else
            {
                stateTime += Time.deltaTime;
            }

            if (isRunning)
                return GetSprite(runSprites, Mathf.FloorToInt(stateTime * runFramesPerSecond) % RunFrameCount);

            // PlayerController가 전투 중 대기 동작을 멈추면 첫 프레임으로 함께 멈춥니다.
            if (animator != null && animator.speed <= 0f)
            {
                stateTime = 0f;
                return GetSprite(idleSprites, 0);
            }

            if (Mathf.Repeat(stateTime, blinkInterval) > blinkInterval - BlinkDuration)
                return GetSprite(blinkSprites, 0);
            return GetSprite(idleSprites, Mathf.FloorToInt(stateTime * idleFramesPerSecond) % IdleFrameCount);
        }

        private Sprite GetSprite(Sprite[] sprites, int frame)
        {
            // PlayerController가 좌우 반전을 켜 둔 상태면 반대쪽 그림을 골라 최종 방향을 맞춥니다.
            // flipX 자체는 분신과 대쉬 이펙트도 사용하므로 바꾸지 않습니다.
            int direction = spriteRenderer.flipX
                ? (DirectionCount - directionIndex) % DirectionCount
                : directionIndex;
            return sprites[frame * DirectionCount + direction];
        }

        private int ResolveDirection(float angle)
        {
            int index = ToDirectionIndex(angle);
            bool isVertical = index == 0 || index == 4;
            if (!useSixDirections || !isVertical) return index;

            // 정면 위와 아래는 좌우 중 가까운 대각선으로 바꿉니다.
            float horizontal = Mathf.Cos(angle * Mathf.Deg2Rad);
            bool faceLeft = Mathf.Abs(horizontal) < VerticalDeadZone ? directionIndex >= 5 : horizontal < 0f;
            if (index == 4) return faceLeft ? 5 : 3;
            return faceLeft ? 7 : 1;
        }

        private static float GetAngle(Vector2 direction)
        {
            return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        private static int ToDirectionIndex(float angle)
        {
            // 아래(-90도)를 0번으로 두고 반시계 방향으로 번호를 매깁니다.
            int index = Mathf.RoundToInt((angle + 90f) / DirectionAngle);
            return (index % DirectionCount + DirectionCount) % DirectionCount;
        }

        private static bool HasSprites(Sprite[] sprites, int frameCount)
        {
            return sprites != null && sprites.Length >= frameCount * DirectionCount;
        }
    }
}

using System;
using System.Collections.Generic;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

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
        private const float DirectionAngle = 360f / DirectionCount;
        // 방향 경계에서 떨리지 않도록 현재 방향을 조금 더 유지합니다.
        private const float DirectionHoldAngle = 6f;
        // 수직에 이만큼 가까우면 좌우를 새로 정하지 않고 보고 있던 쪽을 유지합니다.
        private const float VerticalDeadZone = 0.02f;
        private const float BlinkDuration = 0.12f;
        // 탑승 둥실거림 오프셋은 1/64유닛 단위로 양자화해 런타임 스프라이트 캐시 크기를 제한합니다.
        public const float BobQuantizationStep = 1f / 64f;
        private const int MaxBobQuantizedSteps = 128;
        private const float BobDashDampSpeed = 10f;
        private const float BobResumeSpeed = 6f;

        private readonly struct OffsetSpriteKey : IEquatable<OffsetSpriteKey>
        {
            public readonly Sprite Source;
            public readonly int Step;

            public OffsetSpriteKey(Sprite source, int step)
            {
                Source = source;
                Step = step;
            }

            public bool Equals(OffsetSpriteKey other) => ReferenceEquals(Source, other.Source) && Step == other.Step;

            public override bool Equals(object obj) => obj is OffsetSpriteKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int sourceHash = Source != null ? Source.GetHashCode() : 0;
                    return (sourceHash * 397) ^ Step;
                }
            }
        }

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
        [Tooltip("8방향 × N프레임 (최소 1프레임)")]
        [SerializeField] private Sprite[] idleSprites;
        [Tooltip("8방향 × 1프레임")]
        [SerializeField] private Sprite[] blinkSprites;
        [Tooltip("8방향 × N프레임 (최소 1프레임)")]
        [SerializeField] private Sprite[] runSprites;
        [Tooltip("8방향 × N프레임 (최소 1프레임)")]
        [SerializeField] private Sprite[] dashSprites;

        [Header("재생 속도")]
        [SerializeField, Min(0.1f)] private float idleFramesPerSecond = 3f;
        [SerializeField, Min(0.1f)] private float runFramesPerSecond = 10f;
        [SerializeField, Min(0.5f)] private float blinkInterval = 3f;

        private readonly Dictionary<OffsetSpriteKey, Sprite> offsetSpriteCache = new Dictionary<OffsetSpriteKey, Sprite>();

        private int directionIndex = 1;
        private bool lastFacingLeft;
        private bool wasRunning;
        private bool wasDashing;
        private float stateTime;
        private float dashElapsed;
        private float dashDuration = 0.2f;
        private float lastTrackedDashTime = float.NegativeInfinity;
        private bool hasVerificationAimOverride;
        private Vector2 verificationAimOverride;

        private Object mountOwner;
        private Object externalVerticalOffsetOwner;
        private float externalVerticalOffsetUnits;
        private int externalVerticalOffsetStep;
        private float currentBobAmplitude;
        private float currentBobPeriod;
        private float bobPhase;
        private float currentBobBlend;
        private int currentVerticalOffsetStep;
        private float currentVerticalOffset;
        private Sprite lastBaseSprite;
        private Sprite lastAppliedOffsetSprite;

        public bool IsActive => useBoxCharacter && isActiveAndEnabled && spriteRenderer != null &&
            HasSprites(idleSprites, 1) && HasSprites(blinkSprites, 1) &&
            HasSprites(runSprites, 1) && HasSprites(dashSprites, 1);

        /// <summary>화면에 최종 표시되는 8방향 인덱스입니다. (0:아래, 1:우하, 2:우, 3:우상, 4:위, 5:좌상, 6:좌, 7:좌하)</summary>
        public int DirectionIndex => directionIndex;

        /// <summary>정면 위와 아래를 빼고 6방향으로 표시하는지 여부입니다. 탑승 중에는 8방향을 사용합니다.</summary>
        public bool UsesSixDirections => useSixDirections && mountOwner == null;

        /// <summary>오른쪽 위, 위, 왼쪽 위를 바라보는지 여부입니다.</summary>
        public bool IsFacingUp => directionIndex >= 3 && directionIndex <= 5;

        /// <summary>탑승 무기 장착으로 대기 자세와 둥실거림이 활성화되어 있는지 여부입니다.</summary>
        public bool IsMountPoseActive => mountOwner != null;

        /// <summary>현재 프레임에 캐릭터 스프라이트와 탑승 무기가 공유하는 양자화 Y 오프셋(월드 유닛)입니다.</summary>
        public float CurrentVerticalOffset => currentVerticalOffset;

        /// <summary>현재 둥실거림 적용 비율(0~1)입니다. 대시 중에는 0으로 부드럽게 모입니다.</summary>
        public float CurrentBobBlend => currentBobBlend;

        /// <summary>현재 적용 중인 둥실거림 진폭(월드 유닛)입니다.</summary>
        public float CurrentBobAmplitude => currentBobAmplitude;

        /// <summary>생성되어 캐시된 피벗 오프셋 런타임 스프라이트 수입니다.</summary>
        public int CachedOffsetSpriteCount => offsetSpriteCache.Count;

        /// <summary>둥실거림 피벗 보정 전 원본 스프라이트입니다.</summary>
        public Sprite CurrentBaseSprite => lastBaseSprite;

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
            if (Time.timeScale > 0f)
            {
                UpdateDirection(isDashing);
                AdvanceDashTiming(Time.deltaTime, isDashing);
                AdvanceMountBobbing(Time.deltaTime, isDashing);
            }

            ApplyCurrentSprite(isDashing);
        }

        /// <summary>외부 연출(비상 탈출 낙하산·재탑승 도약 등)로 캐릭터 몸체 스프라이트만 수직으로 띄웁니다.</summary>
        public void SetExternalVerticalOffset(Object owner, float offsetUnits)
        {
            if (owner == null) return;
            externalVerticalOffsetOwner = owner;
            externalVerticalOffsetUnits = Mathf.Max(0f, offsetUnits);
            // 1픽셀(1/32유닛 = BobQuantizationStep * 2) 단위로 양자화해 캐시 스프라이트 수를 제한합니다.
            int pixelSteps = Mathf.Clamp(Mathf.RoundToInt(externalVerticalOffsetUnits * 32f), 0, MaxBobQuantizedSteps / 2);
            externalVerticalOffsetStep = pixelSteps * 2;
            if (IsActive)
            {
                ApplyCurrentSprite(playerController != null && playerController.IsDashing);
            }
        }

        /// <summary>외부 수직 오프셋을 해제합니다.</summary>
        public void ClearExternalVerticalOffset(Object owner)
        {
            if (owner == null || externalVerticalOffsetOwner != owner) return;
            externalVerticalOffsetOwner = null;
            externalVerticalOffsetUnits = 0f;
            externalVerticalOffsetStep = 0;
            if (IsActive)
            {
                ApplyCurrentSprite(playerController != null && playerController.IsDashing);
            }
            else
            {
                RestoreBaseSpriteIfNeeded();
            }
        }

        public float ExternalVerticalOffset => externalVerticalOffsetOwner != null ? externalVerticalOffsetUnits : 0f;

        /// <summary>
        /// 탑승 무기 장착 중 달리기/대시 대신 대기 자세(깜빡임 포함)와 둥실거림을 활성화하거나 해제합니다.
        /// 소유자(owner)가 일치할 때만 해제해 분신이나 이전 무기 파괴가 현재 탑승 상태를 풀지 못하게 합니다.
        /// </summary>
        public void SetMountPose(Object owner, bool active, float bobAmplitude = 0f, float bobPeriod = 0f)
        {
            if (owner == null) return;

            if (active)
            {
                bool changedOwner = mountOwner != owner;
                mountOwner = owner;
                currentBobAmplitude = Mathf.Max(0f, bobAmplitude);
                currentBobPeriod = Mathf.Max(0f, bobPeriod);
                wasRunning = false;
                if (changedOwner)
                {
                    bobPhase = 0f;
                    currentBobBlend = currentBobAmplitude > 0f && currentBobPeriod > 0.001f ? 1f : 0f;
                    currentVerticalOffsetStep = 0;
                    currentVerticalOffset = 0f;
                }

                if (IsActive)
                {
                    ApplyCurrentSprite(playerController != null && playerController.IsDashing);
                }
                return;
            }

            if (mountOwner != owner) return;

            mountOwner = null;
            currentBobAmplitude = 0f;
            currentBobPeriod = 0f;
            bobPhase = 0f;
            currentBobBlend = 0f;
            currentVerticalOffsetStep = 0;
            currentVerticalOffset = 0f;

            if (UsesSixDirections && (directionIndex == 0 || directionIndex == 4))
            {
                bool faceLeft = lastFacingLeft;
                SetDirectionIndex(directionIndex == 4 ? (faceLeft ? 5 : 3) : (faceLeft ? 7 : 1));
                if (IsActive)
                {
                    ApplyCurrentSprite(playerController != null && playerController.IsDashing);
                    return;
                }
            }

            RestoreBaseSpriteIfNeeded();
        }

        /// <summary>
        /// 편집 모드 검증이나 외부 동기화 시 지정한 시간만큼 둥실거림과 스프라이트를 갱신합니다.
        /// </summary>
        public void StepMountPose(float deltaTime, bool isDashing)
        {
            if (!IsActive) return;
            if (deltaTime > 0f)
            {
                AdvanceMountBobbing(deltaTime, isDashing);
            }
            ApplyCurrentSprite(isDashing);
        }

        /// <summary>
        /// 위쪽을 볼 때는 무기를 몸 뒤에, 나머지 방향에서는 몸 앞에 표시합니다.
        /// 근접 쉬는 자세가 활성화된 경우에는 해당 무기의 쉬는 자세 순서를 따릅니다.
        /// 자세가 고정된 무기는 무기 데이터의 순서를 그대로 사용합니다.
        /// </summary>
        public int ResolveWeaponSortingOffset(WeaponBase weapon, int defaultOffset)
        {
            if (!IsActive || weapon == null || weapon.OverrideRotation) return defaultOffset;
            if (!weapon.IsCloneWeapon && weapon is ComboMeleeWeapon melee &&
                melee.TryGetRestSortingOffset(IsFacingUp, out int restOffset))
            {
                return restOffset;
            }
            return IsFacingUp ? -1 : Mathf.Max(1, defaultOffset);
        }

        private void AdvanceDashTiming(float deltaTime, bool isDashing)
        {
            if (!isDashing)
            {
                wasDashing = false;
                dashElapsed = 0f;
                return;
            }

            float currentDashTime = playerController != null ? playerController.LastDashTime : float.NegativeInfinity;
            if (!wasDashing || currentDashTime != lastTrackedDashTime)
            {
                wasDashing = true;
                lastTrackedDashTime = currentDashTime;
                dashElapsed = 0f;
                float speed = playerController != null && playerController.PlayerData != null
                    ? playerController.PlayerData.dashSpeed : 0f;
                float distance = playerController != null ? playerController.DashDistance : 0f;
                dashDuration = speed > 0.001f && distance > 0f ? distance / speed : 0.2f;
            }
            else if (deltaTime > 0f)
            {
                dashElapsed += deltaTime;
            }
        }

        private Sprite GetDashSprite()
        {
            int frameCount = GetFrameCount(dashSprites);
            if (frameCount <= 1) return GetSprite(dashSprites, 0);
            float ratio = dashDuration > 0.0001f ? Mathf.Clamp01(dashElapsed / dashDuration) : 1f;
            int frame = Mathf.Min(Mathf.FloorToInt(ratio * frameCount), frameCount - 1);
            return GetSprite(dashSprites, frame);
        }

        private void AdvanceMountBobbing(float deltaTime, bool isDashing)
        {
            if (mountOwner == null || currentBobAmplitude <= 0f || currentBobPeriod <= 0.001f)
            {
                currentBobBlend = 0f;
                currentVerticalOffsetStep = 0;
                currentVerticalOffset = 0f;
                return;
            }

            if (deltaTime <= 0f) return;

            if (isDashing)
            {
                currentBobBlend = Mathf.MoveTowards(currentBobBlend, 0f, deltaTime * BobDashDampSpeed);
            }
            else
            {
                currentBobBlend = Mathf.MoveTowards(currentBobBlend, 1f, deltaTime * BobResumeSpeed);
                bobPhase += deltaTime * (Mathf.PI * 2f / currentBobPeriod);
                if (bobPhase >= Mathf.PI * 2f)
                {
                    bobPhase %= Mathf.PI * 2f;
                }
            }

            float rawOffset = Mathf.Sin(bobPhase) * currentBobAmplitude * currentBobBlend;
            int step = Mathf.Clamp(
                Mathf.RoundToInt(rawOffset / BobQuantizationStep),
                -MaxBobQuantizedSteps,
                MaxBobQuantizedSteps);
            currentVerticalOffsetStep = step;
            currentVerticalOffset = step * BobQuantizationStep;
        }

        private void ApplyCurrentSprite(bool isDashing)
        {
            bool airborne = externalVerticalOffsetOwner != null && externalVerticalOffsetStep > 0;
            Sprite baseSprite = (mountOwner != null || airborne)
                ? GetIdleSprite()
                : (isDashing ? GetDashSprite() : GetLocomotionSprite());

            lastBaseSprite = baseSprite;
            int totalStep = (mountOwner != null ? currentVerticalOffsetStep : 0) +
                (externalVerticalOffsetOwner != null ? externalVerticalOffsetStep : 0);
            if (totalStep != 0)
            {
                Sprite offsetSprite = GetVerticalOffsetSprite(baseSprite, totalStep);
                lastAppliedOffsetSprite = offsetSprite;
                spriteRenderer.sprite = offsetSprite;
            }
            else
            {
                lastAppliedOffsetSprite = null;
                spriteRenderer.sprite = baseSprite;
            }
        }

        private void RestoreBaseSpriteIfNeeded()
        {
            if (spriteRenderer != null && lastBaseSprite != null &&
                (lastAppliedOffsetSprite == null || ReferenceEquals(spriteRenderer.sprite, lastAppliedOffsetSprite)))
            {
                spriteRenderer.sprite = lastBaseSprite;
            }
            lastAppliedOffsetSprite = null;
        }

        private Sprite GetVerticalOffsetSprite(Sprite source, int offsetStep)
        {
            if (source == null || offsetStep == 0 || source.texture == null)
            {
                return source;
            }

            int clampedStep = Mathf.Clamp(offsetStep, -MaxBobQuantizedSteps, MaxBobQuantizedSteps);
            OffsetSpriteKey key = new OffsetSpriteKey(source, clampedStep);
            if (offsetSpriteCache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            Rect rect = source.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return source;
            }

            float offsetUnits = clampedStep * BobQuantizationStep;
            float ppu = source.pixelsPerUnit > 0f ? source.pixelsPerUnit : 32f;
            // 스프라이트를 위로(+offsetUnits) 올리려면 피벗을 아래로(-offsetUnits * ppu) 이동합니다.
            Vector2 normalizedPivot = new Vector2(
                source.pivot.x / rect.width,
                (source.pivot.y - offsetUnits * ppu) / rect.height);

            Sprite created = Sprite.Create(
                source.texture,
                rect,
                normalizedPivot,
                ppu,
                0,
                SpriteMeshType.FullRect);
            created.name = $"{source.name}_Bob_{clampedStep}";
            created.hideFlags = HideFlags.DontSave;
            offsetSpriteCache[key] = created;
            return created;
        }

        /// <summary>
        /// 대시 시작 프레임 등 LateUpdate 이전에 최신 시선 방향을 즉시 반영합니다.
        /// </summary>
        public void SyncDirectionNow()
        {
            if (!IsActive || Time.timeScale <= 0f) return;
            bool isDashing = playerController != null && playerController.IsDashing;
            UpdateDirection(isDashing);
        }

        /// <summary>
        /// 발사 직전 등 목표 조준 벡터가 이미 계산된 경우 해당 조준 방향으로 즉시 동기화합니다.
        /// </summary>
        public void SyncDirectionNow(Vector2 aimOverride)
        {
            if (!IsActive || Time.timeScale <= 0f) return;
            if (aimOverride.sqrMagnitude > 0.0001f)
            {
                UpdateDirectionFromAim(aimOverride);
                return;
            }
            SyncDirectionNow();
        }

        /// <summary>
        /// 편집 모드 검증 중 에디터 실제 마우스 위치 대신 고정 조준 벡터를 사용하도록 설정합니다.
        /// </summary>
        public void SetAimOverrideForVerification(Vector2 aim)
        {
            hasVerificationAimOverride = true;
            verificationAimOverride = aim;
        }

        /// <summary>
        /// 편집 모드 검증용 조준 고정을 해제하고 기본 마우스 입력으로 되돌립니다.
        /// </summary>
        public void ClearAimOverrideForVerification()
        {
            hasVerificationAimOverride = false;
            verificationAimOverride = Vector2.zero;
        }

        private bool TryGetAimVector(out Vector2 aim)
        {
            if (hasVerificationAimOverride)
            {
                aim = verificationAimOverride;
                return true;
            }

            Camera mainCamera = Camera.main;
            if (mainCamera == null || Mouse.current == null)
            {
                aim = Vector2.zero;
                return false;
            }

            Vector2 mousePosition = Mouse.current.position.ReadValue();
            aim = mainCamera.ScreenToWorldPoint(mousePosition) - transform.position;
            return true;
        }

        private void UpdateDirection(bool isDashing)
        {
            if (isDashing && mountOwner == null)
            {
                // 비탑승 대쉬 중에는 마우스가 아니라 이동 방향을 바라봅니다.
                if (rb != null && rb.velocity.sqrMagnitude > 0.01f)
                    SetDirectionIndex(ResolveDirection(GetAngle(rb.velocity)));
                return;
            }

            if (!TryGetAimVector(out Vector2 aim)) return;
            UpdateDirectionFromAim(aim);
        }

        private void UpdateDirectionFromAim(Vector2 aim)
        {
            if (aim.sqrMagnitude < 0.0001f) return;

            float angle = GetAngle(aim);
            if (ResolveDirection(angle - DirectionHoldAngle) == directionIndex ||
                ResolveDirection(angle + DirectionHoldAngle) == directionIndex) return;
            SetDirectionIndex(ResolveDirection(angle));
        }

        private void SetDirectionIndex(int newIndex)
        {
            directionIndex = newIndex;
            if (newIndex >= 5) lastFacingLeft = true;
            else if (newIndex >= 1 && newIndex <= 3) lastFacingLeft = false;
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
            {
                int runFrameCount = Mathf.Max(1, GetFrameCount(runSprites));
                return GetSprite(runSprites, Mathf.FloorToInt(stateTime * runFramesPerSecond) % runFrameCount);
            }

            return GetIdleSpriteInternal(advanceTime: false);
        }

        private Sprite GetIdleSprite()
        {
            // 탑승 중에는 대기 프레임 진행과 눈 깜빡임 없이 현재 방향의 첫 프레임으로 고정합니다.
            if (wasRunning)
            {
                wasRunning = false;
                stateTime = 0f;
            }
            return GetSprite(idleSprites, 0);
        }

        private Sprite GetIdleSpriteInternal(bool advanceTime)
        {
            if (advanceTime)
            {
                stateTime += Time.deltaTime;
            }

            // PlayerController가 전투 중 대기 동작을 멈추면 첫 프레임으로 함께 멈춥니다.
            if (animator != null && animator.speed <= 0f)
            {
                stateTime = 0f;
                return GetSprite(idleSprites, 0);
            }

            if (Mathf.Repeat(stateTime, blinkInterval) > blinkInterval - BlinkDuration)
                return GetSprite(blinkSprites, 0);
            int idleFrameCount = Mathf.Max(1, GetFrameCount(idleSprites));
            return GetSprite(idleSprites, Mathf.FloorToInt(stateTime * idleFramesPerSecond) % idleFrameCount);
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
            if (!UsesSixDirections || !isVertical) return index;

            // 정면 위와 아래는 좌우 중 가까운 대각선으로 바꿉니다.
            float horizontal = Mathf.Cos(angle * Mathf.Deg2Rad);
            bool fallbackLeft = directionIndex >= 5 || (directionIndex == 0 || directionIndex == 4 ? lastFacingLeft : false);
            bool faceLeft = Mathf.Abs(horizontal) < VerticalDeadZone ? fallbackLeft : horizontal < 0f;
            if (index == 4) return faceLeft ? 5 : 3;
            return faceLeft ? 7 : 1;
        }

        private void OnDisable()
        {
            externalVerticalOffsetOwner = null;
            externalVerticalOffsetUnits = 0f;
            externalVerticalOffsetStep = 0;
            RestoreBaseSpriteIfNeeded();
        }

        private void OnDestroy()
        {
            RestoreBaseSpriteIfNeeded();
            foreach (Sprite runtimeSprite in offsetSpriteCache.Values)
            {
                if (runtimeSprite == null) continue;
                if (Application.isPlaying) Destroy(runtimeSprite);
                else DestroyImmediate(runtimeSprite);
            }
            offsetSpriteCache.Clear();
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

        private static int GetFrameCount(Sprite[] sprites)
        {
            return sprites != null ? sprites.Length / DirectionCount : 0;
        }

        private static bool HasSprites(Sprite[] sprites, int frameCount)
        {
            return sprites != null && sprites.Length >= frameCount * DirectionCount;
        }
    }
}

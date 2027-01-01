using Nytherion.Core.Data;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Player;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace Nytherion.GamePlay.Characters.Player
{
    public class PlayerController : MonoBehaviour
    {
        [Header("Components")]
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Animator animator;

        [Header("전투 후 대기 애니메이션")]
        [Tooltip("마지막 공격·차징·피격 이후 idle 애니메이션을 다시 재생하기까지의 시간(초)")]
        [SerializeField, Min(0f)] private float idleAnimationResumeDelay = 3f;

        [Header("발걸음 효과음")]
        [Tooltip("이동 시 번갈아 재생할 발걸음 효과음 후보입니다.")]
        [SerializeField] private AudioClip[] footstepClips;
        [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.45f;
        [Tooltip("한 발걸음 효과음이 재생되기까지 이동해야 하는 월드 거리입니다.")]
        [SerializeField, Min(0.1f)] private float footstepDistance = 1.25f;

        private AudioSource footstepAudioSource;
        private Vector2 lastFootstepPosition;
        private bool hasFootstepPosition;
        private float footstepDistanceAccumulated;
        private int lastFootstepClipIndex = -1;

        private PlayerCombat playerCombat;
        private float lastCombatActivityTime = float.NegativeInfinity;
        private string requestedAnimationName = "Idle";
        private bool isIdlePoseFrozen;
        private float animationSpeedBeforeFreeze = 1f;

        public Vector2 MoveInput
        {
            get
            {
                if (inputManager == null)
                {
                    Debug.LogWarning("[PlayerController] MoveInput - inputManager is null!");
                    return Vector2.zero;
                }
                return inputManager.MoveInput;
            }
        }
        public bool IsDashPressed => inputManager?.Dash ?? false;
        public PlayerData PlayerData => playerManager?.currentPlayerData;
        public float DashDistance => playerManager != null ? playerManager.EffectiveDashDistance : 0f;

        public bool IsFacingRight { get; private set; } = true;
        public bool IsDashing { get; set; } = false;
        public bool IsKnockedBack { get; private set; } = false;
        public float LastDashTime { get; set; } = -999f;
        public bool IsExternalControlLocked => externalControlLocks.Count > 0;

        private readonly List<object> externalControlLocks = new List<object>(2);

        public void SetExternalControlLock(object source, bool locked)
        {
            if (source == null) return;
            if (locked)
            {
                if (!externalControlLocks.Contains(source))
                {
                    externalControlLocks.Add(source);
                }
                if (IsDashing)
                {
                    ChangeState(new IdleState());
                }
                if (rb != null)
                {
                    rb.velocity = Vector2.zero;
                }
            }
            else
            {
                externalControlLocks.Remove(source);
            }
        }

        private InputManager inputManager;
        private PlayerManager playerManager;
        private PlayerState currentState;
        private bool isInitialized = false;
        public bool IsInitialized => isInitialized;
        private Vector2 knockbackVelocity;
        private float knockbackDuration;
        private float knockbackTimeRemaining;
        private readonly List<DashColliderState> dashColliderStates = new();
        private readonly Collider2D[] dashOverlapResults = new Collider2D[64];
        private Coroutine dashCollisionRestoreCoroutine;
        private PlayerHealth playerHealth;
        private bool dashProtectionActive;
        private bool wasInvulnerableBeforeDash;
        private LayerMask dashEnemyCollisionMask;

        private readonly struct DashColliderState
        {
            public readonly Collider2D Collider;
            public readonly int OriginalExcludeLayers;

            public DashColliderState(Collider2D collider, int originalExcludeLayers)
            {
                Collider = collider;
                OriginalExcludeLayers = originalExcludeLayers;
            }
        }


        public void Construct(InputManager inputManager, PlayerManager playerManager)
        {
            this.inputManager = inputManager;
            this.playerManager = playerManager;
        }

        private void Start()
        {
            playerCombat = GetComponent<PlayerCombat>();
            StartCoroutine(InitializeWhenReady());
        }

        private void LateUpdate()
        {
            if (playerCombat != null && playerCombat.IsAttackActive)
            {
                NotifyCombatActivity();
            }

            UpdateIdleAnimation();
            UpdateFootstepAudio();
        }

        private void UpdateFootstepAudio()
        {
            if (footstepAudioSource != null && footstepAudioSource.isPlaying)
            {
                footstepAudioSource.volume = UserSettings.GetSfxVolume();
            }

            Vector2 currentPosition = transform.position;
            if (!hasFootstepPosition)
            {
                lastFootstepPosition = currentPosition;
                hasFootstepPosition = true;
                return;
            }

            float movedDistance = Vector2.Distance(currentPosition, lastFootstepPosition);
            lastFootstepPosition = currentPosition;

            if (!isInitialized || IsDashing || IsKnockedBack || Time.timeScale <= 0f ||
                footstepClips == null || footstepClips.Length == 0 ||
                MoveInput.sqrMagnitude <= 0.01f || movedDistance <= 0.0001f)
            {
                if (MoveInput.sqrMagnitude <= 0.01f)
                {
                    // 다시 걷기 시작할 때 첫 발걸음이 자연스럽게 일찍 나오도록 절반 정도 채워 둡니다.
                    footstepDistanceAccumulated = footstepDistance * 0.55f;
                }
                return;
            }

            footstepDistanceAccumulated += movedDistance;
            if (footstepDistanceAccumulated < footstepDistance) return;
            footstepDistanceAccumulated -= footstepDistance;

            PlayFootstepClip();
        }

        private void PlayFootstepClip()
        {
            float sfxVolume = UserSettings.GetSfxVolume();
            float gain = Mathf.Clamp01(footstepVolume);
            if (sfxVolume <= 0f || gain <= 0f) return;

            int validCount = 0;
            int singleIndex = -1;
            for (int i = 0; i < footstepClips.Length; i++)
            {
                if (footstepClips[i] != null)
                {
                    validCount++;
                    singleIndex = i;
                }
            }

            if (validCount == 0) return;

            int chosenIndex = singleIndex;
            if (validCount > 1)
            {
                bool hasPrev = lastFootstepClipIndex >= 0 && lastFootstepClipIndex < footstepClips.Length &&
                    footstepClips[lastFootstepClipIndex] != null;
                int pick = UnityEngine.Random.Range(0, hasPrev ? validCount - 1 : validCount);
                int seen = 0;
                for (int i = 0; i < footstepClips.Length; i++)
                {
                    if (footstepClips[i] == null) continue;
                    if (hasPrev && i == lastFootstepClipIndex) continue;
                    if (seen == pick)
                    {
                        chosenIndex = i;
                        break;
                    }
                    seen++;
                }
            }

            lastFootstepClipIndex = chosenIndex;
            AudioClip clip = footstepClips[chosenIndex];
            if (clip == null) return;

            if (footstepAudioSource == null)
            {
                footstepAudioSource = gameObject.AddComponent<AudioSource>();
                footstepAudioSource.playOnAwake = false;
                footstepAudioSource.loop = false;
                footstepAudioSource.spatialBlend = 0f;
                footstepAudioSource.dopplerLevel = 0f;
                footstepAudioSource.priority = 180;
            }

            footstepAudioSource.volume = sfxVolume;
            footstepAudioSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
            footstepAudioSource.PlayOneShot(clip, gain);
        }

        public void NotifyCombatActivity()
        {
            lastCombatActivityTime = Time.time;
        }

        private void UpdateIdleAnimation()
        {
            if (animator == null) return;

            bool isIdle = requestedAnimationName == "Idle" ||
                requestedAnimationName.StartsWith("Idle_");
            bool shouldFreeze = !IsDashing && isIdle &&
                ((playerCombat != null && playerCombat.IsAttackActive) ||
                 Time.time - lastCombatActivityTime < idleAnimationResumeDelay);

            if (shouldFreeze && !isIdlePoseFrozen)
            {
                animationSpeedBeforeFreeze = animator.speed;
                isIdlePoseFrozen = true;
                animator.speed = 0f;
                // 전투 중 정지 자세는 idle 클립의 첫 프레임으로 고정합니다.
                animator.Play(requestedAnimationName, 0, 0f);
                animator.Update(0f);
            }
            else if (!shouldFreeze)
            {
                RestoreAnimationSpeed();
            }
        }

        private void RestoreAnimationSpeed()
        {
            if (!isIdlePoseFrozen) return;

            if (animator != null)
            {
                animator.speed = animationSpeedBeforeFreeze;
            }
            isIdlePoseFrozen = false;
        }

        private IEnumerator InitializeWhenReady()
        {

            int waitCount = 0;
            while (inputManager == null || playerManager == null)
            {
                waitCount++;

                yield return null;
            }

            waitCount = 0;
            while (playerManager.currentPlayerData == null)
            {
                waitCount++;

                yield return null;
            }

            if (rb == null)
            {
                rb = GetComponent<Rigidbody2D>();
                if (rb == null)
                {
                    yield break;
                }
            }

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }


            ChangeState(new IdleState());
            isInitialized = true;
        }
        private void Update()
        {
            if (!isInitialized)
            {
                return;
            }

            if (inputManager == null || playerManager == null || currentState == null)
            {
                return;
            }

            Vector2 moveInput = MoveInput;

            if (IsExternalControlLocked)
            {
                return;
            }

            if (IsKnockedBack)
            {
                HandleSpriteFlip();
                return;
            }

            currentState.Execute(this);
            HandleSpriteFlip();
        }

        private void FixedUpdate()
        {
            if (!isInitialized)
            {
                return;
            }

            if (inputManager == null)
            {
                return;
            }

            if (IsExternalControlLocked)
            {
                if (rb != null) rb.velocity = Vector2.zero;
                return;
            }

            if (IsKnockedBack)
            {
                UpdateKnockback();
                return;
            }

            HandleMovement();
        }

        public void HandleMovement()
        {
            if (IsDashing || IsKnockedBack || IsExternalControlLocked)
            {
                return;
            }

            if (rb == null)
            {
                return;
            }

            Vector2 moveInput = MoveInput;
            if (moveInput.magnitude > 0.1f) // 입력이 있을 때만 로그
            {
                Vector2 finalVelocity = moveInput * PlayerData.moveSpeed;

                rb.velocity = finalVelocity;

            }
            else
            {
                rb.velocity = Vector2.zero;
            }
        }

        public void ApplyKnockback(Vector2 direction, float speed, float duration)
        {
            if (rb == null || direction.sqrMagnitude <= 0.001f || speed <= 0f)
            {
                return;
            }

            if (IsDashing)
            {
               return;
            }

            knockbackDuration = Mathf.Max(0.01f, duration);
            knockbackTimeRemaining = knockbackDuration;
            knockbackVelocity = direction.normalized * speed;
            IsKnockedBack = true;
            rb.velocity = knockbackVelocity;
        }

        private void UpdateKnockback()
        {
            if (rb == null)
            {
                IsKnockedBack = false;
                return;
            }

            knockbackTimeRemaining -= Time.fixedDeltaTime;

            if (knockbackTimeRemaining <= 0f)
            {
                IsKnockedBack = false;
                knockbackVelocity = Vector2.zero;
                rb.velocity = Vector2.zero;
                return;
            }

            float remainingRatio = knockbackTimeRemaining / knockbackDuration;
            rb.velocity = knockbackVelocity * remainingRatio;
        }
        private void HandleSpriteFlip()
        {
            if (Camera.main == null || inputManager == null) return;

            Vector2 mouseScreenPos = inputManager.MousePosition;
            Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(new Vector3(mouseScreenPos.x, mouseScreenPos.y, 0f));

            if (mouseWorldPos.x > transform.position.x && !IsFacingRight)
            {
                IsFacingRight = true;
                spriteRenderer.flipX = false;
            }
            else if (mouseWorldPos.x < transform.position.x && IsFacingRight)
            {
                IsFacingRight = false;
                spriteRenderer.flipX = true;
            }
        }
        public void ApplyDashVelocity()
        {
            Vector2 dashDirection = MoveInput.normalized;
            if (dashDirection == Vector2.zero)
            {
                dashDirection = IsFacingRight ? Vector2.right : Vector2.left;
            }
            rb.velocity = dashDirection * PlayerData.dashSpeed;
        }

        public void BeginDashProtection()
        {
            if (!dashProtectionActive)
            {
                playerHealth ??= GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    wasInvulnerableBeforeDash = playerHealth.IsInvulnerable;
                    playerHealth.SetInvulnerable(true);
                }

                dashProtectionActive = true;
            }

            if (dashColliderStates.Count > 0)
                return;

            dashEnemyCollisionMask = LayerMask.GetMask("Enemy", "FlyingBody");
            Collider2D[] playerColliders = GetComponents<Collider2D>();
            foreach (Collider2D playerCollider in playerColliders)
            {
                if (playerCollider == null || playerCollider.isTrigger)
                    continue;

                int originalExcludeLayers = playerCollider.excludeLayers;
                dashColliderStates.Add(
                    new DashColliderState(playerCollider, originalExcludeLayers));
                playerCollider.excludeLayers =
                    originalExcludeLayers | dashEnemyCollisionMask.value;
            }
        }

        public void EndDashProtection()
        {
            if (dashProtectionActive)
            {
                playerHealth ??= GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.SetInvulnerable(wasInvulnerableBeforeDash);
                }

                dashProtectionActive = false;
            }

            RestoreSeparatedDashCollisions();
            if (dashColliderStates.Count > 0 && dashCollisionRestoreCoroutine == null)
            {
                dashCollisionRestoreCoroutine =
                    StartCoroutine(RestoreDashCollisionsWhenSeparated());
            }
        }

        private IEnumerator RestoreDashCollisionsWhenSeparated()
        {
            WaitForFixedUpdate waitForFixedUpdate = new WaitForFixedUpdate();

            while (dashColliderStates.Count > 0)
            {
                yield return waitForFixedUpdate;

                if (dashProtectionActive)
                    continue;

                RestoreSeparatedDashCollisions();
            }

            dashCollisionRestoreCoroutine = null;
        }

        private void RestoreSeparatedDashCollisions()
        {
            if (dashProtectionActive || IsOverlappingDashEnemy())
                return;

            RestoreAllDashCollisions();
        }

        private bool IsOverlappingDashEnemy()
        {
            ContactFilter2D contactFilter = new ContactFilter2D();
            contactFilter.SetLayerMask(dashEnemyCollisionMask);
            contactFilter.useTriggers = false;

            foreach (DashColliderState state in dashColliderStates)
            {
                Collider2D playerCollider = state.Collider;
                if (playerCollider == null || !playerCollider.isActiveAndEnabled)
                    continue;

                if (playerCollider.OverlapCollider(
                        contactFilter,
                        dashOverlapResults) > 0)
                    return true;
            }

            return false;
        }

        private void RestoreAllDashCollisions()
        {
            foreach (DashColliderState state in dashColliderStates)
            {
                if (state.Collider != null)
                {
                    state.Collider.excludeLayers = state.OriginalExcludeLayers;
                }
            }

            dashColliderStates.Clear();
            dashCollisionRestoreCoroutine = null;
        }

        public void NotifyDashStarted()
        {
            playerManager?.EventManager?.TriggerPlayerDashStarted();
        }

        public void ChangeState(PlayerState newState)
        {
            currentState?.Exit(this);

            currentState = newState;
            currentState.Enter(this);
        }
        public void PlayAnimation(string animationName)
        {
            RestoreAnimationSpeed();
            requestedAnimationName = animationName;
            animator.Play(animationName);
            UpdateIdleAnimation();
        }

        public void HandleSkillInput(int index)
        {
            
        }

        private void OnDisable()
        {
            externalControlLocks.Clear();
            RestoreAnimationSpeed();
            if (dashProtectionActive)
            {
                playerHealth ??= GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.SetInvulnerable(wasInvulnerableBeforeDash);
                }

                dashProtectionActive = false;
            }

            RestoreAllDashCollisions();
        }

    }
}

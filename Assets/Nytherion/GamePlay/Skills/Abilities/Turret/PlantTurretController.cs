using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 씨앗 비행 → 자라남 → 대기/공격 → 역재생 소멸 수명을 관리하는 공통 식물 컨트롤러입니다.
    /// 식물 이름 분기 없이 PlantTurretData와 PlantAttackBehavior 부품으로 동작합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlantTurretController : MonoBehaviour
    {
        private enum State
        {
            Flying,
            Growing,
            Idle,
            Attacking,
            Despawning
        }

        private const int EightDirCount = 8;
        private const float EightDirAngle = 360f / EightDirCount;
        private const float SixDirHoldAngle = 6f;
        private const float SixDirVerticalDeadZone = 0.02f;

        [SerializeField] private SpriteRenderer visualRenderer;

        private static readonly Collider2D[] EnemyBuffer = new Collider2D[24];

        private PlantTurretData data;
        private PlantTurretRuntime ownerRuntime;
        private Transform ownerTransform;
        private PlayerManager ownerPlayerManager;
        private ObjectPoolManager returnPool;
        private string poolTag;

        private State state;
        private bool isInitialized;
        private bool isReturning;
        private int relicLevel = 1;

        private Vector3 launchPosition;
        private Vector3 landingPosition;
        private Vector3 visualRestLocalPosition;
        private bool visualRestCached;

        private float phaseElapsed;
        private float lifetimeRemaining;
        private float attackCooldownRemaining;
        private float idleElapsed;
        private float attackAnimationSpeed = 1f;
        private bool attackFiredThisCycle;

        private Transform lockedTarget;
        private Vector3 lockedTargetAimPos;
        private Vector3 lockedTargetFootPos;
        private int lockedTargetSortingLayerId;
        private int lockedTargetSortingOrder;

        // 1방향(flipX) 또는 6방향(directionSetIndex 0=RD, 1=R, 2=RU + flipX) 상태
        private int currentSixDirIndex = 1; // 1=RD
        private int currentDirSetIndex;
        private bool facingLeft;
        private bool lastSixDirFacingLeft;

        // RU 빛줄기 뒤 표시용 일시적 정렬 상승
        private float sortingBoostRemaining;
        private int boostedSortingOrder;
        private bool hasSortingBoost;

        public PlantTurretData Data => data;
        public bool IsDespawning => state == State.Despawning || isReturning || !isInitialized;

        private void Awake()
        {
            CacheVisual();
        }

        public void Initialize(
            PlantTurretData plantData,
            PlantTurretRuntime runtime,
            PlayerManager playerManager,
            int level,
            ObjectPoolManager pool,
            string tag)
        {
            CacheVisual();
            data = plantData;
            ownerRuntime = runtime;
            ownerPlayerManager = playerManager;
            ownerTransform = playerManager != null ? playerManager.transform : (runtime != null ? runtime.transform : null);
            relicLevel = Mathf.Max(1, level);
            returnPool = pool;
            poolTag = tag;

            isInitialized = true;
            isReturning = false;
            phaseElapsed = 0f;
            idleElapsed = 0f;
            lifetimeRemaining = data != null ? Mathf.Max(0.1f, data.duration) : 10f;
            attackCooldownRemaining = 0f;
            attackAnimationSpeed = 1f;
            attackFiredThisCycle = false;
            lockedTarget = null;
            lockedTargetAimPos = Vector3.zero;
            lockedTargetFootPos = Vector3.zero;
            lockedTargetSortingLayerId = 0;
            lockedTargetSortingOrder = GroundDepthSorting.WorldOrder;

            currentSixDirIndex = 1; // RD
            currentDirSetIndex = 0;
            facingLeft = false;
            lastSixDirFacingLeft = false;
            ClearSortingBoost();

            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.identity;
            if (visualRenderer != null)
            {
                visualRenderer.transform.localPosition = visualRestLocalPosition;
                visualRenderer.transform.localScale = Vector3.one;
                visualRenderer.transform.localRotation = Quaternion.identity;
                visualRenderer.flipX = false;
                visualRenderer.flipY = false;
                visualRenderer.color = Color.white;
                visualRenderer.enabled = true;
            }

            if (TryGetComponent(out Rigidbody2D rb))
            {
                rb.velocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.gravityScale = 0f;
            }

            GroundDepthSorting.Attach(gameObject, visualRenderer, null, rootIsFoot: true);
        }

        public void UpdateLevel(int newLevel)
        {
            relicLevel = Mathf.Max(1, newLevel);
        }

        public void Deploy(Vector3 startPos, Vector3 destinationPos)
        {
            launchPosition = startPos;
            landingPosition = destinationPos;
            transform.position = startPos;
            phaseElapsed = 0f;
            state = State.Flying;

            UpdateFacingSingle(destinationPos - startPos);
            ApplySeedFrame(0f);
        }

        /// <summary>
        /// 최대 수 초과·수명 만료·유물 해제 시 자라남을 거꾸로 재생하며 소멸합니다.
        /// 소멸 중에는 공격하지 않으며 최대 수에 포함되지 않습니다.
        /// </summary>
        public void BeginDespawn()
        {
            if (!isInitialized || isReturning || state == State.Despawning) return;

            // 아직 씨앗으로 날아가는 중이었다면 즉시 풀로 반환합니다.
            if (state == State.Flying)
            {
                ReturnToPool();
                return;
            }

            state = State.Despawning;
            phaseElapsed = 0f;
            lockedTarget = null;
            attackFiredThisCycle = false;
            ClearSortingBoost();
            ResetVisualOffset();

            if (data == null || data.growFrames == null || data.growFrames.Length == 0)
            {
                ReturnToPool();
                return;
            }

            if (data.directionMode == PlantDirectionMode.SixDirection && visualRenderer != null)
            {
                visualRenderer.flipX = false;
            }
            ApplyReverseGrowFrame(0f);
        }

        public void BoostSortingAboveBeam(int order, float duration)
        {
            boostedSortingOrder = order;
            sortingBoostRemaining = Mathf.Max(sortingBoostRemaining, duration);
            hasSortingBoost = true;
            ApplySortingBoost(order);
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (!isInitialized || data == null) return;

            if (hasSortingBoost)
            {
                sortingBoostRemaining -= dt;
                if (sortingBoostRemaining <= 0f) ClearSortingBoost();
            }

            switch (state)
            {
                case State.Flying:
                    UpdateFlying(dt);
                    break;
                case State.Growing:
                    UpdateGrowing(dt);
                    break;
                case State.Idle:
                    UpdateLifetime(dt);
                    if (state != State.Idle) return;
                    UpdateIdle(dt);
                    break;
                case State.Attacking:
                    UpdateLifetime(dt);
                    if (state != State.Attacking) return;
                    UpdateAttacking(dt);
                    break;
                case State.Despawning:
                    UpdateDespawning(dt);
                    break;
            }
        }

        private void UpdateFlying(float dt)
        {
            phaseElapsed += dt;
            float flightDuration = Mathf.Max(0.05f, data.throwFlightDuration);
            float progress = Mathf.Clamp01(phaseElapsed / flightDuration);
            transform.position = Vector3.Lerp(launchPosition, landingPosition, progress);

            if (visualRenderer != null && visualRenderer.transform != transform)
            {
                visualRenderer.transform.localPosition = visualRestLocalPosition +
                    Vector3.up * (4f * progress * (1f - progress) * data.throwFlightHeight);
            }

            ApplySeedFrame(phaseElapsed);

            if (progress >= 1f)
            {
                transform.position = landingPosition;
                ResetVisualOffset();
                phaseElapsed = 0f;
                state = State.Growing;
                if (data.directionMode == PlantDirectionMode.SixDirection && visualRenderer != null)
                {
                    visualRenderer.flipX = false;
                }
                ApplyGrowFrame(0f);
            }
        }

        private void UpdateGrowing(float dt)
        {
            phaseElapsed += dt;
            float growDuration = data.GrowDuration;
            ApplyGrowFrame(phaseElapsed);

            if (phaseElapsed >= growDuration)
            {
                state = State.Idle;
                idleElapsed = 0f;
                // 착지+자라남이 0.5초라 첫 공격이 늦어지지 않게 첫 공격 대기에서 보정치를 뺍니다.
                attackCooldownRemaining = Mathf.Max(0f, data.attackInterval - data.firstAttackDelayReduction);
                UpdateIdleFacing();
                ApplyIdleFrame(0f);
            }
        }

        private void UpdateLifetime(float dt)
        {
            lifetimeRemaining -= dt;
            if (lifetimeRemaining <= 0f)
            {
                ownerRuntime?.NotifyPlantDespawning(this);
                BeginDespawn();
            }
        }

        private void UpdateIdle(float dt)
        {
            idleElapsed += dt;
            Transform closest = UpdateIdleFacing();
            ApplyIdleFrame(idleElapsed);

            attackCooldownRemaining = Mathf.Max(0f, attackCooldownRemaining - dt);
            if (attackCooldownRemaining <= 0f && closest != null)
            {
                StartAttack(closest);
            }
        }

        private Transform UpdateIdleFacing()
        {
            Transform closest = PlantPlacementUtility.FindClosestEnemy(transform.position, data.attackRange, EnemyBuffer);
            if (closest != null)
            {
                Vector3 aimPos = PlantPlacementUtility.GetTargetAimCenter(closest);
                UpdateFacingForMode(aimPos - transform.position);
            }
            return closest;
        }

        private void StartAttack(Transform target)
        {
            lockedTarget = target;
            lockedTargetAimPos = PlantPlacementUtility.GetTargetAimCenter(target);
            lockedTargetFootPos = PlantPlacementUtility.GetTargetFootPosition(target);
            PlantPlacementUtility.ResolveVisualSorting(target, out lockedTargetSortingLayerId, out lockedTargetSortingOrder);
            UpdateFacingForMode(lockedTargetAimPos - transform.position);

            PlantDirectionSprites dirSet = data.GetDirectionSet(currentDirSetIndex);
            int frameCount = dirSet != null && dirSet.attackFrames != null ? dirSet.attackFrames.Length : 0;
            float baseDuration = frameCount > 0 ? frameCount / Mathf.Max(1f, data.attackFps) : 0.4f;
            float interval = Mathf.Max(0.05f, data.attackInterval);
            // 공격 간격이 동작 길이보다 짧아져도 공격이 끊기거나 피해가 빠지지 않도록 재생 속도를 맞춥니다.
            attackAnimationSpeed = baseDuration > interval ? baseDuration / interval : 1f;

            state = State.Attacking;
            phaseElapsed = 0f;
            attackFiredThisCycle = false;
            attackCooldownRemaining = interval;

            ApplyAttackFrame(0);
        }

        private void UpdateAttacking(float dt)
        {
            // 공격 시작부터 다음 공격 시작까지가 attackInterval이 되도록 공격 중에도 쿨타임을 줄입니다.
            attackCooldownRemaining = Mathf.Max(0f, attackCooldownRemaining - dt);
            phaseElapsed += dt * attackAnimationSpeed;

            if (!attackFiredThisCycle && IsTargetAlive(lockedTarget))
            {
                lockedTargetAimPos = PlantPlacementUtility.GetTargetAimCenter(lockedTarget);
                lockedTargetFootPos = PlantPlacementUtility.GetTargetFootPosition(lockedTarget);
                PlantPlacementUtility.ResolveVisualSorting(lockedTarget, out lockedTargetSortingLayerId, out lockedTargetSortingOrder);
            }

            // 공격 중에는 방향을 고정합니다(6방향 명세 및 일관된 공격 모션).
            PlantDirectionSprites dirSet = data.GetDirectionSet(currentDirSetIndex);
            Sprite[] frames = dirSet != null ? dirSet.attackFrames : null;
            int frameCount = frames != null ? frames.Length : 0;
            float fps = Mathf.Max(1f, data.attackFps);

            int frameIndex = frameCount > 0
                ? Mathf.Min(frameCount - 1, Mathf.FloorToInt(phaseElapsed * fps))
                : 0;
            ApplyAttackFrame(frameIndex);

            float fireTime = data.attackFireFrameIndex / fps;
            if (!attackFiredThisCycle && phaseElapsed >= fireTime)
            {
                attackFiredThisCycle = true;
                ExecuteAttack(dirSet);
            }

            float attackDuration = frameCount > 0 ? frameCount / fps : 0.4f;
            if (phaseElapsed >= attackDuration)
            {
                if (!attackFiredThisCycle)
                {
                    attackFiredThisCycle = true;
                    ExecuteAttack(dirSet);
                }

                state = State.Idle;
                idleElapsed = 0f;
                lockedTarget = null;
                attackAnimationSpeed = 1f;

                if (attackCooldownRemaining <= 0f)
                {
                    Transform nextTarget = UpdateIdleFacing();
                    if (nextTarget != null)
                    {
                        StartAttack(nextTarget);
                        return;
                    }
                }
                ApplyIdleFrame(0f);
            }
        }

        private void ExecuteAttack(PlantDirectionSprites dirSet)
        {
            if (data.attackBehavior == null) return;

            if (IsTargetAlive(lockedTarget))
            {
                lockedTargetAimPos = PlantPlacementUtility.GetTargetAimCenter(lockedTarget);
                lockedTargetFootPos = PlantPlacementUtility.GetTargetFootPosition(lockedTarget);
                PlantPlacementUtility.ResolveVisualSorting(lockedTarget, out lockedTargetSortingLayerId, out lockedTargetSortingOrder);
            }
            else
            {
                // 준비 동작 중 대상이 죽었거나 사라졌으면 사거리 안의 가장 가까운 산 적으로 바꿉니다.
                Transform replacement = PlantPlacementUtility.FindClosestEnemy(transform.position, data.attackRange, EnemyBuffer);
                if (replacement != null)
                {
                    lockedTarget = replacement;
                    lockedTargetAimPos = PlantPlacementUtility.GetTargetAimCenter(replacement);
                    lockedTargetFootPos = PlantPlacementUtility.GetTargetFootPosition(replacement);
                    PlantPlacementUtility.ResolveVisualSorting(replacement, out lockedTargetSortingLayerId, out lockedTargetSortingOrder);
                }
                else
                {
                    // 사거리 안에 남은 적이 없으면 마지막으로 본 발밑 위치에서 피해 없이 재생합니다.
                    lockedTarget = null;
                }
            }

            Vector2 localFire = dirSet != null ? dirSet.fireOffset : Vector2.zero;
            if (facingLeft) localFire.x = -localFire.x;
            Vector3 fireWorldPos = transform.position + new Vector3(localFire.x, localFire.y, 0f);

            float effectSize = ownerPlayerManager != null && ownerPlayerManager.currentPlayerData != null
                ? Mathf.Max(0.01f, ownerPlayerManager.currentPlayerData.projectileSizeMultiplier)
                : 1f;

            PlantAttackContext context = new PlantAttackContext
            {
                Owner = ownerTransform,
                SourceTransform = transform,
                SourceRenderer = visualRenderer,
                FireWorldPosition = fireWorldPos,
                Target = lockedTarget,
                TargetAimPosition = lockedTargetAimPos,
                TargetFootPosition = lockedTargetFootPos,
                FallbackSortingLayerId = lockedTargetSortingLayerId,
                FallbackSortingOrder = lockedTargetSortingOrder,
                Damage = data.GetDamageForLevel(relicLevel),
                Range = data.attackRange,
                EffectSizeMultiplier = effectSize,
                ObstacleLayers = data.obstacleLayers,
                RenderBehindSource = dirSet != null && dirSet.renderAttackBehindPlant,
                EffectSpriteOverride = null,
                EffectPrefabOverride = null,
                Pool = returnPool != null ? returnPool : ObjectPoolManager.Instance
            };

            data.attackBehavior.Execute(in context);
            ownerRuntime?.NotifyPlantAttacked(new PlantAttackEventArgs(this, data, data.attackBehavior, context));
        }

        private static bool IsTargetAlive(Transform target)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;
            Nytherion.GamePlay.Characters.Enemy.EnemyBase enemy = target.GetComponentInParent<Nytherion.GamePlay.Characters.Enemy.EnemyBase>();
            return enemy == null || !enemy.isDead;
        }

        private void UpdateDespawning(float dt)
        {
            phaseElapsed += dt;
            float duration = data.GrowDuration;
            if (phaseElapsed >= duration)
            {
                ReturnToPool();
                return;
            }

            ApplyReverseGrowFrame(phaseElapsed);
        }

        private void UpdateFacingForMode(Vector3 delta)
        {
            if (data.directionMode == PlantDirectionMode.SixDirection)
                UpdateFacingSixDirection(delta);
            else
                UpdateFacingSingle(delta);
        }

        private void UpdateFacingSingle(Vector3 delta)
        {
            float deadZone = data != null ? data.facingDeadZoneX : 0.15f;
            if (Mathf.Abs(delta.x) > deadZone)
            {
                facingLeft = delta.x < 0f;
            }
            currentDirSetIndex = 0;
            if (visualRenderer != null) visualRenderer.flipX = facingLeft;
        }

        private void UpdateFacingSixDirection(Vector3 delta)
        {
            Vector2 aim = new Vector2(delta.x, delta.y);
            if (aim.sqrMagnitude < 0.0001f) return;

            float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            if (ResolveSixDirection(angle - SixDirHoldAngle) != currentSixDirIndex &&
                ResolveSixDirection(angle + SixDirHoldAngle) != currentSixDirIndex)
            {
                currentSixDirIndex = ResolveSixDirection(angle);
                if (currentSixDirIndex >= 5) lastSixDirFacingLeft = true;
                else if (currentSixDirIndex >= 1 && currentSixDirIndex <= 3) lastSixDirFacingLeft = false;
            }

            // 8방향 인덱스(1:RD, 2:R, 3:RU, 5:LU, 6:L, 7:LD)를 3방향 세트(0:RD, 1:R, 2:RU) + flipX로 변환
            switch (currentSixDirIndex)
            {
                case 1: currentDirSetIndex = 0; facingLeft = false; break;
                case 7: currentDirSetIndex = 0; facingLeft = true; break;
                case 2: currentDirSetIndex = 1; facingLeft = false; break;
                case 6: currentDirSetIndex = 1; facingLeft = true; break;
                case 3: currentDirSetIndex = 2; facingLeft = false; break;
                case 5: currentDirSetIndex = 2; facingLeft = true; break;
                default: currentDirSetIndex = 0; facingLeft = lastSixDirFacingLeft; break;
            }

            if (visualRenderer != null) visualRenderer.flipX = facingLeft;
        }

        private int ResolveSixDirection(float angle)
        {
            int index = Mathf.RoundToInt((angle + 90f) / EightDirAngle);
            index = (index % EightDirCount + EightDirCount) % EightDirCount;
            if (index != 0 && index != 4) return index;

            float horizontal = Mathf.Cos(angle * Mathf.Deg2Rad);
            bool fallbackLeft = currentSixDirIndex >= 5 ||
                ((currentSixDirIndex == 0 || currentSixDirIndex == 4) && lastSixDirFacingLeft);
            bool faceLeft = Mathf.Abs(horizontal) < SixDirVerticalDeadZone ? fallbackLeft : horizontal < 0f;
            if (index == 4) return faceLeft ? 5 : 3;
            return faceLeft ? 7 : 1;
        }

        private void ApplySeedFrame(float time)
        {
            if (visualRenderer == null || data.seedFrames == null || data.seedFrames.Length == 0) return;
            int index = Mathf.FloorToInt(time * Mathf.Max(1f, data.seedFps)) % data.seedFrames.Length;
            visualRenderer.sprite = data.seedFrames[index];
        }

        private void ApplyGrowFrame(float time)
        {
            if (visualRenderer == null || data.growFrames == null || data.growFrames.Length == 0) return;
            int index = Mathf.Min(data.growFrames.Length - 1, Mathf.FloorToInt(time * Mathf.Max(1f, data.growFps)));
            visualRenderer.sprite = data.growFrames[index];
        }

        private void ApplyReverseGrowFrame(float time)
        {
            if (visualRenderer == null || data.growFrames == null || data.growFrames.Length == 0) return;
            int step = Mathf.Min(data.growFrames.Length - 1, Mathf.FloorToInt(time * Mathf.Max(1f, data.growFps)));
            int index = (data.growFrames.Length - 1) - step;
            visualRenderer.sprite = data.growFrames[index];
        }

        private void ApplyIdleFrame(float time)
        {
            if (visualRenderer == null) return;
            PlantDirectionSprites dirSet = data.GetDirectionSet(currentDirSetIndex);
            if (dirSet == null || dirSet.idleFrames == null || dirSet.idleFrames.Length == 0) return;
            int index = Mathf.FloorToInt(time * Mathf.Max(1f, data.idleFps)) % dirSet.idleFrames.Length;
            visualRenderer.sprite = dirSet.idleFrames[index];
        }

        private void ApplyAttackFrame(int frameIndex)
        {
            if (visualRenderer == null) return;
            PlantDirectionSprites dirSet = data.GetDirectionSet(currentDirSetIndex);
            if (dirSet == null || dirSet.attackFrames == null || dirSet.attackFrames.Length == 0) return;
            int clamped = Mathf.Clamp(frameIndex, 0, dirSet.attackFrames.Length - 1);
            visualRenderer.sprite = dirSet.attackFrames[clamped];
        }

        private void ApplySortingBoost(int order)
        {
            SortingGroup group = PlantPlacementUtility.FindOutermostSortingGroup(transform);
            if (group != null) group.sortingOrder = order;
        }

        private void ClearSortingBoost()
        {
            if (!hasSortingBoost) return;
            hasSortingBoost = false;
            sortingBoostRemaining = 0f;
            SortingGroup group = PlantPlacementUtility.FindOutermostSortingGroup(transform);
            if (group != null) group.sortingOrder = GroundDepthSorting.WorldOrder;
        }

        private void CacheVisual()
        {
            if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>(true);
            if (!visualRestCached && visualRenderer != null)
            {
                visualRestLocalPosition = visualRenderer.transform.localPosition;
                visualRestCached = true;
            }
        }

        private void ResetVisualOffset()
        {
            if (visualRestCached && visualRenderer != null && visualRenderer.transform != transform)
            {
                visualRenderer.transform.localPosition = visualRestLocalPosition;
            }
        }

        public void ReturnToPool()
        {
            if (isReturning) return;
            isReturning = true;
            isInitialized = false;
            ClearSortingBoost();
            ownerRuntime?.NotifyPlantReturned(this);

            ObjectPoolManager pool = returnPool;
            string tag = poolTag;
            returnPool = null;
            if (pool != null && !string.IsNullOrEmpty(tag))
            {
                pool.ReturnToPool(tag, gameObject);
            }
            else if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
        }

        private void OnDisable()
        {
            ClearSortingBoost();
            isInitialized = false;
            lockedTarget = null;
            attackFiredThisCycle = false;
            ResetVisualOffset();
            transform.localScale = Vector3.one;
            if (visualRenderer != null)
            {
                visualRenderer.flipX = false;
                visualRenderer.flipY = false;
            }
        }
    }
}

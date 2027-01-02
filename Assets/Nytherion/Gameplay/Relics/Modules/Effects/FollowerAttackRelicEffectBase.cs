using System;
using System.Collections;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 플레이어 주변에서 부유하며 전투 중 독립적으로 투사체를 발사하는 동반 유물 효과의 공통 기반 클래스.
    /// </summary>
    [Serializable]
    public abstract class FollowerAttackRelicEffectBase : RelicEffectBase
    {
        [Header("동반체")]
        [Tooltip("플레이어에게 고정되어 따라다닐 동반체 스프라이트")]
        public Sprite companionSprite;
        [Tooltip("움직이는 동반체의 반복 프레임입니다. 비어 있으면 위의 스프라이트 한 장을 표시합니다.")]
        public Sprite[] companionFrames;
        [Tooltip("플레이어 기준 동반체의 고정 위치")]
        public Vector3 localOffset = new Vector3(0.35f, 0.3f, 0f);
        [Tooltip("동반체의 크기")]
        public Vector3 companionScale = new Vector3(0.3f, 0.3f, 0.3f);
        [Tooltip("상하 부유 높이")]
        public float floatingHeight = 0.08f;
        [Tooltip("상하 부유 속도")]
        public float floatingSpeed = 2f;
        [Tooltip("동반체가 플레이어 주위를 공전하는 기본 반경")]
        public float orbitRadius = 0.45f;
        [Tooltip("동반체가 플레이어 주위를 공전하는 속도")]
        public float orbitSpeed = 0.45f;
        [Tooltip("각 동반체별로 시작되는 위치와 반경의 변화 범위")]
        public float orbitRadiusVariance = 0.12f;
        [Range(0.1f, 1f)]
        [Tooltip("공전 궤도의 가로 반경에 대한 세로 반경의 비율")]
        public float orbitVerticalRatio = 0.6f;
        [Tooltip("플레이어 스프라이트보다 앞에 표시할 정렬 순서 오프셋")]
        public int sortingOrderOffset = 2;

        [Header("투사체")]
        [Tooltip("동반체가 발사할 전용 투사체 프리팹")]
        public GameObject projectilePrefab;
        [Tooltip("동반체 투사체의 기본 크기입니다. 플레이어 효과 범위 증가 배율을 함께 적용합니다.")]
        public Vector3 projectileScale = new Vector3(0.3f, 0.3f, 0.3f);
        [Tooltip("동반체 중심에서 발사 방향으로 떨어진 투사체 생성 위치")]
        public float projectileForwardOffset = 0.35f;
        [Tooltip("투사체 이동 속도")]
        public float projectileSpeed = 8f;
        [Tooltip("투사체가 풀로 돌아가기까지의 시간")]
        public float projectileLifetime = 1.5f;
        [Min(0.1f)]
        [Tooltip("플레이어 공격 속도와 별도로 적용되는 동반체의 최소 공격 간격(초, 0.1초 단위 권장)")]
        public float attackInterval = 1f;
        [Tooltip("현재 장착 무기 공격력에 적용할 1회 피해 비율. 공격 간격과 함께 조정합니다.")]
        public float damageRatio = 0.5f;
        [Tooltip("유물 레벨당 추가되는 1회 피해 비율. 공격 간격과 함께 조정합니다.")]
        public float damageRatioPerLevel = 0.1f;

        private PlayerManager cachedPlayerManager;
        private PlayerCombat cachedPlayerCombat;
        private GameObject companionObject;
        private FloatingFollowerVisual companionVisual;
        private int currentLevel;
        private bool hasLoggedMissingProjectile;
        private const float CombatDuration = 3f;
        private float combatUntil;
        private float nextAttackTime;
        private float nextSearchTime;
        private readonly List<Collider2D> candidates = new List<Collider2D>(32);
        internal abstract FollowerAttackPattern Pattern { get; }
        /// <summary>정령사 세트의 피해·발사 수 보너스를 받는지 여부입니다.</summary>
        protected virtual bool ReceivesSetBonus => true;

        protected virtual string CompanionObjectName => "Follower Attack Companion";

        protected virtual void AddProjectileTraits(List<EquipmentTrait> traits)
        {
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            Detach();

            if (playerManager == null)
            {
                return;
            }

            cachedPlayerManager = playerManager;
            cachedPlayerCombat = playerManager.PlayerCombat != null
                ? playerManager.PlayerCombat
                : playerManager.GetComponent<PlayerCombat>();
            currentLevel = Mathf.Max(1, level);

            CreateCompanion();

            if (cachedPlayerCombat != null)
            {
                cachedPlayerCombat.OnPlayerAttack += HandlePlayerAttack;
            }
            else
            {
                Debug.LogWarning("[FollowerAttackRelicEffectBase] PlayerCombat을 찾을 수 없어 동반 공격을 연결하지 못했습니다.");
            }
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            Detach();
        }

        private void CreateCompanion()
        {
            companionObject = new GameObject(CompanionObjectName);
            companionObject.transform.SetParent(cachedPlayerManager.transform, false);

            PlayerController playerController = cachedPlayerManager.GetComponent<PlayerController>();
            SpriteRenderer playerRenderer = cachedPlayerManager.GetComponent<SpriteRenderer>();
            if (playerRenderer == null)
            {
                playerRenderer = cachedPlayerManager.GetComponentInChildren<SpriteRenderer>();
            }

            SpriteRenderer companionRenderer = companionObject.AddComponent<SpriteRenderer>();
            companionRenderer.sprite = companionSprite;
            bool isAnimated = companionFrames != null && companionFrames.Length > 0;
            if (isAnimated) companionRenderer.sprite = companionFrames[0];

            companionVisual = companionObject.AddComponent<FloatingFollowerVisual>();
            companionVisual.FaceAttackDirection = this is SentinelRelicEffect;
            companionVisual.TickAttack = TickAttack;
            if (isAnimated) companionVisual.SetFrames(companionFrames, Mathf.Max(1.5f, attackInterval));
            companionVisual.Initialize(
                playerController,
                playerRenderer,
                localOffset,
                companionScale,
                floatingHeight,
                floatingSpeed,
                orbitRadius,
                orbitSpeed,
                orbitRadiusVariance,
                orbitVerticalRatio);

            if (playerRenderer != null)
            {
                companionRenderer.sortingLayerID = playerRenderer.sortingLayerID;
                companionRenderer.sortingOrder = playerRenderer.sortingOrder + sortingOrderOffset;
            }
            else
            {
                companionRenderer.sortingOrder = sortingOrderOffset;
            }
        }

        private void HandlePlayerAttack(Vector2 direction, Vector3 targetPosition)
        {
            if (Time.time >= combatUntil) nextSearchTime = 0f;
            combatUntil = Time.time + CombatDuration;
        }

        private void TickAttack()
        {
            float now = Time.time;
            if (now >= combatUntil || now < nextAttackTime || now < nextSearchTime ||
                Time.timeScale <= 0f || cachedPlayerCombat == null || !cachedPlayerCombat.isActiveAndEnabled ||
                cachedPlayerCombat.currentWeapon == null) return;

            nextSearchTime = now + 0.1f;
            if (projectilePrefab == null || ObjectPoolManager.Instance == null)
            {
                LogMissingProjectileConfiguration();
                return;
            }

            Vector2 origin = companionObject.transform.position;
            float range = Pattern == FollowerAttackPattern.Boomerang
                ? FollowerProjectilePattern.ReturnDistance : Mathf.Min(10f, projectileSpeed * projectileLifetime);
            Collider2D target = FollowerProjectilePattern.FindTarget(
                candidates, origin, range, cachedPlayerCombat.GetAimedEnemy());
            if (target == null) return;

            Vector2 offset = (Vector2)target.bounds.center - origin;
            Vector2 normalizedDirection = offset.sqrMagnitude > 0.0001f ? offset.normalized : Vector2.right;
            companionVisual.FaceTarget(offset.x);
            nextAttackTime = now + Mathf.Max(0.1f, attackInterval);
            if (companionVisual != null && projectilePrefab.TryGetComponent(out FollowerProjectileVisual visual))
            {
                // 다중 발사도 동반체에서는 한 번만 연출합니다.
                companionVisual.PlayCast(visual.CastFrames, normalizedDirection);
            }
            FollowerAttackSetBonusRuntime setBonus = ReceivesSetBonus && cachedPlayerManager != null
                ? cachedPlayerManager.GetComponent<FollowerAttackSetBonusRuntime>()
                : null;
            int baseCount = Pattern == FollowerAttackPattern.Fan ? 3 : 1;
            int projectileCount = baseCount + (setBonus != null ? setBonus.AdditionalProjectileCount : 0);
            float spreadAngle = baseCount > 1 ? 15f : setBonus != null ? setBonus.AdditionalProjectileSpreadAngle : 0f;

            for (int projectileIndex = 0; projectileIndex < projectileCount; projectileIndex++)
            {
                float spreadOffset = projectileCount > 1
                    ? (projectileIndex - ((projectileCount - 1) * 0.5f)) * spreadAngle
                    : 0f;
                Vector2 projectileDirection =
                    (Quaternion.AngleAxis(spreadOffset, Vector3.forward) * (Vector3)normalizedDirection).normalized;
                FireProjectile(
                    projectileDirection, target,
                    setBonus != null ? setBonus.DamageMultiplier : 1f);
            }
        }

        private void FireProjectile(Vector2 direction, Collider2D target, float setDamageMultiplier)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Vector3 spawnPosition = companionObject != null
                ? companionObject.transform.position
                : cachedPlayerManager.transform.TransformPoint(localOffset);
            spawnPosition += (Vector3)(direction * projectileForwardOffset);

            GameObject projectile = ObjectPoolManager.Instance.SpawnFromPool(
                projectilePrefab,
                spawnPosition,
                Quaternion.AngleAxis(angle, Vector3.forward));

            if (projectile == null)
            {
                return;
            }

            projectile.transform.localScale = Vector3.Scale(projectile.transform.localScale, projectileScale);
            float size = cachedPlayerManager.currentPlayerData != null
                ? Mathf.Max(0.01f, cachedPlayerManager.currentPlayerData.projectileSizeMultiplier) : 1f;
            projectile.transform.localScale *= size;

            if (projectile.TryGetComponent(out Rigidbody2D rigidbody))
            {
                rigidbody.velocity = direction * projectileSpeed;
            }

            if (projectile.TryGetComponent(out IProj projectileController))
            {
                projectileController.SetSpeed(projectileSpeed);
            }

            WeaponBase currentWeapon = cachedPlayerCombat != null ? cachedPlayerCombat.currentWeapon : null;
            WeaponData weaponData = currentWeapon != null ? currentWeapon.weaponData : null;
            CombatModifierSnapshot modifiers = cachedPlayerManager.playerRelicManager != null
                ? cachedPlayerManager.playerRelicManager.CombatModifiers
                : CombatModifierSnapshot.Empty;

            if (projectile.TryGetComponent(out CollisionObject collisionObject))
            {
                List<EquipmentTrait> traits = currentWeapon != null
                    ? new List<EquipmentTrait>(currentWeapon.GetTraits())
                    : new List<EquipmentTrait>();
                AddProjectileTraits(traits);

                collisionObject.poolTag = projectilePrefab.name;
                // 풀에 남은 이전 무기의 효과 대신 동반체 프리팹의 전용 효과를 우선합니다.
                GameObject hitEffect = projectilePrefab.TryGetComponent(out CollisionObject template)
                    ? template.hitEffectPrefab : null;
                if (hitEffect == null && weaponData != null)
                    hitEffect = weaponData.hitEffectPrefab;
                collisionObject.hitEffectPrefab = hitEffect;
                collisionObject.Configure(
                    GetProjectileDamage(currentWeapon) * setDamageMultiplier,
                    traits,
                    0f,
                    hitEffect,
                    modifiers, disableBounce: Pattern == FollowerAttackPattern.Boomerang ||
                        Pattern == FollowerAttackPattern.Ricochet);
                collisionObject.SetProjectileOwner(cachedPlayerManager.transform);
                collisionObject.ConfigureObstacleCollision(CollisionObject.ObstacleMask);
                if (Pattern != FollowerAttackPattern.Straight && Pattern != FollowerAttackPattern.Fan &&
                    Pattern != FollowerAttackPattern.Homing)
                {
                    if (!projectile.TryGetComponent(out FollowerProjectilePattern pattern))
                        pattern = projectile.AddComponent<FollowerProjectilePattern>();
                    pattern.Begin(collisionObject, Pattern, projectileSpeed, (this as FulmenRelicEffect)?.lightningEffectPrefab);
                }
                collisionObject.effectSizeMultiplier = size;
            }

            if (projectile.TryGetComponent(out SpriteRenderer projectileRenderer))
            {
                SpriteRenderer companionRenderer = companionObject != null
                    ? companionObject.GetComponent<SpriteRenderer>()
                    : null;
                if (companionRenderer != null)
                {
                    projectileRenderer.sortingLayerID = companionRenderer.sortingLayerID;
                    projectileRenderer.sortingOrder = companionRenderer.sortingOrder + 1;
                }
            }

            bool shouldUseHoming = weaponData != null && weaponData.hasHomingProjectiles;
            shouldUseHoming |= modifiers.HasProjectileHoming || Pattern == FollowerAttackPattern.Homing;
            // 부채꼴이 한 점으로 모이지 않도록 각 파편의 발사 방향을 유지합니다.
            if (Pattern == FollowerAttackPattern.Fan || Pattern == FollowerAttackPattern.Boomerang ||
                Pattern == FollowerAttackPattern.Ricochet)
                shouldUseHoming = false;
            if (!projectile.TryGetComponent(out HomingProj homingProjectile) && shouldUseHoming)
            {
                homingProjectile = projectile.AddComponent<HomingProj>();
            }
            if (homingProjectile != null)
            {
                homingProjectile.Initialize(shouldUseHoming, projectileSpeed, direction, target, 360f, 0.05f, 0f);
            }

            float lifetime = Pattern == FollowerAttackPattern.Boomerang || Pattern == FollowerAttackPattern.Ricochet
                ? Mathf.Max(4f, projectileLifetime) : projectileLifetime;
            if (projectile.TryGetComponent(out AutoReturnToPool autoReturnToPool))
            {
                autoReturnToPool.InitializeDelay(lifetime);
            }
            else
            {
                if (!projectile.TryGetComponent(out TimedCompanionProjectileReturn timedReturn))
                {
                    timedReturn = projectile.AddComponent<TimedCompanionProjectileReturn>();
                }

                timedReturn.Begin(projectilePrefab.name, lifetime);
            }
        }

        private float GetProjectileDamage(WeaponBase currentWeapon)
        {
            if (currentWeapon == null || currentWeapon.weaponData == null)
            {
                return 0f;
            }

            float levelRatio = damageRatio + (damageRatioPerLevel * Mathf.Max(0, currentLevel - 1));
            return currentWeapon.weaponData.damage * currentWeapon.CurrentDamageMultiplier * Mathf.Max(0f, levelRatio);
        }

        private void LogMissingProjectileConfiguration()
        {
            if (hasLoggedMissingProjectile)
            {
                return;
            }

            hasLoggedMissingProjectile = true;
            Debug.LogWarning("[FollowerAttackRelicEffectBase] 동반체 투사체 프리팹 또는 ObjectPoolManager가 없어 발사하지 못했습니다.");
        }

        private void Detach()
        {
            if (cachedPlayerCombat != null)
            {
                cachedPlayerCombat.OnPlayerAttack -= HandlePlayerAttack;
            }

            if (companionVisual != null) companionVisual.TickAttack = null;
            if (companionObject != null)
            {
                UnityEngine.Object.Destroy(companionObject);
            }

            cachedPlayerManager = null;
            cachedPlayerCombat = null;
            companionObject = null;
            companionVisual = null;
            currentLevel = 0;
            hasLoggedMissingProjectile = false;
            combatUntil = nextAttackTime = nextSearchTime = 0f;
            candidates.Clear();
        }
    }

    /// <summary>
    /// 플레이어 중심을 기준으로 바라보는 방향의 반대편 위에서 부유하는 동반체 시각 오브젝트.
    /// </summary>
    public class FloatingFollowerVisual : MonoBehaviour
    {
        private PlayerController playerController;
        private SpriteRenderer playerSpriteRenderer;
        private Vector3 baseLocalOffset;
        private float floatingHeight;
        private float floatingSpeed;
        private float floatingPhase;
        private float orbitCenterY;
        private float orbitCenterZ;
        private float orbitRadius;
        private float orbitSpeed;
        private float orbitRadiusVariance;
        private float orbitVerticalRatio;
        private float orbitPhase;
        private float orbitDirection;
        private float orbitRadiusPhase;
        private SpriteRenderer spriteRenderer;
        private SpriteRenderer castRenderer;
        private Sprite[] castFrames;
        private float castStartTime;
        private const float BodyFramesPerSecond = 10f;
        // 발사 연출의 기준점을 정령 몸 가장자리 바로 바깥에 둡니다.
        private const float AnimatedCastDistance = 0.4f;
        private Sprite[] bodyFrames;
        private float bodyFrameOffset;
        private float attackFacingDuration;
        private float attackFacingUntil;

        internal bool FaceAttackDirection { get; set; }

        internal void FaceTarget(float horizontalOffset)
        {
            // 원본은 왼쪽을 바라봅니다. 수직 사격과 대기 중에는 마지막 방향을 유지합니다.
            if ((FaceAttackDirection || bodyFrames != null) && Mathf.Abs(horizontalOffset) > 0.0001f)
                spriteRenderer.flipX = horizontalOffset > 0f;
            if (bodyFrames != null) attackFacingUntil = Time.time + attackFacingDuration;
        }

        /// <summary>반복 프레임을 재생합니다. 발사 후 지정 시간 동안은 표적 쪽을 계속 바라봅니다.</summary>
        internal void SetFrames(Sprite[] frames, float facingDuration)
        {
            bodyFrames = frames;
            // 여러 정령이 같은 박자로 움직이지 않도록 시작 장면을 어긋나게 합니다.
            bodyFrameOffset = UnityEngine.Random.value * frames.Length;
            attackFacingDuration = facingDuration;
        }

        public void PlayCast(Sprite[] frames, Vector2 direction)
        {
            if (frames == null || frames.Length == 0)
                return;

            if (castRenderer == null)
            {
                castRenderer = new GameObject("Cast").AddComponent<SpriteRenderer>();
                castRenderer.transform.SetParent(transform, false);
                castRenderer.sharedMaterial = spriteRenderer.sharedMaterial;
                castRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
                castRenderer.sortingOrder = spriteRenderer.sortingOrder + 1;
            }

            castRenderer.transform.right = direction;
            castFrames = frames;
            castStartTime = Time.time;
            castRenderer.sprite = frames[0];
            if (bodyFrames != null)
            {
                // 본체 배율과 무관하게 원본 크기로 표시합니다.
                float inverseScale = 1f / Mathf.Max(0.0001f, Mathf.Abs(transform.localScale.x));
                castRenderer.transform.localScale = Vector3.one * inverseScale;
                castRenderer.transform.localPosition =
                    castRenderer.transform.localRotation * (Vector3.right * (AnimatedCastDistance * inverseScale));
                return;
            }

            // 투사체 생성 위치와 별개로 발사 연출을 동반체 가장자리에서 띄웁니다.
            const float castGapPixels = 8f;
            Sprite sprite = spriteRenderer.sprite;
            float offset = sprite != null ? (sprite.rect.width * 0.5f + castGapPixels) / sprite.pixelsPerUnit : 0f;
            castRenderer.transform.localPosition = castRenderer.transform.localRotation * (Vector3.right * offset);
        }

        public void Initialize(
            PlayerController owner,
            SpriteRenderer ownerSpriteRenderer,
            Vector3 localOffset,
            Vector3 localScale,
            float height,
            float speed,
            float targetOrbitRadius,
            float targetOrbitSpeed,
            float targetOrbitRadiusVariance,
            float targetOrbitVerticalRatio)
        {
            playerController = owner;
            playerSpriteRenderer = ownerSpriteRenderer;
            baseLocalOffset = localOffset;
            floatingHeight = Mathf.Max(0f, height);
            floatingSpeed = Mathf.Max(0f, speed);
            floatingPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            orbitCenterY = localOffset.y;
            orbitCenterZ = localOffset.z;
            orbitRadius = Mathf.Max(
                0.1f,
                targetOrbitRadius + UnityEngine.Random.Range(-targetOrbitRadiusVariance, targetOrbitRadiusVariance));
            orbitSpeed = Mathf.Max(0.05f, targetOrbitSpeed * UnityEngine.Random.Range(0.8f, 1.2f));
            orbitRadiusVariance = Mathf.Max(0f, targetOrbitRadiusVariance * 0.5f);
            orbitVerticalRatio = Mathf.Clamp(targetOrbitVerticalRatio, 0.1f, 1f);
            orbitPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            orbitDirection = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            orbitRadiusPhase = UnityEngine.Random.value * Mathf.PI * 2f;
            spriteRenderer = GetComponent<SpriteRenderer>();
            transform.localScale = localScale;
            UpdatePosition();
        }

        internal Action TickAttack;

        private void LateUpdate()
        {
            UpdatePosition();
            if (bodyFrames != null)
            {
                Sprite frame = bodyFrames[Mathf.FloorToInt(Time.time * BodyFramesPerSecond + bodyFrameOffset) % bodyFrames.Length];
                if (spriteRenderer.sprite != frame) spriteRenderer.sprite = frame;
            }
            TickAttack?.Invoke();
            if (castFrames == null)
                return;

            int index = Mathf.FloorToInt((Time.time - castStartTime) * 25f);
            if (index < castFrames.Length)
            {
                castRenderer.sprite = castFrames[index];
            }
            else
            {
                castRenderer.sprite = null;
                castFrames = null;
            }
        }

        private void UpdatePosition()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            float orbitTime = Time.time * orbitSpeed * orbitDirection;
            float orbitAngle = orbitPhase + orbitTime;
            float currentOrbitRadius = Mathf.Max(
                0.1f,
                orbitRadius + Mathf.Sin((orbitTime * 0.37f) + orbitRadiusPhase) * orbitRadiusVariance);
            float floatingOffset = Mathf.Sin((Time.time * floatingSpeed) + floatingPhase) * floatingHeight;

            transform.localPosition = new Vector3(
                Mathf.Cos(orbitAngle) * currentOrbitRadius,
                orbitCenterY + (Mathf.Sin(orbitAngle) * currentOrbitRadius * orbitVerticalRatio) + floatingOffset,
                orbitCenterZ);

            if (FaceAttackDirection || Time.time < attackFacingUntil) return;

            bool isFacingRight = playerSpriteRenderer != null
                ? !playerSpriteRenderer.flipX
                : playerController == null || playerController.IsFacingRight;

            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = isFacingRight;
            }
        }
    }

    /// <summary>
    /// 애니메이션 길이와 무관하게 동반 유물 투사체를 지정 시간 뒤 풀로 반환합니다.
    /// </summary>
    public sealed class TimedCompanionProjectileReturn : MonoBehaviour
    {
        private Coroutine returnCoroutine;
        private string poolTag;

        public void Begin(string targetPoolTag, float delay)
        {
            poolTag = targetPoolTag;

            if (returnCoroutine != null)
            {
                StopCoroutine(returnCoroutine);
            }

            returnCoroutine = StartCoroutine(ReturnAfterDelay(Mathf.Max(0.01f, delay)));
        }

        private void OnDisable()
        {
            if (returnCoroutine != null)
            {
                StopCoroutine(returnCoroutine);
                returnCoroutine = null;
            }
        }

        private IEnumerator ReturnAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            returnCoroutine = null;

            if (ObjectPoolManager.Instance != null && !string.IsNullOrEmpty(poolTag))
            {
                ObjectPoolManager.Instance.ReturnToPool(poolTag, gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}

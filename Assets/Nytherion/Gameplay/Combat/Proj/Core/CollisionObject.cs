using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Dungeon;
using Nytherion.Core.Managers;
using Nytherion.Core.Enums;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Skills;

namespace Nytherion.GamePlay.Combat
{
    public class CollisionObject : MonoBehaviour
    {
        private static int? obstacleMask;
        internal static int ObstacleMask => obstacleMask ??= LayerMask.GetMask("Wall", "Obstacle");

        [HideInInspector] public float damage;
        [HideInInspector] public float chargePercent = 0f;
        [HideInInspector] public float effectSizeMultiplier = 1f;
        [HideInInspector] public int fullChargeAttackId = 0;
        [HideInInspector] public bool guaranteedCritical;

        [Header("Projectile Traits")]
        public List<EquipmentTrait> traits = new List<EquipmentTrait>();
        public GameObject hitEffectPrefab;
        // 기존 프리팹 직렬화 호환용입니다. 적과 벽 모두 일반 타격 이펙트를 사용합니다.
        [HideInInspector]
        public bool playHitEffectOnWall;
        [Tooltip("타격 이펙트의 오른쪽 축이 탄환이 날아온 쪽을 향합니다.")]
        public bool alignHitEffectToIncomingDirection;
        [Tooltip("유물의 추가 피해로 처리해 적중 효과의 재귀 발동을 방지합니다.")]
        public bool isChainDamage;

        [Header("Pool Settings")]
        public string poolTag = "PlayerProj";

        private readonly List<IProjModifier> projModifiers = new List<IProjModifier>();
        private PlayerManager playerManager;
        private PiercingModifier piercingModifier;
        private BounceModifier bounceModifier;
        private ReturningProj returningProj;
        private bool hasBasePiercingModifier;
        private bool hasBaseBounceModifier;
        private CombatModifierSnapshot modifierSnapshot = CombatModifierSnapshot.Empty;
        private int bounceCount;
        private bool suppressBounce;
        private IDamageable extraProjectileSourceTarget;
        private bool isSecondaryProjectile;
        private LayerMask obstacleCollisionLayers;
        private bool useObstacleCollision;
        private bool hasReturnedToPool;
        internal FollowerProjectilePattern FollowerPattern { get; set; }
        private Transform projectileOwner;
        private Vector2 previousGatePosition;
        private List<RaycastHit2D> gateHits;

        public Transform ProjectileOwner => projectileOwner != null ? projectileOwner :
            playerManager != null ? playerManager.transform : null;
        public bool HasPassedProjectileGate { get; private set; }
        internal Vector3 CurrentHitCenter { get; private set; }

        public void SetProjectileOwner(Transform owner) => projectileOwner = owner;

        public void CopyGatePayloadTo(CollisionObject output)
        {
            output.Configure(damage, traits, chargePercent, hitEffectPrefab, ModifierSnapshot, true, suppressBounce);
            output.extraProjectileSourceTarget = extraProjectileSourceTarget;
            output.projectileOwner = ProjectileOwner;
            output.HasPassedProjectileGate = true;
            output.isChainDamage = isChainDamage;
            output.fullChargeAttackId = fullChargeAttackId;
            output.guaranteedCritical = guaranteedCritical;
            output.hitEffectPrefab = hitEffectPrefab;
            output.alignHitEffectToIncomingDirection = alignHitEffectToIncomingDirection;
            output.useObstacleCollision = useObstacleCollision;
            output.obstacleCollisionLayers = obstacleCollisionLayers;
        }

        public CombatModifierSnapshot ModifierSnapshot => playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers
            : modifierSnapshot;

        [Inject]
        public void Construct(PlayerManager playerManager)
        {
            this.playerManager = playerManager;
        }

        private void Awake()
        {
            piercingModifier = GetComponent<PiercingModifier>();
            hasBasePiercingModifier = piercingModifier != null && piercingModifier.enabled;
            if (piercingModifier == null)
            {
                piercingModifier = gameObject.AddComponent<PiercingModifier>();
                piercingModifier.enabled = false;
            }

            returningProj = GetComponent<ReturningProj>();
            bounceModifier = GetComponent<BounceModifier>();
            hasBaseBounceModifier = bounceModifier != null && bounceModifier.enabled;
            if (bounceModifier == null)
            {
                bounceModifier = gameObject.AddComponent<BounceModifier>();
                bounceModifier.maxBounces = 3;
                bounceModifier.bounceRadius = 5f;
                bounceModifier.enabled = false;
            }

            RefreshProjModifiers();
        }

        private void OnEnable()
        {
            FollowerPattern = null;
            projectileOwner = null;
            HasPassedProjectileGate = false;
            previousGatePosition = transform.position;
            effectSizeMultiplier = 1f;
            fullChargeAttackId = 0;
            guaranteedCritical = false;
            hasReturnedToPool = false;
            useObstacleCollision = false;
            obstacleCollisionLayers = 0;
            bounceCount = 0;
            suppressBounce = false;
            extraProjectileSourceTarget = null;
            isSecondaryProjectile = false;
            CombatModifierSnapshot currentSnapshot = playerManager != null && playerManager.playerRelicManager != null
                ? playerManager.playerRelicManager.CombatModifiers
                : CombatModifierSnapshot.Empty;
            ApplyModifierSnapshot(currentSnapshot);
        }

        public void Configure(
            float projectileDamage,
            List<EquipmentTrait> projectileTraits,
            float projectileChargePercent,
            GameObject projectileHitEffect,
            CombatModifierSnapshot currentSnapshot,
            bool secondaryProjectile = false,
            bool disableBounce = false)
        {
            bounceCount = 0;
            suppressBounce = disableBounce;
            extraProjectileSourceTarget = null;
            isSecondaryProjectile = secondaryProjectile;
            guaranteedCritical = false;
            damage = projectileDamage;
            traits = projectileTraits;
            chargePercent = projectileChargePercent;
            if (hitEffectPrefab == null)
            {
                hitEffectPrefab = projectileHitEffect;
            }
            ApplyModifierSnapshot(currentSnapshot);
        }

        public void RefreshProjModifiers()
        {
            projModifiers.Clear();
            GetComponents(projModifiers);
        }

        public void DisableAllProjModifiers()
        {
            for (int i = 0; i < projModifiers.Count; i++)
            {
                if (projModifiers[i] is MonoBehaviour effectBehaviour)
                {
                    effectBehaviour.enabled = false;
                }
            }
        }

        private void ApplyModifierSnapshot(CombatModifierSnapshot currentSnapshot)
        {
            modifierSnapshot = currentSnapshot ?? CombatModifierSnapshot.Empty;
            piercingModifier.enabled = hasBasePiercingModifier || modifierSnapshot.HasProjectilePiercing;
            bounceModifier.enabled = !suppressBounce &&
                (hasBaseBounceModifier || modifierSnapshot.HasProjectileBounce);
        }

        public void ConfigureObstacleCollision(LayerMask layers)
        {
            useObstacleCollision = true;
            obstacleCollisionLayers = layers;
        }

        private bool IsObstacleCollision(Collider2D other)
        {
            if (!useObstacleCollision || other.isTrigger) return false;
            for (Transform current = other.transform; current != null; current = current.parent)
            {
                if (current.CompareTag("Wall") || (obstacleCollisionLayers.value & (1 << current.gameObject.layer)) != 0)
                    return true;
            }
            return false;
        }

        // Visible stage props block every beam, independently of its damage target layers.
        public static float GetBlockedBeamLength(Vector2 origin, Vector2 direction, float length,
            float width, Transform owner, List<RaycastHit2D> hits)
        {
            if (length <= 0f) return 0f;
            hits.Clear();
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Physics2D.BoxCast(origin, new Vector2(0.001f, Mathf.Max(0.001f, width)), angle,
                direction, filter, hits, length);
            int blockingLayers = LayerMask.GetMask("Wall", "Obstacle");
            foreach (RaycastHit2D hit in hits)
            {
                Collider2D collider = hit.collider;
                if (collider == null || TilemapVisualizer.IsProjectilePassThroughWall(collider) ||
                    (owner != null && collider.transform.IsChildOf(owner))) continue;
                for (Transform current = collider.transform; current != null; current = current.parent)
                {
                    if (!current.CompareTag("Wall") && (blockingLayers & (1 << current.gameObject.layer)) == 0)
                        continue;
                    length = Mathf.Min(length, hit.distance);
                    break;
                }
            }
            return length;
        }

        private void FixedUpdate()
        {
            Vector2 position = transform.position;
            if (!hasReturnedToPool && !HasPassedProjectileGate && ProjectileOwner != null &&
                (position - previousGatePosition).sqrMagnitude > 0.000001f)
            {
                // 트리거보다 빠르게 이동한 탄도 이전 물리 위치부터 경로를 검사합니다.
                if (gateHits == null) gateHits = new List<RaycastHit2D>(8);
                ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
                filter.SetLayerMask(1 << 0);
                Physics2D.Linecast(previousGatePosition, position, filter, gateHits);
                for (int i = 0; i < gateHits.Count; i++)
                {
                    if (gateHits[i].collider.TryGetComponent(out ProjectileGateController gate) && gate.TryConvert(this))
                        break;
                }
                gateHits.Clear();
            }
            previousGatePosition = position;
        }

        private void OnTriggerEnter2D(Collider2D collision)
        {
            // 같은 물리 틱에 여러 충돌체가 진입해도 이미 반환된 탄은 피해를 주지 않습니다.
            if (hasReturnedToPool || !gameObject.activeInHierarchy) return;
            if (TilemapVisualizer.IsProjectilePassThroughWall(collision)) return;
            if (collision.TryGetComponent(out ProjectileGateController gate))
            {
                gate.TryConvert(this);
                return;
            }
            DestructibleObstacle obstacle = collision.GetComponentInParent<DestructibleObstacle>();
            bool canReturn = returningProj != null && returningProj.enabled;
            if (obstacle != null)
            {
                if (obstacle.IsBroken || (canReturn && returningProj.IsReturning)) return;
                CurrentHitCenter = collision.bounds.center;
                Vector2 obstacleHitPoint = collision.ClosestPoint(transform.position);
                // A solid prop stops the projectile, including piercing shots.
                // Returning it prevents later collider callbacks from counting another hit.
                obstacle.RegisterHit();
                WeaponVFXHelper.PlayHitEffect(hitEffectPrefab, obstacleHitPoint, chargePercent,
                    -transform.right, alignHitEffectToIncomingDirection);
                if (canReturn) returningProj.RequestReturn();
                else ReturnToPool();
                return;
            }
            bool isEnemy = IsEnemyCollider(collision);
            bool isWall = HasTagInParents(collision.transform, "Wall") || IsObstacleCollision(collision);
            if (isEnemy && extraProjectileSourceTarget != null &&
                ReferenceEquals(collision.GetComponentInParent<IDamageable>(), extraProjectileSourceTarget)) return;
            if (isEnemy && bounceModifier.enabled && bounceModifier.ShouldIgnoreHit(collision)) return;

            if (isEnemy && FollowerPattern != null &&
                !FollowerPattern.RegisterHit(collision.GetComponentInParent<IDamageable>())) return;

            if (canReturn && (isEnemy || isWall) &&
                returningProj.ShouldIgnoreHit(isEnemy ? collision.GetComponentInParent<IDamageable>() : null)) return;

            if (isEnemy || isWall)
            {
                // 처치로 충돌체가 비활성화되기 전에 타격 연출 기준점을 보관합니다.
                CurrentHitCenter = collision.bounds.center;
                Vector2 hitPoint = collision.ClosestPoint(transform.position);
                Vector2 incomingDirection = -transform.right;
                if (alignHitEffectToIncomingDirection && TryGetComponent(out Rigidbody2D hitRigidbody) &&
                    hitRigidbody.velocity.sqrMagnitude > 0.000001f)
                    incomingDirection = -hitRigidbody.velocity.normalized;
                Transform hitContactTarget = null;
                Vector2 effectHitPoint = hitPoint;
                if (isEnemy && alignHitEffectToIncomingDirection && hitEffectPrefab != null &&
                    hitEffectPrefab.TryGetComponent<PooledVFXAnimationEvent>(out var contactEffect) &&
                    contactEffect.UseUprightTravelDirection)
                {
                    // 처치·넉백으로 대상이 변하기 전에 보이는 윤곽의 접촉점을 구합니다.
                    effectHitPoint = contactEffect.GetVisibleContactPoint(collision, hitPoint, -incomingDirection, out hitContactTarget);
                }
                if (isEnemy)
                {
                    IDamageable target = collision.GetComponentInParent<IDamageable>();
                    ChargedAttackBonusRuntime chargedRuntime = !isChainDamage && fullChargeAttackId > 0 && playerManager != null
                        ? playerManager.GetComponent<ChargedAttackBonusRuntime>()
                        : null;
                    int previousAttackId = chargedRuntime != null ? chargedRuntime.BeginHitScope(fullChargeAttackId) : 0;
                    try
                    {
                        if (target is EnemyBase enemy) enemy.TakeDamage(damage, isChainDamage, traits, hitPoint, guaranteedCritical && !isChainDamage);
                        else target?.TakeDamage(damage, isChainDamage);
                    }
                    finally
                    {
                        if (chargedRuntime != null) chargedRuntime.EndHitScope(previousAttackId);
                    }
                    if (!isSecondaryProjectile && bounceModifier.enabled)
                        SpawnRicochetExtraProjectiles(hitPoint, target);
                    if (TryGetComponent(out HomingProj homingProjectile))
                        homingProjectile.StopTrackingHitTarget(target);

                    ApplyHitEffects(collision, target, damage);
                }

                // 적과 벽은 동일한 타격 이펙트를 사용하며, 미지정 시 헬퍼가 재생을 생략합니다.
                if (!isEnemy || FollowerPattern == null || !FollowerPattern.IsExplosion)
                    WeaponVFXHelper.PlayHitEffect(hitEffectPrefab, effectHitPoint, chargePercent,
                        incomingDirection, alignHitEffectToIncomingDirection, hitContactTarget);

                bool shouldSurvive = false;
                if (FollowerPattern != null)
                {
                    shouldSurvive = FollowerPattern.OnImpact(isEnemy, CurrentHitCenter);
                    if (FollowerPattern.ControlsFlight)
                    {
                        if (!shouldSurvive) ReturnToPool();
                        return;
                    }
                }
                bool bounced = false;
                for (int i = 0; i < projModifiers.Count; i++)
                {
                    IProjModifier effect = projModifiers[i];
                    if (effect is MonoBehaviour mb && !mb.enabled) continue;

                    bool modifierSurvives = effect.OnHit(collision);
                    // Walls allow a successful bounce, but never straight-through piercing.
                    if (modifierSurvives && (!isWall || effect is BounceModifier ||
                        effect is ReflectionBounceModifier || effect is ReturningProj))
                    {
                        shouldSurvive = true;
                    }

                    if (modifierSurvives && effect is BounceModifier)
                    {
                        bounced = true;
                    }
                }

                if (bounced && !isSecondaryProjectile) ApplyBounceBonus();

                if (!shouldSurvive)
                {
                    ReturnToPool();
                }
            }
        }

        internal void ApplyHitEffects(Collider2D collision, IDamageable target, float hitDamage)
        {
            if (target != null && traits != null &&
                collision.GetComponentInParent<StatusEffectManager>() is StatusEffectManager effectManager)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    switch (traits[i])
                    {
                        case EquipmentTrait.Fire:
                            effectManager.ApplyEffect(new FireEffect(Mathf.Max(1f, hitDamage * 0.2f), 5f));
                            break;
                        case EquipmentTrait.Curse:
                            effectManager.ApplyEffect(new CurseEffect(1.1f, 5f));
                            break;
                        case EquipmentTrait.Ice:
                            effectManager.ApplyEffect(new IceEffect(5f));
                            break;
                        case EquipmentTrait.Lightning:
                            effectManager.ApplyEffect(new LightningEffect(5f));
                            break;
                        case EquipmentTrait.Holy:
                            effectManager.ApplyEffect(new HolyEffect(5f));
                            break;
                        case EquipmentTrait.Demonic:
                            effectManager.ApplyEffect(new DemonicEffect(5f));
                            break;
                        case EquipmentTrait.Poison:
                            effectManager.ApplyEffect(new PoisonEffect(3f, 5f));
                            break;
                    }
                }
            }
        }

        public static bool IsEnemyCollider(Collider2D collision)
        {
            if (collision == null) return false;
            IDamageable damageable = collision.GetComponentInParent<IDamageable>();
            // 자식 감지용 트리거는 적 몸체로 취급하지 않습니다. 명시적인 Enemy 피격 영역은 유지합니다.
            if (collision.isTrigger && !collision.CompareTag("Enemy") &&
                damageable is MonoBehaviour owner && owner.transform != collision.transform) return false;
            return damageable is EnemyBase || HasTagInParents(collision.transform, "Enemy");
        }

        private static bool HasTagInParents(Transform origin, string tag)
        {
            for (Transform current = origin; current != null; current = current.parent)
                if (current.CompareTag(tag)) return true;
            return false;
        }

        public void ReturnToPool()
        {
            if (hasReturnedToPool) return;
            hasReturnedToPool = true;
            guaranteedCritical = false;
            if (ObjectPoolManager.Instance != null && !string.IsNullOrEmpty(poolTag))
            {
                ObjectPoolManager.Instance.ReturnToPool(poolTag, gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void ApplyBounceBonus()
        {
            TrickshotSetBonusRuntime bonus = null;
            if (playerManager != null) playerManager.TryGetComponent(out bonus);
            float damageMultiplier = bonus != null
                ? (bounceCount == 0 ? bonus.FirstBounceDamageMultiplier : bonus.LaterBounceDamageMultiplier)
                : (bounceCount == 0 ? 0.5f : 0.8f);
            if (bonus != null) damageMultiplier *= bonus.BounceDamageIncreaseMultiplier;
            // 양수 피해는 0.5에서 올림하여 도탄할 때마다 정수 피해를 적용합니다.
            damage = Mathf.Floor(Mathf.Max(0f, damage * damageMultiplier) + 0.5f);
            bounceCount++;

            if (bonus == null || bonus.BounceSpeedMultiplier <= 1f ||
                !TryGetComponent(out Rigidbody2D body)) return;
            body.velocity *= bonus.BounceSpeedMultiplier;
            if (TryGetComponent(out HomingProj homing)) homing.SetFlightSpeed(body.velocity.magnitude);
        }

        private void SpawnRicochetExtraProjectiles(Vector2 origin, IDamageable hitTarget)
        {
            if (playerManager == null || ObjectPoolManager.Instance == null || string.IsNullOrEmpty(poolTag) ||
                !playerManager.TryGetComponent(out TrickshotSetBonusRuntime bonus) ||
                bonus.ExtraProjectileCount <= 0) return;

            float projectileSpeed = TryGetComponent(out Rigidbody2D sourceBody) && sourceBody.velocity.sqrMagnitude > 0.01f
                ? sourceBody.velocity.magnitude : 8f;
            if (playerManager.TryGetComponent(out IceSplinterRuntime splinter) && splinter.IsActive)
            {
                splinter.Fire(origin, hitTarget, damage * bonus.ExtraProjectileDamageRatio,
                    bonus.ExtraProjectileCount, projectileSpeed);
                return;
            }
            if (bonus.ExtraProjectileDamageRatio <= 0f) return;
            for (int i = 0; i < bonus.ExtraProjectileCount; i++)
            {
                float angle = Random.Range(0f, 360f);
                float radians = angle * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                GameObject extra = ObjectPoolManager.Instance.SpawnFromPool(poolTag, origin, Quaternion.Euler(0f, 0f, angle));
                if (extra == null) continue;
                ProjectileRarityVisual.Copy(this, extra);
                // 난반사 추가 탄환은 원본 탄환과 구분되도록 작게 표시합니다.
                extra.transform.localScale *= effectSizeMultiplier * 0.6f;
                if (extra.TryGetComponent(out IProj projectile)) projectile.SetSpeed(projectileSpeed);
                if (extra.TryGetComponent(out Rigidbody2D body)) body.velocity = direction * projectileSpeed;
                if (extra.TryGetComponent(out CollisionObject extraCollision))
                {
                    float extraDamage = Mathf.Floor(Mathf.Max(0f, damage * bonus.ExtraProjectileDamageRatio) + 0.5f);
                    extraCollision.Configure(extraDamage, traits, chargePercent,
                        hitEffectPrefab, ModifierSnapshot, true, true);
                    extraCollision.effectSizeMultiplier = effectSizeMultiplier;
                    extraCollision.SetProjectileOwner(ProjectileOwner);
                    extraCollision.isChainDamage = isChainDamage;
                    extraCollision.extraProjectileSourceTarget = hitTarget;
                }
            }
        }
    }
}

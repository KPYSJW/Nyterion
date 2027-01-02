using UnityEngine;
using Nytherion.Core.Managers;
using System.Collections;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Skills;

namespace Nytherion.GamePlay.Combat
{
    public enum ExtraProjectileMode
    {
        Spread,
        Burst,
        Parallel
    }

    public abstract class RangedWeapon : WeaponBase
    {
        [Header("Ranged Settings")]
        public Transform firePoint;

        [HideInInspector]
        public string projectilePoolTag = "PlayerProj";

        protected GameObject currentProjectilePrefab;

        [Header("Extra Projectile Settings")]
        [Tooltip("추가 투사체 발사 방식")]
        public ExtraProjectileMode extraProjectileMode = ExtraProjectileMode.Spread;
        
        [Tooltip("Burst 모드일 때 투사체 간 발사 간격")]
        public float burstInterval = 0.05f;
        
        [Tooltip("Parallel 모드일 때 투사체 간 간격")]
        public float parallelSpacing = 0.5f;

        [Tooltip("투사체의 날아가는 속도")]
        public float projectileSpeed = 8f;

        private WaitForSeconds burstWait;
        private WeaponCrossbowRecoil crossbowRecoil;
        private int nextProjectileAnimationIndex;
        private int[] circleSpawnPointIndices;
        private int initializationVersion;

        private struct CircleProjectileSpawn
        {
            public Vector2 Direction;
            public Vector3 Position;
        }

        public override void Initialize(WeaponData data)
        {
            base.Initialize(data);
            initializationVersion++;
            nextProjectileAnimationIndex = 0;

            if (crossbowRecoil == null)
            {
                crossbowRecoil = GetComponent<WeaponCrossbowRecoil>();
            }
            crossbowRecoil?.CacheRestPose();

            if (data != null)
            {
                projectileSpeed = data.projectileSpeed;
                extraProjectileMode = data.extraProjectileMode;
                currentProjectilePrefab = data.projectilePrefab;
                
                if (firePoint != null)
                {
                    firePoint.localPosition = data.firePointOffset;
                }

                // 투사체 태그 업데이트 (프리팹 이름을 태그로 사용)
                if (currentProjectilePrefab != null)
                {
                    projectilePoolTag = currentProjectilePrefab.name;
                }
            }
            
            burstWait = new WaitForSeconds(burstInterval);
        }

        public GameObject SpawnProj(
            Vector2 direction,
            Vector3 spawnOffset = default,
            float chargePercent = 0f,
            float projectileDamageMultiplier = 1f,
            Collider2D homingTarget = null,
            bool targetSelected = false,
            Vector3? spawnPosition = null,
            int? animationVariantIndex = null,
            float? effectiveDamageMultiplier = null)
        {
            Vector3 spawnPos = spawnPosition ?? new Vector3(firePoint.position.x, firePoint.position.y, 0f) + spawnOffset;
            Vector2 normalizedDir = GetProjectileDirection(direction).normalized;
            float angle = Mathf.Atan2(normalizedDir.y, normalizedDir.x) * Mathf.Rad2Deg;
            if (weaponData != null)
            {
                angle += weaponData.projectileRotationOffset;
            }
            Quaternion initialRotation = Quaternion.AngleAxis(angle, Vector3.forward);
            
            GameObject projectile;
            bool useChargedProjectile = weaponData != null && weaponData.chargedProjectilePrefab != null &&
                (IsFiringGenericChargedAttack || chargePercent > 0f);
            GameObject projectilePrefab = GetProjectilePrefab(useChargedProjectile);
            if (projectilePrefab != null)
            {
                projectile = ObjectPoolManager.Instance.SpawnFromPool(projectilePrefab, spawnPos, initialRotation);
            }
            else
            {
                projectile = ObjectPoolManager.Instance.SpawnFromPool(GetProjectilePoolTag(), spawnPos, initialRotation);
            }

            if (projectile == null) return null;

            if (useChargedProjectile)
            {
                Animator projectileAnimator = projectile.GetComponentInChildren<Animator>();
                if (projectileAnimator != null && projectileAnimator.runtimeAnimatorController != null)
                {
                    // 풀에서 꺼낼 때도 도입 프레임부터 다시 시작합니다.
                    projectileAnimator.Rebind();
                    projectileAnimator.Play(0, 0, 0f);
                    projectileAnimator.Update(0f);
                }
            }

            ApplyProjectileVisual(projectile, useChargedProjectile);

            projectile.transform.rotation = initialRotation;

            //  Rigidbody2D가 있으면 속도 적용
            Rigidbody2D rb;
            if (projectile.TryGetComponent<Rigidbody2D>(out rb))
            {
                // 풀에서 재사용한 물리 위치도 총구 위치와 함께 즉시 초기화합니다.
                rb.position = spawnPos;
                rb.rotation = angle;
                rb.angularVelocity = 0f;
                rb.velocity = normalizedDir * projectileSpeed;
            }
            
            // IProj 인터페이스를 구현한 별도 이동 스크립트가 있으면 속도 전달
            IProj iProj;
            if (projectile.TryGetComponent<IProj>(out iProj))
            {
                iProj.SetSpeed(projectileSpeed);
            }

            CombatModifierSnapshot currentSnapshot = playerManager != null && playerManager.playerRelicManager != null
                ? playerManager.playerRelicManager.CombatModifiers
                : CombatModifierSnapshot.Empty;

            bool shouldUseHoming = weaponData != null && weaponData.hasHomingProjectiles;
            shouldUseHoming |= currentSnapshot.HasProjectileHoming;

            HomingProj homingProjectile;
            if (!projectile.TryGetComponent(out homingProjectile) && shouldUseHoming)
            {
                homingProjectile = projectile.AddComponent<HomingProj>();
            }

            if (homingProjectile != null)
            {
                if (!targetSelected && shouldUseHoming)
                {
                    homingTarget = HomingProj.FindClosestEnemy(spawnPos,
                        weaponData != null ? weaponData.homingSearchRadius : 10f);
                }
                homingProjectile.Initialize(shouldUseHoming, projectileSpeed, normalizedDir, homingTarget,
                    weaponData != null ? weaponData.homingTurnSpeed : 180f,
                    weaponData != null ? weaponData.homingLaunchDuration : 0.15f,
                    weaponData != null ? weaponData.projectileRotationOffset : 0f,
                    weaponData != null && weaponData.useConstantHomingSpeed);
            }

            if (weaponData != null && (shouldUseHoming || weaponData.useHomingLaunchAngles))
            {
                if (!projectile.TryGetComponent(out AutoReturnToPool lifetime))
                    lifetime = projectile.AddComponent<AutoReturnToPool>();
                lifetime.InitializeDelay(weaponData.homingLifetime);
            }
            
            if (projectile.TryGetComponent<CollisionObject>(out CollisionObject collisionObj))
            {
                collisionObj.SetProjectileOwner(playerManager != null ? playerManager.transform : transform.root);
                if (weaponData != null)
                {
                    collisionObj.Configure(
                        weaponData.damage * (effectiveDamageMultiplier ?? EffectiveDamageMultiplier) * projectileDamageMultiplier,
                        GetTraits(),
                        chargePercent,
                        weaponData.hitEffectPrefab,
                        currentSnapshot);
                    if (weaponData.usePlayerCircleSpawn && weaponData.hasHomingProjectiles)
                        collisionObj.ConfigureObstacleCollision(CollisionObject.ObstacleMask);
                }
            }

            SpriteRenderer projSprite;
            if (projectile.TryGetComponent<SpriteRenderer>(out projSprite))
            {
                SpriteRenderer weaponSprite;
                if (TryGetComponent<SpriteRenderer>(out weaponSprite))
                {
                    projSprite.sortingLayerID = weaponSprite.sortingLayerID;
                    projSprite.sortingOrder = weaponSprite.sortingOrder + 1; 
                }
                else
                {
                    projSprite.sortingOrder = 10; 
                }
            }

            ConfigureSpawnedProjectile(projectile, normalizedDir, chargePercent);
            ApplyProjectileAnimation(projectile, animationVariantIndex);
            // 풀은 발사마다 원본 스케일을 복원합니다. 차징 보정 뒤에 한 번만 적용합니다.
            projectile.transform.localScale *= EffectSizeMultiplier;
            if (collisionObj != null)
            {
                collisionObj.effectSizeMultiplier = EffectSizeMultiplier;
                collisionObj.fullChargeAttackId = ActiveFullChargeAttackId;
            }
            PlayFireSound();
            return projectile; 
        }

        protected void FireProjectiles(
            Vector2 direction,
            int baseCount,
            float spreadAngle = 15f,
            float chargePercent = 0f,
            float projectileDamageMultiplier = 1f,
            Vector2? aimPoint = null,
            bool includeExtraProjectiles = true,
            bool triggerRangedAttackEvent = true)
        {
            // 충전 시작 직후 놓은 공격도 지연 발사에서 전용 투사체 선택을 유지합니다.
            if (IsFiringGenericChargedAttack && weaponData != null && weaponData.chargedProjectilePrefab != null)
                chargePercent = Mathf.Max(float.Epsilon, chargePercent);
            if (ShouldPlayFireAnimation())
            {
                PlayFireAnimation();
            }

            // 발사 이펙트 생성
            GameObject fireEffectPrefab = GetFireEffectPrefab();
            if (ShouldSpawnFireEffect() && firePoint != null && fireEffectPrefab != null)
            {
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.forward);
                WeaponVFXHelper.PlayFireEffect(fireEffectPrefab, firePoint.position, rotation, firePoint);
            }

            int extra = 0;
            if (includeExtraProjectiles && playerManager != null && playerManager.currentPlayerData != null)
            {
                extra = Mathf.FloorToInt(playerManager.currentPlayerData.extraProjectiles);
            }
            int totalCount = Mathf.Max(1, baseCount) + Mathf.Max(0, extra);
            bool fullCharge = chargePercent >= 1f;
            if (fullCharge && weaponData != null)
                totalCount *= Mathf.Max(1, weaponData.fullChargeProjectileCountMultiplier);

            bool useLaunchAngles = weaponData != null && weaponData.useHomingLaunchAngles &&
                weaponData.homingLaunchAngles != null && weaponData.homingLaunchAngles.Length > 0;
            bool useCircleSpawn = weaponData != null && weaponData.usePlayerCircleSpawn && playerManager != null;
            if (useLaunchAngles || useCircleSpawn)
            {
                // 한 발사 묶음의 목표를 한 번 선택하고 모든 탄이 같은 목표를 향해 출발합니다.
                Vector3 origin = useCircleSpawn ? playerManager.transform.position : firePoint.position;
                origin.z = 0f;
                Collider2D target;
                if (useCircleSpawn && weaponData.hasHomingProjectiles)
                {
                    target = aimPoint.HasValue && playerManager.PlayerCombat != null
                        ? playerManager.PlayerCombat.GetAimedHomingTarget(aimPoint.Value) : null;
                    if (target == null) target = HomingProj.FindClosestEnemyOnScreen(origin);
                }
                else target = HomingProj.FindClosestEnemy(origin, weaponData.homingSearchRadius);
                Vector2 basis = target != null
                    ? (Vector2)target.bounds.center - (Vector2)origin
                    : direction;
                if (basis.sqrMagnitude < 0.0001f) basis = direction;
                if (basis.sqrMagnitude < 0.0001f) basis = firePoint.right;
                float baseAngle = Mathf.Atan2(basis.y, basis.x) * Mathf.Rad2Deg;
                // 각도 배열은 발사 배치만 정의하며 발사 수는 기존 기본 수 + 증가 효과를 따릅니다.
                int pointCount = useCircleSpawn ? Mathf.Max(totalCount, weaponData.playerCircleSpawnPointCount) : 0;
                if (useCircleSpawn)
                {
                    if (circleSpawnPointIndices == null || circleSpawnPointIndices.Length < pointCount)
                        circleSpawnPointIndices = new int[pointCount];
                    for (int i = 0; i < pointCount; i++) circleSpawnPointIndices[i] = i;
                }
                int angleCount = useLaunchAngles ? weaponData.homingLaunchAngles.Length : 1;
                float centerIndex = (angleCount - 1) * 0.5f;
                float halfWidth = Mathf.Min((totalCount - 1) * 0.5f, centerIndex);
                bool sequential = useCircleSpawn && fullCharge && weaponData.fullChargeProjectileInterval > 0f;
                CircleProjectileSpawn[] sequence = sequential ? new CircleProjectileSpawn[totalCount] : null;
                for (int i = 0; i < totalCount; i++)
                {
                    Vector3 spawnPos = origin;
                    float launchAngle = baseAngle;
                    if (useCircleSpawn)
                    {
                        // 부분 섞기로 이번 공격에서 선택한 지점은 다시 뽑지 않습니다.
                        int selected = Random.Range(i, pointCount);
                        int pointIndex = circleSpawnPointIndices[selected];
                        circleSpawnPointIndices[selected] = circleSpawnPointIndices[i];
                        circleSpawnPointIndices[i] = pointIndex;
                        float pointAngle = pointIndex * (Mathf.PI * 2f / pointCount);
                        float radius = Mathf.Max(0.01f, weaponData.playerCircleSpawnRadius);
                        spawnPos += new Vector3(Mathf.Cos(pointAngle), Mathf.Sin(pointAngle), 0f) * radius;
                        // 표적이 없으면 각 생성 지점에서 커서로 직접 발사해 구조물도 맞힐 수 있게 합니다.
                        Vector2 launch = spawnPos - origin;
                        if (target == null && aimPoint.HasValue)
                        {
                            launch = aimPoint.Value - (Vector2)spawnPos;
                            if (launch.sqrMagnitude < 0.0001f) launch = spawnPos - origin;
                        }
                        launchAngle = Mathf.Atan2(launch.y, launch.x) * Mathf.Rad2Deg;
                    }
                    float offset = 0f;
                    if (useLaunchAngles && totalCount > 1 && !useCircleSpawn)
                    {
                        // 탄 수가 늘면 중앙부터 폭을 넓히고, 배열보다 많아도 최대 발사 폭을 유지합니다.
                        float sample = centerIndex + Mathf.Lerp(-halfWidth, halfWidth, i / (float)(totalCount - 1));
                        int lower = Mathf.FloorToInt(sample);
                        int upper = Mathf.Min(lower + 1, angleCount - 1);
                        offset = Mathf.Lerp(weaponData.homingLaunchAngles[lower],
                            weaponData.homingLaunchAngles[upper], sample - lower);
                    }
                    float radians = (launchAngle + offset) * Mathf.Deg2Rad;
                    Vector2 launchDirection = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                    if (sequential)
                        sequence[i] = new CircleProjectileSpawn { Direction = launchDirection, Position = spawnPos };
                    else if (useCircleSpawn)
                        SpawnWithStartEffect(launchDirection, spawnPos, chargePercent, projectileDamageMultiplier, target);
                    else
                        SpawnProj(launchDirection, default, chargePercent, projectileDamageMultiplier, target, true, spawnPos);
                }
                if (sequential)
                    StartCoroutine(FireCircleSequence(sequence, chargePercent, projectileDamageMultiplier, target,
                        weaponData.fullChargeProjectileInterval, weaponData.fullChargePreparationTime,
                        EffectiveDamageMultiplier, initializationVersion, weaponData));
            }

            else if (totalCount <= 1)
            {
                SpawnProj(direction, default, chargePercent, projectileDamageMultiplier);
            }
            else
            {
                if (extraProjectileMode == ExtraProjectileMode.Spread)
                {
                    float baseAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                    
                    if (totalCount == 2)
                    {
                        float startAngle = baseAngle - (spreadAngle / 2f);
                        for (int i = 0; i < 2; i++)
                        {
                            float currentAngle = startAngle + (spreadAngle * i);
                            Vector2 spreadDirection = new Vector2(Mathf.Cos(currentAngle * Mathf.Deg2Rad), Mathf.Sin(currentAngle * Mathf.Deg2Rad));
                            SpawnProj(spreadDirection, default, chargePercent, projectileDamageMultiplier);
                        }
                    }
                    else
                    {
                        float startAngle = baseAngle - (spreadAngle / 2f);
                        float angleStep = spreadAngle / (totalCount - 1);

                        for (int i = 0; i < totalCount; i++)
                        {
                            float currentAngle = startAngle + (angleStep * i);
                            Vector2 spreadDirection = new Vector2(Mathf.Cos(currentAngle * Mathf.Deg2Rad), Mathf.Sin(currentAngle * Mathf.Deg2Rad));
                            SpawnProj(spreadDirection, default, chargePercent, projectileDamageMultiplier);
                        }
                    }
                }
                else if (extraProjectileMode == ExtraProjectileMode.Burst)
                {
                    StartCoroutine(FireBurstRoutine(direction, totalCount, chargePercent, projectileDamageMultiplier));
                }
                else if (extraProjectileMode == ExtraProjectileMode.Parallel)
                {
                    FireParallel(direction, totalCount, chargePercent, projectileDamageMultiplier);
                }
            }

            // 이벤트 발생 (쉐도우 클론 각인 등에서 사용)
            if (triggerRangedAttackEvent)
            {
                EventManager eventManager = playerManager != null ? playerManager.EventManager : null;
                if (eventManager != null && weaponData != null)
                {
                    float baseDamage = weaponData.damage * EffectiveDamageMultiplier * projectileDamageMultiplier;
                    eventManager.TriggerPlayerRangedAttack(direction, totalCount, baseDamage, firePoint, GetProjectilePoolTag());
                }
            }

            PlayWeaponRecoil(direction);
        }

        protected void PlayWeaponRecoil(Vector2 direction, float strength = 1f)
        {
            if (PlayStaffRecoil(strength))
            {
                return;
            }

            if (crossbowRecoil == null)
            {
                crossbowRecoil = GetComponent<WeaponCrossbowRecoil>();
            }

            crossbowRecoil?.Play(direction, strength);
        }

        private IEnumerator FireBurstRoutine(
            Vector2 direction,
            int totalCount,
            float chargePercent,
            float projectileDamageMultiplier)
        {
            for (int i = 0; i < totalCount; i++)
            {
                SpawnProj(direction, default, chargePercent, projectileDamageMultiplier);
                if (i < totalCount - 1)
                {
                    yield return burstWait;
                }
            }
        }

        private void FireParallel(
            Vector2 direction,
            int totalCount,
            float chargePercent,
            float projectileDamageMultiplier)
        {
            Vector2 perp = new Vector2(-direction.y, direction.x).normalized;
            float startOffset = -((totalCount - 1) * parallelSpacing) / 2f;

            for (int i = 0; i < totalCount; i++)
            {
                float currentOffset = startOffset + (i * parallelSpacing);
                Vector3 spawnOffset = new Vector3(perp.x, perp.y, 0f) * currentOffset;
                SpawnProj(direction, spawnOffset, chargePercent, projectileDamageMultiplier);
            }
        }

        protected virtual GameObject GetProjectilePrefab(bool useChargedProjectile)
        {
            return useChargedProjectile && weaponData != null
                ? weaponData.chargedProjectilePrefab
                : currentProjectilePrefab;
        }

        protected virtual string GetProjectilePoolTag() => projectilePoolTag;

        protected virtual Vector2 GetProjectileDirection(Vector2 direction) => direction;

        protected virtual void CancelPendingProjectileSpawns()
        {
            initializationVersion++;
            StopAllCoroutines();
        }

        private IEnumerator FireCircleSequence(CircleProjectileSpawn[] sequence, float chargePercent,
            float projectileDamageMultiplier, Collider2D target, float interval, float preparationTime,
            float damage, int version, WeaponData data)
        {
            // 발사 위치와 피해량을 공격 시작 시점에 고정해 겹친 공격이나 능력치 변경의 영향을 막습니다.
            float nextSpawnTime = Time.time;
            for (int i = 0; i < sequence.Length; i++)
            {
                while (Time.time < nextSpawnTime)
                {
                    if (!isActiveAndEnabled || initializationVersion != version || weaponData != data) yield break;
                    yield return null;
                }
                if (!isActiveAndEnabled || initializationVersion != version || weaponData != data) yield break;
                // 이전 탄의 연출 종료를 기다리지 않고 짧은 준비 연출들을 겹쳐 빠르게 쏟아냅니다.
                SpawnWithStartEffect(sequence[i].Direction, sequence[i].Position, chargePercent,
                    projectileDamageMultiplier, target, damage, preparationTime);
                nextSpawnTime += interval;
            }
        }

        private void SpawnWithStartEffect(Vector2 direction, Vector3 position, float chargePercent,
            float projectileDamageMultiplier, Collider2D target, float? effectiveDamageMultiplier = null,
            float preparationTime = 0f)
        {
            GameObject[] effects = weaponData.projectileStartEffectVariants;
            RuntimeAnimatorController[] variants = weaponData.projectileAnimationVariants;
            int index = nextProjectileAnimationIndex;
            if (effects == null || index >= effects.Length || effects[index] == null || variants == null || variants.Length == 0)
            {
                SpawnProj(direction, default, chargePercent, projectileDamageMultiplier, target, true, position,
                    effectiveDamageMultiplier: effectiveDamageMultiplier);
                return;
            }
            ObjectPoolManager pool = ObjectPoolManager.Instance;
            GameObject effect = pool.SpawnFromPool(effects[index], position, Quaternion.identity);
            if (effect == null) return;
            if (!effect.TryGetComponent(out ProjectileStartEffect startEffect))
            {
                pool.ReturnToPool(effects[index].name, effect);
                SpawnProj(direction, default, chargePercent, projectileDamageMultiplier, target, true, position,
                    effectiveDamageMultiplier: effectiveDamageMultiplier);
                return;
            }
            // 이펙트 재생 전에 이미지를 예약해 겹친 공격도 시작 이펙트와 같은 탄을 사용합니다.
            nextProjectileAnimationIndex = (index + 1) % variants.Length;
            SpriteRenderer renderer = effect.GetComponent<SpriteRenderer>();
            SpriteRenderer weaponRenderer = GetComponent<SpriteRenderer>();
            if (weaponRenderer != null)
            {
                renderer.sortingLayerID = weaponRenderer.sortingLayerID;
                renderer.sortingOrder = weaponRenderer.sortingOrder + 1;
            }
            effect.transform.localScale *= EffectSizeMultiplier;
            int version = initializationVersion;
            WeaponData data = weaponData;
            float damage = effectiveDamageMultiplier ?? EffectiveDamageMultiplier;
            startEffect.Play(pool,
                () => SpawnProj(direction, default, chargePercent, projectileDamageMultiplier, target, true, position, index, damage),
                () => this != null && isActiveAndEnabled && initializationVersion == version && weaponData == data,
                preparationTime);
        }

        private void ApplyProjectileAnimation(GameObject projectile, int? reservedIndex = null)
        {
            RuntimeAnimatorController[] variants = weaponData != null ? weaponData.projectileAnimationVariants : null;
            if (variants == null || variants.Length == 0) return;
            Animator projectileAnimator = projectile.GetComponentInChildren<Animator>();
            if (projectileAnimator == null) return;

            // 공격 묶음이 끝나도 순서를 유지하고 풀에서 재사용한 탄에도 다시 적용합니다.
            int index = reservedIndex ?? nextProjectileAnimationIndex;
            int variantIndex = index % variants.Length;
            RuntimeAnimatorController selected = weaponData.GetProjectileAnimationVariant(variantIndex);
            if (!reservedIndex.HasValue) nextProjectileAnimationIndex = (nextProjectileAnimationIndex + 1) % variants.Length;
            if (selected == null) return;
            if (projectile.TryGetComponent(out ProjectileRarityVisual rarityVisual))
            {
                rarityVisual.SetOverride(selected);
            }
            else
            {
                projectileAnimator.runtimeAnimatorController = selected;
                projectileAnimator.Rebind();
                projectileAnimator.Update(0f);
            }
            if (projectile.TryGetComponent(out SpiritsGuidanceTrail trail))
                trail.SetVariant(variantIndex);
            if (projectile.TryGetComponent(out SpiritsGuidanceLeafTrail leafTrail))
                leafTrail.SetVariant(variantIndex, weaponData.rarity);
        }

        /// <summary>발사된 투사체에 무기 등급 또는 속성 외형과 피격 이펙트를 적용합니다.</summary>
        public virtual void ApplyProjectileVisual(GameObject projectile, bool useChargedProjectile = false)
        {
            ProjectileRarityVisual.Apply(projectile, weaponData, useChargedProjectile);
        }

        protected virtual void ConfigureSpawnedProjectile(GameObject projectile, Vector2 direction, float chargePercent) { }

        protected virtual bool ShouldSpawnFireEffect() => true;
        protected virtual bool ShouldPlayFireAnimation() => true;
    }
}

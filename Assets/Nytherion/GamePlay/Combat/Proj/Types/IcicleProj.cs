using UnityEngine;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Combat;
using Nytherion.Core.Managers;

namespace Nytherion.GamePlay.Combat
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CollisionObject))]
    [RequireComponent(typeof(Collider2D))]
    public class IcicleProj : MonoBehaviour, IProj, IProjModifier
    {
        private static readonly int HitStateHash = Animator.StringToHash("Base Layer.Hit");
        private const float HitReturnTimeout = 0.5f;

        [Header("Animation Trigger Names")]
        [SerializeField] private string launchTrigger = "Launch";
        [SerializeField] private string hitTrigger = "Hit";

        [Header("Trail Settings")]
        [SerializeField] private Texture2D trailTexture;
        [SerializeField, Min(0f)] private float trailParticlesPerUnit = 2.5f;
        [SerializeField, Min(0.01f)] private float trailLifetime = 0.32f;
        [SerializeField, Min(0.01f)] private float trailSize = 0.9f;
        [SerializeField, Min(0f)] private float trailSpread = 0.08f;
        [SerializeField, Min(0f)] private float trailDriftSpeed = 0.18f;
        [SerializeField] private Vector2 trailLocalOffset = new Vector2(-0.3f, 0f);
        [SerializeField] private Color trailColor = new Color(0.8f, 0.95f, 1f, 1f);

        [Header("Relic Split Settings")]
        [SerializeField] private string requiredRelicName = "Glacial Prism";
        [SerializeField] private string requiredRelicKoreanName = "빙결 프리즘";
        public bool canSplit = true;

        [Header("Split Physics Settings")]
        public int splitCount = 3;
        public float splitAngle = 60f;
        public float splitSpeedMultiplier = 1.0f;
        public float splitDamageMultiplier = 0.5f;

        private Rigidbody2D rb;
        private CollisionObject collisionObj;
        private Collider2D myCollider;
        private Animator animator;
        private SpriteRenderer projectileRenderer;
        private int projectileSortingOrder;
        private ParticleSystem trailParticleSystem;
        private Material trailMaterial;

        private float speed;
        private bool isHit;
        private Collider2D ignoredCollider;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            collisionObj = GetComponent<CollisionObject>();
            myCollider = GetComponent<Collider2D>();
            projectileRenderer = GetComponent<SpriteRenderer>();
            if (projectileRenderer != null) projectileSortingOrder = projectileRenderer.sortingOrder;
            animator = GetComponentInChildren<Animator>();
            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }

            CreateTrailParticleSystem();
        }

        private void OnEnable()
        {
            CancelInvoke(nameof(FinishHit));
            isHit = false;
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                // 풀에서 다시 꺼낼 때 이전 충돌 상태와 대기 중인 트리거를 초기화합니다.
                animator.Rebind();
                animator.Play(0, 0, 0f);
                animator.Update(0f);
            }
            if (projectileRenderer != null) projectileRenderer.sortingOrder = projectileSortingOrder;
            if (myCollider != null)
            {
                myCollider.enabled = true;
            }
            // 발사 시점에 강제 고정을 보장하기 위해 velocity 초기화
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
            }

            StopTrail(true);
            
            // 유물 장착 상태 검사 (분열 여부 실시간 갱신)
            CheckRelicSplit();
            
        }

        private void OnDisable()
        {
            CancelInvoke(nameof(FinishHit));
            // 풀로 반환되어 비활성화될 때 물리적 충돌 무시 설정을 복구
            ResetIgnoredCollider();
            StopTrail(true);
        }

        private void OnDestroy()
        {
            if (trailMaterial != null)
            {
                Destroy(trailMaterial);
            }
        }

        // IProj 구현: RangedWeapon 등에서 호출됨
        public void SetSpeed(float speed)
        {
            this.speed = speed;
            // RangedWeapon이 rb.velocity를 강제로 주입하므로, 
            // Start 상태에 머물러야 하기 때문에 강제로 속도를 0으로 덮어씀
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
            }
        }

        // 유물 장착 상태를 검사하여 분열 기능 활성화 여부를 세팅
        private void CheckRelicSplit()
        {
            // 이미 2차 분열이 방지된 자식 투사체는 검사에서 제외
            if (!canSplit) return;

            // 기본적으로는 유물이 없으므로 false로 초기화
            canSplit = false;

            if (collisionObj != null)
            {
                CombatModifierSnapshot modifiers = collisionObj.ModifierSnapshot;
                canSplit = modifiers.IsActive(requiredRelicName) || modifiers.IsActive(requiredRelicKoreanName);
            }
        }

        // 특정 콜라이더와의 물리적 충돌을 무시하도록 설정
        public void SetIgnoredCollider(Collider2D targetCollider)
        {
            ignoredCollider = targetCollider;
            if (myCollider != null && ignoredCollider != null)
            {
                Physics2D.IgnoreCollision(myCollider, ignoredCollider, true);
            }
        }

        // 특정 콜라이더와의 물리적 충돌 무시를 해제하고 초기화
        private void ResetIgnoredCollider()
        {
            if (myCollider != null && ignoredCollider != null)
            {
                Physics2D.IgnoreCollision(myCollider, ignoredCollider, false);
            }
            ignoredCollider = null;
        }

        // 애니메이션 이벤트: Start 애니메이션 종료 시점에 호출
        public void LaunchProjectile()
        {
            if (isHit) return;

            if (rb != null)
            {
                rb.velocity = (Vector2)transform.right * speed;
            }

            PlayTrail();

            if (animator != null && !string.IsNullOrEmpty(launchTrigger))
            {
                animator.SetTrigger(launchTrigger);
            }
        }

        // IProjModifier 구현: CollisionObject가 충돌 시 OnHit를 호출함
        public bool OnHit(Collider2D target)
        {
            // 이미 충돌이 완료된 상태면 true 리턴해서 소멸 방지
            if (isHit) return true;

            isHit = true;
            // 애니메이션 종료 이벤트가 누락되어도 충돌한 투사체는 반드시 반환합니다.
            Invoke(nameof(FinishHit), HitReturnTimeout);
            if (projectileRenderer != null)
                projectileRenderer.sortingOrder = Mathf.Max(WeaponVFXHelper.HitEffectSortingOrder, projectileRenderer.sortingOrder);
            
            if (rb != null)
            {
                rb.velocity = Vector2.zero;
            }

            StopTrail(false);

            if (myCollider != null)
            {
                myCollider.enabled = false;
            }

            // 적 충돌 시 특수 피격 이펙트 생성
            if (target.CompareTag("Enemy"))
            {
                // 충돌 지점 계산 (적의 콜라이더에서 투사체의 현재 위치와 가장 가까운 지점)
                Vector2 hitPoint = target.ClosestPoint(transform.position);

                // 충돌 지점에서 적의 중심으로 향하는 벡터
                Vector2 direction = ((Vector2)target.transform.position - hitPoint).normalized;

                // direction이 zero vector에 가까울 때의 방어 코드 (투사체가 이미 중심에 겹친 경우 등)
                if (direction.sqrMagnitude < 0.001f)
                {
                    direction = transform.right; // 투사체의 진행 방향을 fallback으로 사용
                }

                // 이펙트의 up 방향이 direction을 향하도록 회전값(Z축 회전) 계산
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.forward);

                if (ObjectPoolManager.Instance != null)
                {
                    GameObject effectObj = ObjectPoolManager.Instance.SpawnFromPool("IcicleHitVFX", hitPoint, rotation);
                    if (effectObj != null)
                    {
                        WeaponVFXHelper.ApplyHitEffectSorting(effectObj);
                        if (effectObj.TryGetComponent(out SpriteRenderer effectRenderer))
                        {
                            effectRenderer.flipX = Random.value < 0.5f;
                        }
                    }
                }
            }

            // 분열 처리 (적 충돌 시에만 분열 및 canSplit이 켜져 있을 때만 분열)
            if (target.CompareTag("Enemy") && canSplit)
            {
                TriggerSplit(target);
            }

            if (animator != null && animator.isActiveAndEnabled &&
                animator.runtimeAnimatorController != null && animator.HasState(0, HitStateHash))
            {
                // Start에서 충돌하면 Launch 이벤트가 차단되므로 Repeat를 거치지 않고 Hit를 재생합니다.
                if (!string.IsNullOrEmpty(launchTrigger)) animator.ResetTrigger(launchTrigger);
                if (!string.IsNullOrEmpty(hitTrigger)) animator.ResetTrigger(hitTrigger);
                animator.Play(HitStateHash, 0, 0f);
            }
            else if (animator != null && animator.isActiveAndEnabled &&
                animator.runtimeAnimatorController != null && !string.IsNullOrEmpty(hitTrigger))
            {
                animator.SetTrigger(hitTrigger);
            }
            else
            {
                FinishHit();
            }

            // true를 반환하면 CollisionObject가 ReturnToPool()을 즉시 호출하지 않음
            return true;
        }

        // 적과 충돌 시 부채꼴 분열 처리
        private void TriggerSplit(Collider2D target)
        {
            if (collisionObj == null) return;

            string targetPoolTag = collisionObj.poolTag;
            if (string.IsNullOrEmpty(targetPoolTag)) return;

            // 현재 날아가는 진행 방향 계산
            Vector2 currentDir = transform.right;
            if (rb != null && rb.velocity.sqrMagnitude > 0.1f)
            {
                currentDir = rb.velocity.normalized;
            }

            float baseAngle = Mathf.Atan2(currentDir.y, currentDir.x) * Mathf.Rad2Deg;
            float startAngle = baseAngle - (splitAngle / 2f);
            float angleStep = splitCount > 1 ? splitAngle / (splitCount - 1) : 0f;

            for (int i = 0; i < splitCount; i++)
            {
                float currentA = startAngle + (angleStep * i);
                Vector2 spreadDirection = new Vector2(
                    Mathf.Cos(currentA * Mathf.Deg2Rad),
                    Mathf.Sin(currentA * Mathf.Deg2Rad)
                );

                GameObject fragment = ObjectPoolManager.Instance.SpawnFromPool(targetPoolTag, transform.position, Quaternion.identity);

                if (fragment != null)
                {
                    float size = collisionObj != null ? collisionObj.effectSizeMultiplier : 1f;
                    fragment.transform.localScale *= size;
                    fragment.transform.rotation = Quaternion.AngleAxis(currentA, Vector3.forward);

                    // 자식 IcicleProj 컴포넌트 처리
                    if (fragment.TryGetComponent<IcicleProj>(out IcicleProj childProj))
                    {
                        childProj.canSplit = false; // 2차 분열 방지
                        childProj.SetSpeed(speed * splitSpeedMultiplier); // 속도 설정
                        
                        // 방금 맞춘 적과의 충돌 무시 처리
                        childProj.SetIgnoredCollider(target);

                        ProjectileRarityVisual.Copy(this, fragment);
                        childProj.LaunchProjectile(); // 즉시 발사 및 Repeat 애니메이션 재생
                    }

                    // 데미지 배율 적용
                    if (fragment.TryGetComponent<CollisionObject>(out CollisionObject fragCol))
                    {
                        fragCol.effectSizeMultiplier = size;
                        fragCol.damage = collisionObj.damage * splitDamageMultiplier;
                    }
                }
            }
        }

        // 애니메이션 이벤트: Hit 애니메이션 종료 시점에 호출
        public void FinishHit()
        {
            CancelInvoke(nameof(FinishHit));
            if (collisionObj != null)
            {
                collisionObj.ReturnToPool();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void CreateTrailParticleSystem()
        {
            if (trailTexture == null || trailParticleSystem != null)
            {
                return;
            }

            GameObject trailObject = new GameObject("IcicleTrail");
            trailObject.layer = gameObject.layer;
            trailObject.transform.SetParent(transform, false);
            trailObject.transform.localPosition = trailLocalOffset;

            trailParticleSystem = trailObject.AddComponent<ParticleSystem>();
            trailParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = trailParticleSystem.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(
                trailLifetime * 0.75f,
                trailLifetime * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(
                trailDriftSpeed * 0.6f,
                trailDriftSpeed);
            main.startSize = trailSize;
            main.startRotation = 0f;
            main.startColor = trailColor;
            main.maxParticles = 64;

            ParticleSystem.EmissionModule emission = trailParticleSystem.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = trailParticlesPerUnit;

            ParticleSystem.ShapeModule shape = trailParticleSystem.shape;
            shape.enabled = trailSpread > 0f;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = trailSpread;
            shape.radiusThickness = 1f;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = trailParticleSystem.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient fadeGradient = new Gradient();
            fadeGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = fadeGradient;

            ParticleSystem.TextureSheetAnimationModule textureAnimation = trailParticleSystem.textureSheetAnimation;
            textureAnimation.enabled = true;
            textureAnimation.mode = ParticleSystemAnimationMode.Grid;
            textureAnimation.numTilesX = 4;
            textureAnimation.numTilesY = 1;
            textureAnimation.animation = ParticleSystemAnimationType.WholeSheet;
            textureAnimation.frameOverTime = new ParticleSystem.MinMaxCurve(
                1f,
                AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
            textureAnimation.cycleCount = 1;

            ParticleSystemRenderer trailRenderer = trailObject.GetComponent<ParticleSystemRenderer>();
            trailRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            trailRenderer.alignment = ParticleSystemRenderSpace.View;

            if (projectileRenderer != null)
            {
                trailRenderer.sortingLayerID = projectileRenderer.sortingLayerID;
                trailRenderer.sortingOrder = projectileRenderer.sortingOrder - 1;
            }

            Shader trailShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (trailShader == null)
            {
                trailShader = Shader.Find("Sprites/Default");
            }

            if (trailShader == null)
            {
                Debug.LogWarning("[IcicleProj] IcicleTrail에 사용할 Unlit Sprite 셰이더를 찾지 못했습니다.", this);
                return;
            }

            trailMaterial = new Material(trailShader);

            trailMaterial.name = "IcicleTrail (Runtime)";
            trailMaterial.hideFlags = HideFlags.HideAndDontSave;
            trailMaterial.mainTexture = trailTexture;
            trailRenderer.sharedMaterial = trailMaterial;
        }

        private void PlayTrail()
        {
            if (trailParticleSystem == null)
            {
                CreateTrailParticleSystem();
            }

            if (trailParticleSystem != null)
            {
                trailParticleSystem.Play(true);
            }
        }

        private void StopTrail(bool clearParticles)
        {
            if (trailParticleSystem == null)
            {
                return;
            }

            ParticleSystemStopBehavior stopBehavior = clearParticles
                ? ParticleSystemStopBehavior.StopEmittingAndClear
                : ParticleSystemStopBehavior.StopEmitting;
            trailParticleSystem.Stop(true, stopBehavior);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.GamePlay.Dungeon;
using Nytherion.GamePlay.Items;


using UnityEngine;
using VContainer;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;

namespace Nytherion.GamePlay.Characters.Enemy
{
    public class EnemyBase : MonoBehaviour, IGroundDamageable
    {
        private const string HitFlashShaderName = "Custom/SpriteFlash";
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static Material sharedHitFlashMaterial;
        
        public EnemyData enemyData;
        private static readonly EliteEnemySettings defaultEliteSettings = new();
        private EnemyEliteController eliteController;
        public bool IsElite { get; private set; }
        public EliteEnemySettings EliteSettings => enemyData?.eliteSettings ?? defaultEliteSettings;
        public EliteAttackPattern ElitePattern => IsElite
            ? EliteSettings.ResolvePattern(enemyData.enemyName) : EliteAttackPattern.None;
        public bool HasElitePattern(EliteAttackPattern pattern) => IsElite && ElitePattern == pattern;
        public float AttackDamage => enemyData == null ? 0f : enemyData.damageAmount *
            (IsElite ? Mathf.Max(1f, EliteSettings.damageMultiplier) : 1f);
        public int EliteAttackCount => EliteSettings.attackCount > 0 ? EliteSettings.attackCount :
            ElitePattern == EliteAttackPattern.Shooter ? 3 : 2;
        public int EliteProjectileCount => EliteSettings.projectileCount > 0 ? EliteSettings.projectileCount :
            ElitePattern == EliteAttackPattern.Eel ? 5 : 3;

        private static readonly HashSet<EnemyBase> activeBosses = new HashSet<EnemyBase>();
        private static bool lastReportedBossActive;

        public static event System.Action<bool> OnActiveBossStateChanged;

        public static bool HasActiveBoss
        {
            get
            {
                PruneActiveBosses();
                return activeBosses.Count > 0;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticBossState()
        {
            activeBosses.Clear();
            lastReportedBossActive = false;
            OnActiveBossStateChanged = null;
        }

        /// <summary>
        /// 실제 보스 개체인지 판정합니다. 보스 소환물·투사체·기둥은 제외합니다.
        /// </summary>
        public bool IsBoss =>
            (enemyData != null && !string.IsNullOrEmpty(enemyData.enemyName) &&
             enemyData.enemyName.StartsWith("Boss_", System.StringComparison.Ordinal)) ||
            this is BossDemonSlimeEnemy ||
            this is BossGameMasterEnemy;

        private static void PruneActiveBosses()
        {
            activeBosses.RemoveWhere(boss => boss == null || boss.isDead || !boss.gameObject.activeInHierarchy || !boss.IsBoss);
        }

        private static void NotifyBossStateIfChanged()
        {
            PruneActiveBosses();
            bool hasBoss = activeBosses.Count > 0;
            if (hasBoss == lastReportedBossActive) return;
            lastReportedBossActive = hasBoss;
            OnActiveBossStateChanged?.Invoke(hasBoss);
        }

        private void UpdateActiveBossRegistration(bool allowRegister)
        {
            if (allowRegister && IsBoss && !isDead && gameObject.activeInHierarchy)
            {
                activeBosses.Add(this);
            }
            else
            {
                activeBosses.Remove(this);
            }
            NotifyBossStateIfChanged();
        }

        public void SetElite(bool elite)
        {
            elite = elite && enemyData != null && EliteSettings.enabled && !HasUnlimitedHealth && !IsBoss;
            if (IsElite == elite) return;
            float healthRatio = MaxHealth > 0f ? currentHealth / MaxHealth : 1f;
            IsElite = elite;
            MaxHealth = InitialHealth * (elite ? Mathf.Max(1f, EliteSettings.healthMultiplier) : 1f);
            currentHealth = MaxHealth * healthRatio;
            if (elite)
            {
                if (eliteController == null) eliteController = gameObject.AddComponent<EnemyEliteController>();
                eliteController.Apply(spriteRenderer, EliteSettings);
                if (HasElitePattern(EliteAttackPattern.SwordFish) && GetComponent<SharkThrustMovement>() == null)
                    gameObject.AddComponent<SharkThrustMovement>();
            }
            else eliteController?.ResetForReuse();
        }
        private float currentHealth;
        public float CurrentHealth => currentHealth;
        public void RestoreEncounterHealth(float health)
        {
            if (!isDead) currentHealth = Mathf.Clamp(health, 0.01f, MaxHealth);
        }
        public float MaxHealth { get; private set; }
        public bool isDead { get; private set; } = false;
        public bool IsDeathPresentationPlaying { get; private set; }
        protected virtual bool HasUnlimitedHealth => false;
        protected virtual float InitialHealth => enemyData != null ? enemyData.maxHealth : 0f;
        protected virtual bool CanReceiveDamage => true;

        protected virtual bool TryHandleLethalDamage() => false;

        protected void SetPhaseHealth(float health)
        {
            MaxHealth = Mathf.Max(1f, health);
            currentHealth = MaxHealth;
        }

        public RoomFirstDungeonGenerator.Room homeRoom { get; set; }
        private CurrencyDataManager currencyDataManager;
        public EnemyAIController aiController;
        private EventManager eventManager;
        private StatusEffectManager statusEffectManager;
        private PlayerManager playerManager;
        private string poolTag;

        [Header("Hit Flash")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        public SpriteRenderer BodyRenderer => spriteRenderer;
        [SerializeField] private Color hitColor = Color.red;
        [SerializeField] private float hitFlashDuration = 0.08f;
        [SerializeField, Range(0f, 1f)] private float hitFlashStrength = 0.9f;
        [SerializeField, Min(0f)] private float hitFlashHoldDuration = 0.03f;
        private Color originalColor = Color.white;
        private Coroutine hitFlashCoroutine;
        private MaterialPropertyBlock hitFlashProperties;
        private Color flashColorBeforeHit;
        private float flashAmountBeforeHit;
        private Material materialBeforeHitFlash;
        private bool isHitFlashMaterialApplied;

        [Header("지면 공격 피격 범위")]
        [Tooltip("지면 공격의 대상 위치를 구할 몸체 콜라이더입니다. 비워 두면 루트의 콜라이더를 먼저 사용합니다. 공격 범위 콜라이더는 지정하지 마세요.")]
        [SerializeField] private Collider2D groundBodyCollider;
        // 기존 원형 영역 API의 직렬화 호환용입니다. 지면 피해는 몸체 전체 크기로 판정합니다.
        [SerializeField, HideInInspector, Range(0.05f, 1f)] private float groundHitRadiusRatio = 0.5f;

        [Header("Death Pixel Dissolve")]
        [SerializeField, Min(0.01f)] private float deathDissolveDuration = 1.6f;
        [SerializeField, Min(1f)] private float deathDissolvePixelSize = 3f;

        private EnemyDeathDissolve deathDissolve;

        public Vector3 GetFootPosition()
        {
            // 공격 범위 콜라이더가 아닌 본체 스프라이트 하단을 발 위치로 사용합니다.
            if (spriteRenderer != null && spriteRenderer.sprite != null)
            {
                Bounds bounds = spriteRenderer.bounds;
                return new Vector3(bounds.center.x, bounds.min.y, transform.position.z);
            }
            if (TryGetGroundHitBounds(out Bounds bodyBounds))
                return new Vector3(bodyBounds.center.x, bodyBounds.min.y, transform.position.z);
            return transform.position;
        }

        public bool TryGetGroundHitBounds(out Bounds bounds)
        {
            if (groundBodyCollider == null)
            {
                groundBodyCollider = GetComponent<Collider2D>();
                if (groundBodyCollider == null && spriteRenderer != null)
                    groundBodyCollider = spriteRenderer.GetComponent<Collider2D>();
            }
            bounds = default;
            if (isDead || groundBodyCollider == null || !groundBodyCollider.enabled ||
                !groundBodyCollider.gameObject.activeInHierarchy)
                return false;

            bounds = groundBodyCollider.bounds;
            return bounds.size.x > 0f && bounds.size.y > 0f;
        }

        public bool TryGetGroundHitCircle(out Vector2 center, out float radius)
        {
            center = transform.position;
            radius = 0f;
            if (!TryGetGroundHitBounds(out Bounds bounds)) return false;
            radius = Mathf.Min(bounds.extents.x, bounds.extents.y) * Mathf.Clamp(groundHitRadiusRatio, 0.05f, 1f);
            // 시전·조준에 사용하는 평면 좌표와 맞춥니다. 아래쪽으로 옮기면 표시 타원 안에서도 적이 빗나갑니다.
            center = bounds.center;
            return radius > 0f;
        }

        private void Awake()
        {
            hitFlashProperties = new MaterialPropertyBlock();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                originalColor = spriteRenderer.color;
            }
            Nytherion.GamePlay.Rendering.GroundDepthSorting.Attach(gameObject, spriteRenderer, groundBodyCollider);

            deathDissolve = GetComponent<EnemyDeathDissolve>();
            if (deathDissolve == null)
            {
                deathDissolve = gameObject.AddComponent<EnemyDeathDissolve>();
            }

            statusEffectManager = GetComponent<StatusEffectManager>();
            if (statusEffectManager == null)
            {
                statusEffectManager = gameObject.AddComponent<StatusEffectManager>();
            }
        }

        [Inject]
        public void Construct(EventManager eventManager, CurrencyDataManager currencyDataManager, PlayerManager playerManager)
        {
            this.eventManager = eventManager;
            this.currencyDataManager = currencyDataManager;
            this.playerManager = playerManager;
        }
        public virtual void Initialize(EnemyData data)
        {
            if (data == null) return;

            enemyData = data;
            poolTag = data.enemyName;
            MaxHealth = InitialHealth;
            currentHealth = MaxHealth;
            isDead = false;
            IsDeathPresentationPlaying = false;
            homeRoom = null;
            gameObject.SetActive(true);
            deathDissolve?.ResetState(spriteRenderer);

            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
                hitFlashCoroutine = null;
            }
            RestoreHitFlashMaterial();
            eliteController?.ResetForReuse();
            IsElite = false;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalColor;
            }

            aiController = GetComponent<EnemyAIController>();
            if (aiController != null)
            {
                aiController.ResetForReuse(data);
            }

            if (statusEffectManager != null)
            {
                statusEffectManager.ClearAllEffects();
                statusEffectManager.ConfigureCombatContext(playerManager);
            }

            UpdateActiveBossRegistration(true);
            eventManager?.TriggerEnemySpawned(this);
        }

        protected virtual void OnEnable()
        {
            UpdateActiveBossRegistration(true);
        }

        protected virtual void OnDisable()
        {
            UpdateActiveBossRegistration(false);
        }

        protected virtual void OnDestroy()
        {
            UpdateActiveBossRegistration(false);
        }

        public void TakeDamage(float damageAmount, bool isChain = false)
        {
            ApplyDamage(damageAmount, isChain, false);
        }

        public void TakeDamage(float damageAmount, bool isChain, IReadOnlyList<EquipmentTrait> attackTraits, Vector2? hitPoint = null)
        {
            ApplyDamage(damageAmount, isChain, false, attackTraits, hitPoint);
        }

        public void TakeDamage(float damageAmount, bool isChain, IReadOnlyList<EquipmentTrait> attackTraits, Vector2? hitPoint, bool forceCritical)
        {
            ApplyDamage(damageAmount, isChain, false, attackTraits, hitPoint, forceCritical);
        }

        public void TakeDamageOverTime(float damageAmount)
        {
            ApplyDamage(damageAmount, false, true);
        }

        protected virtual float ModifyIncomingDamage(float damageAmount, Vector2? hitPoint) => damageAmount;

        private void ApplyDamage(float damageAmount, bool isChain, bool isDamageOverTime,
            IReadOnlyList<EquipmentTrait> attackTraits = null, Vector2? hitPoint = null, bool forceCritical = false)
        {
            if (isDead || !CanReceiveDamage) return;

            // 치명타 계산 전에 상태이상과 타격 전 체력 비율을 저장해 이벤트 순서에 따른 차이를 막습니다.
            bool targetWasChilled = statusEffectManager != null && statusEffectManager.TryGetEffect(out IceEffect _);
            bool targetWasCursed = statusEffectManager != null && statusEffectManager.TryGetEffect(out CurseEffect _);
            float preHitHealthRatio = MaxHealth > 0f ? Mathf.Clamp01(currentHealth / MaxHealth) : 1f;

            // 같은 적중 안에서 합산하므로 치명타와 적중 효과를 다시 발동시키지 않습니다.
            // 지속 피해와 유물·번개의 연쇄 피해는 주사위 추첨과 조건부 피해 보너스에서 제외합니다.
            if (!isDamageOverTime && !isChain && damageAmount > 0f && playerManager != null)
            {
                if (playerManager.TryGetComponent(out PipCompletionRuntime diceBonus))
                {
                    damageAmount *= diceBonus.RollDamageMultiplier();
                }

                if (playerManager.TryGetComponent(out ConditionalDamageBonusRuntime conditionalDamageBonus))
                {
                    damageAmount *= conditionalDamageBonus.GetDamageMultiplier(this, preHitHealthRatio);
                }
            }

            // StatusEffectManager를 통한 데미지 배율 적용
            if (statusEffectManager != null)
            {
                damageAmount *= statusEffectManager.GetReceivedDamageMultiplier();
            }

            bool isCritical = false;
            if (playerManager != null && playerManager.currentPlayerData != null)
            {
                bool guaranteedDirectCrit = forceCritical && !isChain && !isDamageOverTime && damageAmount > 0f;
                float chance = playerManager.currentPlayerData.critChance;
                if (!isChain && !isDamageOverTime && damageAmount > 0f && targetWasChilled &&
                    playerManager.TryGetComponent(out ChilledTargetCritRuntime chilledCritBonus))
                {
                    chance += chilledCritBonus.CritChanceBonus;
                }
                if (!isChain && !isDamageOverTime && damageAmount > 0f && targetWasCursed &&
                    playerManager.TryGetComponent(out CursedTargetCritRuntime cursedCritBonus))
                {
                    chance += cursedCritBonus.CritChanceBonus;
                }
                if (guaranteedDirectCrit || UnityEngine.Random.value <= chance)
                {
                    isCritical = true;
                    float multiplier = playerManager.currentPlayerData.critDamageMultiplier;
                    if (statusEffectManager != null)
                    {
                        multiplier += statusEffectManager.GetCritDamageMultiplierModifier();
                    }
                    damageAmount *= multiplier;
                }
            }

            damageAmount = ModifyIncomingDamage(damageAmount, hitPoint);
            PlayHitFlash();
            // 이번 적중 이벤트에서 처음 부여한 감전은 다음 직접 타격부터 추가 피해를 줍니다.
            bool hadLightningBeforeHit = !isChain && !isDamageOverTime && statusEffectManager != null && statusEffectManager.HasEffect("Lightning");
            if (eventManager != null)
            {
                eventManager.TriggerEnemyDamagedByPlayerWithCrit(
                    damageAmount,
                    isCritical,
                    this,
                    isChain,
                    isDamageOverTime,
                    attackTraits,
                    targetWasChilled,
                    targetWasCursed);
            }

            // 신성 가호 타격 회복 트리거
            if (statusEffectManager != null && statusEffectManager.HasEffect("Holy"))
            {
                statusEffectManager.TriggerHolyHeal();
            }

            // 감전된 적의 직접 피격에만 추가 피해를 주며 추가 피해는 재귀 발동하지 않습니다.
            if (hadLightningBeforeHit && statusEffectManager != null && statusEffectManager.HasEffect("Lightning"))
            {
                statusEffectManager.TriggerLightningBonusDamage(damageAmount);
            }

            // 허수아비도 피격 효과와 전투 이벤트는 처리하되 체력은 소모하지 않습니다.
            if (!HasUnlimitedHealth)
            {
                currentHealth -= damageAmount;
                if (currentHealth <= 0 && !TryHandleLethalDamage()) Die();
            }
        }

        private void Die()
        {
            BeginDeathPresentation(true);
        }

        public void DespawnWithDeathPresentation()
        {
            BeginDeathPresentation(false);
        }

        private void BeginDeathPresentation(bool grantKillRewards)
        {
            if (isDead) return;

            isDead = true;
            UpdateActiveBossRegistration(false);
            IsDeathPresentationPlaying = true;
            if (grantKillRewards) DropItems();
            else currentHealth = 0f;

            if (aiController != null)
            {
                aiController.PrepareForPoolReturn();
            }

            RoomFirstDungeonGenerator.Room deathRoom = homeRoom;
            if (deathRoom != null)
            {
                deathRoom.enemies.Remove(this);
            }

            if (grantKillRewards) eventManager?.TriggerEnemyDeathEvent(this);
            else homeRoom = null;

            // 사망 시 전파 효과를 처리한 뒤 소멸 연출 전에 상태 이상과 이펙트를 정리합니다.
            statusEffectManager?.ClearAllEffects();

            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
                hitFlashCoroutine = null;
            }
            RestoreHitFlashMaterial();
            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalColor;
            }

            PlayDeathPresentation(() =>
            {
                IsDeathPresentationPlaying = false;
                ReturnToPool();
            });
        }

        protected virtual void PlayDeathPresentation(System.Action onComplete)
        {
            if (deathDissolve != null)
            {
                deathDissolve.Play(
                    spriteRenderer,
                    deathDissolveDuration,
                    deathDissolvePixelSize,
                    onComplete);
            }
            else
            {
                onComplete?.Invoke();
            }
        }

        private void ReturnToPool()
        {
            if (ObjectPoolManager.Instance != null && !string.IsNullOrEmpty(poolTag))
            {
                ObjectPoolManager.Instance.ReturnToPool(poolTag, gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
        private void PlayHitFlash()
        {
            if (spriteRenderer == null) return;

            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
                RestoreHitFlashMaterial();
            }

            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            float totalDuration = Mathf.Max(0f, hitFlashDuration);
            float holdDuration = Mathf.Min(totalDuration, Mathf.Max(0f, hitFlashHoldDuration));
            Color baseColor = originalColor;
            spriteRenderer.color = baseColor;
            bool useFlashMaterial = TryApplyHitFlashMaterial();
            float elapsed = 0f;
            while (elapsed < totalDuration)
            {
                float fadeProgress = elapsed <= holdDuration ? 0f :
                    (elapsed - holdDuration) / Mathf.Max(0.0001f, totalDuration - holdDuration);
                float amount = Mathf.Clamp01(hitFlashStrength) *
                    (1f - Mathf.SmoothStep(0f, 1f, fadeProgress));
                if (useFlashMaterial) SetHitFlash(hitColor, amount);
                else
                {
                    Color tint = Color.Lerp(baseColor, hitColor, amount);
                    tint.a = baseColor.a;
                    spriteRenderer.color = tint;
                }
                yield return null;
                elapsed += Time.deltaTime;
            }

            RestoreHitFlashMaterial();
            spriteRenderer.color = originalColor;
            hitFlashCoroutine = null;
        }

        private bool TryApplyHitFlashMaterial()
        {
            Shader flashShader = Shader.Find(HitFlashShaderName);
            if (flashShader == null)
            {
                return false;
            }

            materialBeforeHitFlash = spriteRenderer.sharedMaterial;
            spriteRenderer.GetPropertyBlock(hitFlashProperties);
            flashColorBeforeHit = hitFlashProperties.GetColor(FlashColorId);
            flashAmountBeforeHit = hitFlashProperties.GetFloat(FlashAmountId);
            // Compatible materials already support the flash property block. Keep their outline settings.
            if (materialBeforeHitFlash == null || materialBeforeHitFlash.shader != flashShader)
            {
                if (sharedHitFlashMaterial == null || sharedHitFlashMaterial.shader != flashShader)
                {
                    sharedHitFlashMaterial = new Material(flashShader)
                    {
                        name = "Shared Enemy Hit Flash",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
                spriteRenderer.sharedMaterial = sharedHitFlashMaterial;
            }
            isHitFlashMaterialApplied = true;
            return true;
        }

        private void SetHitFlash(Color flashColor, float amount)
        {
            // Read the current sprite properties instead of reapplying an earlier texture.
            spriteRenderer.GetPropertyBlock(hitFlashProperties);
            hitFlashProperties.SetColor(FlashColorId, flashColor);
            hitFlashProperties.SetFloat(FlashAmountId, Mathf.Clamp01(amount));
            spriteRenderer.SetPropertyBlock(hitFlashProperties);
        }

        private void RestoreHitFlashMaterial()
        {
            if (!isHitFlashMaterialApplied || spriteRenderer == null)
            {
                return;
            }

            spriteRenderer.sharedMaterial = materialBeforeHitFlash;
            spriteRenderer.GetPropertyBlock(hitFlashProperties);
            hitFlashProperties.SetColor(FlashColorId, flashColorBeforeHit);
            hitFlashProperties.SetFloat(FlashAmountId, flashAmountBeforeHit);
            spriteRenderer.SetPropertyBlock(hitFlashProperties);
            materialBeforeHitFlash = null;
            isHitFlashMaterialApplied = false;
        }

        private void DropItems()
        {
            if (enemyData == null || enemyData.dropChance <= 0f || enemyData.goldDropAmount <= 0 ||
                (enemyData.dropChance < 1f && Random.value >= enemyData.dropChance)) return;
            GameObject prefab = enemyData.goldDropPrefab;
            if (prefab == null || prefab.GetComponent<ItemPickup>() == null)
            {
                Debug.LogError($"[Enemy Drop] {enemyData.enemyName}: Assign a gold drop prefab with ItemPickup in EnemyData.", this);
                return;
            }

            DungeonManager dungeon = FindObjectOfType<DungeonManager>();
            // Coins belong to the dungeon, so returning the dead enemy to its pool cannot remove them.
            Transform parent = dungeon != null ? dungeon.transform : null;
            int gold = Mathf.RoundToInt(enemyData.goldDropAmount *
                (IsElite ? Mathf.Max(1f, EliteSettings.goldMultiplier) : 1f));
            ItemPickup.SpawnGold(prefab, GetFootPosition(), gold, parent, currencyDataManager);
        }
       /* private void OnCollisionEnter2D(Collision2D collision)
        {
            Debug.Log(collision.gameObject.tag);
            if (collision.gameObject.CompareTag(Tags.Player)||collision.gameObject.CompareTag(Tags.Weapon))
            {
                Debug.Log($"{enemyData.enemyName}이(가) 플레이어와 충돌하여 즉시 사망합니다.");
                Die();
            }
        }*/

        /*private void OnTriggerEnter2D(Collider2D other) {
            if (other.gameObject.CompareTag(Tags.Weapon))
            {
                Die();
            }
        }*/
    }
}

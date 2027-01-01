using UnityEngine;
using System;
using System.Collections;
using VContainer;
using Nytherion.Core.Managers;
using Nytherion.Core.Enums;

namespace Nytherion.GamePlay.Characters.Player
{
    public class PlayerHealth : MonoBehaviour
    {
        private const string HitFlashShaderName = "Custom/SpriteFlash";
        private const string DamageEffectControllerPath = "Sprites/Effect (31)1";
        private const float DamageEffectLifetime = 0.25f;
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static Material sharedHitFlashMaterial;
        private static RuntimeAnimatorController sharedDamageEffectController;

        public static event Action<float, float> OnHealthChanged;
        public static event Action<float> OnPlayerDamaged;
        public event Action<float> DamageTaken;
        public event Action<float, bool, bool> DamageTakenDetailed;
        public static event Action OnPlayerDied;

        public float MaxHealth { get; private set; }
        public float CurrentHealth { get; private set; }

        public float CurrentShield { get; private set; }
        public float MaxShield { get; private set; }
        public Sprite ShieldBarSprite { get; private set; }
        public float CustomShieldCurrent { get; private set; }
        public float CustomShieldMax { get; private set; }
        public Sprite CustomShieldBarSprite { get; private set; }
        /// <summary>전용 피해 흡수기가 피해를 흡수한 누적 횟수입니다. MeleeAttackCollider 등의 적중 판별에 사용됩니다.</summary>
        public int DamageAbsorbCount { get; private set; }
        public event Action<float, float> ShieldChanged;
        /// <summary>전용 보호막의 HUD 표시 상태가 바뀔 때 발생합니다. 기존 ShieldChanged와 분리됩니다.</summary>
        public event Action<float, float> CustomShieldDisplayChanged;
        public event Action<Vector2> ShieldHit;
        /// <summary>전용 피해 흡수기(드론 실드 등)가 피해를 흡수했을 때 발생합니다. 기존 CurrentShield의 ShieldHit과 분리됩니다.</summary>
        public event Action<Vector2> CustomShieldHit;
        public event Action<float> Overhealed;
        private UnityEngine.Object shieldSource;

        private readonly System.Collections.Generic.List<float> healMultipliers =
            new System.Collections.Generic.List<float>();

        public void AddHealMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 0f) return;
            healMultipliers.Add(multiplier);
        }

        public void RemoveHealMultiplier(float multiplier)
        {
            healMultipliers.Remove(multiplier);
        }

        public void AddShield(float amount, float cap, UnityEngine.Object source, Sprite barSprite = null)
        {
            if (CurrentHealth <= 0f || amount <= 0f || cap <= 0f || source == null) return;
            float nextShield = Mathf.Min(cap, CurrentShield + amount);
            if (nextShield <= CurrentShield) return;
            shieldSource = source;
            if (barSprite != null) ShieldBarSprite = barSprite;
            CurrentShield = nextShield;
            MaxShield = Mathf.Max(MaxShield, cap);
            ShieldChanged?.Invoke(CurrentShield, MaxShield);
        }

        public bool IsInvulnerable => isManualInvulnerable || Time.time < timedInvulnerableUntil;
        private bool isManualInvulnerable;
        private float timedInvulnerableUntil = -Mathf.Infinity;

        private readonly System.Collections.Generic.List<float> incomingDamageMultipliers =
            new System.Collections.Generic.List<float>();
        private readonly System.Collections.Generic.List<Func<float, Vector2, bool>> damageBlockers =
            new System.Collections.Generic.List<Func<float, Vector2, bool>>();
        private readonly System.Collections.Generic.List<Func<float, Vector2, float>> damageAbsorbers =
            new System.Collections.Generic.List<Func<float, Vector2, float>>();
        private readonly struct DeathPreventerEntry
        {
            public readonly Func<bool> Callback;
            public readonly int Priority;
            public readonly int Order;

            public DeathPreventerEntry(Func<bool> callback, int priority, int order)
            {
                Callback = callback;
                Priority = priority;
                Order = order;
            }
        }

        private readonly System.Collections.Generic.List<DeathPreventerEntry> deathPreventers =
            new System.Collections.Generic.List<DeathPreventerEntry>();
        private int nextDeathPreventerOrder;

        public void GrantTemporaryInvulnerability(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return;
            timedInvulnerableUntil = Mathf.Max(timedInvulnerableUntil, Time.time + seconds);
        }

        public void AddIncomingDamageMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 0f) return;
            incomingDamageMultipliers.Add(multiplier);
        }

        public void RemoveIncomingDamageMultiplier(float multiplier)
        {
            incomingDamageMultipliers.Remove(multiplier);
        }

        public void RegisterDamageBlocker(Func<float, Vector2, bool> blocker)
        {
            if (blocker != null && !damageBlockers.Contains(blocker))
                damageBlockers.Add(blocker);
        }

        public void UnregisterDamageBlocker(Func<float, Vector2, bool> blocker)
        {
            if (blocker != null) damageBlockers.Remove(blocker);
        }

        /// <summary>피해 감소 계산 뒤, 기존 CurrentShield 흡수 전에 남은 피해를 반환하는 전용 실드 흡수기를 등록합니다.</summary>
        public void RegisterDamageAbsorber(Func<float, Vector2, float> absorber)
        {
            if (absorber != null && !damageAbsorbers.Contains(absorber))
                damageAbsorbers.Add(absorber);
        }

        /// <summary>등록된 전용 실드 흡수기를 해제합니다.</summary>
        public void UnregisterDamageAbsorber(Func<float, Vector2, float> absorber)
        {
            if (absorber != null) damageAbsorbers.Remove(absorber);
        }

        public void RegisterDeathPreventer(Func<bool> preventer)
        {
            RegisterDeathPreventer(preventer, 0);
        }

        /// <summary>우선순위(높을수록 먼저 판정)를 지정해 사망 방지기를 등록합니다.</summary>
        public void RegisterDeathPreventer(Func<bool> preventer, int priority)
        {
            if (preventer == null) return;
            for (int i = 0; i < deathPreventers.Count; i++)
            {
                if (deathPreventers[i].Callback == preventer)
                {
                    if (deathPreventers[i].Priority == priority) return;
                    deathPreventers.RemoveAt(i);
                    break;
                }
            }

            DeathPreventerEntry entry = new DeathPreventerEntry(preventer, priority, nextDeathPreventerOrder++);
            int insertIndex = deathPreventers.Count;
            for (int i = 0; i < deathPreventers.Count; i++)
            {
                if (priority > deathPreventers[i].Priority)
                {
                    insertIndex = i;
                    break;
                }
            }
            deathPreventers.Insert(insertIndex, entry);
        }

        public void UnregisterDeathPreventer(Func<bool> preventer)
        {
            if (preventer == null) return;
            for (int i = deathPreventers.Count - 1; i >= 0; i--)
            {
                if (deathPreventers[i].Callback == preventer)
                {
                    deathPreventers.RemoveAt(i);
                }
            }
        }

        /// <summary>사망 방지 발동 시 현재 체력을 지정 값으로 복구합니다(0 이하에서도 동작).</summary>
        public void ReviveWithHealth(float targetHealth)
        {
            if (float.IsNaN(targetHealth) || float.IsInfinity(targetHealth) || MaxHealth <= 0f) return;
            CurrentHealth = Mathf.Clamp(Mathf.Max(1f, targetHealth), 1f, MaxHealth);
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        [Header("Hit Flash")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color hitColor = Color.red;
        [SerializeField, Min(0f)] private float hitFlashDuration = 0.1f;
        [SerializeField, Range(0f, 1f)] private float hitFlashStrength = 0.9f;
        [SerializeField, Min(0f)] private float hitFlashHoldDuration = 0.03f;

        [Header("Damage Effect")]
        [SerializeField] private Vector3 damageEffectScale = Vector3.one;
        [SerializeField] private int damageEffectSortingOffset = 10;

        private IProgressionManager progressionManager;
        private Coroutine hitFlashCoroutine;
        private MaterialPropertyBlock hitFlashProperties;
        private Color flashColorBeforeHit;
        private float flashAmountBeforeHit;
        private Material materialBeforeHitFlash;
        private Color colorBeforeHitFlash = Color.white;
        private bool isHitFlashMaterialApplied;
        private bool isFallbackColorApplied;

        private void Awake()
        {
            hitFlashProperties = new MaterialPropertyBlock();

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
        }

        [Inject]
        public void Construct(IProgressionManager progressionManager)
        {
            this.progressionManager = progressionManager;
        }

        public void InitializeHealth(float health)
        {
            StopHitFlash();
            ClearShield();
            ClearCustomShieldDisplay();
            MaxHealth = health;
            CurrentHealth = MaxHealth;
            isManualInvulnerable = false;
            timedInvulnerableUntil = -Mathf.Infinity;
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        public void SetInvulnerable(bool value)
        {
            isManualInvulnerable = value;
        }

        public void ApplyShield(float amount, UnityEngine.Object source, Sprite barSprite = null)
        {
            if (CurrentHealth <= 0f || amount <= 0f || source == null) return;
            shieldSource = source;
            ShieldBarSprite = barSprite;
            CurrentShield = MaxShield = amount;
            ShieldChanged?.Invoke(CurrentShield, MaxShield);
        }

        public void ClearShield(UnityEngine.Object source = null)
        {
            if (source != null && shieldSource != source) return;
            if (CurrentShield <= 0f && MaxShield <= 0f) return;
            CurrentShield = MaxShield = 0f;
            ShieldBarSprite = null;
            shieldSource = null;
            ShieldChanged?.Invoke(0f, 0f);
        }

        /// <summary>전용 보호막의 HUD 표시 상태를 갱신합니다. 값이 바뀔 때만 이벤트를 발생시킵니다.</summary>
        public void SetCustomShieldDisplay(float current, float max, Sprite barSprite = null)
        {
            float clampedCurrent = Mathf.Max(0f, current);
            float clampedMax = clampedCurrent > 0f ? Mathf.Max(clampedCurrent, max) : 0f;
            Sprite nextSprite = clampedCurrent > 0f ? barSprite : null;

            if (Mathf.Approximately(CustomShieldCurrent, clampedCurrent) &&
                Mathf.Approximately(CustomShieldMax, clampedMax) &&
                CustomShieldBarSprite == nextSprite)
            {
                return;
            }

            CustomShieldCurrent = clampedCurrent;
            CustomShieldMax = clampedMax;
            CustomShieldBarSprite = nextSprite;
            CustomShieldDisplayChanged?.Invoke(CustomShieldCurrent, CustomShieldMax);
        }

        public void ClearCustomShieldDisplay()
        {
            SetCustomShieldDisplay(0f, 0f, null);
        }

        public void TakeDamage(float amount)
        {
            TakeDamage(amount, transform.position);
        }

        public void TakeDamage(float amount, Vector2 hitPoint)
        {
            TakeDamage(amount, hitPoint, false, false);
        }

        public void TakeDamageOverTime(float amount, bool isCritical = false)
        {
            TakeDamage(amount, transform.position, isCritical, true);
        }

        public void TakeDamage(float amount, Vector2 hitPoint, bool isCritical, bool isDamageOverTime = false)
        {
            if (IsInvulnerable || amount <= 0f || CurrentHealth <= 0f) return;

            for (int i = 0; i < damageBlockers.Count; i++)
            {
                if (damageBlockers[i] != null && damageBlockers[i](amount, hitPoint))
                {
                    GetComponent<PlayerController>()?.NotifyCombatActivity();
                    return;
                }
            }

            PlayerManager owner = GetComponent<PlayerManager>();
            float defense = owner != null && owner.currentPlayerData != null ? owner.currentPlayerData.defense : 0f;
            // 방어력 100은 피해를 절반으로 줄이며, 음수 방어력은 같은 곡선으로 피해를 늘립니다.
            amount *= defense >= 0f ? 100f / (100f + defense) : 2f - 100f / (100f - defense);

            for (int i = 0; i < incomingDamageMultipliers.Count; i++)
            {
                amount *= incomingDamageMultipliers[i];
            }
            if (amount <= 0f) return;

            if (damageAbsorbers.Count > 0)
            {
                float absorbedByCustomShield = 0f;
                for (int i = 0; i < damageAbsorbers.Count; i++)
                {
                    Func<float, Vector2, float> absorber = damageAbsorbers[i];
                    if (absorber == null) continue;
                    float before = amount;
                    amount = Mathf.Clamp(absorber(amount, hitPoint), 0f, before);
                    absorbedByCustomShield += (before - amount);
                    if (amount <= 0f) break;
                }

                if (absorbedByCustomShield > 0f)
                {
                    DamageAbsorbCount++;
                    CustomShieldHit?.Invoke(hitPoint);
                    GetComponent<PlayerController>()?.NotifyCombatActivity();
                    if (amount <= 0f) return;
                }
            }

            float absorbed = Mathf.Min(CurrentShield, amount);
            if (absorbed > 0f)
            {
                CurrentShield -= absorbed;
                amount -= absorbed;
                if (CurrentShield <= 0f) { MaxShield = 0f; ShieldBarSprite = null; shieldSource = null; }
                ShieldHit?.Invoke(hitPoint);
                ShieldChanged?.Invoke(CurrentShield, MaxShield);
                GetComponent<PlayerController>()?.NotifyCombatActivity();
                if (amount <= 0f) return;
            }

            float previousHealth = CurrentHealth;
            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            float appliedDamage = previousHealth - CurrentHealth;
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);

            if (appliedDamage > 0f)
            {
                GetComponent<PlayerController>()?.NotifyCombatActivity();
                PlayHitFlash();
                PlayDamageEffect(hitPoint);
                OnPlayerDamaged?.Invoke(appliedDamage);
                DamageTaken?.Invoke(appliedDamage);
                DamageTakenDetailed?.Invoke(appliedDamage, isCritical, isDamageOverTime);
            }

            // 받은 데미지 진척도 업데이트
            progressionManager?.ProcessAction(ProgressionType.TakeDamage, (int)appliedDamage);

            if (CurrentHealth <= 0)
            {
                for (int i = 0; i < deathPreventers.Count; i++)
                {
                    Func<bool> callback = deathPreventers[i].Callback;
                    if (callback != null && callback())
                    {
                        return;
                    }
                }
                Die();
            }
        }

        public void Heal(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f || CurrentHealth <= 0f) return;

            for (int i = 0; i < healMultipliers.Count; i++)
            {
                amount *= healMultipliers[i];
            }
            if (amount <= 0f) return;

            float missing = Mathf.Max(0f, MaxHealth - CurrentHealth);
            float applied = Mathf.Min(amount, missing);
            float overflow = amount - applied;

            if (applied > 0f)
            {
                CurrentHealth += applied;
                OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
            }

            if (overflow > 0f)
            {
                Overhealed?.Invoke(overflow);
            }
        }
        public void UpdateMaxHealth(float newMaxHealth)
        {
            if (Mathf.Approximately(MaxHealth, newMaxHealth)) return; // 무한 루프 방지

            MaxHealth = newMaxHealth;
            CurrentHealth = Mathf.Min(CurrentHealth, MaxHealth);
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        private void Die()
        {
            Debug.Log("플레이어 사망");
            OnPlayerDied?.Invoke();
        }

        private void PlayHitFlash()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            StopHitFlash();
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private void PlayDamageEffect(Vector2 hitPoint)
        {
            if (!Application.isPlaying) return;
            if (sharedDamageEffectController == null)
            {
                sharedDamageEffectController =
                    Resources.Load<RuntimeAnimatorController>(DamageEffectControllerPath);
            }

            if (sharedDamageEffectController == null)
            {
                Debug.LogWarning(
                    $"[PlayerHealth] 피격 이펙트 컨트롤러를 찾을 수 없습니다: {DamageEffectControllerPath}",
                    this);
                return;
            }

            GameObject effectObject = new GameObject("Player Damage Effect");
            effectObject.layer = gameObject.layer;

            float effectZ = spriteRenderer != null
                ? spriteRenderer.transform.position.z
                : transform.position.z;
            effectObject.transform.position = new Vector3(hitPoint.x, hitPoint.y, effectZ);
            effectObject.transform.localScale = damageEffectScale;

            SpriteRenderer effectRenderer = effectObject.AddComponent<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                effectRenderer.sortingLayerID = spriteRenderer.sortingLayerID;
                effectRenderer.sortingOrder =
                    spriteRenderer.sortingOrder + damageEffectSortingOffset;
            }

            Animator effectAnimator = effectObject.AddComponent<Animator>();
            effectAnimator.runtimeAnimatorController = sharedDamageEffectController;

            Destroy(effectObject, DamageEffectLifetime);
        }

        private IEnumerator HitFlashRoutine()
        {
            float totalDuration = Mathf.Max(0f, hitFlashDuration);
            float holdDuration = Mathf.Min(totalDuration, Mathf.Max(0f, hitFlashHoldDuration));
            colorBeforeHitFlash = spriteRenderer.color;
            bool useFlashMaterial = TryApplyHitFlashMaterial();
            isFallbackColorApplied = !useFlashMaterial;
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
                    Color tint = Color.Lerp(colorBeforeHitFlash, hitColor, amount);
                    tint.a = colorBeforeHitFlash.a;
                    spriteRenderer.color = tint;
                }
                yield return null;
                elapsed += Time.deltaTime;
            }

            RestoreHitFlashVisual();
            hitFlashCoroutine = null;
        }

        private bool TryApplyHitFlashMaterial()
        {
            Shader flashShader = Shader.Find(HitFlashShaderName);
            if (flashShader == null)
            {
                return false;
            }

            if (sharedHitFlashMaterial == null ||
                sharedHitFlashMaterial.shader != flashShader)
            {
                sharedHitFlashMaterial = new Material(flashShader)
                {
                    name = "Shared Player Hit Flash",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            materialBeforeHitFlash = spriteRenderer.sharedMaterial;
            spriteRenderer.GetPropertyBlock(hitFlashProperties);
            flashColorBeforeHit = hitFlashProperties.GetColor(FlashColorId);
            flashAmountBeforeHit = hitFlashProperties.GetFloat(FlashAmountId);
            spriteRenderer.sharedMaterial = sharedHitFlashMaterial;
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

        private void StopHitFlash()
        {
            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
                hitFlashCoroutine = null;
            }

            RestoreHitFlashVisual();
        }

        private void RestoreHitFlashVisual()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (isHitFlashMaterialApplied)
            {
                spriteRenderer.sharedMaterial = materialBeforeHitFlash;
                spriteRenderer.GetPropertyBlock(hitFlashProperties);
                hitFlashProperties.SetColor(FlashColorId, flashColorBeforeHit);
                hitFlashProperties.SetFloat(FlashAmountId, flashAmountBeforeHit);
                spriteRenderer.SetPropertyBlock(hitFlashProperties);
                materialBeforeHitFlash = null;
                isHitFlashMaterialApplied = false;
            }

            if (isFallbackColorApplied)
            {
                spriteRenderer.color = colorBeforeHitFlash;
                isFallbackColorApplied = false;
            }
        }

        private void OnDisable()
        {
            StopHitFlash();
            ClearShield();
            ClearCustomShieldDisplay();
        }
    }
}

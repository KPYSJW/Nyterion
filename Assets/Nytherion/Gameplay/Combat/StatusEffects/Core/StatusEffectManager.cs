using UnityEngine;
using System.Collections.Generic;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.Data.ScriptableObjects;
using Nytherion.Core.Managers;
using VContainer;
using Nytherion.Gameplay.Relics.Modules;

namespace Nytherion.GamePlay.Combat
{
    public class StatusEffectManager : MonoBehaviour
    {
        private readonly List<StatusEffect> activeEffects = new List<StatusEffect>();
        private EnemyBase owner;
        private readonly Dictionary<string, GameObject> vfxDictionary = new Dictionary<string, GameObject>();
        private EnemyStatusDisplayUI statusDisplay;
        private StatusEffectDatabase database;
        private PlayerManager playerManager;
        private BurnTickVFX burnTickVFX;
        private ShockPulseVFX shockPulseVFX;
        private ShockStatusVFX shockStatusVFX;
        private ChillSnowVFX chillSnowVFX;
        private PoisonCloudVFX poisonCloudVFX;
        private CurseAuraVFX curseAuraVFX;
        private BurnTickVFX curseParticleVFX;
        private HolySparkleVFX holySparkleVFX;
        private DarknessStatusVFX darknessStatusVFX;
        private BurnTickVFX darknessParticleVFX;

        public PlayerManager PlayerManager => playerManager;
        public StatusEffectDatabase Database => database;

        [Inject]
        public void Construct(StatusEffectDatabase database)
        {
            this.database = database;
        }

        private void Awake()
        {
            owner = GetComponent<EnemyBase>();
            CacheVFX();

            // VContainer 자동 주입이 수행되지 않은 경우(예: 풀링에 의한 동적 생성), 수동으로 전역 컨테이너에서 해소
            if (database == null && RootLifetimeScope.Instance != null)
            {
                IObjectResolver container = RootLifetimeScope.Instance.Container;
                if (container != null)
                {
                    database = container.Resolve<StatusEffectDatabase>();
                }
            }
        }

        private void Start()
        {
            SpriteRenderer sr = owner != null && owner.BodyRenderer != null
                ? owner.BodyRenderer : GetComponentInChildren<SpriteRenderer>();
            statusDisplay = GetComponent<EnemyStatusDisplayUI>();
            if (statusDisplay == null)
            {
                statusDisplay = gameObject.AddComponent<EnemyStatusDisplayUI>();
            }
            statusDisplay.Initialize(sr);
            // 첫 효과 적용으로 활성화된 경우 초기화 전에 쌓인 효과도 표시한다.
            statusDisplay.UpdateDisplay(activeEffects);
            enabled = activeEffects.Count > 0;
        }

        public void ConfigureCombatContext(PlayerManager currentPlayerManager)
        {
            playerManager = currentPlayerManager;
            RefreshCorrosiveFlameBonus();
        }

        private void CacheVFX()
        {
            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                Transform child = children[i];
                if (child == transform) continue;

                string name = child.name;

                if (name == "Freezing")
                {
                    CacheAndResetVFX("Ice", child.gameObject);
                }
                else if (name == "Poisoning")
                {
                    CacheAndResetVFX("Poison", child.gameObject);
                }
                else if (name == "Burning")
                {
                    CacheAndResetVFX("Fire", child.gameObject);
                }
                else if (name == "Fire" || name == "Curse" || name == "Holy" || name == "Demonic")
                {
                    CacheAndResetVFX(name, child.gameObject);
                }
                else if (name.EndsWith("EffectVFX"))
                {
                    string key = name.Replace("EffectVFX", "");
                    CacheAndResetVFX(key, child.gameObject);
                }
            }
        }

        private void CacheAndResetVFX(string key, GameObject go)
        {
            vfxDictionary[key] = go;
            go.SetActive(false);
        }

        public void PlayVFX(string effectId)
        {
            if (effectId == "Demonic")
            {
                PlayDarknessStatusVFX();
                return;
            }
            if (effectId == "Holy")
            {
                PlayHolySparkleVFX();
                return;
            }
            if (effectId == "Curse")
            {
                PlayCurseAuraVFX();
                return;
            }
            if (effectId == "Poison")
            {
                PlayPoisonCloudVFX();
                return;
            }
            if (effectId == "Ice")
            {
                PlayChillSnowVFX();
                return;
            }
            if (effectId == "Lightning")
            {
                PlayShockPulseVFX();
                return;
            }
            if (effectId == "Fire")
            {
                PlayBurnTickVFX();
                return;
            }
            // 속성 이펙트 재생 비활성화
            /*
            GameObject go;
            if (vfxDictionary.TryGetValue(effectId, out go))
            {
                go.SetActive(true);
                if (effectId == "Lightning")
                {
                    float randomZRotation = UnityEngine.Random.Range(0f, 360f);
                    go.transform.localRotation = Quaternion.Euler(0f, 0f, randomZRotation);
                }
                Animator animatorComponent = go.GetComponent<Animator>();
                if (animatorComponent == null)
                {
                    animatorComponent = go.GetComponentInChildren<Animator>();
                }
                if (animatorComponent != null)
                {
                    animatorComponent.Rebind();
                    animatorComponent.Update(0f);
                }
            }
            */
        }

        public void StopVFX(string effectId)
        {
            if (effectId == "Demonic" && darknessParticleVFX != null) darknessParticleVFX.Stop();
            if (effectId == "Demonic" && darknessStatusVFX != null) darknessStatusVFX.Stop();
            if (effectId == "Holy" && holySparkleVFX != null) holySparkleVFX.Stop();
            if (effectId == "Curse" && curseParticleVFX != null) curseParticleVFX.Stop();
            if (effectId == "Curse" && curseAuraVFX != null) curseAuraVFX.Stop();
            if (effectId == "Poison" && poisonCloudVFX != null) poisonCloudVFX.Stop();
            if (effectId == "Ice" && chillSnowVFX != null) chillSnowVFX.Stop();
            if (effectId == "Lightning" && shockPulseVFX != null) shockPulseVFX.Stop();
            if (effectId == "Lightning" && shockStatusVFX != null) shockStatusVFX.Stop();
            if (effectId == "Fire" && burnTickVFX != null) burnTickVFX.Stop();
            // 속성 이펙트 정지 비활성화
            /*
            GameObject go;
            if (vfxDictionary.TryGetValue(effectId, out go))
            {
                go.SetActive(false);
            }
            */
        }

        private void PlayDarknessStatusVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy || database == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (database.darknessParticlePrefab != null)
            {
                if (darknessParticleVFX == null) darknessParticleVFX = Instantiate(database.darknessParticlePrefab, transform);
                darknessParticleVFX.Play(body);
                return;
            }
            if (database.darknessEffectPrefab == null) return;
            if (darknessStatusVFX == null)
            {
                GameObject effect = Instantiate(database.darknessEffectPrefab, transform);
                darknessStatusVFX = effect.GetComponent<DarknessStatusVFX>();
                if (darknessStatusVFX == null)
                {
                    Debug.LogError("어둠 이펙트 프리팹에 DarknessStatusVFX가 없습니다.", effect);
                    Destroy(effect);
                    return;
                }
            }
            darknessStatusVFX.Play(body);
        }

        private void PlayHolySparkleVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy ||
                database == null || database.holySparklePrefab == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (holySparkleVFX == null) holySparkleVFX = Instantiate(database.holySparklePrefab, transform);
            holySparkleVFX.Play(body);
        }

        private void PlayCurseAuraVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy || database == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (database.curseParticlePrefab != null)
            {
                if (curseParticleVFX == null) curseParticleVFX = Instantiate(database.curseParticlePrefab, transform);
                curseParticleVFX.Play(body);
                return;
            }
            if (database.curseAuraPrefab == null) return;
            if (curseAuraVFX == null) curseAuraVFX = Instantiate(database.curseAuraPrefab, transform);
            curseAuraVFX.Play(body);
        }

        private void PlayPoisonCloudVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy ||
                database == null || database.poisonCloudPrefab == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (poisonCloudVFX == null) poisonCloudVFX = Instantiate(database.poisonCloudPrefab, transform);
            poisonCloudVFX.Play(body);
        }

        private void PlayBurnTickVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy ||
                database == null || database.burnTickPrefab == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            // 적마다 하나만 생성하고 재사용합니다. 적이 풀에 반환될 때 함께 정지합니다.
            if (burnTickVFX == null) burnTickVFX = Instantiate(database.burnTickPrefab, transform);
            burnTickVFX.Play(body);
        }

        private void PlayChillSnowVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy ||
                database == null || database.chillSnowPrefab == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (chillSnowVFX == null) chillSnowVFX = Instantiate(database.chillSnowPrefab, transform);
            chillSnowVFX.Play(body);
        }

        private void PlayShockPulseVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy ||
                database == null || database.shockPulsePrefab == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (shockPulseVFX == null) shockPulseVFX = Instantiate(database.shockPulsePrefab, transform);
            shockPulseVFX.Play(body);
        }

        public void PlayShockStatusVFX()
        {
            if (owner == null || owner.isDead || !gameObject.activeInHierarchy ||
                database == null || database.shockStatusPrefab == null) return;
            SpriteRenderer body = owner.BodyRenderer;
            if (body == null || body.sprite == null) return;
            if (shockStatusVFX == null) shockStatusVFX = Instantiate(database.shockStatusPrefab, transform);
            shockStatusVFX.Play(body);
        }

        public void ApplyEffect(StatusEffect newEffect)
        {
            if (newEffect == null || owner == null || owner.isDead || !gameObject.activeInHierarchy) return;

            if (database == null)
            {
                Debug.LogError("StatusEffectDatabase가 주입되지 않았습니다! RootLifetimeScope를 확인하세요.");
            }
            if (!enabled) enabled = true;

            CombatModifierSnapshot currentSnapshot = playerManager != null && playerManager.playerRelicManager != null
                ? playerManager.playerRelicManager.CombatModifiers
                : CombatModifierSnapshot.Empty;
            newEffect.ApplyRelicModifiers(currentSnapshot);

            if (newEffect is FireEffect fireEffect && playerManager != null &&
                playerManager.TryGetComponent(out FireSetBonusRuntime fireSetBonusRuntime))
            {
                fireSetBonusRuntime.ApplyTo(fireEffect);
            }

            if (newEffect is PoisonEffect poisonEffect && playerManager != null &&
                playerManager.TryGetComponent(out PoisonSetBonusRuntime poisonSetBonusRuntime))
            {
                poisonSetBonusRuntime.ApplyTo(poisonEffect);
            }

            if (database != null)
            {
                newEffect.EffectIcon = database.GetIcon(newEffect.EffectId);
            }

            StatusEffect existing = null;
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i].EffectId == newEffect.EffectId)
                {
                    existing = activeEffects[i];
                    break;
                }
            }
            if (existing != null)
            {
                existing.ResetDuration();
                existing.OnStack(newEffect);
                existing.EffectIcon = newEffect.EffectIcon;
                RefreshCorrosiveFlameBonus();
                if (statusDisplay != null)
                {
                    statusDisplay.UpdateDisplay(activeEffects);
                }
                return;
            }

            activeEffects.Add(newEffect);
            newEffect.Initialize(owner, this, newEffect.Duration);
            newEffect.OnApply();
            RefreshCorrosiveFlameBonus();

            if (statusDisplay != null)
            {
                statusDisplay.UpdateDisplay(activeEffects);
            }
        }

        public bool TryGetEffect<T>(out T result) where T : StatusEffect
        {
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is T matchingEffect)
                {
                    result = matchingEffect;
                    return true;
                }
            }

            result = null;
            return false;
        }

        public bool RemoveEffect<T>() where T : StatusEffect
        {
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                if (!(activeEffects[i] is T effect)) continue;
                effect.OnRemove();
                activeEffects.RemoveAt(i);
                RefreshCorrosiveFlameBonus();
                if (statusDisplay != null) statusDisplay.UpdateDisplay(activeEffects);
                if (activeEffects.Count == 0) enabled = false;
                return true;
            }
            return false;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            RefreshCorrosiveFlameBonus(deltaTime);
            bool anyRemoved = false;
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                StatusEffect effect = activeEffects[i];
                effect.UpdateTimer(deltaTime);
                effect.OnUpdate(deltaTime);

                // 지속 피해로 사망하면 사망 처리 중 목록이 비워지므로 즉시 갱신을 끝냅니다.
                if (owner == null || owner.isDead || !gameObject.activeInHierarchy || !enabled) return;

                if (effect.Timer <= 0f)
                {
                    effect.OnRemove();
                    activeEffects.RemoveAt(i);
                    anyRemoved = true;
                }
            }

            if (anyRemoved)
            {
                RefreshCorrosiveFlameBonus();
                if (statusDisplay != null)
                {
                    statusDisplay.UpdateDisplay(activeEffects);
                }
                if (activeEffects.Count == 0)
                {
                    enabled = false;
                }
            }
        }

        private void RefreshCorrosiveFlameBonus(float elapsedTime = 0f)
        {
            TryGetEffect(out FireEffect fire);
            TryGetEffect(out PoisonEffect poison);
            float damageMultiplier = 1f;
            float intervalMultiplier = 1f;
            if (fire != null && fire.Timer > elapsedTime && poison != null && poison.Timer > elapsedTime &&
                playerManager != null && playerManager.TryGetComponent(out CorrosiveFlameRuntime runtime))
            {
                damageMultiplier = runtime.TickDamageMultiplier;
                intervalMultiplier = runtime.TickIntervalMultiplier;
            }
            fire?.SetCorrosiveFlameBonus(damageMultiplier, intervalMultiplier);
            poison?.SetCorrosiveFlameBonus(damageMultiplier, intervalMultiplier);
        }

        public float GetReceivedDamageMultiplier()
        {
            float multiplier = 1.0f;
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is CurseEffect curse)
                {
                    multiplier *= curse.DamageMultiplier;
                }
                else if (activeEffects[i] is ArmorBreakEffect armorBreak)
                {
                    multiplier *= armorBreak.DamageMultiplier;
                }
                else if (activeEffects[i] is DemonicEffect demonic)
                {
                    // 적에게는 방어력 수치가 없으므로 방어 감소를 받는 피해 증가로 적용합니다.
                    multiplier *= 1f + demonic.DefenseReduction;
                }
            }
            return multiplier;
        }

        public float GetSpeedMultiplier()
        {
            float multiplier = 1.0f;
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is IceEffect chill)
                {
                    multiplier *= (1f - chill.SpeedReduction);
                }
            }
            return multiplier;
        }

        public float GetOutgoingDamageMultiplier()
        {
            float multiplier = 1.0f;
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is HolyEffect holy)
                {
                    multiplier *= holy.OutgoingDamageMultiplier;
                }
            }
            return multiplier;
        }

        public float GetCritDamageMultiplierModifier()
        {
            float modifier = 0f;
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is DemonicEffect demonic)
                {
                    modifier += demonic.ExtraCritDamageMultiplier;
                }
            }
            return modifier;
        }

        public bool HasEffect(string effectId)
        {
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i].EffectId == effectId) return true;
            }
            return false;
        }

        public void TriggerLightningBonusDamage(float damageAmount)
        {
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is LightningEffect shock)
                {
                    shock.ApplyBonusDamage(damageAmount);
                    break;
                }
            }
        }

        public void TriggerHolyHeal()
        {
            for (int i = 0; i < activeEffects.Count; i++)
            {
                if (activeEffects[i] is HolyEffect holy)
                {
                    holy.TriggerHealChance();
                    break;
                }
            }
        }

        public void ClearAllEffects()
        {
            for (int i = 0; i < activeEffects.Count; i++)
            {
                activeEffects[i].OnRemove();
            }
            activeEffects.Clear();
            if (statusDisplay != null)
            {
                statusDisplay.UpdateDisplay(activeEffects);
            }
            if (enabled && activeEffects.Count == 0)
            {
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (vfxDictionary != null)
            {
                foreach (KeyValuePair<string, GameObject> pair in vfxDictionary)
                {
                    if (pair.Value != null)
                    {
                        pair.Value.SetActive(false);
                    }
                }
            }
        }

        private void OnDisable()
        {
            ClearAllEffects();
        }
    }
}

using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 플레이어 주변에 화염 고리를 유지하며 주기적으로 범위 안의 적에게 피해를 주는 화로 유물 효과입니다.
    /// </summary>
    [Serializable, RelicDisplayName("화로 화염 고리")]
    public sealed class BrazierRelicEffect : RelicEffectBase
    {
        public const float BaseVisualRadius = 1.4f;

        [Header("화로 오라")]
        [Tooltip("플레이어를 따라다니며 바닥 위·캐릭터 뒤에 표시할 화염 고리 프리팹")]
        public GameObject auraVisualPrefab;

        [Min(0f)]
        [Tooltip("1레벨 기준 1회 피해량")]
        public float baseDamage = 5f;

        [Min(0f)]
        [Tooltip("유물 레벨당 추가 피해량 (+20%/레벨)")]
        public float damagePerLevel = 1f;

        [Min(0.05f)]
        [Tooltip("피해 적용 간격(초)")]
        public float damageInterval = 1f;

        [Min(0.1f)]
        [Tooltip("실제 피해 반지름(유닛)")]
        public float damageRadius = BaseVisualRadius;

        [Tooltip("피해 대상 적 레이어 마스크 (비어 있으면 Enemy·FlyingBody 사용)")]
        public LayerMask enemyLayers;

        public float EvaluateDamage(int level)
        {
            return Mathf.Max(0f, baseDamage + Mathf.Max(0f, damagePerLevel) * Mathf.Max(0, level - 1));
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null)
            {
                return;
            }

            BrazierRelicRuntime runtime = BrazierRelicRuntime.GetOrCreate(playerManager);
            if (runtime == null)
            {
                return;
            }

            runtime.ApplyBrazier(
                this,
                playerManager,
                auraVisualPrefab,
                EvaluateDamage(level),
                Mathf.Max(0.05f, damageInterval),
                Mathf.Max(0.1f, damageRadius),
                enemyLayers);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null)
            {
                return;
            }

            BrazierRelicRuntime runtime = playerManager.GetComponent<BrazierRelicRuntime>();
            if (runtime != null)
            {
                runtime.RemoveBrazier(this);
            }
        }
    }

    /// <summary>
    /// 플레이어 단위로 화로 유물의 화염 고리 표시와 주기 피해를 단일 인스턴스로 관리합니다.
    /// 장착 해제·침묵·사망·씬 전환·발키리 비상 탈출 중에는 고리와 피해가 함께 꺼지고 중복 생성되지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BrazierRelicRuntime : MonoBehaviour
    {
        // 바닥 타일(-10)보다 앞, 적 그림자(-5)·적(0+)·플레이어/발키리(2)보다 뒤에 그립니다.
        public const int GroundAuraSortingOrder = -8;
        private const int DefaultOverlapBufferSize = 64;

        private struct BrazierConfig
        {
            public GameObject AuraVisualPrefab;
            public float Damage;
            public float Interval;
            public float Radius;
            public LayerMask EnemyLayers;
        }

        private readonly Dictionary<object, BrazierConfig> activeConfigs = new Dictionary<object, BrazierConfig>();
        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        private PlayerManager playerManager;
        private PlayerHealth playerHealth;
        private ValkyrieEmergencyRuntime emergencyRuntime;
        private SpriteRenderer playerRenderer;

        private Collider2D[] overlapBuffer;
        private GameObject auraVisualInstance;
        private GameObject auraVisualSourcePrefab;
        private SpriteRenderer auraRenderer;

        private bool isRunningActive;
        private float nextDamageTime;
        private int tickCount;
        private int totalHitCount;

        public bool IsAuraActive => auraVisualInstance != null && auraVisualInstance.activeSelf;
        public GameObject AuraVisualInstance => auraVisualInstance;
        public SpriteRenderer AuraRenderer => auraRenderer;
        public int TickCount => tickCount;
        public int TotalHitCount => totalHitCount;
        public float NextDamageTime => nextDamageTime;

        public static BrazierRelicRuntime GetOrCreate(PlayerManager owner)
        {
            if (owner == null)
            {
                return null;
            }

            BrazierRelicRuntime runtime = owner.GetComponent<BrazierRelicRuntime>();
            if (runtime == null)
            {
                runtime = owner.gameObject.AddComponent<BrazierRelicRuntime>();
            }

            runtime.BindOwner(owner);
            return runtime;
        }

        public void BindOwner(PlayerManager owner)
        {
            if (owner == null)
            {
                return;
            }

            playerManager = owner;
            RefreshOwnerReferences();
        }

        public void ApplyBrazier(
            object source,
            PlayerManager owner,
            GameObject auraPrefab,
            float damage,
            float interval,
            float radius,
            LayerMask enemyLayers)
        {
            if (source == null || owner == null)
            {
                return;
            }

            BindOwner(owner);
            bool wasActive = isRunningActive;
            activeConfigs[source] = new BrazierConfig
            {
                AuraVisualPrefab = auraPrefab,
                Damage = Mathf.Max(0f, damage),
                Interval = Mathf.Max(0.05f, interval),
                Radius = Mathf.Max(0.1f, radius),
                EnemyLayers = enemyLayers
            };

            SyncActiveState(Time.time, resetTimerIfStarting: !wasActive);
        }

        public void RemoveBrazier(object source)
        {
            if (source == null)
            {
                return;
            }

            activeConfigs.Remove(source);
            SyncActiveState(Time.time, resetTimerIfStarting: false);
        }

        /// <summary>
        /// 에디터 검증에서 고정 시각으로 상태 갱신과 피해 주기를 평가할 때 사용합니다.
        /// </summary>
        public void StepAtTime(float currentTime)
        {
            RefreshOwnerReferences();
            if (!SyncActiveState(currentTime, resetTimerIfStarting: !isRunningActive))
            {
                return;
            }

            BrazierConfig config = ResolveEffectiveConfig();
            float effectiveRadius = GetEffectiveRadius(config.Radius);
            SyncAuraVisualTransform(effectiveRadius);

            if (currentTime < nextDamageTime)
            {
                return;
            }

            DealAuraDamage(effectiveRadius, config.Damage, config.EnemyLayers);
            nextDamageTime = currentTime + config.Interval;
        }

        private void Awake()
        {
            EnsureOverlapBuffer();
            RefreshOwnerReferences();
        }

        private void Update()
        {
            StepAtTime(Time.time);
        }

        private void LateUpdate()
        {
            if (!isRunningActive || auraVisualInstance == null || !auraVisualInstance.activeSelf || playerManager == null)
            {
                return;
            }

            BrazierConfig config = ResolveEffectiveConfig();
            SyncAuraVisualTransform(GetEffectiveRadius(config.Radius));
        }

        private void OnDisable()
        {
            DeactivateAura();
        }

        private void OnDestroy()
        {
            DeactivateAura();
            DestroyAuraVisual();
        }

        private void RefreshOwnerReferences()
        {
            if (playerManager == null)
            {
                playerManager = GetComponent<PlayerManager>();
            }

            if (playerManager == null)
            {
                return;
            }

            if (playerHealth == null)
            {
                playerHealth = playerManager.playerHealth != null
                    ? playerManager.playerHealth
                    : playerManager.GetComponent<PlayerHealth>();
            }

            if (emergencyRuntime == null)
            {
                emergencyRuntime = playerManager.GetComponent<ValkyrieEmergencyRuntime>();
            }

            if (playerRenderer == null)
            {
                playerRenderer = playerManager.GetComponent<SpriteRenderer>();
                if (playerRenderer == null)
                {
                    playerRenderer = playerManager.GetComponentInChildren<SpriteRenderer>();
                }
            }
        }

        private bool ShouldBeActive()
        {
            if (activeConfigs.Count == 0 || !isActiveAndEnabled)
            {
                return false;
            }

            if (playerManager == null || !playerManager.isActiveAndEnabled || !playerManager.gameObject.activeInHierarchy)
            {
                return false;
            }

            if (playerHealth != null && playerHealth.CurrentHealth <= 0f)
            {
                return false;
            }

            // 발키리 비상 탈출 중(공중 낙하산 사출 구간)에는 고리와 피해를 잠시 끄고 착지 시 함께 켭니다.
            if (emergencyRuntime != null && emergencyRuntime.State == ValkyrieEmergencyState.Ejecting)
            {
                return false;
            }

            return true;
        }

        private bool SyncActiveState(float currentTime, bool resetTimerIfStarting)
        {
            if (!ShouldBeActive())
            {
                DeactivateAura();
                return false;
            }

            BrazierConfig config = ResolveEffectiveConfig();
            EnsureAuraVisual(config.AuraVisualPrefab);

            if (!isRunningActive)
            {
                isRunningActive = true;
                if (resetTimerIfStarting)
                {
                    nextDamageTime = currentTime + config.Interval;
                }
            }

            if (auraVisualInstance != null && !auraVisualInstance.activeSelf)
            {
                auraVisualInstance.SetActive(true);
            }

            SyncAuraVisualTransform(GetEffectiveRadius(config.Radius));
            return true;
        }

        private void DeactivateAura()
        {
            isRunningActive = false;
            if (auraVisualInstance != null && auraVisualInstance.activeSelf)
            {
                auraVisualInstance.SetActive(false);
            }
        }

        private BrazierConfig ResolveEffectiveConfig()
        {
            BrazierConfig resolved = new BrazierConfig
            {
                AuraVisualPrefab = null,
                Damage = 0f,
                Interval = float.PositiveInfinity,
                Radius = 0f,
                EnemyLayers = 0
            };

            foreach (BrazierConfig config in activeConfigs.Values)
            {
                if (resolved.AuraVisualPrefab == null && config.AuraVisualPrefab != null)
                {
                    resolved.AuraVisualPrefab = config.AuraVisualPrefab;
                }

                resolved.Damage += config.Damage;
                resolved.Interval = Mathf.Min(resolved.Interval, config.Interval);
                resolved.Radius = Mathf.Max(resolved.Radius, config.Radius);
                resolved.EnemyLayers |= config.EnemyLayers;
            }

            if (float.IsInfinity(resolved.Interval))
            {
                resolved.Interval = 1f;
            }

            if (resolved.Radius <= 0f)
            {
                resolved.Radius = BrazierRelicEffect.BaseVisualRadius;
            }

            return resolved;
        }

        private float GetEffectiveRadius(float baseRadius)
        {
            float sizeMultiplier = playerManager != null && playerManager.currentPlayerData != null
                ? Mathf.Max(0.01f, playerManager.currentPlayerData.projectileSizeMultiplier)
                : 1f;
            return Mathf.Max(0.1f, baseRadius) * sizeMultiplier;
        }

        private void EnsureAuraVisual(GameObject prefab)
        {
            if (prefab == null)
            {
                return;
            }

            if (auraVisualInstance != null && auraVisualSourcePrefab == prefab)
            {
                return;
            }

            DestroyAuraVisual();
            auraVisualSourcePrefab = prefab;

            Vector3 spawnPos = playerManager != null ? playerManager.transform.position : transform.position;
            auraVisualInstance = Instantiate(prefab, spawnPos, Quaternion.identity);
            auraVisualInstance.name = prefab.name;

            // 플레이어의 SortingGroup(order=2) 밖 같은 씬 루트에 두어 바닥 위·적/플레이어 뒤에 안정적으로 그립니다.
            if (auraVisualInstance.scene != gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(auraVisualInstance, gameObject.scene);
            }

            auraRenderer = auraVisualInstance.GetComponentInChildren<SpriteRenderer>();
            ApplyRendererVisualProperties();
        }

        private void DestroyAuraVisual()
        {
            if (auraVisualInstance == null)
            {
                auraRenderer = null;
                auraVisualSourcePrefab = null;
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(auraVisualInstance);
            }
            else
            {
                DestroyImmediate(auraVisualInstance);
            }

            auraVisualInstance = null;
            auraRenderer = null;
            auraVisualSourcePrefab = null;
        }

        private void SyncAuraVisualTransform(float effectiveRadius)
        {
            if (auraVisualInstance == null || playerManager == null)
            {
                return;
            }

            Vector3 position = playerManager.transform.position;
            auraVisualInstance.transform.position = position;
            auraVisualInstance.transform.rotation = Quaternion.identity;

            float scale = Mathf.Max(0.01f, effectiveRadius) / BrazierRelicEffect.BaseVisualRadius;
            auraVisualInstance.transform.localScale = new Vector3(scale, scale, 1f);

            ApplyRendererVisualProperties();
        }

        private void ApplyRendererVisualProperties()
        {
            if (auraRenderer == null)
            {
                return;
            }

            // 반투명은 스프라이트 원본에 포함되어 있으므로 렌더러는 흰색·알파 1을 유지합니다.
            auraRenderer.color = Color.white;
            auraRenderer.flipX = false;
            auraRenderer.flipY = false;
            auraRenderer.sortingLayerID = playerRenderer != null ? playerRenderer.sortingLayerID : 0;
            auraRenderer.sortingOrder = GroundAuraSortingOrder;
        }

        private void EnsureOverlapBuffer()
        {
            if (overlapBuffer == null || overlapBuffer.Length < DefaultOverlapBufferSize)
            {
                overlapBuffer = new Collider2D[DefaultOverlapBufferSize];
            }
        }

        private void DealAuraDamage(float radius, float damage, LayerMask configuredLayers)
        {
            tickCount++;
            if (damage <= 0f || playerManager == null)
            {
                return;
            }

            EnsureOverlapBuffer();
            damagedTargets.Clear();

            Vector2 center = playerManager.transform.position;
            int mask = configuredLayers.value != 0
                ? configuredLayers.value
                : LayerMask.GetMask("Enemy", "FlyingBody");

            int hitCount;
            PhysicsScene2D physicsScene = gameObject.scene.GetPhysicsScene2D();
            var filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = mask,
                useTriggers = true
            };
            do
            {
                hitCount = physicsScene.OverlapCircle(center, radius, filter, overlapBuffer);
                if (hitCount < overlapBuffer.Length)
                {
                    break;
                }

                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = overlapBuffer[i];
                if (hit == null)
                {
                    continue;
                }

                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null || !IsWithinDamageRange(target, hit, center, radius) ||
                    !damagedTargets.Add(target))
                {
                    continue;
                }

                if (target is MonoBehaviour targetBehaviour && !targetBehaviour.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (target is EnemyBase enemy && enemy.isDead)
                {
                    continue;
                }

                // 다른 주기 공격 유물(먹구름·위습·눈사람)과 동일하게 일반 피해 경로(TakeDamage)를 사용합니다.
                target.TakeDamage(damage);
                totalHitCount++;
            }

            Array.Clear(overlapBuffer, 0, hitCount);
        }

        private static bool IsWithinDamageRange(IDamageable target, Collider2D hit, Vector2 center, float radius)
        {
            if (target is IGroundDamageable groundTarget)
            {
                if (!groundTarget.TryGetGroundHitBounds(out Bounds bounds))
                {
                    return false;
                }

                Vector2 closest = new Vector2(
                    Mathf.Clamp(center.x, bounds.min.x, bounds.max.x),
                    Mathf.Clamp(center.y, bounds.min.y, bounds.max.y));
                return (closest - center).sqrMagnitude <= radius * radius;
            }

            return (hit.ClosestPoint(center) - center).sqrMagnitude <= radius * radius;
        }
    }
}

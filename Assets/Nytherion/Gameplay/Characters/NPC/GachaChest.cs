using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Relics;
using VContainer;
using VContainer.Unity;
using System.Collections;
using System.Collections.Generic;
using Nytherion.Core.Data;
using Nytherion.UI.Controllers;

namespace Nytherion.GamePlay.Characters.NPC
{
    public class GachaChest : MonoBehaviour, IConditionalInteractable
    {
        private bool isBossReward;
        private bool isInitialized;
        private DungeonMapSaveData rewardSave;
        private System.Action saveReward;
        private readonly List<DroppedRelic> rewardDrops = new List<DroppedRelic>();
        public InteractableType Type => InteractableType.None;
        public bool IsBossReward => isBossReward;

        public void ConfigureBossReward(DungeonMapSaveData map, System.Action save)
        {
            isBossReward = true;
            rewardSave = map;
            rewardSave.pendingBossRewardRelics ??= new List<string>();
            saveReward = save;
            EnsureInteractableSetup();
        }

        private void EnsureInteractableSetup()
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            if (interactableLayer >= 0)
            {
                gameObject.layer = interactableLayer;
            }
            var trigger = GetComponent<CircleCollider2D>();
            if (trigger == null) trigger = gameObject.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = 0.6f;
        }

        public bool CanInteract(Transform interactor)
        {
            if (interactor == null || !isActiveAndEnabled || isAnimating || interactor != playerTransform ||
                Time.timeScale <= 0f || UIPanelBase.IsAnyPanelOpen)
            {
                return false;
            }

            if (((Vector2)(interactor.position - transform.position)).sqrMagnitude > interactionDistance * interactionDistance)
            {
                return false;
            }

            if (isBossReward)
            {
                return rewardSave != null && !rewardSave.bossRewardChestOpened;
            }

            return isInitialized && relicGachaUI != null && !relicGachaUI.IsOpen;
        }

        public void Interact()
        {
            if (!CanInteract(playerTransform)) return;
            if (isBossReward)
            {
                TryPerformGacha(1);
                return;
            }

            relicGachaUI.Open();
        }

        // Covers the full landing circle, upward flight arc and the dropped icon's margin in world units.
        public Vector2 RewardAreaHalfSize
        {
            get
            {
                var drop = droppedRelicPrefab != null ? droppedRelicPrefab.GetComponent<DroppedRelic>() : null;
                float radius = relicMaxLandingRadius + (drop != null ? drop.LaunchArcHeight : 0.75f) + 0.5f;
                Vector2 halfSize = Vector2.one * radius;
                var image = GetComponent<SpriteRenderer>();
                if (image != null && image.sprite != null)
                {
                    Vector3 size = Vector3.Scale(image.sprite.bounds.size, image.transform.lossyScale);
                    halfSize = Vector2.Max(halfSize, new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y)) * 0.5f);
                }
                if (openingEffectRenderer != null && openingEffectFrames != null)
                {
                    Vector3 scale = openingEffectRenderer.transform.lossyScale;
                    Vector3 offset = openingEffectRenderer.transform.position - transform.position;
                    foreach (var frame in openingEffectFrames)
                    {
                        if (frame == null) continue;
                        Vector3 size = Vector3.Scale(frame.bounds.size, scale);
                        halfSize = Vector2.Max(halfSize, new Vector2(
                            Mathf.Abs(size.x) * 0.5f + Mathf.Abs(offset.x),
                            Mathf.Abs(size.y) * 0.5f + Mathf.Abs(offset.y)));
                    }
                }
                return halfSize;
            }
        }
        private static readonly HashSet<GachaChest> activeChests = new HashSet<GachaChest>();
        private static int lastInputFrame = -1;
        private static GachaChest inputTarget;

        private void OnEnable() => activeChests.Add(this);
        private void OnDisable()
        {
            activeChests.Remove(this);
            foreach (var drop in rewardDrops)
                if (drop != null) drop.DespawnWithoutCollecting();
            rewardDrops.Clear();
            if (openingEffectRoutine != null)
            {
                StopCoroutine(openingEffectRoutine);
                openingEffectRoutine = null;
            }
            if (openingEffectRenderer != null)
            {
                openingEffectRenderer.enabled = false;
                openingEffectRenderer.sprite = null;
            }
        }

        public static GachaChest FindAvailableChest(Transform player)
        {
            if (player == null || Time.timeScale <= 0f || UIPanelBase.IsAnyPanelOpen) return null;
            GachaChest closest = null;
            float closestDistance = float.MaxValue;
            foreach (GachaChest chest in activeChests)
            {
                if (chest == null || chest.isBossReward || !chest.isActiveAndEnabled || chest.isAnimating || chest.playerTransform != player)
                    continue;
                float distance = ((Vector2)(player.position - chest.transform.position)).sqrMagnitude;
                if (distance > chest.interactionDistance * chest.interactionDistance || distance >= closestDistance)
                    continue;
                closest = chest;
                closestDistance = distance;
            }
            return closest;
        }

        private static GachaChest GetInputTarget(Transform player)
        {
            // 먼저 뽑기를 시작한 상자가 바빠져도 같은 입력으로 다른 상자가 연이어 실행되지 않습니다.
            if (lastInputFrame != Time.frameCount)
            {
                lastInputFrame = Time.frameCount;
                inputTarget = FindAvailableChest(player);
            }
            return inputTarget;
        }

        [Header("Gacha Chest Settings")]
        [SerializeField] private float interactionDistance = 2.0f;
        [SerializeField] private GameObject droppedRelicPrefab; // DroppedRelic 프리팹
        [SerializeField, Min(10), Tooltip("첫 가챠 때 미리 생성할 드롭 유물 수입니다.")]
        private int droppedRelicPoolSize = 30;
        [SerializeField] private Animator animator;
        [SerializeField] private float closeDelay = 1.0f; // 아이템 생성 후 상자가 닫히기까지 대기 시간

        [Header("상자 뒤 열기 이펙트")]
        [SerializeField] private SpriteRenderer openingEffectRenderer;
        [SerializeField] private Sprite[] openingEffectFrames;
        [SerializeField, Min(1f)] private float openingEffectFrameRate = 16f;
        [SerializeField, Min(1), Tooltip("유물이 나오는 이펙트 프레임입니다. 첫 프레임은 1입니다.")]
        private int relicSpawnFrame = 3;
        private Coroutine openingEffectRoutine;

        [Header("드롭 유물 착지 간격")]
        [SerializeField, Min(0.1f), Tooltip("드롭 유물끼리 확보할 최소 중심 간격입니다.")]
        private float relicLandingClearance = 0.65f;
        [SerializeField, Min(0.1f), Tooltip("첫 번째 착지 고리의 반지름입니다.")]
        private float relicFirstLandingRadius = 0.85f;
        [SerializeField, Min(0.1f), Tooltip("유물이 날아갈 수 있는 최대 착지 반경입니다.")]
        private float relicMaxLandingRadius = 1.45f;
        [SerializeField, Min(1), Tooltip("비어 있는 위치를 찾기 위해 검사할 최대 착지 고리 수입니다.")]
        private int relicLandingSearchRingCount = 8;

        private GachaManager gachaManager;
        private AudioManager uiAudioManager;
        private RelicGachaUI relicGachaUI;

        [Inject]
        public void BindUIAudio(AudioManager audioManager) => uiAudioManager = audioManager;
        private RelicManager relicManager;
        private CurrencyDataManager currencyDataManager;
        private ObjectPoolManager objectPoolManager;
        private Transform playerTransform;

        private bool isPlayerInRange = false;
        private bool isAnimating = false; // 애니메이션 진행 중 중복 입력 방지

        private List<ScriptableObject> pendingDrawnItems = new List<ScriptableObject>();

        [Inject]
        public void Construct(
            GachaManager gachaManager,
            RelicManager relicManager,
            CurrencyDataManager currencyDataManager,
            ObjectPoolManager objectPoolManager,
            PlayerController playerController)
        {
            this.gachaManager = gachaManager;
            this.relicManager = relicManager;
            this.currencyDataManager = currencyDataManager;
            this.objectPoolManager = objectPoolManager;
            if (playerController != null)
            {
                this.playerTransform = playerController.transform;
            }
        }

        private void Start()
        {
            // VContainer 의존성 해결 보완 (Inject 누락 대비)
            if (gachaManager == null || relicManager == null || currencyDataManager == null || objectPoolManager == null || playerTransform == null || uiAudioManager == null || relicGachaUI == null)
            {
                LifetimeScope lifetimeScope = LifetimeScope.Find<GameSceneLifetimeScope>();
                if (lifetimeScope != null && lifetimeScope.Container != null)
                {
                    if (uiAudioManager == null) lifetimeScope.Container.TryResolve<AudioManager>(out uiAudioManager);
                    if (gachaManager == null) lifetimeScope.Container.TryResolve<GachaManager>(out gachaManager);
                    if (relicManager == null) lifetimeScope.Container.TryResolve<RelicManager>(out relicManager);
                    if (currencyDataManager == null) lifetimeScope.Container.TryResolve<CurrencyDataManager>(out currencyDataManager);
                    if (objectPoolManager == null) lifetimeScope.Container.TryResolve<ObjectPoolManager>(out objectPoolManager);
                    if (relicGachaUI == null) lifetimeScope.Container.TryResolve<RelicGachaUI>(out relicGachaUI);
                    if (playerTransform == null)
                    {
                        PlayerController playerController;
                        if (lifetimeScope.Container.TryResolve<PlayerController>(out playerController))
                        {
                            playerTransform = playerController.transform;
                        }
                    }
                }
            }

            if (animator == null)
            {
                animator = GetComponent<Animator>();
            }

            if (!isBossReward)
            {
                EnsureInteractableSetup();
            }

            isInitialized = true;

            if (isBossReward && rewardSave.bossRewardChestOpened && gachaManager != null)
            {
                if (animator != null && animator.HasState(0, Animator.StringToHash("Base Layer.Open")))
                {
                    animator.Play("Base Layer.Open", 0, 1f);
                    animator.Update(0f);
                }
                foreach (string id in rewardSave.pendingBossRewardRelics)
                {
                    var relic = gachaManager.FindBossRewardRelic(id);
                    if (relic != null) pendingDrawnItems.Add(relic);
                }
                SpawnPendingRelics();
            }
        }

        private void TryPerformGacha(int count)
        {
            if (isAnimating || (isBossReward && rewardSave.bossRewardChestOpened)) return;

            if (gachaManager == null || (!isBossReward && currencyDataManager == null) || relicManager == null || playerTransform == null)
            {
                Debug.LogError("[GachaChest] 필수 컴포넌트가 누락되어 가챠를 실행할 수 없습니다.");
                return;
            }

            if (DroppedRelic.HasUncollectedRelics())
            {
                StartCoroutine(CollectRemainingRelicsThenPerformGacha(count));
                return;
            }

            PerformGacha(count);
        }

        private IEnumerator CollectRemainingRelicsThenPerformGacha(int count)
        {
            isAnimating = true;

            DroppedRelic.BeginAutoCollectAll(playerTransform);
            while (DroppedRelic.HasUncollectedRelics())
            {
                yield return null;
            }

            isAnimating = false;
            TryPerformGacha(count);
        }

        private bool PerformGacha(int count)
        {

            // 1. 토큰 보유량 검사 (10회 시 10개 검사 필수)
            if (isBossReward && rewardSave.bossRewardChestOpened) return false;
            int currentToken = isBossReward ? 0 : currencyDataManager.GetCurrency(CurrencyType.Token);
            if (!isBossReward && currentToken < count)
            {
                Debug.LogWarning($"[GachaChest] 토큰 부족! 필요 토큰: {count}, 보유 토큰: {currentToken}");
                uiAudioManager?.RequestUISound(UISoundType.Error);
                return false;
            }

            // 2. 가챠 생성 (TryDrawItemsOnly는 실제 인벤토리에 넣지 않고 목록만 뽑아 토큰을 뺌)
            pendingDrawnItems = isBossReward
                ? gachaManager.DrawFreeBossRelics(Random.Range(1, 4))
                : gachaManager.TryDrawItemsOnly(GachaType.Relic, count);
            if (pendingDrawnItems == null || pendingDrawnItems.Count == 0)
            {
                Debug.LogWarning("[GachaChest] 가챠 풀 에러 또는 생성된 아이템 없음.");
                uiAudioManager?.RequestUISound(UISoundType.Error);
                return false;
            }

            isAnimating = true;
            if (isBossReward)
            {
                rewardSave.bossRewardChestOpened = true;
                foreach (var item in pendingDrawnItems)
                    if (item is RelicData relic) rewardSave.pendingBossRewardRelics.Add(relic.relicName);
                saveReward?.Invoke();
            }

            // 3. 상자 열림 애니메이션 재생
            if (animator != null)
            {
                animator.SetTrigger("Open");
            }
            else
            {
                // Animator가 없는 경우 백업 실행
                OnOpenAnimationEnd();
            }

            return true;
        }

        /// <summary>
        /// Open 애니메이션 클립의 마지막 프레임 Animation Event에서 호출할 메서드
        /// </summary>
        public void OnOpenAnimationEnd()
        {
            if (!isAnimating || openingEffectRoutine != null) return;
            openingEffectRoutine = StartCoroutine(OpeningSequenceRoutine());
        }

        private IEnumerator OpeningSequenceRoutine()
        {
            // 이펙트 도중 지정한 프레임에 유물을 생성합니다.
            if (openingEffectRenderer != null && openingEffectFrames != null && openingEffectFrames.Length > 0)
            {
                yield return PlayOpeningEffect();
            }

            // 이펙트가 없거나 프레임이 건너뛰어진 경우에도 유물은 생성합니다.
            SpawnPendingRelics();

            // 이펙트를 끝까지 재생한 뒤 상자 닫기 대기를 시작합니다.
            yield return CloseSequenceRoutine();
            openingEffectRoutine = null;
        }

        private void SpawnPendingRelics()
        {
            if (pendingDrawnItems != null && pendingDrawnItems.Count > 0)
            {
                List<Vector2> reservedLandingPositions = new List<Vector2>();
                float landingAngleOffset = Random.Range(0f, 360f);

                foreach (ScriptableObject item in pendingDrawnItems)
                {
                    if (item is RelicData relicData)
                    {
                        SpawnDroppedRelic(relicData, reservedLandingPositions, landingAngleOffset);
                    }
                }
                pendingDrawnItems.Clear();
            }

        }

        private IEnumerator PlayOpeningEffect()
        {
            SpriteRenderer chestRenderer = GetComponent<SpriteRenderer>();
            openingEffectRenderer.enabled = true;
            float elapsed = 0f;
            float frameRate = Mathf.Max(1f, openingEffectFrameRate);
            int spawnFrameIndex = Mathf.Clamp(relicSpawnFrame - 1, 0, openingEffectFrames.Length - 1);
            bool relicsSpawned = false;
            while (elapsed < openingEffectFrames.Length / frameRate)
            {
                // 상자의 정렬 설정을 따라가되 한 단계 뒤에서 표시합니다.
                if (chestRenderer != null)
                {
                    openingEffectRenderer.sortingLayerID = chestRenderer.sortingLayerID;
                    openingEffectRenderer.sortingOrder = chestRenderer.sortingOrder - 1;
                }
                int frameIndex = Mathf.Min((int)(elapsed * frameRate), openingEffectFrames.Length - 1);
                openingEffectRenderer.sprite = openingEffectFrames[frameIndex];
                if (!relicsSpawned && frameIndex >= spawnFrameIndex)
                {
                    SpawnPendingRelics();
                    relicsSpawned = true;
                }
                yield return null;
                elapsed += Time.deltaTime;
            }
            openingEffectRenderer.enabled = false;
            openingEffectRenderer.sprite = null;
        }

        private IEnumerator CloseSequenceRoutine()
        {
            if (isBossReward)
            {
                isAnimating = false;
                yield break;
            }
            if (closeDelay > 0f)
            {
                yield return new WaitForSeconds(closeDelay);
            }

            if (animator != null)
            {
                animator.SetTrigger("Close");
            }

            // Close 애니메이션 동작 후 입력 상태 해제
            yield return new WaitForSeconds(0.5f);
            isAnimating = false;
        }

        private void SpawnDroppedRelic(
            RelicData relicData,
            List<Vector2> reservedLandingPositions,
            float landingAngleOffset)
        {
            if (droppedRelicPrefab == null)
            {
                Debug.LogError("[GachaChest] droppedRelicPrefab이 할당되지 않았습니다. 백업으로 즉시 보관함에 추가합니다.");
                if (relicManager != null)
                {
                    relicManager.AddNewRelicToStorage(relicData);
                    CompleteBossReward(relicData);
                }
                return;
            }

            // 상자 위치 근처에서 스폰
            Vector3 spawnPos = transform.position + new Vector3(0, 0.2f, 0);
            Vector2 landingPosition = FindAvailableLandingPosition(reservedLandingPositions, landingAngleOffset);
            GameObject obj = objectPoolManager != null
                ? objectPoolManager.SpawnFromPool(droppedRelicPrefab, spawnPos, Quaternion.identity, droppedRelicPoolSize)
                : Instantiate(droppedRelicPrefab, spawnPos, Quaternion.identity);

            if (obj == null)
            {
                Debug.LogError("[GachaChest] 드롭 유물 풀에서 오브젝트를 가져오지 못했습니다. 유물을 보관함에 추가합니다.");
                relicManager?.AddNewRelicToStorage(relicData);
                if (relicManager != null) CompleteBossReward(relicData);
                return;
            }

            DroppedRelic dropped = obj.GetComponent<DroppedRelic>();
            if (dropped != null)
            {
                dropped.SetPool(objectPoolManager, objectPoolManager != null ? droppedRelicPrefab.name : null);
                dropped.SetLaunchTarget(landingPosition);
                dropped.Init(relicData, playerTransform, relicManager, isBossReward ? (System.Action<RelicData>)(relic =>
                {
                    rewardDrops.Remove(dropped);
                    CompleteBossReward(relic);
                }) : null);
                if (isBossReward) rewardDrops.Add(dropped);
                reservedLandingPositions.Add(landingPosition);
            }
            else
            {
                Debug.LogError("[GachaChest] 생성된 프리팹에 DroppedRelic 컴포넌트가 없습니다!");
                if (objectPoolManager != null)
                {
                    objectPoolManager.ReturnToPool(droppedRelicPrefab.name, obj);
                }
                else
                {
                    Destroy(obj);
                }
                if (relicManager != null)
                {
                    relicManager.AddNewRelicToStorage(relicData);
                    CompleteBossReward(relicData);
                }
            }
        }

        public void ClaimPendingBossRewardsBeforeLeaving()
        {
            if (!isBossReward || rewardSave == null || gachaManager == null || relicManager == null) return;
            foreach (string id in new List<string>(rewardSave.pendingBossRewardRelics))
            {
                var relic = gachaManager.FindBossRewardRelic(id);
                if (relic == null) continue;
                relicManager.AddNewRelicToStorage(relic);
                rewardSave.pendingBossRewardRelics.Remove(id);
            }
            pendingDrawnItems.Clear();
            saveReward?.Invoke();
        }

        private void CompleteBossReward(RelicData relic)
        {
            if (!isBossReward || rewardSave == null) return;
            rewardSave.pendingBossRewardRelics.Remove(relic.relicName);
            saveReward?.Invoke();
        }

        private Vector2 FindAvailableLandingPosition(List<Vector2> reservedLandingPositions, float angleOffset)
        {
            Vector2 chestPosition = transform.position;

            for (int ring = 1; ring <= relicLandingSearchRingCount; ring++)
            {
                float radius = Mathf.Min(
                    relicMaxLandingRadius,
                    relicFirstLandingRadius + relicLandingClearance * (ring - 1));
                int slotCount = Mathf.Max(6, Mathf.FloorToInt(2f * Mathf.PI * radius / relicLandingClearance));

                for (int slot = 0; slot < slotCount; slot++)
                {
                    float angle = angleOffset + 360f * slot / slotCount;
                    Vector2 direction = new Vector2(
                        Mathf.Cos(angle * Mathf.Deg2Rad),
                        Mathf.Sin(angle * Mathf.Deg2Rad));
                    Vector2 candidate = chestPosition + direction * radius;

                    if (IsLandingPositionAvailable(candidate, reservedLandingPositions))
                    {
                        return candidate;
                    }
                }
            }

            // 공간이 모두 찬 경우에도 최대 반경은 넘기지 않는다.
            // 이 경우에는 드롭 유물의 밀어내기가 최종 간격을 정리한다.
            float fallbackRadius = relicMaxLandingRadius;
            Vector2 fallbackDirection = new Vector2(
                Mathf.Cos(angleOffset * Mathf.Deg2Rad),
                Mathf.Sin(angleOffset * Mathf.Deg2Rad));
            return chestPosition + fallbackDirection * fallbackRadius;
        }

        private bool IsLandingPositionAvailable(Vector2 candidate, List<Vector2> reservedLandingPositions)
        {
            float clearanceSqr = relicLandingClearance * relicLandingClearance;
            for (int i = 0; i < reservedLandingPositions.Count; i++)
            {
                if ((reservedLandingPositions[i] - candidate).sqrMagnitude < clearanceSqr)
                {
                    return false;
                }
            }

            Collider2D[] overlaps = Physics2D.OverlapCircleAll(candidate, relicLandingClearance * 0.5f);
            for (int i = 0; i < overlaps.Length; i++)
            {
                if (overlaps[i] != null && overlaps[i].GetComponent<DroppedRelic>() != null)
                {
                    return false;
                }
            }

            return true;
        }

        private void OnValidate()
        {
            relicLandingClearance = Mathf.Max(0.1f, relicLandingClearance);
            relicFirstLandingRadius = Mathf.Max(0.1f, relicFirstLandingRadius);
            relicMaxLandingRadius = Mathf.Max(relicFirstLandingRadius, relicMaxLandingRadius);
            relicLandingSearchRingCount = Mathf.Max(1, relicLandingSearchRingCount);
        }

        private void OnDrawGizmosSelected()
        {
            // 에디터 상에서 상호작용 반경 가이드 라인 그리기
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, interactionDistance);
        }
    }
}

using UnityEngine;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using VContainer;
using Nytherion.Core.Enums;

public enum PickupType
{
    Gold,
    Item
}

namespace Nytherion.GamePlay.Items
{
    public class ItemPickup : MonoBehaviour
    {
        public ItemData itemData;
        [SerializeField] private int goldAmount;
        [Tooltip("Gold represented by one coin spawned from this prefab. Any remainder uses a smaller final coin.")]
        [SerializeField, Min(1)] private int goldPerCoin = 1;
        [SerializeField] private PickupType pickupType;

        [Header("Gold Auto Pickup")]
        [SerializeField] private bool automaticallyAttractGold = true;
        [SerializeField, Min(0f)] private float attractionRadius = 2f;
        [SerializeField, Min(0.1f)] private float initialAttractionSpeed = 3f;
        [SerializeField, Min(0.1f)] private float maximumAttractionSpeed = 12f;
        [SerializeField, Min(0f)] private float attractionAcceleration = 35f;
        [SerializeField, Min(0.01f)] private float collectDistance = 0.08f;

        [Header("Gold Absorption Motion")]
        [SerializeField, Min(0f)] private float reverseDistance = 0.3f;
        [SerializeField, Min(0.01f)] private float reverseDuration = 0.14f;
        [SerializeField, Min(0f)] private float reverseLiftHeight = 0.2f;
        [SerializeField, Min(0f)] private float absorptionArcHeight = 0.2f;
        private InventoryDataManager inventoryDataManager;
        private CurrencyDataManager currencyDataManager;
        private GoldDropPresentation goldPresentation;
        private bool hasCollected;
        private Transform attractionTarget;
        private SpriteRenderer attractionTargetBody;
        private bool isAttracting;
        private float attractionSpeed;
        private float nextPlayerSearchTime;
        private bool isReversing;
        private float reverseElapsed;
        private Vector3 reverseStart;
        private Vector3 reverseEnd;
        private Vector3 absorptionStart;
        private float absorptionProgress;

        private void Awake()
        {
            goldPresentation = GetComponent<GoldDropPresentation>();
        }

        private void OnEnable()
        {
            hasCollected = false;
            isAttracting = false;
            attractionSpeed = 0f;
            attractionTarget = null;
            attractionTargetBody = null;
            nextPlayerSearchTime = 0f;
            isReversing = false;
            reverseElapsed = 0f;
            absorptionProgress = 0f;
        }

        private void Update()
        {
            if (hasCollected || pickupType != PickupType.Gold || !automaticallyAttractGold ||
                Time.deltaTime <= 0f || (goldPresentation != null && !goldPresentation.CanCollect)) return;

            if (attractionTarget == null || !attractionTarget.gameObject.activeInHierarchy)
            {
                isAttracting = false;
                if (Time.time < nextPlayerSearchTime) return;
                nextPlayerSearchTime = Time.time + 0.5f;
                GameObject player = GameObject.FindGameObjectWithTag(Tags.Player);
                if (player == null) return;
                attractionTarget = player.transform;
                attractionTargetBody = player.GetComponent<SpriteRenderer>();
                if (attractionTargetBody == null)
                    attractionTargetBody = player.GetComponentInChildren<SpriteRenderer>();
            }

            Vector3 targetPosition = attractionTargetBody != null && attractionTargetBody.sprite != null
                ? attractionTargetBody.bounds.center : attractionTarget.position;
            targetPosition.z = transform.position.z;

            if (!isAttracting)
            {
                float radius = Mathf.Max(0f, attractionRadius);
                if (((Vector2)attractionTarget.position - (Vector2)transform.position).sqrMagnitude > radius * radius)
                    return;
                isAttracting = true;
                attractionSpeed = Mathf.Max(0.1f, initialAttractionSpeed);
                isReversing = true;
                reverseElapsed = 0f;
                reverseStart = transform.position;
                reverseEnd = GetReverseEndpoint(reverseStart, targetPosition, reverseDistance, reverseLiftHeight);
                if (goldPresentation != null) goldPresentation.BeginAttraction();
            }

            if (isReversing)
            {
                reverseElapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(reverseElapsed / Mathf.Max(0.01f, reverseDuration));
                transform.position = Vector3.Lerp(reverseStart, reverseEnd, GetReverseProgress(progress));
                if (progress >= 1f)
                {
                    isReversing = false;
                    absorptionStart = transform.position;
                    absorptionProgress = 0f;
                }
                return;
            }

            attractionSpeed = GetAttractionSpeed(attractionSpeed, initialAttractionSpeed,
                maximumAttractionSpeed, attractionAcceleration, Time.deltaTime);
            float flightDistance = Mathf.Max(0.1f, Vector3.Distance(absorptionStart, targetPosition));
            absorptionProgress = Mathf.Clamp01(absorptionProgress + attractionSpeed * Time.deltaTime / flightDistance);
            // Recompute the endpoint as the player moves; the lifted arc settles into the body's center.
            transform.position = GetAbsorptionPosition(absorptionStart, targetPosition, absorptionProgress, absorptionArcHeight);
            if (goldPresentation != null) goldPresentation.SetAbsorptionProgress(absorptionProgress);
            float arrivalDistance = Mathf.Max(0.01f, collectDistance);
            if ((transform.position - targetPosition).sqrMagnitude <= arrivalDistance * arrivalDistance)
                TryCollectGold();
        }

        public static Vector3 GetReverseEndpoint(Vector3 start, Vector3 target, float distance, float liftHeight)
        {
            Vector3 away = start - target;
            away.z = 0f;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.right;
            return start + away * Mathf.Max(0f, distance) + Vector3.up * Mathf.Max(0f, liftHeight);
        }

        public static Vector3 GetAbsorptionPosition(Vector3 start, Vector3 target, float progress, float arcHeight)
        {
            progress = Mathf.Clamp01(progress);
            // Start with zero velocity at the reverse endpoint, then accelerate into the player.
            progress = progress * progress * (2f - progress);
            return Vector3.Lerp(start, target, progress) + Vector3.up *
                (4f * Mathf.Max(0f, arcHeight) * progress * (1f - progress));
        }

        public static float GetReverseProgress(float progress)
        {
            progress = Mathf.Clamp01(progress);
            return progress * progress * (3f - 2f * progress);
        }

        public static float GetAttractionSpeed(float current, float initial, float maximum,
            float acceleration, float deltaTime)
        {
            float minimum = Mathf.Max(0.1f, initial);
            float cap = Mathf.Max(minimum, maximum);
            return Mathf.Min(cap, Mathf.Max(minimum, current) +
                Mathf.Max(0f, acceleration) * Mathf.Max(0f, deltaTime));
        }

        public void InitializeGold(int amount, CurrencyDataManager manager = null)
        {
            pickupType = PickupType.Gold;
            goldAmount = Mathf.Max(0, amount);
            if (manager != null) currencyDataManager = manager;
            // Dungeon props are instantiated without VContainer injection.
            if (currencyDataManager == null)
                currencyDataManager = FindObjectOfType<CurrencyDataManager>();
        }

        public static int SpawnGold(GameObject prefab, Vector3 position, int totalGold,
            Transform parent = null, CurrencyDataManager manager = null)
        {
            if (totalGold <= 0) return 0;
            if (prefab == null || !prefab.TryGetComponent(out ItemPickup settings))
            {
                Debug.LogError("Gold drop prefab needs an ItemPickup component.");
                return 0;
            }
            int value = Mathf.Max(1, settings.goldPerCoin);
            int count = GetGoldDropCount(totalGold, value);
            if (manager == null) manager = FindObjectOfType<CurrencyDataManager>();
            for (int index = 0; index < count; index++)
            {
                // Each instance independently chooses its own random landing direction.
                GameObject drop = Instantiate(prefab, position, Quaternion.identity, parent);
                drop.GetComponent<ItemPickup>().InitializeGold(GetCoinGoldAmount(totalGold, value, index), manager);
            }
            return count;
        }

        public static int GetGoldDropCount(int totalGold, int goldPerCoin)
        {
            if (totalGold <= 0) return 0;
            int value = Mathf.Max(1, goldPerCoin);
            return totalGold / value + (totalGold % value > 0 ? 1 : 0);
        }

        public static int GetCoinGoldAmount(int totalGold, int goldPerCoin, int index)
        {
            if (index < 0 || index >= GetGoldDropCount(totalGold, goldPerCoin)) return 0;
            int value = Mathf.Max(1, goldPerCoin);
            return Mathf.Min(value, totalGold - index * value);
        }

        [Inject]
        public void Construct(InventoryDataManager inventoryDataManager, CurrencyDataManager currencyDataManager)
        {
            this.inventoryDataManager = inventoryDataManager;
            this.currencyDataManager = currencyDataManager;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryPickup(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            // A player already touching the landing spot can collect once the drop finishes.
            TryPickup(other);
        }

        private void TryPickup(Collider2D other)
        {
            if (hasCollected || !other.CompareTag(Tags.Player)) return;
            switch (pickupType)
            {
                case PickupType.Item:
                    if (itemData != null && inventoryDataManager != null && inventoryDataManager.AddItem(itemData, 1))
                    {
                        hasCollected = true;
                        Destroy(gameObject);
                    }
                    break;

                case PickupType.Gold:
                    // Automatic coins only pay out on arrival at the player's body, never on trigger contact.
                    if (automaticallyAttractGold) return;
                    if (goldPresentation != null && !goldPresentation.CanCollect) return;
                    TryCollectGold();
                    break;
            }
        }

        private void TryCollectGold()
        {
            if (hasCollected || goldAmount <= 0) return;
            if (currencyDataManager == null)
                currencyDataManager = FindObjectOfType<CurrencyDataManager>();
            if (currencyDataManager == null) return;
            // Guard before notifying currency listeners, including a second player collider in this frame.
            hasCollected = true;
            if (currencyDataManager.AddCurrency(CurrencyType.Gold, goldAmount))
            {
                if (goldPresentation != null && goldPresentation.isActiveAndEnabled)
                    goldPresentation.PlayCollection(attractionTarget, attractionTargetBody);
                else
                    Destroy(gameObject);
            }
            else
                hasCollected = false;
        }
    }
}

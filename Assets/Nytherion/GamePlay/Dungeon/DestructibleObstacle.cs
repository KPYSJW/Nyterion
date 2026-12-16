using System.Collections;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Items;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    [DisallowMultipleComponent]
    public sealed class DestructibleObstacle : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1)] private int hitsToBreak = 3;
        [SerializeField] private AnimationClip breakAnimation;
        [SerializeField] private AnimationClip hitAnimation;

        [Header("Gold Drop")]
        [SerializeField] private GameObject goldDropPrefab;
        [SerializeField, Range(0f, 1f)] private float goldDropChance = 1f;
        [SerializeField, Min(0)] private int minimumGold = 1;
        [SerializeField, Min(0)] private int maximumGold = 5;

        [Header("Hit Flash")]
        [SerializeField] private Color hitColor = Color.red;
        [SerializeField, Min(0f)] private float hitFlashDuration = 0.08f;
        [SerializeField, Range(0f, 1f)] private float hitFlashStrength = 0.9f;
        [SerializeField, Min(0f)] private float hitFlashHoldDuration = 0.03f;

        private const string HitFlashShaderName = "Custom/SpriteFlash";
        private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static Material sharedHitFlashMaterial;
        private SpriteRenderer spriteRenderer;
        private Color originalColor;
        private Coroutine hitFlashCoroutine;
        private MaterialPropertyBlock hitFlashProperties;
        private Color flashColorBeforeHit;
        private float flashAmountBeforeHit;
        private Material materialBeforeHitFlash;
        private bool isHitFlashMaterialApplied;

        private DungeonManager dungeonManager;
        private RoomFirstDungeonGenerator.Room homeRoom;

        public int RemainingHits { get; private set; }
        public bool IsBroken { get; private set; }

        private void Awake()
        {
            RemainingHits = Mathf.Max(1, hitsToBreak);
            spriteRenderer = GetComponent<SpriteRenderer>();
            hitFlashProperties = new MaterialPropertyBlock();
            if (spriteRenderer != null) originalColor = spriteRenderer.color;
        }

        public void TakeDamage(float damageAmount, bool isChain = false)
        {
            if (damageAmount > 0f) RegisterHit();
        }

        public void RegisterHit()
        {
            if (IsBroken) return;
            RemainingHits = Mathf.Max(0, RemainingHits - 1);
            if (RemainingHits > 0)
            {
                if (!PlayAuthoredHitAnimation()) PlayHitFlash();
                return;
            }
            if (hitAnimation == null) PlayHitFlash();

            IsBroken = true;
            dungeonManager = GetComponentInParent<DungeonManager>();
            if (dungeonManager == null) dungeonManager = FindObjectOfType<DungeonManager>();
            if (dungeonManager != null)
            {
                homeRoom = dungeonManager.FindRoomAt(Vector2Int.FloorToInt(transform.position));
                if (homeRoom != null) dungeonManager.PlayerEnteredRoom += HandlePlayerEnteredRoom;
            }
            foreach (Collider2D solidCollider in GetComponentsInChildren<Collider2D>())
                solidCollider.enabled = false;

            DropGold();

            // Keep the breaking sprite visible while removing it from navigation sources.
            foreach (NavMeshPlus.Components.NavMeshModifier modifier in
                GetComponentsInChildren<NavMeshPlus.Components.NavMeshModifier>())
                modifier.ignoreFromBuild = true;

            Animator animator = GetComponent<Animator>();
            if (animator != null && animator.isActiveAndEnabled &&
                animator.HasState(0, Animator.StringToHash("Base Layer.Break")))
                animator.Play("Base Layer.Break", 0, 0f);

            StartCoroutine(FinishBreaking());
        }

        private bool PlayAuthoredHitAnimation()
        {
            if (hitAnimation == null) return false;
            Animator animator = GetComponent<Animator>();
            if (animator == null || !animator.isActiveAndEnabled ||
                !animator.HasState(0, Animator.StringToHash("Base Layer.Hit"))) return false;
            // Hit returns to Idle through its exit-time transition. A lethal hit goes directly to Break.
            animator.Play("Base Layer.Hit", 0, 0f);
            return true;
        }

        private void DropGold()
        {
            if (goldDropPrefab == null || goldDropChance <= 0f ||
                (goldDropChance < 1f && Random.value >= goldDropChance)) return;
            int minimum = Mathf.Clamp(minimumGold, 0, int.MaxValue - 1);
            int maximum = Mathf.Max(minimum, Mathf.Min(int.MaxValue - 1, maximumGold));
            int amount = Random.Range(minimum, maximum + 1);
            if (amount <= 0) return;
            if (goldDropPrefab.GetComponent<ItemPickup>() == null)
            {
                Debug.LogError("Gold drop prefab needs an ItemPickup component.", this);
                return;
            }
            // A sibling survives this prop's debris cleanup and is removed with the dungeon itself.
            ItemPickup.SpawnGold(goldDropPrefab, transform.position, amount,
                Nytherion.GamePlay.Rendering.GroundDepthSorting.LogicalParent(transform));
        }

        private IEnumerator FinishBreaking()
        {
            // Queue one shared async update after disabled colliders leave the source lists.
            yield return null;
            DungeonNavMeshBuilder builder = FindObjectOfType<DungeonNavMeshBuilder>();
            if (builder != null) builder.RequestRebuild();

            if (breakAnimation != null && breakAnimation.length > 0f)
                yield return new WaitForSeconds(breakAnimation.length);

            // Keep the final debris frame until the player leaves this room.
            Animator animator = GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            if (breakAnimation != null)
                breakAnimation.SampleAnimation(gameObject, breakAnimation.length);
        }

        private void HandlePlayerEnteredRoom(
            RoomFirstDungeonGenerator.Room newRoom, RoomFirstDungeonGenerator.Room oldRoom)
        {
            if (oldRoom != homeRoom || newRoom == homeRoom) return;
            dungeonManager.PlayerEnteredRoom -= HandlePlayerEnteredRoom;
            Destroy(gameObject);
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

            if (sharedHitFlashMaterial == null ||
                sharedHitFlashMaterial.shader != flashShader)
            {
                sharedHitFlashMaterial = new Material(flashShader)
                {
                    name = "Shared Obstacle Hit Flash",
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

        private void OnDisable()
        {
            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
                hitFlashCoroutine = null;
            }
            RestoreHitFlashMaterial();
            if (spriteRenderer != null) spriteRenderer.color = originalColor;
        }

        private void OnDestroy()
        {
            if (dungeonManager != null)
                dungeonManager.PlayerEnteredRoom -= HandlePlayerEnteredRoom;
        }
    }
}

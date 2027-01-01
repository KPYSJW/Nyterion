using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>청룡 공용 차징 중 충전량에 맞춰 기를 모으고, 가득 차면 번쩍인 뒤 빛나는 구간을 반복합니다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class AzureDragonChargeEffect : MonoBehaviour
    {
        private const float StepEpsilon = 0.00001f;

        [SerializeField] private Sprite[] frames;
        [SerializeField, Min(1)] private int chargeFrameCount = 30;
        [SerializeField, Min(0)] private int fullChargeStartFrame = 30;
        [SerializeField, Min(0)] private int fullChargeLoopStartFrame = 32;
        [SerializeField, Min(0.005f)] private float fullChargeFrameDuration = 0.03f;
        [SerializeField, Range(0.9f, 1f)] private float fullChargeThreshold = 0.99f;

        private SpriteRenderer spriteRenderer;
        private PlayerCombat ownerCombat;
        private SpriteRenderer ownerWeaponRenderer;
        private int currentFrameIndex;
        private float fullChargeTimer;
        private bool isFullChargePlaying;

        public int CurrentFrameIndex => currentFrameIndex;
        public bool IsFullChargePlaying => isFullChargePlaying;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            ResetState();
            ApplyCurrentSprite();
        }

        private void OnDisable()
        {
            ResetState();
        }

        private void LateUpdate()
        {
            Step(Time.deltaTime);
        }

        /// <summary>현재 충전량과 경과 시간에 맞춰 스프라이트 프레임과 정렬 순서를 갱신합니다.</summary>
        public void Step(float deltaTime)
        {
            if (frames == null || frames.Length == 0) return;

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (ownerCombat == null)
            {
                ownerCombat = GetComponentInParent<PlayerCombat>();
            }

            SyncSortingOrder();

            float chargePercent = ownerCombat != null ? ownerCombat.GenericChargePercent : 0f;
            UpdateFrame(chargePercent, deltaTime);
        }

        /// <summary>지정한 충전 비율(0~1)과 경과 시간으로 프레임을 갱신합니다.</summary>
        public void UpdateFrame(float chargePercent, float deltaTime)
        {
            if (frames == null || frames.Length == 0) return;

            float clamped = Mathf.Clamp01(chargePercent);
            if (!isFullChargePlaying)
            {
                if (clamped >= fullChargeThreshold && fullChargeStartFrame < frames.Length)
                {
                    isFullChargePlaying = true;
                    currentFrameIndex = fullChargeStartFrame;
                    fullChargeTimer = 0f;
                }
                else
                {
                    int maxChargeIndex = Mathf.Min(chargeFrameCount, frames.Length) - 1;
                    currentFrameIndex = maxChargeIndex > 0
                        ? Mathf.Clamp(Mathf.FloorToInt(clamped * chargeFrameCount), 0, maxChargeIndex)
                        : 0;
                }
            }
            else if (clamped < fullChargeThreshold)
            {
                isFullChargePlaying = false;
                fullChargeTimer = 0f;
                int maxChargeIndex = Mathf.Min(chargeFrameCount, frames.Length) - 1;
                currentFrameIndex = maxChargeIndex > 0
                    ? Mathf.Clamp(Mathf.FloorToInt(clamped * chargeFrameCount), 0, maxChargeIndex)
                    : 0;
            }
            else
            {
                fullChargeTimer += Mathf.Max(0f, deltaTime);
                float duration = Mathf.Max(0.005f, fullChargeFrameDuration);
                int loopStart = Mathf.Clamp(fullChargeLoopStartFrame, 0, frames.Length - 1);

                while (fullChargeTimer + StepEpsilon >= duration)
                {
                    fullChargeTimer -= duration;
                    currentFrameIndex++;
                    if (currentFrameIndex >= frames.Length)
                    {
                        currentFrameIndex = loopStart;
                    }
                }
            }

            ApplyCurrentSprite();
        }

        private void ResetState()
        {
            isFullChargePlaying = false;
            fullChargeTimer = 0f;
            currentFrameIndex = 0;
            ownerCombat = null;
            ownerWeaponRenderer = null;
        }

        private void SyncSortingOrder()
        {
            if (spriteRenderer == null) return;

            if (ownerWeaponRenderer == null && transform.parent != null)
            {
                ownerWeaponRenderer = transform.parent.GetComponent<SpriteRenderer>();
            }

            if (ownerWeaponRenderer != null)
            {
                spriteRenderer.sortingLayerID = ownerWeaponRenderer.sortingLayerID;
                spriteRenderer.sortingOrder = ownerWeaponRenderer.sortingOrder + 1;
            }
        }

        private void ApplyCurrentSprite()
        {
            if (spriteRenderer == null || frames == null || frames.Length == 0) return;

            int index = Mathf.Clamp(currentFrameIndex, 0, frames.Length - 1);
            spriteRenderer.sprite = frames[index];
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using Nytherion.GamePlay.Combat.Weapons;

namespace Nytherion.GamePlay.Characters.Player
{
    public class PlayerChargeBarUI : MonoBehaviour
    {
        private const int BarPixelWidth = 20;
        private const int FillInnerPixels = 18;
        private const float DefaultFullChargeFlashDuration = 0.1f;

        private PlayerCombat playerCombat;

        [Header("UI Slider Reference")]
        [Tooltip("차징 진행도를 표시할 UI Slider 컴포넌트 (OutlawReloadBar/ValkyrieHeatBar 크기 참조용 유지)")]
        [SerializeField] private Slider chargeSlider;

        [Tooltip("풀차징 상태에서 표시할 Fill 스프라이트")]
        [SerializeField] private Sprite fullChargeFillSprite;

        [Tooltip("풀차징 도달 직후 잠깐 번쩍일 Fill 스프라이트")]
        [SerializeField] private Sprite fullChargeFlashSprite;

        [Tooltip("풀차징 번쩍임 지속 시간(초)")]
        [SerializeField, Min(0f)] private float fullChargeFlashDuration = DefaultFullChargeFlashDuration;

        private Image chargeFillImage;
        private Sprite defaultChargeFillSprite;

        private bool isTrackingCharge;
        private Object activeChargeSource;
        private bool activeIsGenericCharge;
        private bool hasTriggeredFullFlash;
        private float fullFlashElapsed;

        public Image ChargeFillImage => chargeFillImage;
        public Slider ChargeSlider => chargeSlider;
        public bool IsShowingFullFlash =>
            isTrackingCharge &&
            hasTriggeredFullFlash &&
            fullChargeFlashSprite != null &&
            fullFlashElapsed < fullChargeFlashDuration;
        public bool IsShowingFullFill =>
            isTrackingCharge &&
            hasTriggeredFullFlash &&
            !IsShowingFullFlash;

        public static float CalculateQuantizedFillAmount(float chargePercent)
        {
            float clamped = Mathf.Clamp01(chargePercent);
            return (1f + Mathf.Round(FillInnerPixels * clamped)) / BarPixelWidth;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Start()
        {
            playerCombat = GetComponent<PlayerCombat>();
            EnsureInitialized();

            if (chargeSlider != null)
            {
                chargeSlider.gameObject.SetActive(false);
            }
        }

        public void EnsureInitialized()
        {
            if (chargeSlider == null) return;

            if (chargeFillImage == null)
            {
                if (chargeSlider.fillRect != null)
                {
                    chargeFillImage = chargeSlider.fillRect.GetComponent<Image>();
                }

                if (chargeFillImage == null)
                {
                    Transform fillTransform = chargeSlider.transform.Find("Fill Area/Fill");
                    if (fillTransform != null)
                    {
                        chargeFillImage = fillTransform.GetComponent<Image>();
                    }
                }
            }

            // Slider가 Fill의 anchor나 fillAmount를 덮어쓰지 않도록 분리합니다.
            if (chargeSlider.fillRect != null)
            {
                chargeSlider.fillRect = null;
            }

            if (chargeFillImage != null)
            {
                if (defaultChargeFillSprite == null &&
                    chargeFillImage.sprite != null &&
                    chargeFillImage.sprite != fullChargeFillSprite &&
                    chargeFillImage.sprite != fullChargeFlashSprite)
                {
                    defaultChargeFillSprite = chargeFillImage.sprite;
                }

                RectTransform fillRect = chargeFillImage.rectTransform;
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = Vector2.one;
                fillRect.offsetMin = Vector2.zero;
                fillRect.offsetMax = Vector2.zero;

                chargeFillImage.type = Image.Type.Filled;
                chargeFillImage.fillMethod = Image.FillMethod.Horizontal;
                chargeFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                chargeFillImage.preserveAspect = false;
            }
        }

        private void Update()
        {
            if (playerCombat == null || chargeSlider == null) return;

            if (playerCombat.IsGenericCharging)
            {
                ApplyChargeState(true, playerCombat.GenericChargePercent, playerCombat.currentWeapon, true, Time.deltaTime);
                return;
            }

            IChargeableWeapon chargeWeapon = playerCombat.currentWeapon as IChargeableWeapon;
            if (chargeWeapon != null && chargeWeapon.IsCharging)
            {
                ApplyChargeState(true, chargeWeapon.ChargePercent, playerCombat.currentWeapon, false, Time.deltaTime);
            }
            else
            {
                ApplyChargeState(false, 0f, null, false, Time.deltaTime);
            }
        }

        /// <summary>
        /// 차징 상태와 진행도를 UI에 반영합니다. 시간 기준은 호출부의 차징 진행 시간(Time.deltaTime)과 동일합니다.
        /// </summary>
        public void ApplyChargeState(bool isCharging, float chargePercent, Object chargeSource, bool isGenericCharge, float deltaTime)
        {
            if (chargeSlider == null) return;
            EnsureInitialized();

            if (!isCharging)
            {
                ResetChargeState();
                UpdateVisual(0f);
                if (chargeSlider.gameObject.activeSelf)
                {
                    chargeSlider.gameObject.SetActive(false);
                }
                return;
            }

            if (!isTrackingCharge || chargeSource != activeChargeSource || isGenericCharge != activeIsGenericCharge)
            {
                isTrackingCharge = true;
                activeChargeSource = chargeSource;
                activeIsGenericCharge = isGenericCharge;
                hasTriggeredFullFlash = false;
                fullFlashElapsed = 0f;
            }

            if (!chargeSlider.gameObject.activeSelf)
            {
                chargeSlider.gameObject.SetActive(true);
            }

            if (!hasTriggeredFullFlash)
            {
                if (chargePercent >= 1f)
                {
                    hasTriggeredFullFlash = true;
                    fullFlashElapsed = 0f;
                }
            }
            else
            {
                fullFlashElapsed += Mathf.Max(0f, deltaTime);
            }

            UpdateVisual(chargePercent);
        }

        private void ResetChargeState()
        {
            isTrackingCharge = false;
            activeChargeSource = null;
            activeIsGenericCharge = false;
            hasTriggeredFullFlash = false;
            fullFlashElapsed = 0f;
        }

        private void UpdateVisual(float chargePercent)
        {
            float clamped = Mathf.Clamp01(chargePercent);
            chargeSlider.SetValueWithoutNotify(clamped);

            if (chargeFillImage == null) return;

            chargeFillImage.fillAmount = CalculateQuantizedFillAmount(clamped);

            Sprite targetSprite = defaultChargeFillSprite;
            if (hasTriggeredFullFlash)
            {
                if (fullChargeFlashSprite != null && fullFlashElapsed < fullChargeFlashDuration)
                {
                    targetSprite = fullChargeFlashSprite;
                }
                else if (fullChargeFillSprite != null)
                {
                    targetSprite = fullChargeFillSprite;
                }
            }

            if (targetSprite != null && chargeFillImage.sprite != targetSprite)
            {
                chargeFillImage.sprite = targetSprite;
            }
        }
    }
}

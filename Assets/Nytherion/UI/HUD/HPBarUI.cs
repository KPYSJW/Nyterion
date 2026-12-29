using UnityEngine;
using UnityEngine.UI;
using Nytherion.GamePlay.Characters.Player;
using TMPro;
using VContainer;
using System.Collections.Generic;

namespace Nytherion.UI.Components
{
    public class HPBarUI : MonoBehaviour
    {
        [SerializeField] private Image hpFillImage;
        [SerializeField] private TextMeshProUGUI hpText;
        [SerializeField] private Image shieldFillImage;
        [SerializeField] private Image mpFillImage;
        [SerializeField] private TextMeshProUGUI mpText;
        [Header("지속 버프 아이콘")]
        [SerializeField, Min(1f)] private float buffIconSize = 48f;
        [SerializeField, Min(0f)] private float buffIconSpacing = 6f;
        [SerializeField, Min(0f)] private float buffIconOffset = 6f;
        [SerializeField, Range(0f, 1f)] private float buffIconDarkness = 0.7f;
        [SerializeField, Min(0f)] private float buffBlinkSeconds = 3f;
        [SerializeField, Min(0.1f)] private float buffBlinkFrequency = 3f;
        private RectTransform buffIconRoot;
        private readonly List<Image> buffIcons = new List<Image>();
        private readonly List<Image> buffDarkOverlays = new List<Image>();
        private readonly List<CanvasGroup> buffIconGroups = new List<CanvasGroup>();
        private PlayerSkillManager manaOwner;

        [Inject]
        public void ConstructMana(PlayerSkillManager skills)
        {
            if (manaOwner != null) manaOwner.ManaChanged -= UpdateMana;
            manaOwner = skills;
            RefreshBuffIcons();
            if (manaOwner == null) return;
            if (isActiveAndEnabled) manaOwner.ManaChanged += UpdateMana;
            UpdateMana(manaOwner.CurrentMana, manaOwner.MaxMana);
        }

        private void UpdateMana(float current, float maximum)
        {
            if (mpFillImage != null) mpFillImage.fillAmount = maximum > 0f ? Mathf.Clamp01(current / maximum) : 0f;
            if (mpText != null) mpText.SetText("{0:0}", Mathf.Floor(current));
        }

        private void LateUpdate() => RefreshBuffIcons();

        private void RefreshBuffIcons()
        {
            int visibleCount = 0;
            if (isActiveAndEnabled && mpFillImage != null && manaOwner != null &&
                manaOwner.equippedSkills != null)
            {
                foreach (var skill in manaOwner.equippedSkills)
                {
                    if (skill == null || !skill.IsBuffActive || skill.skillData == null ||
                        skill.skillData.BuffIcon == null) continue;

                    if (buffIconRoot == null)
                    {
                        // 마나바 프레임 아래를 기준으로 배치하여 해상도가 바뀌어도 함께 이동합니다.
                        buffIconRoot = (RectTransform)new GameObject("ActiveBuffIcons", typeof(RectTransform)).transform;
                        buffIconRoot.SetParent(mpFillImage.transform.parent, false);
                        buffIconRoot.anchorMin = Vector2.zero;
                        buffIconRoot.anchorMax = Vector2.right;
                        buffIconRoot.pivot = new Vector2(0f, 1f);
                        buffIconRoot.sizeDelta = new Vector2(0f, buffIconSize);
                        buffIconRoot.anchoredPosition = new Vector2(0f, -buffIconOffset);
                    }

                    if (visibleCount == buffIcons.Count)
                    {
                        GameObject iconObject = new GameObject("BuffIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        iconObject.transform.SetParent(buffIconRoot, false);
                        Image icon = iconObject.GetComponent<Image>();
                        icon.preserveAspect = true;
                        icon.raycastTarget = false;
                        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0f, 1f);
                        icon.rectTransform.pivot = new Vector2(0f, 1f);
                        buffIcons.Add(icon);
                        buffIconGroups.Add(iconObject.AddComponent<CanvasGroup>());

                        // 같은 스프라이트를 아래부터 채워 투명한 가장자리도 그대로 유지합니다.
                        GameObject overlayObject = new GameObject("DurationOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                        overlayObject.transform.SetParent(iconObject.transform, false);
                        Image overlay = overlayObject.GetComponent<Image>();
                        overlay.rectTransform.anchorMin = Vector2.zero;
                        overlay.rectTransform.anchorMax = Vector2.one;
                        overlay.rectTransform.sizeDelta = Vector2.zero;
                        overlay.preserveAspect = true;
                        overlay.raycastTarget = false;
                        overlay.type = Image.Type.Filled;
                        overlay.fillMethod = Image.FillMethod.Vertical;
                        overlay.fillOrigin = (int)Image.OriginVertical.Bottom;
                        buffDarkOverlays.Add(overlay);
                    }

                    Image activeIcon = buffIcons[visibleCount];
                    activeIcon.sprite = skill.skillData.BuffIcon;
                    activeIcon.rectTransform.sizeDelta = Vector2.one * buffIconSize;
                    activeIcon.rectTransform.anchoredPosition = new Vector2(visibleCount * (buffIconSize + buffIconSpacing), 0f);
                    activeIcon.gameObject.SetActive(true);
                    float remaining = skill.RemainingBuffTime;
                    Image darkOverlay = buffDarkOverlays[visibleCount];
                    darkOverlay.sprite = activeIcon.sprite;
                    darkOverlay.color = new Color(0f, 0f, 0f, buffIconDarkness);
                    darkOverlay.fillAmount = skill.BuffDuration > 0f
                        ? Mathf.Clamp01(1f - remaining / skill.BuffDuration) : 1f;

                    float blinkWindow = Mathf.Min(buffBlinkSeconds, skill.BuffDuration);
                    float blinkElapsed = Mathf.Max(0f, blinkWindow - remaining);
                    // 게임 시간에 맞춰 점멸하므로 일시정지 중에는 연출도 멈춥니다.
                    buffIconGroups[visibleCount].alpha = blinkWindow > 0f && remaining <= blinkWindow
                        ? Mathf.Lerp(0.35f, 1f, (Mathf.Cos(blinkElapsed * buffBlinkFrequency * Mathf.PI * 2f) + 1f) * 0.5f)
                        : 1f;
                    visibleCount++;
                }
            }

            for (int i = visibleCount; i < buffIcons.Count; i++)
                buffIcons[i].gameObject.SetActive(false);
            if (buffIconRoot != null) buffIconRoot.gameObject.SetActive(visibleCount > 0);
        }

        private void OnDestroy()
        {
            if (buffIconRoot != null) Destroy(buffIconRoot.gameObject);
        }

        private float displayedHealth;

        private PlayerHealth playerHealth;

        [Inject]
        public void Construct(PlayerHealth playerHealth)
        {
            if (this.playerHealth != null)
            {
                this.playerHealth.ShieldChanged -= UpdateShield;
                this.playerHealth.CustomShieldDisplayChanged -= UpdateShield;
            }
            this.playerHealth = playerHealth;
            if (playerHealth != null)
            {
                if (isActiveAndEnabled)
                {
                    playerHealth.ShieldChanged += UpdateShield;
                    playerHealth.CustomShieldDisplayChanged += UpdateShield;
                }
                UpdateHP(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }
            else
            {
                RefreshShield();
            }
        }
        private void Start()
        {
            if (playerHealth == null)
            {
                playerHealth = FindObjectOfType<PlayerHealth>();
                if (playerHealth != null)
                {
                    playerHealth.ShieldChanged -= UpdateShield;
                    playerHealth.ShieldChanged += UpdateShield;
                    playerHealth.CustomShieldDisplayChanged -= UpdateShield;
                    playerHealth.CustomShieldDisplayChanged += UpdateShield;
                    UpdateHP(playerHealth.CurrentHealth, playerHealth.MaxHealth);
                }
            }
        }
        private void OnEnable()
        {
            RefreshBuffIcons();
            if (manaOwner != null)
            {
                manaOwner.ManaChanged -= UpdateMana;
                manaOwner.ManaChanged += UpdateMana;
                UpdateMana(manaOwner.CurrentMana, manaOwner.MaxMana);
            }
            PlayerHealth.OnHealthChanged += UpdateHP;
            if (playerHealth != null)
            {
                playerHealth.ShieldChanged -= UpdateShield;
                playerHealth.ShieldChanged += UpdateShield;
                playerHealth.CustomShieldDisplayChanged -= UpdateShield;
                playerHealth.CustomShieldDisplayChanged += UpdateShield;
                UpdateHP(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            }
        }

        private void OnDisable()
        {
            if (buffIconRoot != null) buffIconRoot.gameObject.SetActive(false);
            if (manaOwner != null) manaOwner.ManaChanged -= UpdateMana;
            PlayerHealth.OnHealthChanged -= UpdateHP;
            if (playerHealth != null)
            {
                playerHealth.ShieldChanged -= UpdateShield;
                playerHealth.CustomShieldDisplayChanged -= UpdateShield;
            }
        }

        private void UpdateHP(float current, float max)
        {
            displayedHealth = current;
            if (hpFillImage != null)
            {
                float fillRatio = max > 0f ? current / max : 0f;
                hpFillImage.fillAmount = fillRatio;
            }
            RefreshShield();
        }

        private void UpdateShield(float current, float max)
        {
            RefreshShield();
        }

        private void RefreshShield()
        {
            float baseCurrent = playerHealth != null ? Mathf.Max(0f, playerHealth.CurrentShield) : 0f;
            float baseMax = baseCurrent > 0f && playerHealth != null
                ? Mathf.Max(baseCurrent, playerHealth.MaxShield)
                : 0f;
            float customCurrent = playerHealth != null ? Mathf.Max(0f, playerHealth.CustomShieldCurrent) : 0f;
            float customMax = customCurrent > 0f && playerHealth != null
                ? Mathf.Max(customCurrent, playerHealth.CustomShieldMax)
                : 0f;

            float totalCurrent = baseCurrent + customCurrent;
            float totalMax = baseMax + customMax;

            EnsureShieldOverlay();
            if (shieldFillImage != null)
            {
                if (totalCurrent > 0f)
                {
                    Sprite barSprite = null;
                    if (baseCurrent > 0f && playerHealth != null && playerHealth.ShieldBarSprite != null)
                    {
                        barSprite = playerHealth.ShieldBarSprite;
                    }
                    else if (customCurrent > 0f && playerHealth != null && playerHealth.CustomShieldBarSprite != null)
                    {
                        barSprite = playerHealth.CustomShieldBarSprite;
                    }
                    else if (hpFillImage != null)
                    {
                        barSprite = hpFillImage.sprite;
                    }
                    shieldFillImage.sprite = barSprite;
                }
                shieldFillImage.fillAmount = totalMax > 0f ? Mathf.Clamp01(totalCurrent / totalMax) : 0f;
                shieldFillImage.gameObject.SetActive(totalCurrent > 0f);
            }
            if (hpText != null)
                hpText.text = totalCurrent > 0f
                    ? $"{totalCurrent:0.#}"
                    : $"{displayedHealth}";
        }

        private void EnsureShieldOverlay()
        {
            if (shieldFillImage != null || hpFillImage == null) return;
            // 기존 체력바와 같은 영역에 별도의 실드 이미지를 겹친다.
            GameObject overlay = new GameObject("Shield Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rect = (RectTransform)overlay.transform;
            RectTransform source = hpFillImage.rectTransform;
            rect.SetParent(source.parent, false);
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.sizeDelta = source.sizeDelta;
            rect.anchoredPosition3D = source.anchoredPosition3D;
            rect.localRotation = source.localRotation;
            rect.localScale = source.localScale;
            rect.SetSiblingIndex(source.GetSiblingIndex() + 1);
            shieldFillImage = overlay.GetComponent<Image>();
            shieldFillImage.preserveAspect = false;
            shieldFillImage.type = Image.Type.Filled;
            shieldFillImage.fillMethod = Image.FillMethod.Horizontal;
            shieldFillImage.fillOrigin = 0;
            shieldFillImage.color = Color.white;
            shieldFillImage.raycastTarget = false;
            shieldFillImage.maskable = hpFillImage.maskable;
        }
    }
}

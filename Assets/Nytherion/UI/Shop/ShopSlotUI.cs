using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Nytherion.Data.ScriptableObjects.Shop;
using Nytherion.UI.Controllers;
using Nytherion.Core.Managers;
using VContainer;
using UnityEngine.EventSystems;
using Nytherion.UI.Components;
using System.Collections.Generic;
using Nytherion.GamePlay.Relics;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Core.Enums;

namespace Nytherion.UI.Shop
{
    public class ShopSlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private Image iconImage;
        [SerializeField] private GameObject pricePanel;
        [SerializeField] private TextMeshProUGUI priceText;
        //[SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Rarity Slot Visuals")]
        [SerializeField] private Sprite defaultSlotSprite;
        [SerializeField] private Sprite commonSlotSprite;
        [SerializeField] private Sprite uncommonSlotSprite;
        [SerializeField] private Sprite rareSlotSprite;
        [SerializeField] private Sprite epicSlotSprite;
        [SerializeField] private Sprite legendarySlotSprite;

        public ShopItemData CurrentItem { get; private set; }
        private ShopUI shopUI;
        private string currentShopName;
        private RarityLightEffect rarityLightEffect;
        private RectTransform iconBoundsRect;
        private const float IconBoundsPaddingCompensation = 16f;
        public bool IsRevealConcealed { get; private set; }
        public Image RevealIconImage => iconImage;

        public bool CanPlayReveal => !IsSoldOut() && CurrentItem.item is EquipmentData equipment &&
            equipment.rarity >= Rarity.Epic;

        public void SetRevealConcealed(bool concealed, bool playRarityEffect = true)
        {
            IsRevealConcealed = concealed;
            if (canvasGroup != null) canvasGroup.alpha = concealed ? 0f : 1f;
            if (concealed)
            {
                ClearRarityEffect();
                TooltipPanel.Instance?.HideTooltip();
            }
            else if (playRarityEffect && CanPlayReveal && CurrentItem.item is EquipmentData equipment)
            {
                PlayRarityEffect(equipment.rarity);
            }
        }

        [Inject]
        public void Construct(ShopUI shopUI)
        {
            this.shopUI = shopUI;
        }

        public void Setup(ShopItemData shopItem, string shopName = "")
        {
            CurrentItem = shopItem;
            currentShopName = shopName;

            if (CurrentItem != null && CurrentItem.item != null)
            {
                if (iconImage != null)
                {
                    iconImage.raycastTarget = false;
                    iconImage.sprite = CurrentItem.item.icon;
                }

                // 장비 등급에 따른 슬롯 배경 이미지 변경
                Rarity targetRarity = Rarity.Common;
                if (CurrentItem.item is EquipmentData equipmentData)
                {
                    targetRarity = equipmentData.rarity;
                }

                PlayRarityEffect(targetRarity);

                Image targetSlotImage = GetComponent<Image>();
                if (targetSlotImage != null)
                {
                    Sprite chosenSlotSprite = targetRarity switch
                    {
                        Rarity.Common => commonSlotSprite,
                        Rarity.Uncommon => uncommonSlotSprite,
                        Rarity.Rare => rareSlotSprite,
                        Rarity.Epic => epicSlotSprite,
                        Rarity.Legendary => legendarySlotSprite,
                        _ => commonSlotSprite
                    };

                    if (chosenSlotSprite != null)
                    {
                        targetSlotImage.sprite = chosenSlotSprite;
                    }
                }

                int displayPrice = CurrentItem.price;

                // 쿠폰 조각 (CouponPiece) 유물 효과 적용: 상점 상품 가격 15% 할인
                RelicManager relicManager = UnityEngine.Object.FindObjectOfType<RelicManager>();
                if (relicManager != null)
                {
                    foreach (KeyValuePair<string, Vector2Int> pair in relicManager.GetPlacedBlocks())
                    {
                        RelicBlock block = relicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                        if (block != null && block.RelicId == "CouponPiece" && !block.SourceData.isDisabled)
                        {
                            displayPrice = Mathf.RoundToInt(displayPrice * 0.85f);
                            break;
                        }
                    }
                }

                if (pricePanel != null)
                {
                    pricePanel.SetActive(true);
                }

                if (priceText != null)
                {
                    priceText.text = $"{displayPrice}";
                }

                gameObject.SetActive(true);

                if (IsSoldOut())
                {
                    ApplySoldOutVisual();
                }
                else
                {
                    ResetVisual();
                    ApplyIconLayout();
                }
            }
            else
            {
                ClearRarityEffect();
                gameObject.SetActive(false);
            }
        }

        public void RefreshIconLayout()
        {
            if (iconImage == null || !iconImage.enabled || iconImage.sprite == null) return;
            iconImage.GetComponent<PixelPerfectItemIcon>()?.Refresh();
        }

        private void ApplyIconLayout()
        {
            if (iconImage == null || iconImage.sprite == null || CurrentItem == null || CurrentItem.item == null) return;

            RectTransform boundsRect = EnsureIconBoundsRect();
            if (boundsRect == null) return;

            WeaponData weaponData = CurrentItem.item as WeaponData;
            PixelPerfectItemIcon.Apply(
                iconImage,
                boundsRect,
                weaponData != null ? weaponData.inventoryIconScale : 1f,
                weaponData != null,
                weaponData != null ? weaponData.inventoryIconSizeMultiplier : 1f);
        }

        private RectTransform EnsureIconBoundsRect()
        {
            if (iconBoundsRect != null) return iconBoundsRect;
            if (iconImage == null || iconImage.transform.parent == null) return null;

            RectTransform sourceRect = iconImage.rectTransform;
            GameObject boundsObject = new GameObject("IconBounds", typeof(RectTransform));
            boundsObject.layer = iconImage.gameObject.layer;

            iconBoundsRect = boundsObject.GetComponent<RectTransform>();
            iconBoundsRect.SetParent(sourceRect.parent, false);
            iconBoundsRect.SetAsFirstSibling();
            iconBoundsRect.anchorMin = sourceRect.anchorMin;
            iconBoundsRect.anchorMax = sourceRect.anchorMax;
            iconBoundsRect.pivot = sourceRect.pivot;
            iconBoundsRect.anchoredPosition = sourceRect.anchoredPosition;
            iconBoundsRect.sizeDelta = sourceRect.sizeDelta + new Vector2(IconBoundsPaddingCompensation, IconBoundsPaddingCompensation);
            iconBoundsRect.localRotation = sourceRect.localRotation;
            iconBoundsRect.localScale = sourceRect.localScale;
            return iconBoundsRect;
        }

        private void PlayRarityEffect(Rarity rarity)
        {
            if (rarityLightEffect == null)
            {
                rarityLightEffect = RarityLightEffect.GetOrAdd(gameObject);
            }

            rarityLightEffect?.Play(rarity, iconImage != null ? iconImage.rectTransform : null, false,
                showParticles: false, glowScale: 0.5f, playBurst: false);
        }

        private void ClearRarityEffect()
        {
            if (rarityLightEffect != null)
            {
                rarityLightEffect.Clear();
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (IsRevealConcealed) return;
            if (eventData.button == PointerEventData.InputButton.Left && eventData.clickCount >= 2)
            {
                if (CurrentItem != null && !IsSoldOut())
                {
                    OnBuyButtonClicked();
                }
                else
                {
                    Debug.LogWarning($"[ShopSlotUI] 더블클릭 구매 불가 - Item: {(CurrentItem != null ? CurrentItem.item?.itemName : "Null")}, IsSoldOut: {IsSoldOut()}");
                }
            }
        }

        public void UpdateStockUI()
        {
            if (CurrentItem != null)
            {
                // ShopManager에서 최신 재고 정보 가져오기
                ShopManager shopManager = FindObjectOfType<ShopManager>();
                if (shopManager != null && !string.IsNullOrEmpty(currentShopName))
                {
                    List<ShopItemData> shopItems = shopManager.GetShopItems(currentShopName);
                    if (shopItems != null)
                    {
                        ShopItemData updatedItem = shopItems.Find(item => item.shopItemId == CurrentItem.shopItemId);
                        if (updatedItem != null)
                        {
                            // 실제 ShopManager의 재고로 업데이트
                            CurrentItem.stock = updatedItem.stock;
                        }
                    }
                }

                // 매진 상태 확인 및 시각적 업데이트
                if (IsSoldOut())
                {
                    ApplySoldOutVisual();
                }
                else
                {
                    ResetVisual();
                    ApplyIconLayout();
                }
            }
        }

        public void SetInteractable(bool interactable)
        {
            if (canvasGroup != null)
            {
                canvasGroup.interactable = interactable;
                canvasGroup.blocksRaycasts = interactable;
            }
        }

        private void OnBuyButtonClicked()
        {
            if (shopUI == null)
            {
                shopUI = GetComponentInParent<ShopUI>();
                if (shopUI == null)
                {
                    shopUI = FindObjectOfType<ShopUI>();
                }
            }

            if (shopUI != null)
            {
                shopUI.BuyItem(this);
            }
            else
            {
                Debug.LogError("[ShopSlotUI] shopUI 참조를 찾을 수 없어 구매를 실행하지 못했습니다.");
            }
        }
        private void ApplySoldOutVisual()
        {
            ClearRarityEffect();

            if (iconImage != null)
            {
                iconImage.enabled = false;
                iconImage.sprite = null;
            }

            if (pricePanel != null)
            {
                pricePanel.SetActive(false);
            }

            if (priceText != null)
            {
                priceText.text = "";
            }

            Image targetSlotImage = GetComponent<Image>();
            if (targetSlotImage != null && defaultSlotSprite != null)
            {
                targetSlotImage.sprite = defaultSlotSprite;
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = false;
                canvasGroup.blocksRaycasts = true;
            }
        }
        private bool IsSoldOut()
        {
            return CurrentItem == null || (!CurrentItem.isUnlimited && CurrentItem.stock <= 0);
        }
        private void ResetVisual()
        {
            if (iconImage != null)
            {
                iconImage.enabled = true;
            }

            if (pricePanel != null)
            {
                pricePanel.SetActive(true);
            }

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (IsRevealConcealed) return;
            if (CurrentItem != null && CurrentItem.item != null && !IsSoldOut())
            {
                if (TooltipPanel.Instance != null)
                {
                    TooltipPanel.Instance.ShowTooltip(CurrentItem.item);
                }
            }
        }
        public void OnPointerExit(PointerEventData eventData)
        {
            if(TooltipPanel.Instance != null)
            {
                TooltipPanel.Instance.HideTooltip();
            }
        }
        private void OnDisable()
        {
            ClearRarityEffect();

            if(TooltipPanel.Instance != null && TooltipPanel.Instance.gameObject.activeSelf)
            {
                TooltipPanel.Instance.HideTooltip();
            }
        }
    }
}


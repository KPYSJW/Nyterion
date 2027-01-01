using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.Inventory
{
    /// <summary>
    /// GameScene 인벤토리 본 화면의 패널 전환(기본/분해), 보관함 묶음 이동,
    /// 분해 버튼 상태 유지, 보유 개수 표시를 관리한다.
    /// </summary>
    public sealed class InventoryWindowController : MonoBehaviour
    {
        [Header("패널")]
        [SerializeField] private Image panelBackgroundImage;
        [SerializeField] private Sprite mainPanelSprite;
        [SerializeField] private Sprite dismantlePanelSprite;

        [Header("보관함 묶음")]
        [SerializeField] private RectTransform storageGroup;
        [SerializeField] private Vector2 storageNormalAnchoredPos;
        [SerializeField] private Vector2 storageDismantleOffset = new Vector2(420f, 0f);
        [SerializeField] private InventoryWindowScrollRelay storageScrollRelay;

        [Header("분해 토글 버튼")]
        [SerializeField] private Button dismantleToggleButton;
        [SerializeField] private Sprite dismantleNormalSprite;
        [SerializeField] private Sprite dismantleHoverSprite;
        [SerializeField] private Sprite dismantleOnSprite;

        [Header("텍스트")]
        [SerializeField] private TMP_Text storageCountText;

        private bool isDismantleVisualOpen;

        public InventoryWindowScrollRelay StorageScrollRelay => storageScrollRelay;
        public RectTransform StorageGroup => storageGroup;
        public TMP_Text StorageCountText => storageCountText;
        public bool IsDismantleVisualOpen => isDismantleVisualOpen;

        public void UpdateStorageCount(int occupiedCount, int maxSlotCount)
        {
            if (storageCountText != null)
            {
                storageCountText.text = $"{occupiedCount} / {maxSlotCount}";
            }
        }

        public void SetDismantleVisualState(bool isOpen)
        {
            isDismantleVisualOpen = isOpen;

            if (panelBackgroundImage != null)
            {
                Sprite target = isOpen ? dismantlePanelSprite : mainPanelSprite;
                if (target != null)
                {
                    panelBackgroundImage.sprite = target;
                    panelBackgroundImage.type = Image.Type.Simple;
                    panelBackgroundImage.color = Color.white;
                }
            }

            if (storageGroup != null)
            {
                storageGroup.anchoredPosition = isOpen
                    ? storageNormalAnchoredPos + storageDismantleOffset
                    : storageNormalAnchoredPos;
            }

            if (dismantleToggleButton != null)
            {
                Image btnImg = dismantleToggleButton.targetGraphic as Image;
                if (btnImg == null) btnImg = dismantleToggleButton.GetComponent<Image>();
                if (btnImg != null)
                {
                    Sprite baseSprite = isOpen ? dismantleOnSprite : dismantleNormalSprite;
                    if (baseSprite != null) btnImg.sprite = baseSprite;
                }

                SpriteState state = dismantleToggleButton.spriteState;
                if (isOpen)
                {
                    state.highlightedSprite = dismantleOnSprite;
                    state.pressedSprite = dismantleOnSprite;
                    state.selectedSprite = dismantleOnSprite;
                }
                else
                {
                    state.highlightedSprite = dismantleHoverSprite;
                    state.pressedSprite = dismantleHoverSprite;
                    state.selectedSprite = dismantleNormalSprite;
                }
                dismantleToggleButton.spriteState = state;
            }
        }
    }
}

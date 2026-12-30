using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using VContainer;
using VContainer.Unity;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Core.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.Progression
{
    public class MilestoneUIController : UIPanelBase, IInitializable
    {
        public const int ItemsPerPage = 8;
        public const float WheelTurnCooldown = 0.15f;
        private const float DisabledButtonAlpha = 0.35f;

        [Header("Data & Prefabs")]
        [Tooltip("복사할 MilestoneSlotUI 프리팹")]
        [SerializeField] private MilestoneSlotUI slotPrefab;
        [SerializeField] private MilestoneData[] milestonesToDisplay;
        [SerializeField] private MilestoneDatabaseSO milestoneDatabase;

        [Header("Settings")]
        [SerializeField] private string unifiedTitle = "Achievements";

        private GameObject mainPanel;
        private TMP_Text titleText;
        private TMP_Text countText;
        private Transform slotParent;
        private Button previousPageButton;
        private Button nextPageButton;
        private GameObject pageLabelRoot;
        private TMP_Text pageLabelText;
        private MilestoneTooltip milestoneTooltip;

        private IObjectResolver container;
        private IProgressionManager progressionManager;

        private readonly List<MilestoneSlotUI> pageSlots = new List<MilestoneSlotUI>();
        private readonly List<MilestoneData> allMilestones = new List<MilestoneData>();
        private int currentPage;
        private float lastWheelTurnTime = -10f;
        private bool isLocalizationSubscribed;
        private bool isInitialized;
        public bool IsInitialized => isInitialized;
        public int CurrentPage => currentPage;
        public int TotalPages => Mathf.Max(1, Mathf.CeilToInt(allMilestones.Count / (float)ItemsPerPage));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private MilestoneSlotUI hoveredSlot;
        public MilestoneData HoveredMilestone => hoveredSlot != null ? hoveredSlot.MilestoneData : null;
#endif

        [Inject]
        public void Construct(
            IObjectResolver container,
            GameSceneUIRefs uiRefs,
            IProgressionManager progressionManager)
        {
            this.container = container;
            this.progressionManager = progressionManager;

            if (uiRefs != null)
            {
                mainPanel = uiRefs.ProgressionMainPanel;
                titleText = uiRefs.ProgressionTitleText;
                countText = uiRefs.ProgressionCountText;
                slotParent = uiRefs.ProgressionSlotParent;
                previousPageButton = uiRefs.ProgressionPreviousPageButton;
                nextPageButton = uiRefs.ProgressionNextPageButton;
                pageLabelRoot = uiRefs.ProgressionPageLabelRoot;
                pageLabelText = uiRefs.ProgressionPageLabelText;
                milestoneTooltip = uiRefs.MilestoneTooltip;
            }

            if (mainPanel != null)
            {
                controlledCanvasGroup = mainPanel.GetComponent<CanvasGroup>();
                if (controlledCanvasGroup == null)
                {
                    controlledCanvasGroup = mainPanel.GetComponentInParent<CanvasGroup>();
                }
            }
        }

        protected override void Awake()
        {
            base.Awake();
        }

        private void Start()
        {
            Initialize();
        }

        private void Update()
        {
            if (!isInitialized || !IsOpen || TotalPages <= 1) return;

            float scrollY = Input.mouseScrollDelta.y;
            if (!Mathf.Approximately(scrollY, 0f))
            {
                TryHandleWheelScroll(scrollY, Time.unscaledTime);
            }
        }

        public bool TryHandleWheelScroll(float scrollDeltaY, float unscaledNow)
        {
            if (!IsOpen || TotalPages <= 1 || Mathf.Approximately(scrollDeltaY, 0f)) return false;
            if (unscaledNow - lastWheelTurnTime < WheelTurnCooldown) return false;

            if (scrollDeltaY < 0f)
            {
                if (currentPage + 1 >= TotalPages) return false;
                lastWheelTurnTime = unscaledNow;
                GoToNextPage();
                return true;
            }

            if (currentPage <= 0) return false;
            lastWheelTurnTime = unscaledNow;
            GoToPreviousPage();
            return true;
        }

        public void Initialize()
        {
            if (isInitialized) return;
            if (container == null && (slotParent == null || slotParent.GetComponentsInChildren<MilestoneSlotUI>(true).Length == 0))
            {
                Debug.LogError($"[{gameObject.name}] IObjectResolver(container)가 주입되지 않았습니다!");
                return;
            }

            isInitialized = true;
            // 컨테이너 초기화에서 패널을 닫아 투명한 UI가 전투 입력을 가로채지 않게 한다.
            if (mainPanel != null) mainPanel.SetActive(false);

            LocalizationText.LanguageChanged += OnTemporaryLanguageChanged;

            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }

            CollectMilestones();
            CollectOrSpawnPageSlots();

            if (previousPageButton != null)
            {
                ConfigurePageButtonNavigation(previousPageButton);
                previousPageButton.onClick.AddListener(GoToPreviousPage);
            }

            if (nextPageButton != null)
            {
                ConfigurePageButtonNavigation(nextPageButton);
                nextPageButton.onClick.AddListener(GoToNextPage);
            }

            if (InputManager.Instance != null)
            {
                InputManager.Instance.onToggleProgressionUI += TogglePanel;
            }

            if (progressionManager != null)
            {
                progressionManager.OnMilestoneCompleted += HandleMilestoneCompleted;
                if (progressionManager is ProgressionManager pManager)
                {
                    pManager.OnProgressionDataLoaded += RefreshUI;
                }
            }

            currentPage = 0;
            RefreshUI();
        }

        private static void ConfigurePageButtonNavigation(Button button)
        {
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
        }

        private void CollectMilestones()
        {
            allMilestones.Clear();
            if (milestonesToDisplay != null && milestonesToDisplay.Length > 0)
            {
                for (int i = 0; i < milestonesToDisplay.Length; i++)
                {
                    if (milestonesToDisplay[i] != null) allMilestones.Add(milestonesToDisplay[i]);
                }
            }
            else if (progressionManager != null)
            {
                List<MilestoneData> loaded = progressionManager.GetAllMilestones();
                if (loaded != null)
                {
                    for (int i = 0; i < loaded.Count; i++)
                    {
                        if (loaded[i] != null) allMilestones.Add(loaded[i]);
                    }
                }
            }
            else if (milestoneDatabase != null && milestoneDatabase.allMilestones != null)
            {
                for (int i = 0; i < milestoneDatabase.allMilestones.Count; i++)
                {
                    if (milestoneDatabase.allMilestones[i] != null) allMilestones.Add(milestoneDatabase.allMilestones[i]);
                }
            }

            if (allMilestones.Count == 0)
            {
                Debug.LogWarning("[MilestoneUIController] 표시할 업적 데이터가 없습니다!");
            }
        }

        private void CollectOrSpawnPageSlots()
        {
            pageSlots.Clear();
            if (slotParent == null)
            {
                Debug.LogError("[MilestoneUIController] slotParent가 null입니다! (GameSceneUIRefs의 ProgressionSlotParent 할당 확인)");
                return;
            }

            MilestoneSlotUI[] existing = slotParent.GetComponentsInChildren<MilestoneSlotUI>(true);
            if (existing != null && existing.Length > 0)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    existing[i].Construct(progressionManager);
                    existing[i].BindTooltip(milestoneTooltip);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    existing[i].HoverChanged += HandleSlotHoverChanged;
#endif
                    pageSlots.Add(existing[i]);
                }
                return;
            }

            if (slotPrefab == null)
            {
                Debug.LogError("[MilestoneUIController] slotPrefab이 할당되지 않았습니다!");
                return;
            }

            for (int i = 0; i < ItemsPerPage; i++)
            {
                MilestoneSlotUI newSlot = container.Instantiate(slotPrefab, slotParent);
                newSlot.BindTooltip(milestoneTooltip);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                newSlot.HoverChanged += HandleSlotHoverChanged;
#endif
                pageSlots.Add(newSlot);
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void HandleSlotHoverChanged(MilestoneSlotUI slot, bool entered)
        {
            if (entered) hoveredSlot = slot;
            else if (hoveredSlot == slot) hoveredSlot = null;
        }
#endif

        private void OnDestroy()
        {
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            for (int i = 0; i < pageSlots.Count; i++)
            {
                if (pageSlots[i] != null) pageSlots[i].HoverChanged -= HandleSlotHoverChanged;
            }
            hoveredSlot = null;
#endif

            if (previousPageButton != null) previousPageButton.onClick.RemoveListener(GoToPreviousPage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(GoToNextPage);

            if (InputManager.Instance != null)
            {
                InputManager.Instance.onToggleProgressionUI -= TogglePanel;
            }

            if (progressionManager != null)
            {
                progressionManager.OnMilestoneCompleted -= HandleMilestoneCompleted;
                if (progressionManager is ProgressionManager pManager)
                {
                    pManager.OnProgressionDataLoaded -= RefreshUI;
                }
            }
        }

        private void OnLocaleChanged(Locale _)
        {
            RefreshHeaderTexts();
        }

        private void OnTemporaryLanguageChanged()
        {
            RefreshHeaderTexts();
        }

        private void HandleMilestoneCompleted(string _)
        {
            RefreshHeaderTexts();
        }

        public void GoToPreviousPage()
        {
            ClearButtonSelection();
            if (currentPage <= 0) return;
            currentPage--;
            HideTooltipIfAny();
            RefreshPage();
        }

        public void GoToNextPage()
        {
            ClearButtonSelection();
            if (currentPage + 1 >= TotalPages) return;
            currentPage++;
            HideTooltipIfAny();
            RefreshPage();
        }

        public void SetPage(int pageIndex)
        {
            int clamped = Mathf.Clamp(pageIndex, 0, TotalPages - 1);
            if (clamped == currentPage && pageSlots.Count > 0)
            {
                RefreshPage();
                return;
            }

            currentPage = clamped;
            HideTooltipIfAny();
            RefreshPage();
        }

        private void RefreshHeaderTexts()
        {
            if (titleText != null)
            {
                titleText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.progression.milestone",
                    "업적",
                    unifiedTitle);
            }

            if (countText != null)
            {
                int total = allMilestones.Count;
                int completed = 0;
                if (progressionManager != null)
                {
                    for (int i = 0; i < allMilestones.Count; i++)
                    {
                        if (progressionManager.IsMilestoneCompleted(allMilestones[i].milestoneID))
                        {
                            completed++;
                        }
                    }
                }

                countText.text = LocalizationText.Get(
                    LocalizationTables.UI,
                    "ui.progression.completed_count",
                    "달성 {0} / {1}",
                    "Completed {0} / {1}",
                    completed,
                    total);
            }
        }

        private void TogglePanel()
        {
            if (controlledCanvasGroup == null && mainPanel != null)
            {
                controlledCanvasGroup = mainPanel.GetComponent<CanvasGroup>();
                if (controlledCanvasGroup == null)
                    controlledCanvasGroup = mainPanel.GetComponentInParent<CanvasGroup>();
            }

            Toggle();
        }

        public override void Open(bool closeOthers = true)
        {
            base.Open(closeOthers);
            RefreshUI();
        }

        public override void Close()
        {
            base.Close();
            ClearHoverAndTooltip();
        }

        protected override void OnPanelStateChanged(bool isOpen)
        {
            if (mainPanel != null)
            {
                mainPanel.SetActive(isOpen);
            }
        }

        private void RefreshUI()
        {
            currentPage = Mathf.Clamp(currentPage, 0, TotalPages - 1);
            RefreshHeaderTexts();
            RefreshPage();
        }

        private void RefreshPage()
        {
            int startIndex = currentPage * ItemsPerPage;
            for (int i = 0; i < pageSlots.Count; i++)
            {
                int dataIndex = startIndex + i;
                MilestoneData data = dataIndex < allMilestones.Count ? allMilestones[dataIndex] : null;
                pageSlots[i].Bind(data, progressionManager);
            }

            bool multiPage = TotalPages > 1;
            bool canPrev = currentPage > 0;
            bool canNext = currentPage + 1 < TotalPages;

            ApplyPageButtonState(previousPageButton, multiPage, canPrev);
            ApplyPageButtonState(nextPageButton, multiPage, canNext);

            if (pageLabelRoot != null)
            {
                pageLabelRoot.SetActive(multiPage);
            }

            if (pageLabelText != null && multiPage)
            {
                pageLabelText.text = $"{currentPage + 1} / {TotalPages}";
            }
        }

        private static void ApplyPageButtonState(Button button, bool visible, bool interactable)
        {
            if (button == null) return;
            button.gameObject.SetActive(visible);
            if (!visible) return;

            button.interactable = interactable;
            if (button.targetGraphic != null)
            {
                Color c = button.targetGraphic.color;
                c.a = interactable ? 1f : DisabledButtonAlpha;
                button.targetGraphic.color = c;
            }
        }

        private static void ClearButtonSelection()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void HideTooltipIfAny()
        {
            if (milestoneTooltip != null)
            {
                milestoneTooltip.Hide();
            }
        }

        private void ClearHoverAndTooltip()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            hoveredSlot = null;
#endif
            HideTooltipIfAny();
        }
    }
}

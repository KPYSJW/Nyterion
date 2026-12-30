using System.Collections.Generic;
using UnityEngine;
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
        public const int ItemsPerPage = 14;
        public const float WheelTurnCooldown = 0.15f;

        [Header("Data & Prefabs")]
        [Tooltip("복사할 MilestoneSlotUI 프리팹")]
        [SerializeField] private MilestoneSlotUI slotPrefab;
        [SerializeField] private MilestoneData[] milestonesToDisplay;
        [SerializeField] private MilestoneDatabaseSO milestoneDatabase;

        [Header("Settings")]
        [SerializeField] private string unifiedTitle = "Awards";

        private GameObject mainPanel;
        private TMP_Text titleText;
        private TMP_Text countText;
        private Transform slotParent;
        private MilestoneDetailView detailView;
        private Material silhouetteMaterial;

        private IObjectResolver container;
        private IProgressionManager progressionManager;

        private readonly List<MilestoneSlotUI> pageSlots = new List<MilestoneSlotUI>();
        private readonly List<MilestoneData> allMilestones = new List<MilestoneData>();
        private MilestoneSlotUI selectedSlot;
        private int currentPage;
        private float lastWheelTurnTime = -10f;
        private bool isLocalizationSubscribed;
        private bool isInitialized;

        public bool IsInitialized => isInitialized;
        public int CurrentPage => currentPage;
        public int TotalPages => Mathf.Max(1, Mathf.CeilToInt(allMilestones.Count / (float)ItemsPerPage));
        public MilestoneSlotUI SelectedSlot => selectedSlot;
        public MilestoneData SelectedMilestone => selectedSlot != null ? selectedSlot.MilestoneData : null;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public MilestoneData HoveredMilestone => selectedSlot != null ? selectedSlot.MilestoneData : null;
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
                detailView = uiRefs.MilestoneDetailView;
                silhouetteMaterial = uiRefs.ProgressionSilhouetteMaterial;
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

            if (InputManager.Instance != null)
            {
                InputManager.Instance.onToggleProgressionUI += TogglePanel;
            }

            if (progressionManager != null)
            {
                progressionManager.OnMilestoneProgressUpdated += HandleMilestoneProgressUpdated;
                progressionManager.OnMilestoneCompleted += HandleMilestoneCompleted;
                if (progressionManager is ProgressionManager pManager)
                {
                    pManager.OnProgressionDataLoaded += HandleProgressionDataLoaded;
                }
            }

            currentPage = 0;
            RefreshUI(selectFirst: true);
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
            UnsubscribeSlots();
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
                    SubscribeSlot(existing[i]);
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
                SubscribeSlot(newSlot);
                pageSlots.Add(newSlot);
            }
        }

        private void SubscribeSlot(MilestoneSlotUI slot)
        {
            if (slot == null) return;
            slot.PointerEntered += HandleSlotPointerEntered;
            slot.StateChanged += HandleSlotStateChanged;
        }

        private void UnsubscribeSlots()
        {
            for (int i = 0; i < pageSlots.Count; i++)
            {
                if (pageSlots[i] == null) continue;
                pageSlots[i].PointerEntered -= HandleSlotPointerEntered;
                pageSlots[i].StateChanged -= HandleSlotStateChanged;
            }
        }

        private void HandleSlotPointerEntered(MilestoneSlotUI slot)
        {
            SelectSlot(slot);
        }

        private void HandleSlotStateChanged(MilestoneSlotUI slot)
        {
            if (slot != null && slot == selectedSlot)
            {
                RefreshDetailView();
            }
        }

        private void OnDestroy()
        {
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }

            UnsubscribeSlots();
            selectedSlot = null;

            if (InputManager.Instance != null)
            {
                InputManager.Instance.onToggleProgressionUI -= TogglePanel;
            }

            if (progressionManager != null)
            {
                progressionManager.OnMilestoneProgressUpdated -= HandleMilestoneProgressUpdated;
                progressionManager.OnMilestoneCompleted -= HandleMilestoneCompleted;
                if (progressionManager is ProgressionManager pManager)
                {
                    pManager.OnProgressionDataLoaded -= HandleProgressionDataLoaded;
                }
            }
        }

        private void OnLocaleChanged(Locale _)
        {
            if (this == null) return;
            RefreshHeaderTexts();
            RefreshSlotTexts();
            RefreshDetailView();
        }

        private void OnTemporaryLanguageChanged()
        {
            if (this == null) return;
            RefreshHeaderTexts();
            RefreshSlotTexts();
            RefreshDetailView();
        }

        private void RefreshSlotTexts()
        {
            for (int i = 0; i < pageSlots.Count; i++)
            {
                if (pageSlots[i] != null)
                {
                    pageSlots[i].RefreshTexts();
                }
            }
        }

        private void HandleMilestoneProgressUpdated(string milestoneId, int _, int __)
        {
            if (this == null) return;
            if (selectedSlot != null &&
                selectedSlot.MilestoneData != null &&
                selectedSlot.MilestoneData.milestoneID == milestoneId)
            {
                RefreshDetailView();
            }
        }

        private void HandleMilestoneCompleted(string _)
        {
            if (this == null) return;
            RefreshHeaderTexts();
            RefreshDetailView();
        }

        private void HandleProgressionDataLoaded()
        {
            if (this == null) return;
            RefreshUI(selectFirst: selectedSlot == null || selectedSlot.MilestoneData == null);
        }

        public void GoToPreviousPage()
        {
            if (currentPage <= 0) return;
            currentPage--;
            RefreshPage(selectFirst: true);
        }

        public void GoToNextPage()
        {
            if (currentPage + 1 >= TotalPages) return;
            currentPage++;
            RefreshPage(selectFirst: true);
        }

        public void SetPage(int pageIndex)
        {
            int clamped = Mathf.Clamp(pageIndex, 0, TotalPages - 1);
            currentPage = clamped;
            RefreshPage(selectFirst: true);
        }

        public void SelectSlot(MilestoneSlotUI slot)
        {
            if (slot == null || slot.MilestoneData == null || !slot.gameObject.activeSelf)
            {
                return;
            }

            selectedSlot = slot;
            for (int i = 0; i < pageSlots.Count; i++)
            {
                if (pageSlots[i] != null)
                {
                    pageSlots[i].SetSelected(pageSlots[i] == selectedSlot);
                }
            }

            RefreshDetailView();
        }

        public void SelectSlotIndex(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= pageSlots.Count) return;
            SelectSlot(pageSlots[slotIndex]);
        }

        private void SelectFirstActiveSlot()
        {
            MilestoneSlotUI first = null;
            for (int i = 0; i < pageSlots.Count; i++)
            {
                MilestoneSlotUI slot = pageSlots[i];
                if (slot != null && slot.gameObject.activeSelf && slot.MilestoneData != null)
                {
                    first = slot;
                    break;
                }
            }

            selectedSlot = first;
            for (int i = 0; i < pageSlots.Count; i++)
            {
                if (pageSlots[i] != null)
                {
                    pageSlots[i].SetSelected(pageSlots[i] == selectedSlot);
                }
            }

            RefreshDetailView();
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

                countText.text = $"{completed} / {total}";
            }
        }

        private void RefreshDetailView()
        {
            if (detailView == null) return;

            if (selectedSlot == null || selectedSlot.MilestoneData == null)
            {
                detailView.Clear();
                return;
            }

            MilestoneData data = selectedSlot.MilestoneData;
            int target = Mathf.Max(1, data.targetValue);
            bool completed = false;
            int current = 0;
            if (progressionManager != null)
            {
                completed = progressionManager.IsMilestoneCompleted(data.milestoneID);
                int raw = progressionManager.GetCurrentProgress(data.milestoneID);
                current = (completed || raw < 0) ? target : Mathf.Clamp(raw, 0, target);
            }

            detailView.Show(data, completed, current, target, silhouetteMaterial);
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
            RefreshUI(selectFirst: true);
        }

        public override void Close()
        {
            base.Close();
        }

        protected override void OnPanelStateChanged(bool isOpen)
        {
            if (mainPanel != null)
            {
                mainPanel.SetActive(isOpen);
            }
        }

        private void RefreshUI(bool selectFirst)
        {
            currentPage = Mathf.Clamp(currentPage, 0, TotalPages - 1);
            RefreshHeaderTexts();
            RefreshPage(selectFirst);
        }

        private void RefreshPage(bool selectFirst)
        {
            int startIndex = currentPage * ItemsPerPage;
            for (int i = 0; i < pageSlots.Count; i++)
            {
                int dataIndex = startIndex + i;
                MilestoneData data = dataIndex < allMilestones.Count ? allMilestones[dataIndex] : null;
                pageSlots[i].Bind(data, progressionManager);
            }

            if (selectFirst || selectedSlot == null || !selectedSlot.gameObject.activeSelf || selectedSlot.MilestoneData == null)
            {
                SelectFirstActiveSlot();
            }
            else
            {
                SelectSlot(selectedSlot);
            }
        }
    }
}

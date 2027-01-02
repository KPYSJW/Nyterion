using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.Data.ScriptableObjects.Skill;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Nytherion.Core.Enums;
using Nytherion.UI.Components;
using TMPro;

namespace Nytherion.UI.Skill
{
    /// <summary>
    /// 스킬 UI 전체를 제어하며, UI 슬롯과 게임 데이터 매니저를 동기화하는 클래스
    /// </summary>
    public class SkillUIController : UIPanelBase, IInitializable
    {
        public const float StorageSlotSize = 120f;
        public const float StorageSlotSpacing = 18f;
        public const float EquipSlotSize = 174f;
        public const int StorageColumns = 4;
        public const int StorageRows = 4;
        public const int StorageSlotsPerPage = StorageColumns * StorageRows;
        private const float DisabledButtonAlpha = 0.45f;
        private const float ScrollStepThreshold = 1f;
        private const float ScrollAccumulationResetSeconds = 0.25f;

        protected override bool UsesBookOpenSound => true;
        [Header("Toggle Settings")]
        [Tooltip("스킬 UI 전체를 담고 있는 패널 오브젝트")]
        [SerializeField] private GameObject uiPanel;

        [Header("UI References")]
        // ... (이하 동일) ...
        [Tooltip("장착된 스킬을 표시할 UI 슬롯 배열")]
        [SerializeField] private SkillSlotUI[] equipSlots;

        [Tooltip("보유 중인 스킬 목록이 생성될 부모 Transform")]
        [SerializeField] private Transform storageContent;

        [Tooltip("스킬 슬롯 UI 프리팹")]
        [SerializeField] private GameObject slotPrefab;

        [Tooltip("보관함에 생성할 최대 슬롯 개수")]
        [SerializeField] private int maxStorageSlots = 20;

        private Button previousPageButton;
        private Button nextPageButton;
        private TMP_Text pageText;
        private Button storageSortButton;
        private int storagePage;
        private int storagePageCount = 1;
        private float storageScrollAccumulator;
        private float lastStorageScrollTime = float.NegativeInfinity;
        private SkillStorageScrollRelay storageAreaScrollRelay;
        private SkillStorageScrollRelay storageContentScrollRelay;


        private InputManager inputManager;
        private SkillDataManager skillDataManager;
        private PlayerSkillManager playerSkillManager;
        private SaveLoadManager saveLoadManager;
        private IProgressionManager progressionManager;
        private bool isInitialized;
        public bool IsInitialized => isInitialized;

        [SerializeField] private SkillTooltip skillTooltipPrefab;
        [SerializeField] private SkillCooldownHUD cooldownHUDPrefab;
        private SkillCooldownHUD cooldownHUD;
        private SkillTooltip skillTooltip;
        private bool ownsSkillTooltip;
        private SkillSlotUI[] storageSlots;

        [Tooltip("스킬 보관함 영역 (드롭 이벤트를 처리하기 위한 참조)")]
        [SerializeField] private SkillStorageArea storageDropArea;


        /// <summary>
        /// VContainer를 통해 필요한 매니저와 UI 참조를 주입받아 초기화
        /// </summary>
        [Inject]
        public void Construct(
            SkillDataManager skillDataManager,
            PlayerSkillManager playerSkillManager,
            SaveLoadManager saveLoadManager,
            InputManager inputManager,
            IProgressionManager progressionManager,
            GameSceneUIRefs uiRefs
            )
        {
            this.skillDataManager = skillDataManager;
            this.playerSkillManager = playerSkillManager;
            this.saveLoadManager = saveLoadManager;
            this.inputManager = inputManager;
            this.progressionManager = progressionManager;
            this.uiPanel = uiRefs.SkillMainPanel;
            this.storageDropArea = uiRefs.storageDropArea;
            this.storageContent = uiRefs.storageContent;
            this.equipSlots = uiRefs.equipSlots;
            previousPageButton = uiRefs.SkillPreviousPageButton;
            nextPageButton = uiRefs.SkillNextPageButton;
            pageText = uiRefs.SkillPageText;
            storageSortButton = uiRefs.SkillStorageSortButton;
            if (cooldownHUD == null && cooldownHUDPrefab != null)
            {
                cooldownHUD = Instantiate(cooldownHUDPrefab);
                cooldownHUD.Bind(playerSkillManager, uiRefs.QuickSlots);
            }
            skillTooltip = uiRefs.SkillTooltip;
            if (skillTooltip == null && skillTooltipPrefab != null && uiPanel != null)
            {
                Canvas rootCanvas = uiPanel.GetComponentInParent<Canvas>().rootCanvas;
                skillTooltip = Instantiate(skillTooltipPrefab, rootCanvas.transform, false);
                ownsSkillTooltip = true;
            }
            if (skillTooltip != null) skillTooltip.BindPlayer(playerSkillManager.GetComponent<PlayerManager>());

            // --- UIPanelBase 연동을 위한 설정 추가 ---
            if (uiPanel != null)
            {
                // 자신 또는 부모(SkillRoot)에게서 CanvasGroup을 찾습니다.
                this.controlledCanvasGroup = uiPanel.GetComponentInParent<CanvasGroup>();

                // 중첩 Canvas의 슬롯도 마우스 이벤트를 받을 수 있도록 해당 Canvas에 레이캐스터를 보장한다.
                Canvas skillCanvas = uiPanel.GetComponentInParent<Canvas>();
                if (skillCanvas != null && skillCanvas.GetComponent<GraphicRaycaster>() == null)
                {
                    skillCanvas.gameObject.AddComponent<GraphicRaycaster>();
                }
            }
            // --------------------------------------
        }

        protected override void Awake()
        {
            // UIPanelBase의 초기화 로직 수행
            base.Awake();
        }

        private void Start()
        {
            Initialize();
        }

        public void Initialize()
        {
            if (isInitialized) return;
            isInitialized = true;
            // 보관함 슬롯 UI 객체들을 미리 생성
            InitializeStorageSlots();
            if (previousPageButton != null) previousPageButton.onClick.AddListener(ShowPreviousStoragePage);
            if (nextPageButton != null) nextPageButton.onClick.AddListener(ShowNextStoragePage);
            if (storageSortButton != null) storageSortButton.onClick.AddListener(SortStorage);

            // 장착 슬롯에 상호작용 이벤트 등록
            foreach (var slot in equipSlots)
            {
                slot.BindUIAudio(audioManager);
                slot.OnDoubleClick += HandleQuickTransfer;
                slot.OnRightClick += HandleQuickTransfer;
                slot.OnDropSkill += HandleDrop;
            }

            // 시작 시 UI 패널 숨김 처리 (UIPanelBase가 이미 처리함)
            /* 기존 방식 주석 처리
            if (uiPanel != null) uiPanel.SetActive(false);
            */

            // 데이터 변경 시 UI 동기화하도록 이벤트 구독
            if (skillDataManager != null)
            {
                skillDataManager.OnSkillDataChanged += HandleSkillDataChanged;
                HandleSkillDataChanged();
            }

            // 특정 영역에 드롭 시 보관함으로 이동시키는 이벤트 구독
            if (storageDropArea != null) storageDropArea.OnDropToStorage += HandleDropToStorageBackground;
            BindStorageScrollRelays();

            // 단축키 입력을 통한 UI 토글 이벤트 구독
            if (inputManager != null) inputManager.onToggleSkillUI += ToggleUI;

            // 새 스킬 해금 이벤트 구독
            if (progressionManager != null) progressionManager.OnSkillUnlocked += HandleSkillUnlocked;

        }
        private void OnDestroy()
        {
            if (previousPageButton != null) previousPageButton.onClick.RemoveListener(ShowPreviousStoragePage);
            if (nextPageButton != null) nextPageButton.onClick.RemoveListener(ShowNextStoragePage);
            if (storageSortButton != null) storageSortButton.onClick.RemoveListener(SortStorage);
            if (ownsSkillTooltip && skillTooltip != null) Destroy(skillTooltip.gameObject);
            if (cooldownHUD != null) Destroy(cooldownHUD.gameObject);
            // 메모리 누수 방지를 위해 객체 파괴 시 모든 이벤트 구독 해제
            if (skillDataManager != null) skillDataManager.OnSkillDataChanged -= HandleSkillDataChanged;
            if (inputManager != null) inputManager.onToggleSkillUI -= ToggleUI;
            if (progressionManager != null) progressionManager.OnSkillUnlocked -= HandleSkillUnlocked;
            if (equipSlots != null)
            {
                foreach (var slot in equipSlots) UnbindSlot(slot);
            }
            if (storageSlots != null)
            {
                foreach (var slot in storageSlots) UnbindSlot(slot);
            }
            if (storageDropArea != null) storageDropArea.OnDropToStorage -= HandleDropToStorageBackground;
            if (storageAreaScrollRelay != null) storageAreaScrollRelay.Bind(null);
            if (storageContentScrollRelay != null) storageContentScrollRelay.Bind(null);
        }

        private void UnbindSlot(SkillSlotUI slot)
        {
            if (slot == null) return;
            slot.OnDoubleClick -= HandleQuickTransfer;
            slot.OnRightClick -= HandleQuickTransfer;
            slot.OnDropSkill -= HandleDrop;
        }

        /// <summary>
        /// 스킬 UI 패널의 활성화 상태를 켜거나 끈다.
        /// </summary>
        public void ToggleUI()
        {
            /* 기존 방식 주석 처리
            bool isActive = !uiPanel.activeSelf;
            uiPanel.SetActive(isActive);

            if (isActive)
            {
                // UI가 열릴 때 최신 데이터로 동기화
                SyncUIFromData();
            }
            else
            {
                // UI가 닫힐 때 켜져있을 수 있는 툴팁 강제로 숨김
                if (TooltipPanel.Instance != null)
                {
                    TooltipPanel.Instance.HideTooltip();
                }
            }
            */

            // UIPanelBase의 Toggle 시스템 사용
            Toggle();
        }

        public override void Open(bool closeOthers = true)
        {
            base.Open(closeOthers);
            ResetStorageScrollAccumulator();
            // UI가 열릴 때 최신 데이터로 동기화
            SyncUIFromData();
        }

        public override void Close()
        {
            ResetStorageScrollAccumulator();
            // CanvasGroup으로 창을 숨길 때도 드래그 아이콘을 슬롯으로 복귀시킨다.
            if (equipSlots != null)
            {
                foreach (var slot in equipSlots) slot?.CancelDrag();
            }
            if (storageSlots != null)
            {
                foreach (var slot in storageSlots) slot?.CancelDrag();
            }
            base.Close();
            // UI가 닫힐 때 켜져있을 수 있는 툴팁 강제로 숨김
            skillTooltip?.Hide();
        }

        /// <summary>
        /// 설정된 개수와 실제 보관함 크기에 맞춰 슬롯 프리팹을 생성하고 이벤트를 할당
        /// </summary>
        private void InitializeStorageSlots()
        {
            GridLayoutGroup layout = storageContent.GetComponent<GridLayoutGroup>();
            if (layout != null)
            {
                layout.cellSize = Vector2.one * StorageSlotSize;
                layout.spacing = Vector2.one * StorageSlotSpacing;
                layout.padding = new RectOffset(0, 0, 0, 0);
                layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                layout.constraintCount = StorageColumns;
            }
            EnsureStorageSlots(Mathf.Max(maxStorageSlots, skillDataManager.storageSkills.Length));
        }

        private void EnsureStorageSlots(int requiredSlots)
        {
            requiredSlots = Mathf.Max(StorageSlotsPerPage,
                Mathf.CeilToInt(requiredSlots / (float)StorageSlotsPerPage) * StorageSlotsPerPage);
            int currentCount = storageSlots?.Length ?? 0;
            if (requiredSlots <= currentCount) return;

            System.Array.Resize(ref storageSlots, requiredSlots);
            for (int i = currentCount; i < requiredSlots; i++)
            {
                GameObject go = Instantiate(slotPrefab, storageContent);
                SkillSlotUI newSlot = go.GetComponent<SkillSlotUI>();

                newSlot.slotType = SkillSlotType.Storage;
                newSlot.slotIndex = i;

                newSlot.Setup(null, skillDataManager, skillTooltip);
                newSlot.BindUIAudio(audioManager);

                // 상호작용 이벤트 등록 
                newSlot.OnDoubleClick += HandleQuickTransfer;
                newSlot.OnRightClick += HandleQuickTransfer;
                newSlot.OnDropSkill += HandleDrop;

                storageSlots[i] = newSlot;
            }
        }

        /// <summary>
        /// SkillDataManager가 가지고 있는 데이터를 읽어와서 UI 슬롯에 반영
        /// </summary>
        public void SyncUIFromData()
        {
            if (skillDataManager == null) return;
            if (storageSlots == null || equipSlots == null || storageContent == null) return;

            EnsureStorageSlots(skillDataManager.storageSkills.Length);

            // 장착 슬롯 갱신
            int equipCount = 0;
            for (int i = 0; i < equipSlots.Length; i++)
            {
                if (equipSlots[i] == null) continue;
                equipSlots[i].Setup(skillDataManager.equippedSkills[i], skillDataManager, skillTooltip);
                if (skillDataManager.equippedSkills[i] != null) equipCount++;
            }

            // 보관함 슬롯 갱신
            int storageCount = 0;
            for (int i = 0; i < storageSlots.Length; i++)
            {
                if (storageSlots[i] == null) continue;
                if (i < skillDataManager.storageSkills.Length)
                {
                    storageSlots[i].Setup(skillDataManager.storageSkills[i], skillDataManager, skillTooltip);
                    if (skillDataManager.storageSkills[i] != null) storageCount++;
                }
                else storageSlots[i].Setup(null, skillDataManager, skillTooltip);
            }
            UpdateStoragePagination();
        }

        private void ShowPreviousStoragePage() => ChangeStoragePage(-1);
        private void ShowNextStoragePage() => ChangeStoragePage(1);

        private void BindStorageScrollRelays()
        {
            if (storageDropArea != null)
            {
                if (!storageDropArea.TryGetComponent(out storageAreaScrollRelay))
                {
                    storageAreaScrollRelay = storageDropArea.gameObject.AddComponent<SkillStorageScrollRelay>();
                }
                storageAreaScrollRelay.Bind(HandleStorageScrollDelta);
            }

            if (storageContent != null && (storageDropArea == null || storageContent.gameObject != storageDropArea.gameObject))
            {
                if (!storageContent.TryGetComponent(out storageContentScrollRelay))
                {
                    storageContentScrollRelay = storageContent.gameObject.AddComponent<SkillStorageScrollRelay>();
                }
                storageContentScrollRelay.Bind(HandleStorageScrollDelta);
            }
        }

        private void ResetStorageScrollAccumulator()
        {
            storageScrollAccumulator = 0f;
            lastStorageScrollTime = float.NegativeInfinity;
        }

        private bool IsAnySlotDragging()
        {
            if (equipSlots != null)
            {
                for (int i = 0; i < equipSlots.Length; i++)
                {
                    if (equipSlots[i] != null && equipSlots[i].IsDragging) return true;
                }
            }

            if (storageSlots != null)
            {
                for (int i = 0; i < storageSlots.Length; i++)
                {
                    if (storageSlots[i] != null && storageSlots[i].IsDragging) return true;
                }
            }

            return false;
        }

        /// <summary>
        /// 보관함 영역(칸 위 포함)에서 마우스 휠 입력을 누적해 한 칸에 한 쪽만 넘긴다.
        /// 고해상도 휠(4K~8K 폴링레이트)의 작은 입력을 누적하고 방향 전환·시간 경과·끌기 시 초기화한다.
        /// </summary>
        public void HandleStorageScrollDelta(float scrollDeltaY)
        {
            if (!IsOpen || Mathf.Approximately(scrollDeltaY, 0f))
            {
                return;
            }

            if (IsAnySlotDragging())
            {
                ResetStorageScrollAccumulator();
                return;
            }

            float now = Time.unscaledTime;
            if (now - lastStorageScrollTime > ScrollAccumulationResetSeconds ||
                (!Mathf.Approximately(storageScrollAccumulator, 0f) &&
                 Mathf.Sign(scrollDeltaY) != Mathf.Sign(storageScrollAccumulator)))
            {
                storageScrollAccumulator = 0f;
            }

            lastStorageScrollTime = now;
            storageScrollAccumulator += scrollDeltaY;

            if (Mathf.Abs(storageScrollAccumulator) < ScrollStepThreshold - 0.0001f)
            {
                return;
            }

            // 휠 위(+y) = 이전 페이지(-1), 휠 아래(-y) = 다음 페이지(+1)
            int direction = storageScrollAccumulator > 0f ? -1 : 1;
            storageScrollAccumulator = 0f;
            ChangeStoragePage(direction);
        }

        public void SortStorage()
        {
            if (skillDataManager == null) return;
            if (equipSlots != null)
                foreach (var slot in equipSlots) slot?.CancelDrag();
            if (storageSlots != null)
                foreach (var slot in storageSlots) slot?.CancelDrag();
            skillTooltip?.Hide();
            storagePage = 0;
            skillDataManager.SortStorageSkills();
            saveLoadManager?.SaveGame();
            PlayUISound(UISoundType.Click);
        }

        public void ChangeStoragePage(int direction)
        {
            int nextPage = Mathf.Clamp(storagePage + direction, 0, storagePageCount - 1);
            if (nextPage == storagePage) return;
            // 페이지 전환 전에 캔버스로 옮긴 드래그 아이콘과 툴팁을 정리한다.
            if (equipSlots != null)
                foreach (var slot in equipSlots) slot?.CancelDrag();
            if (storageSlots != null)
                foreach (var slot in storageSlots) slot?.CancelDrag();
            skillTooltip?.Hide();
            storagePage = nextPage;
            UpdateStoragePagination();
            PlayUISound(UISoundType.Click);
        }

        private void UpdateStoragePagination()
        {
            if (storageSlots == null) return;
            int occupiedRange = 0;
            int occupiedCount = 0;
            for (int i = 0; i < storageSlots.Length; i++)
            {
                if (storageSlots[i].GetSkill() == null) continue;
                occupiedRange = i + 1;
                occupiedCount++;
            }
            SetButtonInteractable(storageSortButton, occupiedCount > 1);

            storagePageCount = Mathf.Max(1, Mathf.CeilToInt(occupiedRange / (float)StorageSlotsPerPage));
            storagePage = Mathf.Clamp(storagePage, 0, storagePageCount - 1);
            int firstIndex = storagePage * StorageSlotsPerPage;
            for (int i = 0; i < storageSlots.Length; i++)
                storageSlots[i].gameObject.SetActive(i >= firstIndex && i < firstIndex + StorageSlotsPerPage);

            if (previousPageButton != null)
            {
                previousPageButton.gameObject.SetActive(true);
                SetButtonInteractable(previousPageButton, storagePage > 0);
            }
            if (nextPageButton != null)
            {
                nextPageButton.gameObject.SetActive(true);
                SetButtonInteractable(nextPageButton, storagePage + 1 < storagePageCount);
            }
            if (pageText != null)
            {
                pageText.gameObject.SetActive(true);
                pageText.text = $"{storagePage + 1} / {storagePageCount}";
            }
        }

        private static void SetButtonInteractable(Button button, bool interactable)
        {
            if (button == null) return;
            button.interactable = interactable;
            if (button.targetGraphic != null)
            {
                button.targetGraphic.color = new Color(1f, 1f, 1f, interactable ? 1f : DisabledButtonAlpha);
            }
        }

        private void HandleSkillDataChanged()
        {
            if (skillDataManager == null) return;
            if (playerSkillManager != null) playerSkillManager.SetEquippedSkills(skillDataManager.equippedSkills);
            SyncUIFromData();
        }

        private bool IsEquipped(SkillData skillToCheck)
        {
            if (skillToCheck == null) return false;
            foreach (var equippedSkill in skillDataManager.equippedSkills)
            {
                if (equippedSkill == skillToCheck) return true;
            }
            return false;
        }

        /// <summary>
        /// 슬롯을 우클릭하거나 더블 클릭했을 때 빈 슬롯으로 장착하거나 해제
        /// </summary>
        /// <param name="clickedSlot"></param>
        private void HandleQuickTransfer(SkillSlotUI clickedSlot)
        {
            // 보관함의 스킬을 더블 클릭 => 비어있는 장착 슬롯으로 이동
            if (clickedSlot.slotType == SkillSlotType.Storage && clickedSlot.GetSkill() != null)
            {
                SkillSlotUI target = GetAvailableEquipSlot();
                SwapSkills(clickedSlot, target);
            }
            // 장착된 스킬을 더블 클릭 => 비어있는 보관함 슬롯으로 이동
            else if (clickedSlot.slotType == SkillSlotType.Equipped && clickedSlot.GetSkill() != null)
            {
                SkillSlotUI emptyStorageSlot = GetAvailableStorageSlot();
                if (emptyStorageSlot != null) SwapSkills(clickedSlot, emptyStorageSlot);
            }
        }

        /// <summary>
        /// 특정 슬롯에서 다른 슬롯으로 드래그 앤 드롭했을 때 스킬 위치를 교환합니다
        /// </summary>
        private void HandleDrop(SkillSlotUI fromSlot, SkillSlotUI toSlot)
        {
            SwapSkills(fromSlot, toSlot);
        }

        /// <summary>
        /// 장착된 스킬을 보관함 빈 배경 영역으로 드롭했을 때 해제하는 기능을 처리
        /// </summary>
        private void HandleDropToStorageBackground(SkillSlotUI draggedEquipSlot)
        {
            SkillSlotUI emptyStorageSlot = GetAvailableStorageSlot();

            if (emptyStorageSlot != null)
            {
                SwapSkills(draggedEquipSlot, emptyStorageSlot);
            }
        }

        /// <summary>
        /// 두 UI 슬롯간의 스킬 데이터를 교환하고 시스템에 변경 사항을 반영
        /// </summary>
        private void SwapSkills(SkillSlotUI slotA, SkillSlotUI slotB)
        {
            if (slotA == null || slotB == null)
            {
                PlayUISound(UISoundType.Error);
                return;
            }
            if (slotA == slotB) return;

            slotA.CancelDrag();
            slotB.CancelDrag();

            SkillData skillA = slotA.GetSkill();
            SkillData skillB = slotB.GetSkill();

            // 데이터 맞교환
            slotA.Setup(skillB, skillDataManager, skillTooltip);
            slotB.Setup(skillA, skillDataManager, skillTooltip);

            // 교환 후 변경된 상태를 매니저에 전달 및 저장
            UpdatePlayerSkills();
            SyncUIFromData();
            PlayUISound(UISoundType.Place);
        }

        /// <summary>
        /// Q, E, R 순서로 비어있는 장착 슬롯을 반환. 모두 장착 중이면 이동하지 않는다.
        /// </summary>
        /// <returns></returns>
        private SkillSlotUI GetAvailableEquipSlot()
        {
            foreach (var slot in equipSlots)
            {
                if (slot.GetSkill() == null) return slot;
            }
            return null;
        }

        /// <summary>
        ///  비어있는 보관함 슬롯을 찾아서 반환. 가득 찼다면 null 반환
        /// </summary>
        private SkillSlotUI GetAvailableStorageSlot()
        {
            foreach (var slot in storageSlots)
            {
                if (slot.GetSkill() == null) return slot;
            }
            return null;
        }

        /// <summary>
        /// 외부에서 스킬이 해금되었을 때 호출 되어 데이터를 추가하고 저장
        /// </summary>
        private void HandleSkillUnlocked(SkillData newSkillData)
        {
            if (newSkillData != null)
            {
                if (skillDataManager != null)
                {
                    // 데이터 매니저에 스킬 추가
                    skillDataManager.AcquireSkill(newSkillData);

                    // 획득 직후 자동 저장
                    if (saveLoadManager != null)
                    {
                        saveLoadManager.SaveGame();
                    }
                }
            }
            else
            {
                Debug.LogError($"[UI] 해금된 SkillData가 null입니다.");
            }
        }

        /// <summary>
        /// UI 상의 슬롯 배치 상태를 긁어모아 SkillDataManager와 PlayerSkillManager에 동기화시키고 저장
        /// </summary>
        private void UpdatePlayerSkills()
        {
            // UI 배열에서 장착 스킬 데이터 수집
            SkillData[] currentEquipped = new SkillData[equipSlots.Length];
            for (int i = 0; i < equipSlots.Length; i++)
            {
                currentEquipped[i] = equipSlots[i].GetSkill();
            }

            // UI 배열에서 보관함 스킬 데이터 수집 (비어있는 중간 슬롯을 압축하여 모은다)
            SkillData[] currentStorage = new SkillData[storageSlots.Length];
            int storageIndex = 0;

            for (int i = 0; i < storageSlots.Length; i++)
            {
                SkillData skill = storageSlots[i].GetSkill();
                if (skill != null)
                {
                    currentStorage[storageIndex] = skill;
                    storageIndex++;
                }
            }

            // 수집한 상태를 데이터 매니저에 적용
            if (skillDataManager != null)
            {
                skillDataManager.UpdateSkills(currentEquipped, currentStorage);
            }

            // 변경된 최종 상태를 디스크에 세이브
            if (saveLoadManager != null)
            {
                saveLoadManager.SaveGame();
            }
        }
    }
}

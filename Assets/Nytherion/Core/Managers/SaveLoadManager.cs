using UnityEngine;
using Nytherion.Services;
using Nytherion.Core.Data;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Enums;
using System.Collections;
using Nytherion.UI.Inventory;
using System.Collections.Generic;
using VContainer;
using Nytherion.Core.Systems;
using Nytherion.UI.Skill;
using System.Threading.Tasks;

namespace Nytherion.Core.Managers
{
    public class SaveLoadManager : BaseManager
    {
        private JsonSaveService saveService;
        private SaveData saveData;
        private bool isLoadingData = false;
        private bool hasLoadedData = false;

        private bool isInitializationComplete = false;

        private List<ISaveable> saveableEntities = new List<ISaveable>();

        // 자동 저장 관련
        private float autoSaveInterval = 30f; // 30초마다 자동 저장
        private float lastSaveTime = 0f;

        private bool preventAutoSave = false;
        private const float SAVE_COOLDOWN = 1f; // 저장 간 최소 간격
        private bool isSaveBlocked = false;
        private float lastAutoSaveAttemptTime = float.NegativeInfinity;
        private bool deferredSaveRequested;
        private float firstDeferredSaveRequestTime;
        private float lastDeferredSaveRequestTime;
        private float lastDeferredSaveAttemptTime = float.NegativeInfinity;
        private Task<bool> pendingSave;

        public bool IsSaveBlocked => isSaveBlocked;
        public bool HasLoadedData => hasLoadedData;
        public string LastError { get; private set; }
        public SaveLoadStatus LastLoadStatus { get; private set; } = SaveLoadStatus.Missing;

        private void CollectSaveableEntities()
        {
            saveableEntities.Clear();

            if (DataLifetimeScope.Instance != null && DataLifetimeScope.Instance.Container != null)
            {
                var container = DataLifetimeScope.Instance.Container;

                if (container.TryResolve<CurrencyDataManager>(out var currencyManager))
                {
                    saveableEntities.Add(currencyManager);
                }

                if (container.TryResolve<InventoryDataManager>(out var inventoryManager))
                {
                    saveableEntities.Add(inventoryManager);
                }

                if (container.TryResolve<RelicManager>(out var relicManager))
                {
                    saveableEntities.Add(relicManager);
                }

                if (container.TryResolve<EquipmentDataManager>(out var equipmentManager))
                {
                    saveableEntities.Add(equipmentManager);
                }

                if (container.TryResolve<ShopManager>(out var shopManager))
                {
                    saveableEntities.Add(shopManager);
                }
                if (container.TryResolve<SkillDataManager>(out var skillDataManager))
                {
                    saveableEntities.Add(skillDataManager);
                }
                if (container.TryResolve<IProgressionManager>(out var progressionManager))
                {
                    if (progressionManager is ISaveable saveableProgression)
                    {
                        saveableEntities.Add(saveableProgression);
                    }
                }
            }
            else
            {
                Debug.LogWarning("[SaveLoadManager] DataLifetimeScope.Instance 또는 Container가 null입니다.");
            }

            CollectGameSceneISaveableEntities();

        }

        private void CollectGameSceneISaveableEntities()
        {
            var dungeon = FindObjectOfType<Nytherion.GamePlay.Dungeon.DungeonManager>();
            if (dungeon != null) saveableEntities.Add(dungeon);
            var player = FindObjectOfType<PlayerManager>();
            if (player != null) saveableEntities.Add(player);
            string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            var gameSceneScope = FindObjectOfType<GameSceneLifetimeScope>();
            if (gameSceneScope != null && gameSceneScope.Container != null)
            {
                var gameContainer = gameSceneScope.Container;

                try
                {
                    if (gameContainer.TryResolve<QuickSlotManager>(out var quickSlotManager))
                    {
                        if (!saveableEntities.Contains(quickSlotManager))
                        {
                            saveableEntities.Add(quickSlotManager);
                        }
                    }
                    else
                    {
                        Debug.LogWarning("[SaveLoadManager] GameSceneLifetimeScope에서 QuickSlotManager를 찾지 못했습니다");
                    }

                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[SaveLoadManager] GameScene ISaveable 수집 중 오류: {e.Message}");
                }
            }
            else if (currentSceneName == "GameScene")
            {
                var quickSlotManagerInScene = FindObjectOfType<QuickSlotManager>();
                if (quickSlotManagerInScene != null)
                {
                    if (!saveableEntities.Contains(quickSlotManagerInScene))
                    {
                        saveableEntities.Add(quickSlotManagerInScene);
                        Debug.Log("[SaveLoadManager] 직접 탐색으로 QuickSlotManager를 찾아 추가했습니다");
                    }
                }
            }
        }

        protected override void Awake()
        {
            base.Awake();
            saveService = new JsonSaveService();
        }

        protected override void OnInitializeInternal()
        {
            preventAutoSave = true;

            CollectSaveableEntities();
            StartCoroutine(DelayedLoadCoroutine());
        }

        private void Update()
        {
            CompletePendingSave(false);
            if (!isInitializationComplete || preventAutoSave || isSaveBlocked) return;

            if (deferredSaveRequested && pendingSave == null && !isLoadingData && hasLoadedData &&
                Time.unscaledTime >= GetDeferredSaveDueTime(firstDeferredSaveRequestTime,
                    lastDeferredSaveRequestTime, lastSaveTime, lastDeferredSaveAttemptTime))
                StartDeferredSave();

            // 실패 시 성공 시각을 갱신하지 않되, 매 프레임 파일 쓰기를 재시도하지 않습니다.
            if (hasLoadedData && !isLoadingData && Time.unscaledTime - lastSaveTime >= autoSaveInterval &&
                Time.unscaledTime - lastAutoSaveAttemptTime >= SAVE_COOLDOWN)
            {
                lastAutoSaveAttemptTime = Time.unscaledTime;
                RequestDeferredSave();
            }
        }

        private IEnumerator DelayedLoadCoroutine()
        {
            yield return null;

            string currentSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

            if (currentSceneName == "GameScene")
            {
                var gameSceneScope = FindObjectOfType<GameSceneLifetimeScope>();
                if (gameSceneScope != null && gameSceneScope.Container != null)
                {
                    if (GameManager.IsVerboseLogging()) Debug.Log("[SaveLoadManager] GameSceneLifetimeScope 초기화 확인됨, 로드 시작");
                }
                else
                {
                    if (GameManager.IsVerboseLogging()) Debug.Log("[SaveLoadManager] GameSceneLifetimeScope가 아직 준비되지 않았지만 로드 진행");
                }
            }
            else
            {
                if (GameManager.IsVerboseLogging()) Debug.Log($"[SaveLoadManager] 현재 씬({currentSceneName})에서는 GameSceneLifetimeScope를 찾지 않고 바로 로드 진행");
            }

            LoadGame();

            yield return new WaitForSecondsRealtime(2f);
            isInitializationComplete = true;
            preventAutoSave = false;
        }

        public void LoadGameIfNeeded()
        {
            if (!hasLoadedData)
            {
                LoadGame();
            }
        }

        internal System.Action OnSaveGameCalledForTest;

        public void SaveGame()
        {
            OnSaveGameCalledForTest?.Invoke();
            SaveGameInternal(false);
        }

        public void ForceSaveGame()
        {
            SaveGameInternal(true);
        }

        public void RequestDeferredSave()
        {
            if (isLoadingData || preventAutoSave || isSaveBlocked || !hasLoadedData) return;
            float now = Time.unscaledTime;
            if (!deferredSaveRequested) firstDeferredSaveRequestTime = now;
            lastDeferredSaveRequestTime = now;
            deferredSaveRequested = true;
        }

        public static float GetDeferredSaveDueTime(float firstRequest, float lastRequest,
            float lastSuccessfulSave, float lastAttempt)
        {
            // Wait for a short pickup burst, but do not postpone indefinitely during continuous looting.
            float due = Mathf.Min(firstRequest + 1f, lastRequest + 0.2f);
            return Mathf.Max(due, Mathf.Max(lastSuccessfulSave + SAVE_COOLDOWN, lastAttempt + SAVE_COOLDOWN));
        }

        private SaveData CaptureSaveSnapshot(out SaveData collected)
        {
            CollectSaveableEntities();
            if (saveableEntities == null || saveableEntities.Count == 0)
            {
                collected = null;
                return null;
            }
            // PopulateSaveData may clear lists or attach live progression state. Isolate both sides.
            collected = SaveSnapshotCopy.Copy(CurrentSaveData);
            foreach (ISaveable entity in saveableEntities)
                if (entity != null) entity.PopulateSaveData(collected);
            return SaveSnapshotCopy.Copy(collected);
        }

        private void StartDeferredSave()
        {
            if (Application.isEditor && !Application.isPlaying) return;
            lastDeferredSaveAttemptTime = Time.unscaledTime;
            try
            {
                SaveData snapshot = CaptureSaveSnapshot(out SaveData collected);
                if (snapshot == null) return;
                deferredSaveRequested = false;
                // Keep runtime checkpoints current; the worker receives a separate immutable graph.
                saveData = collected;
                JsonSaveService service = saveService;
                // The installed Unity JSON serializer marks ToJson/FromJson as ThreadSafe.
                // Only detached save DTOs are used here; scene/manager access stays on the main thread.
                pendingSave = Task.Run(() => service.Save(snapshot));
            }
            catch (System.Exception exception)
            {
                if (!deferredSaveRequested) firstDeferredSaveRequestTime = Time.unscaledTime;
                lastDeferredSaveRequestTime = Time.unscaledTime;
                deferredSaveRequested = true;
                LastError = exception.Message;
                Debug.LogError($"[SaveLoadManager] 지연 저장 준비 실패: {LastError}");
            }
        }

        private void CompletePendingSave(bool wait)
        {
            if (pendingSave == null || (!wait && !pendingSave.IsCompleted)) return;
            try
            {
                if (pendingSave.GetAwaiter().GetResult())
                {
                    lastSaveTime = Time.unscaledTime;
                    LastError = null;
                }
                else
                {
                    LastError = saveService.LastError;
                    if (!deferredSaveRequested) firstDeferredSaveRequestTime = Time.unscaledTime;
                    lastDeferredSaveRequestTime = Time.unscaledTime;
                    deferredSaveRequested = true;
                }
            }
            catch (System.Exception exception)
            {
                LastError = exception.Message;
                if (!deferredSaveRequested) firstDeferredSaveRequestTime = Time.unscaledTime;
                lastDeferredSaveRequestTime = Time.unscaledTime;
                deferredSaveRequested = true;
            }
            finally { pendingSave = null; }
        }

        private void SaveGameInternal(bool ignoreCooldown)
        {
            if (isLoadingData || preventAutoSave || isSaveBlocked || !hasLoadedData) return;
            CompletePendingSave(ignoreCooldown);
            if (!ignoreCooldown && (pendingSave != null || Time.unscaledTime - lastSaveTime < SAVE_COOLDOWN))
            {
                RequestDeferredSave();
                return;
            }
            if (Application.isEditor && !Application.isPlaying) return;

            try
            {
                // 씬 밖 퀵슬롯과 던전이 직접 기록한 맵을 보존하고, 수집 실패로 기존 상태를 훼손하지 않습니다.
                SaveData snapshot = CaptureSaveSnapshot(out SaveData collected);
                if (snapshot == null) return;

                if (saveService.Save(snapshot))
                {
                    saveData = collected;
                    deferredSaveRequested = false;
                    lastSaveTime = Time.unscaledTime;
                    LastError = null;
                }
                else
                {
                    LastError = saveService.LastError;
                }
            }
            catch (System.Exception exception)
            {
                LastError = exception.Message;
                Debug.LogError($"[SaveLoadManager] 저장 데이터 수집 실패. 기존 파일을 보존합니다: {LastError}");
            }
        }

        public void LoadGame()
        {
            if (hasLoadedData)
            {
                return;
            }

            LoadGameInternal();
        }

        public void ForceLoadGame()
        {
            LoadGameInternal();
        }

        private void LoadGameInternal()
        {
            if (isLoadingData) return;
            CompletePendingSave(true);
            deferredSaveRequested = false;
            CollectSaveableEntities();
            if (saveableEntities == null || saveableEntities.Count == 0)
            {
                Debug.LogWarning("[SaveLoadManager] LoadGame 실패 - ISaveable 엔티티가 없음");
                return;
            }

            bool previousPreventAutoSave = preventAutoSave;
            bool loadSucceeded = false;
            isLoadingData = true;
            preventAutoSave = true;
            try
            {
                SaveLoadResult result = saveService.LoadWithResult();
                LastLoadStatus = result.Status;
                if (!result.IsSuccess && result.Status != SaveLoadStatus.Missing)
                {
                    isSaveBlocked = true;
                    LastError = result.Error;
                    Debug.LogError($"[SaveLoadManager] 세이브 복구 실패. 기존 파일을 보호하기 위해 저장을 차단합니다: {LastError}");
                    return;
                }

                SaveData loadedData = result.Status == SaveLoadStatus.Missing ? new SaveData() : result.Data;
                // 적용 도중 예외가 발생한 부분 상태도 파일에 기록하지 않습니다.
                isSaveBlocked = true;
                if (!ApplyLoadedData(loadedData))
                {
                    hasLoadedData = false;
                    return;
                }

                saveData = loadedData;
                hasLoadedData = true;
                isSaveBlocked = false;
                LastError = null;
                loadSucceeded = true;
                if (result.Status == SaveLoadStatus.RecoveredBackup)
                    Debug.LogWarning("[SaveLoadManager] 정상 백업에서 세이브를 복구했습니다. 손상 원본은 다음 저장 시 별도 보관합니다.");
            }
            catch (System.Exception exception)
            {
                isSaveBlocked = true;
                LastError = exception.Message;
                Debug.LogError($"[SaveLoadManager] LoadGame 실패. 저장 파일을 보존합니다: {LastError}");
            }
            finally
            {
                isLoadingData = false;
                // 최초 초기화의 차단 상태와 실행 중 강제 로드의 해제 상태를 각각 복원합니다.
                preventAutoSave = previousPreventAutoSave;
            }

            if (loadSucceeded) StartCoroutine(NotifyUIAfterLoad());
        }

        private IEnumerator NotifyUIAfterLoad()
        {
            yield return null;

            var equipmentSlots = FindObjectsOfType<EquipmentSlotUI>();
            foreach (var slot in equipmentSlots)
            {
                slot.SendMessage("RefreshFromLoadedData", SendMessageOptions.DontRequireReceiver);
            }

            var skillUI = FindObjectOfType<SkillUIController>(); // (실제 클래스명으로 변경)
            if (skillUI != null)
            {
                skillUI.SyncUIFromData();
            }
        }

        private bool ApplyLoadedData(SaveData loadedData)
        {
            bool success = true;
            foreach (ISaveable entity in saveableEntities)
            {
                if (entity == null) continue;
                try
                {
                    entity.LoadFromSaveData(loadedData);
                }
                catch (System.Exception exception)
                {
                    success = false;
                    LastError = exception.Message;
                    Debug.LogError($"[SaveLoadManager] {entity.GetType().Name} 로드 중 오류. 저장을 차단합니다: {LastError}");
                }
            }
            return success;
        }

        private void OnApplicationQuit()
        {
            if (!isLoadingData && hasLoadedData)
            {
                ForceSaveGame();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && !isLoadingData && hasLoadedData)
            {
                ForceSaveGame();
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && !isLoadingData && hasLoadedData)
            {
                ForceSaveGame();
            }
        }

        protected override void OnDestroy()
        {
            // Finish already-captured file work without resolving managers while the scope is tearing down.
            CompletePendingSave(true);
            // 종료 저장은 OnApplicationQuit에서 처리한다. 스코프 파괴 중 Resolve하면
            // 이미 제거된 매니저가 다시 생성될 수 있으므로 여기서는 저장하지 않는다.
            base.OnDestroy();
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            // SaveLoadManager 자체는 저장할 데이터가 없음 (다른 매니저들의 저장을 관리)
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            // SaveLoadManager 자체는 로드할 데이터가 없음 (다른 매니저들의 로드를 관리)
        }

        public SaveData CurrentSaveData
        {
            get
            {
                if (saveData == null)
                    saveData = new SaveData();

                return saveData;
            }
        }
    }
}

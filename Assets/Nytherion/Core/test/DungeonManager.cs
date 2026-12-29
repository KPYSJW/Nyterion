using Nytherion.Core.Data;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Dungeon;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.UI.Components;
using Nytherion.UI.HUD;
using Nytherion.UI.Map;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using VContainer;
using Nytherion.GamePlay.Relics;
using Nytherion.Core.Systems;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Items;

namespace Nytherion.GamePlay.Dungeon
{
    /// <summary>
    /// 생성된 던전의 전반적인 상태와 로직을 관리하는 중앙 관리자 클래스입니다.
    /// </summary>
    public class DungeonManager : MonoBehaviour, Nytherion.Core.Interfaces.ISaveable
    {
        #region Public 프로퍼티

        public List<RoomFirstDungeonGenerator.Room> AllDungeonRooms { get; private set; }
        public List<EnemyBase> AllActiveEnemies => AllDungeonRooms?.SelectMany(room => room.enemies).ToList() ?? new List<EnemyBase>();
        public GameObject playerObject;

        #endregion

        #region Private 변수

        private readonly Dictionary<Vector3Int, Vector3Int> portalLinks = new Dictionary<Vector3Int, Vector3Int>();
        private Dictionary<Vector2Int, RoomFirstDungeonGenerator.Room> roomLookup;
        private Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> roomFloorData;

        [Header("컴포넌트 참조")]
        [SerializeField] public RoomFirstDungeonGenerator roomFirstDungeonGenerator;
        [SerializeField] public TilemapVisualizer tilemapVisualizer;

        [Header("Test Options")]
        [Tooltip("체크하면 저장된 던전 맵을 무시하고 새 던전을 생성합니다.")]
        [SerializeField] private bool ignoreSavedDungeonMapForTest = false;

        [Header("Boss Intro")]
        [SerializeField] private bool playBossIntro = true;
        [SerializeField] private bool disablePlayerControlDuringBossIntro = true;
        [SerializeField] private float bossIntroFadeDuration = 1f;
        [SerializeField] private float bossIntroNameDuration = 1.1f;
        [SerializeField] private float bossIntroPostDelay = 0.25f;
        [SerializeField] private Texture2D bossHealthBarSheet;

        private Tilemap portalTilemap;
        private TilemapCollider2D portalCollider;

        private RoomFirstDungeonGenerator.Room currentPlayerRoom = null;
        public RoomFirstDungeonGenerator.Room CurrentPlayerRoom => currentPlayerRoom;
        public event System.Action<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room> PlayerEnteredRoom;
        private RoomFirstDungeonGenerator.Room previousPlayerRoom = null;
        private bool hasBossSpawned = false;
        private bool hasExitRoomEncounterStarted;
        private EnemyBase finalBossDying;
        private Coroutine finalBossDeathRoutine;

        private EventManager _eventManager;
        private SaveLoadManager _saveLoadManager;
        public ObjectPoolManager _objectPoolManager;
        private InputManager _inputManager;
        private WorldmapController _worldmapController;
        private MinimapTileGenerator _minimapGenerator;
        public StageManager _stageManager;
        private DungeonData currentDungeonData;
        public DungeonData CurrentDungeonData => currentDungeonData;
        public bool IsBossStage => _stageManager?.CurrentStage?.isBossStage ?? true;
        public bool IsDungeonReady { get; private set; }
        public bool GenerationFailed { get; private set; }
        public string LoadingStatus { get; private set; } = string.Empty;
        public float LoadingProgress { get; private set; }
        private bool isGenerating;
        private bool isBossIntroPlaying = false;
        private BossHealthBarUI bossHealthBar;
        private Tilemap floorTilemap;
        private Tilemap wallTilemap;
        private Tilemap portalTilemapInstance;

        private CompositeCollider2D floorCollider;
        #endregion

        #region 의존성 주입

        [Inject]
        public void Construct(
           EventManager eventManager,
           ObjectPoolManager objectPoolManager,
           Characters.Player.PlayerController playerController,
           InputManager inputManager,
           SaveLoadManager saveLoadManager
           /*WorldmapController worldmapController*/) // 월드맵 토글 기능을 위해 주입받습니다.
        {
            _eventManager = eventManager;
            _objectPoolManager = objectPoolManager;
            playerObject = playerController.gameObject;
            _inputManager = inputManager;
            //_worldmapController = worldmapController;
            _saveLoadManager = saveLoadManager;
            FindTilemapReferences();
        }

        private void FindTilemapReferences()
        {
            GameObject floorTilemapObj = GameObject.Find("FloorTilemap");
            GameObject wallTilemapObj = GameObject.Find("WallTilemap");
            GameObject portalTilemapObj = GameObject.Find("PortalTilemap");

            if (floorTilemapObj != null)
            {
                this.floorTilemap = floorTilemapObj.GetComponent<Tilemap>();
                this.floorCollider = floorTilemapObj.GetComponent<CompositeCollider2D>();
            }
            if (wallTilemapObj != null) this.wallTilemap = wallTilemapObj.GetComponent<Tilemap>();
            if (portalTilemapObj != null)
            {
                this.portalTilemapInstance = portalTilemapObj.GetComponent<Tilemap>();
                this.portalTilemap = this.portalTilemapInstance;
                this.portalCollider = this.portalTilemapInstance != null
                    ? this.portalTilemapInstance.GetComponent<TilemapCollider2D>()
                    : null;
            }
        }
        public void SetCurrentMapSaveData(DungeonMapSaveData mapData)
        {
            if (_saveLoadManager == null) return;

            SaveData saveData = _saveLoadManager.CurrentSaveData;
            saveData.dungeonMapData = mapData;
        }

        public void InitializeDungeonCheckpoint(RoomFirstDungeonGenerator.Room startRoom)
        {
            DungeonMapSaveData mapData = _saveLoadManager?.CurrentSaveData?.dungeonMapData;
            if (mapData == null || mapData.hasCheckpoint || startRoom == null)
                return;

            SaveDungeonCheckpoint(startRoom, startRoom.center, true);
        }

        public void SetStageManager(StageManager stageManager)
        {
            this._stageManager = stageManager;
            if (tilemapVisualizer != null)
            {
                tilemapVisualizer.InitializeTilemaps(floorTilemap, wallTilemap, portalTilemapInstance);
            }
        }

        private bool RefreshDungeonDataFromStage()
        {
            if (_stageManager == null)
            {
                Debug.LogError("[DungeonManager] StageManager가 없습니다.");
                return false;
            }

            if (_stageManager.CurrentStage == null)
            {
                Debug.LogError("[DungeonManager] CurrentStage가 없습니다.");
                return false;
            }

            if (_stageManager.CurrentStage.dungeonData == null)
            {
                Debug.LogError($"[DungeonManager] 현재 스테이지({_stageManager.CurrentStage.stageName})에 DungeonData가 없습니다.");
                return false;
            }

            currentDungeonData = _stageManager.CurrentStage.dungeonData;

            if (roomFirstDungeonGenerator != null)
            {
                roomFirstDungeonGenerator.dungeonData = currentDungeonData;
            }

            return true;
        }

        public void SetControllers(WorldmapController worldmapController, MinimapTileGenerator minimapGenerator)
        {
            _worldmapController = worldmapController;
            _minimapGenerator = minimapGenerator;
        }

        #endregion

        #region Unity 생명주기 메서드

        private void Awake()
        {
            RoomFirstDungeonGenerator.OnDungeonGenerated += SpawnPlayerAtStart;
            if (portalTilemap != null)
            {
                portalCollider = portalTilemap.GetComponent<TilemapCollider2D>();
            }
            roomFirstDungeonGenerator = GetComponentInChildren<RoomFirstDungeonGenerator>();
        }

        private void Start()
        {
            if (_eventManager != null)
            {
                _eventManager.RegisterEnemyDeathListener(HandleEnemyDeath);
            }

            if (_inputManager != null)
            {
                _inputManager.onMap += ToggleWorldMap;
            }
        }

        private void OnDestroy()
        {
            if (bossHealthBar != null)
                Destroy(bossHealthBar.gameObject);

            if (_eventManager != null)
            {
                _eventManager.UnregisterEnemyDeathListener(HandleEnemyDeath);
            }
            RoomFirstDungeonGenerator.OnDungeonGenerated -= SpawnPlayerAtStart;

            if (_inputManager != null)
            {
                _inputManager.onMap -= ToggleWorldMap;
            }
        }

        private void Update()
        {
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return;
            if (playerObject == null || AllDungeonRooms == null || AllDungeonRooms.Count == 0) return;
            RoomFirstDungeonGenerator.Room detectedRoom = FindCurrentPlayerRoom();
            if (detectedRoom != null && detectedRoom != currentPlayerRoom)
            {
                previousPlayerRoom = currentPlayerRoom;
                currentPlayerRoom = detectedRoom;
                OnPlayerEnteredRoom(currentPlayerRoom, previousPlayerRoom);
            }
        }

        public void StartDungeonGeneration()
        {
            if (isGenerating) return;
            SceneTransitionManager transitions = SceneTransitionManager.Instance;
            if (transitions != null && !transitions.IsTransitioning)
            {
                transitions.LoadDungeon(this, BeginDungeonGeneration, !IsDungeonReady);
                return;
            }
            BeginDungeonGeneration();
        }

        public void SetLoadingStatus(string status, float? progress = null)
        {
            LoadingStatus = status ?? string.Empty;
            if (progress.HasValue)
            {
                LoadingProgress = Mathf.Clamp01(progress.Value);
            }
            if (!string.IsNullOrEmpty(LoadingStatus))
            {
                if (progress.HasValue)
                    LoadingScreenView.Current?.SetStatus(LoadingStatus, LoadingProgress);
                else
                    LoadingScreenView.Current?.SetStatus(LoadingStatus);
            }
            else if (progress.HasValue)
            {
                LoadingScreenView.Current?.SetProgress(LoadingProgress);
            }
        }

        public void MarkGenerationFailed(string reason)
        {
            isGenerating = false;
            IsDungeonReady = false;
            GenerationFailed = true;
            if (!string.IsNullOrEmpty(reason))
            {
                Debug.LogError($"[DungeonManager] {reason}");
            }
        }

        public bool AreGameComponentsReady()
        {
            if (!IsDungeonReady || playerObject == null) return false;

            if (playerObject.TryGetComponent<PlayerManager>(out var playerManager) && !playerManager.IsInitialized)
                return false;

            if (playerObject.TryGetComponent<Characters.Player.PlayerController>(out var playerController) && !playerController.IsInitialized)
                return false;

            if (_objectPoolManager != null && !_objectPoolManager.IsInitialized)
                return false;

            if (_worldmapController != null && _minimapGenerator != null &&
                _minimapGenerator.isActiveAndEnabled && !_minimapGenerator.IsInitialized)
                return false;

            return true;
        }

        public void SyncScenePresentationAfterSpawn()
        {
            Physics2D.SyncTransforms();
            _minimapGenerator?.RefreshImmediate();
        }

        private void BeginDungeonGeneration()
        {
            IsDungeonReady = false;
            GenerationFailed = false;
            LoadingProgress = 0.28f;
            SetLoadingStatus("던전 데이터 불러오는 중", 0.28f);
            if (!RefreshDungeonDataFromStage())
            {
                MarkGenerationFailed("현재 스테이지의 던전 데이터를 찾지 못했습니다.");
                return;
            }
            if (roomFirstDungeonGenerator == null)
            {
                MarkGenerationFailed("Dungeon generator is missing.");
                return;
            }
            isGenerating = true;

            DungeonMapSaveData savedMap = _saveLoadManager?.CurrentSaveData?.dungeonMapData;

            if (!ignoreSavedDungeonMapForTest && savedMap != null && savedMap.hasMap)
            {
                roomFirstDungeonGenerator.LoadDungeonFromSave(savedMap);
            }
            else
            {
                if (ignoreSavedDungeonMapForTest && _saveLoadManager != null)
                {
                    _saveLoadManager.CurrentSaveData.dungeonMapData = new DungeonMapSaveData();
                }

                roomFirstDungeonGenerator.GenerateNewDungeonAndCreateSnapshot();
            }
        }

        public void RegenerateDungeon()
        {
            Debug.Log("[DungeonManager] 던전 재생성을 시작합니다...");
            StartDungeonGeneration();
        }

        #endregion

        #region Public 데이터 설정 메서드

        public void SetAllRooms(List<RoomFirstDungeonGenerator.Room> allRooms)
        {
            AllDungeonRooms = allRooms;
        }

        public void SetRoomLookup(Dictionary<Vector2Int, RoomFirstDungeonGenerator.Room> newLookup)
        {
            roomLookup = newLookup;
        }

        public void SetRoomFloorData(Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> newFloorData)
        {
            roomFloorData = newFloorData;
            playerObject?.GetComponent<PlayerManager>()?.LoadFromSaveData(_saveLoadManager?.CurrentSaveData);
            foreach (var pair in newFloorData)
            {
                if (pair.Key.statueState != null)
                {
                    var statue = new GameObject($"StatueTrial_{pair.Key.id}");
                    statue.transform.SetParent(transform, false);
                    statue.transform.position = new Vector3(pair.Key.statueState.x, pair.Key.statueState.y);
                    pair.Key.statueTrial = statue.AddComponent<StatueTrialEncounter>();
                    pair.Key.statueTrial.Initialize(this, pair.Key, pair.Value,
                        currentDungeonData ?? roomFirstDungeonGenerator.dungeonData);
                }
                if (pair.Key.type != RoomFirstDungeonGenerator.RoomType.Crystal) continue;
                var crystal = new GameObject($"CrystalDefense_{pair.Key.id}");
                crystal.transform.SetParent(transform, false);
                crystal.transform.position = pair.Key.center;
                pair.Key.crystalDefense = crystal.AddComponent<CrystalDefenseEncounter>();
                pair.Key.crystalDefense.Initialize(this, pair.Key, pair.Value,
                    currentDungeonData ?? roomFirstDungeonGenerator.dungeonData);
            }
        }

        public void ClearDungeonData()
        {
            IsDungeonReady = false;
            if (AllDungeonRooms != null)
                foreach (var room in AllDungeonRooms)
                    if (room.statueTrial != null)
                    {
                        room.statueTrial.Shutdown();
                        Destroy(room.statueTrial.gameObject);
                    }
            if (AllDungeonRooms != null)
                foreach (var room in AllDungeonRooms)
                    if (room.crystalDefense != null)
                    {
                        room.crystalDefense.Shutdown();
                        Destroy(room.crystalDefense.gameObject);
                    }
            if (finalBossDeathRoutine != null) StopCoroutine(finalBossDeathRoutine);
            finalBossDeathRoutine = null;
            finalBossDying = null;
            _stageManager?.ClearVictoryPortal();
            foreach (GoldDropPresentation drop in GetComponentsInChildren<GoldDropPresentation>(true))
            {
                drop.gameObject.SetActive(false);
                Destroy(drop.gameObject);
            }
            if (bossHealthBar != null)
                bossHealthBar.Show(null);

            portalLinks.Clear();
            AllDungeonRooms?.Clear();
            roomLookup?.Clear();
            roomFloorData?.Clear();
            currentPlayerRoom = null;
            previousPlayerRoom = null;
            hasBossSpawned = false;
            hasExitRoomEncounterStarted = false;
        }

        #endregion

        #region 포탈 관련 메서드

        public void RegisterPortalPair(Vector3Int portalA, Vector3Int portalB)
        {
            portalLinks[portalA] = portalB;
            portalLinks[portalB] = portalA;
        }

        public bool TryGetDestination(Vector3Int currentPortalPos, out Vector3Int destinationPos)
        {
            if (portalLinks.Count == 0)
            {
                Debug.LogError("[포탈 확인] DungeonManager에 등록된 포탈이 하나도 없습니다!");
            }
            return portalLinks.TryGetValue(currentPortalPos, out destinationPos);

        }

        private void LockPortals()
        {
            if (portalCollider != null)
            {
                portalCollider.isTrigger = false;
            }
        }

        private void UnlockPortals()
        {
            if (portalCollider != null)
            {
                portalCollider.isTrigger = true;
            }
        }

        #endregion

        #region 방 탐색 및 상태 관련 메서드

        public RoomFirstDungeonGenerator.Room FindCurrentPlayerRoom()
        {
            if (playerObject == null) return null;
            Vector2Int playerTilePos = Vector2Int.FloorToInt(playerObject.transform.position);
            return FindRoomAt(playerTilePos);
        }

        public RoomFirstDungeonGenerator.Room FindRoomAt(Vector2Int position)
        {
            if (roomLookup != null && roomLookup.TryGetValue(position, out RoomFirstDungeonGenerator.Room room))
            {
                return room;
            }
            return null;
        }

        public bool IsRoomCleared(RoomFirstDungeonGenerator.Room room)
        {
            if (room == null) return true;
            if (room.statueState?.battling == true) return false;
            if (room.cleared) return true;
            if (room.type == RoomFirstDungeonGenerator.RoomType.Crystal) return false;
            if (room.type == RoomFirstDungeonGenerator.RoomType.Boss &&
                (IsBossStage ? !hasBossSpawned : !hasExitRoomEncounterStarted))
                return false;

            if (room.type == RoomFirstDungeonGenerator.RoomType.Start ||
                room.type == RoomFirstDungeonGenerator.RoomType.Shop ||
                room.type == RoomFirstDungeonGenerator.RoomType.Item)
            {
                return true;
            }

            return room.enemies.All(monster => monster == null || monster.isDead);
        }

        public void SaveDungeonCheckpoint(RoomFirstDungeonGenerator.Room room, Vector2 playerPosition, bool forceSave,
            bool deferDiskSave = false)
        {
            DungeonMapSaveData mapData = _saveLoadManager?.CurrentSaveData?.dungeonMapData;
            if (mapData == null || !mapData.hasMap || room == null)
                return;

            room.visited = true;
            mapData.hasCheckpoint = true;
            mapData.currentRoomId = room.id;
            mapData.lastSafeRoomId = room.id;
            mapData.lastSafeX = playerPosition.x;
            mapData.lastSafeY = playerPosition.y;
            mapData.portalsUnlocked = IsRoomCleared(room);
            mapData.hasBossSpawned = hasBossSpawned;

            UpdateRoomStatesInSaveData(mapData);

            if (deferDiskSave)
            {
                // The checkpoint above is immediately current; avoid snapshot/IO on the killing-hit frame.
                _saveLoadManager?.RequestDeferredSave();
            }
            else if (forceSave)
            {
                _saveLoadManager?.ForceSaveGame();
            }
            else
            {
                _saveLoadManager?.SaveGame();
            }
        }

        public void SaveCheckpointAtCurrentPlayerPosition(bool forceSave)
        {
            RoomFirstDungeonGenerator.Room room = FindCurrentPlayerRoom();
            if (room == null || playerObject == null)
                return;

            if (!IsRoomCleared(room))
            {
                SaveDungeonRoomStates(forceSave);
                return;
            }

            SaveDungeonCheckpoint(room, playerObject.transform.position, forceSave);
        }

        public void SaveDungeonRoomStates(bool forceSave)
        {
            DungeonMapSaveData mapData = _saveLoadManager?.CurrentSaveData?.dungeonMapData;
            if (mapData == null || !mapData.hasMap)
                return;

            mapData.hasBossSpawned = hasBossSpawned;
            UpdateRoomStatesInSaveData(mapData);

            if (forceSave)
            {
                _saveLoadManager?.ForceSaveGame();
            }
            else
            {
                _saveLoadManager?.SaveGame();
            }
        }

        private void UpdateRoomStatesInSaveData(DungeonMapSaveData mapData)
        {
            if (mapData == null || mapData.rooms == null || AllDungeonRooms == null)
                return;

            Dictionary<int, DungeonRoomSaveData> savedRoomsById = mapData.rooms.ToDictionary(room => room.id, room => room);
            foreach (RoomFirstDungeonGenerator.Room room in AllDungeonRooms)
            {
                if (savedRoomsById.TryGetValue(room.id, out DungeonRoomSaveData roomData))
                {
                    roomData.visited = room.visited;
                    roomData.cleared = room.cleared;
                    if (room.statueTrial != null)
                        roomData.statueTrial = room.statueTrial.CaptureState();
                    if (room.crystalDefense != null)
                        roomData.crystalDefense = room.crystalDefense.CaptureState();
                }
            }
        }

        public void PopulateSaveData(SaveData saveData)
        {
            if (IsDungeonReady && saveData?.dungeonMapData?.hasMap == true)
                UpdateRoomStatesInSaveData(saveData.dungeonMapData);
        }

        public void LoadFromSaveData(SaveData saveData)
        {
            // Room state is restored together with its generated floor and NavMesh.
        }

        public void BeginCrystalDefense(RoomFirstDungeonGenerator.Room room)
        {
            if (room != currentPlayerRoom) return;
            LockPortals();
            SaveDungeonCheckpoint(room, playerObject.transform.position, true);
        }

        public void FinishCrystalDefense(RoomFirstDungeonGenerator.Room room)
        {
            room.cleared = true;
            if (room == currentPlayerRoom) UnlockPortals();
            SaveDungeonCheckpoint(room, playerObject != null ? playerObject.transform.position : room.center,
                false, deferDiskSave: true);
        }

        public void RequestCrystalDefenseSave()
        {
            // PopulateSaveData captures the latest encounter state when the queued save runs.
            _saveLoadManager?.RequestDeferredSave();
        }

        public int RunStatueCount => _saveLoadManager?.CurrentSaveData?.statueSpawnCount ?? 0;
        public void RegisterStatueSpawn()
        {
            if (_saveLoadManager != null) _saveLoadManager.CurrentSaveData.statueSpawnCount++;
        }

        public void BeginStatueTrial(RoomFirstDungeonGenerator.Room room)
        {
            if (room != currentPlayerRoom) return;
            LockPortals();
            SaveDungeonCheckpoint(room, playerObject.transform.position, true);
        }

        public void FinishStatueTrialStage(RoomFirstDungeonGenerator.Room room)
        {
            room.cleared = true;
            if (room == currentPlayerRoom) UnlockPortals();
            SaveDungeonCheckpoint(room, playerObject != null ? playerObject.transform.position : room.center,
                false, deferDiskSave: true);
        }

        public bool GrantCrystalReward(CurrencyType currency, int amount)
        {
            if (amount <= 0) return true;
            var manager = DataLifetimeScope.Instance?.GetDataManager<CurrencyDataManager>();
            return manager != null && manager.AddCurrency(currency, amount);
        }

        #endregion

        #region 이벤트 핸들러 및 콜백

        private void ToggleWorldMap()
        {
            _worldmapController?.Toggle();
        }

        private void SpawnPlayerAtStart(RoomFirstDungeonGenerator.Room startRoom)
        {
            if (playerObject == null || startRoom == null)
            {
                MarkGenerationFailed("플레이어 오브젝트 또는 시작 방이 준비되지 않았습니다.");
                return;
            }

            // Cleared exit rooms have no enemies to trigger another death callback after loading.
            RoomFirstDungeonGenerator.Room clearedExitRoom = AllDungeonRooms?.FirstOrDefault(
                room => room.type == RoomFirstDungeonGenerator.RoomType.Boss && room.cleared);
            if (clearedExitRoom != null)
                SpawnBossRoomRewards(clearedExitRoom);

            Vector2 spawnPosition;
            DungeonMapSaveData mapData = _saveLoadManager?.CurrentSaveData?.dungeonMapData;
            if (mapData != null && mapData.hasCheckpoint)
            {
                spawnPosition = new Vector2(mapData.lastSafeX, mapData.lastSafeY);
                // Living bosses are not serialized; an unfinished encounter must spawn its boss again.
                hasBossSpawned = IsBossStage && clearedExitRoom != null;
            }
            else
            {
                spawnPosition = startRoom.center;
            }

            playerObject.transform.position = new Vector3(spawnPosition.x, spawnPosition.y, 0f);
            if (playerObject.TryGetComponent<Rigidbody2D>(out Rigidbody2D rb))
            {
                rb.position = spawnPosition;
                rb.velocity = Vector2.zero;
            }
            Physics2D.SyncTransforms();

            SynchronizeInitialPlayerRoom(startRoom);
            _minimapGenerator?.RefreshImmediate();

            isGenerating = false;
            IsDungeonReady = true;
        }

        private void SynchronizeInitialPlayerRoom(RoomFirstDungeonGenerator.Room fallbackRoom)
        {
            RoomFirstDungeonGenerator.Room initialRoom = FindCurrentPlayerRoom() ?? fallbackRoom;
            if (initialRoom == null) return;

            bool isSafeInitialRoom = IsRoomCleared(initialRoom) ||
                (initialRoom.crystalDefense != null && !initialRoom.crystalDefense.HasStarted);

            if (isSafeInitialRoom)
            {
                previousPlayerRoom = null;
                currentPlayerRoom = initialRoom;
                currentPlayerRoom.visited = true;
                UnlockPortals();
                PlayerEnteredRoom?.Invoke(currentPlayerRoom, null);
            }
            else
            {
                // 미클리어 전투/보스 방은 로딩 화면이 해제된 뒤 안전하게 입장 연출과 전투가 시작되도록 둔다.
                previousPlayerRoom = null;
                currentPlayerRoom = null;
            }
        }

        private void HandleEnemyDeath(EnemyBase deadEnemy)
        {
            if (deadEnemy == null) return;
            RoomFirstDungeonGenerator.Room room = deadEnemy.homeRoom;
            if (room?.statueTrial != null && room.statueState.battling)
            {
                room.statueTrial.OnEnemyDefeated();
                return;
            }
            if (room?.crystalDefense != null)
            {
                room.crystalDefense.OnEnemyDefeated();
                return;
            }
            if (room != null && currentDungeonData != null && currentDungeonData.isStage4FinalBoss &&
                deadEnemy is BossGameMasterEnemy)
            {
                finalBossDying = deadEnemy;
                if (finalBossDeathRoutine != null) StopCoroutine(finalBossDeathRoutine);
                finalBossDeathRoutine = StartCoroutine(WaitForFinalBossDeath(room, deadEnemy));
            }
            if (room != null && !room.cleared && IsRoomCleared(room))
            {
                room.cleared = true;

                // 꼬인 실타래 장착 시 시리즈별 추가 유물 합계가 3개 이상이면 진행도를 갱신한다.
                RelicManager relicManager = UnityEngine.Object.FindObjectOfType<RelicManager>();
                if (relicManager != null)
                {
                    bool isTangledYarnMet = false;
                    foreach (KeyValuePair<string, Vector2Int> pair in relicManager.GetPlacedBlocks())
                    {
                        RelicBlock block = relicManager.GetBlockAt(pair.Value.y, pair.Value.x);
                        if (block != null && block.RelicId == "TangledYarn" && !block.SourceData.isDisabled)
                        {
                            // 꼬인 실타래 조건 만족 여부 확인
                            HashSet<string> seriesIds = new HashSet<string>();
                            foreach (KeyValuePair<string, Vector2Int> p in relicManager.GetPlacedBlocks())
                            {
                                RelicBlock b = relicManager.GetBlockAt(p.Value.y, p.Value.x);
                                if (b != null && b.SourceData != null && !string.IsNullOrEmpty(b.SourceData.synergySeriesId))
                                {
                                    seriesIds.Add(b.SourceData.synergySeriesId);
                                }
                            }

                            int totalLinks = 0;
                            foreach (string seriesId in seriesIds)
                            {
                                int count = relicManager.GetEquippedSeriesRelicCount(seriesId);
                                if (count >= 2)
                                {
                                    totalLinks += (count - 1);
                                }
                            }

                            if (totalLinks >= 3)
                            {
                                isTangledYarnMet = true;
                                break;
                            }
                        }
                    }

                    if (isTangledYarnMet)
                    {
                        ProgressionManager progressionManager = DataLifetimeScope.Instance != null ? DataLifetimeScope.Instance.GetDataManager<ProgressionManager>() : null;
                        if (progressionManager != null)
                        {
                            progressionManager.ProcessAction(ProgressionType.TangledYarnRoomClear, 1);
                        }
                    }
                }

                if (room.type == RoomFirstDungeonGenerator.RoomType.Boss)
                {
                    SpawnBossRoomRewards(room);
                    UnlockPortals();
                }
                else
                {
                    UnlockPortals();
                }

                SaveDungeonCheckpoint(room, playerObject != null ? playerObject.transform.position : room.center,
                    false, deferDiskSave: true);
            }
        }

        private void OnPlayerEnteredRoom(RoomFirstDungeonGenerator.Room newRoom, RoomFirstDungeonGenerator.Room oldRoom)
        {
            PlayerEnteredRoom?.Invoke(newRoom, oldRoom);
            oldRoom?.DeactivateEnemies();
            newRoom.visited = true;
            if (newRoom.crystalDefense != null && !newRoom.crystalDefense.HasStarted)
            {
                UnlockPortals();
                SaveDungeonCheckpoint(newRoom, playerObject.transform.position, true);
                return;
            }
            if (newRoom.type == RoomFirstDungeonGenerator.RoomType.Boss && !IsBossStage && !newRoom.cleared)
            {
                // Do not grant a free clear when the monster list is empty because of invalid spawn settings.
                hasExitRoomEncounterStarted |= newRoom.enemies.Any(enemy => enemy != null && !enemy.isDead);
                if (!hasExitRoomEncounterStarted)
                    Debug.LogError("[Exit Room] No monsters were prepared for this non-boss stage. Check DungeonData.dungeonMonsters and the room's NavMesh.");
            }
            newRoom?.ActivateEnemies();

            // 네잎클로버 전투 내 대쉬 초기화 횟수 리셋
            if (playerObject != null)
            {
                PlayerManager playerManager = playerObject.GetComponent<PlayerManager>();
                if (playerManager != null)
                {
                    playerManager.ResetLuckyCloverResetCount();
                }
            }

            if (newRoom.type == RoomFirstDungeonGenerator.RoomType.Boss && IsBossStage &&
                !newRoom.cleared && !hasBossSpawned)
            {
                if (!isBossIntroPlaying)
                {
                    StartCoroutine(PlayBossIntroAndSpawn(newRoom));
                }
            }

            if (!IsRoomCleared(newRoom))
            {
                LockPortals();
                SaveDungeonRoomStates(true);
            }
            else
            {
                UnlockPortals();
                if (newRoom.type == RoomFirstDungeonGenerator.RoomType.Boss && newRoom.cleared)
                    SpawnBossRoomRewards(newRoom);
                SaveDungeonCheckpoint(newRoom, playerObject != null ? playerObject.transform.position : newRoom.center, true);
            }
        }

        private IEnumerator WaitForFinalBossDeath(RoomFirstDungeonGenerator.Room room, EnemyBase boss)
        {
            while (boss != null && boss.IsDeathPresentationPlaying) yield return null;
            finalBossDeathRoutine = null;
            finalBossDying = null;
            if (currentDungeonData != null && currentDungeonData.isStage4FinalBoss &&
                AllDungeonRooms != null && AllDungeonRooms.Contains(room)) SpawnBossRoomRewards(room);
        }

        private void SpawnBossRoomRewards(RoomFirstDungeonGenerator.Room room)
        {
            if (_stageManager == null || room == null || !room.cleared) return;
            bool finalStage = currentDungeonData != null && currentDungeonData.isStage4FinalBoss;
            if (finalStage && finalBossDying != null && finalBossDying.IsDeathPresentationPlaying) return;
            _stageManager.SpawnBossPortal(room.center);
            if (finalStage) return;
            if (_stageManager.HasBossRewardChest) return;

            var prefab = _stageManager.BossRewardChestPrefab;
            var map = _saveLoadManager?.CurrentSaveData?.dungeonMapData;
            if (prefab == null || map == null) return;

            var roomPrefab = currentDungeonData != null ? currentDungeonData.bossRoomPrefab : null;
            var marker = roomPrefab != null ? roomPrefab.GetComponentInChildren<BossRewardSpawnPoint>(true) : null;
            if (marker == null)
            {
                Debug.LogError("[Boss Reward] Boss room prefab needs a BossRewardSpawnPoint.");
                return;
            }

            // Read the prefab on every spawn, including checkpoint loads. Never rotate towards an entrance.
            Vector2 offset = roomPrefab.transform.InverseTransformPoint(marker.transform.position);
            Vector2 position = room.center + offset;
            _stageManager.SpawnBossRewardChest(position, map, () => SaveDungeonRoomStates(true));
        }

        private IEnumerator PlayBossIntroAndSpawn(RoomFirstDungeonGenerator.Room bossRoom)
        {
            isBossIntroPlaying = true;
            LockPortals();

            const float cameraReturnDuration = 0.5f;
            const float revealDuration = 1f;
            const float nameFadeDuration = 0.15f;
            bool lockInput = disablePlayerControlDuringBossIntro;
            FollowCamera followCamera = null;
            GameObject overlay = null;
            EnemyAIController bossAI = null;
            SpriteRenderer visual = null;
            Animator animator = null;
            Rigidbody2D body = null;
            EnemyDeathDissolve dissolve = null;
            bool wasHidden = false;
            bool wasSimulated = false;
            float animatorSpeed = 1f;

            if (lockInput)
                _inputManager?.DisableMovement();

            try
            {
                if (!playBossIntro)
                {
                    if (bossIntroPostDelay > 0f)
                        yield return new WaitForSeconds(bossIntroPostDelay);
                    ShowBossHealthBar(SpawnBoss(bossRoom));
                    yield break;
                }

                string bossName = currentDungeonData?.bossMonsterData?.enemyName ?? "Boss";
                overlay = CreateBossIntroOverlay(bossName, out Image dim, out TextMeshProUGUI name);
                yield return new WaitForSeconds(1f);

                EnemyBase boss = SpawnBoss(bossRoom);
                if (boss == null)
                {
                    yield return FadeBossIntroOverlay(dim, 1f, 0f, 0.25f);
                    yield break;
                }

                bossAI = boss.aiController;
                bossAI.StopMovement();
                bossAI.enabled = false;
                animator = bossAI.animator;
                if (animator != null)
                {
                    animatorSpeed = animator.speed;
                    animator.speed = 0f;
                }

                body = boss.GetComponent<Rigidbody2D>();
                if (body != null)
                {
                    wasSimulated = body.simulated;
                    body.simulated = false;
                }

                visual = boss.BodyRenderer;
                Vector3 focus = visual != null ? visual.bounds.center : boss.transform.position;
                if (visual != null)
                {
                    wasHidden = visual.forceRenderingOff;
                    visual.forceRenderingOff = true;
                }

                followCamera = FindObjectOfType<FollowCamera>();
                if (followCamera != null)
                    followCamera.SetIntroFraming(focus);
                yield return FadeBossIntroOverlay(dim, 1f, 0f, bossIntroFadeDuration);

                if (boss == null || !boss.isActiveAndEnabled)
                    yield break;

                if (followCamera != null)
                    followCamera.SetIntroFraming(focus, 0.86f);
                if (visual != null)
                {
                    visual.forceRenderingOff = wasHidden;
                    dissolve = boss.GetComponent<EnemyDeathDissolve>();
                    if (dissolve != null)
                    {
                        bool revealed = false;
                        dissolve.Reveal(visual, revealDuration, 3f, () => revealed = true);
                        while (!revealed && dissolve != null && dissolve.gameObject.activeInHierarchy)
                            yield return null;
                        if (!revealed)
                            yield break;
                        dissolve = null;
                    }
                }

                yield return FadeBossIntroOverlay(name, 0f, 1f, nameFadeDuration);
                float nameHoldDuration = bossIntroNameDuration - nameFadeDuration;
                if (nameHoldDuration > 0f)
                    yield return new WaitForSeconds(nameHoldDuration);

                if (followCamera != null)
                    followCamera.SetIntroFraming(null);
                ShowBossHealthBar(boss);
                yield return FadeBossIntroOverlay(name, 1f, 0f, cameraReturnDuration);
            }
            finally
            {
                if (dissolve != null)
                    dissolve.ResetState(visual);
                if (visual != null)
                    visual.forceRenderingOff = wasHidden;
                if (animator != null)
                    animator.speed = animatorSpeed;
                if (body != null)
                    body.simulated = wasSimulated;
                if (bossAI != null)
                    bossAI.enabled = true;
                if (followCamera != null)
                    followCamera.ClearIntroFraming();
                if (overlay != null)
                    Destroy(overlay);
                if (lockInput)
                    _inputManager?.EnableMovement();
                isBossIntroPlaying = false;
            }
        }

        private void ShowBossHealthBar(EnemyBase boss)
        {
            if (boss == null || bossHealthBarSheet == null)
                return;

            if (bossHealthBar == null)
                bossHealthBar = BossHealthBarUI.Create(bossHealthBarSheet, gameObject.scene);

            bossHealthBar.Show(boss);
        }

        private GameObject CreateBossIntroOverlay(string bossName, out Image dim, out TextMeshProUGUI name)
        {
            GameObject canvasObject = new GameObject("BossIntroCanvas");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9000;

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            dim = canvasObject.AddComponent<Image>();
            dim.color = Color.black;
            dim.raycastTarget = false;

            GameObject nameObject = new GameObject("BossName");
            nameObject.transform.SetParent(canvasObject.transform, false);
            name = nameObject.AddComponent<TextMeshProUGUI>();
            name.text = bossName;
            name.fontSize = 68f;
            name.fontStyle = FontStyles.Bold;
            name.alignment = TextAlignmentOptions.Center;
            name.color = new Color(1f, 1f, 1f, 0f);
            name.raycastTarget = false;
            RectTransform nameRect = name.rectTransform;
            nameRect.anchorMin = new Vector2(0.1f, 0.10f);
            nameRect.anchorMax = new Vector2(0.9f, 0.24f);
            nameRect.offsetMin = Vector2.zero;
            nameRect.offsetMax = Vector2.zero;

            return canvasObject;
        }

        private IEnumerator FadeBossIntroOverlay(Graphic graphic, float from, float to, float duration)
        {
            if (graphic == null)
                yield break;

            Color color = graphic.color;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                color.a = Mathf.Lerp(from, to, elapsed / duration);
                graphic.color = color;
                yield return null;
            }

            color.a = to;
            graphic.color = color;
        }

        private EnemyBase SpawnBoss(RoomFirstDungeonGenerator.Room bossRoom)
        {
            if (!IsBossStage || bossRoom == null || bossRoom.cleared) return null;
            DungeonData dungeonData = currentDungeonData;
            if (dungeonData.bossMonsterData == null)
            {
                Debug.LogWarning("DungeonData에 보스 몬스터 데이터가 할당되지 않았습니다.");
                return null;
            }

            if (!bossRoom.bossSpawnPoint.HasValue)
            {
                Debug.LogError("보스 방에 스폰 위치가 지정되지 않았습니다! RoomFirstDungeonGenerator를 확인하세요.");
                return null;
            }

            GameObject bossPrefab = _objectPoolManager?.pools?.Find(
                p => p.tag == dungeonData.bossMonsterData.enemyName)?.prefab;
            if (roomFloorData == null || !roomFloorData.TryGetValue(bossRoom, out var floorTiles) ||
                !RoomFirstDungeonGenerator.TryFindEnemySpawnPosition(bossPrefab, floorTiles,
                    bossRoom.bossSpawnPoint.Value, out Vector3 spawnPosition))
            {
                Debug.LogError($"[Boss Spawn] {dungeonData.bossMonsterData.enemyName}: No valid spawn position inside the boss room. Check this boss's NavMesh Surface and room size. The boss room has not been cleared.");
                return null;
            }
            GameObject bossObj = _objectPoolManager.SpawnFromPool(
                dungeonData.bossMonsterData.enemyName,
                spawnPosition,
                Quaternion.identity);

            if (bossObj != null && bossObj.TryGetComponent<EnemyBase>(out var bossEnemy))
            {
                bossEnemy.Initialize(dungeonData.bossMonsterData);
                if (bossEnemy.aiController == null || !bossEnemy.aiController.enabled)
                {
                    bossEnemy.aiController?.PrepareForPoolReturn();
                    _objectPoolManager.ReturnToPool(dungeonData.bossMonsterData.enemyName, bossObj);
                    Debug.LogError("[Boss Spawn] Initialization failed; returned to pool without marking the boss as spawned.");
                    return null;
                }
                bossEnemy.homeRoom = bossRoom;
                bossRoom.enemies.Add(bossEnemy);
                hasBossSpawned = true;

                Debug.Log($"<color=red><b>보스 등장!</b></color> '{dungeonData.bossMonsterData.enemyName}' 스폰 완료!");
                return bossEnemy;
            }
            else
            {
                if (bossObj != null)
                    _objectPoolManager.ReturnToPool(dungeonData.bossMonsterData.enemyName, bossObj);
                Debug.LogError($"오브젝트 풀에서 '{dungeonData.bossMonsterData.enemyName}' 태그를 가진 오브젝트를 스폰하는데 실패했습니다. ObjectPoolManager 설정을 확인하세요.");
                return null;
            }
        }
        #endregion
    }
}

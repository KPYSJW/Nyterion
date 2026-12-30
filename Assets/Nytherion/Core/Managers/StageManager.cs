using Nytherion.Data.ScriptableObjects.Stage;
using Nytherion.GamePlay.Dungeon;
using UnityEngine;
using VContainer;
using VContainer.Unity;
using Nytherion.Core.Data;
using UnityEngine.SceneManagement;
using Nytherion.GamePlay.Characters.NPC;

namespace Nytherion.Core.Managers
{
    public class StageManager : BaseManager
    {
        [Header("스테이지 설정")]
        [Tooltip("게임 시작 시 로드할 가장 첫 번째 스테이지 데이터입니다.")]
        [SerializeField] private StageData startingStage;
        [SerializeField] private GachaChest bossRewardChestPrefab;
        public GachaChest BossRewardChestPrefab => bossRewardChestPrefab;
        public bool HasBossRewardChest => activeBossRewardChest != null;

        public StageData CurrentStage { get; private set; }

        public event System.Action OnChapterChanged;
        public event System.Action OnGameCleared;
        public event System.Action OnRunReset;
        private bool gameClearReported;

        private SceneTransitionManager sceneTransitionManager;
        private DungeonManager dungeonManager;
        private GameObject activeVictoryPortal;
        private GachaChest activeBossRewardChest;

        public Bounds GetVictoryPortalBounds(Vector3 position)
        {
            var prefab = CurrentStage?.dungeonData?.victoryPortalPrefab;
            var bounds = new Bounds(position, Vector3.one);
            if (prefab != null)
            {
                foreach (var image in prefab.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (image.sprite == null) continue;
                    var local = image.sprite.bounds;
                    foreach (float x in new[] { local.min.x, local.max.x })
                    foreach (float y in new[] { local.min.y, local.max.y })
                        bounds.Encapsulate(position + image.transform.TransformPoint(new Vector3(x, y, 0f)) - prefab.transform.position);
                }
            }
            // Include a margin for the animated silhouette rather than the Hidden state's zero bounds.
            bounds.Expand(0.5f);
            return bounds;
        }

        public void SpawnBossRewardChest(Vector3 position, DungeonMapSaveData map, System.Action save)
        {
            if (activeBossRewardChest != null || bossRewardChestPrefab == null || map == null) return;
            activeBossRewardChest = Instantiate(bossRewardChestPrefab, position, Quaternion.identity);
            activeBossRewardChest.ConfigureBossReward(map, save);
        }

        public void SetDungeonManager(DungeonManager dungeonManager)
        {
            this.dungeonManager = dungeonManager;
        }

        protected override void Awake()
        {
            base.Awake();
           // transform.SetParent(null);
            //DontDestroyOnLoad(gameObject);
            CurrentStage = startingStage;
            sceneTransitionManager = FindObjectOfType<SceneTransitionManager>();
        }

        /// <summary>
        /// 출구 방을 클리어하면 현재 던전데이터에 지정한 승리 포탈을 생성합니다.
        /// </summary>
        public void SpawnBossPortal(Vector3 position)
        {
            if (activeVictoryPortal != null) return;
            GameObject prefab = CurrentStage?.dungeonData?.victoryPortalPrefab;
            if (prefab == null)
            {
                Debug.LogError("[StageManager] Current DungeonData needs a victoryPortalPrefab.");
                return;
            }
            if (prefab.GetComponent<BossPortal>() == null)
            {
                Debug.LogError("[StageManager] The victory portal prefab needs a BossPortal component on its root.");
                return;
            }

            activeVictoryPortal = Instantiate(prefab, position, Quaternion.identity);
            activeVictoryPortal.GetComponent<BossPortal>().Initialize(this);
        }

        public void ClearVictoryPortal()
        {
            if (activeBossRewardChest != null)
            {
                activeBossRewardChest.gameObject.SetActive(false);
                Destroy(activeBossRewardChest.gameObject);
                activeBossRewardChest = null;
            }
            if (activeVictoryPortal == null) return;
            activeVictoryPortal.SetActive(false);
            Destroy(activeVictoryPortal);
            activeVictoryPortal = null;
        }

        /// <summary>
        /// 현재 스테이지를 클리어하고 다음 스테이지로 넘어갑니다.
        /// </summary>
        public void AdvanceToNextStage()
        {
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return;
            if (CurrentStage?.dungeonData != null && CurrentStage.dungeonData.isStage4FinalBoss)
            {
                if (activeVictoryPortal != null) ReportFinalBossClear();
                return;
            }
            if (CurrentStage.nextStageData == null)
            {
                Debug.Log("마지막 스테이지 클리어!");
                return;
            }

            StageData nextStage = CurrentStage.nextStageData;

            // 챕터가 전환될 때 이벤트 발생
            if (CurrentStage.chapterNumber != nextStage.chapterNumber)
            {
                OnChapterChanged?.Invoke();
            }

            string sceneToLoad = CurrentStage.victorySceneName;
            activeBossRewardChest?.ClaimPendingBossRewardsBeforeLeaving();
            ClearVictoryPortal();
            // The next StageData owns a separate dungeon; never reload the previous stage's checkpoint.
            dungeonManager?.SetCurrentMapSaveData(new DungeonMapSaveData());
            CurrentStage = nextStage;

            Debug.Log($"다음 스테이지 '{CurrentStage.stageName}'(으)로 진행합니다.");

            if (sceneToLoad!=SceneManager.GetActiveScene().name)
            {
                Debug.Log($"씬 이동");
                sceneTransitionManager.LoadScene(sceneToLoad);
            }
            else
            {
                dungeonManager?.RegenerateDungeon();
            }
        }

        public void ReportFinalBossClear()
        {
            if (gameClearReported || CurrentStage?.dungeonData == null ||
                !CurrentStage.dungeonData.isStage4FinalBoss) return;

            gameClearReported = true;
            FindObjectOfType<PlayerManager>()?.ClearStatueBonuses();
            ClearVictoryPortal();
            OnGameCleared?.Invoke();
        }

        public bool ResetToStartingStage()
        {
            if (startingStage == null)
            {
                Debug.LogError("[StageManager] Starting stage is not assigned.");
                return false;
            }

            bool chapterChanged = CurrentStage != null && CurrentStage.chapterNumber != startingStage.chapterNumber;
            FindObjectOfType<PlayerManager>()?.ClearStatueBonuses();
            var saves = FindObjectOfType<SaveLoadManager>();
            if (saves != null)
            {
                saves.CurrentSaveData.statueBonuses = new System.Collections.Generic.List<StatModifier>();
                saves.CurrentSaveData.statueSpawnCount = 0;
            }
            ClearVictoryPortal();
            CurrentStage = startingStage;
            gameClearReported = false;
            if (chapterChanged) OnChapterChanged?.Invoke();
            OnRunReset?.Invoke();
            return true;
        }

        public override void PopulateSaveData(SaveData saveData)
        {
            // TODO: CurrentStage 정보 저장 구현
        }

        public override void LoadFromSaveData(SaveData saveData)
        {
            // TODO: CurrentStage 정보 로드 구현
        }
    }
}

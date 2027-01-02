using System;
using System.Collections;
using Nytherion.Core.Data;
using Nytherion.GamePlay;
using Nytherion.GamePlay.Dungeon;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.UI.Components;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nytherion.Core.Managers
{
    public class SceneTransitionManager : BaseManager
    {
        [Header("Scene Settings")]
        [SerializeField, Min(0f)] private float fadeOutDuration = 0.25f;
        [SerializeField, Min(0f)] private float fadeInDuration = 0.5f;
        [SerializeField, Min(0f)] private float holdDuration = 0.1f;
        [SerializeField] private string loadingSceneName = "Loading";
        [SerializeField, Min(0f)] private float minimumLoadingDuration = 0.4f;
        [SerializeField, Min(1f)] private float dungeonReadyTimeout = 120f;
        [Header("Room Transition")]
        [SerializeField, Min(0f)] private float roomFadeOutDuration = 0.15f;
        [SerializeField, Min(0f)] private float roomFadeInDuration = 0.3f;
        [Header("Events")]
        public UnityEvent OnSceneStartLoading = new UnityEvent();
        public UnityEvent OnSceneLoaded = new UnityEvent();

        public static SceneTransitionManager Instance { get; private set; }
        public bool IsTransitioning { get; private set; }
        private CanvasGroup fadeCanvasGroup;
        private bool dungeonWaitSucceeded;
        private DungeonManager resolvedDungeon;
        private bool playerCameraReady;

        protected override void Awake()
        {
            base.Awake();
            Instance = this;
            InitializeFadeCanvas();
        }

        private void InitializeFadeCanvas()
        {
            if (fadeCanvasGroup != null) return;
            GameObject existing = GameObject.Find("FadeCanvas");
            if (existing != null) fadeCanvasGroup = existing.GetComponent<CanvasGroup>();
            if (fadeCanvasGroup != null) return;
            var canvasObject = new GameObject("FadeCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasGroup), typeof(Image), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            fadeCanvasGroup = canvasObject.GetComponent<CanvasGroup>();
            canvasObject.GetComponent<Image>().color = Color.black;
            RectTransform rect = canvasObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            SetFadeAlpha(SceneManager.GetActiveScene().name == "Boot" ? 1f : 0f);
            DontDestroyOnLoad(canvasObject);
        }

        public void LoadTargetScene(string sceneName) => LoadScene(sceneName);

        public void LoadScene(string sceneName)
        {
            if (IsTransitioning || string.IsNullOrEmpty(sceneName)) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[SceneTransition] Scene is not in Build Settings: {sceneName}");
                return;
            }
            BeginTransition(LoadSceneRoutine(sceneName), true);
        }

        public void LoadDungeon(DungeonManager dungeon, Action beginGeneration, bool startFromBlack)
        {
            if (IsTransitioning || dungeon == null || beginGeneration == null) return;
            if (startFromBlack)
            {
                InitializeFadeCanvas();
                SetFadeAlpha(1f);
            }
            BeginTransition(LoadDungeonRoutine(dungeon, beginGeneration), true);
        }

        public static event Action OnRoomTransitioned;

        public void TransitionRoom(Action movePlayer)
        {
            if (IsTransitioning || movePlayer == null) return;
            OnRoomTransitioned?.Invoke();
            BeginTransition(null, false, movePlayer);
        }

        private void BeginTransition(IEnumerator routine, bool notifySceneEvents, Action roomMove = null)
        {
            IsTransitioning = true;
            StartCoroutine(TransitionRoutine(routine, notifySceneEvents, roomMove));
        }

        private IEnumerator TransitionRoutine(IEnumerator routine, bool notifySceneEvents, Action roomMove)
        {
            float previousTimeScale = Time.timeScale;
            InputManager input = InputManager.Instance;
            bool restorePlayerControls = input != null && input.PlayerControlsEnabled;
            bool gameplayResumed = false;
            void ResumeGameplay()
            {
                if (gameplayResumed) return;
                gameplayResumed = true;
                Time.timeScale = previousTimeScale;
                if (restorePlayerControls && input != null) input.EnablePlayerControls();
            }
            // Pause simulation so generation/UI can continue without hidden attacks.
            Time.timeScale = 0f;
            try
            {
                input?.DisablePlayerControls();
                if (notifySceneEvents) OnSceneStartLoading?.Invoke();
                yield return roomMove != null ? RoomRoutine(roomMove, ResumeGameplay) : routine;
            }
            finally
            {
                LoadingScreenView.Current?.Close();
                IsTransitioning = false;
                SetFadeAlpha(0f);
                ResumeGameplay();
            }
            if (notifySceneEvents) OnSceneLoaded?.Invoke();
        }

        private IEnumerator LoadSceneRoutine(string sceneName)
        {
            yield return FadeWithDuration(1f, fadeOutDuration);
            bool isGameScene = sceneName == "GameScene";
            float loadingStarted = Time.realtimeSinceStartup;
            if (isGameScene)
            {
                yield return ShowLoadingScreen();
                LoadingScreenView.Current?.SetStatus("게임 씬 불러오는 중", 0.05f);
                yield return FadeWithDuration(0f, 0.15f);
            }
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            while (loadOp != null && !loadOp.isDone)
            {
                if (isGameScene)
                {
                    float sceneProgress = Mathf.Clamp01(loadOp.progress / 0.9f);
                    LoadingScreenView.Current?.SetProgress(Mathf.Lerp(0.05f, 0.25f, sceneProgress));
                }
                yield return null;
            }
            // Activation precedes Start/IStartable, which launches dungeon generation.
            yield return null;
            if (isGameScene)
            {
                yield return WaitForGameSceneReady(null);
                if (!dungeonWaitSucceeded)
                {
                    yield return RecoverToTitle();
                    yield break;
                }
                yield return FinishLoading(loadingStarted, resolvedDungeon);
            }
            else
            {
                yield return new WaitForSecondsRealtime(holdDuration);
                yield return FadeWithDuration(0f, fadeInDuration);
            }
        }

        private IEnumerator LoadDungeonRoutine(DungeonManager dungeon, Action beginGeneration)
        {
            yield return FadeWithDuration(1f, fadeOutDuration);
            yield return ShowLoadingScreen();
            float loadingStarted = Time.realtimeSinceStartup;
            LoadingScreenView.Current?.SetStatus("던전 데이터 불러오는 중", 0.15f);
            yield return FadeWithDuration(0f, 0.15f);
            // Render the loading canvas before expensive generation starts.
            yield return null;
            beginGeneration();
            yield return WaitForGameSceneReady(dungeon);
            if (!dungeonWaitSucceeded)
            {
                yield return RecoverToTitle();
                yield break;
            }
            yield return FinishLoading(loadingStarted, resolvedDungeon);
        }

        private IEnumerator ShowLoadingScreen()
        {
            Scene loading = SceneManager.GetSceneByName(loadingSceneName);
            if (!loading.isLoaded && Application.CanStreamedLevelBeLoaded(loadingSceneName))
                yield return SceneManager.LoadSceneAsync(loadingSceneName, LoadSceneMode.Additive);
            if (LoadingScreenView.Current == null)
            {
                Debug.LogWarning("[SceneTransition] Loading scene view was missing; using the loading UI fallback.");
                LoadingScreenView.CreateFallback();
            }
            yield return null;
        }

        private IEnumerator WaitForGameSceneReady(DungeonManager dungeon)
        {
            dungeonWaitSucceeded = false;
            resolvedDungeon = dungeon;
            float deadline = Time.realtimeSinceStartup + Mathf.Max(1f, dungeonReadyTimeout);
            while (Time.realtimeSinceStartup < deadline)
            {
                if (resolvedDungeon == null) resolvedDungeon = FindObjectOfType<DungeonManager>();
                if (resolvedDungeon != null)
                {
                    if (resolvedDungeon.GenerationFailed) break;
                    if (!resolvedDungeon.IsDungeonReady)
                    {
                        if (!string.IsNullOrEmpty(resolvedDungeon.LoadingStatus))
                            LoadingScreenView.Current?.SetStatus(resolvedDungeon.LoadingStatus, resolvedDungeon.LoadingProgress);
                    }
                    else
                    {
                        LoadingScreenView.Current?.SetStatus("플레이어 및 화면 준비 중", 0.92f);
                        if (resolvedDungeon.AreGameComponentsReady())
                        {
                            dungeonWaitSucceeded = true;
                            yield break;
                        }
                    }
                }
                yield return null;
            }
            Debug.LogError("[SceneTransition] Game scene or dungeon preparation failed or timed out; returning to Title.");
        }

        private IEnumerator FinishLoading(float loadingStarted, DungeonManager dungeon)
        {
            LoadingScreenView.Current?.SetStatus("전투 이펙트 준비 중", 0.96f);
            yield return EnemyDeathDissolve.Prewarm();
            LoadingScreenView.Current?.SetStatus("화면 마무리 중", 1f);
            SyncFinalPresentation(dungeon);
            while (Time.realtimeSinceStartup - loadingStarted < minimumLoadingDuration) yield return null;
            LoadingScreenView.Current?.SetStatus("화면 준비 중");
            yield return WaitForPlayerCamera();
            if (!playerCameraReady)
            {
                yield return RecoverToTitle();
                yield break;
            }
            yield return FadeWithDuration(1f, 0.15f);
            yield return CloseLoadingScreen();
            SyncFinalPresentation(dungeon);
            // 로딩 씬 해제 중 콜백이 실행될 수 있으므로 검은 화면에서 한 번 더 확인합니다.
            yield return WaitForPlayerCamera();
            if (!playerCameraReady)
            {
                yield return RecoverToTitle();
                yield break;
            }
            yield return FadeWithDuration(0f, fadeInDuration);
        }

        private static void SyncFinalPresentation(DungeonManager dungeon)
        {
            if (dungeon != null)
                dungeon.SyncScenePresentationAfterSpawn();
            else
                Physics2D.SyncTransforms();

            FindObjectOfType<FollowCamera>()?.TeleportToPlayer();
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator WaitForPlayerCamera()
        {
            playerCameraReady = false;
            float deadline = Time.realtimeSinceStartup + Mathf.Max(1f, dungeonReadyTimeout);
            int stableFrames = 0;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (resolvedDungeon == null || resolvedDungeon.GenerationFailed) break;
                GameObject player = resolvedDungeon.playerObject;
                Camera mainCamera = Camera.main;
                FollowCamera follow = mainCamera != null ? mainCamera.GetComponent<FollowCamera>() :
                    FindObjectOfType<FollowCamera>();
                if (!resolvedDungeon.IsDungeonReady || player == null ||
                    resolvedDungeon.FindCurrentPlayerRoom() == null || follow == null ||
                    !follow.TryPrepareForPlayer(player.transform))
                {
                    stableFrames = 0;
                    yield return null;
                    continue;
                }

                Physics2D.SyncTransforms();
                Vector3 playerPosition = player.transform.position;
                // Allow Start, LateUpdate and a rendered frame while the loading cover is present.
                yield return null;
                if (resolvedDungeon != null && resolvedDungeon.IsDungeonReady && player != null &&
                    follow != null && follow.IsAlignedWithPlayer(player.transform) &&
                    (player.transform.position - playerPosition).sqrMagnitude <= 0.000001f)
                {
                    if (++stableFrames >= 2)
                    {
                        playerCameraReady = true;
                        yield break;
                    }
                }
                else stableFrames = 0;
            }
            Debug.LogError("[SceneTransition] Player/camera preparation failed or timed out; returning to Title.");
        }

        private IEnumerator CloseLoadingScreen()
        {
            LoadingScreenView.Current?.Close();
            Scene loading = SceneManager.GetSceneByName(loadingSceneName);
            if (loading.isLoaded) yield return SceneManager.UnloadSceneAsync(loading);
            yield return null;
        }

        private IEnumerator RecoverToTitle()
        {
            yield return FadeWithDuration(1f, 0.15f);
            yield return CloseLoadingScreen();
            if (Application.CanStreamedLevelBeLoaded("Title"))
                yield return SceneManager.LoadSceneAsync("Title", LoadSceneMode.Single);
            yield return FadeWithDuration(0f, fadeInDuration);
        }

        private IEnumerator RoomRoutine(Action movePlayer, Action resumeGameplay)
        {
            yield return FadeWithDuration(1f, roomFadeOutDuration);
            movePlayer();
            Physics2D.SyncTransforms();
            FindObjectOfType<FollowCamera>()?.TeleportToPlayer();
            yield return null;
            // Movement resumes with the reveal; IsTransitioning still prevents another portal trip.
            resumeGameplay();
            yield return FadeWithDuration(0f, roomFadeInDuration);
        }

        private void SetFadeAlpha(float alpha)
        {
            if (fadeCanvasGroup == null) return;
            fadeCanvasGroup.alpha = alpha;
            fadeCanvasGroup.blocksRaycasts = IsTransitioning || alpha > 0f;
        }

        private IEnumerator FadeWithDuration(float targetAlpha, float duration)
        {
            InitializeFadeCanvas();
            if (fadeCanvasGroup == null) yield break;
            float startAlpha = fadeCanvasGroup.alpha;
            float elapsed = 0f;
            fadeCanvasGroup.blocksRaycasts = true;
            while (elapsed < duration)
            {
                SetFadeAlpha(Mathf.Lerp(startAlpha, targetAlpha,
                    Mathf.SmoothStep(0f, 1f, elapsed / duration)));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            SetFadeAlpha(targetAlpha);
        }

        public override void PopulateSaveData(SaveData saveData) { }
        public override void LoadFromSaveData(SaveData saveData) { }
        protected override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }
    }
}

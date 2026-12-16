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

        public void TransitionRoom(Action movePlayer)
        {
            if (IsTransitioning || movePlayer == null) return;
            BeginTransition(RoomRoutine(movePlayer), false);
        }

        private void BeginTransition(IEnumerator routine, bool notifySceneEvents)
        {
            IsTransitioning = true;
            StartCoroutine(TransitionRoutine(routine, notifySceneEvents));
        }

        private IEnumerator TransitionRoutine(IEnumerator routine, bool notifySceneEvents)
        {
            float previousTimeScale = Time.timeScale;
            InputManager input = InputManager.Instance;
            bool restorePlayerControls = input != null && input.PlayerControlsEnabled;
            // Pause simulation so generation/UI can continue without hidden attacks.
            Time.timeScale = 0f;
            try
            {
                input?.DisablePlayerControls();
                if (notifySceneEvents) OnSceneStartLoading?.Invoke();
                yield return routine;
            }
            finally
            {
                LoadingScreenView.Current?.Close();
                IsTransitioning = false;
                SetFadeAlpha(0f);
                Time.timeScale = previousTimeScale;
                if (restorePlayerControls && input != null) input.EnablePlayerControls();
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
                LoadingScreenView.Current?.SetStatus("게임 불러오는 중");
                yield return FadeWithDuration(0f, 0.15f);
            }
            yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            // Activation precedes Start/IStartable, which launches dungeon generation.
            yield return null;
            if (isGameScene)
            {
                LoadingScreenView.Current?.SetStatus("던전 준비 중");
                yield return WaitForDungeon(null);
                if (!dungeonWaitSucceeded)
                {
                    yield return RecoverToTitle();
                    yield break;
                }
                yield return FinishLoading(loadingStarted);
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
            LoadingScreenView.Current?.SetStatus("던전 준비 중");
            yield return FadeWithDuration(0f, 0.15f);
            // Render the loading canvas before expensive generation starts.
            yield return null;
            beginGeneration();
            yield return WaitForDungeon(dungeon);
            if (!dungeonWaitSucceeded)
            {
                yield return RecoverToTitle();
                yield break;
            }
            yield return FinishLoading(loadingStarted);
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

        private IEnumerator WaitForDungeon(DungeonManager dungeon)
        {
            dungeonWaitSucceeded = false;
            float deadline = Time.realtimeSinceStartup + Mathf.Max(1f, dungeonReadyTimeout);
            while (Time.realtimeSinceStartup < deadline)
            {
                if (dungeon == null) dungeon = FindObjectOfType<DungeonManager>();
                if (dungeon != null)
                {
                    if (dungeon.GenerationFailed) break;
                    if (dungeon.IsDungeonReady)
                    {
                        dungeonWaitSucceeded = true;
                        yield break;
                    }
                }
                yield return null;
            }
            Debug.LogError("[SceneTransition] Dungeon preparation failed or timed out; returning to Title.");
        }

        private IEnumerator FinishLoading(float loadingStarted)
        {
            yield return EnemyDeathDissolve.Prewarm();
            while (Time.realtimeSinceStartup - loadingStarted < minimumLoadingDuration) yield return null;
            yield return FadeWithDuration(1f, 0.15f);
            yield return CloseLoadingScreen();
            Physics2D.SyncTransforms();
            FindObjectOfType<FollowCamera>()?.TeleportToPlayer();
            yield return null;
            yield return FadeWithDuration(0f, fadeInDuration);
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

        private IEnumerator RoomRoutine(Action movePlayer)
        {
            yield return FadeWithDuration(1f, roomFadeOutDuration);
            movePlayer();
            Physics2D.SyncTransforms();
            FindObjectOfType<FollowCamera>()?.TeleportToPlayer();
            yield return null;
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

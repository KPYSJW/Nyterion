using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Dungeon;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.UI.Controllers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.GamePlay.Dungeon
{
    public sealed class StatueTrialEncounter : MonoBehaviour, IConditionalInteractable
    {
        public enum VisualAnimationState
        {
            Idle,
            Clear,
            Cleared,
            Fail,
            Failed
        }

        private const float LegacyLabelHeight = 2.3f;
        private const float CustomVisualLabelHeight = 4.3f;
        private const float LowTimeWarningThreshold = 10f;
        private const float HudPixelScale = 5f;
        private const float HudShadowOffsetY = -3f;
        private static readonly Color HudShadowColor = new Color32(11, 11, 18, 255);
        private static readonly Color HudNormalTextColor = new Color32(255, 243, 216, 255);
        private static readonly Color HudLowTextColor = new Color32(255, 122, 102, 255);

        private DungeonManager manager;
        private RoomFirstDungeonGenerator.Room room;
        private HashSet<Vector2Int> floor;
        private StatueTrialSettings settings;
        private StatueTrialReward reward;
        private StatueTrialSaveData state;
        private readonly Dictionary<string, EnemyData> monsters = new();
        private readonly List<CrystalDefenseEnemySaveData> restoreQueue = new();
        private StatueTrialChoiceView choice;
        private SpriteRenderer visual;
        private TextMeshPro label;
        private Canvas hudCanvas;
        private Image hudFrameImage;
        private Image hudTimeIconImage;
        private Image hudBarImage;
        private Image hudEnemyIconImage;
        private TextMeshProUGUI hudTimeShadowLabel;
        private TextMeshProUGUI hudTimeLabel;
        private TextMeshProUGUI hudEnemyShadowLabel;
        private TextMeshProUGUI hudEnemyLabel;
        private Color color;
        private bool usesCustomVisuals;
        private VisualAnimationState currentAnimState = VisualAnimationState.Idle;
        private int animationFrameIndex;
        private float animationTimer;
        private float retryAt;
        private float blockedSince = -1f;
        private float offerAt = -1f;
        private bool shuttingDown;
        private string error;
        public InteractableType Type => InteractableType.StatueTrial;
        public VisualAnimationState CurrentVisualState => currentAnimState;
        public int CurrentVisualFrameIndex => animationFrameIndex;
        public bool UsesCustomVisuals => usesCustomVisuals;
        public SpriteRenderer VisualRenderer => visual;
        public TextMeshPro StatusLabel => label;
        public Canvas BattleHudCanvas => hudCanvas;
        public Image BattleHudFrameImage => hudFrameImage;
        public Image BattleHudBarImage => hudBarImage;
        public TextMeshProUGUI BattleHudTimeLabel => hudTimeLabel;
        public TextMeshProUGUI BattleHudEnemyLabel => hudEnemyLabel;
        public StatueTrialSaveData State => state;

        public void Initialize(DungeonManager dungeon, RoomFirstDungeonGenerator.Room owner,
            HashSet<Vector2Int> tiles, DungeonData data)
        {
            manager = dungeon;
            room = owner;
            floor = tiles;
            state = room.statueState;
            state.pending ??= new List<CrystalDefenseEnemySaveData>();
            state.enemies ??= new List<CrystalDefenseEnemySaveData>();
            settings = data.statueTrialSettings != null ? data.statueTrialSettings :
                Resources.Load<StatueTrialSettings>("StatueTrialSettings");
            foreach (var monster in data.dungeonMonsters ?? new List<EnemyData>())
                if (monster != null && !string.IsNullOrEmpty(monster.enemyName)) monsters[monster.enemyName] = monster;
            if (state.battling)
            {
                restoreQueue.AddRange(state.enemies);
                if (state.remainingTime <= 0f || float.IsNaN(state.remainingTime) || float.IsInfinity(state.remainingTime))
                {
                    state.remainingTime = GetStageTimeLimit(state.completedStages);
                }
            }
            reward = settings?.rewards?.FirstOrDefault(entry => entry != null && entry.stat == state.stat);
            color = reward?.color ?? Color.white;
            usesCustomVisuals = reward != null && reward.HasCustomVisuals;
            BuildPresentation();
            PlayerHealth.OnPlayerDied += OnPlayerDied;
        }

        public float GetStageTimeLimit(int stageIndex) =>
            settings != null ? settings.GetStageTimeLimit(stageIndex) : StatueTrialSettings.DefaultStageTimeLimit;

        public bool CanInteract(Transform interactor) => !shuttingDown && settings != null &&
            !state.battling && !state.finished && !UIPanelBase.IsAnyPanelOpen && Time.timeScale > 0f &&
            manager.IsDungeonReady && manager.CurrentPlayerRoom == room && manager.IsRoomCleared(room) &&
            manager.playerObject != null && interactor == manager.playerObject.transform &&
            Vector2.Distance(interactor.position, transform.position) <= 1.5f;

        public void Interact()
        {
            if (manager.playerObject != null && CanInteract(manager.playerObject.transform)) ShowChoice();
        }

        private void ShowChoice()
        {
            if (shuttingDown || state.finished || state.battling || UIPanelBase.IsAnyPanelOpen) return;
            choice ??= StatueTrialChoiceView.Create(transform, settings.font);
            int stage = state.completedStages;
            var presentation = BuildChoicePresentation();
            choice.Show(presentation, StartStage, stage == 0 ? (System.Action)(() => { }) : ClaimReward);
        }

        public StatueTrialChoiceView.ChoicePresentation BuildChoicePresentation()
        {
            int stage = Mathf.Clamp(state.completedStages, 0, Mathf.Max(0, state.monsterCounts.Count - 1));
            return new StatueTrialChoiceView.ChoicePresentation
            {
                statueTitle = state.title,
                statDisplayName = StatName,
                bonuses = state.bonuses,
                completedStages = state.completedStages,
                nextEnemyCount = state.monsterCounts != null && stage < state.monsterCounts.Count ? state.monsterCounts[stage] : 0,
                nextTimeLimit = GetStageTimeLimit(state.completedStages),
                error = error,
                theme = settings != null ? settings.uiTheme : null,
                reward = reward
            };
        }

        private string StatName => state.stat == StatType.MaxHealth ? "최대 체력" :
            state.stat == StatType.RangedSpeed ? "공격 속도" : "공격력";

        private void StartStage()
        {
            if (shuttingDown || state.battling || state.finished || !manager.IsDungeonReady ||
                manager.CurrentPlayerRoom != room || !manager.IsRoomCleared(room) || !PlayerAlive) return;
            var available = monsters.Values.Where(monster => RoomFirstDungeonGenerator.TryFindEnemySpawnPosition(
                Prefab(monster.enemyName), floor, transform.position, out _)).ToArray();
            if (available.Length == 0)
            {
                error = "생성 가능한 몬스터가 없습니다. 설정을 확인하세요.";
                ShowChoice();
                return;
            }
            int stage = state.completedStages;
            state.pending.Clear();
            state.enemies.Clear();
            restoreQueue.Clear();
            for (int i = 0; i < state.monsterCounts[stage]; i++)
                state.pending.Add(new CrystalDefenseEnemySaveData
                {
                    enemyName = available[Random.Range(0, available.Length)].enemyName,
                    isElite = i < state.eliteCounts[stage]
                });
            state.battling = true;
            state.countdown = Mathf.Max(0f, settings.countdown);
            state.remainingTime = GetStageTimeLimit(stage);
            room.cleared = false;
            error = null;
            blockedSince = -1f;
            offerAt = -1f;
            retryAt = Time.time;
            manager.BeginStatueTrial(room);
        }

        private GameObject Prefab(string name) => manager._objectPoolManager?.pools?.Find(pool => pool.tag == name)?.prefab;
        private bool PlayerAlive => manager != null && manager.playerObject != null &&
            manager.playerObject.GetComponent<PlayerHealth>() is PlayerHealth health && health.CurrentHealth > 0f;

        private void Update()
        {
            if (shuttingDown || state == null) return;
            if (usesCustomVisuals)
            {
                StepVisualAnimation(ResolveVisualAnimationDeltaTime(Time.deltaTime, Time.unscaledDeltaTime));
            }
            if (manager == null) return;
            bool visible = manager.IsDungeonReady && manager.CurrentPlayerRoom == room;
            UpdateOverheadLabelVisibility(visible);
            if (!visible || !PlayerAlive || (SceneTransitionManager.Instance != null &&
                SceneTransitionManager.Instance.IsTransitioning))
            {
                UpdateBattleHud(false);
                return;
            }
            UpdateLabel();
            UpdateBattleHud(true);
            if (Time.timeScale <= 0f) return;
            if (offerAt >= 0f && Time.time >= offerAt && !UIPanelBase.IsAnyPanelOpen)
            {
                offerAt = -1f;
                ShowChoice();
            }
            if (!state.battling) return;
            StepBattleProgress(Time.deltaTime);
            UpdateOverheadLabelVisibility(visible);
            UpdateLabel();
            UpdateBattleHud(true);
        }

        public bool ShouldShowOverheadLabel(bool roomVisible) =>
            roomVisible && !shuttingDown && state != null && !(state.battling && state.countdown <= 0f);

        public void UpdateOverheadLabelVisibility(bool roomVisible)
        {
            if (label != null)
            {
                label.gameObject.SetActive(ShouldShowOverheadLabel(roomVisible));
            }
        }

        public void StepBattleProgress(float deltaTime)
        {
            if (shuttingDown || state == null || !state.battling || state.finished) return;
            if (Time.timeScale <= 0f) return;

            if (restoreQueue.Count > 0)
            {
                if (Time.time < retryAt) return;
                if (!Spawn(restoreQueue[0], true)) { HandleSpawnBlocked(); return; }
                restoreQueue.RemoveAt(0);
                blockedSince = -1f;
                return;
            }

            if (state.countdown > 0f)
            {
                state.countdown = Mathf.Max(0f, state.countdown - Mathf.Max(0f, deltaTime));
                return;
            }

            if (state.pending.Count > 0)
            {
                if (Time.time >= retryAt)
                {
                    if (!Spawn(state.pending[0], false)) { HandleSpawnBlocked(); return; }
                    state.pending.RemoveAt(0);
                    blockedSince = -1f;
                    retryAt = Time.time + 0.15f;
                    manager?.RequestCrystalDefenseSave();
                }
            }

            CheckCompletion();
            if (!state.battling || state.finished) return;

            if (blockedSince >= 0f) return;

            state.remainingTime = Mathf.Max(0f, state.remainingTime - Mathf.Max(0f, deltaTime));
            CheckCompletion();
            if (!state.battling || state.finished) return;

            if (state.remainingTime <= 0f)
            {
                FailTrial();
            }
        }

        private bool Spawn(CrystalDefenseEnemySaveData saved, bool restoring)
        {
            if (!monsters.TryGetValue(saved.enemyName, out var monster)) return false;
            var prefab = Prefab(saved.enemyName);
            Vector3 position = default;
            bool found = false;
            var tiles = floor.ToArray();
            for (int i = 0; i < 24; i++)
            {
                Vector3 preferred = restoring && i == 0 ? new Vector3(saved.x, saved.y) :
                    (Vector3Int)tiles[Random.Range(0, tiles.Length)] + new Vector3(0.5f, 0.5f);
                if (!RoomFirstDungeonGenerator.TryFindEnemySpawnPosition(prefab, floor, preferred, out position)) continue;
                if (!restoring && ((position - manager.playerObject.transform.position).sqrMagnitude < 9f ||
                    room.enemies.Any(enemy => enemy != null && !enemy.isDead &&
                        (enemy.transform.position - position).sqrMagnitude < 1f))) continue;
                found = true;
                break;
            }
            if (!found) return false;
            var instance = manager._objectPoolManager.SpawnFromPool(saved.enemyName, position, Quaternion.identity);
            if (instance == null) return false;
            var enemy = instance.GetComponent<EnemyBase>();
            enemy?.Initialize(monster);
            enemy?.SetElite(saved.isElite);
            if (enemy == null || enemy.aiController == null || !enemy.aiController.enabled)
            {
                enemy?.aiController?.PrepareForPoolReturn();
                manager._objectPoolManager.ReturnToPool(saved.enemyName, instance);
                return false;
            }
            if (restoring) enemy.RestoreEncounterHealth(saved.health);
            enemy.homeRoom = room;
            room.enemies.Add(enemy);
            return true;
        }

        private void HandleSpawnBlocked()
        {
            retryAt = Time.time + 1f;
            if (blockedSince < 0f) blockedSince = Time.time;
            error = "몬스터 생성 공간을 확인하고 있습니다.";
            if (Time.time - blockedSince < 10f) return;
            // A bad pool/NavMesh must not trap the player or award an unfinished stage.
            state.pending.Clear();
            restoreQueue.Clear();
            DespawnEnemies();
            state.battling = false;
            error = "생성에 실패해 이번 단계가 중단됐습니다. 다시 도전할 수 있습니다.";
            UpdateBattleHud(false);
            manager?.FinishStatueTrialStage(room);
            Debug.LogWarning("[Statue Trial] Spawn failed for 10 seconds; stage cancelled without reward.", this);
            offerAt = Time.time + 0.5f;
        }

        public void OnEnemyDefeated()
        {
            if (!state.battling) return;
            CheckCompletion();
            manager.RequestCrystalDefenseSave();
        }

        private void CheckCompletion()
        {
            if (!state.battling || restoreQueue.Count > 0 || state.pending.Count > 0 ||
                room.enemies.Any(enemy => enemy != null && !enemy.isDead)) return;
            state.battling = false;
            state.completedStages++;
            error = null;
            if (state.completedStages >= state.bonuses.Count) ClaimReward();
            else offerAt = Time.time + 0.7f;
            UpdateBattleHud(false);
            manager?.FinishStatueTrialStage(room);
        }

        private void ClaimReward()
        {
            if (state.finished || state.battling || state.rewardGranted || state.completedStages <= 0 || !PlayerAlive) return;
            var player = manager.playerObject.GetComponent<PlayerManager>();
            if (player == null) return;
            state.finished = state.rewardGranted = true;
            if (usesCustomVisuals)
            {
                SetAnimationState(VisualAnimationState.Clear);
            }
            if (state.bonuses != null && state.bonuses.Count > 0 && state.completedStages >= state.bonuses.Count)
            {
                manager.EventManager?.TriggerStatueTrialCompleted();
            }
            player.GrantStatueBonus(state.stat, state.bonuses[state.completedStages - 1]);
            manager.RequestCrystalDefenseSave();
        }

        public StatueTrialSaveData CaptureState()
        {
            if (state.battling)
            {
                state.enemies = new List<CrystalDefenseEnemySaveData>(restoreQueue);
                foreach (var enemy in room.enemies)
                    if (enemy != null && !enemy.isDead)
                        state.enemies.Add(new CrystalDefenseEnemySaveData
                        {
                            enemyName = enemy.enemyData.enemyName, isElite = enemy.IsElite,
                            health = enemy.CurrentHealth, x = enemy.transform.position.x, y = enemy.transform.position.y
                        });
            }
            else state.enemies.Clear();
            return state;
        }

        private void OnPlayerDied()
        {
            FailTrial();
        }

        private void FailTrial()
        {
            if (state == null || !state.battling || state.finished || shuttingDown) return;
            state.battling = false;
            state.finished = state.failed = true;
            offerAt = -1f;
            if (usesCustomVisuals)
            {
                SetAnimationState(VisualAnimationState.Fail);
            }
            state.pending.Clear();
            restoreQueue.Clear();
            DespawnEnemies();
            UpdateBattleHud(false);
            manager?.FinishStatueTrialStage(room);
        }

        private void DespawnEnemies()
        {
            foreach (var enemy in room.enemies.ToArray())
                if (enemy != null && !enemy.isDead) enemy.DespawnWithDeathPresentation();
            room.enemies.Clear();
        }

        public void Shutdown()
        {
            shuttingDown = true;
            choice?.Close();
            UpdateBattleHud(false);
            if (state != null && state.battling)
            {
                CaptureState();
                foreach (var enemy in room.enemies.ToArray())
                {
                    if (enemy == null || enemy.isDead) continue;
                    enemy.aiController?.PrepareForPoolReturn();
                    enemy.homeRoom = null;
                    manager._objectPoolManager.ReturnToPool(enemy.enemyData.enemyName, enemy.gameObject);
                }
                room.enemies.Clear();
            }
        }

        private void OnDestroy()
        {
            PlayerHealth.OnPlayerDied -= OnPlayerDied;
            choice?.Close();
            if (hudCanvas != null)
            {
                hudCanvas.enabled = false;
            }
        }

        private void BuildPresentation()
        {
            int layer = LayerMask.NameToLayer("Interactable");
            if (layer >= 0) gameObject.layer = layer;
            var trigger = gameObject.AddComponent<CircleCollider2D>();
            trigger.radius = 0.8f;
            trigger.isTrigger = true;
            var body = new GameObject("StatueVisual", typeof(SpriteRenderer));
            body.transform.SetParent(transform, false);
            visual = body.GetComponent<SpriteRenderer>();
            if (usesCustomVisuals)
            {
                ApplyInitialAnimationState();
                Nytherion.GamePlay.Rendering.GroundDepthSorting.Attach(body, visual, null, rootIsFoot: true);
            }
            else
            {
                visual.sprite = settings != null ? settings.sprite : null;
                if (settings != null && settings.animator != null)
                    body.AddComponent<Animator>().runtimeAnimatorController = settings.animator;
                Nytherion.GamePlay.Rendering.GroundDepthSorting.Attach(body, visual, trigger);
            }
            UpdateVisualColor();
            var text = new GameObject("StatueStatus", typeof(TextMeshPro));
            text.transform.SetParent(transform, false);
            text.transform.localPosition = new Vector3(0, usesCustomVisuals ? CustomVisualLabelHeight : LegacyLabelHeight, 0);
            label = text.GetComponent<TextMeshPro>();
            if (settings != null && settings.font != null) label.font = settings.font;
            label.fontSize = 2.3f;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(9, 2);
            label.sortingOrder = 500;
            label.gameObject.SetActive(false);

            BuildBattleHud();
        }

        private void BuildBattleHud()
        {
            var theme = settings != null ? settings.uiTheme : null;
            TMP_FontAsset boldFont = theme?.boldFont != null ? theme.boldFont
                : settings != null && settings.font != null ? settings.font : TMP_Settings.defaultFontAsset;

            var hud = new GameObject("StatueTrialHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            hud.transform.SetParent(transform, false);
            hudCanvas = hud.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 45;
            hudCanvas.enabled = false;

            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var frameObj = new GameObject("HudFrame", typeof(RectTransform), typeof(Image));
            frameObj.transform.SetParent(hud.transform, false);
            hudFrameImage = frameObj.GetComponent<Image>();
            hudFrameImage.sprite = theme?.hudFrameSprite;
            hudFrameImage.color = hudFrameImage.sprite != null ? Color.white : new Color(0.03f, 0.06f, 0.09f, 0.9f);
            hudFrameImage.raycastTarget = false;
            var frameRect = hudFrameImage.rectTransform;
            frameRect.anchorMin = frameRect.anchorMax = new Vector2(0.5f, 1f);
            frameRect.pivot = new Vector2(0.5f, 1f);
            frameRect.anchoredPosition = new Vector2(0f, -28f);
            frameRect.sizeDelta = new Vector2(150f * HudPixelScale, 25f * HudPixelScale);

            hudTimeIconImage = CreateHudImage(frameRect, "IconTime", 8f, 6f, 11f, 13f, theme?.timeIcon);

            hudBarImage = CreateHudImage(frameRect, "TimerBar", 23f, 10f, 60f, 5f, reward?.hudBarSprite);
            hudBarImage.type = Image.Type.Filled;
            hudBarImage.fillMethod = Image.FillMethod.Horizontal;
            hudBarImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            hudBarImage.fillAmount = 1f;

            CreateHudShadowedLabel(frameRect, "TimeText", 98f, 12f, 120f, 52f, boldFont, 36f,
                out hudTimeShadowLabel, out hudTimeLabel);

            hudEnemyIconImage = CreateHudImage(frameRect, "IconEnemy", 116f, 6f, 13f, 13f, theme?.enemyIcon);

            CreateHudShadowedLabel(frameRect, "EnemyText", 136f, 12f, 100f, 52f, boldFont, 36f,
                out hudEnemyShadowLabel, out hudEnemyLabel);
        }

        private static Image CreateHudImage(RectTransform parent, string name, float dotX, float dotY, float dotW, float dotH, Sprite sprite)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(dotX * HudPixelScale, -dotY * HudPixelScale);
            rect.sizeDelta = new Vector2(dotW * HudPixelScale, dotH * HudPixelScale);
            var image = obj.GetComponent<Image>();
            image.sprite = sprite;
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static void CreateHudShadowedLabel(RectTransform parent, string name, float dotX, float dotY,
            float width, float height, TMP_FontAsset font, float fontSize,
            out TextMeshProUGUI shadow, out TextMeshProUGUI main)
        {
            var holder = new GameObject(name, typeof(RectTransform));
            holder.transform.SetParent(parent, false);
            var rect = holder.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(dotX * HudPixelScale, -dotY * HudPixelScale);
            rect.sizeDelta = new Vector2(width, height);

            shadow = CreateHudTextChild(rect, "Shadow", new Vector2(0f, HudShadowOffsetY), font, fontSize, HudShadowColor);
            main = CreateHudTextChild(rect, "Text", Vector2.zero, font, fontSize, HudNormalTextColor);
        }

        private static TextMeshProUGUI CreateHudTextChild(RectTransform parent, string name, Vector2 offset,
            TMP_FontAsset font, float fontSize, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offset;
            rect.offsetMax = offset;
            var text = obj.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public void UpdateBattleHud(bool roomVisible)
        {
            if (hudCanvas == null) return;
            bool show = roomVisible && !shuttingDown && state != null && state.battling && !state.finished;
            hudCanvas.enabled = show;
            if (!show) return;

            var theme = settings != null ? settings.uiTheme : null;
            float stageLimit = Mathf.Max(0.01f, GetStageTimeLimit(state.completedStages));
            bool inCountdown = state.countdown > 0f;
            float displaySeconds = inCountdown ? stageLimit : Mathf.Max(0f, state.remainingTime);
            bool isLow = !inCountdown && displaySeconds <= LowTimeWarningThreshold;

            if (hudBarImage != null)
            {
                hudBarImage.sprite = isLow && theme?.hudBarLowSprite != null
                    ? theme.hudBarLowSprite
                    : reward?.hudBarSprite;
                hudBarImage.fillAmount = inCountdown ? 1f : Mathf.Clamp01(displaySeconds / stageLimit);
            }

            string timeText = $"{Mathf.CeilToInt(displaySeconds)}초";
            hudTimeShadowLabel.text = timeText;
            hudTimeLabel.text = timeText;
            hudTimeLabel.color = isLow ? HudLowTextColor : HudNormalTextColor;

            string enemyText = GetRemainingEnemyCount().ToString();
            hudEnemyShadowLabel.text = enemyText;
            hudEnemyLabel.text = enemyText;
        }

        public void ForceRefreshHudTextMeshes()
        {
            hudTimeShadowLabel?.ForceMeshUpdate(true, true);
            hudTimeLabel?.ForceMeshUpdate(true, true);
            hudEnemyShadowLabel?.ForceMeshUpdate(true, true);
            hudEnemyLabel?.ForceMeshUpdate(true, true);
        }

        private int GetRemainingEnemyCount() =>
            restoreQueue.Count + state.pending.Count + room.enemies.Count(enemy => enemy != null && !enemy.isDead);

        private void ApplyInitialAnimationState()
        {
            if (state != null && state.failed)
            {
                SetAnimationState(VisualAnimationState.Failed);
            }
            else if (state != null && state.rewardGranted)
            {
                SetAnimationState(VisualAnimationState.Cleared);
            }
            else
            {
                SetAnimationState(VisualAnimationState.Idle);
            }
        }

        public void TriggerClearPresentation()
        {
            if (usesCustomVisuals)
            {
                SetAnimationState(VisualAnimationState.Clear);
            }
        }

        public void TriggerFailPresentation()
        {
            if (usesCustomVisuals)
            {
                SetAnimationState(VisualAnimationState.Fail);
            }
        }

        // 플레이어 사망 시 DeathScreenView가 Time.timeScale을 0으로 유지하므로 Fail/Failed 연출만 unscaledDeltaTime으로 진행합니다.
        public float ResolveVisualAnimationDeltaTime(float scaledDeltaTime, float unscaledDeltaTime)
        {
            if (currentAnimState == VisualAnimationState.Fail || currentAnimState == VisualAnimationState.Failed)
            {
                return Mathf.Min(Mathf.Max(0f, unscaledDeltaTime), Time.maximumDeltaTime);
            }

            return scaledDeltaTime;
        }

        public void StepVisualAnimation(float deltaTime)
        {
            if (!usesCustomVisuals || visual == null) return;
            UpdateVisualColor();

            var clip = GetAnimationClip(currentAnimState);
            if (clip == null || !clip.HasFrames) return;

            if (deltaTime <= 0f)
            {
                visual.sprite = clip.frames[Mathf.Clamp(animationFrameIndex, 0, clip.FrameCount - 1)];
                return;
            }

            animationTimer += deltaTime;
            int safetySteps = 0;
            while (safetySteps < 128)
            {
                safetySteps++;
                float frameDuration = clip.GetFrameDuration(animationFrameIndex);
                if (animationTimer < frameDuration) break;

                animationTimer -= frameDuration;
                animationFrameIndex++;
                if (animationFrameIndex < clip.FrameCount) continue;

                if (clip.loop)
                {
                    animationFrameIndex = 0;
                }
                else
                {
                    VisualAnimationState nextState = currentAnimState == VisualAnimationState.Clear
                        ? VisualAnimationState.Cleared
                        : currentAnimState == VisualAnimationState.Fail
                            ? VisualAnimationState.Failed
                            : VisualAnimationState.Idle;
                    SetAnimationState(nextState);
                    return;
                }
            }

            visual.sprite = clip.frames[Mathf.Clamp(animationFrameIndex, 0, clip.FrameCount - 1)];
        }

        private void SetAnimationState(VisualAnimationState requestedState)
        {
            VisualAnimationState resolvedState = requestedState;
            StatueTrialFrameAnimation clip = GetAnimationClip(resolvedState);

            if (clip == null || !clip.HasFrames)
            {
                if (resolvedState == VisualAnimationState.Clear)
                {
                    resolvedState = VisualAnimationState.Cleared;
                    clip = GetAnimationClip(resolvedState);
                }
                else if (resolvedState == VisualAnimationState.Fail)
                {
                    resolvedState = VisualAnimationState.Failed;
                    clip = GetAnimationClip(resolvedState);
                }

                if (clip == null || !clip.HasFrames)
                {
                    resolvedState = VisualAnimationState.Idle;
                    clip = GetAnimationClip(resolvedState);
                }
            }

            currentAnimState = resolvedState;
            animationFrameIndex = 0;
            animationTimer = 0f;

            if (visual != null && clip != null && clip.HasFrames)
            {
                visual.sprite = clip.frames[0];
            }

            UpdateVisualColor();
        }

        private StatueTrialFrameAnimation GetAnimationClip(VisualAnimationState animState)
        {
            if (reward == null) return null;
            return animState switch
            {
                VisualAnimationState.Clear => reward.clearAnimation,
                VisualAnimationState.Cleared => reward.clearedAnimation,
                VisualAnimationState.Fail => reward.failAnimation,
                VisualAnimationState.Failed => reward.failedAnimation,
                _ => reward.idleAnimation
            };
        }

        private void UpdateVisualColor()
        {
            if (visual == null) return;
            visual.color = usesCustomVisuals
                ? Color.white
                : (state != null && state.finished ? color * new Color(0.5f, 0.5f, 0.5f, 1f) : color);
        }

        private void UpdateLabel()
        {
            UpdateVisualColor();
            string status;
            if (state.failed) status = "시련 실패";
            else if (state.rewardGranted) status = $"{StatName} +{state.bonuses[state.completedStages - 1] * 100f:0.#}% 획득";
            else if (state.battling)
                status = state.countdown > 0f ? $"{Mathf.CeilToInt(state.countdown)}초 후 시련 시작" :
                    $"{state.completedStages + 1}단계 · 남은 적 {GetRemainingEnemyCount()} · {Mathf.CeilToInt(Mathf.Max(0f, state.remainingTime))}초";
            else status = manager.IsRoomCleared(room) ? "근처에서 F · 시련 확인" : "방의 몬스터를 먼저 처치하세요";
            label.text = $"{state.title}\n{status}";
        }
    }
}

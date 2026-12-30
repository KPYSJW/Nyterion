using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Dungeon;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.GamePlay.Dungeon
{
    public sealed class CrystalDefenseEncounter : MonoBehaviour, IConditionalInteractable
    {
        private DungeonManager manager;
        private DungeonData data;
        private RoomFirstDungeonGenerator.Room room;
        private HashSet<Vector2Int> floor;
        private CrystalDefenseSaveData state;
        private readonly Dictionary<string, EnemyData> monsters = new();
        private readonly List<Vector3> spawnPoints = new();
        private Canvas canvas;
        private TextMeshProUGUI healthLabel;
        private TextMeshProUGUI statusLabel;
        private Image healthFill;
        private SpriteRenderer visual;
        private int restoredEnemies;
        private bool restorationComplete;
        private bool shuttingDown;
        private bool spawnBlocked;
        private float retryAt;
        private float lastTickAt;
        private static Sprite whiteSprite;

        public InteractableType Type => InteractableType.CrystalDefense;
        public bool HasStarted => state != null && state.started;
        public bool IsDefending => HasStarted && !state.finished && state.elapsed >= 0f &&
            restorationComplete && manager.IsDungeonReady && manager.CurrentPlayerRoom == room;
        public float PlayerEngageDistance => Mathf.Max(0f, data.crystalPlayerEngageDistance);

        public void Initialize(DungeonManager dungeon, RoomFirstDungeonGenerator.Room owner,
            HashSet<Vector2Int> tiles, DungeonData settings)
        {
            manager = dungeon;
            room = owner;
            floor = tiles;
            data = settings;
            lastTickAt = Time.time;
            state = room.crystalState ?? new CrystalDefenseSaveData
            {
                health = Mathf.Max(1f, data.crystalMaxHealth),
                maxHealth = Mathf.Max(1f, data.crystalMaxHealth)
            };
            room.crystalState = state;
            restorationComplete = !state.started || state.finished || state.enemies.Count == 0;
            foreach (var monster in data.dungeonMonsters ?? new List<EnemyData>())
                if (monster != null && !string.IsNullOrEmpty(monster.enemyName))
                    monsters[monster.enemyName] = monster;

            foreach (var tile in floor)
            {
                var point = new Vector3(tile.x + 0.5f, tile.y + 0.5f);
                if ((point - transform.position).sqrMagnitude >= 9f) spawnPoints.Add(point);
            }
            BuildPresentation();
        }

        public bool CanInteract(Transform interactor)
        {
            return !shuttingDown && !room.cleared && !state.started && manager.IsDungeonReady &&
                manager.CurrentPlayerRoom == room && manager.playerObject != null &&
                interactor == manager.playerObject.transform &&
                Vector2.Distance(interactor.position, transform.position) <= 1.5f;
        }

        public void Interact()
        {
            if (manager.playerObject == null || !CanInteract(manager.playerObject.transform)) return;
            var available = monsters.Values.Where(CanSpawn).ToList();
            if (available.Count == 0 || spawnPoints.Count == 0)
            {
                Debug.LogError("[Crystal Defense] 이 방에 생성 가능한 몬스터가 없습니다. DungeonData와 오브젝트 풀, NavMesh를 확인하세요.", this);
                return;
            }

            state.duration = Mathf.Max(1f, data.crystalDefenseDuration);
            state.elapsed = -Mathf.Max(0f, data.crystalStartCountdown);
            state.maxHealth = state.health = Mathf.Max(1f, data.crystalMaxHealth);
            state.rewardCurrency = data.crystalRewardCurrency;
            state.baseReward = Mathf.Max(0, data.crystalBaseReward);
            state.bonusReward = Mathf.Max(0, data.crystalBonusReward);
            float lastSpawn = state.duration - Mathf.Clamp(data.crystalFinalSpawnLeadTime, 0.5f, state.duration);
            float interval = Mathf.Max(0.5f, data.crystalSpawnInterval);
            int waveCount = Mathf.FloorToInt(lastSpawn / interval) + 1;
            for (int i = 0; i < waveCount; i++)
            {
                var wave = new CrystalDefenseWaveSaveData { time = i * interval };
                float progress = waveCount > 1 ? (float)i / (waveCount - 1) : 0f;
                int first = Mathf.Max(1, data.crystalFirstWaveCount);
                int last = Mathf.Max(first, data.crystalLastWaveCount);
                int count = Mathf.RoundToInt(Mathf.Lerp(first, last, progress));
                for (int j = 0; j < count; j++)
                    wave.monsters.Add(available[Random.Range(0, available.Count)].enemyName);
                state.waves.Add(wave);
            }
            state.started = true;
            lastTickAt = Time.time;
            manager.BeginCrystalDefense(room);
        }

        private bool CanSpawn(EnemyData monster)
        {
            var prefab = manager._objectPoolManager?.pools?.Find(pool => pool.tag == monster.enemyName)?.prefab;
            return RoomFirstDungeonGenerator.TryFindEnemySpawnPosition(prefab, floor,
                transform.position, out _);
        }

        private void Update()
        {
            if (shuttingDown || state == null) return;
            bool visible = manager.IsDungeonReady && manager.CurrentPlayerRoom == room;
            canvas.enabled = visible;
            if (!visible)
            {
                lastTickAt = Time.time;
                return;
            }
            UpdatePresentation();
            if (Time.timeScale <= 0f || (SceneTransitionManager.Instance != null &&
                SceneTransitionManager.Instance.IsTransitioning))
            {
                lastTickAt = Time.time;
                return;
            }
            var playerHealth = manager.playerObject.GetComponent<PlayerHealth>();
            if (playerHealth != null && playerHealth.CurrentHealth <= 0f)
            {
                lastTickAt = Time.time;
                return;
            }
            if (state.finished)
            {
                TryGrantReward();
                return;
            }
            if (!state.started || !RestoreEnemies())
            {
                lastTickAt = Time.time;
                return;
            }

            float previousElapsed = state.elapsed;
            state.elapsed += Mathf.Max(0f, Time.time - lastTickAt);
            lastTickAt = Time.time;
            if (state.elapsed < 0f) return;
            if (Time.time < retryAt)
            {
                state.elapsed = previousElapsed;
                return;
            }

            while (state.nextWave < state.waves.Count && state.waves[state.nextWave].time <= state.elapsed)
            {
                var wave = state.waves[state.nextWave];
                while (state.nextWaveEnemy < wave.monsters.Count)
                {
                    if (!SpawnEnemy(wave.monsters[state.nextWaveEnemy], null))
                    {
                        // Preserve a partially spawned wave and its timer until space is available.
                        state.elapsed = previousElapsed;
                        retryAt = Time.time + 0.5f;
                        if (!spawnBlocked) Debug.LogWarning("[Crystal Defense] 몬스터 스폰을 재시도합니다. 빈 바닥과 몬스터 설정을 확인하세요.", this);
                        spawnBlocked = true;
                        return;
                    }
                    state.nextWaveEnemy++;
                }
                state.nextWave++;
                state.nextWaveEnemy = 0;
                spawnBlocked = false;
                manager.RequestCrystalDefenseSave();
            }
            CheckCompletion();
        }

        private bool RestoreEnemies()
        {
            if (restorationComplete) return true;
            if (Time.time < retryAt) return false;
            while (restoredEnemies < state.enemies.Count)
            {
                var saved = state.enemies[restoredEnemies];
                if (!SpawnEnemy(saved.enemyName, saved))
                {
                    retryAt = Time.time + 1f;
                    if (!spawnBlocked) Debug.LogError("[Crystal Defense] 저장된 몬스터 복원에 실패했습니다. 몬스터 목록과 풀 설정을 확인하세요.", this);
                    spawnBlocked = true;
                    return false;
                }
                restoredEnemies++;
            }
            restorationComplete = true;
            spawnBlocked = false;
            return true;
        }

        private bool SpawnEnemy(string enemyName, CrystalDefenseEnemySaveData saved)
        {
            if (!monsters.TryGetValue(enemyName, out var monster)) return false;
            var pool = manager._objectPoolManager;
            var prefab = pool?.pools?.Find(entry => entry.tag == enemyName)?.prefab;
            Vector3 position = default;
            bool found = false;
            int attempts = saved != null ? 1 : Mathf.Min(24, spawnPoints.Count);
            for (int i = 0; i < attempts; i++)
            {
                Vector3 preferred = saved != null ? new Vector3(saved.x, saved.y) :
                    spawnPoints[Random.Range(0, spawnPoints.Count)];
                if (!RoomFirstDungeonGenerator.TryFindEnemySpawnPosition(prefab, floor, preferred, out position))
                    continue;
                if (saved == null && ((position - transform.position).sqrMagnitude < 9f ||
                    (position - manager.playerObject.transform.position).sqrMagnitude < 4f ||
                    room.enemies.Any(enemy => enemy != null && !enemy.isDead &&
                        (enemy.transform.position - position).sqrMagnitude < 1f))) continue;
                found = true;
                break;
            }
            if (!found) return false;
            var instance = pool.SpawnFromPool(enemyName, position, Quaternion.identity);
            if (instance == null) return false;
            var enemy = instance.GetComponent<EnemyBase>();
            if (enemy != null)
            {
                enemy.Initialize(monster);
                enemy.SetElite(saved != null ? saved.isElite : Random.value < Mathf.Clamp01(data.eliteSpawnChance));
            }
            if (enemy == null || enemy.aiController == null || !enemy.aiController.enabled)
            {
                enemy?.aiController?.PrepareForPoolReturn();
                pool.ReturnToPool(enemyName, instance);
                return false;
            }
            if (saved != null) enemy.RestoreEncounterHealth(saved.health);
            enemy.homeRoom = room;
            enemy.aiController.DefenseCrystal = this;
            room.enemies.Add(enemy);
            return true;
        }

        public void OnEnemyDefeated()
        {
            if (!state.started || state.finished) return;
            CheckCompletion();
            if (!state.finished) manager.RequestCrystalDefenseSave();
        }

        private void CheckCompletion()
        {
            if (!restorationComplete || state.nextWave < state.waves.Count ||
                room.enemies.Any(enemy => enemy != null && !enemy.isDead)) return;
            state.finished = true;
            manager.EventManager?.TriggerCrystalDefenseSucceeded();
            state.elapsed += Mathf.Max(0f, Time.time - lastTickAt);
            lastTickAt = Time.time;
            state.bonusEarned = state.elapsed <= state.duration;
            room.cleared = true;
            TryGrantReward();
            manager.FinishCrystalDefense(room);
        }

        public void TakeDamage(float damageAmount, bool isChain = false)
        {
            if (!IsDefending || damageAmount <= 0f) return;
            state.health = Mathf.Max(0f, state.health - damageAmount);
            if (state.health > 0f)
            {
                manager.RequestCrystalDefenseSave();
                return;
            }
            state.finished = state.failed = true;
            room.cleared = true;
            visual.enabled = false;
            DespawnEnemies(playDeathPresentation: true);
            var health = manager.playerObject.GetComponent<PlayerHealth>();
            if (health != null)
                health.TakeDamage(health.MaxHealth * Mathf.Clamp01(data.crystalBreakPlayerDamageFraction), transform.position);
            manager.FinishCrystalDefense(room);
        }

        private void TryGrantReward()
        {
            if (!state.finished || state.failed || state.rewardGranted) return;
            int amount = state.baseReward + (state.bonusEarned ? state.bonusReward : 0);
            // Mark before currency events so a reentrant save cannot duplicate the reward.
            state.rewardGranted = true;
            if (!manager.GrantCrystalReward(state.rewardCurrency, amount))
            {
                state.rewardGranted = false;
                return;
            }
            manager.RequestCrystalDefenseSave();
        }

        public CrystalDefenseSaveData CaptureState()
        {
            if (restorationComplete)
            {
                state.enemies.Clear();
                foreach (var enemy in room.enemies)
                    if (enemy != null && !enemy.isDead)
                        state.enemies.Add(new CrystalDefenseEnemySaveData
                        {
                            enemyName = enemy.enemyData.enemyName,
                            health = enemy.CurrentHealth,
                            isElite = enemy.IsElite,
                            x = enemy.transform.position.x,
                            y = enemy.transform.position.y
                        });
            }
            return state;
        }

        private void DespawnEnemies(bool playDeathPresentation = false)
        {
            foreach (var enemy in room.enemies.ToArray())
            {
                if (enemy == null || enemy.isDead) continue;
                if (playDeathPresentation)
                {
                    enemy.DespawnWithDeathPresentation();
                    continue;
                }
                enemy.aiController?.PrepareForPoolReturn();
                enemy.homeRoom = null;
                if (manager._objectPoolManager != null)
                    manager._objectPoolManager.ReturnToPool(enemy.enemyData.enemyName, enemy.gameObject);
                else enemy.gameObject.SetActive(false);
            }
            room.enemies.Clear();
        }

        public void Shutdown()
        {
            shuttingDown = true;
            DespawnEnemies();
            if (canvas != null) canvas.enabled = false;
        }

        private void BuildPresentation()
        {
            if (whiteSprite == null)
                whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1),
                    new Vector2(0.5f, 0.5f), 1f);
            gameObject.layer = LayerMask.NameToLayer("Interactable");
            var interaction = gameObject.AddComponent<CircleCollider2D>();
            interaction.radius = 0.65f;
            interaction.isTrigger = true;
            var body = new GameObject("CrystalBody", typeof(CircleCollider2D), typeof(Rigidbody2D));
            body.transform.SetParent(transform, false);
            body.GetComponent<CircleCollider2D>().radius = 0.65f;
            body.GetComponent<CircleCollider2D>().isTrigger = true;
            body.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;

            var crystal = new GameObject("Crystal", typeof(SpriteRenderer));
            crystal.transform.SetParent(transform, false);
            visual = crystal.GetComponent<SpriteRenderer>();
            visual.sprite = data.crystalSprite != null ? data.crystalSprite : whiteSprite;
            if (data.crystalSprite == null)
            {
                crystal.transform.localRotation = Quaternion.Euler(0, 0, 45);
                crystal.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
                visual.color = new Color(0.25f, 0.9f, 1f);
            }
            visual.enabled = !state.failed;
            Nytherion.GamePlay.Rendering.GroundDepthSorting.Attach(crystal, visual, body.GetComponent<Collider2D>());

            var hud = new GameObject("CrystalDefenseHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            hud.transform.SetParent(transform, false);
            canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 45;
            canvas.enabled = false;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var panel = new GameObject("Status", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(hud.transform, false);
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0, -28);
            panelRect.sizeDelta = new Vector2(540, 112);
            panel.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.09f, 0.9f);
            panel.GetComponent<Image>().raycastTarget = false;
            healthLabel = CreateLabel(panel.transform, "Health", new Vector2(0, -20), 25);
            statusLabel = CreateLabel(panel.transform, "Status", new Vector2(0, -77), 23);

            var track = new GameObject("HealthTrack", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(panel.transform, false);
            var trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = trackRect.anchorMax = new Vector2(0.5f, 1f);
            trackRect.anchoredPosition = new Vector2(0, -48);
            trackRect.sizeDelta = new Vector2(490, 10);
            track.GetComponent<Image>().color = new Color(0.15f, 0.2f, 0.24f);
            track.GetComponent<Image>().raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            healthFill = fill.GetComponent<Image>();
            healthFill.sprite = whiteSprite;
            healthFill.type = Image.Type.Filled;
            healthFill.fillMethod = Image.FillMethod.Horizontal;
            healthFill.fillOrigin = 0;
            healthFill.color = new Color(0.25f, 0.85f, 1f);
            healthFill.raycastTarget = false;
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, Vector2 position, int size)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(parent, false);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            text.rectTransform.anchoredPosition = position;
            text.rectTransform.sizeDelta = new Vector2(520, 36);
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }

        private void UpdatePresentation()
        {
            healthLabel.text = $"수정 HP  {Mathf.CeilToInt(state.health)} / {Mathf.CeilToInt(state.maxHealth)}";
            healthFill.fillAmount = state.health / Mathf.Max(1f, state.maxHealth);
            if (state.finished)
            {
                if (state.failed) statusLabel.text = "수정 파괴 · 방어 실패";
                else if (!state.rewardGranted) statusLabel.text = "방어 성공 · 보상 지급 대기";
                else statusLabel.text = state.bonusEarned ? "방어 성공 · 기본 + 추가 보상 획득" : "방어 성공 · 기본 보상 획득";
                return;
            }
            if (!state.started) statusLabel.text = "수정 근처에서 F · 방어 시작";
            else if (spawnBlocked) statusLabel.text = "몬스터 스폰 대기 중";
            else if (state.elapsed < 0f) statusLabel.text = $"{Mathf.CeilToInt(-state.elapsed)}초 후 시작";
            else
            {
                int remaining = room.enemies.Count(enemy => enemy != null && !enemy.isDead);
                for (int i = state.nextWave; i < state.waves.Count; i++)
                    remaining += state.waves[i].monsters.Count;
                remaining -= state.nextWaveEnemy;
                statusLabel.text = state.elapsed <= state.duration
                    ? $"추가 보상 제한 {Mathf.Max(0f, state.duration - state.elapsed):0.0}초 · 남은 몬스터 {remaining}"
                    : $"수정을 지키며 남은 몬스터 {remaining}마리 처치";
            }
        }
    }
}

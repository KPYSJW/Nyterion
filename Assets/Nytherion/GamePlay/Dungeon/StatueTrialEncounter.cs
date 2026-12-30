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

namespace Nytherion.GamePlay.Dungeon
{
    public sealed class StatueTrialEncounter : MonoBehaviour, IConditionalInteractable
    {
        private DungeonManager manager;
        private RoomFirstDungeonGenerator.Room room;
        private HashSet<Vector2Int> floor;
        private StatueTrialSettings settings;
        private StatueTrialSaveData state;
        private readonly Dictionary<string, EnemyData> monsters = new();
        private readonly List<CrystalDefenseEnemySaveData> restoreQueue = new();
        private StatueTrialChoiceView choice;
        private SpriteRenderer visual;
        private TextMeshPro label;
        private Color color;
        private float retryAt;
        private float blockedSince = -1f;
        private float offerAt = -1f;
        private bool shuttingDown;
        private string error;
        public InteractableType Type => InteractableType.StatueTrial;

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
            if (state.battling) restoreQueue.AddRange(state.enemies);
            var reward = settings?.rewards?.FirstOrDefault(entry => entry != null && entry.stat == state.stat);
            color = reward?.color ?? Color.white;
            BuildPresentation();
            PlayerHealth.OnPlayerDied += OnPlayerDied;
        }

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
            string progression = string.Join(" → ", state.bonuses.Select(value => $"+{value * 100f:0.#}%"));
            int stage = state.completedStages;
            string message = $"<b>{state.title}</b>\n{StatName}  {progression}\n\n";
            message += stage == 0 ? "몬스터를 처치하고 단계마다 도전 여부를 선택하세요.\n" :
                $"{stage}단계 성공 · 지금 종료하면 {StatName} +{state.bonuses[stage - 1] * 100f:0.#}%\n";
            message += $"다음 시련  {state.monsterCounts[stage]}마리 (엘리트 {state.eliteCounts[stage]}마리 포함)\n" +
                "사망하면 아직 수령하지 않은 석상 보상을 잃습니다.\n보상은 이번 던전 동안 유지됩니다.";
            if (!string.IsNullOrEmpty(error)) message += $"\n<color=#FFBB77>{error}</color>";
            choice.Show(message, stage == 0 ? "도전하기" : "다음 시련 도전", stage == 0 ? "떠나기" : "보상 받고 종료",
                StartStage, stage == 0 ? (System.Action)(() => { }) : ClaimReward);
        }

        private string StatName => state.stat == StatType.MaxHealth ? "최대 체력" :
            state.stat == StatType.RangedSpeed ? "공격속도" : "공격력";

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
            room.cleared = false;
            error = null;
            blockedSince = -1f;
            retryAt = Time.time;
            manager.BeginStatueTrial(room);
        }

        private GameObject Prefab(string name) => manager._objectPoolManager?.pools?.Find(pool => pool.tag == name)?.prefab;
        private bool PlayerAlive => manager.playerObject != null &&
            manager.playerObject.GetComponent<PlayerHealth>() is PlayerHealth health && health.CurrentHealth > 0f;

        private void Update()
        {
            if (shuttingDown || state == null) return;
            bool visible = manager.IsDungeonReady && manager.CurrentPlayerRoom == room;
            label.gameObject.SetActive(visible);
            if (!visible || !PlayerAlive || (SceneTransitionManager.Instance != null &&
                SceneTransitionManager.Instance.IsTransitioning)) return;
            UpdateLabel();
            if (Time.timeScale <= 0f) return;
            if (offerAt >= 0f && Time.time >= offerAt && !UIPanelBase.IsAnyPanelOpen)
            {
                offerAt = -1f;
                ShowChoice();
            }
            if (!state.battling) return;
            if (restoreQueue.Count > 0)
            {
                if (Time.time < retryAt) return;
                if (!Spawn(restoreQueue[0], true)) { HandleSpawnBlocked(); return; }
                restoreQueue.RemoveAt(0);
                blockedSince = -1f;
                return;
            }
            state.countdown = Mathf.Max(0f, state.countdown - Time.deltaTime);
            if (state.countdown > 0f || Time.time < retryAt) return;
            if (state.pending.Count > 0)
            {
                if (!Spawn(state.pending[0], false)) { HandleSpawnBlocked(); return; }
                state.pending.RemoveAt(0);
                blockedSince = -1f;
                retryAt = Time.time + 0.15f;
                manager.RequestCrystalDefenseSave();
            }
            CheckCompletion();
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
            manager.FinishStatueTrialStage(room);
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
            manager.FinishStatueTrialStage(room);
        }

        private void ClaimReward()
        {
            if (state.finished || state.battling || state.rewardGranted || state.completedStages <= 0 || !PlayerAlive) return;
            var player = manager.playerObject.GetComponent<PlayerManager>();
            if (player == null) return;
            state.finished = state.rewardGranted = true;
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
            if (!state.battling || shuttingDown) return;
            state.battling = false;
            state.finished = state.failed = true;
            state.pending.Clear();
            restoreQueue.Clear();
            DespawnEnemies();
            manager.FinishStatueTrialStage(room);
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
            visual.sprite = settings != null ? settings.sprite : null;
            if (settings != null && settings.animator != null)
                body.AddComponent<Animator>().runtimeAnimatorController = settings.animator;
            Nytherion.GamePlay.Rendering.GroundDepthSorting.Attach(body, visual, trigger);
            var text = new GameObject("StatueStatus", typeof(TextMeshPro));
            text.transform.SetParent(transform, false);
            text.transform.localPosition = new Vector3(0, 2.3f, 0);
            label = text.GetComponent<TextMeshPro>();
            if (settings != null && settings.font != null) label.font = settings.font;
            label.fontSize = 2.3f;
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta = new Vector2(9, 2);
            label.sortingOrder = 500;
            label.gameObject.SetActive(false);
        }

        private void UpdateLabel()
        {
            visual.color = state.finished ? color * new Color(0.5f, 0.5f, 0.5f, 1f) : color;
            string status;
            if (state.failed) status = "시련 실패";
            else if (state.rewardGranted) status = $"{StatName} +{state.bonuses[state.completedStages - 1] * 100f:0.#}% 획득";
            else if (state.battling)
                status = state.countdown > 0f ? $"{Mathf.CeilToInt(state.countdown)}초 후 시련 시작" :
                    $"{state.completedStages + 1}단계 · 남은 적 {restoreQueue.Count + state.pending.Count + room.enemies.Count(enemy => enemy != null && !enemy.isDead)}";
            else status = manager.IsRoomCleared(room) ? "근처에서 F · 시련 확인" : "방의 몬스터를 먼저 처치하세요";
            label.text = $"{state.title}\n{status}";
        }
    }
}

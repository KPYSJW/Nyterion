using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Managers;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Rendering;
using VContainer;

namespace Nytherion.GamePlay.Dungeon
{
    /// <summary>
    /// 포탈의 표시와 상호작용 이동을 처리합니다. 이동은 상호작용 키로만 실행합니다.
    /// 이 스크립트가 붙는 게임오브젝트에는 반드시 Tilemap과 TilemapCollider2D 컴포넌트가 있어야 합니다.
    /// </summary>
    [RequireComponent(typeof(Tilemap), typeof(TilemapCollider2D))]
    public class PortalTileController : MonoBehaviour
    {
        // --- 의존성 주입 (Zenject) ---
        private Tilemap floorTilemap;
        private Tilemap portalTilemap;
        private DungeonManager _dungeonManager;

        private Collider2D tilemapCollider;

        [SerializeField, Min(0.05f)]
        [Tooltip("Distance from the player's floor position to the portal image's center on the floor.")]
        private float centerActivationRadius = 0.3f;

        [SerializeField, Min(0.1f)]
        private float revealDistance = 5f;
        [SerializeField, Min(0.1f)]
        private float hideDistance = 6f;

        private static readonly int VisibleParameter = Animator.StringToHash("Visible");
        private static readonly int HiddenState = Animator.StringToHash("Base Layer.Hidden");
        private static readonly int IdleState = Animator.StringToHash("Base Layer.Idle");

        public float CenterActivationRadius => Mathf.Max(0.05f, centerActivationRadius);

        private sealed class VisualEntrance
        {
            public Vector3Int portalCell;
            public Vector2 floorCenter;
            public Animator animator;
            public SpriteRenderer[] renderers;
            public bool animatePresence;
            public bool requestedVisible;
            public DungeonPortalEntrance interaction;
        }

        private readonly List<VisualEntrance> visualEntrances = new List<VisualEntrance>();
        private bool useVisualCenters;
        private SortingGroup raisedPlayerSortingGroup;
        private int originalPlayerSortingLayer;
        private int originalPlayerSortingOrder;

        public void BeginVisualEntrances()
        {
            ClearVisualEntrances();
            useVisualCenters = true;
        }

        public void RegisterVisualEntrance(Vector3Int portalCell, Vector3 floorCenter, GameObject visual = null)
        {
            Animator animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
            var entrance = new VisualEntrance
            {
                portalCell = portalCell,
                floorCenter = floorCenter,
                animator = animator,
                renderers = visual != null ? visual.GetComponentsInChildren<SpriteRenderer>(true) : System.Array.Empty<SpriteRenderer>(),
                animatePresence = animator != null && animator.runtimeAnimatorController != null &&
                    animator.HasState(0, HiddenState) && animator.HasState(0, IdleState)
            };
            visualEntrances.Add(entrance);
            // Keep interaction independent of the visual's animated scale (Hidden scales it to zero).
            var target = new GameObject("PortalInteraction");
            target.transform.SetParent(transform, false);
            target.transform.position = floorCenter;
            target.layer = LayerMask.NameToLayer("Interactable");
            var trigger = target.AddComponent<CircleCollider2D>();
            trigger.isTrigger = true;
            trigger.radius = CenterActivationRadius;
            entrance.interaction = target.AddComponent<DungeonPortalEntrance>();
            entrance.interaction.Initialize(this, portalCell);
            if (entrance.animatePresence)
            {
                // Clear the prefab's preview sprite before the first rendered frame.
                animator.SetBool(VisibleParameter, false);
                animator.Play(HiddenState, 0, 0f);
                animator.Update(0f);
            }
            else
            {
                foreach (SpriteRenderer renderer in entrance.renderers)
                    if (renderer != null) renderer.enabled = false;
            }
        }

        public void ClearVisualEntrances()
        {
            RestorePlayerSorting();
            foreach (VisualEntrance entrance in visualEntrances)
            {
                if (entrance.interaction == null) continue;
                entrance.interaction.gameObject.SetActive(false);
                Destroy(entrance.interaction.gameObject);
            }
            visualEntrances.Clear();
            useVisualCenters = false;
        }

        private void FixedUpdate()
        {
            if (!useVisualCenters) return;
            GameObject player = _dungeonManager != null ? _dungeonManager.playerObject : null;
            bool canTravel = _dungeonManager != null && floorTilemap != null && portalTilemap != null &&
                tilemapCollider != null && tilemapCollider.isActiveAndEnabled && tilemapCollider.isTrigger;
            UpdateVisualPresence(player, canTravel);
        }

        public bool CanInteractWithPortal(Vector3Int portalCell, Transform interactor)
        {
            if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning) return false;
            if (!isActiveAndEnabled || !useVisualCenters || _dungeonManager == null ||
                floorTilemap == null || portalTilemap == null || tilemapCollider == null ||
                !tilemapCollider.isActiveAndEnabled || !tilemapCollider.isTrigger) return false;

            GameObject player = _dungeonManager.playerObject;
            if (player == null || !player.activeInHierarchy || player.transform != interactor ||
                player.GetComponent<Collider2D>() == null) return false;

            VisualEntrance entrance = visualEntrances.Find(item => item.portalCell == portalCell);
            return entrance != null && IsVisualEntranceReady(entrance) &&
                _dungeonManager.TryGetDestination(portalCell, out _);
        }

        public void InteractWithPortal(Vector3Int portalCell)
        {
            GameObject player = _dungeonManager != null ? _dungeonManager.playerObject : null;
            if (player == null || !CanInteractWithPortal(portalCell, player.transform) ||
                !_dungeonManager.TryGetDestination(portalCell, out Vector3Int destination)) return;

            System.Action move = () =>
            {
                if (this == null || player == null || _dungeonManager == null) return;
                TeleportPlayer(player.GetComponent<Collider2D>(), destination);
                _dungeonManager.SaveCheckpointAtCurrentPlayerPosition(true);
            };
            if (SceneTransitionManager.Instance != null)
                SceneTransitionManager.Instance.TransitionRoom(move);
            else
                move();
        }
        private void UpdateVisualPresence(GameObject player, bool canTravel)
        {
            bool playerAvailable = player != null && player.activeInHierarchy;
            float showRadius = Mathf.Max(CenterActivationRadius + 0.1f, revealDistance);
            float hideRadius = Mathf.Max(showRadius + 0.1f, hideDistance);
            foreach (VisualEntrance entrance in visualEntrances)
            {
                float radius = entrance.requestedVisible ? hideRadius : showRadius;
                bool wanted = canTravel && playerAvailable &&
                    _dungeonManager.TryGetDestination(entrance.portalCell, out Vector3Int destination) &&
                    ((Vector2)player.transform.position - entrance.floorCenter).sqrMagnitude <= radius * radius;
                if (wanted == entrance.requestedVisible) continue;

                entrance.requestedVisible = wanted;
                if (entrance.animatePresence)
                {
                    if (entrance.animator != null) entrance.animator.SetBool(VisibleParameter, wanted);
                }
                else
                {
                    foreach (SpriteRenderer renderer in entrance.renderers)
                        if (renderer != null) renderer.enabled = wanted;
                }
            }
        }

        private static bool IsVisualEntranceReady(VisualEntrance entrance)
        {
            if (!entrance.requestedVisible) return false;
            return !entrance.animatePresence || (entrance.animator != null &&
                entrance.animator.isActiveAndEnabled && !entrance.animator.IsInTransition(0) &&
                entrance.animator.GetCurrentAnimatorStateInfo(0).fullPathHash == IdleState);
        }

        private void LateUpdate()
        {
            GameObject player = useVisualCenters && _dungeonManager != null ? _dungeonManager.playerObject : null;
            if (player == null || !player.activeInHierarchy)
            {
                RestorePlayerSorting();
                return;
            }

            var depthSorting = player.GetComponent<Nytherion.GamePlay.Rendering.GroundDepthSorting>();
            SortingGroup group = depthSorting != null ? depthSorting.OuterGroup : null;
            if (group == null) group = player.GetComponent<SortingGroup>();
            if (group == null) group = player.GetComponentInChildren<SortingGroup>(true);
            SpriteRenderer playerImage = player.GetComponent<SpriteRenderer>();
            if (playerImage == null) playerImage = player.GetComponentInChildren<SpriteRenderer>(true);
            if (group == null || !group.isActiveAndEnabled || playerImage == null ||
                !playerImage.enabled || playerImage.sprite == null)
            {
                RestorePlayerSorting();
                return;
            }
            if (raisedPlayerSortingGroup != null && raisedPlayerSortingGroup != group)
                RestorePlayerSorting();

            int baseLayer = raisedPlayerSortingGroup == group ? originalPlayerSortingLayer : group.sortingLayerID;
            int baseOrder = raisedPlayerSortingGroup == group ? originalPlayerSortingOrder : group.sortingOrder;
            int targetLayer = baseLayer;
            int targetOrder = baseOrder;
            int targetLayerValue = SortingLayer.GetLayerValueFromID(baseLayer);
            Bounds playerBounds = playerImage.bounds;

            foreach (VisualEntrance entrance in visualEntrances)
            foreach (SpriteRenderer portalImage in entrance.renderers)
            {
                // Closing portals still draw until Hidden clears their sprite.
                if (portalImage == null || !portalImage.enabled || portalImage.sprite == null ||
                    !portalImage.gameObject.activeInHierarchy || portalImage.color.a <= 0f ||
                    !OverlapsInPlane(playerBounds, portalImage.bounds)) continue;

                int layerValue = SortingLayer.GetLayerValueFromID(portalImage.sortingLayerID);
                if (layerValue > targetLayerValue ||
                    (layerValue == targetLayerValue && portalImage.sortingOrder >= targetOrder))
                {
                    targetLayer = portalImage.sortingLayerID;
                    targetLayerValue = layerValue;
                    targetOrder = portalImage.sortingOrder + 1;
                }
            }

            if (targetLayer == baseLayer && targetOrder == baseOrder)
            {
                RestorePlayerSorting();
                return;
            }
            if (raisedPlayerSortingGroup == null)
            {
                raisedPlayerSortingGroup = group;
                originalPlayerSortingLayer = group.sortingLayerID;
                originalPlayerSortingOrder = group.sortingOrder;
            }
            group.sortingLayerID = targetLayer;
            group.sortingOrder = targetOrder;
        }

        private static bool OverlapsInPlane(Bounds a, Bounds b)
        {
            return a.min.x <= b.max.x && a.max.x >= b.min.x &&
                a.min.y <= b.max.y && a.max.y >= b.min.y;
        }

        private void RestorePlayerSorting()
        {
            if (raisedPlayerSortingGroup != null)
            {
                raisedPlayerSortingGroup.sortingLayerID = originalPlayerSortingLayer;
                raisedPlayerSortingGroup.sortingOrder = originalPlayerSortingOrder;
            }
            raisedPlayerSortingGroup = null;
        }

        private void OnDisable()
        {
            RestorePlayerSorting();
        }

        private void OnDestroy()
        {
            RestorePlayerSorting();
        }

        [Inject]
        public void Construct(
            DungeonManager dungeonManager,
             IReadOnlyList<Tilemap> tilemaps
        )
        {
            _dungeonManager = dungeonManager;
            this.floorTilemap = tilemaps.FirstOrDefault(t => t.gameObject.name == "FloorTilemap");
            this.portalTilemap = tilemaps.FirstOrDefault(t => t.gameObject.name == "PortalTilemap");
        }

        private void Awake()
        {
            // 이 게임오브젝트에 붙어있는 TilemapCollider2D 컴포넌트를 가져옵니다.
            tilemapCollider = GetComponent<Collider2D>();
        }

        /// <summary>
        /// 플레이어를 목적지 포탈 근처의 안전한 위치로 텔레포트시킵니다.
        /// </summary>
        private void TeleportPlayer(Collider2D player, Vector3Int destinationPortalCell)
        {
            if (useVisualCenters && _dungeonManager != null &&
                _dungeonManager.CurrentDungeonData != null && _dungeonManager.CurrentDungeonData.isStage4FinalBoss)
            {
                VisualEntrance destination = visualEntrances.Find(entrance => entrance.portalCell == destinationPortalCell);
                if (destination != null)
                {
                    // Arrival and activation share the visual center, without snapping back to a tile center.
                    player.transform.position = new Vector3(destination.floorCenter.x, destination.floorCenter.y,
                        player.transform.position.z);
                    return;
                }
            }
            // 먼저 목적지 포탈 앞에 안전하게 스폰될 수 있는 바닥 타일이 있는지 찾아봅니다.
            if (TryFindSpawnPoint(destinationPortalCell, out Vector3Int spawnCell))
            {
                // 안전한 스폰 지점을 찾았다면, 그곳의 중앙 월드 좌표로 플레이어를 이동시킵니다.
                Vector3 targetWorldPos = floorTilemap.GetCellCenterWorld(spawnCell);
                player.transform.position = targetWorldPos;
            }
            else
            {
                // 안전한 스폰 지점을 찾지 못했다면, 비상 수단으로 목적지 포탈의 중앙으로 이동시킵니다.
                Vector3 targetWorldPos = portalTilemap.GetCellCenterWorld(destinationPortalCell);
                player.transform.position = targetWorldPos;
                Debug.LogWarning($"Could not find a safe spawn point near portal {destinationPortalCell}. Teleporting to portal center.");
            }
        }

        /// <summary>
        /// 목적지 포탈 주변에서 플레이어가 안전하게 스폰될 수 있는 바닥 타일을 찾습니다.
        /// 플레이어가 텔레포트 후 벽에 끼이는 현상을 방지합니다.
        /// </summary>
        /// <returns>안전한 스폰 지점을 찾았으면 true, 아니면 false를 반환합니다.</returns>
        private bool TryFindSpawnPoint(Vector3Int portalCenterCell, out Vector3Int spawnPoint)
        {
            // 포탈이 가로 방향인지 세로 방향인지 판단합니다.
            bool isHorizontal = portalTilemap.HasTile(portalCenterCell + Vector3Int.left) || portalTilemap.HasTile(portalCenterCell + Vector3Int.right);
            Vector3Int checkDir1, checkDir2;

            if (isHorizontal)
            {
                // 가로 포탈이면 위/아래 방향을 탐색합니다.
                checkDir1 = Vector3Int.up;
                checkDir2 = Vector3Int.down;
            }
            else
            {
                // 세로 포탈이면 왼쪽/오른쪽 방향을 탐색합니다.
                checkDir1 = Vector3Int.left;
                checkDir2 = Vector3Int.right;
            }

            // 가장 이상적인 위치(포탈에서 2칸 떨어진 곳)부터 탐색합니다.
            if (floorTilemap.HasTile(portalCenterCell + checkDir1 * 2))
            {
                spawnPoint = portalCenterCell + checkDir1 * 2;
                return true;
            }
            if (floorTilemap.HasTile(portalCenterCell + checkDir2 * 2))
            {
                spawnPoint = portalCenterCell + checkDir2 * 2;
                return true;
            }

            // 2칸 떨어진 곳이 막혀있다면, 차선책으로 1칸 떨어진 곳을 탐색합니다.
            if (floorTilemap.HasTile(portalCenterCell + checkDir1))
            {
                spawnPoint = portalCenterCell + checkDir1;
                return true;
            }
            if (floorTilemap.HasTile(portalCenterCell + checkDir2))
            {
                spawnPoint = portalCenterCell + checkDir2;
                return true;
            }

            // 안전한 스폰 지점을 찾지 못했으면 실패를 반환합니다.
            spawnPoint = Vector3Int.zero;
            return false;
        }
    }
}

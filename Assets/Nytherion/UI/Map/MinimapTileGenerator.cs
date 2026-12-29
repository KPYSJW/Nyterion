using Nytherion.GamePlay.Dungeon;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using VContainer;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.Core.Managers;
using TMPro;
using System;

namespace Nytherion.UI.Map
{
    /// <summary>
    /// 던전의 바닥 윤곽과 포탈, 플레이어, 적을 일정한 확대 비율로 표시합니다.
    /// </summary>
    public class MinimapTileGenerator : MonoBehaviour
    {
        [Header("UI 참조")]
        [Tooltip("미니맵 텍스처를 표시할 RawImage UI 컴포넌트")]
        public RawImage mapImage;
        [SerializeField] private TMP_Text stageLabel;

        [Header("정적 아이콘 스타일")]
        [Tooltip("포탈 아이콘의 픽셀 반경")]
        [Range(1, 10)]
        public int iconPixelRadius = 1;
        [Tooltip("바닥 타일의 색상")]
        public Color floorColor = new Color(0.10f, 0.14f, 0.18f);
        [Tooltip("벽 타일의 색상")]
        public Color wallColor = new Color(0.40f, 0.48f, 0.56f);
        [Tooltip("일반 방으로 이동하는 포탈 색상")]
        public Color portalColor = new Color(0.22f, 0.85f, 0.80f);
        public Color bossPortalColor = new Color(0.96f, 0.30f, 0.27f);
        public Color shopPortalColor = new Color(0.98f, 0.76f, 0.22f);
        [Tooltip("맵의 배경색")]
        public Color backgroundColor = new Color(0.025f, 0.035f, 0.055f, 0.94f);

        [Header("뷰 설정")]
        [Tooltip("미니맵의 고정 세로 표시 범위 (타일 단위). 작을수록 확대됩니다.")]
        [Min(8f)] public float viewHeightInTiles = 64f;

        [Header("동적 아이콘 프리팹")]
        [Tooltip("플레이어 아이콘으로 사용할 UI 프리팹")]
        public RectTransform playerIconPrefab;
        [Tooltip("적 아이콘으로 사용할 UI 프리팹")]
        public RectTransform enemyIconPrefab;

        // 미니맵 생성에 필요한 내부 변수들
        private Texture2D minimapTexture;
        private Vector2Int mapOffset; // 텍스처의 (0,0)에 해당하는 월드 타일 좌표
        private int mapWidth, mapHeight; // 텍스처의 전체 너비와 높이
        private bool isInitialized = false;
        public bool IsInitialized => isInitialized;

        // 포탈 목적지 판별에 사용하는 방별 바닥 데이터
        private Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> roomFloorData;

        // 동적 아이콘 인스턴스 및 풀
        private RectTransform playerIconInstance;
        private readonly List<RectTransform> enemyIconPool = new List<RectTransform>();
        private readonly List<EncounterMarker> encounterMarkers = new List<EncounterMarker>();

        private sealed class EncounterMarker
        {
            public RoomFirstDungeonGenerator.Room Room;
            public RectTransform Rect;
            public Image[] Pixels;
            public int State = -1;
        }

        // 의존성 주입
        private DungeonManager _dungeonManager;
        private StageManager stageManager;
        private int displayedChapter = -1;
        private int displayedStage = -1;

        [Inject]
        public void Construct(DungeonManager dungeonManager = null, StageManager stageManager = null)
        {
            _dungeonManager = dungeonManager;
            this.stageManager = stageManager;
            UpdateStageLabel();
            if (dungeonManager == null)
            {
                Debug.LogWarning("[MinimapTileGenerator] DungeonManager가 주입되지 않았습니다. 미니맵 기능이 작동하지 않습니다.");
            }
        }

        /// <summary>
        /// 던전 데이터를 기반으로 미니맵을 초기화하고 생성합니다.
        /// </summary>
        public void InitializeMap(TilemapVisualizer visualizer, 
            List<RoomFirstDungeonGenerator.PlacedObstacleData> obstacles, 
            HashSet<Vector2Int> portals, 
            Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> roomFloorData, 
            List<RoomFirstDungeonGenerator.Room> allRooms,
            RoomFirstDungeonGenerator.Room startRoom,
            List<Tuple<Vector2Int, Vector2Int>> portalLinks = null)
        {
            isInitialized = false;
            ClearEncounterMarkers();
            if (!ValidateInitializationParameters(visualizer)) return;

            this.roomFloorData = roomFloorData;
            mapImage.raycastTarget = false;
            Canvas.ForceUpdateCanvases();

            // 전체 맵의 경계를 계산합니다.
            CalculateMapBounds(visualizer.floorTilemap, visualizer.wallTilemap);
            if (mapWidth == 0 || mapHeight == 0)
            {
                Debug.LogWarning("[Minimap] Map size is zero. Minimap generation aborted.");
                return;
            }

            // 맵 경계를 기반으로 텍스처를 생성하고 그립니다.
            CreateMinimapTexture(visualizer.floorTilemap, portals, portalLinks);

            // 플레이어, 적 등 동적 아이콘을 초기화합니다.
            InitializeDynamicIcons();
            InitializeEncounterMarkers(allRooms);
            isInitialized = true;

            UpdateViewPosition();
        }

        private void LateUpdate()
        {
            RefreshImmediate();
        }

        public void RefreshImmediate()
        {
            UpdateStageLabel();
            if (!isInitialized || _dungeonManager == null || _dungeonManager.playerObject == null) return;

            // 플레이어와 적 아이콘의 위치를 업데이트합니다.
            UpdateViewPosition();
            UpdateDynamicIconsPosition();
        }

        private void UpdateStageLabel()
        {
            if (stageLabel == null) return;
            var stage = stageManager != null ? stageManager.CurrentStage : null;
            if (stage == null)
            {
                stageLabel.text = string.Empty;
                displayedChapter = displayedStage = -1;
                return;
            }
            if (displayedChapter == stage.chapterNumber && displayedStage == stage.stageNumber) return;

            displayedChapter = stage.chapterNumber;
            displayedStage = stage.stageNumber;
            stageLabel.SetText("Stage {0}-{1}", displayedChapter, displayedStage);
        }

        /// <summary>
        /// 초기화에 필요한 파라미터들이 유효한지 검사합니다.
        /// </summary>
        private bool ValidateInitializationParameters(TilemapVisualizer visualizer)
        {
            if (mapImage == null)
            {
                Debug.LogError("[Minimap] RawImage for map is not assigned!");
                return false;
            }
            if (visualizer == null || visualizer.floorTilemap == null || visualizer.wallTilemap == null)
            {
                Debug.LogError("[Minimap] TilemapVisualizer or its tilemaps are not properly assigned!");
                return false;
            }
            return true;
        }

        /// <summary>
        /// 바닥과 벽 타일맵을 기반으로 전체 맵의 경계(크기 및 오프셋)를 계산합니다.
        /// </summary>
        private void CalculateMapBounds(Tilemap floorTilemap, Tilemap wallTilemap)
        {
            floorTilemap.CompressBounds();
            wallTilemap.CompressBounds();

            BoundsInt contentBounds = floorTilemap.cellBounds;
            contentBounds.xMin = Mathf.Min(contentBounds.xMin, wallTilemap.cellBounds.xMin);
            contentBounds.yMin = Mathf.Min(contentBounds.yMin, wallTilemap.cellBounds.yMin);
            contentBounds.xMax = Mathf.Max(contentBounds.xMax, wallTilemap.cellBounds.xMax);
            contentBounds.yMax = Mathf.Max(contentBounds.yMax, wallTilemap.cellBounds.yMax);

            if (contentBounds.size.x == 0 || contentBounds.size.y == 0)
            {
                mapWidth = 0;
                mapHeight = 0;
                return;
            }

            // 맵 경계에 여백(padding)을 추가하여 텍스처 크기를 결정합니다.
            int padding = 30;
            BoundsInt textureBounds = contentBounds;
            textureBounds.xMin -= padding;
            textureBounds.yMin -= padding;
            textureBounds.xMax += padding;
            textureBounds.yMax += padding;

            mapOffset = (Vector2Int)textureBounds.min;
            mapWidth = textureBounds.size.x;
            mapHeight = textureBounds.size.y;
        }

        /// <summary>
        /// 바닥과 한 타일 두께의 윤곽, 포탈만 표시합니다.
        /// </summary>
        private void CreateMinimapTexture(Tilemap floorTilemap, HashSet<Vector2Int> portals,
            List<Tuple<Vector2Int, Vector2Int>> portalLinks)
        {
            if (minimapTexture != null) Destroy(minimapTexture);
            minimapTexture = new Texture2D(mapWidth, mapHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] baseLayerPixels = new Color[mapWidth * mapHeight];

            // 모든 픽셀을 순회하며 타일맵 정보를 바탕으로 색상을 칠합니다.
            for (int y = 0; y < mapHeight; y++)
            {
                for (int x = 0; x < mapWidth; x++)
                {
                    Vector3Int tilePos = new Vector3Int(mapOffset.x + x, mapOffset.y + y, 0);
                    int pixelIndex = y * mapWidth + x;

                    if (floorTilemap.HasTile(tilePos))
                        baseLayerPixels[pixelIndex] = floorColor;
                    else if (floorTilemap.HasTile(tilePos + Vector3Int.left) ||
                             floorTilemap.HasTile(tilePos + Vector3Int.right) ||
                             floorTilemap.HasTile(tilePos + Vector3Int.up) ||
                             floorTilemap.HasTile(tilePos + Vector3Int.down))
                        baseLayerPixels[pixelIndex] = wallColor;
                    else
                        baseLayerPixels[pixelIndex] = backgroundColor;
                }
            }

            // 장식물과 파괴형 오브젝트는 생략하고 이동 지점만 강조합니다.
            var destinations = MinimapPortalDestinations.Build(portals, portalLinks, roomFloorData);
            if (portals != null)
            foreach (Vector2Int portalPos in portals)
            {
                Color color = portalColor;
                if (destinations.TryGetValue(portalPos, out var destinationType))
                {
                    if (destinationType == RoomFirstDungeonGenerator.RoomType.Boss) color = bossPortalColor;
                    else if (destinationType == RoomFirstDungeonGenerator.RoomType.Shop) color = shopPortalColor;
                }
                DrawStaticIcon(baseLayerPixels, portalPos.x - mapOffset.x, portalPos.y - mapOffset.y, color);
            }

            minimapTexture.SetPixels(baseLayerPixels);
            minimapTexture.Apply();
            mapImage.texture = minimapTexture;
        }

        /// <summary>
        /// 플레이어와 적 아이콘 인스턴스를 생성하고 초기화합니다.
        /// </summary>
        private void InitializeDynamicIcons()
        {
            // 기존 아이콘이 있다면 모두 제거
            if (playerIconInstance != null) Destroy(playerIconInstance.gameObject);
            foreach (RectTransform icon in enemyIconPool)
            {
                if (icon != null) Destroy(icon.gameObject);
            }
            enemyIconPool.Clear();

            // 플레이어 아이콘 생성
            if (playerIconPrefab != null && mapImage != null)
            {
                playerIconInstance = Instantiate(playerIconPrefab, mapImage.transform);
                playerIconInstance.gameObject.SetActive(true);
            }
        }

        /// <summary>
        /// 플레이어와 모든 적 아이콘의 UI 위치를 업데이트합니다.
        /// </summary>
        private void UpdateDynamicIconsPosition()
        {
            if (playerIconInstance != null && _dungeonManager.playerObject != null)
            {
                playerIconInstance.anchoredPosition = WorldToMinimapPosition(_dungeonManager.playerObject.transform.position);
            }
            UpdateEnemyIcons();
            UpdateEncounterMarkers();
            if (playerIconInstance != null) playerIconInstance.SetAsLastSibling();
        }

        private void InitializeEncounterMarkers(IEnumerable<RoomFirstDungeonGenerator.Room> rooms)
        {
            if (rooms == null || mapImage == null) return;
            foreach (var room in rooms)
            {
                if (!EncounterMapSymbols.HasEncounter(room)) continue;
                var root = new GameObject("EncounterMarker", typeof(RectTransform)).GetComponent<RectTransform>();
                root.SetParent(mapImage.transform, false);
                root.anchorMin = root.anchorMax = mapImage.rectTransform.pivot;
                root.pivot = Vector2.one * 0.5f;
                root.sizeDelta = new Vector2(18f, 18f);
                var backing = new GameObject("Backing", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                backing.transform.SetParent(root, false);
                backing.rectTransform.sizeDelta = root.sizeDelta;
                backing.color = new Color(0.015f, 0.025f, 0.04f, 0.9f);
                backing.raycastTarget = false;
                var pixels = new List<Image>();
                var glyph = EncounterMapSymbols.Glyph(room);
                for (int y = 0; y < glyph.Length; y++)
                for (int x = 0; x < glyph[y].Length; x++)
                {
                    if (glyph[y][x] != '1') continue;
                    var pixel = new GameObject("Pixel", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    pixel.transform.SetParent(root, false);
                    pixel.rectTransform.sizeDelta = Vector2.one * 2f;
                    pixel.rectTransform.anchoredPosition = new Vector2(x - (glyph[y].Length - 1) * 0.5f,
                        (glyph.Length - 1) * 0.5f - y) * 2f;
                    pixel.raycastTarget = false;
                    pixels.Add(pixel);
                }
                encounterMarkers.Add(new EncounterMarker { Room = room, Rect = root, Pixels = pixels.ToArray() });
                root.gameObject.SetActive(false);
            }
        }

        private void UpdateEncounterMarkers()
        {
            Rect bounds = mapImage.rectTransform.rect;
            foreach (var marker in encounterMarkers)
            {
                var room = marker.Room;
                Vector3 world = room.statueState != null ? new Vector3(room.statueState.x, room.statueState.y) :
                    room.crystalDefense != null ? room.crystalDefense.transform.position : (Vector3)room.center;
                Vector2 position = WorldToMinimapPosition(world);
                // Keep the whole glyph inside the minimap even when its UI has no clipping mask.
                bool visible = position.x >= bounds.xMin + 9f && position.x <= bounds.xMax - 9f &&
                    position.y >= bounds.yMin + 9f && position.y <= bounds.yMax - 9f;
                marker.Rect.gameObject.SetActive(visible);
                marker.Rect.anchoredPosition = position;
                int state = (EncounterMapSymbols.Finished(room) ? 1 : 0) | (EncounterMapSymbols.Failed(room) ? 2 : 0);
                if (marker.State == state) continue;
                marker.State = state;
                Color color = EncounterMapSymbols.ColorFor(room);
                foreach (var pixel in marker.Pixels) pixel.color = color;
            }
        }

        private void ClearEncounterMarkers()
        {
            foreach (var marker in encounterMarkers)
                if (marker.Rect != null)
                {
                    marker.Rect.gameObject.SetActive(false);
                    Destroy(marker.Rect.gameObject);
                }
            encounterMarkers.Clear();
        }

        /// <summary>
        /// 적 아이콘들을 관리하고 위치를 업데이트합니다. 오브젝트 풀링을 사용하여 효율을 높입니다.
        /// </summary>
        private void UpdateEnemyIcons()
        {
            if (_dungeonManager == null || enemyIconPrefab == null || mapImage == null) return;

            // DungeonManager로부터 현재 활성화된 모든 적 리스트를 가져옵니다.
            List<EnemyBase> allEnemies = _dungeonManager.AllActiveEnemies;

            // 실제로 화면에 보여야 할 활성화된 적의 수를 셉니다.
            int activeEnemyCount = allEnemies.Count(enemy => enemy != null && !enemy.isDead && enemy.gameObject.activeInHierarchy);

            // 필요한 만큼 적 아이콘을 풀에서 생성하거나 가져옵니다.
            while (enemyIconPool.Count < activeEnemyCount)
            {
                RectTransform newIcon = Instantiate(enemyIconPrefab, mapImage.transform);
                newIcon.gameObject.SetActive(false);
                enemyIconPool.Add(newIcon);
            }

            int iconIndex = 0;
            // 활성화된 적들의 위치에 아이콘을 배치합니다.
            foreach (EnemyBase enemy in allEnemies)
            {
                if (enemy != null && !enemy.isDead && enemy.gameObject.activeInHierarchy)
                {
                    if (iconIndex < enemyIconPool.Count)
                    {
                        RectTransform icon = enemyIconPool[iconIndex];
                        icon.gameObject.SetActive(true);
                        icon.anchoredPosition = WorldToMinimapPosition(enemy.transform.position);
                        iconIndex++;
                    }
                }
            }

            // 사용하지 않는 아이콘들은 비활성화합니다.
            for (int i = iconIndex; i < enemyIconPool.Count; i++)
            {
                enemyIconPool[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// 플레이어를 정중앙에 유지하며 같은 확대 비율로 지도를 스크롤합니다.
        /// </summary>
        private void UpdateViewPosition()
        {
            if (_dungeonManager == null || _dungeonManager.playerObject == null) return;
            Rect rect = mapImage.rectTransform.rect;
            if (rect.width <= 0f || rect.height <= 0f || mapWidth <= 0 || mapHeight <= 0) return;

            float height = Mathf.Max(8f, viewHeightInTiles);
            float width = height * rect.width / rect.height;
            Vector2 center = _dungeonManager.playerObject.transform.position;

            // Clamp wrapping keeps the padded background solid beyond the texture's edges.
            mapImage.uvRect = new Rect((center.x - width * 0.5f - mapOffset.x) / mapWidth,
                (center.y - height * 0.5f - mapOffset.y) / mapHeight, width / mapWidth, height / mapHeight);
        }

        /// <summary>
        /// 월드 좌표를 미니맵 UI의 로컬 좌표로 변환합니다.
        /// </summary>
        private Vector2 WorldToMinimapPosition(Vector3 worldPosition)
        {
            if (mapWidth == 0 || mapHeight == 0) return Vector2.zero;

            // 월드 좌표를 전체 텍스처의 UV 좌표(0~1)로 변환
            float u = (worldPosition.x - mapOffset.x) / mapWidth;
            float v = (worldPosition.y - mapOffset.y) / mapHeight;

            // 현재 보여지는 뷰(uvRect)를 기준으로 상대적인 UV 좌표 계산
            Rect uvRect = mapImage.uvRect;
            float finalU = (u - uvRect.x) / uvRect.width;
            float finalV = (v - uvRect.y) / uvRect.height;

            // 상대 UV 좌표를 RawImage의 실제 픽셀 좌표로 변환
            Rect mapRect = mapImage.rectTransform.rect;
            float finalX = finalU * mapRect.width;
            float finalY = finalV * mapRect.height;

            // RawImage의 피벗을 고려하여 최종 좌표 보정
            Vector2 pivotOffset = new Vector2(mapRect.width * mapImage.rectTransform.pivot.x, mapRect.height * mapImage.rectTransform.pivot.y);

            return new Vector2(finalX, finalY) - pivotOffset;
        }

        /// <summary>
        /// 텍스처의 픽셀 버퍼에 지정된 색상으로 사각형 아이콘을 그립니다.
        /// </summary>
        private void DrawStaticIcon(Color[] pixelBuffer, int centerX, int centerY, Color color, int? optionalRadius = null)
        {
            int radius = optionalRadius ?? iconPixelRadius;
            for (int x = -radius; x <= radius; x++)
            {
                for (int y = -radius; y <= radius; y++)
                {
                    if (Mathf.Abs(x) + Mathf.Abs(y) > radius) continue;
                    int texX = centerX + x;
                    int texY = centerY + y;
                    // 텍스처 범위를 벗어나지 않는지 확인
                    if (texX >= 0 && texX < mapWidth && texY >= 0 && texY < mapHeight)
                    {
                        pixelBuffer[texY * mapWidth + texX] = color;
                    }
                }
            }
        }

        private void OnDestroy()
        {
            ClearEncounterMarkers();
            if (minimapTexture != null) Destroy(minimapTexture);
        }
    }

    // Both maps read saved encounter state, including before scene objects are initialized.
    internal static class EncounterMapSymbols
    {
        private static readonly string[] Crystal = { "0001000", "0011100", "0111110", "0111110", "0011100", "0001000", "0001000" };
        private static readonly string[] Statue = { "0011100", "0011100", "0001000", "0111110", "0101010", "0011100", "1111111" };

        public static bool HasEncounter(RoomFirstDungeonGenerator.Room room) => room != null &&
            (room.statueState != null || room.type == RoomFirstDungeonGenerator.RoomType.Crystal);
        public static string[] Glyph(RoomFirstDungeonGenerator.Room room) => room.statueState != null ? Statue : Crystal;
        public static bool Finished(RoomFirstDungeonGenerator.Room room) => room.statueState != null ?
            room.statueState.finished : room.crystalState?.finished == true;
        public static bool Failed(RoomFirstDungeonGenerator.Room room) => room.statueState != null ?
            room.statueState.failed : room.crystalState?.failed == true;
        public static Color ColorFor(RoomFirstDungeonGenerator.Room room)
        {
            Color color = room.statueState != null ? new Color(1f, 0.78f, 0.25f) : new Color(0.3f, 0.9f, 1f);
            if (Finished(room)) color.a = 0.4f;
            return color;
        }
    }

    internal static class MinimapPortalDestinations
    {
        private static readonly Vector2Int[] Directions = {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1)
        };

        public static Dictionary<Vector2Int, RoomFirstDungeonGenerator.RoomType> Build(
            HashSet<Vector2Int> portals, IEnumerable<Tuple<Vector2Int, Vector2Int>> links,
            Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> floors)
        {
            var result = new Dictionary<Vector2Int, RoomFirstDungeonGenerator.RoomType>();
            if (portals == null || links == null || floors == null) return result;

            var pairs = new List<Tuple<Vector2Int, Vector2Int>>();
            var centers = new HashSet<Vector2Int>();
            foreach (var pair in links)
            {
                if (pair == null) continue;
                pairs.Add(pair);
                centers.Add(pair.Item1);
                centers.Add(pair.Item2);
            }
            foreach (var pair in pairs)
            {
                var destination = FindRoomType(pair.Item2, floors);
                if (destination.HasValue) AddStrip(pair.Item1, destination.Value, portals, centers, result);
                destination = FindRoomType(pair.Item1, floors);
                if (destination.HasValue) AddStrip(pair.Item2, destination.Value, portals, centers, result);
            }
            return result;
        }

        private static RoomFirstDungeonGenerator.RoomType? FindRoomType(Vector2Int portal,
            Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> floors)
        {
            foreach (var pair in floors)
                if (pair.Key != null && pair.Value != null && pair.Value.Contains(portal)) return pair.Key.type;
            // Portal centers are wall cells, one cardinal cell outside their room's floor.
            foreach (var pair in floors)
            {
                if (pair.Key == null || pair.Value == null) continue;
                foreach (var direction in Directions)
                    if (pair.Value.Contains(portal + direction)) return pair.Key.type;
            }
            return null;
        }

        private static void AddStrip(Vector2Int center, RoomFirstDungeonGenerator.RoomType type,
            HashSet<Vector2Int> portals, HashSet<Vector2Int> centers,
            Dictionary<Vector2Int, RoomFirstDungeonGenerator.RoomType> result)
        {
            if (!portals.Contains(center)) return;
            result[center] = type;
            // Cover both three-cell and five-cell portals without guessing their width.
            // Stop at another registered center so touching portals retain their own destination.
            foreach (var direction in Directions)
            {
                var cell = center + direction;
                while (portals.Contains(cell) && !centers.Contains(cell))
                {
                    result[cell] = type;
                    cell += direction;
                }
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Nytherion.GamePlay.Dungeon;
using VContainer;
using Nytherion.Data.ScriptableObjects.Dungeon;
using TMPro;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.Map
{
    /// <summary>
    /// 전체 던전 구조를 보여주는 월드맵 UI를 제어하는 클래스입니다.
    /// </summary>
    public class WorldmapController : UIPanelBase
    {
        [Header("UI 참조")]
        [SerializeField] private RectTransform mapContent; // 모든 맵 아이콘과 선이 위치할 부모 RectTransform
        [SerializeField] private GameObject roomIconPrefab; // 방을 나타내는 아이콘 프리팹
        [SerializeField] private RectTransform playerIcon; // 플레이어 위치를 나타내는 아이콘
        [SerializeField] private Image linePrefab; // 방과 방을 연결하는 선 프리팹
        [SerializeField] private TextMeshProUGUI StageNumber;

        [Header("지도 연출")]
        [SerializeField] private Image paperImage;
        [SerializeField] private RectTransform mapViewport;
        [SerializeField] private CanvasGroup detailsGroup;
        [SerializeField] private Sprite idlePaper;
        [SerializeField] private Sprite[] openingFrames;
        [SerializeField] private Sprite[] closingFrames;
        [SerializeField, Min(1f)] private float animationFramesPerSecond = 12f;
        private Coroutine transitionRoutine;
        private bool isClosing;

        [Header("맵 설정")]
        [SerializeField] private float roomIconSize = 20f; // 방 아이콘의 크기
        [SerializeField] private float iconSpacing = 30f; // 아이콘 간의 간격
        [SerializeField] private float mapPadding = 50f; // 맵과 화면 가장자리 사이의 여백

        // 생성된 방 아이콘들을 그리드 위치로 빠르게 찾기 위한 딕셔너리
        private readonly Dictionary<Vector2Int, RectTransform> roomIconMap = new Dictionary<Vector2Int, RectTransform>();
        private readonly Dictionary<RoomFirstDungeonGenerator.Room, RoomMarker> roomMarkers = new Dictionary<RoomFirstDungeonGenerator.Room, RoomMarker>();
        private readonly List<ConnectionMarker> connectionMarkers = new List<ConnectionMarker>();
        private readonly HashSet<RoomFirstDungeonGenerator.Room> revealedRooms = new HashSet<RoomFirstDungeonGenerator.Room>();
        private readonly HashSet<RoomFirstDungeonGenerator.Room> visibleRooms = new HashSet<RoomFirstDungeonGenerator.Room>();
        private static readonly Color Ink = new Color(0.16f, 0.12f, 0.07f, 1f);
        private static readonly Color PaperInk = new Color(0.66f, 0.59f, 0.40f, 1f);

        private sealed class RoomMarker
        {
            public RectTransform Rect;
            public Image Fill;
            public Image[] Border;
            public Image[] Symbol;
            public Image[] Question;
            public GameObject Highlight;
            public GameObject SymbolRoot;
            public GameObject QuestionRoot;
            public GameObject Check;
            public int State = -1;
        }

        private sealed class ConnectionMarker
        {
            public RoomFirstDungeonGenerator.Room A;
            public RoomFirstDungeonGenerator.Room B;
            public Image Image;
        }
        private RectTransform viewPort; // 월드맵이 표시되는 화면(보통 이 스크립트가 붙은 RectTransform)

        // --- 의존성 주입 ---
        private DungeonManager dungeonManager;
        private StageManager stageManager;
        private bool isLocalizationSubscribed;

        private void OnEnable()
        {
            LocalizationText.LanguageChanged += OnTemporaryLanguageChanged;

            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }

            // 월드맵이 활성화될 때 플레이어 아이콘을 맵 컨텐츠의 자식으로 설정
            if (dungeonManager != null && dungeonManager.playerObject != null && playerIcon != null)
            {
                playerIcon.gameObject.SetActive(true);
                playerIcon.SetParent(mapContent, false);
                playerIcon.transform.SetAsLastSibling(); // 항상 맨 위에 보이도록
            }
            // 맵이 이미 그려져 있다면 화면에 맞게 크기를 조절
            if (roomIconMap.Count > 0)
            {
                FitMapToView();
            }
        }

        private void OnDisable()
        {
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            transitionRoutine = null;
            isClosing = false;
            SetDetailsVisible(false);
            if (IsOpen) base.Close();
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }
        }

        private void OnTemporaryLanguageChanged()
        {
            OnLocaleChanged(null);
        }

        [Inject]
        public void Construct(DungeonManager dungeonManager,StageManager stageManager )
        {
            this.dungeonManager = dungeonManager;
            this.stageManager=stageManager;
            if (dungeonManager == null)
            {
                Debug.LogWarning("[WorldmapController] DungeonManager가 주입되지 않았습니다. 던전 관련 기능이 작동하지 않습니다.");
            }
        }
        protected override void Awake()
        {
            base.Awake();
            viewPort = mapViewport != null ? mapViewport : transform as RectTransform;
            SetDetailsVisible(false);
        }

        private void LateUpdate()
        {
            ResizePaperToScreen();
            RefreshExploration();
        }

        #region Public 제어 메서드

        /// <summary>
        /// 월드맵 UI를 켜거나 끕니다.
        /// </summary>
        public override void Toggle()
        {
            if (transitionRoutine != null) return;
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>
        /// 월드맵 UI를 강제로 켭니다.
        /// </summary>
        public void Show()
        {
            Open();
        }

        /// <summary>
        /// 월드맵 UI를 강제로 끕니다.
        /// </summary>
        public void Hide()
        {
            Close();
        }

        public override void Open(bool closeOthers = true)
        {
            if (IsOpen) return;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            base.Open(closeOthers);
            Canvas.ForceUpdateCanvases();
            ResizePaperToScreen();
            RefreshExploration();
            FitMapToView();
            StageNumberChange();
            SetDetailsVisible(false);
            transitionRoutine = StartCoroutine(OpenRoutine());
        }

        public override void Close()
        {
            if (!IsOpen)
            {
                gameObject.SetActive(false);
                return;
            }
            if (isClosing) return;
            isClosing = true;
            if (transitionRoutine != null) StopCoroutine(transitionRoutine);
            SetDetailsVisible(false);
            transitionRoutine = StartCoroutine(CloseRoutine());
        }

        private IEnumerator OpenRoutine()
        {
            yield return PlayFrames(openingFrames);
            if (paperImage != null && idlePaper != null) paperImage.sprite = idlePaper;
            SetDetailsVisible(true);
            UpdatePlayerIconPosition();
            transitionRoutine = null;
        }

        private IEnumerator CloseRoutine()
        {
            yield return PlayFrames(closingFrames);
            transitionRoutine = null;
            isClosing = false;
            base.Close();
            gameObject.SetActive(false);
        }

        private IEnumerator PlayFrames(Sprite[] frames)
        {
            if (paperImage == null || frames == null) yield break;
            var wait = new WaitForSecondsRealtime(1f / Mathf.Max(1f, animationFramesPerSecond));
            foreach (Sprite frame in frames)
            {
                if (frame == null) continue;
                paperImage.sprite = frame;
                yield return wait;
            }
        }

        private void SetDetailsVisible(bool visible)
        {
            if (detailsGroup == null) return;
            detailsGroup.alpha = visible ? 1f : 0f;
            detailsGroup.interactable = false;
            detailsGroup.blocksRaycasts = false;
        }

        private void ResizePaperToScreen()
        {
            if (paperImage == null || !(transform is RectTransform root)) return;
            Vector2 size = paperImage.rectTransform.sizeDelta;
            if (size.x <= 0f || size.y <= 0f) return;
            float scale = Mathf.Min(2f, root.rect.width * 0.9f / size.x, root.rect.height * 0.94f / size.y);
            paperImage.rectTransform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        }

        #endregion

        /// <summary>
        /// 전달받은 던전 데이터로 월드맵 UI를 생성합니다.
        /// </summary>
        public void DrawMap(
            ICollection<RoomFirstDungeonGenerator.Room> rooms,
            List<Tuple<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room>> connections,
            DungeonData dungeonData)
        {
            ClearMap();
            if (rooms == null || rooms.Count == 0 || roomIconPrefab == null || mapContent == null) return;

            CreateRoomIcons(rooms);
            DrawConnectionLines(connections);
            RefreshExploration();

            // 생성된 맵이 화면에 잘 보이도록 스케일과 위치를 조절
            FitMapToView();
            StageNumberChange();
        }

        /// <summary>
        /// 모든 방의 아이콘을 생성하고 딕셔너리에 저장합니다.
        /// </summary>
        private void CreateRoomIcons(ICollection<RoomFirstDungeonGenerator.Room> rooms)
        {
            foreach (RoomFirstDungeonGenerator.Room room in rooms)
            {
                if (room == null) continue;
                GameObject iconObject = Instantiate(roomIconPrefab, mapContent);
                RectTransform iconRect = iconObject.GetComponent<RectTransform>();
                Image iconImage = iconObject.GetComponent<Image>();

                // 방의 그리드 위치를 기반으로 UI 좌표를 설정
                iconRect.anchoredPosition = (Vector2)room.gridPos * iconSpacing;
                iconRect.sizeDelta = new Vector2(roomIconSize, roomIconSize);
                iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = Vector2.one * 0.5f;
                if (iconImage == null) iconImage = iconObject.AddComponent<Image>();
                iconImage.raycastTarget = false;
                var marker = new RoomMarker { Rect = iconRect, Fill = iconImage };
                marker.Border = CreateBorder(iconRect, roomIconSize, 1.2f, Ink);
                var highlight = CreateRoot("CurrentRoomOutline", iconRect);
                CreateBorder(highlight, roomIconSize + 6f, 1.4f, new Color(1f, 0.96f, 0.80f));
                marker.Highlight = highlight.gameObject;
                var symbol = CreateRoot("RoomSymbol", iconRect);
                marker.Symbol = CreateGlyph(symbol, EncounterMapSymbols.HasEncounter(room) ?
                    EncounterMapSymbols.Glyph(room) : SymbolForRoom(room.type), 1.5f);
                marker.SymbolRoot = symbol.gameObject;
                var question = CreateRoot("UnknownRoom", iconRect);
                marker.Question = CreateGlyph(question, new[] { "01110", "10001", "00010", "00100", "00000", "00100" }, 1.5f);
                marker.QuestionRoot = question.gameObject;
                var check = CreateRoot("ClearedCheck", iconRect);
                check.anchoredPosition = new Vector2(roomIconSize * 0.5f, -roomIconSize * 0.5f);
                CreateImage("CheckBacking", check, Vector2.zero, new Vector2(9f, 9f), PaperInk);
                CreateGlyph(check, new[] { "00001", "00010", "10100", "01000" }, 1.2f);
                marker.Check = check.gameObject;
                roomMarkers[room] = marker;
                roomIconMap[room.gridPos] = iconRect;
            }
        }

        /// <summary>
        /// 방과 방 사이를 연결하는 선 UI를 생성합니다.
        /// </summary>
        private void DrawConnectionLines(List<Tuple<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room>> connections)
        {
            if (linePrefab == null || connections == null) return;

            foreach (Tuple<RoomFirstDungeonGenerator.Room, RoomFirstDungeonGenerator.Room> connection in connections)
            {
                // 딕셔너리에서 두 방의 아이콘을 찾아서 연결
                if (connection == null || connection.Item1 == null || connection.Item2 == null) continue;
                if (roomIconMap.TryGetValue(connection.Item1.gridPos, out RectTransform iconA) &&
                    roomIconMap.TryGetValue(connection.Item2.gridPos, out RectTransform iconB))
                {
                    connectionMarkers.Add(new ConnectionMarker { A = connection.Item1, B = connection.Item2,
                        Image = DrawLine(iconA.anchoredPosition, iconB.anchoredPosition) });
                }
            }
        }

        /// <summary>
        /// 플레이어의 현재 방을 DungeonManager로부터 직접 받아와 아이콘 위치를 업데이트합니다.
        /// 이 방식은 모든 방을 순회하는 것보다 훨씬 효율적입니다.
        /// </summary>
        private void UpdatePlayerIconPosition()
        {
            if (dungeonManager == null || playerIcon == null) return;

            RoomFirstDungeonGenerator.Room currentPlayerRoom = dungeonManager.CurrentPlayerRoom;

            if (currentPlayerRoom != null && roomIconMap.TryGetValue(currentPlayerRoom.gridPos, out RectTransform roomIcon))
            {
                playerIcon.gameObject.SetActive(roomIcon.gameObject.activeSelf);
                playerIcon.anchoredPosition = roomIcon.anchoredPosition + Vector2.up * (roomIconSize * 0.5f + 7f);
                playerIcon.sizeDelta = new Vector2(7f, 7f);
                playerIcon.SetAsLastSibling();
            }
            else playerIcon.gameObject.SetActive(false);
        }

        /// <summary>
        /// 생성된 맵의 전체 크기에 맞춰 UI가 화면에 잘 보이도록 스케일과 위치를 조절합니다.
        /// </summary>
        private void FitMapToView()
        {
            if (viewPort == null) viewPort = mapViewport != null ? mapViewport : transform as RectTransform;
            if (roomIconMap.Count == 0 || viewPort == null || mapContent == null) return;

            // 모든 아이콘을 포함하는 경계를 계산
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            bool hasVisibleRoom = false;
            foreach (RectTransform icon in roomIconMap.Values)
            {
                if (!icon.gameObject.activeSelf) continue;
                hasVisibleRoom = true;
                min.x = Mathf.Min(min.x, icon.anchoredPosition.x);
                min.y = Mathf.Min(min.y, icon.anchoredPosition.y);
                max.x = Mathf.Max(max.x, icon.anchoredPosition.x);
                max.y = Mathf.Max(max.y, icon.anchoredPosition.y);
            }
            if (!hasVisibleRoom) return;

            Vector2 mapSize = max - min;
            Vector2 mapCenter = min + mapSize / 2;

            // 화면 크기와 맵 크기를 비교하여 최적의 스케일 값을 계산
            float scaleX = (viewPort.rect.width - mapPadding) / (mapSize.x + roomIconSize + 16f);
            float scaleY = (viewPort.rect.height - mapPadding) / (mapSize.y + roomIconSize + 24f);
            float optimalScale = Mathf.Min(scaleX, scaleY);
            optimalScale = Mathf.Clamp(optimalScale, 0.01f, 2.0f);

            // 계산된 스케일과 위치를 적용
            mapContent.localScale = new Vector3(optimalScale, optimalScale, 1f);
            mapContent.anchoredPosition = -mapCenter * optimalScale;
        }

        /// <summary>
        /// 두 지점 사이에 선 UI를 그립니다.
        /// </summary>
        private Image DrawLine(Vector2 posA, Vector2 posB)
        {
            Image lineImage = Instantiate(linePrefab, mapContent);
            lineImage.color = new Color(0.24f, 0.20f, 0.12f, 0.8f);
            lineImage.raycastTarget = false;
            RectTransform lineRect = lineImage.rectTransform;
            lineRect.SetAsFirstSibling(); // 선이 아이콘 뒤에 그려지도록

            Vector2 diff = posB - posA;
            lineRect.sizeDelta = new Vector2(Mathf.Max(0f, diff.magnitude - roomIconSize - 3f), 1.2f);
            lineRect.anchoredPosition = posA + diff / 2; // 위치를 두 점의 중앙으로 설정
            lineRect.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg); // 각도를 계산하여 회전
            return lineImage;
        }

        /// <summary>
        /// 전체 구조를 표시하되 미방문 방의 종류는 물음표로 유지합니다.
        /// </summary>
        private void RefreshExploration()
        {
            if (roomMarkers.Count == 0) return;
            var currentRoom = dungeonManager != null ? dungeonManager.CurrentPlayerRoom : null;
            WorldmapExploration.Collect(roomMarkers.Keys, currentRoom, revealedRooms, visibleRooms);
            bool visibilityChanged = false;
            foreach (var pair in roomMarkers)
            {
                var room = pair.Key;
                var marker = pair.Value;
                bool visible = visibleRooms.Contains(room);
                bool revealed = revealedRooms.Contains(room);
                bool current = room == currentRoom;
                bool encounter = EncounterMapSymbols.HasEncounter(room);
                bool finished = encounter && EncounterMapSymbols.Finished(room);
                bool failed = encounter && EncounterMapSymbols.Failed(room);
                int state = (visible ? 1 : 0) | (revealed ? 2 : 0) | (current ? 4 : 0) | (room.cleared ? 8 : 0) |
                    (finished ? 16 : 0) | (failed ? 32 : 0);
                if (marker.State == state) continue;
                visibilityChanged |= marker.Rect.gameObject.activeSelf != visible;
                marker.State = state;
                marker.Rect.gameObject.SetActive(visible);
                if (!visible) continue;
                Color ink = current ? new Color(1f, 0.96f, 0.80f) : Ink;
                if (!current && (!revealed || room.cleared)) ink.a = 0.6f;
                marker.Fill.color = current ? new Color(0.23f, 0.18f, 0.10f) :
                    room.cleared && revealed ? new Color(0.68f, 0.60f, 0.42f, 0.55f) : PaperInk;
                foreach (var border in marker.Border) border.color = ink;
                Color symbolColor = encounter ? EncounterMapSymbols.ColorFor(room) : ink;
                foreach (var pixel in marker.Symbol) pixel.color = symbolColor;
                foreach (var pixel in marker.Question) pixel.color = Ink;
                marker.Highlight.SetActive(current);
                marker.SymbolRoot.SetActive(revealed);
                marker.QuestionRoot.SetActive(!revealed);
                marker.Check.SetActive(revealed && (encounter ? finished && !failed : room.cleared));
            }
            foreach (var line in connectionMarkers)
            {
                bool show = WorldmapExploration.ShowConnection(line.A, line.B);
                line.Image.gameObject.SetActive(show);
                line.Image.color = new Color(Ink.r, Ink.g, Ink.b,
                    revealedRooms.Contains(line.A) && revealedRooms.Contains(line.B) ? 0.85f : 0.35f);
            }
            if (visibilityChanged) FitMapToView();
            UpdatePlayerIconPosition();
        }

        private static RectTransform CreateRoot(string name, Transform parent)
        {
            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one * 0.5f;
            root.sizeDelta = Vector2.zero;
            return root;
        }

        private static Image CreateImage(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var rect = CreateRoot(name, parent);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image[] CreateBorder(Transform parent, float size, float thickness, Color color)
        {
            float edge = (size - thickness) * 0.5f;
            return new[] {
                CreateImage("Top", parent, Vector2.up * edge, new Vector2(size, thickness), color),
                CreateImage("Bottom", parent, Vector2.down * edge, new Vector2(size, thickness), color),
                CreateImage("Left", parent, Vector2.left * edge, new Vector2(thickness, size), color),
                CreateImage("Right", parent, Vector2.right * edge, new Vector2(thickness, size), color)
            };
        }

        private static Image[] CreateGlyph(Transform parent, string[] rows, float pixelSize)
        {
            var pixels = new List<Image>();
            for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < rows[y].Length; x++)
            {
                if (rows[y][x] != '1') continue;
                var position = new Vector2(x - (rows[y].Length - 1) * 0.5f, (rows.Length - 1) * 0.5f - y) * pixelSize;
                pixels.Add(CreateImage("Pixel", parent, position, Vector2.one * pixelSize, Ink));
            }
            return pixels.ToArray();
        }

        private static string[] SymbolForRoom(RoomFirstDungeonGenerator.RoomType type)
        {
            switch (type)
            {
                case RoomFirstDungeonGenerator.RoomType.Start:
                    return new[] { "0001000", "0011100", "0111110", "1100011", "0100010", "0101010", "0111110" };
                case RoomFirstDungeonGenerator.RoomType.Shop:
                    return new[] { "0011100", "0100010", "1111111", "1000001", "1010101", "1000001", "1111111" };
                case RoomFirstDungeonGenerator.RoomType.Boss:
                    return new[] { "0111110", "1111111", "1011101", "1001001", "0111110", "0010100", "0011100" };
                case RoomFirstDungeonGenerator.RoomType.Item:
                    return new[] { "0111110", "1100011", "1111111", "1001001", "1001001", "1111111" };
                case RoomFirstDungeonGenerator.RoomType.Stage4Passage:
                    return new[] { "0001000", "0001100", "1111110", "1111111", "1111110", "0001100", "0001000" };
                default: return new[] { "11", "11" };
            }
        }

        /// <summary>
        /// 월드맵의 모든 아이콘과 선을 지웁니다.
        /// </summary>
        private void ClearMap()
        {
            if (mapContent == null) return;
            foreach (Transform child in mapContent)
            {
                // 플레이어 아이콘은 지우지 않도록 예외 처리
                if (playerIcon != null && child == playerIcon.transform) continue;
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            roomIconMap.Clear();
            roomMarkers.Clear();
            connectionMarkers.Clear();
            revealedRooms.Clear();
            visibleRooms.Clear();
        }

        private void StageNumberChange()
        {
            if (StageNumber != null && stageManager?.CurrentStage != null)
            {
                StageNumber.SetText("Stage {0}-{1}", stageManager.CurrentStage.chapterNumber, stageManager.CurrentStage.stageNumber);
            }
        }

        private void OnLocaleChanged(Locale _)
        {
            StageNumberChange();
        }
    }

    internal static class WorldmapExploration
    {
        public static void Collect(IEnumerable<RoomFirstDungeonGenerator.Room> rooms,
            RoomFirstDungeonGenerator.Room current, HashSet<RoomFirstDungeonGenerator.Room> revealed,
            HashSet<RoomFirstDungeonGenerator.Room> visible)
        {
            revealed.Clear();
            visible.Clear();
            foreach (var room in rooms)
            {
                if (room == null) continue;
                visible.Add(room);
                if (room.visited || room == current || room.type == RoomFirstDungeonGenerator.RoomType.Start)
                    revealed.Add(room);
            }
        }

        public static bool ShowConnection(RoomFirstDungeonGenerator.Room a, RoomFirstDungeonGenerator.Room b)
        {
            return a != null && b != null;
        }
    }
}

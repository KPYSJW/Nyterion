using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.UI.Skill;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>스킬 보관함 페이지 버튼을 씬에 생성하고 UI 참조를 연결한다.</summary>
    public static class SkillPaginationHierarchySetup
    {
        private const string Output = "output/skill-pagination";

        [MenuItem("Tools/Nytherion/스킬/보관함 페이지 하이라키 생성·연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("플레이를 종료한 뒤 실행해 주세요.");
            Directory.CreateDirectory(Output);
            const string path = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (!File.Exists(Output + "/GameScene-before.unity") &&
                    !EditorSceneManager.SaveScene(scene, Output + "/GameScene-before.unity", true))
                    throw new InvalidOperationException("변경 전 씬 사본 저장 실패");
                GameSceneUIRefs refs = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .Single(ui => ui.storageContent != null);
                CreateAndConnect(refs);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("씬 저장 실패");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void CreateAndConnect(GameSceneUIRefs refs)
        {
            RectTransform content = (RectTransform)refs.storageContent;
            ScrollRect scroll = content.GetComponentInParent<ScrollRect>(true);
            if (scroll == null) throw new InvalidOperationException("스킬 보관함 ScrollRect 참조 누락");
            Transform parent = scroll.transform.parent;
            RectTransform pages = parent.Find("SkillStoragePages") as RectTransform;
            if (pages == null)
            {
                RectTransform template = refs.GetComponentsInChildren<RectTransform>(true)
                    .FirstOrDefault(rect => rect.name == "RelicStoragePages");
                if (template == null)
                    template = refs.gameObject.scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<RectTransform>(true))
                        .First(rect => rect.name == "RelicStoragePages");
                pages = Object.Instantiate(template, parent, false);
                pages.name = "SkillStoragePages";
                Undo.RegisterCreatedObjectUndo(pages.gameObject, "스킬 페이지 UI 생성");
            }
            pages.anchorMin = pages.anchorMax = new Vector2(0.5f, 0f);
            pages.pivot = new Vector2(0.5f, 0.5f);
            pages.anchoredPosition = new Vector2(0f, 32f);
            pages.sizeDelta = new Vector2(((RectTransform)parent).rect.width, 36f);
            pages.gameObject.SetActive(true);
            Undo.RecordObject(refs, "스킬 보관함 페이지 참조 연결");
            refs.SkillPreviousPageButton = pages.Find("Previous").GetComponent<Button>();
            refs.SkillNextPageButton = pages.Find("Next").GetComponent<Button>();
            refs.SkillPageText = pages.Find("Page").GetComponent<TMP_Text>();
            refs.SkillPreviousPageButton.onClick = new Button.ButtonClickedEvent();
            refs.SkillNextPageButton.onClick = new Button.ButtonClickedEvent();
            refs.SkillPageText.text = "1 / 1";
            Button sort = pages.Find("Sort")?.GetComponent<Button>();
            if (sort == null)
            {
                Button template = refs.gameObject.scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Button>(true))
                    .First(button => button.name == "Sort" && button.transform.parent.name == "RelicStoragePages");
                sort = Object.Instantiate(template, pages, false);
                sort.name = "Sort";
                Undo.RegisterCreatedObjectUndo(sort.gameObject, "스킬 정렬 버튼 생성");
            }
            RectTransform sortRect = (RectTransform)sort.transform;
            sortRect.anchorMin = sortRect.anchorMax = sortRect.pivot = Vector2.one * 0.5f;
            // 유물 페이지에서 복제된 불필요한 삭제 버튼을 제거하고 그 자리에 정렬 버튼을 둔다.
            RectTransform dismantleRect = pages.Find("Dismantle") as RectTransform;
            sortRect.anchoredPosition = dismantleRect != null
                ? dismantleRect.anchoredPosition
                : new Vector2(179.5f, 0f);
            if (dismantleRect != null) Undo.DestroyObjectImmediate(dismantleRect.gameObject);
            sort.onClick = new Button.ButtonClickedEvent();
            sort.gameObject.SetActive(true);
            refs.SkillStorageSortButton = sort;

            // 스크롤바 자동 숨김이 Viewport 크기를 바꾸지 않도록 페이지 영역으로 고정한다.
            Undo.RecordObject(scroll, "스킬 보관함 스크롤 해제");
            if (scroll.horizontalScrollbar != null) scroll.horizontalScrollbar.gameObject.SetActive(false);
            if (scroll.verticalScrollbar != null) scroll.verticalScrollbar.gameObject.SetActive(false);
            scroll.horizontalScrollbar = null;
            scroll.verticalScrollbar = null;
            scroll.horizontal = scroll.vertical = false;
            scroll.enabled = false;
            RectTransform viewport = scroll.viewport;
            Undo.RecordObject(viewport, "스킬 보관함 표시 영역 설정");
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(0f, 64f);
            viewport.offsetMax = Vector2.zero;
            Undo.RecordObject(content, "스킬 보관함 페이지 크기 설정");
            content.anchoredPosition = Vector2.zero;
            GridLayoutGroup layout = content.GetComponent<GridLayoutGroup>();
            Undo.RecordObject(layout, "스킬 보관함 페이지 배치 설정");
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = SkillUIController.StorageColumns;
            layout.cellSize = Vector2.one * SkillUIController.StorageSlotSize;
            layout.spacing = Vector2.one * SkillUIController.StorageSlotSpacing;
            layout.padding = new RectOffset(0, 0, 0, 0);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                layout.padding.vertical + SkillUIController.StorageRows * SkillUIController.StorageSlotSize +
                (SkillUIController.StorageRows - 1) * layout.spacing.y);
            EditorUtility.SetDirty(refs);
        }

    }
}

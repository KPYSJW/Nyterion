using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using Nytherion.UI.Inventory;
using Nytherion.UI.RelicBoard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class RelicDismantleSetup
    {
        private const string Output = "output/relic-dismantle";
        private const string RewardsPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDismantleRewards.asset";
        private const string ManagerPath = "Assets/Prefabs/Infrastructure/Managers/RelicManager.prefab";
        private static readonly string[] ScenePaths = { "Assets/Scenes/GameScene.unity", "Assets/Scenes/test2.unity" };

        [MenuItem("Tools/Nytherion/유물/분해 UI 설정 및 검증")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("플레이 종료 후 실행해 주세요.");
            Directory.CreateDirectory(Output);
            RelicDismantleRewards rewards = AssetDatabase.LoadAssetAtPath<RelicDismantleRewards>(RewardsPath);
            if (rewards == null)
            {
                rewards = ScriptableObject.CreateInstance<RelicDismantleRewards>();
                AssetDatabase.CreateAsset(rewards, RewardsPath);
            }
            GameObject managerPrefab = PrefabUtility.LoadPrefabContents(ManagerPath);
            try
            {
                Set(managerPrefab.GetComponent<RelicManager>(), "dismantleRewards", rewards);
                PrefabUtility.SaveAsPrefabAsset(managerPrefab, ManagerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(managerPrefab); }

            Scene source = SceneManager.GetSceneByPath(ScenePaths[0]);
            bool openedSource = !source.IsValid() || !source.isLoaded;
            if (openedSource) source = EditorSceneManager.OpenScene(ScenePaths[0], OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs templateRefs = source.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true)).First();
                Require(templateRefs.DismantlePanel != null && templateRefs.InventoryDismantleButton != null, "기존 장비 분해 UI 참조");
                foreach (string path in ScenePaths)
                {
                    Scene scene = SceneManager.GetSceneByPath(path);
                    bool opened = !scene.IsValid() || !scene.isLoaded;
                    if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        string backup = Output + "/" + scene.name + "-before.unity";
                        if (!File.Exists(backup)) EditorSceneManager.SaveScene(scene, backup, true);
                        foreach (RelicGridUI ui in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RelicGridUI>(true)))
                        {
                            if (ui.IsWindowMode)
                            {
                                continue;
                            }
                            Build(ui, templateRefs);
                        }
                        EditorSceneManager.MarkSceneDirty(scene);
                        Require(EditorSceneManager.SaveScene(scene), path + " 저장");
                    }
                    finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
                }
            }
            finally { if (openedSource) EditorSceneManager.CloseScene(source, true); }
        }

        private static void Build(RelicGridUI ui, GameSceneUIRefs templateRefs)
        {
            if (ui.DismantlePanel != null) return;
            RectTransform board = (RectTransform)ui.placedBlocksContainer.parent;
            GameObject panelObject = Object.Instantiate(templateRefs.DismantlePanel.gameObject, board.parent);
            panelObject.name = "RelicDismantlePanel";
            Undo.RegisterCreatedObjectUndo(panelObject, "유물 분해 패널 추가");
            panelObject.SetActive(false);
            RectTransform rect = (RectTransform)panelObject.transform;
            rect.anchorMin = board.anchorMin;
            rect.anchorMax = board.anchorMax;
            rect.pivot = board.pivot;
            rect.anchoredPosition = board.anchoredPosition;
            rect.sizeDelta = board.sizeDelta;
            rect.localScale = board.localScale;
            InventoryDismantlePanel original = panelObject.GetComponent<InventoryDismantlePanel>();
            var serialized = new SerializedObject(original);
            RelicDismantlePanel panel = panelObject.AddComponent<RelicDismantlePanel>();
            foreach (string field in new[] { "slotParent", "dismantleButton", "resetButton", "maxRarityDropdown",
                "bulkStageButton", "expectedGoldText", "emptyHint" })
                Set(panel, field, serialized.FindProperty(field).objectReferenceValue);
            GameObject slotTemplate = ((Component)serialized.FindProperty("slotTemplate").objectReferenceValue).gameObject;
            Object.DestroyImmediate(original);
            Object.DestroyImmediate(slotTemplate);
            Set(panel, "replacedPanels", new[] { ui.gridRoot.gameObject, ui.placedBlocksContainer.gameObject, ui.previewContainer.gameObject });
            panel.transform.Find("Header").GetComponent<TMP_Text>().text = "유물 분해";
            panel.transform.Find("Scroll/Viewport/EmptyHint").GetComponent<TMP_Text>().text =
                "보관함 유물을 드래그하거나 우클릭하세요.\n대기 유물은 우클릭으로 되돌릴 수 있습니다.";
            GridLayoutGroup layout = panel.GetComponentInChildren<GridLayoutGroup>(true);
            layout.cellSize = Vector2.one * 104f;
            layout.spacing = Vector2.one * 8f;
            layout.constraintCount = Mathf.Max(1, Mathf.FloorToInt((board.rect.width - 68f) / 112f));

            Transform pages = ui.blockStorageParent.parent.Find("RelicStoragePages");
            Button sort = pages.Find("Sort").GetComponent<Button>();
            Button toggle = Object.Instantiate(templateRefs.InventoryDismantleButton, pages);
            toggle.name = "Dismantle";
            toggle.onClick = new Button.ButtonClickedEvent();
            RectTransform toggleRect = (RectTransform)toggle.transform;
            RectTransform sortRect = (RectTransform)sort.transform;
            toggleRect.anchorMin = sortRect.anchorMin;
            toggleRect.anchorMax = sortRect.anchorMax;
            toggleRect.pivot = sortRect.pivot;
            toggleRect.anchoredPosition = sortRect.anchoredPosition - new Vector2(sortRect.rect.width + 12f, 0f);
            toggle.gameObject.SetActive(true);
            Set(ui, "storageDismantleButton", toggle);
            Set(ui, "dismantlePanel", panel);
        }

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
            if (target is Object obj) EditorUtility.SetDirty(obj);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

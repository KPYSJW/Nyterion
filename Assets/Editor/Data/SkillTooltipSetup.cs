using System;
using System.IO;
using Nytherion.UI.Skill;
using Nytherion.Core.Utils;
using Nytherion.Editor.Localization;
using Nytherion.Data.ScriptableObjects.Skill;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEditor.Localization;
using UnityEngine.Localization.Tables;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.Editor
{
    /// <summary>스킬 전용 툴팁을 Unity 에디터에서 생성하고 컨트롤러 프리팹에 연결한다.</summary>
    [InitializeOnLoad]
    public static class SkillTooltipSetup
    {
        public const string Output = "output/skill-tooltip";
        public const string PrefabPath = "Assets/Prefabs/UI/Skills/SkillTooltip.prefab";
        private const string ControllerPath = "Assets/Prefabs/Infrastructure/Managers/SkillUIController.prefab";

        static SkillTooltipSetup() { EditorApplication.update += Update; }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            string sceneRequest = Output + "/game-scene.request";
            if (File.Exists(sceneRequest))
            {
                File.Delete(sceneRequest);
                try { ConfigureGameScene(); }
                catch (Exception error)
                {
                    File.WriteAllText(Output + "/game-scene.txt", "FAIL " + error);
                    Debug.LogException(error);
                }
                return;
            }
            string descriptionRequest = Output + "/descriptions.request";
            if (File.Exists(descriptionRequest))
            {
                File.Delete(descriptionRequest);
                try { SimplifyDescriptions(); }
                catch (Exception error)
                {
                    File.WriteAllText(Output + "/descriptions.txt", "FAIL " + error);
                    Debug.LogException(error);
                }
                return;
            }
            string layoutRequest = Output + "/layout.request";
            if (File.Exists(layoutRequest))
            {
                File.Delete(layoutRequest);
                GameObject tooltip = PrefabUtility.LoadPrefabContents(PrefabPath);
                try
                {
                    RectOffset padding = tooltip.GetComponent<VerticalLayoutGroup>().padding;
                    padding.left = padding.right = 48;
                    padding.top = 44;
                    PrefabUtility.SaveAsPrefabAsset(tooltip, PrefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(tooltip); }
                return;
            }
            string request = Output + "/setup.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            try { Create(); }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/setup.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Skills/GameScene 툴팁 연결")]
        public static void ConfigureGameScene()
        {
            Directory.CreateDirectory(Output);
            const string scenePath = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            if (!alreadyOpen) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                GameSceneUIRefs refs = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    refs = root.GetComponentInChildren<GameSceneUIRefs>(true);
                    if (refs != null) break;
                }
                if (refs == null || refs.SkillMainPanel == null)
                    throw new InvalidOperationException("GameScene 스킬 UI 참조가 없습니다.");
                Canvas rootCanvas = refs.SkillMainPanel.GetComponentInParent<Canvas>().rootCanvas;
                SkillTooltip tooltip = refs.SkillTooltip;
                if (tooltip == null)
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, rootCanvas.transform);
                    instance.name = "SkillTooltip";
                    tooltip = instance.GetComponent<SkillTooltip>();
                }
                tooltip.transform.SetParent(rootCanvas.transform, false);
                tooltip.transform.SetAsLastSibling();
                Canvas canvas = tooltip.GetComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingLayerID = rootCanvas.sortingLayerID;
                canvas.sortingOrder = 920;
                CanvasGroup group = tooltip.GetComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = group.blocksRaycasts = false;
                var serialized = new SerializedObject(refs);
                Assign(serialized, "skillTooltip", tooltip);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(tooltip.transform);
                PrefabUtility.RecordPrefabInstancePropertyModifications(canvas);
                PrefabUtility.RecordPrefabInstancePropertyModifications(group);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("GameScene 저장에 실패했습니다.");
                if (refs.SkillTooltip != tooltip || tooltip.transform.parent != rootCanvas.transform ||
                    !canvas.overrideSorting || canvas.sortingOrder != 920 || group.blocksRaycasts)
                    throw new InvalidOperationException("스킬 툴팁 씬 설정 검증에 실패했습니다.");
                File.WriteAllText(Output + "/game-scene.txt",
                    "PASS GameScene: Canvas/SkillTooltip 프리팹 인스턴스, UIRefs 참조, Override Sorting=true, Order=920, 레이캐스트 차단 없음. 씬 저장 완료.");
            }
            finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Nytherion/Skills/Create Skill Tooltip")]
        public static void Create()
        {
            SkillBookSetup.BuildSkillTooltipPrefabAndLinkController();
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/setup.txt", "PASS: 보라색 책 스킬 툴팁 프리팹 생성 및 SkillUIController Inspector 참조 연결 완료");
        }

        private static void CreateLegacyUnused()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.UI);
            if (collection != null)
            {
                foreach (var table in collection.StringTables)
                {
                    bool korean = table.LocaleIdentifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                    foreach (string key in new[] { "ui.skill_tooltip.progress", "ui.skill_tooltip.stats" })
                    {
                        var entry = LocalizationTranslationCatalog.UIEntries[key];
                        table.AddEntry(key, korean ? entry.Korean : entry.English).IsSmart = true;
                    }
                    EditorUtility.SetDirty(table);
                    AssetDatabase.SaveAssetIfDirty(table);
                }
                EditorUtility.SetDirty(collection.SharedData);
                AssetDatabase.SaveAssetIfDirty(collection.SharedData);
            }
            const string imagePath = "Assets/Nytherion/Art/UI/Skills/SkillTooltip.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(imagePath);
            importer.spriteBorder = new Vector4(4f, 4f, 4f, 4f);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            Sprite background = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
            Sprite levelIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Nytherion/Art/UI/Relics/LevelIcon.png");
            Sprite levelEmptyIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Nytherion/Art/UI/Relics/LevelEmptyIcon.png");
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (background == null || levelIcon == null || levelEmptyIcon == null || font == null)
                throw new InvalidOperationException("툴팁 이미지, 레벨 아이콘 또는 기존 UI 폰트가 없습니다.");

            GameObject root = new GameObject("SkillTooltip", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasGroup), typeof(Image), typeof(VerticalLayoutGroup), typeof(SkillTooltip));
            try
            {
                RectTransform rect = (RectTransform)root.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(680f, 600f);
                Canvas canvas = root.GetComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 1000;
                CanvasGroup group = root.GetComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = group.blocksRaycasts = false;
                Image image = root.GetComponent<Image>();
                image.sprite = background;
                image.type = Image.Type.Simple;
                image.pixelsPerUnitMultiplier = 1f;
                image.raycastTarget = false;
                VerticalLayoutGroup layout = root.GetComponent<VerticalLayoutGroup>();
                layout.padding = new RectOffset(48, 48, 44, 32);
                layout.spacing = 16f;
                layout.childAlignment = TextAnchor.UpperCenter;
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
                layout.enabled = false;

                var title = CreateText(root.transform, "Name", font, 30f, TextAlignmentOptions.Center);
                SetChildRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(415f, -65f), new Vector2(320f, 40f));
                var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                iconObject.transform.SetParent(root.transform, false);
                SetChildRect((RectTransform)iconObject.transform, new Vector2(0.5f, 0.5f), new Vector2(84f, -84f), new Vector2(98f, 98f));
                Image icon = iconObject.GetComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                iconObject.GetComponent<LayoutElement>().preferredHeight = 96f;
                var levelPanelObject = new GameObject("LevelIconPanel", typeof(RectTransform));
                levelPanelObject.transform.SetParent(root.transform, false);
                RectTransform levelIconPanel = (RectTransform)levelPanelObject.transform;
                SetChildRect(levelIconPanel, new Vector2(0.5f, 0.5f), new Vector2(415f, -110f), new Vector2(400f, 32f));
                var stats = CreateText(root.transform, "Stats", font, 24f, TextAlignmentOptions.TopLeft);
                SetChildRect(stats.rectTransform, new Vector2(0f, 1f), new Vector2(50f, -175f), new Vector2(580f, 120f));
                var description = CreateText(root.transform, "Description", font, 24f, TextAlignmentOptions.TopLeft);
                SetChildRect(description.rectTransform, new Vector2(0f, 1f), new Vector2(50f, -310f), new Vector2(580f, 240f));
                SerializedObject serialized = new SerializedObject(root.GetComponent<SkillTooltip>());
                Assign(serialized, "canvasGroup", group);
                Assign(serialized, "nameText", title);
                Assign(serialized, "skillIcon", icon);
                Assign(serialized, "levelIconPanel", levelIconPanel);
                Assign(serialized, "levelIcon", levelIcon);
                Assign(serialized, "levelEmptyIcon", levelEmptyIcon);
                Assign(serialized, "statsText", stats);
                Assign(serialized, "descriptionText", description);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                GameObject controller = PrefabUtility.LoadPrefabContents(ControllerPath);
                try
                {
                    var controllerSerialized = new SerializedObject(controller.GetComponent<SkillUIController>());
                    Assign(controllerSerialized, "skillTooltipPrefab", prefab.GetComponent<SkillTooltip>());
                    controllerSerialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(controller, ControllerPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(controller); }
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/setup.txt", "PASS: 스킬 전용 프리팹 생성 및 SkillUIController Inspector 참조 연결 완료");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [MenuItem("Tools/Nytherion/Skills/Simplify Skill Descriptions")]
        public static void SimplifyDescriptions()
        {
            var results = new List<string>();
            var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Skills);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillData",
                new[] { "Assets/Nytherion/Data/ScriptableObjects/Skill" }))
            {
                SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!LocalizationTranslationCatalog.SkillKoreanDescriptions.TryGetValue(skill.skillID, out string description))
                    throw new InvalidOperationException("간략 설명이 없는 스킬: " + skill.skillID);
                skill.description = description;
                EditorUtility.SetDirty(skill);
                AssetDatabase.SaveAssetIfDirty(skill);
                if (collection != null)
                {
                    foreach (StringTable table in collection.StringTables)
                    {
                        bool korean = table.LocaleIdentifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                        table.AddEntry(LocalizationKeys.SkillDescription(skill.skillID), korean
                            ? description : LocalizationTranslationCatalog.SkillEnglishDescriptions[skill.skillID]);
                        EditorUtility.SetDirty(table);
                        AssetDatabase.SaveAssetIfDirty(table);
                    }
                }
                results.Add(skill.skillID + ": " + description);
            }
            if (collection != null)
            {
                EditorUtility.SetDirty(collection.SharedData);
                AssetDatabase.SaveAssetIfDirty(collection.SharedData);
            }
            var uiCollection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.UI);
            if (uiCollection != null)
            {
                var entry = LocalizationTranslationCatalog.UIEntries["ui.skill_tooltip.stats"];
                foreach (StringTable table in uiCollection.StringTables)
                {
                    table.AddEntry(entry.Key, table.LocaleIdentifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase)
                        ? entry.Korean : entry.English).IsSmart = true;
                    EditorUtility.SetDirty(table);
                    AssetDatabase.SaveAssetIfDirty(table);
                }
                EditorUtility.SetDirty(uiCollection.SharedData);
                AssetDatabase.SaveAssetIfDirty(uiCollection.SharedData);
            }
            Directory.CreateDirectory(Output);
            File.WriteAllLines(Output + "/descriptions.txt", results);
            GenerateSkillRelics.UpdateAllSkillRelicDescriptions(silent: true);
        }

        private static void SetChildRect(RectTransform rect, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font,
            float size, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = alignment;
            text.enableWordWrapping = true;
            text.raycastTarget = false;
            return text;
        }

        private static void Assign(SerializedObject target, string field, UnityEngine.Object value)
        {
            target.FindProperty(field).objectReferenceValue = value;
        }
    }
}

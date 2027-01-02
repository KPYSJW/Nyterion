using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using TMPro;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    public static class ManaPresentationSetup
    {
        private const string Output = "output/player-mana";
        // 최대 마나 100과 초당 회복 5를 기준으로 반복 공격·소환·광역기의 비용을 구분합니다.
        private static readonly Dictionary<string, int> Costs = new Dictionary<string, int>
        {
            { "Blackhole_Skill", 35 }, { "BubbleShield_Skill", 30 },
            { "ChainIgnition_Skill", 15 }, { "Decoy_Skill", 25 }, { "Lifesteal_Skill", 25 },
            { "MeteorStrike_Skill", 60 }, { "MultiShot_Skill", 10 }, { "Overdrive_Skill", 40 },
            { "PortalGate_Skill", 20 }, { "ProjectileGate_Skill", 30 }, { "PyroTank_Skill", 25 },
            { "Shadow_Clone_Skill", 30 }, { "Soul_Eater_Skill", 10 },
            { "Turret_Skill", 20 }
        };

        [MenuItem("Tools/Nytherion/Player/현재 마나만 표시 적용")]
        public static void ApplyCurrentManaOnly()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            const string path = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) Require(EditorSceneManager.SaveScene(scene,
                    Output + "/GameScene-before-current-text-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true), "씬 사본 저장 실패");
                HPBarUI hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HPBarUI>(true)).Single();
                var properties = new SerializedObject(hud);
                TextMeshProUGUI text = (TextMeshProUGUI)properties.FindProperty("mpText").objectReferenceValue;
                text.text = "100";
                var report = new System.Text.StringBuilder();
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "씬 저장 실패");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Nytherion/Player/마나 텍스트 및 스킬 비용 설정")]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            var report = new System.Text.StringBuilder();
            foreach (var pair in Costs)
            {
                SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(
                    "Assets/Nytherion/Data/ScriptableObjects/Skill/" + pair.Key + ".asset");
                Require(skill != null, pair.Key + " 데이터 누락");
                skill.manaCost = pair.Value;
                EditorUtility.SetDirty(skill);
                Require(skill.Description.Contains("[" + pair.Value + "]"), pair.Key + " 설명 비용 불일치");
                report.AppendLine(pair.Key + ": " + pair.Value);
            }
            var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.UI);
            if (collection != null)
            {
                foreach (var table in collection.StringTables)
                {
                    bool english = table.LocaleIdentifier.Code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                    foreach (string key in new[] { "ui.stat.maxMana", "ui.stat.manaRegenPerSecond", "ui.skill.mana_cost" })
                    {
                        var translation = Localization.LocalizationTranslationCatalog.UIEntries[key];
                        string value = english ? translation.English : translation.Korean;
                        var entry = table.GetEntry(key) ?? table.AddEntry(key, value);
                        entry.Value = value;
                        entry.IsSmart = value.Contains("{0}");
                    }
                    EditorUtility.SetDirty(table);
                }
                EditorUtility.SetDirty(collection.SharedData);
            }
            AssetDatabase.SaveAssets();

            const string scenePath = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty) Require(EditorSceneManager.SaveScene(scene,
                    Output + "/GameScene-before-text-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true), "씬 사본 저장 실패");
                HPBarUI hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HPBarUI>(true)).Single();
                var properties = new SerializedObject(hud);
                TextMeshProUGUI hpText = (TextMeshProUGUI)properties.FindProperty("hpText").objectReferenceValue;
                var fill = (UnityEngine.UI.Image)properties.FindProperty("mpFillImage").objectReferenceValue;
                Transform frame = fill.transform.parent;
                TextMeshProUGUI text = frame.Find("MPText")?.GetComponent<TextMeshProUGUI>();
                if (text == null)
                {
                    GameObject child = UnityEngine.Object.Instantiate(hpText.gameObject, frame, false);
                    child.name = "MPText";
                    text = child.GetComponent<TextMeshProUGUI>();
                }
                text.transform.SetAsLastSibling();
                RectTransform rect = text.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(8f, 4f);
                rect.offsetMax = new Vector2(-8f, -4f);
                text.fontSize = 22f;
                text.fontSizeMin = 18f;
                text.fontSizeMax = 22f;
                text.enableAutoSizing = true;
                text.alignment = TextAlignmentOptions.Center;
                text.enableWordWrapping = false;
                text.raycastTarget = false;
                text.text = "100";
                properties.FindProperty("mpText").objectReferenceValue = text;
                properties.ApplyModifiedPropertiesWithoutUndo();
                text.ForceMeshUpdate(true);
                Require(text.preferredHeight <= rect.rect.height, "마나 텍스트 높이 초과");
                Require(text.preferredWidth <= rect.rect.width, "마나 텍스트 너비 초과");
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "씬 저장 실패");
                report.AppendLine("PASS MPText 22 (최소 18), 중앙 정렬, 여백 좌우 8 / 상하 4, 참조 및 텍스트 영역 검증");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void Require(bool result, string message)
        {
            if (!result) throw new InvalidOperationException(message);
        }
    }
}

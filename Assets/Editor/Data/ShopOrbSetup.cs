using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Stage;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.Services;
using Nytherion.UI.Controllers;
using Nytherion.UI.Inventory;
using Nytherion.UI.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ShopOrbSetup
    {
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string OutputDir = "output/shop-orb";

        public static bool CheckDirtySceneAndClassify(Scene scene, out string reportText, out bool hasNonLayoutDiff)
        {
            hasNonLayoutDiff = false;
            reportText = "CLEAN";
            if (!scene.IsValid() || !scene.isLoaded || !scene.isDirty)
            {
                return true;
            }

            string diskPath = scene.path;
            if (string.IsNullOrEmpty(diskPath) || !File.Exists(diskPath))
            {
                hasNonLayoutDiff = true;
                reportText = "DIRTY_NO_DISK_FILE";
                return false;
            }

            string copyPath = OutputDir + "/" + scene.name + "-dirty-copy.unity";
            if (!EditorSceneManager.SaveScene(scene, copyPath, true))
            {
                hasNonLayoutDiff = true;
                reportText = "FAILED_SAVE_COPY";
                return false;
            }

            string[] diskLines = File.ReadAllLines(diskPath);
            string[] copyLines = File.ReadAllLines(copyPath);

            var sb = new StringBuilder();
            int diffCount = 0;
            int nonLayoutCount = 0;
            int maxLen = Math.Max(diskLines.Length, copyLines.Length);
            if (diskLines.Length != copyLines.Length)
            {
                hasNonLayoutDiff = true;
                sb.AppendLine($"Line count differs: disk={diskLines.Length}, copy={copyLines.Length}");
            }

            for (int i = 0; i < maxLen; i++)
            {
                string a = i < diskLines.Length ? diskLines[i] : "<EOF>";
                string b = i < copyLines.Length ? copyLines[i] : "<EOF>";
                if (a == b) continue;
                diffCount++;
                bool isLayoutOnly = IsAutoLayoutLine(a) && IsAutoLayoutLine(b);
                if (!isLayoutOnly)
                {
                    nonLayoutCount++;
                    if (nonLayoutCount <= 40)
                    {
                        sb.AppendLine($"L{i + 1} DISK: {a}");
                        sb.AppendLine($"L{i + 1} COPY: {b}");
                    }
                }
            }

            if (nonLayoutCount > 0)
            {
                hasNonLayoutDiff = true;
            }

            sb.Insert(0, $"totalDiffLines={diffCount}, nonLayoutDiffLines={nonLayoutCount}\n");
            reportText = sb.ToString();
            File.WriteAllText(OutputDir + "/dirty-diff.txt", reportText, Encoding.UTF8);
            return !hasNonLayoutDiff;
        }

        private static bool IsAutoLayoutLine(string line)
        {
            string trimmed = line.Trim();
            return trimmed.StartsWith("m_AnchoredPosition:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_SizeDelta:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_LocalPosition:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_AnchorMin:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_AnchorMax:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_Pivot:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_VerticalScrollbarValue:", StringComparison.Ordinal) ||
                   trimmed.StartsWith("m_HorizontalScrollbarValue:", StringComparison.Ordinal);
        }

        [MenuItem("Tools/Nytherion/Shop/1단계 GameScene 분해 비율 0.15 적용")]
        public static void ApplyGameSceneValueRatio()
        {
            Scene scene = SceneManager.GetSceneByPath(GameScenePath);
            bool wasLoaded = scene.IsValid() && scene.isLoaded;
            if (!wasLoaded)
            {
                scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                if (!CheckDirtySceneAndClassify(scene, out string dirtyReport, out _))
                {
                    Debug.LogError("[ShopOrbSetup] BLOCKED_DIRTY_SCENE\n" + dirtyReport);
                    return;
                }

                InventoryDismantlePanel[] panels = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<InventoryDismantlePanel>(true))
                    .ToArray();
                Require(panels.Length > 0, "GameScene에 InventoryDismantlePanel이 없습니다.");

                var sb = new StringBuilder();
                foreach (InventoryDismantlePanel panel in panels)
                {
                    var so = new SerializedObject(panel);
                    SerializedProperty ratioProp = so.FindProperty("valueRatio");
                    Require(ratioProp != null, "valueRatio 직렬화 필드를 찾을 수 없습니다.");
                    float before = ratioProp.floatValue;
                    ratioProp.floatValue = InventoryDataManager.EquipmentRefundRatio;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(panel);
                    sb.AppendLine($"Updated {panel.name}.valueRatio: {before} -> {ratioProp.floatValue}");
                }

                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "GameScene 저장 실패");
                Debug.Log("[ShopOrbSetup] " + sb);
            }
            finally
            {
                if (!wasLoaded && scene.IsValid() && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

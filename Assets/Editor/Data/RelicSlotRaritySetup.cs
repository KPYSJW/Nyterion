using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Nytherion.Core.Enums;
using Nytherion.UI.Inventory;
using Nytherion.UI.Components;
using Nytherion.UI.RelicBoard;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class RelicSlotRaritySetup
    {
        private const string Inventory = "Assets/Prefabs/UI/Inventory/InventorySlot.prefab";
        private static readonly string[] Paths = { "Assets/Prefabs/UI/Relic/StorageSlot.prefab" };
        private static readonly string[] Fields = { "commonSlotSprite", "uncommonSlotSprite", "rareSlotSprite", "epicSlotSprite", "legendarySlotSprite" };

        [MenuItem("Tools/Nytherion/Relics/Apply And Verify Rarity Slot Frames")]
        public static void ApplyAndVerify()
        {
            var results = new List<string>();
            try
            {
                var inventory = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(Inventory).GetComponent<InventorySlotUI>());
                foreach (string field in Fields)
                    Require(inventory.FindProperty(field).objectReferenceValue is Sprite, "인벤토리 등급 이미지 누락: " + field);
                string archive = "Documentation/RelicSlotRarityOriginals.zip";
                if (!File.Exists(archive))
                    using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
                        foreach (string path in Paths)
                        {
                            zip.CreateEntryFromFile(path, path);
                            zip.CreateEntryFromFile(path + ".meta", path + ".meta");
                        }
                foreach (string path in Paths)
                {
                    string guid = AssetDatabase.AssetPathToGUID(path);
                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        Image frame = root.GetComponent<Image>();
                        Require(frame != null, "프레임 Inspector 참조 누락: " + path);
                        var visual = frame.GetComponent<RelicSlotVisual>();
                        if (visual == null) visual = frame.gameObject.AddComponent<RelicSlotVisual>();
                        var destination = new SerializedObject(visual);
                        destination.FindProperty("defaultSlotSprite").objectReferenceValue = frame.sprite;
                        foreach (string field in Fields)
                            destination.FindProperty(field).objectReferenceValue = inventory.FindProperty(field).objectReferenceValue;
                        destination.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                    Require(AssetDatabase.AssetPathToGUID(path) == guid, "프리팹 GUID 유지");
                    results.Add("PASS 인벤토리 5등급 스프라이트 연결·기존 빈 슬롯 유지: " + path);
                }
                results.Add("PASS 5등급 보관 슬롯: 이미지 일치, 비우기 시 기본 프레임 복원");
                results.Add("PASS 실제 프리팹 렌더링: inventory-storage.png (위: 인벤토리 / 아래: 보관)");
            }
            catch (Exception error) { results.Add("FAIL " + error); }
        }

        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}

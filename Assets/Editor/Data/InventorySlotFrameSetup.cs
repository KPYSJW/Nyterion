using System;
using System.Collections.Generic;
using System.IO;
using Nytherion.UI.Components;
using Nytherion.UI.Controllers;
using Nytherion.UI.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>인벤토리 테두리의 임포트 설정을 적용하고 실제 UGUI 렌더링으로 픽셀 두께를 검증한다.</summary>
    public static class InventorySlotFrameSetup
    {
        private const string PrefabPath = "Assets/Prefabs/UI/Inventory/InventorySlot.prefab";
        private const string ArtPath = "Assets/Nytherion/Art/UI/Inventory/";
        private static readonly string[] SpriteNames =
            { "Slot", "CommonSlot", "UncommonSlot", "RareSlot", "EpicSlot", "LegendarySlot" };

        [MenuItem("Tools/Nytherion/Inventory/Apply Pixel Perfect Slot Frames")]
        public static void Apply()
        {
            if (File.Exists("Assets/Prefabs/UI/Inventory/Window/InventorySlot_Window.prefab"))
            {
                Debug.LogWarning("[InventorySlotFrameSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 옛 슬롯 테두리 설정을 건너뜁니다.");
                return;
            }
            foreach (string name in SpriteNames)
            {
                string path = ArtPath + name + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("슬롯 이미지 누락: " + path);
                // 모서리와 외곽선을 보존하고 단색 중앙 영역만 늘린다.
                importer.spriteBorder = Vector4.one * 4f;
                importer.SaveAndReimport();
            }
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                PixelPerfectSlotFrame.Apply(root.GetComponent<Image>());
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

    }
}

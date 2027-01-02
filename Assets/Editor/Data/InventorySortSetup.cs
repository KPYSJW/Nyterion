using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Controllers;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>정렬 버튼의 씬 참조를 Unity 에디터에서 설정하고 인스턴스·저장·UI 갱신을 검증한다.</summary>
    public static class InventorySortSetup
    {
        private const string SpritePath = "Assets/Nytherion/Art/UI/Inventory/InventorySortButton.png";
        private static readonly string[] ScenePaths = { "Assets/Scenes/GameScene.unity" };

        [MenuItem("Tools/Nytherion/Inventory/Apply Sort Button")]
        public static void Apply()
        {
            AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
            Require(importer != null, "정렬 이미지 임포터");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            Require(sprite != null, "정렬 버튼 스프라이트");

            var pendingSaves = new List<string>();
            foreach (string path in ScenePaths)
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                bool alreadyOpen = scene.IsValid() && scene.isLoaded;
                bool wasDirty = alreadyOpen && scene.isDirty;
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    GameSceneUIRefs windowCheck = scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true))
                        .FirstOrDefault();
                    if (windowCheck != null && windowCheck.InventoryWindowController != null)
                    {
                        Debug.LogWarning("[InventorySortSetup] 확정 인벤토리 본 화면 디자인이 적용되어 있어 옛 정렬 버튼 덮어쓰기를 건너뜁니다: " + path);
                        continue;
                    }
                }
                finally
                {
                    if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true);
                }
                if (!alreadyOpen) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    GameSceneUIRefs refs = FindRefs(scene);
                    Require(refs != null && refs.InventoryCloseButton != null, path + " 인벤토리 UI 참조");
                    Transform panel = refs.InventoryCloseButton.transform.parent;
                    Transform existing = panel.Find("InventorySortButton");
                    var buttonObject = existing != null ? existing.gameObject :
                        new GameObject("InventorySortButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                    buttonObject.layer = panel.gameObject.layer;
                    buttonObject.transform.SetParent(panel, false);
                    var rect = buttonObject.GetComponent<RectTransform>();
                    // 보관함 헤더 오른쪽에 두고 스크롤 영역 밖에서 항상 표시한다.
                    rect.anchorMin = rect.anchorMax = Vector2.one;
                    rect.pivot = Vector2.one * 0.5f;
                    rect.anchoredPosition = new Vector2(-32f, -28f);
                    rect.sizeDelta = new Vector2(32f, 32f);
                    Image image = buttonObject.GetComponent<Image>();
                    image.sprite = sprite;
                    image.type = Image.Type.Simple;
                    image.preserveAspect = true;
                    image.raycastTarget = true;
                    Button button = buttonObject.GetComponent<Button>();
                    PixelPerfectButtonImage.Apply(image, DetectPixelBlockSize());
                    button.targetGraphic = image;
                    button.interactable = true;
                    var serialized = new SerializedObject(refs);
                    serialized.FindProperty("inventorySortButton").objectReferenceValue = button;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (wasDirty) pendingSaves.Add(path);
                    else Require(EditorSceneManager.SaveScene(scene), path + " 저장");
                }
                finally { if (!alreadyOpen) EditorSceneManager.CloseScene(scene, true); }
            }
            Debug.Log(pendingSaves.Count == 0 ? "[InventorySortSetup] GameScene 정렬 버튼 및 Inspector 참조 저장 완료" : "[InventorySortSetup] 기존 미저장 수정 보존: " + string.Join(", ", pendingSaves));
        }

        private static int DetectPixelBlockSize()
        {
            var texture = new Texture2D(2, 2);
            try
            {
                Require(texture.LoadImage(File.ReadAllBytes(SpritePath)), "정렬 원본 이미지 읽기");
                Color32[] pixels = texture.GetPixels32();
                for (int block = Mathf.Min(texture.width, texture.height); block > 1; block--)
                {
                    if (texture.width % block != 0 || texture.height % block != 0) continue;
                    bool uniform = true;
                    for (int y = 0; y < texture.height && uniform; y++)
                        for (int x = 0; x < texture.width; x++)
                            if (!pixels[y * texture.width + x].Equals(pixels[(y / block * block) * texture.width + x / block * block]))
                            { uniform = false; break; }
                    if (uniform) return block;
                }
                return 1;
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static GameSceneUIRefs FindRefs(Scene scene) => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<GameSceneUIRefs>(true)).FirstOrDefault();

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

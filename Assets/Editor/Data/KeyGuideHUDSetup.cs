using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nytherion.Editor
{
    /// <summary>화면 하단 중앙 키 안내 HUD(I/U/K) 임포트, 프리팹 생성, GameScene 배치를 수행한다.</summary>
    [InitializeOnLoad]
    public static class KeyGuideHUDSetup
    {
        public const string Output = "output/key-guide-hud";
        public const string PrefabPath = "Assets/Prefabs/UI/HUD/KeyGuideHUD.prefab";
        public const string MenuPath = "Tools/Nytherion/HUD/키 안내 HUD 생성 및 배치";
        private const string ScenePath = "Assets/Scenes/GameScene.unity";
        private const string RootObjectName = "KeyGuideHUD";
        private const string TargetCanvasName = "QuickSlotCanvas";

        public static readonly float[] EntryPositionsX = { -135f, -45f, 45f, 135f };

        private static readonly (string childName, string assetPath, float posX)[] Entries =
        {
            ("Inventory", "Assets/Nytherion/Art/UI/HUD/KeyGuide/KeyGuide_Inventory.png", EntryPositionsX[0]),
            ("Relic", "Assets/Nytherion/Art/UI/HUD/KeyGuide/KeyGuide_Relic.png", EntryPositionsX[1]),
            ("Skill", "Assets/Nytherion/Art/UI/HUD/KeyGuide/KeyGuide_Skill.png", EntryPositionsX[2]),
            ("Progression", "Assets/Nytherion/Art/UI/HUD/KeyGuide/KeyGuide_Progression.png", EntryPositionsX[3]),
        };

        public static readonly Vector2 IconSize = new Vector2(72f, 81f);
        public static readonly Vector2 RootSize = new Vector2(342f, 81f);
        public static readonly Vector2 RootAnchor = new Vector2(0.5f, 0f);
        public static readonly Vector2 RootPosition = new Vector2(0f, 16f);

        static KeyGuideHUDSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (!EditorApplication.isCompiling && !EditorApplication.isUpdating && File.Exists(Output + "/refresh.request"))
            {
                File.Delete(Output + "/refresh.request");
                AssetDatabase.Refresh();
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(Output + "/setup.request"))
                return;

            File.Delete(Output + "/setup.request");
            try
            {
                Apply();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/setup.txt", "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem(MenuPath)]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            var report = new StringBuilder();
            bool passed = true;

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report.AppendLine("FAIL 플레이 모드 중이어서 씬과 에셋을 건드리지 않음");
                File.WriteAllText(Output + "/setup.txt", report.ToString(), Encoding.UTF8);
                return;
            }

            // 1. PNG 3개 임포트 설정 (기존 QuickSlotE.png와 동일)
            var sprites = new Sprite[Entries.Length];
            var importLines = new StringBuilder();
            for (int i = 0; i < Entries.Length; i++)
            {
                string path = Entries[i].assetPath;
                if (!File.Exists(path))
                    throw new FileNotFoundException("키 안내 PNG가 없습니다.", path);

                Sprite sprite = ConfigureAndLoadSprite(path, out string importSummary, out bool importOk);
                sprites[i] = sprite;
                if (!importOk || sprite == null) passed = false;
                importLines.AppendLine($"  - {Entries[i].childName}: {importSummary}");
            }

            // 2. 프리팹 생성/갱신
            string prefabDir = Path.GetDirectoryName(PrefabPath);
            if (!string.IsNullOrEmpty(prefabDir))
                Directory.CreateDirectory(prefabDir);

            GameObject prefab = BuildAndSavePrefab(sprites);
            if (prefab == null)
                throw new InvalidOperationException("KeyGuideHUD 프리팹 저장에 실패했습니다.");

            // 프리팹 검증
            RectTransform prefabRootRect = prefab.GetComponent<RectTransform>();
            bool rootAnchorOk = prefabRootRect != null
                && prefabRootRect.anchorMin == RootAnchor
                && prefabRootRect.anchorMax == RootAnchor
                && prefabRootRect.pivot == RootAnchor
                && prefabRootRect.anchoredPosition == RootPosition;
            if (!rootAnchorOk) passed = false;

            int buttonCount = prefab.GetComponentsInChildren<Button>(true).Length;
            int layoutGroupCount = prefab.GetComponentsInChildren<LayoutGroup>(true).Length;
            if (buttonCount != 0 || layoutGroupCount != 0) passed = false;

            var spriteLines = new StringBuilder();
            var raycastLines = new StringBuilder();
            for (int i = 0; i < Entries.Length; i++)
            {
                Transform child = prefab.transform.Find(Entries[i].childName);
                Image image = child != null ? child.GetComponent<Image>() : null;
                RectTransform childRect = child as RectTransform;

                bool spriteOk = image != null && image.sprite != null && image.sprite == sprites[i];
                bool raycastOk = image != null && !image.raycastTarget && image.color == Color.white;
                bool rectOk = childRect != null
                    && childRect.sizeDelta == IconSize
                    && childRect.anchoredPosition == new Vector2(Entries[i].posX, 0f);

                if (!spriteOk || !raycastOk || !rectOk) passed = false;

                spriteLines.AppendLine($"  - {Entries[i].childName}: {(image != null && image.sprite != null ? image.sprite.name : "NULL")} (ok={spriteOk})");
                raycastLines.AppendLine($"  - {Entries[i].childName}: raycastTarget={(image != null ? image.raycastTarget.ToString() : "N/A")}, color={(image != null ? image.color.ToString() : "N/A")}, pos={(childRect != null ? childRect.anchoredPosition.ToString() : "N/A")}, size={(childRect != null ? childRect.sizeDelta.ToString() : "N/A")}");
            }

            // 3. 열려 있는 GameScene의 QuickSlotCanvas 아래에 프리팹 인스턴스 배치
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            int sceneInstanceCount = 0;
            string sceneStatus;
            string scalerSummary = "N/A";

            if (!scene.IsValid() || !scene.isLoaded)
            {
                passed = false;
                sceneStatus = "GameScene이 열려 있지 않아 씬은 건드리지 않음";
            }
            else
            {
                Canvas quickSlotCanvas = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                    .FirstOrDefault(c => c.name == TargetCanvasName);

                if (quickSlotCanvas == null)
                {
                    passed = false;
                    sceneStatus = "QuickSlotCanvas를 찾을 수 없어 씬은 건드리지 않음";
                }
                else
                {
                    CanvasScaler scaler = quickSlotCanvas.GetComponent<CanvasScaler>()
                        ?? quickSlotCanvas.GetComponentInParent<CanvasScaler>();
                    if (scaler != null)
                    {
                        scalerSummary = $"owner={scaler.gameObject.name}, uiScaleMode={scaler.uiScaleMode}, referenceResolution={scaler.referenceResolution}, screenMatchMode={scaler.screenMatchMode}, matchWidthOrHeight={scaler.matchWidthOrHeight}, referencePixelsPerUnit={scaler.referencePixelsPerUnit}";
                    }

                    bool wasDirty = scene.isDirty;

                    // 중복 방지: QuickSlotCanvas 아래 기존 KeyGuideHUD 인스턴스 탐색
                    GameObject[] existing = Enumerable.Range(0, quickSlotCanvas.transform.childCount)
                        .Select(index => quickSlotCanvas.transform.GetChild(index).gameObject)
                        .Where(go => go.name == RootObjectName
                            || PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab)
                        .ToArray();

                    GameObject instance = null;
                    foreach (GameObject candidate in existing)
                    {
                        bool isMatchingPrefabInstance = PrefabUtility.GetCorrespondingObjectFromSource(candidate) == prefab;
                        if (instance == null && isMatchingPrefabInstance)
                        {
                            instance = candidate;
                        }
                        else
                        {
                            Undo.DestroyObjectImmediate(candidate);
                        }
                    }

                    if (instance == null)
                    {
                        instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, quickSlotCanvas.transform);
                        instance.name = RootObjectName;
                        Undo.RegisterCreatedObjectUndo(instance, "키 안내 HUD 배치");
                    }

                    RectTransform instanceRect = instance.GetComponent<RectTransform>();
                    if (instanceRect != null)
                    {
                        Undo.RecordObject(instanceRect, "키 안내 HUD 위치 동기화");
                        instanceRect.anchorMin = RootAnchor;
                        instanceRect.anchorMax = RootAnchor;
                        instanceRect.pivot = RootAnchor;
                        instanceRect.anchoredPosition = RootPosition;
                        instanceRect.sizeDelta = RootSize;
                        instanceRect.localScale = Vector3.one;
                        instanceRect.localRotation = Quaternion.identity;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(instanceRect);
                    }

                    sceneInstanceCount = Enumerable.Range(0, quickSlotCanvas.transform.childCount)
                        .Select(index => quickSlotCanvas.transform.GetChild(index).gameObject)
                        .Count(go => go.name == RootObjectName
                            || PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab);

                    if (sceneInstanceCount != 1) passed = false;

                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!wasDirty)
                    {
                        bool saved = EditorSceneManager.SaveScene(scene);
                        sceneStatus = saved
                            ? "추가 직전 isDirty=false -> GameScene 저장 완료"
                            : "추가 직전 isDirty=false였으나 GameScene 저장 실패";
                        if (!saved) passed = false;
                    }
                    else
                    {
                        sceneStatus = "사용자 저장 필요 (추가 직전 isDirty=true이므로 저장하지 않음)";
                    }
                }
            }

            report.AppendLine(passed ? "PASS" : "FAIL");
            report.AppendLine("[임포트 설정]");
            report.Append(importLines);
            report.AppendLine("[스프라이트 참조 3개]");
            report.Append(spriteLines);
            report.AppendLine("[raycastTarget 및 배치 3개]");
            report.Append(raycastLines);
            report.AppendLine($"[루트 앵커/위치] anchorMin={prefabRootRect.anchorMin}, anchorMax={prefabRootRect.anchorMax}, pivot={prefabRootRect.pivot}, anchoredPosition={prefabRootRect.anchoredPosition}, sizeDelta={prefabRootRect.sizeDelta}, buttons={buttonCount}, layoutGroups={layoutGroupCount}");
            report.AppendLine($"[씬 인스턴스 수] {sceneInstanceCount}");
            report.AppendLine($"[QuickSlotCanvas CanvasScaler] {scalerSummary}");
            report.AppendLine($"[씬 저장 상태] {sceneStatus}");

            File.WriteAllText(Output + "/setup.txt", report.ToString(), Encoding.UTF8);
        }

        private static Sprite ConfigureAndLoadSprite(string path, out string summary, out bool ok)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                summary = "TextureImporter를 찾지 못함";
                ok = false;
                return null;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            // 재임포트 후 설정 재확인
            var verified = AssetImporter.GetAtPath(path) as TextureImporter;
            var verifiedSettings = new TextureImporterSettings();
            verified.ReadTextureSettings(verifiedSettings);

            ok = verified.textureType == TextureImporterType.Sprite
                && verified.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(verified.spritePixelsPerUnit, 100f)
                && verified.filterMode == FilterMode.Point
                && verified.textureCompression == TextureImporterCompression.Uncompressed
                && !verified.mipmapEnabled
                && verifiedSettings.spriteMeshType == SpriteMeshType.FullRect;

            summary = $"type={verified.textureType}, mode={verified.spriteImportMode}, ppu={verified.spritePixelsPerUnit}, filter={verified.filterMode}, compression={verified.textureCompression}, mipmap={verified.mipmapEnabled}, mesh={verifiedSettings.spriteMeshType}";
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static GameObject BuildAndSavePrefab(Sprite[] sprites)
        {
            var root = new GameObject(RootObjectName, typeof(RectTransform));
            root.layer = 5;
            try
            {
                var rootRect = root.GetComponent<RectTransform>();
                rootRect.anchorMin = RootAnchor;
                rootRect.anchorMax = RootAnchor;
                rootRect.pivot = RootAnchor;
                rootRect.anchoredPosition = RootPosition;
                rootRect.sizeDelta = RootSize;
                rootRect.localScale = Vector3.one;
                rootRect.localRotation = Quaternion.identity;

                for (int i = 0; i < Entries.Length; i++)
                {
                    var child = new GameObject(Entries[i].childName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    child.layer = 5;
                    var childRect = child.GetComponent<RectTransform>();
                    childRect.SetParent(root.transform, false);
                    childRect.anchorMin = new Vector2(0.5f, 0.5f);
                    childRect.anchorMax = new Vector2(0.5f, 0.5f);
                    childRect.pivot = new Vector2(0.5f, 0.5f);
                    childRect.sizeDelta = IconSize;
                    childRect.anchoredPosition = new Vector2(Entries[i].posX, 0f);
                    childRect.localScale = Vector3.one;
                    childRect.localRotation = Quaternion.identity;

                    var image = child.GetComponent<Image>();
                    image.sprite = sprites[i];
                    image.color = Color.white;
                    image.type = Image.Type.Simple;
                    image.preserveAspect = false;
                    image.raycastTarget = false;
                }

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}

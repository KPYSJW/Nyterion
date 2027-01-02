using System;
using System.IO;
using System.Linq;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Skills;
using Nytherion.UI.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nytherion.Editor
{
    public static class PlayerManaSetup
    {
        private const string Output = "output/player-mana";

        [MenuItem("Tools/Nytherion/Player/마나 및 마나바 설정")]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            Sprite frameSprite = ImportSprite("MPBar");
            Sprite fillSprite = ImportSprite("MPBarFill");
            PlayerData player = AssetDatabase.LoadAssetAtPath<PlayerData>(
                "Assets/Nytherion/Data/ScriptableObjects/Player/Palyer.asset");
            player.maxMana = 100f;
            player.manaRegenPerSecond = 1f;
            EditorUtility.SetDirty(player);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillData", new[] { "Assets/Nytherion/Data/ScriptableObjects/Skill" }))
            {
                SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!skill.IsRuntimeAvailable || skill.skillPrefab == null || skill.manaCost != 0) continue;
                skill.manaCost = 20;
                EditorUtility.SetDirty(skill);
            }
            AssetDatabase.SaveAssets();

            const string path = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (loaded && scene.isDirty && !EditorSceneManager.SaveScene(scene,
                Output + "/GameScene-before-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true))
                throw new InvalidOperationException("변경 전 씬 사본 저장 실패");
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                HPBarUI hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HPBarUI>(true)).Single();
                AlignBarCanvas(hud);
                SerializedObject data = new SerializedObject(hud);
                Image hpFill = (Image)data.FindProperty("hpFillImage").objectReferenceValue;
                RectTransform hpRect = (RectTransform)hpFill.transform.parent;
                Transform existing = hpRect.parent.Find("MPBar");
                Image frame = existing != null ? existing.GetComponent<Image>() : CreateImage("MPBar", hpRect.parent);
                RectTransform rect = frame.rectTransform;
                rect.anchorMin = hpRect.anchorMin;
                rect.anchorMax = hpRect.anchorMax;
                rect.pivot = hpRect.pivot;
                // 체력바와 같은 폭으로, 바로 아래에 원본 이미지 비율을 유지합니다.
                float height = hpRect.rect.width * frameSprite.rect.height / frameSprite.rect.width;
                rect.sizeDelta = new Vector2(hpRect.rect.width, height);
                rect.anchoredPosition = hpRect.anchoredPosition + Vector2.down * (hpRect.rect.height + 2f);
                rect.localScale = hpRect.localScale;
                frame.sprite = frameSprite;
                frame.color = Color.white;
                frame.raycastTarget = false;
                Transform oldFill = rect.Find("MPBarFill");
                Image fill = oldFill != null ? oldFill.GetComponent<Image>() : CreateImage("MPBarFill", rect);
                fill.rectTransform.anchorMin = Vector2.zero;
                fill.rectTransform.anchorMax = Vector2.one;
                fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
                fill.sprite = fillSprite;
                fill.color = Color.white;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = 0;
                fill.fillAmount = 1f;
                fill.raycastTarget = false;
                data.FindProperty("mpFillImage").objectReferenceValue = fill;
                data.ApplyModifiedPropertiesWithoutUndo();
                Require(fill.sprite != null && frame.sprite != null, "마나 이미지 참조");
                Require(rect.anchoredPosition.y < hpRect.anchoredPosition.y, "체력바 아래 배치");
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "씬 저장");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Image CreateImage(string name, Transform parent)
        {
            GameObject child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            return child.GetComponent<Image>();
        }

        [MenuItem("Tools/Nytherion/Player/마나바 캔버스 픽셀 정렬")]
        public static void AlignManaBarCanvas()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            const string path = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (!loaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (scene.isDirty && !EditorSceneManager.SaveScene(scene,
                    Output + "/GameScene-before-align-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unity", true))
                    throw new InvalidOperationException("정렬 전 씬 사본 저장 실패");
                HPBarUI hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HPBarUI>(true)).Single();
                AlignBarCanvas(hud);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("정렬 씬 저장 실패");
            }
            finally { if (!loaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void AlignBarCanvas(HPBarUI hud)
        {
            Canvas canvas = hud.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.name != "HPCanvas")
                throw new InvalidOperationException("체력·마나바 전용 Canvas를 찾을 수 없습니다.");
            Undo.RecordObject(canvas, "체력·마나바 너비 정렬");
            // 픽셀 반올림 뒤 HP의 비율 유지가 폭을 재계산하면 MP보다 좁아집니다.
            canvas.overridePixelPerfect = true;
            canvas.pixelPerfect = false;
        }

        private static Sprite ImportSprite(string name)
        {
            string path = "Assets/Nytherion/Art/Characters/Player/Sprites/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void Require(bool result, string message)
        {
            if (!result) throw new InvalidOperationException(message);
        }
    }
}

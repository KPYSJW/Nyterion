using System;
using System.Linq;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class ProjectileGateEntryEffectSetup
    {
        private const string ArtRoot = ProjectileGateSkillSetup.ArtRoot;
        private const string PrefabRoot = "Assets/Prefabs/Gameplay/Skills/";
        public const string EntryEffectName = "ProjectileGate_Entry";
        public const string ExitEffectName = "ProjectileGate_Exit";
        private const int FrameWidth = 32;
        private const int FrameHeight = 33;
        private const int FrameCount = 6;
        private const float FrameRate = 20f;
        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 EffectPivot = new Vector2(8.5f / 32f, 0.5f);

        static ProjectileGateEntryEffectSetup() => EditorApplication.delayCall += SetupIfMissing;

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += SetupIfMissing;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(ProjectileGateSkillSetup.DataPath);
            if (data == null) return;
            if (data.outputProjectileMaterial == null) CreateOutputMaterial();
            if (data.outputEffectPrefab == null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRoot + "/" + ExitEffectName + ".png") != null)
                CreateOutputEffect();
            if ((data.entryEffectPrefabs == null || data.entryEffectPrefabs.Length == 0 || data.entryEffectPrefabs.All(p => p == null)) &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRoot + "/" + EntryEffectName + ".png") != null)
                CreateEntryEffectOnly();
        }

        [MenuItem("Tools/Nytherion/Projectile Gate/Create Entry Effects")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            CreateOutputMaterial();
            CreateOutputEffect();
            CreateEntryEffectOnly();
        }

        private static void CreateEntryEffectOnly()
        {
            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(ProjectileGateSkillSetup.DataPath);
            if (data == null) throw new MissingReferenceException("분광 게이트 스킬 데이터가 없습니다.");
            data.entryEffectPrefabs = new[] { CreateEffect(EntryEffectName) };
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log("[ProjectileGateEntryEffectSetup] 일반 투사체 진입 물결(ProjectileGate_Entry) 연결 완료.", data);
        }

        [MenuItem("Tools/Nytherion/Projectile Gate/Create Output Material")]
        public static void CreateOutputMaterial()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(ProjectileGateSkillSetup.DataPath);
            if (data == null || data.outputProjectileMaterial != null) return;
            const string path = ArtRoot + "/ProjectileGateOutput.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Nytherion/Art/Common/Materials/SpriteFlash.shader");
                if (shader == null) throw new MissingReferenceException("투사체 색상 혼합 셰이더가 없습니다.");
                material = new Material(shader) { name = "ProjectileGateOutput" };
                material.SetColor("_FlashColor", new Color(1f, 0.16f, 0.1f, 1f));
                material.SetFloat("_FlashAmount", 0.8f);
                ConfigureOutputVisibility(material);
                AssetDatabase.CreateAsset(material, path);
            }
            data.outputProjectileMaterial = material;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        [MenuItem("Tools/Nytherion/Projectile Gate/Improve Output Visibility")]
        public static void ImproveOutputVisibility()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            CreateOutputMaterial();
            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(ProjectileGateSkillSetup.DataPath);
            if (data == null || data.outputProjectileMaterial == null) return;
            ConfigureOutputVisibility(data.outputProjectileMaterial);
            EditorUtility.SetDirty(data.outputProjectileMaterial);
            AssetDatabase.SaveAssetIfDirty(data.outputProjectileMaterial);
        }

        private static void ConfigureOutputVisibility(Material material)
        {
            material.SetColor("_FlashColor", new Color(1f, 0.22f, 0.12f, 1f));
            material.SetFloat("_PreserveHighlights", 1f);
            material.SetColor("_HighlightColor", new Color(1f, 0.95f, 0.8f, 1f));
            material.SetFloat("_HighlightStrength", 0.8f);
            material.SetFloat("_OutlineEnabled", 1f);
            material.SetColor("_OutlineColor", new Color(1f, 0.72f, 0.35f, 1f));
            material.SetFloat("_OutlineWidth", 1f);
        }

        [MenuItem("Tools/Nytherion/Projectile Gate/Create Output Effect")]
        public static void CreateOutputEffect()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(ProjectileGateSkillSetup.DataPath);
            if (data == null) throw new MissingReferenceException("분광 게이트 스킬 데이터가 없습니다.");
            data.outputEffectPrefab = CreateEffect(ExitEffectName);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        public static ProjectileGateEntryEffect CreateEffect(string name)
        {
            string sheetPath = ArtRoot + "/" + name + ".png";
            AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetPath);
            if (sheet == null || sheet.width != FrameWidth * FrameCount || sheet.height != FrameHeight)
                throw new InvalidOperationException($"게이트 이펙트는 {FrameWidth}×{FrameHeight} 프레임 {FrameCount}장의 시트여야 합니다: {sheetPath}");

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(sheetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                string frameName = $"{name}_{i:D2}";
                SpriteRect prev = existing.FirstOrDefault(r => r.name == frameName);
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i * FrameWidth, 0, FrameWidth, FrameHeight),
                    alignment = SpriteAlignment.Custom,
                    pivot = EffectPivot,
                    spriteID = prev != null ? prev.spriteID : GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(sheetPath)
                .OfType<Sprite>()
                .OrderBy(sprite => sprite.rect.x)
                .ToArray();
            if (frames.Length != FrameCount)
                throw new InvalidOperationException($"스프라이트 분할 수 불일치({sheetPath}): {frames.Length}");

            string clipPath = ArtRoot + "/" + name + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.frameRate = FrameRate;
            clip.wrapMode = WrapMode.Once;
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / FrameRate, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding
            {
                path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite"
            }, keys);
            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = false;
            clipSettings.startTime = 0f;
            clipSettings.stopTime = frames.Length / FrameRate;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            string controllerPath = ArtRoot + "/" + name + ".controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.AddMotion(clip);
            }
            else
            {
                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                if (sm.states.Length == 0)
                    controller.AddMotion(clip);
                else
                    sm.states[0].state.motion = clip;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            string prefabPath = PrefabRoot + name + ".prefab";
            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existingPrefab != null)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    ConfigureEffectPrefabRoot(contents, frames[0], controller, clip);
                    PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<ProjectileGateEntryEffect>();
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            try
            {
                root = EditorUtility.CreateGameObjectWithHideFlags(name, HideFlags.DontSave);
                SceneManager.MoveGameObjectToScene(root, preview);
                root.hideFlags = HideFlags.None;
                ConfigureEffectPrefabRoot(root, frames[0], controller, clip);
                root.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath).GetComponent<ProjectileGateEntryEffect>();
            }
            finally
            {
                if (root != null) UnityEngine.Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void ConfigureEffectPrefabRoot(GameObject root, Sprite firstFrame,
            AnimatorController controller, AnimationClip clip)
        {
            SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
            renderer.sprite = firstFrame;
            renderer.sortingOrder = 21;
            Animator animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            ProjectileGateEntryEffect effect = root.GetComponent<ProjectileGateEntryEffect>();
            if (effect == null) effect = root.AddComponent<ProjectileGateEntryEffect>();
            SerializedObject serialized = new SerializedObject(effect);
            serialized.FindProperty("animationClip").objectReferenceValue = clip;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

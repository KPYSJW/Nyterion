using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ProjectileGateSkillSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Skill/ProjectileGate_Skill.asset";
        public const string GatePath = "Assets/Prefabs/Gameplay/Skills/ProjectileGate.prefab";
        public const string SkillPath = "Assets/Prefabs/Gameplay/Skills/ProjectileGateSkill.prefab";
        public const string ArtRoot = "Assets/Nytherion/Art/Skills/Sprites/ProjectileGate";
        public const string AppearSheetPath = ArtRoot + "/ProjectileGate_Appear.png";
        public const string LoopSheetPath = ArtRoot + "/ProjectileGate_Loop.png";
        public const string EndSheetPath = ArtRoot + "/ProjectileGate_End.png";
        public const string AppearClipPath = ArtRoot + "/ProjectileGate_Appear.anim";
        public const string LoopClipPath = ArtRoot + "/ProjectileGate_Loop.anim";
        public const string EndClipPath = ArtRoot + "/ProjectileGate_End.anim";
        public const string ControllerPath = ArtRoot + "/ProjectileGate_MagicCircle.controller";
        public const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics/Relic_ProjectileGate.asset";
        private const string DataRoot = "Assets/Nytherion/Data/ScriptableObjects/";
        private const int GateFrameWidth = 80;
        private const int GateFrameHeight = 48;
        private const float PixelsPerUnit = 32f;

        [MenuItem("Tools/Nytherion/Projectile Gate/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Sprite[] appearFrames = ConfigureGateSheet(AppearSheetPath, "ProjectileGate_Appear", 6);
            Sprite[] loopFrames = ConfigureGateSheet(LoopSheetPath, "ProjectileGate_Loop", 8);
            Sprite[] endFrames = ConfigureGateSheet(EndSheetPath, "ProjectileGate_End", 5);

            AnimationClip appearClip = CreateOrUpdateClip(AppearClipPath, "ProjectileGate_Appear", appearFrames, 20f, loop: false);
            AnimationClip loopClip = CreateOrUpdateClip(LoopClipPath, "ProjectileGate_Loop", loopFrames, 12f, loop: true);
            AnimationClip endClip = CreateOrUpdateClip(EndClipPath, "ProjectileGate_End", endFrames, 20f, loop: false);
            AnimatorController controller = CreateOrUpdateController(appearClip, loopClip, endClip);

            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ProjectileGateSkillData>();
                data.ApplyCreationDefaults();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.beamAppearAnimation = appearClip;
            data.beamAnimation = loopClip;
            data.beamEndAnimation = endClip;

            GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
            if (gatePrefab == null)
            {
                Sprite fallbackEndpoint = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + "/ProjectileGateStart.png");
                gatePrefab = CreateGatePrefab(fallbackEndpoint, appearFrames[0], controller);
            }
            else
            {
                UpdateGatePrefabVisuals(appearFrames[0], controller);
                gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePath);
            }
            if (data.gatePrefab == null) data.gatePrefab = gatePrefab.GetComponent<ProjectileGateController>();

            GameObject skillPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkillPath);
            if (skillPrefab == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject("ProjectileGateSkill");
                    SceneManager.MoveGameObjectToScene(root, preview);
                    root.AddComponent<ProjectileGateSkill>().skillData = data;
                    skillPrefab = PrefabUtility.SaveAsPrefabAsset(root, SkillPath);
                }
                finally { EditorSceneManager.ClosePreviewScene(preview); }
            }
            if (data.skillPrefab == null) data.skillPrefab = skillPrefab;
            Save(data);

            SkillDatabaseSO database = Require<SkillDatabaseSO>(DataRoot + "Skill/SkillDatabaseSO.asset");
            if (database.allSkills == null) database.allSkills = new List<SkillData>();
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
            AddToPool(Require<GachaPoolSO>(DataRoot + "Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);
            RegisterRelic(data);
            Debug.Log("[ProjectileGateSkillSetup] 분광 게이트 주황 마법진(Appear 6f/Loop 8f/End 5f) 연결 완료.", data);
        }

        private static Sprite[] ConfigureGateSheet(string sheetPath, string baseName, int expectedCount)
        {
            AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Texture2D texture = Require<Texture2D>(sheetPath);
            if (texture.width != GateFrameWidth * expectedCount || texture.height != GateFrameHeight)
                throw new InvalidOperationException($"마법진 시트 크기 불일치({sheetPath}): {texture.width}x{texture.height} != {GateFrameWidth * expectedCount}x{GateFrameHeight}");

            TextureImporter importer = RequireImporter(sheetPath);
            ConfigureImporter(importer, SpriteImportMode.Multiple, PixelsPerUnit);
            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[expectedCount];
            for (int i = 0; i < expectedCount; i++)
            {
                string frameName = $"{baseName}_{i:D2}";
                SpriteRect existing = previous.FirstOrDefault(r => r.name == frameName);
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i * GateFrameWidth, 0, GateFrameWidth, GateFrameHeight),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    spriteID = existing != null ? existing.spriteID : GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
            if (sprites.Length != expectedCount)
                throw new InvalidOperationException($"마법진 시트 분할 수 불일치({sheetPath}): {sprites.Length} != {expectedCount}");
            return sprites;
        }

        private static AnimationClip CreateOrUpdateClip(string clipPath, string clipName, Sprite[] frames, float fps, bool loop)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.frameRate = fps;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding
            {
                path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite"
            }, keys);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = frames.Length / fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            Save(clip);
            return clip;
        }

        private static AnimatorController CreateOrUpdateController(
            AnimationClip appearClip, AnimationClip loopClip, AnimationClip endClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in sm.states.ToArray())
                sm.RemoveState(child.state);

            AnimatorState appearState = sm.AddState("Appear", new Vector3(240f, 0f, 0f));
            appearState.motion = appearClip;
            AnimatorState loopState = sm.AddState("Loop", new Vector3(500f, 0f, 0f));
            loopState.motion = loopClip;
            AnimatorState endState = sm.AddState("End", new Vector3(500f, 120f, 0f));
            endState.motion = endClip;

            sm.defaultState = appearState;
            AnimatorStateTransition toLoop = appearState.AddTransition(loopState);
            toLoop.hasExitTime = true;
            toLoop.exitTime = 1f;
            toLoop.hasFixedDuration = true;
            toLoop.duration = 0f;
            toLoop.offset = 0f;

            Save(controller);
            return controller;
        }

        private static void UpdateGatePrefabVisuals(Sprite firstAppearFrame, AnimatorController controller)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(GatePath);
            try
            {
                Transform leftTr = root.transform.Find("LeftEndpoint");
                Transform rightTr = root.transform.Find("RightEndpoint");
                if (leftTr != null && leftTr.TryGetComponent(out SpriteRenderer leftSr))
                    leftSr.enabled = false;
                if (rightTr != null && rightTr.TryGetComponent(out SpriteRenderer rightSr))
                    rightSr.enabled = false;

                Transform beamTr = root.transform.Find("Beam");
                if (beamTr != null)
                {
                    if (beamTr.TryGetComponent(out SpriteRenderer beamSr))
                        beamSr.sprite = firstAppearFrame;
                    Animator anim = beamTr.GetComponent<Animator>();
                    if (anim == null) anim = beamTr.gameObject.AddComponent<Animator>();
                    anim.runtimeAnimatorController = controller;
                    anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                PrefabUtility.SaveAsPrefabAsset(root, GatePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static GameObject CreateGatePrefab(Sprite endpoint, Sprite beam, AnimatorController controller)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("ProjectileGate");
                SceneManager.MoveGameObjectToScene(root, preview);
                ProjectileGateController gate = root.AddComponent<ProjectileGateController>();
                root.GetComponent<BoxCollider2D>().isTrigger = true;
                SpriteRenderer left = CreateRenderer(root, "LeftEndpoint", endpoint, 21);
                left.flipX = true;
                left.enabled = false;
                SpriteRenderer right = CreateRenderer(root, "RightEndpoint", endpoint, 21);
                right.enabled = false;
                SpriteRenderer laser = CreateRenderer(root, "Beam", beam, 20);
                Animator animator = laser.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                SerializedObject serialized = new SerializedObject(gate);
                serialized.FindProperty("leftEndpoint").objectReferenceValue = left;
                serialized.FindProperty("rightEndpoint").objectReferenceValue = right;
                serialized.FindProperty("beamVisual").objectReferenceValue = laser.transform;
                serialized.FindProperty("beamAnimator").objectReferenceValue = animator;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                root.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, GatePath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static SpriteRenderer CreateRenderer(GameObject root, string name, Sprite sprite, int order)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void RegisterRelic(ProjectileGateSkillData data)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Projectile Gate";
                relic.koreanName = "분열 마법 책";
                RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
                relic.Image = data.icon;
                relic.rarity = Rarity.Rare;
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } }
                };
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            RelicDatabaseSO database = Require<RelicDatabaseSO>(DataRoot + "Relics/RelicDatabase.asset");
            if (database.allRelics == null) database.allRelics = new List<RelicData>();
            if (!database.allRelics.Contains(relic)) { database.allRelics.Add(relic); Save(database); }
            AddToPool(Require<GachaPoolSO>(DataRoot + "Gacha/GachaPool/Relic/Rare_Relic.asset"), relic, 100);
        }

        private static void AddToPool(GachaPoolSO pool, ScriptableObject item, int weight)
        {
            if (pool.items == null) pool.items = new List<GachaItemRate>();
            if (pool.items.Any(entry => entry.item == item)) return;
            pool.items.Add(new GachaItemRate { item = item, weight = weight });
            Save(pool);
        }

        private static TextureImporter RequireImporter(string path) => AssetImporter.GetAtPath(path) as TextureImporter ??
            throw new MissingReferenceException("스프라이트 원본이 없습니다: " + path);

        private static void ConfigureImporter(TextureImporter importer, SpriteImportMode mode, float ppu)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        private static T Require<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ??
            throw new MissingReferenceException("필수 에셋이 없습니다: " + path);

        private static void Save(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }

    }
}

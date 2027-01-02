using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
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
    /// <summary>원본 시트에서 애니메이션을 만들고 폭열 전차의 프리팹과 획득 경로를 연결합니다.</summary>
    [InitializeOnLoad]
    public static class PyroTankSkillSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Skill/PyroTank_Skill.asset";
        public const string TankPrefabPath = "Assets/Prefabs/Gameplay/Skills/PyroTank.prefab";
        public const string SkillPrefabPath = "Assets/Prefabs/Gameplay/Skills/PyroTankSkill.prefab";
        public const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics/Relic_PyroTank.asset";
        public const string ArtRoot = "Assets/Nytherion/Art/Skills/PyroTank";
        public const string AnimationRoot = ArtRoot + "/Animations";
        private const string ApplyRequestPath = "output/pyrotank-redraw/apply.request";

        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.21f);
        private static readonly Vector2 HatchPivot = new Vector2(0.5f, 12f / 28f);
        private static readonly Vector2 BurnoutPivot = new Vector2(36f / 48f, 2f / 28f);
        private static readonly Vector2 ExplosionPivot = new Vector2(0.5f, 29f / 112f);

        static PyroTankSkillSetup()
        {
            EditorApplication.delayCall += SetupIfMissing;
            EditorApplication.update += PollRequests;
        }

        private static void PollRequests()
        {
            if (Application.isBatchMode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    CreateAssets();
                    Directory.CreateDirectory("output/pyrotank-redraw");
                    File.WriteAllText("output/pyrotank-redraw/apply.txt", "PASS\n");
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory("output/pyrotank-redraw");
                    File.WriteAllText("output/pyrotank-redraw/apply.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += SetupIfMissing;
                return;
            }
            if (AssetDatabase.LoadAssetAtPath<PyroTankSkillData>(DataPath) == null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRoot + "/Sprites/PyroTank_Idle.png") != null)
                CreateAssets();
        }

        [MenuItem("Tools/Nytherion/Pyro Tank/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EnsureFolder(AnimationRoot);
            EnsureFolder("Assets/Prefabs/Gameplay/Skills");

            Sprite[] idle = ConfigureSheet("PyroTank_Idle", 32, 32, BodyPivot);
            Sprite[] walk = ConfigureSheet("PyroTank_Walk", 32, 32, BodyPivot);
            Sprite[] rise = ConfigureSheet("PyroTank_Rise", 32, 32, BodyPivot);
            Sprite[] hatch = ConfigureSheet("PyroTank_Hatch", 56, 28, HatchPivot);
            Sprite[] burnout = ConfigureSheet("PyroTank_Burnout", 48, 28, BurnoutPivot);
            Sprite[] explosion = ConfigureSheet("PyroTankExplosionEffect", 112, 112, ExplosionPivot);

            AnimationClip idleClip = CreateOrUpdateClip("PyroTank_Idle", idle, 16f, loop: true);
            AnimationClip walkClip = CreateOrUpdateClip("PyroTank_Walk", walk, 16f, loop: true);
            AnimationClip explosionClip = CreateOrUpdateClip("PyroTank_Explosion", explosion, 20f, loop: false, endEventFunction: "OnExplosionEnd");

            RuntimeAnimatorController tankController = CreateTankAnimator(idleClip, walkClip);
            RuntimeAnimatorController explosionController = CreateExplosionAnimator(explosionClip);

            PyroTankSkillData data = AssetDatabase.LoadAssetAtPath<PyroTankSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<PyroTankSkillData>();
                data.skillID = "skill_pyro_tank";
                data.skillType = SkillType.PyroTank;
                data.skillName = "폭열 전차";
                data.description = "적에게 돌진해 폭발하는 전차 소환";
                data.skillLevel = 1;
                data.coolDown = 14f;
                data.manaCost = 28;
                data.damage = 70f;
                data.range = 4f;
                data.explosionRadius = 1f;
                data.moveSpeed = 6f;
                data.lifetime = 10f;
                data.enemyLayers = LayerMask.GetMask("Enemy");
                data.obstacleLayers = LayerMask.GetMask("Wall", "Obstacle");
                AssetDatabase.CreateAsset(data, DataPath);
            }

            // 재실행 시 기존 스킬 아이콘·밸런스·GUID를 보존합니다.
            if (data.icon == null) data.icon = idle[0];
            data.spawnForwardOffset = 1.05f;
            data.collisionRadius = 0.33f;
            data.emergeDuration = 0.55f;
            data.riseStartTime = 0.15f;
            data.riseFramesPerSecond = 20f;
            data.hatchFramesPerSecond = 20f;
            data.burnoutFramesPerSecond = 20f;
            data.burnoutBackOffset = 0.3f;
            data.floorLineOffset = 0.21f;
            data.riseFrames = rise;
            data.hatchFrames = hatch;
            // 번아웃 시트는 3~8번 장(0-based 2..7)만 한 번 재생합니다.
            data.burnoutFrames = burnout.Length >= 8 ? burnout.Skip(2).Take(6).ToArray() : burnout;
            data.explosionAnimation = explosionClip;

            GameObject tankPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TankPrefabPath);
            if (tankPrefab == null)
            {
                tankPrefab = CreateTankPrefab(idle[0], explosion[0], tankController, explosionController);
            }
            else
            {
                UpdateTankPrefab(idle[0], explosion[0], tankController, explosionController);
            }

            data.tankPrefab = tankPrefab.GetComponent<PyroTankController>();
            GameObject skillPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SkillPrefabPath);
            if (skillPrefab == null) skillPrefab = CreateSkillPrefab(data);
            data.skillPrefab = skillPrefab;
            Save(data);

            SkillDatabaseSO database = Require<SkillDatabaseSO>("Assets/Nytherion/Data/ScriptableObjects/Skill/SkillDatabaseSO.asset");
            if (database.allSkills == null) database.allSkills = new List<SkillData>();
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
            AddToPool(Require<GachaPoolSO>("Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Pyro Tank";
                relic.koreanName = "폭열 전차 마법 책";
                RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
                relic.Image = idle[0];
                relic.rarity = Rarity.Common;
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } }
                };
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>("Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset");
            if (relicDatabase.allRelics == null) relicDatabase.allRelics = new List<RelicData>();
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            AddToPool(Require<GachaPoolSO>("Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Common_Relic.asset"), relic, 100);
            Debug.Log("[PyroTankSkillSetup] 폭열 전차 리드로우 에셋·애니메이션·프리팹 연결 완료.", data);
        }

        private static Sprite[] ConfigureSheet(string name, int frameWidth, int frameHeight, Vector2 pivot)
        {
            string path = ArtRoot + "/Sprites/" + name + ".png";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new MissingReferenceException("스프라이트 원본이 없습니다: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            Texture2D texture = Require<Texture2D>(path);
            if (texture.height != frameHeight || texture.width % frameWidth != 0)
                throw new InvalidOperationException($"스프라이트 크기가 명세({frameWidth}x{frameHeight})와 다릅니다: {path} ({texture.width}x{texture.height})");

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            ISpriteNameFileIdDataProvider names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            List<SpriteNameFileIdPair> previous = names.GetNameFileIdPairs().ToList();

            int count = texture.width / frameWidth;
            SpriteRect[] rects = Enumerable.Range(0, count).Select(index =>
            {
                string frameName = name + "_" + index.ToString("00");
                SpriteNameFileIdPair pair = previous.FirstOrDefault(item => item.name == frameName);
                return new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(index * frameWidth, 0, frameWidth, frameHeight),
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
                    spriteID = pair != null ? pair.GetFileGUID() : GUID.Generate()
                };
            }).ToArray();

            provider.SetSpriteRects(rects);
            names.SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.rect.x).ToArray();
        }

        private static AnimationClip CreateOrUpdateClip(string name, Sprite[] frames, float fps, bool loop, string endEventFunction = null)
        {
            string path = AnimationRoot + "/" + name + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = clip == null;
            if (isNew) clip = new AnimationClip { name = name };

            clip.frameRate = fps;
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = frames[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(clip,
                new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" }, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = frames.Length / fps;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (!string.IsNullOrEmpty(endEventFunction))
            {
                AnimationEvent endEvent = new AnimationEvent
                {
                    time = frames.Length / fps,
                    functionName = endEventFunction
                };
                AnimationUtility.SetAnimationEvents(clip, new[] { endEvent });
            }
            else
            {
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            }

            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else Save(clip);
            return clip;
        }

        private static RuntimeAnimatorController CreateTankAnimator(AnimationClip idle, AnimationClip walk)
        {
            string path = AnimationRoot + "/PyroTank.controller";
            RuntimeAnimatorController existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            if (existing != null) return existing;
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idleState = machine.AddState("Idle");
            idleState.motion = idle;
            AnimatorState walkState = machine.AddState("Walk");
            walkState.motion = walk;
            machine.defaultState = idleState;
            Transition(idleState, walkState, AnimatorConditionMode.If);
            Transition(walkState, idleState, AnimatorConditionMode.IfNot);
            Save(controller);
            return controller;
        }

        private static void Transition(AnimatorState from, AnimatorState to, AnimatorConditionMode condition)
        {
            AnimatorStateTransition transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0f;
            transition.AddCondition(condition, 0f, "IsMoving");
        }

        private static RuntimeAnimatorController CreateExplosionAnimator(AnimationClip clip)
        {
            string path = AnimationRoot + "/PyroTankExplosion.controller";
            RuntimeAnimatorController existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(path);
            if (existing != null) return existing;
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.AddState("Explosion");
            state.motion = clip;
            machine.defaultState = state;
            Save(controller);
            return controller;
        }

        private static GameObject CreateTankPrefab(Sprite idle, Sprite explosion,
            RuntimeAnimatorController tankController, RuntimeAnimatorController explosionController)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("PyroTank");
                SceneManager.MoveGameObjectToScene(root, preview);
                root.transform.localScale = Vector3.one;
                SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = idle;
                renderer.sortingOrder = 10;
                Animator animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = tankController;
                Rigidbody2D body = root.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.constraints = RigidbodyConstraints2D.FreezeRotation;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                CircleCollider2D collider = root.AddComponent<CircleCollider2D>();
                collider.isTrigger = true;
                collider.offset = Vector2.zero;
                collider.radius = 0.33f;
                GameObject visual = new GameObject("ExplosionVisual");
                visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = Vector3.one;
                SpriteRenderer explosionRenderer = visual.AddComponent<SpriteRenderer>();
                explosionRenderer.sprite = explosion;
                explosionRenderer.sortingOrder = 11;
                Animator explosionAnimator = visual.AddComponent<Animator>();
                explosionAnimator.runtimeAnimatorController = explosionController;
                visual.SetActive(false);
                PyroTankController tank = root.AddComponent<PyroTankController>();
                SerializedObject serialized = new SerializedObject(tank);
                serialized.FindProperty("tankRenderer").objectReferenceValue = renderer;
                serialized.FindProperty("tankAnimator").objectReferenceValue = animator;
                serialized.FindProperty("explosionVisual").objectReferenceValue = visual;
                serialized.FindProperty("explosionAnimator").objectReferenceValue = explosionAnimator;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                root.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, TankPrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void UpdateTankPrefab(Sprite idle, Sprite explosion,
            RuntimeAnimatorController tankController, RuntimeAnimatorController explosionController)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(TankPrefabPath);
            try
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                if (renderer != null) renderer.sprite = idle;
                Animator animator = root.GetComponent<Animator>();
                if (animator != null) animator.runtimeAnimatorController = tankController;
                CircleCollider2D collider = root.GetComponent<CircleCollider2D>();
                if (collider != null)
                {
                    collider.offset = Vector2.zero;
                    collider.radius = 0.33f;
                }

                Transform explosionTransform = root.transform.Find("ExplosionVisual");
                if (explosionTransform != null)
                {
                    explosionTransform.localPosition = Vector3.zero;
                    explosionTransform.localScale = Vector3.one;
                    SpriteRenderer expRenderer = explosionTransform.GetComponent<SpriteRenderer>();
                    if (expRenderer != null) expRenderer.sprite = explosion;
                    Animator expAnimator = explosionTransform.GetComponent<Animator>();
                    if (expAnimator != null) expAnimator.runtimeAnimatorController = explosionController;
                    explosionTransform.gameObject.SetActive(false);
                }

                Transform jumpTransform = root.transform.Find("JumpVisual");
                if (jumpTransform != null)
                {
                    jumpTransform.localPosition = Vector3.zero;
                    jumpTransform.gameObject.SetActive(false);
                }

                PrefabUtility.SaveAsPrefabAsset(root, TankPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static GameObject CreateSkillPrefab(PyroTankSkillData data)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("PyroTankSkill");
                SceneManager.MoveGameObjectToScene(root, preview);
                root.AddComponent<PyroTankSkill>().skillData = data;
                return PrefabUtility.SaveAsPrefabAsset(root, SkillPrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        [MenuItem("Tools/Nytherion/Pyro Tank/Align Tank Collider")]
        public static void UpdateTankCollider()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameObject root = PrefabUtility.LoadPrefabContents(TankPrefabPath);
            try
            {
                CircleCollider2D collider = root.GetComponent<CircleCollider2D>();
                if (collider != null)
                {
                    collider.offset = Vector2.zero;
                    collider.radius = 0.33f;
                }
                PrefabUtility.SaveAsPrefabAsset(root, TankPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static T Require<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new MissingReferenceException("필수 에셋이 없습니다: " + path);
            return asset;
        }

        private static void AddToPool(GachaPoolSO pool, ScriptableObject item, int weight)
        {
            if (pool.items == null) pool.items = new List<GachaItemRate>();
            if (pool.items.Any(entry => entry.item == item)) return;
            pool.items.Add(new GachaItemRate { item = item, weight = weight });
            Save(pool);
        }

        private static void Save(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}

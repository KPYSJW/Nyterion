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
    [InitializeOnLoad]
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
        private const string OutputDir = "output/projectile-gate";
        private const string ApplyAndVerifyRequestPath = OutputDir + "/apply-and-verify.request";
        private const string VerifyResultPath = OutputDir + "/verify.txt";
        private const int GateFrameWidth = 80;
        private const int GateFrameHeight = 48;
        private const float PixelsPerUnit = 32f;
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        static ProjectileGateSkillSetup()
        {
            EditorApplication.delayCall += SetupIfMissing;
            EditorApplication.update += PollRequest;
        }

        private static void PollRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (!File.Exists(ApplyAndVerifyRequestPath)) return;
            File.Delete(ApplyAndVerifyRequestPath);
            try
            {
                ApplyAndVerify();
            }
            catch (Exception ex)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(VerifyResultPath, "RESULT: FAIL\nEXCEPTION:\n" + ex, Utf8NoBom);
                Debug.LogException(ex);
            }
        }

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += SetupIfMissing;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(AppearSheetPath) == null ||
                AssetDatabase.LoadAssetAtPath<Texture2D>(LoopSheetPath) == null ||
                AssetDatabase.LoadAssetAtPath<Texture2D>(EndSheetPath) == null)
                return;

            ProjectileGateSkillData data = AssetDatabase.LoadAssetAtPath<ProjectileGateSkillData>(DataPath);
            if (data == null || data.gatePrefab == null || data.skillPrefab == null ||
                data.beamAppearAnimation == null || data.beamAnimation == null || data.beamEndAnimation == null)
            {
                CreateAssets();
            }
        }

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

        private static float MeasureOutputHalfWidth(ProjectileGateSkillData data, GameObject gatePrefab)
        {
            SpriteRenderer left = gatePrefab.transform.Find("LeftEndpoint")?.GetComponent<SpriteRenderer>();
            SpriteRenderer right = gatePrefab.transform.Find("RightEndpoint")?.GetComponent<SpriteRenderer>();
            float Inset(SpriteRenderer r)
            {
                if (r == null || r.sprite == null) return 0f;
                Bounds b = r.sprite.bounds;
                return Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)) * Mathf.Max(0.01f, data.endpointScale);
            }
            float inset = Mathf.Max(Inset(left), Inset(right));
            return Mathf.Max(0f, Mathf.Max(0.1f, data.halfWidth) - inset - Mathf.Max(0f, data.outputEndpointPadding));
        }

        private static void ApplyAndVerify()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            var failures = new List<string>();
            void Check(bool cond, string msg) { if (!cond) failures.Add(msg); }

            Scene activeBefore = SceneManager.GetActiveScene();
            int rootCountBefore = activeBefore.IsValid() ? activeBefore.rootCount : 0;
            bool dirtyBefore = activeBefore.IsValid() && activeBefore.isDirty;

            ProjectileGateSkillData dataBefore = Require<ProjectileGateSkillData>(DataPath);
            GameObject gateBefore = Require<GameObject>(GatePath);
            Sprite iconBefore = dataBefore.icon;
            float outputHalfWidthBefore = MeasureOutputHalfWidth(dataBefore, gateBefore);

            // 적용 실행
            CreateAssets();
            ProjectileGateEntryEffectSetup.CreateAssets();
            AssetDatabase.SaveAssets();

            ProjectileGateSkillData data = Require<ProjectileGateSkillData>(DataPath);
            GameObject gatePrefab = Require<GameObject>(GatePath);

            // 1. 시트 5장 칸·장수·PPU·피벗 검증
            void VerifySheet(string path, int w, int h, int count, Vector2 expectedPivotNorm)
            {
                TextureImporter imp = RequireImporter(path);
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
                Check(sprites.Length == count, $"{path} 장수={sprites.Length} != {count}");
                Check(Mathf.Approximately(imp.spritePixelsPerUnit, 32f), $"{path} PPU={imp.spritePixelsPerUnit} != 32");
                Check(imp.filterMode == FilterMode.Point, $"{path} filterMode={imp.filterMode}");
                Check(imp.textureCompression == TextureImporterCompression.Uncompressed, $"{path} compression={imp.textureCompression}");
                foreach (Sprite s in sprites)
                {
                    Check(Mathf.RoundToInt(s.rect.width) == w && Mathf.RoundToInt(s.rect.height) == h,
                        $"{s.name} 크기={s.rect.width}x{s.rect.height} != {w}x{h}");
                    Vector2 normPivot = new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
                    Check(Vector2.Distance(normPivot, expectedPivotNorm) < 0.002f,
                        $"{s.name} 피벗={normPivot} != {expectedPivotNorm}");
                }
            }
            VerifySheet(AppearSheetPath, 80, 48, 6, new Vector2(0.5f, 0.5f));
            VerifySheet(LoopSheetPath, 80, 48, 8, new Vector2(0.5f, 0.5f));
            VerifySheet(EndSheetPath, 80, 48, 5, new Vector2(0.5f, 0.5f));
            VerifySheet(ArtRoot + "/ProjectileGate_Entry.png", 32, 33, 6, new Vector2(8.5f / 32f, 0.5f));
            VerifySheet(ArtRoot + "/ProjectileGate_Exit.png", 32, 33, 6, new Vector2(8.5f / 32f, 0.5f));
            sb.AppendLine("1) 시트 5장 칸·장수·PPU(32)·Point·무압축·피벗 확인 완료");

            // 2. 클립 시간·루프·스킬 수치 불변 확인
            Check(data.beamAppearAnimation != null && Mathf.Abs(data.beamAppearAnimation.length - 0.30f) < 0.005f && !data.beamAppearAnimation.isLooping,
                $"Appear 클립 이상: len={data.beamAppearAnimation?.length}, loop={data.beamAppearAnimation?.isLooping}");
            Check(data.beamAnimation != null && Mathf.Abs(data.beamAnimation.length - (8f / 12f)) < 0.005f && data.beamAnimation.isLooping,
                $"Loop 클립 이상: len={data.beamAnimation?.length}, loop={data.beamAnimation?.isLooping}");
            Check(data.beamEndAnimation != null && Mathf.Abs(data.beamEndAnimation.length - 0.25f) < 0.005f && !data.beamEndAnimation.isLooping,
                $"End 클립 이상: len={data.beamEndAnimation?.length}, loop={data.beamEndAnimation?.isLooping}");
            Check(data.icon == iconBefore, "스킬 아이콘이 변경됨");
            Check(data.outputCount == 3 && Mathf.Approximately(data.speedMultiplier, 1.8f) &&
                  Mathf.Approximately(data.sizeMultiplier, 0.65f) && Mathf.Approximately(data.laserSpreadHalfAngle, 30f) &&
                  Mathf.Approximately(data.lifetime, 6f) && Mathf.Approximately(data.detectionThickness, 0.12f) &&
                  Mathf.Approximately(data.coolDown, 16f) && data.manaCost == 28,
                "스킬 기본 수치 불변 실패");
            Check(Mathf.Approximately(data.entryEffectScale, 1f) && Mathf.Approximately(data.outputEffectScale, 1f),
                $"이펙트 스케일 불일치: entry={data.entryEffectScale}, output={data.outputEffectScale}");
            Check(data.entryEffectPrefabs != null && data.entryEffectPrefabs.Length == 1 &&
                  data.entryEffectPrefabs[0] != null && data.entryEffectPrefabs[0].name == ProjectileGateEntryEffectSetup.EntryEffectName,
                "entryEffectPrefabs 배열이 ProjectileGate_Entry 1종이 아님");
            Check(data.outputEffectPrefab != null && data.outputEffectPrefab.name == ProjectileGateEntryEffectSetup.ExitEffectName,
                "outputEffectPrefab이 ProjectileGate_Exit이 아님");
            sb.AppendLine($"2) 클립(Appear={data.beamAppearAnimation.length:F2}s, Loop={data.beamAnimation.length:F3}s, End={data.beamEndAnimation.length:F2}s) 및 스킬 수치 불변 확인 완료");

            // 3. 프리팹 양 끝 장치 렌더러 비활성화 + 스프라이트 유지 + outputHalfWidth 동일 확인
            SpriteRenderer leftPrefabSr = gatePrefab.transform.Find("LeftEndpoint")?.GetComponent<SpriteRenderer>();
            SpriteRenderer rightPrefabSr = gatePrefab.transform.Find("RightEndpoint")?.GetComponent<SpriteRenderer>();
            Check(leftPrefabSr != null && !leftPrefabSr.enabled && leftPrefabSr.sprite != null, "LeftEndpoint enabled=false/스프라이트 유지 실패");
            Check(rightPrefabSr != null && !rightPrefabSr.enabled && rightPrefabSr.sprite != null, "RightEndpoint enabled=false/스프라이트 유지 실패");

            // 4. 미리보기 씬 런타임 동작 검증
            Scene preview = EditorSceneManager.NewPreviewScene();
            ObjectPoolManager prevPool = ObjectPoolManager.Instance;
            var toDestroy = new List<GameObject>();
            try
            {
                const BindingFlags Priv = BindingFlags.Instance | BindingFlags.NonPublic;
                GameObject casterGo = EditorUtility.CreateGameObjectWithHideFlags("PreviewCaster", HideFlags.DontSave);
                SceneManager.MoveGameObjectToScene(casterGo, preview);
                casterGo.hideFlags = HideFlags.None;
                toDestroy.Add(casterGo);

                GameObject gateGo = Object.Instantiate(gatePrefab);
                SceneManager.MoveGameObjectToScene(gateGo, preview);
                toDestroy.Add(gateGo);
                ProjectileGateController gate = gateGo.GetComponent<ProjectileGateController>();

                // Begin 호출: 오른쪽(1, 0) 방향으로 게이트 배치 -> 중심 (1, 0, 0), transform.up = (1, 0), 게이트 선은 Y축 [-0.75, 0.75]
                gate.Begin(data, casterGo.transform, Vector2.right);
                Transform beamTr = gateGo.transform.Find("Beam");
                Animator beamAnim = beamTr.GetComponent<Animator>();
                BoxCollider2D boxCol = gateGo.GetComponent<BoxCollider2D>();

                Check(Mathf.Abs(beamTr.localScale.x - 1f) < 0.0001f && Mathf.Abs(beamTr.localScale.y - 1f) < 0.0001f,
                    $"beamVisual.localScale={beamTr.localScale} != (1,1,1)");
                Check(Mathf.Abs(gate.OutputHalfWidth - outputHalfWidthBefore) < 0.0001f,
                    $"outputHalfWidth 변경됨: before={outputHalfWidthBefore:F4}, after={gate.OutputHalfWidth:F4}");
                Check(boxCol.enabled && !gate.IsEnding && gateGo.activeSelf, "Begin 직후 콜라이더/활성 상태 이상");
                sb.AppendLine($"3) 배율={beamTr.localScale}, outputHalfWidth={outputHalfWidthBefore:F4}->{gate.OutputHalfWidth:F4}, 양끝 enabled=({leftPrefabSr.enabled},{rightPrefabSr.enabled})");

                // 생성 -> 유지 -> 소멸 애니메이션 상태 순서 확인
                Check(beamAnim.GetCurrentAnimatorStateInfo(0).IsName("Appear"), "Begin 직후 상태가 Appear가 아님");
                beamAnim.Update(0.32f);
                beamAnim.Update(0.02f);
                Check(beamAnim.GetCurrentAnimatorStateInfo(0).IsName("Loop"), "0.34s 후 상태가 Loop로 전이되지 않음");
                beamAnim.Update(0.8f);
                Check(beamAnim.GetCurrentAnimatorStateInfo(0).IsName("Loop"), "Loop 유지 중 상태 이탈");

                // 진입/발사 이펙트 위치·회전 검증
                MethodInfo playEntry = typeof(ProjectileGateController).GetMethod("PlayEntryEffect", Priv);
                MethodInfo playOutput = typeof(ProjectileGateController).GetMethod("PlayOutputEffect", Priv);
                FieldInfo effectsField = typeof(ProjectileGateController).GetField("effects", Priv);
                var effectsList = (List<ProjectileGateEntryEffect>)effectsField.GetValue(gate);

                // 게이트 중심 (1, 0, 0), transform.up = (1, 0), transform.right = (0, -1)
                // 왼쪽(localX=-0.5 -> world (1, 0.5)), 가운데(0 -> (1, 0)), 오른쪽(+0.5 -> (1, -0.5))
                void VerifyEntry(string label, Vector3 intersectWorld, Vector2 dir, float expectedAngleDeg)
                {
                    Vector3 sourcePos = intersectWorld + (Vector3)dir.normalized * 0.15f; // 트리거 관통 초과분 시뮬레이션
                    foreach (var e in effectsList) if (e != null) e.gameObject.SetActive(false);
                    playEntry.Invoke(gate, new object[] { sourcePos, dir.normalized });
                    ProjectileGateEntryEffect fx = effectsList.LastOrDefault(e => e != null && e.gameObject.activeSelf);
                    Check(fx != null, $"{label}: 진입 이펙트 미생성");
                    if (fx == null) return;
                    float posErr = Vector3.Distance(fx.transform.position, intersectWorld);
                    float angErr = Mathf.Abs(Mathf.DeltaAngle(fx.transform.eulerAngles.z, expectedAngleDeg));
                    Check(posErr <= 0.01f, $"{label}: 위치 오차={posErr:F4} > 0.01 (got {fx.transform.position}, exp {intersectWorld})");
                    Check(angErr <= 0.1f, $"{label}: 각도 오차={angErr:F3} > 0.1 (got {fx.transform.eulerAngles.z:F2}, exp {expectedAngleDeg:F2})");
                    SpriteRenderer fxSr = fx.GetComponent<SpriteRenderer>();
                    Check(fxSr.sortingOrder == beamTr.GetComponent<SpriteRenderer>().sortingOrder + 1,
                        $"{label}: 정렬 순서={fxSr.sortingOrder} != 21");
                    sb.AppendLine($"   - {label}: posErr={posErr:F5}, angle={fx.transform.eulerAngles.z:F2}(exp {expectedAngleDeg:F1}), angErr={angErr:F3}");
                }

                sb.AppendLine("4) 진입 물결·발사 빛줄기 위치/각도 검증:");
                // 앞쪽(플레이어쪽)에서 진입: incomingDirection·up > 0 -> facing = -up = (-1, 0) -> 180도
                VerifyEntry("왼쪽 직진", new Vector3(1f, 0.5f, 0f), Vector2.right, 180f);
                VerifyEntry("가운데 직진", new Vector3(1f, 0f, 0f), Vector2.right, 180f);
                VerifyEntry("오른쪽 직진", new Vector3(1f, -0.5f, 0f), Vector2.right, 180f);
                VerifyEntry("대각(45도) 진입", new Vector3(1f, 0.35f, 0f), new Vector2(1f, 1f), 180f);
                VerifyEntry("대각(-35도) 진입", new Vector3(1f, -0.35f, 0f), new Vector2(1f, -0.7f), 180f);
                // 뒤쪽에서 진입: incomingDirection·up < 0 -> facing = +up = (1, 0) -> 0도
                VerifyEntry("뒤쪽 대각 진입", new Vector3(1f, 0.2f, 0f), new Vector2(-1f, 0.5f), 0f);

                // 발사 빛줄기 각도 검증 (분열탄 방향 25도)
                Vector2 outDir = new Vector2(Mathf.Cos(25f * Mathf.Deg2Rad), Mathf.Sin(25f * Mathf.Deg2Rad));
                playOutput.Invoke(gate, new object[] { new Vector3(1.07f, 0.1f, 0f), outDir });
                ProjectileGateEntryEffect outFx = effectsList.LastOrDefault(e => e != null && e.gameObject.activeSelf && e.Prefab == data.outputEffectPrefab);
                Check(outFx != null, "발사 빛줄기 미생성");
                if (outFx != null)
                {
                    float outAngErr = Mathf.Abs(Mathf.DeltaAngle(outFx.transform.eulerAngles.z, 25f));
                    Check(outAngErr <= 0.1f, $"발사 빛줄기 각도 오차={outAngErr:F3} > 0.1");
                    sb.AppendLine($"   - 발사 빛줄기(25도): angle={outFx.transform.eulerAngles.z:F2}, angErr={outAngErr:F3}");
                }

                // 소멸 진입 검증: 이미 재생 중인 진입/발사 이펙트가 유지되는지, 콜라이더 꺼짐, 총알/레이저 변환 안 됨
                int activeFxBeforeEnd = effectsList.Count(e => e != null && e.gameObject.activeSelf);
                Check(activeFxBeforeEnd >= 2, $"소멸 전 재생 중 이펙트 수 부족: {activeFxBeforeEnd}");
                FieldInfo expiresAtField = typeof(ProjectileGateController).GetField("expiresAt", Priv);
                FieldInfo endExpiresAtField = typeof(ProjectileGateController).GetField("endExpiresAt", Priv);
                MethodInfo updateMethod = typeof(ProjectileGateController).GetMethod("Update", Priv);

                // 수명 만료 시뮬레이션
                expiresAtField.SetValue(gate, Time.time - 0.01f);
                updateMethod.Invoke(gate, null);
                Check(gate.IsEnding, "수명 만료 후 IsEnding != true");
                Check(gateGo.activeSelf, "소멸 시작 직후 게이트가 즉시 꺼짐");
                Check(!boxCol.enabled, "소멸 중 gateCollider가 켜져 있음");
                Check(beamAnim.GetCurrentAnimatorStateInfo(0).IsName("End"), "소멸 시작 시 Animator 상태가 End가 아님");
                int activeFxAfterEndStart = effectsList.Count(e => e != null && e.gameObject.activeSelf);
                Check(activeFxAfterEndStart == activeFxBeforeEnd,
                    $"소멸 시작 시 재생 중 이펙트가 끊김: {activeFxBeforeEnd} -> {activeFxAfterEndStart}");

                // 소멸 중 레이저/총알 변환 안 됨
                bool laserHitDuringEnd = gate.TryIntersectLaser(casterGo.transform, Vector3.zero, Vector2.right, 5f, out _);
                Check(!laserHitDuringEnd, "소멸 중 TryIntersectLaser가 true 반환");

                GameObject dummyProjGo = EditorUtility.CreateGameObjectWithHideFlags("DummyProj", HideFlags.DontSave);
                SceneManager.MoveGameObjectToScene(dummyProjGo, preview);
                dummyProjGo.hideFlags = HideFlags.None;
                toDestroy.Add(dummyProjGo);
                Rigidbody2D projRb = dummyProjGo.AddComponent<Rigidbody2D>();
                projRb.velocity = Vector2.right * 10f;
                CollisionObject dummyCo = dummyProjGo.AddComponent<CollisionObject>();
                bool projConvertedDuringEnd = gate.TryConvert(dummyCo);
                Check(!projConvertedDuringEnd, "소멸 중 TryConvert가 true 반환");

                // 소멸 완료 (0.25s 경과) -> 비활성화
                float endExp = (float)endExpiresAtField.GetValue(gate);
                float endDur = endExp - Time.time;
                Check(Mathf.Abs(endDur - 0.25f) < 0.05f, $"소멸 시간={endDur:F3}s != 0.25s");
                endExpiresAtField.SetValue(gate, Time.time - 0.01f);
                updateMethod.Invoke(gate, null);
                Check(!gateGo.activeSelf, "소멸 완료 후 게이트 비활성화 안 됨");

                // 재사용(Begin) 시 초기화 확인
                gate.Begin(data, casterGo.transform, Vector2.up);
                Check(gateGo.activeSelf && !gate.IsEnding && boxCol.enabled &&
                      beamAnim.GetCurrentAnimatorStateInfo(0).IsName("Appear"),
                    "재사용(Begin) 초기화 실패");

                // 시전자 사라짐 -> 즉시 비활성화
                FieldInfo ownerField = typeof(ProjectileGateController).GetField("owner", Priv);
                ownerField.SetValue(gate, null);
                updateMethod.Invoke(gate, null);
                Check(!gateGo.activeSelf, "시전자 소실 시 즉시 비활성화 실패");

                sb.AppendLine($"5) 수명→소멸(0.25s)→비활성화·콜라이더 꺼짐·변환 차단·재생 중 이펙트 유지({activeFxBeforeEnd}개)·재사용·시전자 소실 검증 완료");

                foreach (GameObject r in preview.GetRootGameObjects())
                    if (!toDestroy.Contains(r)) toDestroy.Add(r);
            }
            finally
            {
                typeof(ObjectPoolManager)
                    .GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)
                    ?.SetValue(null, prevPool);
                foreach (GameObject go in toDestroy)
                    if (go != null) Object.DestroyImmediate(go);
                EditorSceneManager.ClosePreviewScene(preview);
            }

            Scene activeAfter = SceneManager.GetActiveScene();
            int rootCountAfter = activeAfter.IsValid() ? activeAfter.rootCount : 0;
            bool dirtyAfter = activeAfter.IsValid() && activeAfter.isDirty;
            Check(rootCountAfter == rootCountBefore, $"활성 씬 루트 수 변경: {rootCountBefore} -> {rootCountAfter}");
            Check(!dirtyAfter && dirtyAfter == dirtyBefore, $"활성 씬 dirty: before={dirtyBefore}, after={dirtyAfter}");
            sb.AppendLine($"6) 활성 씬 상태: rootCount={rootCountBefore}->{rootCountAfter}, isDirty={dirtyAfter}");

            var output = new StringBuilder();
            output.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count})");
            output.Append(sb);
            foreach (string f in failures) output.AppendLine("FAIL: " + f);
            File.WriteAllText(VerifyResultPath, output.ToString(), Utf8NoBom);
        }
    }
}

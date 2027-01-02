using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class DecoySkillSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Skill/Decoy_Skill.asset";
        public const string DummyPath = "Assets/Prefabs/Gameplay/Skills/DecoyDummy.prefab";
        public const string SkillPath = "Assets/Prefabs/Gameplay/Skills/DecoySkill.prefab";
        public const string SheetPath = "Assets/Nytherion/Art/Skills/Sprites/Decoy/DecoySummon_Sheet.png";
        public const string DummySpritePath = "Assets/Nytherion/Art/Skills/Sprites/Decoy/DecoyDummy.png";
        public const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics/Relic_Decoy.asset";
        private const string DataRoot = "Assets/Nytherion/Data/ScriptableObjects/";
        public const string Output = "output/decoy";
        public const string SummonOutputDir = "output/decoy-summon";
        private const string ApplySummonRequestPath = SummonOutputDir + "/apply.request";
        private const string VerifySummonRequestPath = SummonOutputDir + "/verify.request";

        private const int SheetWidth = 512;
        private const int SheetHeight = 64;
        private const int CellSize = 64;
        private const int FrameCount = 8;
        private const float PixelsPerUnit = 32f;
        private const float FramesPerSecond = 16f;
        private static readonly Vector2 SummonPivot = new Vector2(0.5f, 0.375f);

        static DecoySkillSetup()
        {
            EditorApplication.delayCall += SetupIfMissing;
            EditorApplication.update += UpdateBridgeRequests;
        }

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += SetupIfMissing; return; }
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                AssetDatabase.LoadAssetAtPath<DecoySkillData>(DataPath) == null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath) != null) CreateAssets();
        }

        private static void UpdateBridgeRequests()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplySummonRequestPath))
            {
                File.Delete(ApplySummonRequestPath);
                try
                {
                    ApplySummonEffect();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(SummonOutputDir);
                    File.WriteAllText(SummonOutputDir + "/apply_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifySummonRequestPath))
            {
                File.Delete(VerifySummonRequestPath);
                try
                {
                    VerifySummonEffect();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(SummonOutputDir);
                    File.WriteAllText(SummonOutputDir + "/verify_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Decoy/Apply Summon Effect (29번)")]
        public static void ApplySummonEffect()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(SummonOutputDir);
            Sprite[] frames = ConfigureFrames();
            DecoySkillData data = Require<DecoySkillData>(DataPath);
            data.summonFrames = frames;
            data.framesPerSecond = FramesPerSecond;
            if (data.icon == null) data.icon = frames[0];
            Save(data);

            File.WriteAllText(SummonOutputDir + "/apply_result.txt",
                $"PASS DecoySummon_Sheet 512x64 (64x64 x {frames.Length}, 32PPU, pivot {SummonPivot}) 및 Decoy_Skill.asset framesPerSecond={FramesPerSecond} 적용 완료\n");
            Debug.Log("[DecoySkillSetup] 29번 허수아비 소환 이펙트 적용 완료.", data);
        }

        [MenuItem("Tools/Nytherion/Decoy/Verify Summon Effect (29번)")]
        public static void VerifySummonEffect()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(SummonOutputDir);
            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            var importer = AssetImporter.GetAtPath(SheetPath) as TextureImporter;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().OrderBy(s => s.name).ToArray();

            bool sheetOk = importer != null && tex != null &&
                           tex.width == SheetWidth && tex.height == SheetHeight &&
                           Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit) &&
                           importer.filterMode == FilterMode.Point &&
                           importer.textureCompression == TextureImporterCompression.Uncompressed &&
                           frames.Length == FrameCount &&
                           frames.All(f => Mathf.Approximately(f.rect.width, CellSize) &&
                                           Mathf.Approximately(f.rect.height, CellSize) &&
                                           Mathf.Abs(f.pivot.x / f.rect.width - SummonPivot.x) <= 0.001f &&
                                           Mathf.Abs(f.pivot.y / f.rect.height - SummonPivot.y) <= 0.001f);
            Check(sheetOk, "시트 임포트·슬라이스·피벗(0.5, 0.375) 검증",
                tex != null ? $"{tex.width}x{tex.height}, count={frames.Length}, ppu={importer?.spritePixelsPerUnit}" : "null");

            DecoySkillData data = AssetDatabase.LoadAssetAtPath<DecoySkillData>(DataPath);
            Check(data != null &&
                  data.summonFrames != null && data.summonFrames.Length == FrameCount &&
                  Mathf.Approximately(data.framesPerSecond, FramesPerSecond) &&
                  Mathf.Approximately(data.summonFrames.Length / data.framesPerSecond, 0.5f),
                "Decoy_Skill.asset summonFrames(8)·16fps·소환 시간 0.5초",
                data != null ? $"frames={data.summonFrames?.Length}, fps={data.framesPerSecond}" : "null");

            Check(data != null && data.icon != null && data.icon.name == "Decoy_Icon",
                "아이콘 불변(Decoy_Icon)", data?.icon != null ? data.icon.name : "null");

            Check(data != null &&
                  Mathf.Approximately(data.baseDurability, 80f) &&
                  Mathf.Approximately(data.tauntRadius, 2.5f) &&
                  data.castSound != null,
                "내구도(80)·유인 반경(2.5)·소리 보존");

            // 미리보기 씬에서 소환 시간 0.5초, 유인/피격 시작 시점, 풀 재사용 첫 프레임, 캡처 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    var casterGo = new GameObject("PreviewCaster");
                    SceneManager.MoveGameObjectToScene(casterGo, previewScene);

                    GameObject dummyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
                    GameObject dummyGo = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefab, previewScene);
                    var dummy = dummyGo.GetComponent<DecoyDummy>();
                    var sr = dummyGo.GetComponent<SpriteRenderer>();
                    var col = dummyGo.GetComponent<CircleCollider2D>();

                    dummy.Begin(data, casterGo.transform, Vector3.zero, 1);
                    bool startOk = sr.sprite == data.summonFrames[0] && !dummy.IsAlive && !col.enabled;

                    FieldInfo summonStartField = typeof(DecoyDummy).GetField("summonStartedAt", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo updateMethod = typeof(DecoyDummy).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

                    // t = 0.49s -> 마지막 소환 프레임(7번), 아직 유인/피격 비활성
                    summonStartField?.SetValue(dummy, Time.time - 0.49f);
                    updateMethod?.Invoke(dummy, null);
                    bool beforeTransitionOk = sr.sprite == data.summonFrames[FrameCount - 1] && !dummy.IsAlive && !col.enabled;

                    // 캡처: 소환 직후(0번), 마지막 장(7번), 전환 직후(dummySprite)
                    CaptureDecoyTransition(previewScene, dummyGo, sr, data);

                    // t = 0.50s -> 전환 완료, 유인/피격 활성화
                    summonStartField?.SetValue(dummy, Time.time - 0.50f);
                    updateMethod?.Invoke(dummy, null);
                    bool atTransitionOk = sr.sprite == data.dummySprite && dummy.IsAlive && col.enabled;

                    Check(startOk && beforeTransitionOk && atTransitionOk,
                        "소환 시간 0.5초 및 유인·피격 시작 시점 일치",
                        $"start={startOk}, t0.49={beforeTransitionOk}, t0.50={atTransitionOk}");

                    // 풀 재사용 첫 프레임
                    dummy.Close(false);
                    dummy.Begin(data, casterGo.transform, Vector3.zero, 1);
                    bool reuseOk = sr.sprite == data.summonFrames[0] && !dummy.IsAlive && !col.enabled;
                    Check(reuseOk, "풀 재사용 시 첫 프레임부터 재생 및 상태 초기화");
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(SummonOutputDir + "/verify_result.txt", lines);
            Debug.Log("[DecoySkillSetup] 29번 허수아비 소환 이펙트 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static void CaptureDecoyTransition(Scene previewScene, GameObject dummyGo, SpriteRenderer sr, DecoySkillData data)
        {
            string capDir = SummonOutputDir + "/captures";
            Directory.CreateDirectory(capDir);

            var camGo = new GameObject("DecoyCaptureCam");
            SceneManager.MoveGameObjectToScene(camGo, previewScene);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.16f, 0.20f, 1f);
            cam.transform.position = new Vector3(0f, 0.2f, -10f);
            cam.scene = previewScene;

            var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Point;
            cam.targetTexture = rt;
            var tex = new Texture2D(256, 256, TextureFormat.RGBA32, false);

            Sprite prevSprite = sr.sprite;
            try
            {
                void Snap(Sprite s, string name)
                {
                    sr.sprite = s;
                    cam.Render();
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(capDir, name), tex.EncodeToPNG());
                }

                Snap(data.summonFrames[0], "summon_f0_start.png");
                Snap(data.summonFrames[3], "summon_f3_mid.png");
                Snap(data.summonFrames[FrameCount - 1], "summon_f7_last.png");
                Snap(data.dummySprite, "summon_transition_dummy.png");
            }
            finally
            {
                sr.sprite = prevSprite;
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
        }

        [MenuItem("Tools/Nytherion/Decoy/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory(Output);
            try
            {
                Sprite[] frames = ConfigureFrames();
                DecoySkillData data = AssetDatabase.LoadAssetAtPath<DecoySkillData>(DataPath);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<DecoySkillData>();
                    data.skillID = "skill_decoy";
                    data.skillType = SkillType.Decoy;
                    data.skillName = "허수아비";
                    data.description = "주변 적을 유인하는 허수아비를 소환합니다.";
                    data.skillLevel = 1;
                    data.coolDown = 45f;
                    data.range = 2.5f;
                    data.blockingLayers = LayerMask.GetMask("Wall", "Obstacle");
                    AssetDatabase.CreateAsset(data, DataPath);
                }
                data.summonFrames = frames;
                data.framesPerSecond = FramesPerSecond;
                data.dummySprite = Require<Sprite>(DummySpritePath);
                if (data.icon == null) data.icon = frames[0];
                GameObject dummy = AssetDatabase.LoadAssetAtPath<GameObject>(DummyPath);
                if (dummy == null) dummy = CreatePrefab(false, data);
                data.dummyPrefab = dummy.GetComponent<DecoyDummy>();
                GameObject skill = AssetDatabase.LoadAssetAtPath<GameObject>(SkillPath);
                if (skill == null) skill = CreatePrefab(true, data);
                data.skillPrefab = skill;
                Save(data);
                SkillDatabaseSO database = Require<SkillDatabaseSO>(DataRoot + "Skill/SkillDatabaseSO.asset");
                if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
                AddToPool(Require<GachaPoolSO>(DataRoot + "Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);
                RegisterRelic(data);
                File.WriteAllText(Output + "/setup.txt", $"PASS 더미 스킬·프리팹·{frames.Length}프레임·스킬 DB·가챠·각인 연결\n");
                Debug.Log("[DecoySkillSetup] 유인 더미 스킬 생성 완료.", data);
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/setup.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        private static Sprite[] ConfigureFrames()
        {
            Texture2D texture = Require<Texture2D>(SheetPath);
            if (texture.width != SheetWidth || texture.height != SheetHeight)
                throw new InvalidOperationException($"더미 소환 시트는 {CellSize}×{CellSize} 프레임 {FrameCount}개({SheetWidth}×{SheetHeight})여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] previous = provider.GetSpriteRects();
            var rects = new List<SpriteRect>();
            for (int i = 0; i < FrameCount; i++)
            {
                string name = "DecoySummon_" + i.ToString("D2");
                SpriteRect existing = previous.FirstOrDefault(rect => rect.name == name);
                rects.Add(new SpriteRect
                {
                    name = name,
                    rect = new Rect(i * CellSize, 0, CellSize, CellSize),
                    alignment = SpriteAlignment.Custom,
                    pivot = SummonPivot,
                    spriteID = existing != null ? existing.spriteID : GUID.Generate()
                });
            }
            provider.SetSpriteRects(rects.ToArray());
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
        }

        private static GameObject CreatePrefab(bool isSkill, DecoySkillData data)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject(isSkill ? "DecoySkill" : "DecoyDummy");
                SceneManager.MoveGameObjectToScene(root, preview);
                if (isSkill) root.AddComponent<DecoySkill>().skillData = data;
                else
                {
                    root.AddComponent<DecoyDummy>();
                    root.GetComponent<SpriteRenderer>().sprite = data.dummySprite;
                    root.GetComponent<SpriteRenderer>().color = Color.white;
                    root.GetComponent<SpriteRenderer>().sortingOrder = 2;
                    CircleCollider2D body = root.GetComponent<CircleCollider2D>();
                    body.radius = data.collisionRadius;
                    Rigidbody2D rigidbody = root.GetComponent<Rigidbody2D>();
                    rigidbody.bodyType = RigidbodyType2D.Kinematic;
                    rigidbody.useFullKinematicContacts = true;
                    rigidbody.gravityScale = 0f;
                    rigidbody.constraints = RigidbodyConstraints2D.FreezeAll;
                    root.SetActive(false);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, isSkill ? SkillPath : DummyPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void RegisterRelic(DecoySkillData data)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Decoy";
                relic.koreanName = "허수아비 마법 책";
                RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
                if (relic.Image == null) relic.Image = data.icon;
                relic.rarity = Rarity.Rare;
                relic.effectModules = new List<RelicEffectModule>
                { new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } } };
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            else if (relic.Image == null && data.icon != null)
            {
                relic.Image = data.icon;
                Save(relic);
            }
            RelicDatabaseSO database = Require<RelicDatabaseSO>(DataRoot + "Relics/RelicDatabase.asset");
            if (!database.allRelics.Contains(relic)) { database.allRelics.Add(relic); Save(database); }
            AddToPool(Require<GachaPoolSO>(DataRoot + "Gacha/GachaPool/Relic/Rare_Relic.asset"), relic, 100);
        }

        private static void AddToPool(GachaPoolSO pool, ScriptableObject item, int weight)
        {
            if (pool.items.Any(entry => entry.item == item)) return;
            pool.items.Add(new GachaItemRate { item = item, weight = weight });
            Save(pool);
        }
        private static T Require<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ??
            throw new MissingReferenceException("필수 에셋이 없습니다: " + path);
        private static void Save(Object asset)
        { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }
    }
}

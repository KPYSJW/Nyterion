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
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>파이어 스톰의 원본 시트를 분할하고 스킬·유물·획득 경로를 연결합니다.</summary>
    [InitializeOnLoad]
    public static class FireStormSkillSetup
    {
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        private const string DataPath = Root + "Skill/FireStorm_Skill.asset";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_FireStorm.asset";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Skills/FireStormSkill.prefab";
        private const string Sprites = "Assets/Nytherion/Art/Skills/Sprites/FireStorm/FireStorm_";
        private const string HitVerifyOutputDir = "output/firestorm-hit";
        private const string HitApplyRequestPath = HitVerifyOutputDir + "/apply.request";
        private const string HitResultPath = HitVerifyOutputDir + "/result.txt";

        static FireStormSkillSetup()
        {
            EditorApplication.delayCall += SetupIfMissing;
            EditorApplication.update += ProcessHitApplyRequest;
        }

        private static void ProcessHitApplyRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(HitApplyRequestPath))
            {
                return;
            }

            File.Delete(HitApplyRequestPath);
            try
            {
                AssetDatabase.ImportAsset(Sprites + "Hit.png", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                CreateAssets();
                VerifyHitEffect();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(HitVerifyOutputDir);
                File.WriteAllText(HitResultPath, "RESULT: FAIL\nEXCEPTION: " + error);
                Debug.LogException(error);
            }
        }

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += SetupIfMissing; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            FireStormSkillData data = AssetDatabase.LoadAssetAtPath<FireStormSkillData>(DataPath);
            if (data == null || data.skillPrefab == null || !HasValidHitFrames(data))
            {
                CreateAssets();
                return;
            }
            if (!data.HasValidFrames)
            {
                SliceStormAndGroundFrames(data, forceUpdate: false);
                Save(data);
                Debug.Log("[FireStormSkillSetup] 회오리(8/16/6)·바닥(8/16/6) 애니메이션 연결 완료.", data);
            }
        }

        private static bool HasValidHitFrames(FireStormSkillData data) =>
            data.hitFrames != null && data.hitFrames.Length == 7 && data.hitFrames.All(frame => frame != null);

        [MenuItem("Tools/Nytherion/Fire Storm/Update Loop Animation")]
        public static void UpdateLoopAnimation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            FireStormSkillData data = Require<FireStormSkillData>(DataPath);
            SliceStormAndGroundFrames(data, forceUpdate: true);
            Save(data);
            Debug.Log("[FireStormSkillSetup] 회오리(8/16/6)·바닥(8/16/6) 시트 재임포트 및 애니메이션 연결 완료.", data);
        }

        [MenuItem("Tools/Nytherion/Fire Storm/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            FireStormSkillData data = AssetDatabase.LoadAssetAtPath<FireStormSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<FireStormSkillData>();
                data.skillID = "skill_fire_storm";
                data.skillType = SkillType.FireStorm;
                data.skillName = "파이어 스톰";
                data.description = "마우스 위치에 화염 폭풍을 일으켜 범위 안의 적에게 지속적으로 화염 피해를 줍니다.";
                data.skillLevel = 1;
                data.damage = 10f;
                data.coolDown = 8f;
                data.manaCost = 20;
                data.targetLayers = LayerMask.GetMask("Enemy");
                AssetDatabase.CreateAsset(data, DataPath);
            }
            SliceStormAndGroundFrames(data, forceUpdate: false);
            data.hitFrames = Slice("Hit", 48, 48, 7, 7, new Vector2(0.5f, 0.5f));
            data.hitFps = 18f;
            data.hitVisualScale = 1f;
            if (data.icon == null)
            {
                string iconPath = "Assets/Nytherion/Art/Skills/Sprites/FireStorm/FireStorm_Icon.png";
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter iconImporter = (TextureImporter)AssetImporter.GetAtPath(iconPath);
                Configure(iconImporter, SpriteImportMode.Single);
                iconImporter.SaveAndReimport();
                data.icon = Require<Sprite>(iconPath);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject("FireStormSkill");
                    SceneManager.MoveGameObjectToScene(root, preview);
                    root.AddComponent<FireStormSkill>().skillData = data;
                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                }
                finally { EditorSceneManager.ClosePreviewScene(preview); }
            }
            data.skillPrefab = Require<GameObject>(PrefabPath);
            Save(data);
            SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Fire Storm";
                relic.koreanName = "파이어 스톰 마법 책";
                relic.englishName = "Fire Storm Magic Book";
                relic.description_KR = "범위 안의 적에게 화염 피해를 주는 파이어 스톰 스킬을 얻는다.";
                relic.description_EN = "Grants Fire Storm, which deals fire damage to enemies in an area.";
                relic.Image = data.icon;
                relic.rarity = Rarity.Rare;
                relic.effectModules = new List<RelicEffectModule>
                { new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } } };
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            RelicInfluencePolicy.Normalize(relic);
            Save(relic);
            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            GachaPoolSO pool = Require<GachaPoolSO>(Root + $"Gacha/GachaPool/Relic/{relic.rarity}_Relic.asset");
            if (!pool.items.Any(entry => entry.item == relic))
            { pool.items.Add(new GachaItemRate { item = relic, weight = 100 }); Save(pool); }
            Directory.CreateDirectory("output/fire-storm");
            File.WriteAllText("output/fire-storm/setup-result.txt",
                "FireStorm setup OK: spawn=8, loop=16, end=6, groundSpawn=8, groundLoop=16, groundEnd=6, hit=7; prefab, skill database, relic database, rare gacha connected.");
            Debug.Log("[FireStormSkillSetup] 파이어 스톰 스킬과 회오리(8/16/6)·바닥(8/16/6)·적중(7) 애니메이션 연결 완료.", data);
        }

        private static void SliceStormAndGroundFrames(FireStormSkillData data, bool forceUpdate)
        {
            if (forceUpdate)
            {
                // 원본 파일의 수정 시각이 과거여도 교체한 시트를 다시 가져옵니다.
                ImportAssetOptions options = ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport;
                AssetDatabase.ImportAsset(Sprites + "Spawn.png", options);
                AssetDatabase.ImportAsset(Sprites + "Loop.png", options);
                AssetDatabase.ImportAsset(Sprites + "End.png", options);
                AssetDatabase.ImportAsset(Sprites + "GroundSpawn.png", options);
                AssetDatabase.ImportAsset(Sprites + "GroundLoop.png", options);
                AssetDatabase.ImportAsset(Sprites + "GroundEnd.png", options);
            }

            data.spawnFrames = Slice("Spawn", 48, 80, 8, 8, new Vector2(0.5f, 0.075f));
            data.loopFrames = Slice("Loop", 48, 80, 8, 16, new Vector2(0.5f, 0.075f));
            data.endFrames = Slice("End", 48, 80, 6, 6, new Vector2(0.5f, 0.075f));
            data.groundSpawnFrames = Slice("GroundSpawn", 56, 40, 8, 8, new Vector2(0.5f, 0.35f));
            data.groundLoopFrames = Slice("GroundLoop", 56, 40, 16, 16, new Vector2(0.5f, 0.35f));
            data.groundEndFrames = Slice("GroundEnd", 56, 40, 6, 6, new Vector2(0.5f, 0.35f));
            // 루프 원본의 프레임당 70ms 재생 속도를 유지합니다.
            data.loopFps = 1000f / 70f;
        }

        private static Sprite[] Slice(string suffix, int width, int height, int columns, int count, Vector2 pivot)
        {
            string path = Sprites + suffix + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D texture = Require<Texture2D>(path);
            if (texture.width != width * columns || texture.height != height * Mathf.CeilToInt(count / (float)columns))
                throw new InvalidOperationException("스프라이트 시트 크기가 예상과 다릅니다: " + path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Configure(importer, SpriteImportMode.Multiple);
            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] old = provider.GetSpriteRects();
            SpriteRect[] rects = Enumerable.Range(0, count).Select(i =>
            {
                string name = "FireStorm_" + suffix + "_" + i.ToString("D2");
                SpriteRect previous = old.FirstOrDefault(rect => rect.name == name);
                return new SpriteRect { name = name,
                    rect = new Rect(i % columns * width, texture.height - (i / columns + 1) * height, width, height),
                    alignment = SpriteAlignment.Custom, pivot = pivot,
                    spriteID = previous != null ? previous.spriteID : GUID.Generate() };
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
            if (frames.Length != count) throw new InvalidOperationException("프레임 분할에 실패했습니다: " + path);
            return frames;
        }

        private static void Configure(TextureImporter importer, SpriteImportMode mode)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = 32f;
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
        private static void Save(Object asset) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }

        private static void VerifyHitEffect()
        {
            Directory.CreateDirectory(HitVerifyOutputDir);
            FireStormSkillData data = Require<FireStormSkillData>(DataPath);
            Texture2D tex = Require<Texture2D>(Sprites + "Hit.png");
            var importer = AssetImporter.GetAtPath(Sprites + "Hit.png") as TextureImporter;

            void Check(bool cond, string msg)
            {
                if (!cond) throw new InvalidOperationException("파이어 스톰 타격 검증 실패: " + msg);
            }

            Check(tex.width == 336 && tex.height == 48, $"시트 크기 {tex.width}x{tex.height} != 336x48");
            Check(importer != null && importer.filterMode == FilterMode.Point &&
                importer.textureCompression == TextureImporterCompression.Uncompressed &&
                !importer.mipmapEnabled && Mathf.Approximately(importer.spritePixelsPerUnit, 32f), "임포트 설정 불일치");
            Check(data.hitFrames != null && data.hitFrames.Length == 7 && data.hitFrames.All(f => f != null), "hitFrames 7장 누락");
            for (int i = 0; i < 7; i++)
            {
                Sprite f = data.hitFrames[i];
                Check(f.name == $"FireStorm_Hit_{i:D2}", $"스프라이트 이름 불일치: {f.name}");
                Check(Mathf.RoundToInt(f.rect.width) == 48 && Mathf.RoundToInt(f.rect.height) == 48, $"칸 크기 {f.rect.width}x{f.rect.height} != 48x48");
                Vector2 pn = new Vector2(f.pivot.x / f.rect.width, f.pivot.y / f.rect.height);
                Check(Vector2.Distance(pn, new Vector2(0.5f, 0.5f)) < 0.002f, $"피벗 불일치: {pn}");
            }
            Check(Mathf.Approximately(data.hitFps, 18f), $"hitFps {data.hitFps} != 18");
            Check(Mathf.Approximately(data.hitVisualScale, 1f), $"hitVisualScale {data.hitVisualScale} != 1");
            Check(Mathf.Approximately(data.damage, 8f) && Mathf.Approximately(data.tickInterval, 0.5f) &&
                Mathf.Approximately(data.radius, 1f) && Mathf.Approximately(data.verticalRadius, 0.45f) &&
                Mathf.Approximately(data.duration, 5f), "전투 수치(피해·간격·범위·지속) 변경됨");

            // 런타임 재생 및 풀 반환/재사용 검증
            Scene preview = EditorSceneManager.NewPreviewScene();
            var createdRenderers = new List<SpriteRenderer>();
            try
            {
                var go = new GameObject("FireStormHitVerify");
                SceneManager.MoveGameObjectToScene(go, preview);
                FireStormSkill skill = go.AddComponent<FireStormSkill>();
                skill.skillData = data;

                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Type stormType = typeof(FireStormSkill).GetNestedType("Storm", System.Reflection.BindingFlags.NonPublic);
                object storm = Activator.CreateInstance(stormType);
                stormType.GetField("data").SetValue(storm, data);
                stormType.GetField("size").SetValue(storm, 1f);

                var playHit = typeof(FireStormSkill).GetMethod("PlayHit", flags);
                var update = typeof(FireStormSkill).GetMethod("Update", flags);
                var hitVisualsField = typeof(FireStormSkill).GetField("hitVisuals", flags);

                playHit.Invoke(skill, new object[] { storm, Vector3.zero });
                var list = (System.Collections.IList)hitVisualsField.GetValue(skill);
                Check(list.Count == 1, "HitVisual 생성 실패");
                object hitVis = list[0];
                Type hvType = hitVis.GetType();
                SpriteRenderer sr = (SpriteRenderer)hvType.GetField("renderer").GetValue(hitVis);
                if (sr != null) createdRenderers.Add(sr);
                Check(sr != null && sr.gameObject.activeSelf && sr.sortingOrder == 20, "초기 활성·정렬 순서 20");
                Check(Vector3.Distance(sr.transform.localScale, Vector3.one) < 0.001f, $"표시 크기 {sr.transform.localScale} != 1");
                Check(sr.sprite == data.hitFrames[0], "0번 프레임 표시");

                // 7장 완료 시점(7/18 = 0.3889초) 이후 비활성화(풀 반환) 확인
                hvType.GetField("spawnFrame").SetValue(hitVis, Time.frameCount - 1);
                hvType.GetField("elapsed").SetValue(hitVis, 7f / 18f + 0.01f);
                update.Invoke(skill, null);
                Check(!sr.gameObject.activeSelf, "재생 종료 후 풀 반환(비활성화) 실패");

                // 두 번째 타격 시 기존 풀 항목 재사용 확인
                playHit.Invoke(skill, new object[] { storm, Vector3.one });
                foreach (object item in list)
                {
                    SpriteRenderer itemSr = (SpriteRenderer)hvType.GetField("renderer").GetValue(item);
                    if (itemSr != null && !createdRenderers.Contains(itemSr)) createdRenderers.Add(itemSr);
                }
                Check(list.Count == 1 && sr.gameObject.activeSelf && sr.sprite == data.hitFrames[0], "풀 재사용 실패");

                // 정리
                var onDestroy = typeof(FireStormSkill).GetMethod("OnDestroy", flags);
                onDestroy.Invoke(skill, null);
            }
            finally
            {
                foreach (SpriteRenderer sr in createdRenderers)
                {
                    if (sr != null && sr.gameObject != null)
                    {
                        Object.DestroyImmediate(sr.gameObject);
                    }
                }
                EditorSceneManager.ClosePreviewScene(preview);
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool hasLeftoverHit = activeScene.IsValid() && activeScene.GetRootGameObjects().Any(r => r.name == "FireStormHit");
            Check(!hasLeftoverHit, "검증 종료 후 활성 씬에 FireStormHit 오브젝트가 남아 있습니다.");
            Check(!activeScene.IsValid() || !activeScene.isDirty, "검증 종료 후 활성 씬이 dirty 상태입니다.");

            File.WriteAllText(HitResultPath,
                "RESULT: PASS\n" +
                "PASS 시트 336x48 / 48x48 7장(FireStorm_Hit_00~06) / 32PPU·Point·무압축·피벗(0.5,0.5)\n" +
                "PASS FireStorm_Skill.asset: hitFps=18, hitVisualScale=1.0, 전투 수치(피해 8·간격 0.5·범위 1x0.45·지속 5) 유지\n" +
                "PASS 런타임 타격 이펙트: 정렬 20·크기 1.0·종료 시 풀 반환·재사용 확인\n");
        }
    }
}


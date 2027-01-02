using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class ShadowBindSkillSetup
    {
        public const string Output = "output/shadow-bind";
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        public const string DataPath = Root + "Skill/ShadowBind_Skill.asset";
        public const string ArtDir = "Assets/Nytherion/Art/Skills/ShadowBind/";
        public const string AppearBackPath = ArtDir + "ShadowBind_Appear_Back.png";
        public const string AppearFrontPath = ArtDir + "ShadowBind_Appear_Front.png";
        public const string HoldBackPath = ArtDir + "ShadowBind_Hold_Back.png";
        public const string HoldFrontPath = ArtDir + "ShadowBind_Hold_Front.png";
        public const string ReleaseBackPath = ArtDir + "ShadowBind_Release_Back.png";
        public const string ReleaseFrontPath = ArtDir + "ShadowBind_Release_Front.png";
        private const string SkillPath = "Assets/Prefabs/Gameplay/Skills/ShadowBindSkill.prefab";
        private const string VisualPath = "Assets/Prefabs/Gameplay/Skills/ShadowBindVFX.prefab";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_ShadowBind.asset";

        public static readonly Vector2 DefaultNativeVisualSize = new Vector2(1.15f, 0.98f);
        public static readonly Vector2 PivotNormalized = new Vector2(0.5f, 7f / 64f);

        static ShadowBindSkillSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + "/setup.request");
            try
            {
                Apply();
            }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        /// <summary>에셋·프레임·프리팹 연결 누락 여부만 검사하며, 조절 가능한 수치(fps·크기·오프셋)는 검사하지 않습니다.</summary>
        public static bool NeedsSetup(ShadowBindSkillData data)
        {
            return data == null || !data.HasValidFrames || data.effectPrefab == null || data.skillPrefab == null;
        }

        [MenuItem("Tools/Nytherion/스킬/어둠의 속박 생성 및 검증")]
        public static void Apply()
        {
            ApplyInternal(applyDefaultTunableValues: true);
        }

        public static void ApplyInternal(bool applyDefaultTunableValues)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Sprite[] appearBack = SliceRowSheet(AppearBackPath, "ShadowBind_Appear_Back", 5);
            Sprite[] appearFront = SliceRowSheet(AppearFrontPath, "ShadowBind_Appear_Front", 5);
            Sprite[] holdBack = SliceRowSheet(HoldBackPath, "ShadowBind_Hold_Back", 8);
            Sprite[] holdFront = SliceRowSheet(HoldFrontPath, "ShadowBind_Hold_Front", 8);
            Sprite[] releaseBack = SliceRowSheet(ReleaseBackPath, "ShadowBind_Release_Back", 6);
            Sprite[] releaseFront = SliceRowSheet(ReleaseFrontPath, "ShadowBind_Release_Front", 6);

            ShadowBindSkillData data = AssetDatabase.LoadAssetAtPath<ShadowBindSkillData>(DataPath);
            bool created = data == null;
            if (created)
            {
                data = ScriptableObject.CreateInstance<ShadowBindSkillData>();
                data.skillID = "skill_shadow_bind";
                data.skillType = SkillType.ShadowBind;
                data.skillName = "어둠의 속박";
                data.description = "주변의 어둠 상태인 적들을 속박합니다.";
                data.skillLevel = 1;
                data.coolDown = 12f;
                data.manaCost = 20;
                data.damage = 0f;
                data.range = 6f;
                data.bindDuration = 2.5f;
                data.bindDurationPerLevel = 0.2f;
                data.targetLayers = LayerMask.GetMask("Enemy");
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.appearBackFrames = appearBack;
            data.appearFrontFrames = appearFront;
            data.holdBackFrames = holdBack;
            data.holdFrontFrames = holdFront;
            data.releaseBackFrames = releaseBack;
            data.releaseFrontFrames = releaseFront;

            if (created || applyDefaultTunableValues)
            {
                data.appearFps = 20f;
                data.holdFps = 10f;
                data.releaseFps = 12.5f;
                data.nativeVisualSize = DefaultNativeVisualSize;
                data.visualScale = 1f;
                data.visualOffset = Vector2.zero;
            }

            if (data.icon == null)
            {
                data.icon = holdFront[0];
            }

            data.effectPrefab = EnsurePrefab(VisualPath, data, false).GetComponent<ShadowBindVFX>();
            data.skillPrefab = EnsurePrefab(SkillPath, data, true);
            Save(data);

            SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Shadow Bind";
                relic.koreanName = "어둠의 속박 마법 책";
                relic.englishName = "Shadow Bind Magic Book";
                RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
                relic.Image = data.icon;
                relic.rarity = Rarity.Common;
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } }
                };
                AssetDatabase.CreateAsset(relic, RelicPath);
                Save(relic);
            }
            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/Common_Relic.asset"), relic, 100);
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillName(data.skillID), data.skillName, "Shadow Bind");
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillDescription(data.skillID), data.description, "Bind nearby enemies affected by Darkness.");

            ShadowBindSkillVerification.Verify(data);
        }

        private static Sprite[] SliceRowSheet(string assetPath, string baseName, int count)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Texture2D tex = Require<Texture2D>(assetPath);
            if (tex.width != count * 64 || tex.height != 64)
            {
                throw new InvalidOperationException($"시트 크기 불일치({assetPath}): {tex.width}x{tex.height} != {count * 64}x64");
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();

            var rects = new SpriteRect[count];
            for (int i = 0; i < count; i++)
            {
                string name = $"{baseName}_{i:D2}";
                SpriteRect prev = existing.FirstOrDefault(r => r.name == name);
                rects[i] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(i * 64, 0, 64, 64),
                    alignment = SpriteAlignment.Custom,
                    pivot = PivotNormalized,
                    spriteID = prev != null ? prev.spriteID : GUID.Generate()
                };
            }

            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.name, StringComparer.Ordinal)
                .ToArray();
            if (sprites.Length != count)
            {
                throw new InvalidOperationException($"스프라이트 분할 실패({assetPath}): {sprites.Length} != {count}");
            }
            return sprites;
        }

        private static GameObject EnsurePrefab(string path, ShadowBindSkillData data, bool skill)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                if ((skill && existing.GetComponent<ShadowBindSkill>() == null) ||
                    (!skill && existing.GetComponent<ShadowBindVFX>() == null))
                    throw new InvalidOperationException("프리팹 경로 충돌: " + path);
                if (!skill)
                {
                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        SpriteRenderer frontRenderer = contents.GetComponent<SpriteRenderer>();
                        if (frontRenderer != null && data.appearFrontFrames != null && data.appearFrontFrames.Length > 0)
                        {
                            frontRenderer.sprite = data.appearFrontFrames[0];
                        }
                        ConfigureBackRenderer(contents, data);
                        PrefabUtility.SaveAsPrefabAsset(contents, path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                }
                return existing;
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject(skill ? "ShadowBindSkill" : "ShadowBindVFX");
                SceneManager.MoveGameObjectToScene(root, preview);
                if (skill) root.AddComponent<ShadowBindSkill>().skillData = data;
                else
                {
                    root.AddComponent<ShadowBindVFX>();
                    SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                    renderer.sprite = data.appearFrontFrames[0];
                    renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                    ConfigureBackRenderer(root, data);
                    root.SetActive(false);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void ConfigureBackRenderer(GameObject root, ShadowBindSkillData data)
        {
            Transform ground = root.transform.Find("Ground");
            if (ground == null)
            {
                ground = new GameObject("Ground").transform;
                ground.SetParent(root.transform, false);
            }
            SpriteRenderer renderer = ground.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = ground.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = data.appearBackFrames != null && data.appearBackFrames.Length > 0
                ? data.appearBackFrames[0]
                : data.groundSprite;
            renderer.sharedMaterial = root.GetComponent<SpriteRenderer>().sharedMaterial;
            renderer.enabled = false;
            SerializedObject serialized = new SerializedObject(root.GetComponent<ShadowBindVFX>());
            serialized.FindProperty("groundVisual").objectReferenceValue = renderer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddToPool(GachaPoolSO pool, ScriptableObject item, int weight)
        {
            if (pool.items.Any(entry => entry.item == item)) return;
            pool.items.Add(new GachaItemRate { item = item, weight = weight });
            Save(pool);
        }

        private static void Sync(string tableName, string key, string korean, string english)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(tableName);
            if (collection == null) return;
            foreach (StringTable table in collection.StringTables)
            {
                string locale = table.LocaleIdentifier.Code;
                if (locale != "ko" && locale != "en") continue;
                var entry = table.GetEntry(key);
                if (entry == null) table.AddEntry(key, locale == "ko" ? korean : english);
                else entry.Value = locale == "ko" ? korean : english;
                Save(table);
            }
            Save(collection.SharedData);
        }

        private static T Require<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path)
            ?? throw new MissingReferenceException("필수 에셋이 없습니다: " + path);

        private static void Save(Object asset) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }
    }
}

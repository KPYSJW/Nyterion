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
        public const string SheetPath = "Assets/Nytherion/Art/Skills/ShadowBind/ShadowBind_Sheet.png";
        public const string GroundPath = "Assets/Nytherion/Art/Skills/ShadowBind/ShadowBind_Ground.png";
        // 4프레임 안쪽 픽셀 중심 X=23.5와 37.5 사이를 7:7로 나누는 기준점입니다.
        public const float BindCenterX = 30.5f;
        private const string SkillPath = "Assets/Prefabs/Gameplay/Skills/ShadowBindSkill.prefab";
        private const string VisualPath = "Assets/Prefabs/Gameplay/Skills/ShadowBindVFX.prefab";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_ShadowBind.asset";

        static ShadowBindSkillSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool placement = File.Exists(Output + "/placement.request");
            bool center = File.Exists(Output + "/center.request");
            if (!center && !placement && !File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + (center ? "/center.request" : placement ? "/placement.request" : "/setup.request"));
            try
            {
                Apply();
                if (placement || center)
                {
                    ShadowBindSkillData data = Require<ShadowBindSkillData>(DataPath);
                    data.visualOffset = center ? new Vector2(0f, data.visualOffset.y) : new Vector2(0.1f, -0.1f);
                    Save(data);
                    ShadowBindSkillVerification.Verify(data);
                }
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/스킬/어둠의 속박 생성 및 검증")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Texture2D sheet = Require<Texture2D>(SheetPath);
            if (sheet.width != 320 || sheet.height != 112)
                throw new InvalidOperationException("속박 시트는 64×56 크기의 5열 2행이어야 합니다.");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(64, 56), 32f);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] rects = provider.GetSpriteRects();
            foreach (SpriteRect rect in rects)
            {
                // 4프레임 몸체의 실제 바닥(아래에서 4픽셀)을 모든 프레임의 지면 기준으로 유지합니다.
                rect.alignment = SpriteAlignment.Custom;
                rect.pivot = new Vector2(BindCenterX / 64f, 4f / 56f);
            }
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(Require<Texture2D>(SheetPath));
            if (frames.Length != 10) throw new InvalidOperationException("속박 프레임 10장이 필요합니다.");

            ShadowBindSkillData data = AssetDatabase.LoadAssetAtPath<ShadowBindSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ShadowBindSkillData>();
                data.skillID = "skill_shadow_bind";
                data.skillType = SkillType.ShadowBind;
                data.skillName = "어둠의 속박";
                data.description = "주변의 어둠 상태인 적들을 속박합니다.";
                data.skillLevel = 1;
                data.coolDown = 10f;
                data.manaCost = 20;
                data.damage = 0f;
                data.range = 6f;
                data.bindDuration = 2f;
                data.targetLayers = LayerMask.GetMask("Enemy");
                AssetDatabase.CreateAsset(data, DataPath);
            }
            data.frames = frames;
            data.nativeVisualSize = GetNativeVisualSize(frames[3]);
            data.groundSprite = ConfigureGround();
            data.icon = frames[3];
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
                relic.Image = frames[3];
                relic.rarity = Rarity.Common;
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } }
                };
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
            Save(relic);
            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/Common_Relic.asset"), relic, 100);
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillName(data.skillID), data.skillName, "Shadow Bind");
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillDescription(data.skillID), data.description, "Bind nearby enemies affected by Darkness.");
            ShadowBindSkillVerification.Verify(data);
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
                        ConfigureGroundRenderer(contents, data);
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
                    renderer.sprite = data.frames[0];
                    renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                    ConfigureGroundRenderer(root, data);
                    root.SetActive(false);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static Vector2 GetNativeVisualSize(Sprite frame)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(SheetPath));
                Rect rect = frame.rect;
                Color[] pixels = texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                int minX = (int)rect.width, minY = (int)rect.height, maxX = -1, maxY = -1;
                for (int y = 0; y < (int)rect.height; y++)
                    for (int x = 0; x < (int)rect.width; x++)
                        if (pixels[y * (int)rect.width + x].a > 0f)
                        {
                            minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y);
                            maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y);
                        }
                if (maxX < minX || maxY < minY) throw new InvalidOperationException("속박 유지 프레임이 비어 있습니다.");
                return new Vector2(maxX - minX + 1, maxY - minY + 1) / frame.pixelsPerUnit;
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Sprite ConfigureGround()
        {
            Texture2D texture = Require<Texture2D>(GroundPath);
            if (texture.width != 64 || texture.height != 64)
                throw new InvalidOperationException("속박 바닥 이미지는 64×64여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(GroundPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            // 시트의 바닥과 같은 지면을 사용하도록 단일 이미지의 투명 하단 12픽셀을 제외합니다.
            settings.spritePivot = new Vector2(BindCenterX / 64f, 12f / 64f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return Require<Sprite>(GroundPath);
        }

        private static void ConfigureGroundRenderer(GameObject root, ShadowBindSkillData data)
        {
            Transform ground = root.transform.Find("Ground");
            if (ground == null)
            {
                ground = new GameObject("Ground").transform;
                ground.SetParent(root.transform, false);
            }
            SpriteRenderer renderer = ground.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = ground.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = data.groundSprite;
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

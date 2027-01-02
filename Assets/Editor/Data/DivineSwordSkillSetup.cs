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
    public static class DivineSwordSkillSetup
    {
        public const string Output = "output/divine-sword";
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        public const string DataPath = Root + "Skill/DivineSword_Skill.asset";
        private const string Sheet = "Assets/Nytherion/Art/Skills/DivineSword/DivineSword_Sheet.png";
        private const string Flash = "Assets/Nytherion/Art/Skills/DivineSword/DivineSword_ImpactSheet.png";
        private const string Activation = "Assets/Nytherion/Art/Skills/DivineSword/DivineSword_Activation.png";
        private const string Halo = "Assets/Nytherion/Art/Skills/DivineSword/DivineSword_Halo.png";
        private const string Hit = "Assets/Nytherion/Art/Skills/DivineSword/DivineSword_Hit.png";
        private const string Icon = "Assets/Nytherion/Art/Skills/DivineSword/DivineSword_Icon.png";
        private const string RelicIcon = "Assets/Nytherion/Art/Relics/Sprites/SkillRelicS/Relic_DivineSword.png";
        private const string Prefab = "Assets/Prefabs/Gameplay/Skills/DivineSwordSkill.prefab";
        private const string Relic = Root + "Relics/SkillRelics/Relic_DivineSword.asset";

        static DivineSwordSkillSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool iconOnly = File.Exists(Output + "/icon.request");
            bool nameOnly = File.Exists(Output + "/name.request");
            bool relicIconOnly = File.Exists(Output + "/relic-icon.request");
            bool bookNamesOnly = File.Exists(Output + "/book-names.request");
            if (!iconOnly && !nameOnly && !relicIconOnly && !bookNamesOnly && !File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + (iconOnly ? "/icon.request" : nameOnly ? "/name.request" : relicIconOnly ? "/relic-icon.request" : bookNamesOnly ? "/book-names.request" : "/setup.request"));
            try
            {
                if (iconOnly)
                {
                    DivineSwordSkillData data = Require<DivineSwordSkillData>(DataPath);
                    if (data.icon == null) data.icon = ConfigureIcon();
                    Save(data);
                    File.WriteAllText(Output + "/icon.txt", "PASS: 신성검 스킬 아이콘 64×64 원본 이미지 연결 완료.");
                }
                else if (nameOnly) UpdateName();
                else if (bookNamesOnly)
                {
                    UpdateName();
                    RelicData rift = Require<RelicData>(Root + "Relics/SkillRelics/Relic_Rift.asset");
                    rift.koreanName = "균열 마법 책";
                    rift.englishName = "Rift Magic Book";
                    Save(rift);
                    Sync(LocalizationTables.Relics, LocalizationKeys.RelicName(rift.relicName), rift.koreanName, rift.englishName);
                    File.WriteAllText(Output + "/book-names.txt", "PASS: 균열 마법 책·신성검 마법 책 유물 이름과 번역 적용 완료.");
                }
                else if (relicIconOnly)
                {
                    RelicData relic = Require<RelicData>(Relic);
                    relic.Image = ConfigureRelicIcon();
                    Save(relic);
                    File.WriteAllText(Output + "/relic-icon.txt", "PASS: 신성검 획득 유물 아이콘 32×32 이미지 연결 완료.");
                }
                else Apply();
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        private static void UpdateName()
        {
            DivineSwordSkillData data = Require<DivineSwordSkillData>(DataPath);
            data.skillName = "신성검";
            Save(data);
            RelicData relic = Require<RelicData>(Relic);
            relic.koreanName = RelicDescriptionSetup.GetSkillRelicName(data);
            relic.englishName = "Divine Sword Magic Book";
            Save(relic);
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillName(data.skillID), data.skillName, "Divine Sword");
            Sync(LocalizationTables.Relics, LocalizationKeys.RelicName(relic.relicName), relic.koreanName, relic.englishName);
            File.WriteAllText(Output + "/name.txt", "PASS: 신성검 스킬·연결 유물 표시 이름 및 번역 연결 완료.");
        }

        [MenuItem("Tools/Nytherion/스킬/신성검 생성 및 검증")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory(Output);
            Texture2D sheet = Require<Texture2D>(Sheet);
            if (sheet.width != 416 || sheet.height != 224) throw new InvalidOperationException("성검 시트는 104×112 크기의 4열 2행이어야 합니다.");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(104, 112), 32f);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            ConfigureImporter(importer);
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] rects = provider.GetSpriteRects();
            foreach (SpriteRect rect in rects)
            {
                // 3프레임 검 끝의 픽셀 중심을 회전축으로 삼아 세 검이 한 점에 모입니다.
                rect.alignment = SpriteAlignment.Custom;
                rect.pivot = new Vector2(52.5f / 104f, 10.5f / 112f);
            }
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
            Texture2D flash = Require<Texture2D>(Flash);
            if (flash.width != 416 || flash.height != 112) throw new InvalidOperationException("타격 시트는 104×112 크기의 4열 1행이어야 합니다.");
            WeaponFireEffectAssets.SliceGrid(flash, new Vector2Int(104, 112), 32f);
            importer = (TextureImporter)AssetImporter.GetAtPath(Flash);
            ConfigureImporter(importer);
            provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            rects = provider.GetSpriteRects();
            foreach (SpriteRect rect in rects)
            {
                rect.alignment = SpriteAlignment.Custom;
                rect.pivot = new Vector2(52.5f / 104f, 12f / 112f);
            }
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();

            DivineSwordSkillData data = AssetDatabase.LoadAssetAtPath<DivineSwordSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<DivineSwordSkillData>();
                data.skillID = "skill_holy_sword";
                data.skillType = SkillType.HolySword;
                data.skillName = "신성검";
                data.description = "일정 시간 동안 화면 안의 적에게 주기적으로 성검을 떨어뜨립니다.";
                data.skillLevel = 1;
                data.coolDown = 5f;
                data.manaCost = 15;
                data.damage = 20f;
                data.targetLayers = LayerMask.GetMask("Enemy");
                AssetDatabase.CreateAsset(data, DataPath);
            }
            data.frames = WeaponFireEffectAssets.LoadFrames(Require<Texture2D>(Sheet));
            data.impactFrames = WeaponFireEffectAssets.LoadFrames(Require<Texture2D>(Flash));
            data.impactSprite = data.impactFrames[0];
            if (!data.HasValidHitFrames) { data.hitFps = 12f; data.hitVisualScale = 0.5f; }
            data.hitFrames = ConfigureCastSheet(Hit, new Vector2Int(64, 64), 6, 6, new Vector2(0.5f, 0.5f));
            data.impactBottomOffset = CalculateImpactBottom(data);
            data.sourceSpriteBounds = BakeEnemySourceBounds();
            if (!data.HasValidCastFrames)
            {
                data.duration = 20f;
                data.strikeInterval = 4f;
                data.targetRadius = 6f;
                data.activationFps = 12f;
                data.haloFps = 12f;
                data.activationScale = 1f;
                data.haloScale = 0.75f;
                data.haloHeight = 0.2f;
            }
            data.activationFrames = ConfigureCastSheet(Activation, new Vector2Int(64, 64), 5, 10, new Vector2(0.5f, 0.5f));
            data.haloFrames = ConfigureCastSheet(Halo, new Vector2Int(44, 50), 4, 8, new Vector2(0.5f, 35f / 50f));
            data.buffIcon = data.haloFrames[0];
            data.description = "일정 시간 동안 화면 안의 적에게 주기적으로 성검을 떨어뜨립니다.";
            if (data.icon == null) data.icon = ConfigureIcon();
            data.skillPrefab = EnsurePrefab(data);
            Save(data);
            SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(Relic);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Holy Sword";
                relic.koreanName = RelicDescriptionSetup.GetSkillRelicName(data);
                relic.englishName = "Divine Sword Magic Book";
                relic.description_KR = "지정한 위치에 성검을 떨어뜨리는 스킬을 얻는다.";
                relic.description_EN = "Grants a skill that drops holy swords at the chosen location.";
                relic.Image = ConfigureRelicIcon();
                relic.rarity = Rarity.Common;
                relic.effectModules = new List<RelicEffectModule>
                { new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } } };
                AssetDatabase.CreateAsset(relic, Relic);
            }
            RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
            relic.Image = ConfigureRelicIcon();
            Save(relic);
            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/Common_Relic.asset"), relic, 100);
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillName(data.skillID), data.skillName, "Divine Sword");
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillDescription(data.skillID), data.description,
                "Periodically drop holy swords on enemies in camera view for a duration.");
            Sync(LocalizationTables.UI, "ui.skill_tooltip.holy_sword_stats",
                "피해  {0}\n타격 반경  {1}\n지속시간  {2}초\n타격 간격  {3}초\n동시 대상  {4}명\n대상  카메라 화면 안의 적\n쿨타임  {5}초",
                "Damage  {0}\nImpact radius  {1}\nDuration  {2}s\nStrike interval  {3}s\nSimultaneous targets  {4}\nTargets  Enemies in camera view\nCooldown  {5}s");
            DivineSwordSkillVerification.Verify(data);
            UpdateName();
            Debug.Log("[DivineSwordSkillSetup] 신성검 에셋 연결 및 프레임·단일 타격 검증 완료.", data);
        }

        private static float CalculateImpactBottom(DivineSwordSkillData data)
        {
            // 착탄 기준은 가운데 검 끝입니다. 지면 아래로 퍼지는 섬광으로 검을 위로 올리지 않습니다.
            return MinimumPixelY(Sheet, data.frames[2], 0f);
        }

        private static DivineSwordSpriteBounds[] BakeEnemySourceBounds()
        {
            string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Characters/Enemies", "Assets/Prefabs/Debug" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path)
                    .GetComponentInChildren<Nytherion.GamePlay.Characters.Enemy.EnemyBase>(true) != null).ToArray();
            var result = new List<DivineSwordSpriteBounds>();
            foreach (string path in AssetDatabase.GetDependencies(prefabs, true).Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).OrderBy(path => path))
            {
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (sprites.Length == 0) continue;
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    texture.LoadImage(File.ReadAllBytes(path));
                    foreach (Sprite sprite in sprites)
                    {
                        // 원본이 최대 텍스처 크기에 의해 축소된 경우에도 가져온 스프라이트 좌표와 일치시킵니다.
                        float ratioX = texture.width / (float)sprite.texture.width;
                        float ratioY = texture.height / (float)sprite.texture.height;
                        Rect rect = sprite.rect;
                        int width = Mathf.RoundToInt(rect.width * ratioX), height = Mathf.RoundToInt(rect.height * ratioY);
                        Color[] pixels = texture.GetPixels(Mathf.RoundToInt(rect.x * ratioX), Mathf.RoundToInt(rect.y * ratioY), width, height);
                        int minX = width, minY = height, maxX = -1, maxY = -1;
                        for (int y = 0; y < height; y++)
                        for (int x = 0; x < width; x++)
                            if (pixels[y * width + x].a > 0f)
                            {
                                minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y);
                                maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y);
                            }
                        if (maxX < minX || maxY < minY) continue;
                        Vector3 minimum = new Vector3(minX / ratioX - sprite.pivot.x, minY / ratioY - sprite.pivot.y, 0f) / sprite.pixelsPerUnit;
                        Vector3 maximum = new Vector3((maxX + 1) / ratioX - sprite.pivot.x, (maxY + 1) / ratioY - sprite.pivot.y, 0f) / sprite.pixelsPerUnit;
                        result.Add(new DivineSwordSpriteBounds { sprite = sprite, bounds = new Bounds((minimum + maximum) * 0.5f, maximum - minimum) });
                    }
                }
                finally { Object.DestroyImmediate(texture); }
            }
            return result.OrderBy(entry => AssetDatabase.GetAssetPath(entry.sprite)).ThenBy(entry => entry.sprite.name).ToArray();
        }

        private static float MinimumPixelY(string path, Sprite frame, float angle)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(path));
                Rect rect = frame.rect;
                Color[] pixels = texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                float minimum = float.PositiveInfinity;
                Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
                for (int y = 0; y < (int)rect.height; y++)
                for (int x = 0; x < (int)rect.width; x++)
                {
                    if (pixels[y * (int)rect.width + x].a <= 0f) continue;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Vector3 point = new Vector3(x + corner % 2 - frame.pivot.x, y + corner / 2 - frame.pivot.y, 0f) / frame.pixelsPerUnit;
                        minimum = Mathf.Min(minimum, (rotation * point).y);
                    }
                }
                return minimum;
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Sprite[] ConfigureCastSheet(string path, Vector2Int cell, int columns, int count, Vector2 pivot)
        {
            Texture2D texture = Require<Texture2D>(path);
            if (texture.width != cell.x * columns || texture.height != cell.y * (count / columns))
                throw new InvalidOperationException("시전 이펙트 시트 크기를 확인해 주세요: " + path);
            WeaponFireEffectAssets.SliceGrid(texture, cell, 32f);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureImporter(importer);
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] rects = provider.GetSpriteRects();
            foreach (SpriteRect rect in rects) { rect.alignment = SpriteAlignment.Custom; rect.pivot = pivot; }
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(Require<Texture2D>(path));
            if (frames.Length != count) throw new InvalidOperationException("시전 이펙트 프레임 수를 확인해 주세요: " + path);
            return frames;
        }

        private static Sprite ConfigureRelicIcon()
        {
            Texture2D texture = Require<Texture2D>(RelicIcon);
            if (texture.width != 32 || texture.height != 32) throw new InvalidOperationException("신성검 유물 아이콘은 32×32여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(RelicIcon);
            ConfigureImporter(importer);
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
            return Require<Sprite>(RelicIcon);
        }

        private static Sprite ConfigureIcon()
        {
            Texture2D texture = Require<Texture2D>(Icon);
            if ((texture.width != 32 || texture.height != 32) && (texture.width != 64 || texture.height != 64))
                throw new InvalidOperationException("성검 아이콘은 32×32 또는 64×64여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Icon);
            ConfigureImporter(importer);
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
            return Require<Sprite>(Icon);
        }

        private static void ConfigureImporter(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        private static GameObject EnsurePrefab(DivineSwordSkillData data)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (existing != null)
            {
                if (existing.GetComponent<DivineSwordSkill>() == null || existing.GetComponent<DivineSwordSkill>().skillData != data)
                    throw new InvalidOperationException("성검 스킬 프리팹 참조를 확인해 주세요.");
                return existing;
            }
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("DivineSwordSkill");
                SceneManager.MoveGameObjectToScene(root, preview);
                root.AddComponent<DivineSwordSkill>().skillData = data;
                return PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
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

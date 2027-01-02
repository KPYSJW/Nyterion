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
    public static class ShieldBashSkillSetup
    {
        public const string Output = "output/shield-bash";
        public const string Art = "Assets/Nytherion/Art/Skills/ShieldBash/";
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        public const string DataPath = Root + "Skill/ShieldBash_Skill.asset";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Skills/ShieldBashSkill.prefab";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_ShieldBash.asset";
        private const string RelicIconPath = "Assets/Nytherion/Art/Relics/Sprites/SkillRelicS/Relic_ShieldBash.png";

        static ShieldBashSkillSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool relicOnly = File.Exists(Output + "/relic.request");
            if (!relicOnly && !File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + (relicOnly ? "/relic.request" : "/setup.request"));
            try
            {
                if (relicOnly)
                {
                    UpdateRelicPresentation(Require<RelicData>(RelicPath));
                    File.WriteAllText(Output + "/relic.txt", "PASS: 실드 배쉬 마법 책 이름·32×32 전용 유물 아이콘·번역 연결 완료.");
                }
                else Apply();
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/스킬/실드 배쉬 생성 및 검증")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Directory.CreateDirectory(Output);
            Sprite[] bash = Slice(Art + "ShieldBash_Light.png", new Vector2Int(72, 52), new Vector2(16f / 72f, 0.5f), 5);
            Sprite[] smoke = Slice(Art + "ShieldBash_Smoke.png", new Vector2Int(72, 52), new Vector2(12f / 72f, 9f / 52f), 5);
            Sprite[] shield = Slice(Art + "ShieldLifecycle_Sheet.png", new Vector2Int(40, 56), new Vector2(14f / 40f, 0.5f));
            ShieldBashSkillData data = AssetDatabase.LoadAssetAtPath<ShieldBashSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<ShieldBashSkillData>();
                data.skillID = "skill_shield_bash";
                data.skillType = SkillType.ShieldBash;
                data.skillName = "실드 배쉬";
                data.description = "실드를 앞세워 돌진하며 적을 밀쳐내고 피해를 줍니다.";
                data.skillLevel = 1;
                data.coolDown = 6f;
                data.manaCost = 15;
                data.damage = 25f;
                data.range = 2.5f;
                data.targetLayers = LayerMask.GetMask("Enemy", "FlyingBody");
                data.obstacleLayers = LayerMask.GetMask("Wall", "Obstacle", "map", "PlayerOnlyObstacle");
                AssetDatabase.CreateAsset(data, DataPath);
            }
            data.bashFrames = bash;
            data.smokeFrames = smoke;
            data.sourceOutlines = BakeOutlines();
            data.shieldFrames = shield;
            if (data.icon == null) data.icon = Require<Sprite>("Assets/Nytherion/Art/Skills/Icons/ShieldBash_Icon.png");
            data.skillPrefab = EnsurePrefab(data);
            Save(data);
            SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Shield Bash";
                relic.englishName = "Shield Bash Magic Book";
                relic.koreanName = "실드 배쉬 마법 책";
                relic.description_KR = "실드를 앞세워 적을 밀쳐내고 피해를 주는 돌진 스킬을 얻는다.";
                relic.description_EN = "Grants a shield bash skill that charges forward, pushing and damaging enemies.";
                relic.Image = shield[2];
                relic.rarity = Rarity.Common;
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } }
                };
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            RelicDescriptionSetup.GetSkillDescriptions(data, out relic.description_KR, out relic.description_EN);
            UpdateRelicPresentation(relic);
            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/Common_Relic.asset"), relic, 100);
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillName(data.skillID), data.skillName, "Shield Bash");
            Sync(LocalizationTables.Skills, LocalizationKeys.SkillDescription(data.skillID), data.description,
                "Charge forward with a shield, pushing and damaging enemies.");
            Sync(LocalizationTables.Relics, LocalizationKeys.RelicName(relic.relicName), relic.koreanName, relic.englishName);
            Sync(LocalizationTables.Relics, LocalizationKeys.RelicDescription(relic.relicName), relic.description_KR, relic.description_EN);
            ShieldBashSkillVerification.Verify(data);
        }

        private static Sprite[] Slice(string path, Vector2Int cell, Vector2 pivot, int count = 7)
        {
            Texture2D texture = Require<Texture2D>(path);
            if (texture.width != cell.x * count || texture.height != cell.y)
                throw new InvalidOperationException("실드 시트 크기가 올바르지 않습니다: " + path);
            WeaponFireEffectAssets.SliceGrid(texture, cell, 32f);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] rects = provider.GetSpriteRects();
            foreach (SpriteRect rect in rects) { rect.alignment = SpriteAlignment.Custom; rect.pivot = pivot; }
            provider.SetSpriteRects(rects);
            provider.Apply();
            importer.SaveAndReimport();
            return WeaponFireEffectAssets.LoadFrames(Require<Texture2D>(path));
        }

        private static ShieldBashSpriteOutline[] BakeOutlines()
        {
            string[] controllers = AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets/Nytherion/Art/Characters/Player/Animations" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            string[] paths = AssetDatabase.GetDependencies(controllers, true)
                .Concat(new[] { Art + "ShieldLifecycle_Sheet.png", Art + "ShieldBash_Smoke.png" })
                .Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).Distinct().OrderBy(path => path).ToArray();
            var result = new List<ShieldBashSpriteOutline>();
            foreach (string path in paths)
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    texture.LoadImage(File.ReadAllBytes(path));
                    foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                    {
                        // 원본 PNG와 임포트 해상도가 달라도 스프라이트 좌표로 환산합니다.
                        float ratioX = (float)texture.width / sprite.texture.width;
                        float ratioY = (float)texture.height / sprite.texture.height;
                        Rect rect = sprite.rect;
                        int width = Mathf.RoundToInt(rect.width * ratioX), height = Mathf.RoundToInt(rect.height * ratioY);
                        Color[] pixels = texture.GetPixels(Mathf.RoundToInt(rect.x * ratioX), Mathf.RoundToInt(rect.y * ratioY), width, height);
                        var corners = new HashSet<Vector2>();
                        for (int x = 0; x < width; x++)
                        {
                            int minY = height, maxY = -1;
                            for (int y = 0; y < height; y++)
                                if (pixels[y * width + x].a > 0f) { minY = Mathf.Min(minY, y); maxY = y; }
                            if (maxY < 0) continue;
                            for (int side = 0; side < 2; side++)
                                for (int edge = 0; edge < 2; edge++)
                                    corners.Add(new Vector2(((x + side) / ratioX - sprite.pivot.x) / sprite.pixelsPerUnit,
                                        ((edge == 0 ? minY : maxY + 1) / ratioY - sprite.pivot.y) / sprite.pixelsPerUnit));
                        }
                        if (corners.Count > 0)
                            result.Add(new ShieldBashSpriteOutline { sprite = sprite, points = ConvexHull(corners) });
                    }
                }
                finally { Object.DestroyImmediate(texture); }
            }
            return result.ToArray();
        }

        // 어떤 조준 각도에서도 실제 픽셀 최하단을 정확히 얻을 수 있는 최소 외곽입니다.
        private static Vector2[] ConvexHull(IEnumerable<Vector2> corners)
        {
            List<Vector2> sorted = corners.OrderBy(point => point.x).ThenBy(point => point.y).ToList();
            var hull = new List<Vector2>();
            foreach (Vector2 point in sorted)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            int lowerCount = hull.Count;
            for (int i = sorted.Count - 2; i >= 0; i--)
            {
                Vector2 point = sorted[i];
                while (hull.Count > lowerCount && Cross(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            hull.RemoveAt(hull.Count - 1);
            return hull.ToArray();
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 c) =>
            (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        private static GameObject EnsurePrefab(ShieldBashSkillData data)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
            {
                if (existing.GetComponent<ShieldBashSkill>() == null) throw new InvalidOperationException("프리팹 경로 충돌");
                return existing;
            }
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("ShieldBashSkill");
                SceneManager.MoveGameObjectToScene(root, preview);
                root.AddComponent<ShieldBashSkill>().skillData = data;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void AddToPool(GachaPoolSO pool, ScriptableObject item, int weight)
        {
            if (pool.items.Any(entry => entry.item == item)) return;
            pool.items.Add(new GachaItemRate { item = item, weight = weight });
            Save(pool);
        }

        private static void UpdateRelicPresentation(RelicData relic)
        {
            Texture2D texture = Require<Texture2D>(RelicIconPath);
            if (texture.width != 32 || texture.height != 32) throw new InvalidOperationException("실드 배쉬 유물 아이콘은 32×32여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(RelicIconPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            relic.Image = Require<Sprite>(RelicIconPath);
            relic.koreanName = "실드 배쉬 마법 책";
            relic.englishName = "Shield Bash Magic Book";
            Save(relic);
            Sync(LocalizationTables.Relics, LocalizationKeys.RelicName(relic.relicName), relic.koreanName, relic.englishName);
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

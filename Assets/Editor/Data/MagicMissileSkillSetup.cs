using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Combat;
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
    public static class MagicMissileSkillSetup
    {

        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        private const string DataPath = Root + "Skill/MagicMissile_Skill.asset";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_MagicMissile.asset";
        private const string SkillPath = "Assets/Prefabs/Gameplay/Skills/MagicMissileSkill.prefab";
        private const string ProjectilePath = "Assets/Prefabs/Gameplay/Skills/MagicMissileProjectile.prefab";
        private const string Sprites = "Assets/Nytherion/Art/Skills/Sprites/MagicMissile/MagicMissile_";
        private const string ProjectileSpritePath = "Assets/Nytherion/Art/Skills/Sprites/MagicMissile/MagicMissile_Star_Sheet.png";

        private const int ProjectileCellWidth = 56;
        private const int ProjectileCellHeight = 25;
        private const int ProjectileFrameCount = 12;
        private static readonly Vector2 ProjectilePivot = new Vector2(40.5f / 56f, 0.5f);
        private const float TargetProjectileFps = 16f;
        private const float TargetProjectileVisualScale = 1f;

        [MenuItem("Tools/Nytherion/MagicMissile/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            Sprite icon = ConfigureIcon("Assets/Nytherion/Art/Skills/Sprites/MagicMissile/MagicMissile_Icon.png");
            Sprite[] projectileFrames = ConfigureFrames(
                ProjectileSpritePath, ProjectileCellWidth, ProjectileCellHeight, ProjectileFrameCount, ProjectilePivot);
            Sprite[] hitFrames = ConfigureFrames(Sprites + "Hit.png", 64, 7);
            Sprite[] castFrames = ConfigureFrames(Sprites + "Cast.png", 64, 5);

            MagicMissileSkillData data = AssetDatabase.LoadAssetAtPath<MagicMissileSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<MagicMissileSkillData>();
                data.skillID = "skill_magicmissile";
                data.skillType = SkillType.MagicMissile;
                data.skillName = "매직 미사일";
                data.description = "적에게 피해를 주는 마법 투사체를 발사합니다.";
                data.skillLevel = 1;
                data.coolDown = 1f;
                data.manaCost = 10;
                data.damage = 10f;
                data.range = 12f;
                data.collisionLayers = LayerMask.GetMask("Enemy", "Wall", "Obstacle");
                data.projectileFrames = projectileFrames;
                data.projectileFps = TargetProjectileFps;
                data.projectileVisualScale = TargetProjectileVisualScale;
                data.hitFrames = hitFrames;
                data.icon = icon;
                AssetDatabase.CreateAsset(data, DataPath);
            }

            if (data.icon == null) data.icon = icon;
            if (data.projectileFrames == null || data.projectileFrames.Length == 0) data.projectileFrames = projectileFrames;
            if (data.castFrames == null || data.castFrames.Length == 0) data.castFrames = castFrames;

            GameObject projectile = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
            if (projectile == null) projectile = CreatePrefab(false, data, projectileFrames[0]);
            GameObject skill = AssetDatabase.LoadAssetAtPath<GameObject>(SkillPath);
            if (skill == null) skill = CreatePrefab(true, data, projectileFrames[0]);
            if (data.projectilePrefab == null) data.projectilePrefab = projectile.GetComponent<MagicMissileProjectile>();
            if (data.skillPrefab == null) data.skillPrefab = skill;
            Save(data);

            SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
            if (database.allSkills == null) database.allSkills = new List<SkillData>();
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of MagicMissile";
                relic.koreanName = "매직 미사일 마법 책";
                relic.englishName = "MagicMissile Magic Book";
                relic.description_KR = "매직 미사일 스킬을 얻는다.";
                relic.description_EN = "Grants the MagicMissile skill.";
                relic.Image = icon;
                relic.rarity = Rarity.Rare;
                relic.effectModules = new List<RelicEffectModule>
                { new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } } };
                RelicInfluencePolicy.Normalize(relic);
                AssetDatabase.CreateAsset(relic, RelicPath);
                Save(relic);
            }

            RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
            if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
            GachaPoolSO pool = Require<GachaPoolSO>(Root + $"Gacha/GachaPool/Relic/{relic.rarity}_Relic.asset");
            if (!pool.items.Any(entry => entry.item == relic))
            { pool.items.Add(new GachaItemRate { item = relic, weight = 100 }); Save(pool); }
            Debug.Log("[MagicMissileSkillSetup] 매직 미사일 스킬과 유물 연결 완료.", data);
        }

        [MenuItem("Tools/Nytherion/MagicMissile/Apply Star Projectile")]
        public static void ApplyStarProjectile()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Sprite[] projectileFrames = ConfigureFrames(
                ProjectileSpritePath, ProjectileCellWidth, ProjectileCellHeight, ProjectileFrameCount, ProjectilePivot);
            if (projectileFrames.Length != ProjectileFrameCount)
            {
                throw new InvalidOperationException($"매직 미사일 투사체 프레임 수 불일치: {projectileFrames.Length}");
            }

            MagicMissileSkillData data = Require<MagicMissileSkillData>(DataPath);
            var soData = new SerializedObject(data);
            SerializedProperty framesProp = soData.FindProperty("projectileFrames");
            framesProp.arraySize = projectileFrames.Length;
            for (int i = 0; i < projectileFrames.Length; i++)
            {
                framesProp.GetArrayElementAtIndex(i).objectReferenceValue = projectileFrames[i];
            }
            soData.FindProperty("projectileFps").floatValue = TargetProjectileFps;
            soData.FindProperty("projectileVisualScale").floatValue = TargetProjectileVisualScale;
            soData.ApplyModifiedPropertiesWithoutUndo();
            Save(data);

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ProjectilePath);
            try
            {
                SpiritsGuidanceTrail trail = prefabRoot.GetComponent<SpiritsGuidanceTrail>();
                if (trail != null)
                {
                    Object.DestroyImmediate(trail);
                }

                SpriteRenderer renderer = prefabRoot.GetComponent<SpriteRenderer>();
                if (renderer != null)
                {
                    renderer.sprite = projectileFrames[0];
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ProjectilePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[MagicMissileSkillSetup] 매직 미사일 별 투사체 적용 완료.");
        }

        private static Sprite[] ConfigureFrames(string path, int size, int count) =>
            ConfigureFrames(path, size, size, count, new Vector2(0.5f, 0.5f));

        private static Sprite[] ConfigureFrames(string path, int cellWidth, int cellHeight, int count, Vector2 pivot)
        {
            Texture2D sheet = Require<Texture2D>(path);
            if (sheet.width != cellWidth * count || sheet.height != cellHeight)
                throw new InvalidOperationException("스프라이트 시트 크기가 예상과 다릅니다: " + path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureImporter(importer, SpriteImportMode.Multiple, 32f);
            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] old = provider.GetSpriteRects();
            SpriteAlignment alignment = pivot == new Vector2(0.5f, 0.5f)
                ? SpriteAlignment.Center
                : SpriteAlignment.Custom;
            SpriteRect[] rects = Enumerable.Range(0, count).Select(i =>
            {
                string name = Path.GetFileNameWithoutExtension(path) + "_" + i;
                Rect rect = new Rect(i * cellWidth, 0, cellWidth, cellHeight);
                SpriteRect previous = old.FirstOrDefault(r => r.name == name) ?? old.FirstOrDefault(r => r.rect == rect);
                return new SpriteRect
                {
                    name = name,
                    rect = rect,
                    alignment = alignment,
                    pivot = pivot,
                    spriteID = previous != null ? previous.spriteID : GUID.Generate()
                };
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.rect.x).ToArray();
        }

        private static Sprite ConfigureIcon(string path)
        {
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new MissingReferenceException(path);
            ConfigureImporter(importer, SpriteImportMode.Single, 32f);
            importer.SaveAndReimport();
            return Require<Sprite>(path);
        }

        private static void ConfigureImporter(TextureImporter importer, SpriteImportMode mode, float ppu)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
        }

        private static GameObject CreatePrefab(bool skill, MagicMissileSkillData data, Sprite projectileSprite)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject(skill ? "MagicMissileSkill" : "MagicMissileProjectile");
                SceneManager.MoveGameObjectToScene(root, preview);
                if (skill) root.AddComponent<MagicMissileSkill>().skillData = data;
                else
                {
                    root.AddComponent<MagicMissileProjectile>();
                    SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                    renderer.sprite = projectileSprite;
                    renderer.sortingOrder = 10;
                    root.SetActive(false);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, skill ? SkillPath : ProjectilePath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static T Require<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path) ??
            throw new MissingReferenceException("필수 에셋이 없습니다: " + path);
        private static void Save(Object asset) { EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); }
    }
}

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
    /// <summary>균열 베기·지속·닫힘·타격 시트를 분할하고 에셋과 획득 경로를 연결합니다.</summary>
    public static class RiftSkillSetup
    {
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        public const string DataPath = Root + "Skill/Rift_Skill.asset";
        public const string SheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Cut_Sheet.png";
        public const string FieldSheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Loop_Sheet.png";
        public const string CloseSheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Close_Sheet.png";
        public const string HitSheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Hit2_Sheet.png";
        public const string HitPath = "Assets/Prefabs/Gameplay/Skills/RiftHitEffect.prefab";
        public const string SlashPath = "Assets/Prefabs/Gameplay/Skills/RiftSlash.prefab";
        public const string SkillPath = "Assets/Prefabs/Gameplay/Skills/RiftSkill.prefab";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_Rift.asset";
        private const string RelicIconPath = "Assets/Nytherion/Art/UI/Relics/RiftRelicIcon.png";

        public const int SlashFrameCount = 9;
        public const int FieldFrameCount = 16;
        public const int CloseFrameCount = 6;
        public const int HitFrameCount = 7;
        public const float SlashFramesPerSecond = 18f;
        public const float FieldFramesPerSecond = 12f;
        public const float CloseFramesPerSecond = 1000f / 60f;
        public const float HitFramesPerSecond = 18f;
        public const int SlashDamageFrame = 1;
        public const int SlashDamageEndFrame = 4;
        public const float HitVisualScale = 1f;
        // 기준 적 Monster_SwordsmanZombie_Melee(Idle_00: 23px / 16 PPU * 0.65 scale)의 실제 그림 긴 변(월드 단위)
        public const float ReferenceBodySize = 0.934375f;
        public static readonly Vector2 FixedSlashHitOffset = Vector2.zero;
        public static readonly Vector2 FixedSlashHitSize = new Vector2(1.2f, 2.9f);

        /// <summary>에셋·프레임·프리팹 연결 누락과 옛 frameHitRects 잔존만 검사합니다. 조절 가능한 값은 검사하지 않습니다.</summary>
        public static bool NeedsSetup(RiftSkillData data)
        {
            if (data == null) return true;
            if (!HasExpectedFrames(data.frames, SheetPath, SlashFrameCount)) return true;
            if (!HasExpectedFrames(data.fieldFrames, FieldSheetPath, FieldFrameCount)) return true;
            if (!HasExpectedFrames(data.closeFrames, CloseSheetPath, CloseFrameCount)) return true;
            if (data.hitEffectPrefab == null || !HasExpectedFrames(data.hitFrames, HitSheetPath, HitFrameCount)) return true;
            if (data.slashPrefab == null || data.skillPrefab == null) return true;
            if (data.frameHitRects != null && data.frameHitRects.Length > 0) return true;
            if (!PrefabSpriteMatches(SlashPath, data.frames[0]) || !PrefabSpriteMatches(HitPath, data.hitFrames[0])) return true;
            return false;
        }

        private static bool HasExpectedFrames(Sprite[] sprites, string texturePath, int expectedCount)
        {
            if (sprites == null || sprites.Length != expectedCount) return false;
            Texture2D expectedTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (expectedTexture == null) return false;
            return Array.TrueForAll(sprites, sprite => sprite != null && sprite.texture == expectedTexture);
        }

        private static bool PrefabSpriteMatches(string prefabPath, Sprite expectedSprite)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            SpriteRenderer renderer = prefab != null ? prefab.GetComponent<SpriteRenderer>() : null;
            return renderer != null && renderer.sprite == expectedSprite;
        }

        [MenuItem("Tools/Nytherion/Rift/Create Assets")]
        public static void CreateAssets() => CreateAssetsInternal(applyDefaultTunableValues: true);

        private static void CreateAssetsInternal(bool applyDefaultTunableValues)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory("output/rift");
            try
            {
                Sprite[] frames = ConfigureFrames(SheetPath, 96, 94, SlashFrameCount, 1, SlashFrameCount,
                    "Rift_Cut_", Vector2.one * 0.5f);
                Sprite[] fieldFrames = ConfigureFrames(FieldSheetPath, 96, 94, FieldFrameCount, 1, FieldFrameCount,
                    "Rift_Loop_", Vector2.one * 0.5f);
                Sprite[] closeFrames = ConfigureFrames(CloseSheetPath, 96, 94, CloseFrameCount, 1, CloseFrameCount,
                    "Rift_Close_", Vector2.one * 0.5f);
                Sprite[] hitFrames = ConfigureFrames(HitSheetPath, 48, 48, HitFrameCount, 1, HitFrameCount,
                    "Rift_Hit2_", Vector2.one * 0.5f);
                RiftSkillData data = AssetDatabase.LoadAssetAtPath<RiftSkillData>(DataPath);
                bool created = data == null;
                if (created)
                {
                    data = ScriptableObject.CreateInstance<RiftSkillData>();
                    data.skillID = "skill_rift";
                    data.skillType = SkillType.Rift;
                    data.skillName = "균열";
                    data.description = "지정한 지점을 갈라 지속 피해를 주는 균열을 남깁니다.";
                    data.skillLevel = 1;
                    data.coolDown = 10f;
                    data.manaCost = 28;
                    data.damage = 45f;
                    data.fieldDamage = 8f;
                    data.range = 8f;
                    data.targetLayers = LayerMask.GetMask("Enemy");
                    AssetDatabase.CreateAsset(data, DataPath);
                }
                data.frames = frames;
                data.frameHitRects = Array.Empty<Rect>();
                data.fieldFrames = fieldFrames;
                data.closeFrames = closeFrames;
                data.hitFrames = hitFrames;
                if (created || applyDefaultTunableValues)
                {
                    data.framesPerSecond = SlashFramesPerSecond;
                    data.damageFrame = SlashDamageFrame;
                    data.damageEndFrame = SlashDamageEndFrame;
                    data.hitOffset = FixedSlashHitOffset;
                    data.hitSize = FixedSlashHitSize;
                    data.fieldFramesPerSecond = FieldFramesPerSecond;
                    data.closeFramesPerSecond = CloseFramesPerSecond;
                    data.hitFramesPerSecond = HitFramesPerSecond;
                    data.hitVisualScale = HitVisualScale;
                    data.hitReferenceBodySize = ReferenceBodySize;
                }

                GameObject hitEffect = AssetDatabase.LoadAssetAtPath<GameObject>(HitPath);
                if (hitEffect == null) hitEffect = CreateHitPrefab(data);
                else UpdatePrefabSprite(HitPath, hitFrames[0]);
                data.hitEffectPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HitPath).GetComponent<RiftHitEffect>();
                if (data.description == "지정한 지점을 검기로 갈라 적에게 피해를 줍니다.")
                    data.description = "지정한 지점을 갈라 지속 피해를 주는 균열을 남깁니다.";
                if (data.icon == null)
                    data.icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Nytherion/Art/Skills/Icons/Rift_Icon.png");
                GameObject slash = AssetDatabase.LoadAssetAtPath<GameObject>(SlashPath);
                if (slash == null) slash = CreatePrefab(false, data);
                else UpdatePrefabSprite(SlashPath, frames[0]);
                data.slashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlashPath).GetComponent<RiftSlash>();
                GameObject skill = AssetDatabase.LoadAssetAtPath<GameObject>(SkillPath);
                if (skill == null) skill = CreatePrefab(true, data);
                data.skillPrefab = skill;
                Save(data);

                SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
                if (database.allSkills == null) database.allSkills = new List<SkillData>();
                if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }
                AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Skill/SkillGachaPool.asset"), data, 1);

                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
                if (relic == null)
                {
                    relic = ScriptableObject.CreateInstance<RelicData>();
                    relic.relicName = "Relic of Rift";
                    relic.koreanName = "균열 마법 책";
                    relic.englishName = "Rift Magic Book";
                    relic.description_KR = data.description;
                    relic.description_EN = "Leave a damaging rift at the selected point.";
                    relic.Image = ConfigureRelicIcon();
                    relic.rarity = Rarity.Common;
                    relic.effectModules = new List<RelicEffectModule>
                    {
                        new RelicEffectModule { effects = new List<RelicEffectBase> { new GrantSkillEffect { skillData = data } } }
                    };
                    AssetDatabase.CreateAsset(relic, RelicPath);
                }
                Sprite relicIcon = ConfigureRelicIcon();
                if (relic.Image != relicIcon)
                {
                    relic.Image = relicIcon;
                    Save(relic);
                }
                if (relic.description_KR == "지정한 지점을 검기로 갈라 적에게 피해를 줍니다.")
                {
                    relic.description_KR = data.description;
                    relic.description_EN = "Leave a damaging rift at the selected point.";
                    Save(relic);
                }
                RelicDatabaseSO relicDatabase = Require<RelicDatabaseSO>(Root + "Relics/RelicDatabase.asset");
                if (relicDatabase.allRelics == null) relicDatabase.allRelics = new List<RelicData>();
                if (!relicDatabase.allRelics.Contains(relic)) { relicDatabase.allRelics.Add(relic); Save(relicDatabase); }
                AddToPool(Require<GachaPoolSO>(Root + "Gacha/GachaPool/Relic/Common_Relic.asset"), relic, 100);
                Debug.Log("[RiftSkillSetup] 균열 베기 9·지속 16·닫힘 6·타격 7프레임 적용 완료.", data);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                throw;
            }
        }

        [MenuItem("Tools/Nytherion/Rift/Apply Relic Icon")]
        public static void ApplyRelicIcon()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            RelicData relic = Require<RelicData>(RelicPath);
            relic.Image = ConfigureRelicIcon();
            Save(relic);
            Debug.Log("[RiftSkillSetup] 균열 획득 유물 전용 아이콘 적용 완료.", relic);
        }

        private static void UpdatePrefabSprite(string prefabPath, Sprite sprite)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                if (renderer != null && renderer.sprite != sprite)
                {
                    renderer.sprite = sprite;
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Sprite ConfigureRelicIcon()
        {
            AssetDatabase.ImportAsset(RelicIconPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(RelicIconPath) as TextureImporter;
            if (importer == null) throw new MissingReferenceException("균열 유물 아이콘이 없습니다: " + RelicIconPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return Require<Sprite>(RelicIconPath);
        }

        private static Sprite[] ConfigureFrames(string path, int width, int height, int columns, int rows,
            int count, string prefix, Vector2 pivot)
        {
            Texture2D texture = Require<Texture2D>(path);
            if (texture.width != width * columns || texture.height != height * rows)
                throw new InvalidOperationException("균열 시트의 프레임 크기와 배치를 확인해 주세요: " + path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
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
            importer.SetTextureSettings(settings);
            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = Enumerable.Range(0, count).Select(index =>
            {
                string name = prefix + index.ToString("00");
                SpriteRect old = previous.FirstOrDefault(rect => rect.name == name);
                return new SpriteRect
                {
                    name = name,
                    rect = new Rect(index % columns * width, (rows - 1 - index / columns) * height, width, height),
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
                    spriteID = old != null ? old.spriteID : GUID.Generate()
                };
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
        }

        private static GameObject CreateHitPrefab(RiftSkillData data)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("RiftHitEffect");
                SceneManager.MoveGameObjectToScene(root, preview);
                root.AddComponent<RiftHitEffect>();
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = data.hitFrames[0];
                renderer.sortingOrder = Nytherion.GamePlay.Combat.WeaponVFXHelper.HitEffectSortingOrder;
                root.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, HitPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static GameObject CreatePrefab(bool isSkill, RiftSkillData data)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject(isSkill ? "RiftSkill" : "RiftSlash");
                SceneManager.MoveGameObjectToScene(root, preview);
                if (isSkill) root.AddComponent<RiftSkill>().skillData = data;
                else
                {
                    root.AddComponent<RiftSlash>();
                    SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                    renderer.sprite = data.frames[0];
                    renderer.sortingOrder = 20;
                    root.SetActive(false);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, isSkill ? SkillPath : SlashPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static T Require<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new MissingReferenceException("필수 에셋이 없습니다: " + path);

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

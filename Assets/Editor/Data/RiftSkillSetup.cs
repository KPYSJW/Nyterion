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
    /// <summary>원본 7프레임을 분할하고 균열 스킬의 에셋과 획득 경로를 연결합니다.</summary>
    [InitializeOnLoad]
    public static class RiftSkillSetup
    {
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        public const string DataPath = Root + "Skill/Rift_Skill.asset";
        public const string SheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Sheet.png";
        public const string FieldSheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Field_Sheet.png";
        public const string HitSheetPath = "Assets/Nytherion/Art/Skills/Rift/Rift_Hit_Sheet.png";
        public const string HitPath = "Assets/Prefabs/Gameplay/Skills/RiftHitEffect.prefab";
        public const string SlashPath = "Assets/Prefabs/Gameplay/Skills/RiftSlash.prefab";
        public const string SkillPath = "Assets/Prefabs/Gameplay/Skills/RiftSkill.prefab";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_Rift.asset";
        private const string RelicIconPath = "Assets/Nytherion/Art/UI/Relics/RiftRelicIcon.png";

        static RiftSkillSetup()
        {
            EditorApplication.delayCall += SetupIfMissing;
            EditorApplication.update += ProcessRequest;
        }

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists("output/rift/setup.request")) return;
            string request = File.ReadAllText("output/rift/setup.request").Trim();
            File.Delete("output/rift/setup.request");
            if (request == "relic-icon") { ApplyRelicIcon(); return; }
            CreateAssets();
        }

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += SetupIfMissing; return; }
            RiftSkillData data = AssetDatabase.LoadAssetAtPath<RiftSkillData>(DataPath);
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath) != null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(FieldSheetPath) != null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(HitSheetPath) != null &&
                (data == null || !data.HasValidFieldFrames || data.frameHitRects == null || data.frameHitRects.Length != 7 ||
                    data.hitEffectPrefab == null || data.hitFrames == null || data.hitFrames.Length != 8)) CreateAssets();
        }

        [MenuItem("Tools/Nytherion/Rift/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Directory.CreateDirectory("output/rift");
            try
            {
                Sprite[] frames = ConfigureSheet();
                Sprite[] fieldFrames = ConfigureFrames(FieldSheetPath, 64, 94, 8, 3, 24,
                    "Rift_Field_", new Vector2(0.5f, 47.5f / 94f));
                RiftSkillData data = AssetDatabase.LoadAssetAtPath<RiftSkillData>(DataPath);
                if (data == null)
                {
                    data = ScriptableObject.CreateInstance<RiftSkillData>();
                    data.skillID = "skill_rift";
                    data.skillType = SkillType.Rift;
                    data.skillName = "균열";
                    data.description = "지정한 지점을 갈라 지속 피해를 주는 균열을 남깁니다.";
                    data.skillLevel = 1;
                    data.coolDown = 6f;
                    data.manaCost = 25;
                    data.damage = 80f;
                    data.range = 8f;
                    data.targetLayers = LayerMask.GetMask("Enemy");
                    AssetDatabase.CreateAsset(data, DataPath);
                }
                data.frames = frames;
                data.fieldFrames = fieldFrames;
                data.frameHitRects = GetImageHitRects(frames);
                data.hitFrames = ConfigureFrames(HitSheetPath, 112, 108, 4, 2, 8, "Rift_Hit_", Vector2.one * 0.5f);
                GameObject hitEffect = AssetDatabase.LoadAssetAtPath<GameObject>(HitPath);
                if (hitEffect == null) hitEffect = CreateHitPrefab(data);
                data.hitEffectPrefab = hitEffect.GetComponent<RiftHitEffect>();
                if (data.description == "지정한 지점을 검기로 갈라 적에게 피해를 줍니다.")
                    data.description = "지정한 지점을 갈라 지속 피해를 주는 균열을 남깁니다.";
                data.icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Nytherion/Art/Skills/Icons/Rift_Icon.png");
                GameObject slash = AssetDatabase.LoadAssetAtPath<GameObject>(SlashPath);
                if (slash == null) slash = CreatePrefab(false, data);
                data.slashPrefab = slash.GetComponent<RiftSlash>();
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
                ValidateAssets();
                Debug.Log("[RiftSkillSetup] 검기 7프레임과 지속 균열 24프레임, 회전·주기 피해 검증 완료.", data);
            }
            catch (Exception exception)
            {
                File.WriteAllText("output/rift/validation.txt", "FAIL: " + exception);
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

        private static Rect[] GetImageHitRects(Sprite[] frames)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(SheetPath)))
                    throw new InvalidOperationException("검기 원본 이미지를 읽을 수 없습니다.");
                Color32[] pixels = texture.GetPixels32();
                return frames.Select(sprite =>
                {
                    Rect cell = sprite.rect;
                    int minX = (int)cell.width, minY = (int)cell.height, maxX = -1, maxY = -1;
                    for (int y = 0; y < (int)cell.height; y++)
                    for (int x = 0; x < (int)cell.width; x++)
                    {
                        if (pixels[((int)cell.y + y) * texture.width + (int)cell.x + x].a == 0) continue;
                        minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y);
                        maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y);
                    }
                    if (maxX < minX) throw new InvalidOperationException("검기에 빈 프레임이 있습니다.");
                    return new Rect((minX - sprite.pivot.x) / sprite.pixelsPerUnit,
                        (minY - sprite.pivot.y) / sprite.pixelsPerUnit,
                        (maxX - minX + 1f) / sprite.pixelsPerUnit, (maxY - minY + 1f) / sprite.pixelsPerUnit);
                }).ToArray();
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Sprite[] ConfigureSheet() => ConfigureFrames(SheetPath, 96, 80, 4, 2, 7,
            "Rift_", new Vector2(52.5f / 96f, 60f / 80f));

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
            // 검기는 실화상 상단, 지속 균열은 본체 중앙을 모든 프레임에서 같은 기준점으로 씁니다.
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

        [MenuItem("Tools/Nytherion/Rift/Validate Assets")]
        public static void ValidateAssets()
        {
            RiftSkillData data = Require<RiftSkillData>(DataPath);
            if (!data.HasValidFrames || !data.HasValidFieldFrames || data.slashPrefab == null || data.skillPrefab == null ||
                data.skillPrefab.GetComponent<RiftSkill>()?.skillData != data || data.targetLayers.value == 0)
                throw new InvalidOperationException("균열 애니메이션·프리팹·적 레이어 참조를 확인해 주세요.");
            Vector2 expectedPivot = new Vector2(52.5f, 60f);
            for (int i = 0; i < 7; i++)
            {
                if (Vector2.Distance(data.frames[i].pivot, expectedPivot) > 0.01f ||
                    data.frames[i].rect != new Rect(i % 4 * 96, (1 - i / 4) * 80, 96, 80))
                    throw new InvalidOperationException("균열 프레임 순서 또는 기준점이 일치하지 않습니다.");
            }
            for (int i = 0; i < 24; i++)
            {
                if (Vector2.Distance(data.fieldFrames[i].pivot, new Vector2(32f, 47.5f)) > 0.01f ||
                    data.fieldFrames[i].rect != new Rect(i % 8 * 64, (2 - i / 8) * 94, 64, 94))
                    throw new InvalidOperationException("지속 균열의 프레임 순서 또는 중앙 기준점이 일치하지 않습니다.");
            }
            Rect[] expectedHitRects = GetImageHitRects(data.frames);
            if (data.frameHitRects == null || !data.frameHitRects.SequenceEqual(expectedHitRects))
                throw new InvalidOperationException("검기의 프레임별 판정이 실제 이미지 크기와 다릅니다.");
            if (data.hitEffectPrefab == null || data.hitFrames == null || data.hitFrames.Length != 8)
                throw new InvalidOperationException("지속 균열 타격 이펙트 참조가 없습니다.");
            for (int i = 0; i < 8; i++)
            {
                if (data.hitFrames[i] == null || data.hitFrames[i].rect != new Rect(i % 4 * 112, (1 - i / 4) * 108, 112, 108))
                    throw new InvalidOperationException("타격 이펙트의 8프레임 배치가 다릅니다.");
            }
            foreach (Vector2 direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                Quaternion rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
                if (Vector2.Dot(rotation * Vector3.down, -direction) < 0.999f)
                    throw new InvalidOperationException("균열 아랫부분이 플레이어 방향을 향하지 않습니다.");
            }
            if (!Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset").allSkills.Contains(data) ||
                !Require<GachaPoolSO>(Root + "Gacha/GachaPool/Skill/SkillGachaPool.asset").items.Any(item => item.item == data))
                throw new InvalidOperationException("균열 스킬 획득 경로가 누락되었습니다.");
            Directory.CreateDirectory("output/rift");
            RiftSkillVerification.Verify(data);
            File.WriteAllText("output/rift/validation.txt", "PASS: Unity 컴파일, 검기 7프레임·지속 균열 24프레임 순서와 피벗, 직각 회전, 주기 피해·중복 방지·진입/이탈·종료·풀 재사용 검증.");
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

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
    [InitializeOnLoad]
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
            if (request == "validate") { ValidateAssets(); return; }
            if (request == "verify-non-overwrite") { VerifyNonOverwriteOnClone(); return; }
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
                AssetDatabase.LoadAssetAtPath<Texture2D>(CloseSheetPath) != null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(HitSheetPath) != null &&
                NeedsSetup(data)) CreateAssetsInternal(applyDefaultTunableValues: false);
        }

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

        private static void VerifyNonOverwriteOnClone()
        {
            Directory.CreateDirectory("output/rift");
            RiftSkillData source = Require<RiftSkillData>(DataPath);
            RiftSkillData clone = Object.Instantiate(source);
            try
            {
                clone.hitSize = new Vector2(2.5f, 4.0f);
                clone.hitOffset = new Vector2(0.25f, -0.15f);
                clone.framesPerSecond = 24f;
                clone.damageFrame = 2;
                clone.damageEndFrame = 5;
                clone.hitVisualScale = 1.35f;
                clone.hitReferenceBodySize = 1.2f;
                bool needs = NeedsSetup(clone);
                if (needs)
                {
                    File.WriteAllText("output/rift/non-overwrite-check.txt", "FAIL: 조절 값 변경 사본에서 NeedsSetup=true");
                    return;
                }
                ValidateAssets();
                File.WriteAllText("output/rift/non-overwrite-check.txt",
                    "PASS: hitSize 등 조절 값을 임시 변경한 사본에서 NeedsSetup=false 확인 (실제 Rift_Skill.asset 미수정)");
            }
            catch (Exception ex)
            {
                File.WriteAllText("output/rift/non-overwrite-check.txt", "FAIL: " + ex);
                throw;
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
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
                ValidateAssets();
                Debug.Log("[RiftSkillSetup] 균열 베기 9·지속 16·닫힘 6·타격 7프레임 적용 및 검증 완료.", data);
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

        [MenuItem("Tools/Nytherion/Rift/Validate Assets")]
        public static void ValidateAssets()
        {
            RiftSkillData data = Require<RiftSkillData>(DataPath);
            if (!data.HasValidFrames || !data.HasValidFieldFrames || !data.HasValidCloseFrames ||
                !data.HasValidHitFrames || data.slashPrefab == null || data.skillPrefab == null ||
                data.hitEffectPrefab == null ||
                data.skillPrefab.GetComponent<RiftSkill>()?.skillData != data || data.targetLayers.value == 0)
                throw new InvalidOperationException("균열 애니메이션·프리팹·적 레이어 참조를 확인해 주세요.");
            ValidateFrameStrip(data.frames, SlashFrameCount, 96, 94, new Vector2(48f, 47f), "베기");
            ValidateFrameStrip(data.fieldFrames, FieldFrameCount, 96, 94, new Vector2(48f, 47f), "지속 균열");
            ValidateFrameStrip(data.closeFrames, CloseFrameCount, 96, 94, new Vector2(48f, 47f), "닫힘");
            ValidateFrameStrip(data.hitFrames, HitFrameCount, 48, 48, new Vector2(24f, 24f), "타격 이펙트");
            if (data.frameHitRects != null && data.frameHitRects.Length > 0)
                throw new InvalidOperationException("베기 자동 판정(frameHitRects)이 비워지지 않았습니다.");
            Rect hitRect = data.GetHitRect(0);
            if (hitRect.size.x <= 0f || hitRect.size.y <= 0f)
                throw new InvalidOperationException("베기 판정 크기가 0 이하입니다.");
            if (data.framesPerSecond <= 0f || data.fieldFramesPerSecond <= 0f ||
                data.closeFramesPerSecond <= 0f || data.hitFramesPerSecond <= 0f)
                throw new InvalidOperationException("균열 애니메이션 프레임 속도가 0 이하입니다.");
            if (data.hitVisualScale <= 0f || data.hitReferenceBodySize <= 0f)
                throw new InvalidOperationException("타격 이펙트 배율 또는 기준 적 크기가 0 이하입니다.");
            if (!Mathf.Approximately(data.damage, 45f) || !Mathf.Approximately(data.fieldDamage, 8f) ||
                !Mathf.Approximately(data.fieldDuration, 4f) || !Mathf.Approximately(data.fieldTickInterval, 0.5f) ||
                !Mathf.Approximately(data.coolDown, 10f) || data.manaCost != 28 ||
                Vector2.Distance(data.fieldHitSize, new Vector2(1f, 93f / 32f)) > 0.0001f)
                throw new InvalidOperationException("유지해야 할 균열 피해량·주기·지속·쿨타임·마나·지속 판정 크기가 변경됐습니다.");
            SpriteRenderer slashRenderer = data.slashPrefab.GetComponent<SpriteRenderer>();
            if (slashRenderer == null || slashRenderer.sortingOrder != 20 || slashRenderer.sprite != data.frames[0])
                throw new InvalidOperationException("RiftSlash 프리팹의 기본 정렬 순서(20) 또는 시작 스프라이트가 일치하지 않습니다.");
            SpriteRenderer hitRenderer = data.hitEffectPrefab.GetComponent<SpriteRenderer>();
            if (hitRenderer == null || hitRenderer.sprite != data.hitFrames[0])
                throw new InvalidOperationException("RiftHitEffect 프리팹의 시작 스프라이트가 일치하지 않습니다.");
            if (NeedsSetup(data))
                throw new InvalidOperationException("적용 후에도 RiftSkillSetup 자동 실행 조건이 남아 있습니다.");
            if (!Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset").allSkills.Contains(data) ||
                !Require<GachaPoolSO>(Root + "Gacha/GachaPool/Skill/SkillGachaPool.asset").items.Any(item => item.item == data))
                throw new InvalidOperationException("균열 스킬 획득 경로가 누락되었습니다.");
            Directory.CreateDirectory("output/rift");
            RiftSkillVerification.Verify(data);
            File.WriteAllText("output/rift/validation.txt",
                "PASS: Unity 컴파일, 베기 9·지속 16·닫힘 6·타격 7프레임과 피벗, 고정 판정(0,0)/(1.2,2.9), 정렬 전환(20→-2), 닫힘 무피해·비활성화, 기준 적 타격 배율 1.0, 자동 재실행 방지 검증.");
        }

        private static void ValidateFrameStrip(Sprite[] sprites, int count, int width, int height, Vector2 pivot, string label)
        {
            if (sprites == null || sprites.Length != count)
                throw new InvalidOperationException($"{label} 프레임 수가 {count}장이 아닙니다.");
            for (int i = 0; i < count; i++)
            {
                if (sprites[i] == null || Vector2.Distance(sprites[i].pivot, pivot) > 0.01f ||
                    sprites[i].rect != new Rect(i * width, 0, width, height) ||
                    !Mathf.Approximately(sprites[i].pixelsPerUnit, 32f))
                    throw new InvalidOperationException($"{label} {i}번 프레임의 칸·피벗·PPU가 일치하지 않습니다.");
            }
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

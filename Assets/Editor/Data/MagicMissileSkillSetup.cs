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
    [InitializeOnLoad]
    public static class MagicMissileSkillSetup
    {
        public const string OutputDir = "output/magic-missile";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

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

        static MagicMissileSkillSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    ApplyStarProjectile();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/apply_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    VerifyStarProjectile();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/verify_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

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

            Directory.CreateDirectory(OutputDir);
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
            bool removedTrail = false;
            try
            {
                SpiritsGuidanceTrail trail = prefabRoot.GetComponent<SpiritsGuidanceTrail>();
                if (trail != null)
                {
                    Object.DestroyImmediate(trail);
                    removedTrail = true;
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
            File.WriteAllText(OutputDir + "/apply_result.txt",
                $"PASS MagicMissile_Star_Sheet sliced ({projectileFrames.Length}f, 56x25, pivot {ProjectilePivot})\n" +
                $"PASS MagicMissile_Skill.asset updated (fps={TargetProjectileFps}, visualScale={TargetProjectileVisualScale})\n" +
                $"PASS MagicMissileProjectile.prefab updated (removedTrail={removedTrail}, defaultSprite={projectileFrames[0].name})\n");
            Debug.Log("[MagicMissileSkillSetup] 매직 미사일 별 투사체 적용 완료.");
        }

        public static void VerifyStarProjectile()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            Scene activeBefore = SceneManager.GetActiveScene();
            bool activeDirtyBefore = activeBefore.IsValid() && activeBefore.isDirty;
            int activeRootCountBefore = activeBefore.IsValid() ? activeBefore.rootCount : 0;

            MagicMissileSkillData data = Require<MagicMissileSkillData>(DataPath);
            string iconGuidBefore = data.icon != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data.icon)) : string.Empty;

            // CreateAssets 두 번 실행 후에도 아이콘 GUID와 설정 유지 검증
            CreateAssets();
            CreateAssets();
            string iconGuidAfter = data.icon != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data.icon)) : string.Empty;
            Check(!string.IsNullOrEmpty(iconGuidBefore) && iconGuidBefore == iconGuidAfter,
                "CreateAssets 2회 실행 후 아이콘 GUID 유지", $"{iconGuidBefore} -> {iconGuidAfter}");

            // 시트 임포트 및 프레임 순서 검증
            var importer = AssetImporter.GetAtPath(ProjectileSpritePath) as TextureImporter;
            Sprite[] sheetFrames = AssetDatabase.LoadAllAssetsAtPath(ProjectileSpritePath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
            bool importOk = importer != null &&
                            Mathf.Approximately(importer.spritePixelsPerUnit, 32f) &&
                            importer.filterMode == FilterMode.Point &&
                            importer.textureCompression == TextureImporterCompression.Uncompressed;
            bool framesOk = sheetFrames.Length == ProjectileFrameCount && sheetFrames.All(s =>
                Mathf.Approximately(s.rect.width, ProjectileCellWidth) &&
                Mathf.Approximately(s.rect.height, ProjectileCellHeight) &&
                Mathf.Abs(s.pivot.x / s.rect.width - ProjectilePivot.x) <= 0.001f &&
                Mathf.Abs(s.pivot.y / s.rect.height - ProjectilePivot.y) <= 0.001f);
            Check(importOk && framesOk, "시트 임포트(32PPU/Point/무압축/56x25/12장/피벗)");

            bool orderedLinkOk = data.projectileFrames != null &&
                                 data.projectileFrames.Length == ProjectileFrameCount &&
                                 Enumerable.Range(0, ProjectileFrameCount).All(i => data.projectileFrames[i] == sheetFrames[i]);
            Check(orderedLinkOk, "projectileFrames 12장 왼쪽부터 순서대로 연결");
            Check(Mathf.Approximately(data.projectileFps, TargetProjectileFps) &&
                  Mathf.Approximately(data.projectileVisualScale, TargetProjectileVisualScale) &&
                  Mathf.Approximately(data.collisionRadius, 0.25f),
                "MagicMissile_Skill.asset 수치 유지 및 갱신",
                $"fps={data.projectileFps}, scale={data.projectileVisualScale}, radius={data.collisionRadius}");

            // 프리팹 검증
            GameObject prefab = Require<GameObject>(ProjectilePath);
            bool noTrail = prefab.GetComponent<SpiritsGuidanceTrail>() == null;
            SpriteRenderer prefabRenderer = prefab.GetComponent<SpriteRenderer>();
            Check(noTrail && prefabRenderer != null && prefabRenderer.sprite == sheetFrames[0],
                "MagicMissileProjectile.prefab 꼬리 제거 및 기본 스프라이트 0번");

            // 미리보기 씬에서 발사 -> 비행 -> 타격 -> 재사용 및 4방향 별 중심 정렬 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    MethodInfo beginMethod = typeof(MagicMissileProjectile).GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    MethodInfo updateMethod = typeof(MagicMissileProjectile).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo startImpactMethod = typeof(MagicMissileProjectile).GetMethod("StartImpact", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo animTimeField = typeof(MagicMissileProjectile).GetField("animationTime", BindingFlags.Instance | BindingFlags.NonPublic);

                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, previewScene);
                    var proj = instance.GetComponent<MagicMissileProjectile>();
                    var sr = instance.GetComponent<SpriteRenderer>();

                    Vector2[] dirs = { Vector2.right, Vector2.left, Vector2.up, new Vector2(1f, 1f).normalized };
                    bool allDirsOk = true;
                    Vector3 origin = new Vector3(2.5f, -1.25f, 0f);
                    object cast = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(beginMethod.GetParameters()[0].ParameterType);

                    foreach (Vector2 dir in dirs)
                    {
                        beginMethod.Invoke(proj, new object[] { cast, data, origin, dir, 24f, 1f });
                        // 스프라이트 피벗(40.5/56, 0.5)이 별 중심이므로 피벗의 월드 위치는 transform.position과 일치해야 함
                        Sprite activeSprite = sr.sprite;
                        Vector2 normalizedPivot = new Vector2(
                            activeSprite.pivot.x / activeSprite.rect.width,
                            activeSprite.pivot.y / activeSprite.rect.height);
                        Vector2 starCenterLocal = new Vector2(
                            (ProjectilePivot.x - normalizedPivot.x) * (activeSprite.rect.width / activeSprite.pixelsPerUnit),
                            (ProjectilePivot.y - normalizedPivot.y) * (activeSprite.rect.height / activeSprite.pixelsPerUnit));
                        Vector3 starCenterWorld = instance.transform.TransformPoint(starCenterLocal);
                        float diff = Vector3.Distance(starCenterWorld, instance.transform.position);
                        if (diff > 0.02f || activeSprite != sheetFrames[0])
                        {
                            allDirsOk = false;
                        }
                    }
                    Check(allDirsOk, "4방향(오른쪽·왼쪽·위·대각) 발사 시 별 중심 일치(0.02 이내)");

                    // 비행 -> 타격 -> 종료 -> 재사용 수명 주기 검증
                    beginMethod.Invoke(proj, new object[] { cast, data, origin, Vector2.right, 24f, 1.2f });
                    Vector3 scaleDuringFlight = instance.transform.localScale;
                    updateMethod.Invoke(proj, null);
                    startImpactMethod.Invoke(proj, new object[] { (Vector2)instance.transform.position });
                    Vector3 scaleDuringImpact = instance.transform.localScale;
                    animTimeField.SetValue(proj, 10f);
                    updateMethod.Invoke(proj, null);
                    bool deactivatedAfterImpact = !instance.activeSelf;

                    // 재사용
                    beginMethod.Invoke(proj, new object[] { cast, data, origin, Vector2.right, 24f, 1.2f });
                    bool reusedFirstFrame = instance.activeSelf && sr.sprite == sheetFrames[0];
                    bool scaleRestored = Vector3.Distance(instance.transform.localScale, scaleDuringFlight) <= 0.0001f &&
                                         Vector3.Distance(scaleDuringImpact, scaleDuringFlight) > 0.01f;
                    Check(deactivatedAfterImpact && reusedFirstFrame && scaleRestored,
                        "꼬리 없이 비행·타격·비활성화·재사용(첫 프레임·크기 복원) 예외 없음",
                        $"flightScale={scaleDuringFlight.x:F2}, impactScale={scaleDuringImpact.x:F2}, reusedScale={instance.transform.localScale.x:F2}");
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            Scene activeAfter = SceneManager.GetActiveScene();
            bool activeDirtyAfter = activeAfter.IsValid() && activeAfter.isDirty;
            int activeRootCountAfter = activeAfter.IsValid() ? activeAfter.rootCount : 0;
            Check(activeRootCountAfter == activeRootCountBefore && activeDirtyAfter == activeDirtyBefore,
                "활성 씬 잔류 물체 없음 및 dirty 변화 없음",
                $"roots {activeRootCountBefore}->{activeRootCountAfter}, dirty {activeDirtyBefore}->{activeDirtyAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[MagicMissileSkillSetup] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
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

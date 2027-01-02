using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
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
    public static class IceShotSkillSetup
    {
        public const string OutputDir = "output/ice-shot";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/";
        private const string DataPath = Root + "Skill/IceShot_Skill.asset";
        private const string RelicPath = Root + "Relics/SkillRelics/Relic_IceShot.asset";
        private const string SkillPath = "Assets/Prefabs/Gameplay/Skills/IceShotSkill.prefab";
        private const string ProjectilePath = "Assets/Prefabs/Gameplay/Skills/IceShotProjectile.prefab";
        private const string IciclePrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/IcicleProj.prefab";
        private const string Sprites = "Assets/Nytherion/Art/Skills/Sprites/IceShot/IceShot_";
        private const string ChunkSheetPath = "Assets/Nytherion/Art/Skills/Sprites/IceShot/IceShot_Chunk_Sheet.png";
        private const string IcicleTrailTexturePath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Icicle/IcicleTrail.png";

        private const int ChunkCellWidth = 56;
        private const int ChunkCellHeight = 25;
        private const int ChunkFrameCount = 12;
        private static readonly Vector2 ChunkPivot = new Vector2(40.5f / 56f, 0.5f);
        private const float TargetProjectileFps = 16f;
        private const float TargetVisualScale = 1f;

        static IceShotSkillSetup()
        {
            EditorApplication.update += ProcessBridgeRequests;
            EditorApplication.delayCall += SetupIfMissing;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += SetupIfMissing;
            };
        }

        private static void ProcessBridgeRequests()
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
                    ApplyChunkProjectile();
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
                    VerifyChunkProjectile();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/verify_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

        private static void SetupIfMissing()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += SetupIfMissing; return; }
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                AssetDatabase.LoadAssetAtPath<IceShotSkillData>(DataPath) == null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(ChunkSheetPath) != null)
                CreateAssets();
            IceShotSkillData data = AssetDatabase.LoadAssetAtPath<IceShotSkillData>(DataPath);
            if (!EditorApplication.isPlayingOrWillChangePlaymode && data != null &&
                (data.hitFrames == null || data.hitFrames.Length == 0 || data.hitFrames.Any(frame => frame == null)) &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(Sprites + "Hit.png") != null)
                UpdateHitAnimation();
            if (!EditorApplication.isPlayingOrWillChangePlaymode && data != null &&
                (data.castFrames == null || data.castFrames.Length != 5 || data.castFrames.Any(frame => frame == null)) &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(Sprites + "Cast.png") != null)
                UpdateCastAnimation();
        }

        [MenuItem("Tools/Nytherion/IceShot/Update Hit Animation")]
        public static void UpdateHitAnimation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            IceShotSkillData data = Require<IceShotSkillData>(DataPath);
            data.hitFrames = ConfigureHitFrames();
            Save(data);
            Debug.Log("[IceShotSkillSetup] 타격 이펙트 3프레임 연결 완료.", data);
        }

        [MenuItem("Tools/Nytherion/IceShot/Update Cast Animation")]
        public static void UpdateCastAnimation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            IceShotSkillData data = Require<IceShotSkillData>(DataPath);
            data.castFrames = ConfigureCastFrames();
            Save(data);
            Debug.Log("[IceShotSkillSetup] 시전 이펙트 5프레임 연결 완료.", data);
        }

        [MenuItem("Tools/Nytherion/IceShot/Create Assets")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Sprite[] projectileFrames = ConfigureFrames(
                ChunkSheetPath, ChunkCellWidth, ChunkCellHeight, ChunkFrameCount, ChunkPivot);
            Sprite icon = ConfigureIcon("Assets/Nytherion/Art/Skills/Sprites/IceShot/IceShot_Icon.png");
            IceShotSkillData data = AssetDatabase.LoadAssetAtPath<IceShotSkillData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<IceShotSkillData>();
                data.skillID = "skill_ice_shot";
                data.skillType = SkillType.IceShot;
                data.skillName = "아이스샷";
                data.description = "적에게 피해를 주고 빙결을 부여하는 얼음 투사체를 발사합니다.";
                data.skillLevel = 1;
                data.coolDown = 1f;
                data.manaCost = 10;
                data.damage = 10f;
                data.range = 12f;
                data.collisionLayers = LayerMask.GetMask("Enemy", "Wall", "Obstacle");
                data.icon = icon;
                data.projectileFrames = projectileFrames;
                data.projectileFps = TargetProjectileFps;
                data.visualScale = TargetVisualScale;
                AssetDatabase.CreateAsset(data, DataPath);
            }
            if (data.icon == null) data.icon = icon;
            if (data.projectileFrames == null || data.projectileFrames.Length == 0 || data.projectileFrames.Any(f => f == null))
                data.projectileFrames = projectileFrames;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(Sprites + "Hit.png") != null &&
                (data.hitFrames == null || data.hitFrames.Length == 0 || data.hitFrames.Any(frame => frame == null)))
                data.hitFrames = ConfigureHitFrames();
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(Sprites + "Cast.png") != null &&
                (data.castFrames == null || data.castFrames.Length != 5 || data.castFrames.Any(frame => frame == null)))
                data.castFrames = ConfigureCastFrames();
            GameObject projectile = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
            if (projectile == null) projectile = CreatePrefab(false, data);
            if (data.projectilePrefab == null) data.projectilePrefab = projectile.GetComponent<IceShotProjectile>();
            GameObject skill = AssetDatabase.LoadAssetAtPath<GameObject>(SkillPath);
            if (skill == null) skill = CreatePrefab(true, data);
            if (data.skillPrefab == null) data.skillPrefab = skill;
            Save(data);
            SkillDatabaseSO database = Require<SkillDatabaseSO>(Root + "Skill/SkillDatabaseSO.asset");
            if (!database.allSkills.Contains(data)) { database.allSkills.Add(data); Save(database); }

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Relic of Ice Shot";
                relic.koreanName = "아이스샷 마법 책";
                relic.englishName = "Ice Shot Magic Book";
                relic.description_KR = "적에게 피해와 빙결을 주는 아이스샷 스킬을 얻는다.";
                relic.description_EN = "Grants an ice shot skill that damages and chills enemies.";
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
            Debug.Log("[IceShotSkillSetup] 아이스샷 스킬과 유물 연결 완료.", data);
        }

        [MenuItem("Tools/Nytherion/IceShot/Apply Chunk Projectile")]
        public static void ApplyChunkProjectile()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            Sprite[] frames = ConfigureFrames(
                ChunkSheetPath, ChunkCellWidth, ChunkCellHeight, ChunkFrameCount, ChunkPivot);
            if (frames.Length != ChunkFrameCount)
            {
                throw new InvalidOperationException($"아이스샷 투사체 프레임 수 불일치: {frames.Length}");
            }

            IceShotSkillData data = Require<IceShotSkillData>(DataPath);
            var soData = new SerializedObject(data);
            SerializedProperty framesProp = soData.FindProperty("projectileFrames");
            framesProp.arraySize = frames.Length;
            for (int i = 0; i < frames.Length; i++)
            {
                framesProp.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
            }
            soData.FindProperty("projectileFps").floatValue = TargetProjectileFps;
            soData.FindProperty("visualScale").floatValue = TargetVisualScale;
            soData.ApplyModifiedPropertiesWithoutUndo();
            Save(data);

            Texture2D trailTex = Require<Texture2D>(IcicleTrailTexturePath);
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ProjectilePath);
            try
            {
                SpriteRenderer renderer = prefabRoot.GetComponent<SpriteRenderer>();
                if (renderer != null)
                {
                    renderer.sprite = frames[0];
                }

                IceShotProjectile proj = prefabRoot.GetComponent<IceShotProjectile>();
                if (proj != null)
                {
                    AssignTrailDefaults(proj, trailTex);
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ProjectilePath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            AssetDatabase.SaveAssets();
            File.WriteAllText(OutputDir + "/apply_result.txt",
                $"PASS IceShot_Chunk_Sheet sliced ({frames.Length}f, 56x25, pivot {ChunkPivot})\n" +
                $"PASS IceShot_Skill.asset updated (fps={TargetProjectileFps}, visualScale={TargetVisualScale})\n" +
                $"PASS IceShotProjectile.prefab updated (sprite={frames[0].name}, trail={trailTex.name})\n");
            Debug.Log("[IceShotSkillSetup] 아이스샷 얼음덩어리 투사체 및 서리 꼬리 적용 완료.");
        }

        public static void VerifyChunkProjectile()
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

            IceShotSkillData data = Require<IceShotSkillData>(DataPath);
            string iconGuidBefore = data.icon != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data.icon)) : string.Empty;

            // CreateAssets 2회 실행 후에도 아이콘 GUID와 새 프레임 유지 확인
            CreateAssets();
            CreateAssets();
            string iconGuidAfter = data.icon != null ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(data.icon)) : string.Empty;
            Check(!string.IsNullOrEmpty(iconGuidBefore) && iconGuidBefore == iconGuidAfter,
                "CreateAssets 2회 실행 후 아이콘 GUID 유지", $"{iconGuidBefore} -> {iconGuidAfter}");

            // 시트 임포트 및 프레임 순서 검증
            var importer = AssetImporter.GetAtPath(ChunkSheetPath) as TextureImporter;
            Sprite[] sheetFrames = AssetDatabase.LoadAllAssetsAtPath(ChunkSheetPath)
                .OfType<Sprite>()
                .OrderBy(s => s.rect.x)
                .ToArray();
            bool importOk = importer != null &&
                            Mathf.Approximately(importer.spritePixelsPerUnit, 32f) &&
                            importer.filterMode == FilterMode.Point &&
                            importer.textureCompression == TextureImporterCompression.Uncompressed;
            bool framesOk = sheetFrames.Length == ChunkFrameCount && sheetFrames.All(s =>
                Mathf.Approximately(s.rect.width, ChunkCellWidth) &&
                Mathf.Approximately(s.rect.height, ChunkCellHeight) &&
                Mathf.Abs(s.pivot.x / s.rect.width - ChunkPivot.x) <= 0.001f &&
                Mathf.Abs(s.pivot.y / s.rect.height - ChunkPivot.y) <= 0.001f);
            Check(importOk && framesOk, "시트 임포트(32PPU/Point/무압축/56x25/12장/피벗)");

            bool orderedOk = data.projectileFrames != null &&
                             data.projectileFrames.Length == ChunkFrameCount &&
                             Enumerable.Range(0, ChunkFrameCount).All(i => data.projectileFrames[i] == sheetFrames[i]);
            Check(orderedOk, "projectileFrames 12장 왼쪽부터 순서대로 연결");
            Check(Mathf.Approximately(data.projectileFps, TargetProjectileFps) &&
                  Mathf.Approximately(data.visualScale, TargetVisualScale) &&
                  Mathf.Approximately(data.collisionRadius, 0.25f),
                "IceShot_Skill.asset 수치 확인",
                $"fps={data.projectileFps}, visualScale={data.visualScale}, radius={data.collisionRadius}");

            // 미리보기 씬 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    // 1. 고드름 무기(IcicleProj) 입자 시스템 전후 동일성 검증
                    GameObject iciclePrefab = Require<GameObject>(IciclePrefabPath);
                    GameObject icicleInstance = (GameObject)PrefabUtility.InstantiatePrefab(iciclePrefab, previewScene);
                    var icicleProj = icicleInstance.GetComponent<IcicleProj>();
                    var icicleSr = icicleInstance.GetComponent<SpriteRenderer>();
                    MethodInfo icicleAwake = typeof(IcicleProj).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
                    icicleAwake?.Invoke(icicleProj, null);

                    Transform icicleTrailTr = icicleInstance.transform.Find("IcicleTrail");
                    ParticleSystem iciclePs = icicleTrailTr != null ? icicleTrailTr.GetComponent<ParticleSystem>() : null;
                    ParticleSystemRenderer iciclePsr = icicleTrailTr != null ? icicleTrailTr.GetComponent<ParticleSystemRenderer>() : null;
                    bool icicleOk = iciclePs != null && iciclePsr != null &&
                                    iciclePs.main.loop &&
                                    !iciclePs.main.playOnAwake &&
                                    iciclePs.main.simulationSpace == ParticleSystemSimulationSpace.World &&
                                    Mathf.Abs(iciclePs.main.startLifetime.constantMin - 0.32f * 0.75f) <= 0.001f &&
                                    Mathf.Abs(iciclePs.main.startLifetime.constantMax - 0.32f * 1.15f) <= 0.001f &&
                                    Mathf.Abs(iciclePs.main.startSpeed.constantMin - 0.18f * 0.6f) <= 0.001f &&
                                    Mathf.Abs(iciclePs.main.startSpeed.constantMax - 0.18f) <= 0.001f &&
                                    Mathf.Abs(iciclePs.main.startSize.constant - 0.9f) <= 0.001f &&
                                    iciclePs.main.maxParticles == 64 &&
                                    Mathf.Approximately(iciclePs.emission.rateOverTime.constant, 0f) &&
                                    Mathf.Abs(iciclePs.emission.rateOverDistance.constant - 2.5f) <= 0.001f &&
                                    iciclePs.shape.enabled &&
                                    iciclePs.shape.shapeType == ParticleSystemShapeType.Circle &&
                                    Mathf.Abs(iciclePs.shape.radius - 0.08f) <= 0.001f &&
                                    iciclePs.colorOverLifetime.enabled &&
                                    iciclePs.textureSheetAnimation.enabled &&
                                    iciclePs.textureSheetAnimation.numTilesX == 4 &&
                                    iciclePs.textureSheetAnimation.numTilesY == 1 &&
                                    Vector3.Distance(icicleTrailTr.localPosition, new Vector3(-0.3f, 0f, 0f)) <= 0.001f &&
                                    iciclePsr.sortingLayerID == icicleSr.sortingLayerID &&
                                    iciclePsr.sortingOrder == icicleSr.sortingOrder - 1 &&
                                    iciclePsr.sharedMaterial != null &&
                                    iciclePsr.sharedMaterial.mainTexture != null;
                    Check(icicleOk, "고드름 무기(IcicleProj) 입자 설정 및 정렬 전후 일치");

                    // 고드름 파괴 시 런타임 재질 정리 확인
                    Material icicleMat = iciclePsr != null ? iciclePsr.sharedMaterial : null;
                    MethodInfo icicleDestroy = typeof(IcicleProj).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
                    icicleDestroy?.Invoke(icicleProj, null);
                    Check(icicleMat == null, "고드름 무기 파괴 시 런타임 재질 정리");

                    // 2. 아이스샷 검증
                    GameObject iceShotPrefab = Require<GameObject>(ProjectilePath);
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(iceShotPrefab, previewScene);
                    var proj = instance.GetComponent<IceShotProjectile>();
                    var sr = instance.GetComponent<SpriteRenderer>();

                    MethodInfo beginMethod = typeof(IceShotProjectile).GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    MethodInfo updateMethod = typeof(IceShotProjectile).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo startImpactMethod = typeof(IceShotProjectile).GetMethod("StartImpact", BindingFlags.Instance | BindingFlags.NonPublic);
                    MethodInfo onDestroyMethod = typeof(IceShotProjectile).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo hitTimeField = typeof(IceShotProjectile).GetField("hitTime", BindingFlags.Instance | BindingFlags.NonPublic);
                    FieldInfo trailField = typeof(IceShotProjectile).GetField("frostTrail", BindingFlags.Instance | BindingFlags.NonPublic);

                    object cast = FormatterServices.GetUninitializedObject(beginMethod.GetParameters()[0].ParameterType);

                    // 4방향 덩어리 중심 정렬 검증
                    Vector2[] dirs = { Vector2.right, Vector2.left, Vector2.up, new Vector2(1f, 1f).normalized };
                    bool allDirsOk = true;
                    Vector3 origin = new Vector3(1.5f, -0.75f, 0f);
                    foreach (Vector2 dir in dirs)
                    {
                        beginMethod.Invoke(proj, new object[] { cast, data, origin, dir, 24f, 1f, false, 180f, 0f });
                        Sprite activeSprite = sr.sprite;
                        Vector2 normPivot = new Vector2(
                            activeSprite.pivot.x / activeSprite.rect.width,
                            activeSprite.pivot.y / activeSprite.rect.height);
                        Vector2 centerLocal = new Vector2(
                            (ChunkPivot.x - normPivot.x) * (activeSprite.rect.width / activeSprite.pixelsPerUnit),
                            (ChunkPivot.y - normPivot.y) * (activeSprite.rect.height / activeSprite.pixelsPerUnit));
                        Vector3 centerWorld = instance.transform.TransformPoint(centerLocal);
                        if (Vector3.Distance(centerWorld, instance.transform.position) > 0.02f || activeSprite != sheetFrames[0])
                        {
                            allDirsOk = false;
                        }
                    }
                    Check(allDirsOk, "4방향(오른쪽·왼쪽·위·대각) 발사 시 얼음덩어리 중심 일치(0.02 이내)");

                    // 비행 중 입자 생성, 정렬, 적중 후 방출 정지 및 남은 입자 유지 -> 소멸 후 비활성화, 먼 곳 재사용 검증
                    beginMethod.Invoke(proj, new object[] { cast, data, Vector3.zero, Vector2.right, 24f, 1.25f, false, 180f, 0f });
                    Vector3 flightScale = instance.transform.localScale;
                    Quaternion flightRot = instance.transform.rotation;

                    var frostTrail = (FrostParticleTrail)trailField.GetValue(proj);
                    ParticleSystem ps = frostTrail.ParticleSystem;
                    ParticleSystemRenderer psr = ps != null ? ps.GetComponent<ParticleSystemRenderer>() : null;
                    bool sortingOk = psr != null && psr.sortingLayerID == sr.sortingLayerID && psr.sortingOrder == sr.sortingOrder - 1;
                    Check(sortingOk, "아이스샷 서리 꼬리 정렬(투사체-1)",
                        psr != null ? $"trail={psr.sortingOrder}, proj={sr.sortingOrder}" : "null");

                    // 비행 시뮬레이션(거리 기반 입자 생성)
                    for (int step = 0; step < 8; step++)
                    {
                        instance.transform.position += Vector3.right * 0.25f;
                        ps.Simulate(0.03f, true, false);
                    }
                    int countDuringFlight = ps.particleCount;
                    Check(countDuringFlight > 0, "비행 중 서리 입자 생성", $"count={countDuringFlight}");

                    // 적중: 이동 전 방출 중지, 이동 후 새 입자 미생성
                    Vector2 impactPos = new Vector2(5f, 0f);
                    startImpactMethod.Invoke(proj, new object[] { impactPos });
                    bool stoppedEmitting = !ps.isEmitting;
                    int countAtImpact = ps.particleCount;
                    // 타격 위치가 크게 이동했어도 새 입자가 늘지 않음
                    ps.Simulate(0.02f, true, false);
                    int countAfterImpactMove = ps.particleCount;
                    Check(stoppedEmitting && countAfterImpactMove <= countAtImpact,
                        "적중 뒤 새 입자 방출 중지 및 기존 입자 유지",
                        $"isEmitting={ps.isEmitting}, count={countAtImpact}->{countAfterImpactMove}");

                    // 타격 애니메이션 종료 시점에 아직 입자가 살아 있으면 스프라이트만 숨기고 활성 유지
                    hitTimeField.SetValue(proj, 0.3f);
                    updateMethod.Invoke(proj, null);
                    bool waitingWhileAlive = instance.activeSelf && !sr.enabled && ps.particleCount > 0;
                    Check(waitingWhileAlive, "타격 그림 종료 후 남은 서리 유지(스프라이트만 숨김, 오브젝트 활성)");

                    // 남은 서리가 수명 종료로 사라진 뒤 비활성화
                    ps.Simulate(0.6f, true, false);
                    updateMethod.Invoke(proj, null);
                    bool deactivatedAfterTrail = !instance.activeSelf;
                    Check(deactivatedAfterTrail, "남은 서리 소멸 후 오브젝트 비활성화");

                    // 먼 곳에서 재사용: 이전 입자 정리, 새 위치에서 0개부터 시작, 스프라이트·크기·회전 복원
                    // 재사용 직전에 일부러 입자를 생성해 두고 먼 곳(50, 50)으로 Begin 호출
                    beginMethod.Invoke(proj, new object[] { cast, data, Vector3.zero, Vector2.right, 24f, 1.25f, false, 180f, 0f });
                    for (int step = 0; step < 4; step++)
                    {
                        instance.transform.position += Vector3.right * 0.3f;
                        ps.Simulate(0.03f, true, false);
                    }
                    int countBeforeReuse = ps.particleCount;
                    beginMethod.Invoke(proj, new object[] { cast, data, new Vector3(50f, 50f, 0f), Vector2.right, 24f, 1.25f, false, 180f, 0f });
                    int countRightAfterReuse = ps.particleCount;
                    bool restoredVisuals = sr.enabled && sr.sprite == sheetFrames[0] &&
                                           Vector3.Distance(instance.transform.localScale, flightScale) <= 0.0001f &&
                                           Quaternion.Angle(instance.transform.rotation, flightRot) <= 0.01f;
                    Check(countBeforeReuse > 0 && countRightAfterReuse == 0 && restoredVisuals,
                        "먼 곳 재사용 시 이전 입자 비움(줄 그임 없음) 및 스프라이트·크기·회전 복원",
                        $"before={countBeforeReuse}, after={countRightAfterReuse}");

                    // 파괴 시 런타임 재질 정리
                    Material iceShotMat = frostTrail.RuntimeMaterial;
                    onDestroyMethod.Invoke(proj, null);
                    Check(iceShotMat == null && frostTrail.RuntimeMaterial == null, "아이스샷 파괴 시 런타임 재질 정리");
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
            Debug.Log("[IceShotSkillSetup] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static void AssignTrailDefaults(IceShotProjectile proj, Texture2D trailTex)
        {
            var so = new SerializedObject(proj);
            so.FindProperty("trailTexture").objectReferenceValue = trailTex;
            so.FindProperty("trailParticlesPerUnit").floatValue = 2.5f;
            so.FindProperty("trailLifetime").floatValue = 0.32f;
            so.FindProperty("trailSize").floatValue = 0.9f;
            so.FindProperty("trailSpread").floatValue = 0.08f;
            so.FindProperty("trailDriftSpeed").floatValue = 0.18f;
            so.FindProperty("trailLocalOffset").vector2Value = new Vector2(-0.3f, 0f);
            so.FindProperty("trailColor").colorValue = new Color(0.8f, 0.95f, 1f, 1f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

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

        private static Sprite[] ConfigureHitFrames()
        {
            string path = Sprites + "Hit.png";
            Texture2D sheet = Require<Texture2D>(path);
            if (sheet.width != 192 || sheet.height != 64)
                throw new InvalidOperationException("타격 이펙트는 64×64 프레임 3개여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureImporter(importer, SpriteImportMode.Multiple, 32f);
            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] old = provider.GetSpriteRects();
            // 각 프레임의 보이는 가장 아래 픽셀을 충돌점에 맞춥니다.
            float[] bottomPadding = { 6f, 2f, 0f };
            SpriteRect[] rects = Enumerable.Range(0, 3).Select(i =>
            {
                string name = "IceShot_Hit_" + i;
                SpriteRect previous = old.FirstOrDefault(rect => rect.name == name);
                return new SpriteRect { name = name, rect = new Rect(i * 64, 0, 64, 64),
                    alignment = SpriteAlignment.Custom, pivot = new Vector2(0.5f, bottomPadding[i] / 64f),
                    spriteID = previous != null ? previous.spriteID : GUID.Generate() };
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.rect.x).ToArray();
        }

        private static Sprite[] ConfigureCastFrames()
        {
            string path = Sprites + "Cast.png";
            Texture2D sheet = Require<Texture2D>(path);
            if (sheet.width != 320 || sheet.height != 64)
                throw new InvalidOperationException("시전 이펙트는 64×64 프레임 5개여야 합니다.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureImporter(importer, SpriteImportMode.Multiple, 32f);
            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] old = provider.GetSpriteRects();
            SpriteRect[] rects = Enumerable.Range(0, 5).Select(i =>
            {
                string name = "IceShot_Cast_" + i;
                Rect bounds = new Rect(i * 64, 0, 64, 64);
                SpriteRect previous = old.FirstOrDefault(rect => rect.name == name) ??
                    old.FirstOrDefault(rect => rect.rect == bounds);
                return new SpriteRect { name = name, rect = bounds, alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f), spriteID = previous != null ? previous.spriteID : GUID.Generate() };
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

        private static GameObject CreatePrefab(bool skill, IceShotSkillData data)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject(skill ? "IceShotSkill" : "IceShotProjectile");
                SceneManager.MoveGameObjectToScene(root, preview);
                if (skill) root.AddComponent<IceShotSkill>().skillData = data;
                else
                {
                    IceShotProjectile proj = root.AddComponent<IceShotProjectile>();
                    SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                    renderer.sprite = data.projectileFrames[0];
                    renderer.sortingOrder = 10;
                    Texture2D trailTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IcicleTrailTexturePath);
                    if (trailTex != null) AssignTrailDefaults(proj, trailTex);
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

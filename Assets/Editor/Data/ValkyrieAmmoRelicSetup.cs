using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ValkyrieAmmoRelicSetup
    {
        public const string PlasmaProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/ValkyriePlasmaProj.prefab";
        public const string PlasmaMuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyriePlasmaMuzzle.prefab";
        public const string PlasmaHitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyriePlasmaHit.prefab";

        public const string BurstFeederRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneBurstFeeder.asset";
        public const string PlasmaMagazineRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DronePlasmaMagazine.asset";

        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie";
        private const string RelicIconFolder = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Valkyrie";

        private const string RelicDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string EpicRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 PlasmaMuzzlePivot = new Vector2(3f / 28f, 0.5f);

        private static readonly float[] PlasmaBulletFrameDurations = { 0.05f, 0.05f, 0.05f, 0.05f };
        private static readonly float[] PlasmaMuzzleFrameDurations = { 0.035f, 0.035f, 0.035f, 0.035f };
        private static readonly float[] PlasmaHitFrameDurations = { 0.04f, 0.04f, 0.04f, 0.04f, 0.04f, 0.04f };

        [MenuItem("Tools/Nytherion/Valkyrie/드론 전용 설명·레이저 충돌 6프레임 반영")]
        public static void ApplyMountedOnlyAndArtUpdates()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("에셋 갱신은 편집 모드에서 실행해 주세요.");
            }

            // 1. 교체된 Valkyrie_Plasma_Hit.png 재임포트 (336x56, 56x56 x 6, .meta/슬라이스 유지)
            AssetDatabase.ImportAsset($"{VfxSpriteFolder}/Valkyrie_Plasma_Hit.png", ImportAssetOptions.ForceSynchronousImport);

            // 2. Valkyrie_Laser_Impact.png 64x64 x 6프레임 재슬라이스 (파일 GUID 유지)
            Sprite[] laserImpactFrames = ImportSheet(
                $"{VfxSpriteFolder}/Valkyrie_Laser_Impact.png",
                new Vector2Int(64, 64),
                CenterPivot);
            if (laserImpactFrames.Length != 6)
            {
                throw new InvalidOperationException($"Valkyrie_Laser_Impact 프레임 수 불일치: {laserImpactFrames.Length} != 6");
            }

            // 3. ValkyrieLaser.prefab의 impactFrames(6개)와 impactFrameDuration(0.05)만 갱신
            GameObject laserContents = PrefabUtility.LoadPrefabContents(ValkyrieStage2Setup.LaserVfxPrefabPath);
            try
            {
                Transform impactT = laserContents.transform.Find("Impact");
                if (impactT != null && impactT.TryGetComponent(out SpriteRenderer impactSr))
                {
                    impactSr.sprite = laserImpactFrames[0];
                }

                ValkyrieLaser laser = laserContents.GetComponent<ValkyrieLaser>();
                if (laser == null)
                {
                    throw new InvalidOperationException("ValkyrieLaser.prefab에서 ValkyrieLaser 컴포넌트를 찾을 수 없습니다.");
                }

                SerializedObject so = new SerializedObject(laser);
                SerializedProperty impactFramesProp = so.FindProperty("impactFrames");
                impactFramesProp.arraySize = laserImpactFrames.Length;
                for (int i = 0; i < laserImpactFrames.Length; i++)
                {
                    impactFramesProp.GetArrayElementAtIndex(i).objectReferenceValue = laserImpactFrames[i];
                }
                so.FindProperty("impactFrameDuration").floatValue = 0.05f;
                so.FindProperty("screenEdgeOvershoot").floatValue = 0.1f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(laserContents, ValkyrieStage2Setup.LaserVfxPrefabPath, out bool ok);
                if (!ok) throw new InvalidOperationException("ValkyrieLaser.prefab 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(laserContents);
            }

            // 4. 기존 드론 유물 4종 설명(KR/EN 및 effectModules 설명)만 갱신
            UpdateRelicDescriptions(
                ValkyrieStage2Setup.ThrusterRelicPath,
                "발키리 장착 시 이동 속도 +18% (레벨당 +2%p), 대시 재사용 대기시간 -8% (레벨당 -1.5%p), 대시 거리 +20%.",
                "While riding Valkyrie, gain +18% move speed (+2pp per level), -8% dash cooldown (-1.5pp per level), and +20% dash distance.",
                "발키리 장착 시 이동 속도와 대시 성능을 강화합니다.",
                "Improves move speed and dash mobility while riding Valkyrie.");

            UpdateRelicDescriptions(
                ValkyrieStage2Setup.BombBayRelicPath,
                "발키리 장착 시 전투 중 8초마다 공격력의 180% (레벨당 +20%p) 피해를 주는 폭탄 로봇을 투하합니다 (최대 3기).",
                "While riding Valkyrie, deploys a bomb bot every 8s during combat that deals 180% attack damage (+20pp per level), up to 3 active.",
                "발키리 장착 시 전투 중 주기적으로 적을 추적해 폭발하는 폭탄 로봇을 투하합니다.",
                "While riding Valkyrie, periodically deploys bomb bots during combat that chase enemies and explode.");

            UpdateRelicDescriptions(
                ValkyrieStage2Setup.ShieldCoreRelicPath,
                "발키리 장착 시 최대 체력의 22.5% (레벨당 +3%p) 피해를 흡수하는 보호막을 생성합니다. 파괴 후 7초 뒤 재생성됩니다.",
                "While riding Valkyrie, generates a shield absorbing 22.5% of max health (+3pp per level), regenerating 7s after breaking.",
                "발키리 장착 시 최대 체력 비례 전용 보호막을 주기적으로 생성합니다.",
                "While riding Valkyrie, periodically generates a dedicated shield scaling with max health.");

            UpdateRelicDescriptions(
                ValkyrieStage2Setup.FocusCrystalRelicPath,
                "발키리 장착 시 공격하면 3.5초마다 예열 후 0.6초 동안 적을 관통하는 레이저를 발사해 0.1초마다 공격력의 43.75% (레벨당 +5%p) 피해를 줍니다.",
                "While riding Valkyrie, attacking every 3.5s charges and fires a piercing laser for 0.6s dealing 43.75% attack damage (+5pp per level) every 0.1s.",
                "발키리 장착 시 공격하면 주기적으로 마우스 방향을 따라가는 관통 레이저를 발사합니다.",
                "While riding Valkyrie, periodically fires a piercing laser toward the cursor when attacking.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 드론 전용 설명 4종 갱신, Valkyrie_Plasma_Hit 재임포트, Valkyrie_Laser_Impact 64x64 6프레임 및 ValkyrieLaser.prefab(impactFrames 6개, 0.05s) 반영 완료\n";
            Debug.Log("[ValkyrieAmmoRelicSetup] " + summary);
        }

        private static void UpdateRelicDescriptions(
            string assetPath,
            string descKr,
            string descEn,
            string moduleDescKr,
            string moduleDescEn)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(assetPath);
            if (relic == null) throw new InvalidOperationException("유물 에셋 누락: " + assetPath);
            relic.description_KR = descKr;
            relic.description_EN = descEn;
            if (relic.effectModules != null && relic.effectModules.Count > 0)
            {
                relic.effectModules[0].description_KR = moduleDescKr;
                relic.effectModules[0].description_EN = moduleDescEn;
            }
            EditorUtility.SetDirty(relic);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/탄약 유물 2종 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("탄약 유물 2종 에셋은 편집 모드에서 생성해 주세요.");
            }

            EnsureFolder(AnimationFolder);
            EnsureFolder("Assets/Prefabs/Gameplay/Combat/Proj");
            EnsureFolder("Assets/Prefabs/Gameplay/Combat/VFX");
            EnsureFolder("Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility");

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            RelicDatabaseSO relicDatabase = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDatabasePath);
            GachaPoolSO epicRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(EpicRelicPoolPath);
            if (spriteMaterial == null || relicDatabase == null || epicRelicPool == null)
            {
                throw new InvalidOperationException("Sprites-Default, RelicDatabase 또는 Epic_Relic 가챠 풀을 찾을 수 없습니다.");
            }

            string[] originalRelicDbLines = File.ReadAllLines(RelicDatabasePath);
            string[] originalEpicPoolLines = File.ReadAllLines(EpicRelicPoolPath);

            // 1. 플라즈마 VFX 시트 및 유물 아이콘 2종 임포트
            Sprite[] bulletFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Plasma_Bullet.png", new Vector2Int(24, 12), CenterPivot);
            Sprite[] muzzleFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Plasma_Muzzle.png", new Vector2Int(28, 24), PlasmaMuzzlePivot);
            Sprite[] hitFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Plasma_Hit.png", new Vector2Int(56, 56), CenterPivot);
            Sprite burstFeederIcon = ImportSingle($"{RelicIconFolder}/DroneBurstFeeder.png");
            Sprite plasmaMagazineIcon = ImportSingle($"{RelicIconFolder}/DronePlasmaMagazine.png");

            if (bulletFrames.Length != 4 || muzzleFrames.Length != 4 || hitFrames.Length != 6 ||
                burstFeederIcon == null || plasmaMagazineIcon == null)
            {
                throw new InvalidOperationException(
                    $"플라즈마 VFX/아이콘 임포트 실패 (bullet={bulletFrames.Length}, muzzle={muzzleFrames.Length}, hit={hitFrames.Length})");
            }

            // 2. 애니메이션 클립 및 컨트롤러 생성
            AnimatorController bulletController = CreateTimedAnimation(
                "ValkyriePlasmaBullet", bulletFrames, PlasmaBulletFrameDurations, true, null, out _);
            AnimatorController muzzleController = CreateTimedAnimation(
                "ValkyriePlasmaMuzzle", muzzleFrames, PlasmaMuzzleFrameDurations, false,
                nameof(SpriteMuzzleFlashEffect.AnimationFinished), out AnimationClip muzzleClip);
            AnimatorController hitController = CreateTimedAnimation(
                "ValkyriePlasmaHit", hitFrames, PlasmaHitFrameDurations, false,
                nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

            // 3. 타격 이펙트 프리팹
            GameObject hitPrefab = CreateOrUpdatePrefab(PlasmaHitPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = hitFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = hitController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "ValkyriePlasmaHit";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 4. 총구 화염 프리팹
            GameObject muzzlePrefab = CreateOrUpdatePrefab(PlasmaMuzzlePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = muzzleFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;
                sr.flipX = false;
                sr.flipY = false;
                sr.enabled = true;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = muzzleController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.enabled = false;

                SpriteMuzzleFlashEffect flash = EnsureComponent<SpriteMuzzleFlashEffect>(root);
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("animationClip").objectReferenceValue = muzzleClip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 5;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 5. 플라즈마 투사체 프리팹
            GameObject projPrefab = CreateOrUpdatePrefab(PlasmaProjPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer sr = EnsureComponent<SpriteRenderer>(root);
                sr.sprite = bulletFrames[0];
                sr.sharedMaterial = spriteMaterial;
                sr.color = Color.white;

                Animator anim = EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = bulletController;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Rigidbody2D body = EnsureComponent<Rigidbody2D>(root);
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                CircleCollider2D strayCircle = root.GetComponent<CircleCollider2D>();
                if (strayCircle != null) Object.DestroyImmediate(strayCircle);

                // 플라즈마탄 머리·몸통(24x12 @ 32PPU, x=9..22 실체 14x8px)에 맞춘 가로 캡슐 트리거
                CapsuleCollider2D collider = EnsureComponent<CapsuleCollider2D>(root);
                collider.isTrigger = true;
                collider.direction = CapsuleDirection2D.Horizontal;
                collider.offset = new Vector2(0.11f, 0f);
                collider.size = new Vector2(0.44f, 0.25f);

                CollisionObject collision = EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = hitPrefab;
                collision.poolTag = "ValkyriePlasmaProj";
                collision.alignHitEffectToIncomingDirection = true;

                EnsureComponent<PlasmaExplosionModifier>(root);

                AutoReturnToPool lifetime = EnsureComponent<AutoReturnToPool>(root);
                SerializedObject so = new SerializedObject(lifetime);
                so.FindProperty("poolTag").stringValue = "ValkyriePlasmaProj";
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 6. 유물 에셋 2종 생성/갱신
            RelicData burstFeederRelic = CreateOrUpdateBurstFeederRelic(burstFeederIcon);
            RelicData plasmaMagazineRelic = CreateOrUpdatePlasmaMagazineRelic(plasmaMagazineIcon, projPrefab, muzzlePrefab);

            // 7. RelicDatabase 및 Epic_Relic 가챠 풀 등록 (중복 방지, 기존 줄 보존)
            RelicData[] newRelics = { burstFeederRelic, plasmaMagazineRelic };
            foreach (RelicData relic in newRelics)
            {
                if (!relicDatabase.allRelics.Contains(relic))
                {
                    relicDatabase.allRelics.Add(relic);
                    EditorUtility.SetDirty(relicDatabase);
                }
                RegisterInPoolIfMissing(epicRelicPool, relic);
            }

            AssetDatabase.SaveAssets();
            RestorePreservedLines(RelicDatabasePath, originalRelicDbLines);
            RestorePreservedLines(EpicRelicPoolPath, originalEpicPoolLines);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 발키리 탄약 유물 2종 에셋·프리팹 생성 및 DB/Epic 가챠 풀 등록 완료\n" +
                $"Relics: {BurstFeederRelicPath} (Epic), {PlasmaMagazineRelicPath} (Epic)\n" +
                $"Prefabs: {PlasmaProjPrefabPath}, {PlasmaMuzzlePrefabPath}, {PlasmaHitPrefabPath}\n";
            Debug.Log("[ValkyrieAmmoRelicSetup] " + summary);
        }

        private static RelicData CreateOrUpdateBurstFeederRelic(Sprite icon)
        {
            RelicData relic = LoadOrCreateRelic(BurstFeederRelicPath);
            relic.name = "DroneBurstFeeder";
            relic.relicName = "DroneBurstFeeder";
            relic.koreanName = "연발 급탄기";
            relic.englishName = "Burst Feeder";
            relic.description_KR = "발키리의 총구마다 2점사로 발사합니다.\n4레벨에 3점사, 7레벨에 4점사로 늘어나며 그 외 레벨에서는 피해가 증가합니다.";
            relic.description_EN = "Valkyrie fires a 2-round burst from each muzzle.\nIncreases to 3 rounds at level 4 and 4 rounds at level 7; other levels increase damage.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 각 총구가 여러 발을 연달아 발사합니다.",
                    description_EN = "While riding Valkyrie, each muzzle fires a rapid burst.",
                    effects = new List<RelicEffectBase>
                    {
                        new DroneBurstFeederRelicEffect
                        {
                            shotsPerMuzzleByLevel = new[] { 2, 2, 2, 3, 3, 3, 4 },
                            damageMultiplierByLevel = new[] { 0.60f, 0.65f, 0.70f, 0.60f, 0.65f, 0.70f, 0.65f },
                            baseShotInterval = 0.045f,
                            cooldownFillRatio = 0.8f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData CreateOrUpdatePlasmaMagazineRelic(Sprite icon, GameObject projPrefab, GameObject muzzlePrefab)
        {
            RelicData relic = LoadOrCreateRelic(PlasmaMagazineRelicPath);
            relic.name = "DronePlasmaMagazine";
            relic.relicName = "DronePlasmaMagazine";
            relic.koreanName = "플라즈마 탄창";
            relic.englishName = "Plasma Magazine";
            relic.description_KR = "발키리의 총알을 플라즈마탄으로 바꿉니다.\n피해 +15% (레벨당 +4%p), 적중 시 주변 적에게 35% (레벨당 +3%p) 폭발 피해를 줍니다.";
            relic.description_EN = "Replaces Valkyrie's bullets with plasma rounds.\n+15% damage (+4pp per level), and hits explode for 35% (+3pp per level) damage to nearby enemies.";
            relic.Image = icon;
            relic.rarity = Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            ValkyrieAirForceSetSetup.LinkRelicToSet(relic);
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = "발키리 장착 시 기본 탄환을 폭발형 플라즈마탄으로 교체합니다.",
                    description_EN = "While riding Valkyrie, replaces standard bullets with explosive plasma rounds.",
                    effects = new List<RelicEffectBase>
                    {
                        new DronePlasmaMagazineRelicEffect
                        {
                            plasmaProjectilePrefab = projPrefab,
                            plasmaMuzzlePrefab = muzzlePrefab,
                            baseDirectDamageBonus = 0.15f,
                            directDamageBonusPerLevel = 0.04f,
                            baseExplosionDamageRatio = 0.35f,
                            explosionDamageRatioPerLevel = 0.03f,
                            explosionRadius = 0.8f
                        }
                    }
                }
            };
            RelicInfluencePolicy.Normalize(relic);
            EditorUtility.SetDirty(relic);
            return relic;
        }

        private static RelicData LoadOrCreateRelic(string path)
        {
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
            if (relic != null) return relic;
            relic = ScriptableObject.CreateInstance<RelicData>();
            AssetDatabase.CreateAsset(relic, path);
            return relic;
        }

        private static void RegisterInPoolIfMissing(GachaPoolSO pool, RelicData relic)
        {
            if (pool == null || relic == null) return;
            if (pool.items == null) pool.items = new List<GachaItemRate>();
            if (!pool.items.Any(entry => entry.item == relic))
            {
                pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(pool);
            }
        }

        private static Sprite ImportSingle(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("이미지 임포터 누락: " + path);

            ConfigureImporter(importer, SpriteImportMode.Single);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = CenterPivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSheet(string path, Vector2Int cellSize, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("스프라이트 시트 임포터 로드 실패: " + path);

            ConfigureImporter(importer, SpriteImportMode.Multiple);

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
            {
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            if (texture == null) throw new InvalidOperationException("스프라이트 시트 텍스처 로드 실패: " + path);

            if (texture.width % cellSize.x != 0 || texture.height % cellSize.y != 0)
            {
                throw new InvalidOperationException($"시트 크기가 셀 크기와 맞지 않습니다: {path} ({texture.width}x{texture.height})");
            }

            int columns = texture.width / cellSize.x;
            int rows = texture.height / cellSize.y;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);
            SpriteAlignment alignment = pivot == CenterPivot ? SpriteAlignment.Center : SpriteAlignment.Custom;

            for (int i = 0; i < rects.Length; i++)
            {
                Rect rect = new Rect((i % columns) * cellSize.x, (rows - 1 - (i / columns)) * cellSize.y, cellSize.x, cellSize.y);
                SpriteRect existing = previous.FirstOrDefault(entry => entry.rect == rect);
                rects[i] = new SpriteRect
                {
                    name = existing != null ? existing.name : $"{prefix}_{i}",
                    rect = rect,
                    alignment = alignment,
                    pivot = pivot,
                    spriteID = existing != null ? existing.spriteID : GUID.Generate()
                };
            }

            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(entry => new SpriteNameFileIdPair(entry.name, entry.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.y)
                .ThenBy(sprite => sprite.rect.x)
                .ToArray();
        }

        private static void ConfigureImporter(TextureImporter importer, SpriteImportMode mode)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = mode;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;

            TextureImporterPlatformSettings defaultPlatform = importer.GetDefaultPlatformTextureSettings();
            defaultPlatform.maxTextureSize = 2048;
            defaultPlatform.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(defaultPlatform);
        }

        private static AnimatorController CreateTimedAnimation(
            string name,
            Sprite[] frames,
            float[] durations,
            bool loop,
            string endEventMethod,
            out AnimationClip createdClip)
        {
            string basePath = $"{AnimationFolder}/{name}";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(basePath + ".anim");
            if (clip == null)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, basePath + ".anim");
            }

            clip.frameRate = 100f;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            clip.ClearCurves();

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
            float time = 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = time, value = frames[i] };
                time += i < durations.Length ? durations[i] : 0.05f;
            }
            keys[frames.Length] = new ObjectReferenceKeyframe
            {
                time = time,
                value = loop ? frames[0] : frames[frames.Length - 1]
            };

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.startTime = 0f;
            settings.stopTime = time;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (!loop && !string.IsNullOrEmpty(endEventMethod))
            {
                AnimationUtility.SetAnimationEvents(clip, new[]
                {
                    new AnimationEvent { time = time, functionName = endEventMethod }
                });
            }
            else
            {
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            }

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            createdClip = clip;

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(basePath + ".controller");
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(basePath + ".controller");
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            AnimatorState state = stateMachine.states.Select(entry => entry.state).FirstOrDefault(s => s.name == name)
                ?? stateMachine.states.Select(entry => entry.state).FirstOrDefault()
                ?? stateMachine.AddState(name);
            state.motion = clip;
            state.speed = 1f;
            stateMachine.defaultState = state;

            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static GameObject CreateOrUpdatePrefab(string path, Action<GameObject> configure)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
                    SceneManager.MoveGameObjectToScene(root, preview);
                    configure(root);
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success || prefab == null) throw new InvalidOperationException("프리팹 생성 실패: " + path);
                    return prefab;
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                configure(contents);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(contents, path, out bool success);
                if (!success || saved == null) throw new InvalidOperationException("프리팹 갱신 실패: " + path);
                return saved;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static T EnsureComponent<T>(GameObject target) where T : Component
        {
            T comp = target.GetComponent<T>();
            return comp != null ? comp : target.AddComponent<T>();
        }

        private static void RestorePreservedLines(string assetPath, string[] originalLines)
        {
            string[] saved = File.ReadAllLines(assetPath);
            bool modified = false;
            int minLength = Mathf.Min(saved.Length, originalLines.Length);
            for (int i = 0; i < minLength; i++)
            {
                if (originalLines[i].Contains("guid:") && saved[i].Contains("{fileID: 0}"))
                {
                    saved[i] = originalLines[i];
                    modified = true;
                }
            }
            if (modified)
            {
                File.WriteAllLines(assetPath, saved);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

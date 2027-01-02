using System;
using System.Collections.Generic;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;
using Arms = Nytherion.Editor.ValkyrieArmsRelicSetup;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 발키리 드론 유물 8종을 묶는 "공군" 세트와 호위 드론 프리팹을 생성·검증합니다.
    /// output/valkyrie_airforce/setup.request 에 all 또는 verify 를 쓰면 실행됩니다.
    /// </summary>
    public static class ValkyrieAirForceSetSetup
    {
        public const string SeriesId = "AirForceSeries";
        public const string SetAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/AirForceSet.asset";

        private const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/";
        private const string RelicSpriteFolder = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility/";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string DroneControllerAssetPath = RelicFolder + "DroneController.asset";
        private const string DroneControllerIconPath = RelicSpriteFolder + "DroneController.png";
        private const string UiFolder = "Assets/Nytherion/Art/UI/Relics/";
        private const string SetIconPath = UiFolder + "AirForceIcon.png";
        private const string EmblemPath = UiFolder + "Window/Relic_Emblem_AirForce.png";
        private const string FilterBasePath = UiFolder + "Window/Relic_FilterBase_AirForce.png";
        private const string EscortSheetPath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie/Valkyrie_Escort.png";
        private const string VfxFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie/";
        private const string VfxPrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX/";
        private const string ProjPrefabFolder = "Assets/Prefabs/Gameplay/Combat/Proj/";
        private const string EscortPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/ValkyrieEscortDrone.prefab";
        private const float HitEffectScale = 0.7f;

        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 MuzzlePivot = new Vector2(0f, 0.5f);
        private static readonly float[] MuzzleDurations = { 0.035f, 0.035f };
        private static readonly float[] BulletDurations = { 0.04f, 0.04f };

        private static readonly string[] RelicNames =
        {
            "DroneBombBay", "DroneBurstFeeder", "DroneController", "DroneEmergencyButton", "DroneFocusCrystal",
            "DroneGuidedMissile", "DronePlasmaMagazine", "DroneRotaryBarrel", "DroneShieldCore", "DroneThruster"
        };

        /// <summary>드론 유물 셋업을 다시 실행해도 공군 세트 연결이 유지되게 합니다.</summary>
        internal static void LinkRelicToSet(RelicData relic)
        {
            relic.synergySeriesId = SeriesId;
            relic.synergySetBonusData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/공군 세트 생성·갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Material material = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            Sprite[] escortFrames = Arms.ImportSheet(EscortSheetPath, new Vector2Int(32, 32), CenterPivot);
            if (escortFrames.Length != 25) throw new InvalidOperationException($"호위 드론 프레임 수 오류: {escortFrames.Length}");

            GameObject hit = CreateScaledHit(Arms.GatlingHitPrefabPath, "ValkyrieEscortHit");
            GameObject plasmaHit = CreateScaledHit(ValkyrieAmmoRelicSetup.PlasmaHitPrefabPath, "ValkyrieEscortPlasmaHit");
            GameObject muzzle = CreateMuzzle("Valkyrie_Escort_Muzzle.png", "ValkyrieEscortMuzzle", material);
            GameObject plasmaMuzzle = CreateMuzzle("Valkyrie_Escort_Plasma_Muzzle.png", "ValkyrieEscortPlasmaMuzzle", material);
            GameObject bullet = CreateBullet("Valkyrie_Escort_Bullet.png", new Vector2Int(11, 3), "ValkyrieEscortProj", hit, false, material);
            GameObject plasmaBullet = CreateBullet("Valkyrie_Escort_Plasma_Bullet.png", new Vector2Int(11, 5), "ValkyrieEscortPlasmaProj", plasmaHit, true, material);
            GameObject escort = CreateEscortPrefab(escortFrames, material);

            RelicSetBonusData set = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<RelicSetBonusData>();
                AssetDatabase.CreateAsset(set, SetAssetPath);
            }
            set.setName_KR = "공군";
            set.setName_EN = "Air Force";
            set.statusIcon = ImportUiSprite(SetIconPath, 32f);
            set.windowEmblem = ImportUiSprite(EmblemPath, 100f);
            set.filterBase = ImportUiSprite(FilterBasePath, 100f);
            set.badgeBackgroundColor = new Color32(38, 58, 96, 245);
            set.badgeTextColor = Color.white;
            set.description_KR = "발키리 탑승 중 이동 속도와 공격력을 강화합니다.";
            set.description_EN = "Boosts move speed and attack damage while riding Valkyrie.";
            set.synergySeriesId = SeriesId;
            set.linkedTranscendenceEffects ??= new List<RelicTranscendenceData>();

            RelicEffectModule Tier(int count, float attackBonus, string kr, string en) => new RelicEffectModule
            {
                description_KR = kr,
                description_EN = en,
                condition = new ChainSynergyCondition
                {
                    targetSeriesId = SeriesId,
                    measure = ChainSynergyMeasure.EquippedSeriesRelicCount,
                    requiredChainLength = count
                },
                effects = new List<RelicEffectBase>
                {
                    new AirForceSetBonusEffect
                    {
                        mountedMoveSpeedBonus = 0.08f,
                        mountedAttackDamageBonus = attackBonus
                    }
                }
            };
            set.bonusModules = new List<RelicEffectModule>
            {
                Tier(2, 0f, "발키리 탑승 중 이동 속도 +8%", "+8% move speed while riding Valkyrie"),
                Tier(4, 0.12f, "발키리 탑승 중 이동 속도 +8%, 공격력 +12%",
                    "+8% move speed and +12% attack damage while riding Valkyrie"),
                Tier(6, 0.20f, "발키리 탑승 중 이동 속도 +8%, 공격력 +20%",
                    "+8% move speed and +20% attack damage while riding Valkyrie")
            };
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);

            CreateOrUpdateDroneControllerRelic(set, escort, bullet, plasmaBullet, muzzle, plasmaMuzzle);

            foreach (string relicName in RelicNames)
            {
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + relicName + ".asset");
                if (relic == null) throw new InvalidOperationException("드론 유물 누락: " + relicName);
                if (relic.synergySeriesId == SeriesId && relic.synergySetBonusData == set) continue;
                LinkRelicToSet(relic);
                EditorUtility.SetDirty(relic);
                AssetDatabase.SaveAssetIfDirty(relic);
            }

            RegisterLocalization(set);
            AssetDatabase.SaveAssets();
            RelicGachaSync.SyncRelicsToGachaPools(false);
        }

        private static void CreateOrUpdateDroneControllerRelic(
            RelicSetBonusData set,
            GameObject escort,
            GameObject bullet,
            GameObject plasmaBullet,
            GameObject muzzle,
            GameObject plasmaMuzzle)
        {
            Sprite icon = ImportUiSprite(DroneControllerIconPath, 32f);
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(DroneControllerAssetPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                AssetDatabase.CreateAsset(relic, DroneControllerAssetPath);
            }

            relic.relicName = "DroneController";
            relic.koreanName = "조종기";
            relic.englishName = "Drone Controller";
            relic.description_KR = "[발키리 탑승 중]\n• 함께 공격하는 호위 드론 1대 소환, 4레벨부터 2대\n• 드론은 발키리 한 발의 30% 피해 (레벨당 +3%p)";
            relic.description_EN = "[While Riding Valkyrie]\n• Summons 1 escort drone that attacks with you, 2 drones from Lv 4\n• Drones deal 30% of Valkyrie's shot damage (+3%p / Lv)";
            relic.Image = icon;
            relic.rarity = Nytherion.Core.Enums.Rarity.Epic;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.preserveCustomInfluenceZones = true;
            relic.influenceZones = new List<InfluenceZone>
            {
                new InfluenceZone { offset = new Vector2Int(1, 0), type = InfluenceType.LevelUp, levelAmount = 2 },
                new InfluenceZone { offset = new Vector2Int(0, 1), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(-1, 0), type = InfluenceType.LevelUp, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(0, -1), type = InfluenceType.LevelDown, levelAmount = 1 },
                new InfluenceZone { offset = new Vector2Int(1, -1), type = InfluenceType.LevelDown, levelAmount = 1 }
            };
            relic.synergySeriesId = SeriesId;
            relic.synergySetBonusData = set;
            relic.unlockMilestoneID = string.Empty;
            relic.keywords = Nytherion.Core.Enums.RelicKeyword.Summon | Nytherion.Core.Enums.RelicKeyword.WeaponSpecific;
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = string.Empty,
                    description_EN = string.Empty,
                    condition = null,
                    effects = new List<RelicEffectBase>
                    {
                        new DroneControllerRelicEffect
                        {
                            baseEscortCount = 1,
                            twoDroneUnlockLevel = 4,
                            upgradedEscortCount = 2,
                            baseDamageRatio = 0.30f,
                            damageRatioPerLevel = 0.03f,
                            escortDronePrefab = escort,
                            escortProjectilePrefab = bullet,
                            escortPlasmaProjectilePrefab = plasmaBullet,
                            escortMuzzlePrefab = muzzle,
                            escortPlasmaMuzzlePrefab = plasmaMuzzle
                        }
                    }
                }
            };
            EditorUtility.SetDirty(relic);
            AssetDatabase.SaveAssetIfDirty(relic);

            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(DatabasePath);
            if (database != null)
            {
                database.allRelics ??= new List<RelicData>();
                if (!database.allRelics.Contains(relic))
                {
                    database.allRelics.Add(relic);
                    EditorUtility.SetDirty(database);
                }
            }
        }

        private static Sprite ImportUiSprite(string path, float pixelsPerUnit)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer == null) throw new InvalidOperationException("세트 아이콘 임포터 누락: " + path);
            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) ||
                importer.filterMode != FilterMode.Point ||
                importer.textureCompression != TextureImporterCompression.Uncompressed ||
                importer.mipmapEnabled ||
                !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("세트 아이콘 로드 실패: " + path);
            return sprite;
        }

        /// <summary>기존 피격 이펙트의 애니메이션을 그대로 쓰는 0.7배 크기 프리팹을 만듭니다.</summary>
        private static GameObject CreateScaledHit(string sourcePath, string name)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null) throw new InvalidOperationException("피격 이펙트 원본 누락: " + sourcePath);
            return Arms.CreateOrUpdatePrefab(VfxPrefabFolder + name + ".prefab", root =>
            {
                EditorUtility.CopySerialized(source.GetComponent<SpriteRenderer>(), Arms.EnsureComponent<SpriteRenderer>(root));
                EditorUtility.CopySerialized(source.GetComponent<Animator>(), Arms.EnsureComponent<Animator>(root));
                PooledVFXAnimationEvent pooled = Arms.EnsureComponent<PooledVFXAnimationEvent>(root);
                EditorUtility.CopySerialized(source.GetComponent<PooledVFXAnimationEvent>(), pooled);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = name;
                so.ApplyModifiedPropertiesWithoutUndo();
                root.transform.localScale = new Vector3(HitEffectScale, HitEffectScale, 1f);
            });
        }

        private static GameObject CreateMuzzle(string sheet, string name, Material material)
        {
            Sprite[] frames = Arms.ImportSheet(VfxFolder + sheet, new Vector2Int(10, 5), MuzzlePivot);
            if (frames.Length != 4) throw new InvalidOperationException($"{sheet} 프레임 수 오류: {frames.Length}");
            string endEvent = nameof(SpriteMuzzleFlashEffect.AnimationFinished);
            AnimationClip clipA = Arms.CreateOrUpdateClip(name + "A", new[] { frames[0], frames[1] }, MuzzleDurations, false, endEvent);
            AnimationClip clipB = Arms.CreateOrUpdateClip(name + "B", new[] { frames[2], frames[3] }, MuzzleDurations, false, endEvent);
            AnimatorController controller = Arms.CreateTwoStateController(name, "VariantA", clipA, "VariantB", clipB);

            return Arms.CreateOrUpdatePrefab(VfxPrefabFolder + name + ".prefab", root =>
            {
                SpriteRenderer sr = Arms.EnsureComponent<SpriteRenderer>(root);
                sr.sprite = frames[0];
                sr.sharedMaterial = material;
                Animator anim = Arms.EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = controller;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.enabled = false;

                SerializedObject so = new SerializedObject(Arms.EnsureComponent<SpriteMuzzleFlashEffect>(root));
                so.FindProperty("animationClip").objectReferenceValue = clipA;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.FindProperty("lockPoseAndSortingOnPlay").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 3;
                SerializedProperty states = so.FindProperty("alternateStateNames");
                states.arraySize = 2;
                states.GetArrayElementAtIndex(0).stringValue = "VariantA";
                states.GetArrayElementAtIndex(1).stringValue = "VariantB";
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static GameObject CreateBullet(
            string sheet, Vector2Int cell, string name, GameObject hitPrefab, bool plasma, Material material)
        {
            Sprite[] frames = Arms.ImportSheet(VfxFolder + sheet, cell, CenterPivot);
            if (frames.Length != 2) throw new InvalidOperationException($"{sheet} 프레임 수 오류: {frames.Length}");
            AnimatorController controller = Arms.CreateTimedAnimation(name, frames, BulletDurations, true, null, out _);

            return Arms.CreateOrUpdatePrefab(ProjPrefabFolder + name + ".prefab", root =>
            {
                SpriteRenderer sr = Arms.EnsureComponent<SpriteRenderer>(root);
                sr.sprite = frames[0];
                sr.sharedMaterial = material;
                Animator anim = Arms.EnsureComponent<Animator>(root);
                anim.runtimeAnimatorController = controller;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Rigidbody2D body = Arms.EnsureComponent<Rigidbody2D>(root);
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;

                // 11px 길이의 탄 머리 쪽에 높이 5px 판정을 둡니다.
                CapsuleCollider2D collider = Arms.EnsureComponent<CapsuleCollider2D>(root);
                collider.isTrigger = true;
                collider.direction = CapsuleDirection2D.Horizontal;
                collider.offset = new Vector2(0.0625f, 0f);
                collider.size = new Vector2(0.21875f, 0.15625f);

                CollisionObject collision = Arms.EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = hitPrefab;
                collision.poolTag = name;
                collision.alignHitEffectToIncomingDirection = true;
                collision.isChainDamage = true;

                Arms.EnsureComponent<ValkyrieProjectileSortingOrder>(root);
                if (plasma) Arms.EnsureComponent<PlasmaExplosionModifier>(root);

                SerializedObject so = new SerializedObject(Arms.EnsureComponent<AutoReturnToPool>(root));
                so.FindProperty("poolTag").stringValue = name;
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static GameObject CreateEscortPrefab(Sprite[] frames, Material material)
        {
            GameObject weapon = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyrieWeaponSetup.WeaponPrefabPath);
            Sprite shadow = new SerializedObject(weapon.GetComponent<ValkyrieWeapon>()).FindProperty("shadowSprite").objectReferenceValue as Sprite;
            if (shadow == null) throw new InvalidOperationException("발키리 그림자 스프라이트를 찾지 못했습니다.");

            Transform Child(GameObject root, string name)
            {
                Transform child = root.transform.Find(name);
                if (child == null)
                {
                    child = new GameObject(name).transform;
                    child.SetParent(root.transform, false);
                }
                return child;
            }

            return Arms.CreateOrUpdatePrefab(EscortPrefabPath, root =>
            {
                SpriteRenderer body = Arms.EnsureComponent<SpriteRenderer>(root);
                body.sprite = frames[10]; // 오른쪽 기본
                body.sharedMaterial = material;
                SpriteRenderer shadowRenderer = Arms.EnsureComponent<SpriteRenderer>(Child(root, "Shadow").gameObject);
                shadowRenderer.sprite = shadow;
                shadowRenderer.sharedMaterial = material;

                SerializedObject so = new SerializedObject(Arms.EnsureComponent<ValkyrieEscortDrone>(root));
                so.FindProperty("bodyRenderer").objectReferenceValue = body;
                so.FindProperty("shadowRenderer").objectReferenceValue = shadowRenderer;
                so.FindProperty("leftMuzzle").objectReferenceValue = Child(root, "LeftMuzzle");
                so.FindProperty("rightMuzzle").objectReferenceValue = Child(root, "RightMuzzle");
                Arms.SetObjectArray(so.FindProperty("escortFrames"), frames);
                so.FindProperty("shadowSprite").objectReferenceValue = shadow;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void RegisterLocalization(RelicSetBonusData set)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (collection == null) return; // 테이블이 없으면 기존 세트처럼 에셋의 한/영 문구를 그대로 사용합니다.
            foreach (StringTable table in collection.StringTables)
            {
                bool ko = table.LocaleIdentifier.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase);
                bool en = table.LocaleIdentifier.Code.StartsWith("en", StringComparison.OrdinalIgnoreCase);
                if (!ko && !en) continue;
                SetEntry(table, LocalizationKeys.RelicSetName(SeriesId), ko ? set.setName_KR : set.setName_EN);
                SetEntry(table, LocalizationKeys.RelicSetDescription(SeriesId), ko ? set.description_KR : set.description_EN);
                EditorUtility.SetDirty(table);
            }
            EditorUtility.SetDirty(collection.SharedData);
        }

        private static void SetEntry(StringTable table, string key, string value)
        {
            StringTableEntry entry = table.GetEntry(key);
            if (entry != null) entry.Value = value;
            else table.AddEntry(key, value);
        }

        // ============================================================
        // 검증
        // ============================================================
    }
}

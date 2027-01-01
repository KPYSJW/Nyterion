using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Arms = Nytherion.Editor.ValkyrieArmsRelicSetup;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 발키리 드론 유물 8종을 묶는 "공군" 세트와 호위 드론 프리팹을 생성·검증합니다.
    /// output/valkyrie_airforce/setup.request 에 all 또는 verify 를 쓰면 실행됩니다.
    /// </summary>
    [InitializeOnLoad]
    public static class ValkyrieAirForceSetSetup
    {
        public const string SeriesId = "AirForceSeries";
        public const string SetAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/AirForceSet.asset";

        private const string RelicFolder = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/";
        private const string UiFolder = "Assets/Nytherion/Art/UI/Relics/";
        private const string SetIconPath = UiFolder + "AirForceIcon.png";
        private const string EmblemPath = UiFolder + "Window/Relic_Emblem_AirForce.png";
        private const string FilterBasePath = UiFolder + "Window/Relic_FilterBase_AirForce.png";
        private const string EscortSheetPath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie/Valkyrie_Escort.png";
        private const string VfxFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie/";
        private const string VfxPrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX/";
        private const string ProjPrefabFolder = "Assets/Prefabs/Gameplay/Combat/Proj/";
        private const string EscortPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/ValkyrieEscortDrone.prefab";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";

        private const string OutputDir = "output/valkyrie_airforce";
        private const string RequestFile = OutputDir + "/setup.request";
        private const float HitEffectScale = 0.7f;

        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 MuzzlePivot = new Vector2(0f, 0.5f);
        private static readonly float[] MuzzleDurations = { 0.035f, 0.035f };
        private static readonly float[] BulletDurations = { 0.04f, 0.04f };

        private static readonly string[] RelicNames =
        {
            "DroneBombBay", "DroneBurstFeeder", "DroneEmergencyButton", "DroneFocusCrystal",
            "DroneGuidedMissile", "DronePlasmaMagazine", "DroneRotaryBarrel", "DroneShieldCore", "DroneThruster"
        };

        static ValkyrieAirForceSetSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile))
            {
                return;
            }

            string request = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
            bool setupCompleted = request == "verify";
            try
            {
                if (!setupCompleted) CreateAssets();
                setupCompleted = true;
                VerifyAll();
            }
            catch (Exception error)
            {
                File.WriteAllText(OutputDir + (setupCompleted ? "/verification.txt" : "/setup.txt"), "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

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
            Directory.CreateDirectory(OutputDir);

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
            set.description_KR = "발키리의 기동력을 높이고 호위 드론을 부릅니다.";
            set.description_EN = "Boosts Valkyrie's mobility and calls in escort drones.";
            set.synergySeriesId = SeriesId;
            set.linkedTranscendenceEffects ??= new List<RelicTranscendenceData>();

            RelicEffectModule Tier(int count, int drones, string kr, string en) => new RelicEffectModule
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
                        escortDroneCount = drones,
                        escortDronePrefab = escort,
                        escortProjectilePrefab = bullet,
                        escortPlasmaProjectilePrefab = plasmaBullet,
                        escortMuzzlePrefab = muzzle,
                        escortPlasmaMuzzlePrefab = plasmaMuzzle
                    }
                }
            };
            set.bonusModules = new List<RelicEffectModule>
            {
                Tier(2, 0, "발키리 탑승 중 이동 속도 +8%", "+8% move speed while riding Valkyrie"),
                Tier(4, 1, "발키리 탑승 중 이동 속도 +8%, 함께 공격하는 호위 드론 1대",
                    "+8% move speed while riding Valkyrie, 1 escort drone that attacks with you"),
                Tier(6, 2, "발키리 탑승 중 이동 속도 +8%, 함께 공격하는 호위 드론 2대",
                    "+8% move speed while riding Valkyrie, 2 escort drones that attack with you")
            };
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);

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
            File.WriteAllText(OutputDir + "/setup.txt", "PASS 공군 세트·호위 드론 프리팹 7종·유물 9종 연결·현지화 완료\n", Encoding.UTF8);
        }

        private static Sprite ImportUiSprite(string path, float pixelsPerUnit)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("세트 아이콘 임포터 누락: " + path);
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, pixelsPerUnit) || importer.filterMode != FilterMode.Point ||
                importer.textureCompression != TextureImporterCompression.Uncompressed || importer.mipmapEnabled)
            {
                importer.spritePixelsPerUnit = pixelsPerUnit;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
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
        [MenuItem("Tools/Nytherion/Valkyrie/공군 세트 전체 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");

            Directory.CreateDirectory(OutputDir);
            var results = new List<string>();
            VerifyAssets(results);
            VerifyBehavior(results);
            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);
            if (results.Any(line => line.StartsWith("FAIL"))) Debug.LogError("[AirForce] 검증 실패\n" + report);
            else Debug.Log("[AirForce] 검증 완료\n" + report);
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static AirForceSetBonusEffect GetTierEffect(RelicSetBonusData set, int tier) =>
            set.bonusModules[tier].effects[0] as AirForceSetBonusEffect;

        private static void VerifyAssets(List<string> results)
        {
            Arms.RunVerificationStep(results, "세트·유물·프리팹 연결", () =>
            {
                RelicSetBonusData set = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
                Require(set != null && set.synergySeriesId == SeriesId && set.statusIcon != null &&
                    set.windowEmblem != null && set.filterBase != null && set.bonusModules.Count == 3, "AirForceSet 구성 오류");
                Require(set.linkedTranscendenceEffects.Count == 0, "공군 세트에 초월 효과가 연결됨");

                int[] counts = { 2, 4, 6 };
                for (int i = 0; i < 3; i++)
                {
                    var condition = set.bonusModules[i].condition as ChainSynergyCondition;
                    AirForceSetBonusEffect effect = GetTierEffect(set, i);
                    Require(condition != null && condition.requiredChainLength == counts[i] && condition.targetSeriesId == SeriesId, $"{counts[i]}세트 조건 오류");
                    Require(effect != null && effect.escortDroneCount == i && Mathf.Approximately(effect.mountedMoveSpeedBonus, 0.08f), $"{counts[i]}세트 효과 오류");
                    foreach (GameObject prefab in new[]
                    {
                        effect.escortDronePrefab, effect.escortProjectilePrefab, effect.escortPlasmaProjectilePrefab,
                        effect.escortMuzzlePrefab, effect.escortPlasmaMuzzlePrefab
                    })
                    {
                        Require(prefab != null, $"{counts[i]}세트 프리팹 참조 누락");
                        Arms.AssertNoMissingObjectReferences(prefab);
                    }
                }

                RelicData[] linked = AssetDatabase.FindAssets("t:RelicData")
                    .Select(guid => AssetDatabase.LoadAssetAtPath<RelicData>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(relic => relic != null && (relic.synergySeriesId == SeriesId || relic.synergySetBonusData == set))
                    .ToArray();
                Require(linked.Length == 9 && linked.All(relic => relic.synergySeriesId == SeriesId &&
                    relic.synergySetBonusData == set && RelicNames.Contains(relic.name)), $"세트 유물 연결 오류: {linked.Length}종");

                Arms.AssertSheet(EscortSheetPath, 25, CenterPivot);
                Arms.AssertSheet(VfxFolder + "Valkyrie_Escort_Muzzle.png", 4, MuzzlePivot);
                Arms.AssertSheet(VfxFolder + "Valkyrie_Escort_Plasma_Muzzle.png", 4, MuzzlePivot);
                Arms.AssertSheet(VfxFolder + "Valkyrie_Escort_Bullet.png", 2, CenterPivot);
                Arms.AssertSheet(VfxFolder + "Valkyrie_Escort_Plasma_Bullet.png", 2, CenterPivot);

                AirForceSetBonusEffect top = GetTierEffect(set, 2);
                Require(top.escortDronePrefab.GetComponentsInChildren<Collider2D>(true).Length == 0, "호위 드론에 충돌체가 있음");
                Require(top.escortPlasmaProjectilePrefab.GetComponent<PlasmaExplosionModifier>() != null &&
                    top.escortProjectilePrefab.GetComponent<PlasmaExplosionModifier>() == null, "플라즈마 폭발 구성 오류");
                foreach (GameObject prefab in new[] { top.escortProjectilePrefab, top.escortPlasmaProjectilePrefab })
                {
                    CollisionObject collision = prefab.GetComponent<CollisionObject>();
                    Require(collision.hitEffectPrefab != null && collision.poolTag == prefab.name &&
                        Mathf.Approximately(collision.hitEffectPrefab.transform.localScale.x, HitEffectScale), "탄 피격 이펙트 구성 오류: " + prefab.name);
                }

                try
                {
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                    Require(set.DisplayName == "공군", "한국어 이름 표시 오류: " + set.DisplayName);
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                    Require(set.DisplayName == "Air Force", "영어 이름 표시 오류: " + set.DisplayName);
                }
                finally
                {
                    LocalizationText.NotifyLocaleChanged();
                }
                results.Add("PASS 세트·유물·프리팹 연결: 2/4/6단계, 유물 9종, 시트 5장, 참조 누락 0, 한/영 이름");
            });
        }

        private static void VerifyBehavior(List<string> results)
        {
            Scene previousScene = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            Vector3 origin = new Vector3(700f, -700f, 0f);

            RelicSetBonusData set = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(SetAssetPath);
            T Relic<T>(string name) where T : RelicEffectBase =>
                AssetDatabase.LoadAssetAtPath<RelicData>(RelicFolder + name + ".asset").effectModules[0].effects[0] as T;
            var rotary = Relic<DroneRotaryBarrelRelicEffect>("DroneRotaryBarrel");
            var plasma = Relic<DronePlasmaMagazineRelicEffect>("DronePlasmaMagazine");
            var burst = Relic<DroneBurstFeederRelicEffect>("DroneBurstFeeder");

            WeaponData weaponData = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponData>(ValkyrieWeaponSetup.DataPath));
            weaponData.fireSound = null;
            weaponData.fireSoundVariants = null;
            GameObject poolRoot = null;
            PlayerManager pm = null;
            ValkyrieWeapon weapon = null;
            ValkyrieRelicRuntime runtime = null;

            try
            {
                poolRoot = new GameObject("AirForceVerifyPool");
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                Arms.InvokeOptionalLifecycle(pool, "Awake");
                // 편집 모드에서는 Awake가 호출되지 않으므로 쓸 프리팹을 미리 만들어 초기화합니다.
                AirForceSetBonusEffect prefabs = GetTierEffect(set, 2);
                pool.pools = new[]
                {
                    prefabs.escortProjectilePrefab, prefabs.escortPlasmaProjectilePrefab,
                    prefabs.escortMuzzlePrefab, prefabs.escortPlasmaMuzzlePrefab,
                    weaponData.projectilePrefab, rotary.gatlingProjectilePrefab, rotary.gatlingMuzzlePrefab,
                    plasma.plasmaProjectilePrefab, plasma.plasmaMuzzlePrefab
                }.Select(prefab => new ObjectPoolManager.Pool { tag = prefab.name, prefab = prefab, size = 32 }).ToList();
                pool.Initialize();
                foreach (CollisionObject shot in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                    Arms.InvokeOptionalLifecycle(shot, "Awake");
                foreach (PlasmaExplosionModifier modifier in poolRoot.GetComponentsInChildren<PlasmaExplosionModifier>(true))
                    Arms.InvokeOptionalLifecycle(modifier, "Awake");
                EventManager events = new GameObject("AirForceVerifyEvents").AddComponent<EventManager>();

                GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), origin, Quaternion.identity);
                pm = player.GetComponent<PlayerManager>();
                PlayerCombat combat = player.GetComponent<PlayerCombat>();
                PlayerEightDirectionSprite eightDir = player.GetComponent<PlayerEightDirectionSprite>();
                Arms.InvokeOptionalLifecycle(eightDir, "Awake");
                Arms.InvokeOptionalLifecycle(combat, "Awake");
                pm.Initialize();
                typeof(PlayerManager).GetField("eventManager", PrivateInstance)?.SetValue(pm, events);
                typeof(PlayerManager).GetField("objectPool", PrivateInstance)?.SetValue(pm, pool);
                pm.currentPlayerData.rangedSpeed = 1f;
                pm.currentPlayerData.projectileSizeMultiplier = 1f;
                pm.currentPlayerData.extraProjectiles = 0f;
                Transform canvas = player.transform.Find("WorldSpaceCanvas");
                if (canvas != null) canvas.gameObject.SetActive(false);

                // 게임에서는 PlayerCombat이 매 프레임 맞추는 무기 위치를 원점으로 고정합니다.
                if (typeof(PlayerCombat).GetField("weaponPoint", PrivateInstance)?.GetValue(combat) is Transform weaponPoint)
                {
                    weaponPoint.localPosition = Vector3.zero;
                    weaponPoint.localRotation = Quaternion.identity;
                    weaponPoint.localScale = Vector3.one;
                }
                combat.EquipWeapon(AssetDatabase.LoadAssetAtPath<GameObject>(ValkyrieWeaponSetup.WeaponPrefabPath).GetComponent<ValkyrieWeapon>(), weaponData);
                weapon = (ValkyrieWeapon)combat.currentWeapon;
                Arms.InvokeOptionalLifecycle(weapon, "Awake");
                weapon.Initialize(weaponData);
                runtime = ValkyrieRelicRuntime.GetOrCreate(pm);
                weapon.BindRelicRuntime(runtime);

                AirForceSetBonusEffect tier2 = GetTierEffect(set, 0);
                AirForceSetBonusEffect tier4 = GetTierEffect(set, 1);
                AirForceSetBonusEffect tier6 = GetTierEffect(set, 2);
                float baseDamage = weaponData.damage * weapon.CurrentDamageMultiplier;
                float baseSpeed = pm.currentPlayerData.moveSpeed;
                bool SpeedIs(float ratio) => Mathf.Abs(pm.currentPlayerData.moveSpeed - baseSpeed * ratio) < 0.02f;
                void Aim(Vector2 direction, bool held) =>
                    runtime.SetEscortVerificationOverrides(held, player.transform.position + (Vector3)(direction.normalized * 6f));

                Arms.RunVerificationStep(results, "단계 전환·비장착·재계산", () =>
                {
                    Aim(Vector2.right, false);
                    runtime.StepSimulation(0.02f);
                    Require(runtime.ActiveEscortDroneCount == 0 && SpeedIs(1f), "세트가 없을 때 효과가 있음");

                    tier2.ApplyEffect(pm, 1);
                    runtime.StepSimulation(0.02f);
                    Require(runtime.ActiveEscortDroneCount == 0 && SpeedIs(1.08f), $"2세트 오류: move={pm.currentPlayerData.moveSpeed}/{baseSpeed}");
                    tier2.RemoveEffect(pm, 1);
                    tier4.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(0.02f);
                    Require(runtime.ActiveEscortDroneCount == 1 && SpeedIs(1.08f), "4세트 오류");
                    ValkyrieEscortDrone first = runtime.ActiveEscortDrones[0];

                    tier4.RemoveEffect(pm, 1);
                    tier6.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(0.02f);
                    Require(runtime.ActiveEscortDroneCount == 2 && SpeedIs(1.08f), "6세트 오류");
                    Require(runtime.ActiveEscortDrones[0] == first, "단계 상승 때 기존 드론이 다시 생성됨");

                    // 유물 재계산은 같은 프레임 안에서 해제→재적용되므로 같은 드론을 유지해야 합니다.
                    ValkyrieEscortDrone second = runtime.ActiveEscortDrones[1];
                    tier6.RemoveEffect(pm, 1);
                    tier6.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(0.02f);
                    Require(runtime.ActiveEscortDroneCount == 2 && runtime.ActiveEscortDrones[0] == first && runtime.ActiveEscortDrones[1] == second,
                        "재계산으로 드론이 다시 생성됨");

                    combat.currentWeapon = null;
                    Arms.InvokeOptionalLifecycle(runtime, "LateUpdate");
                    Require(runtime.ActiveEscortDroneCount == 0 && SpeedIs(1f) && first == null, "발키리를 내려놓아도 효과가 남음");
                    combat.currentWeapon = weapon;
                    Arms.InvokeOptionalLifecycle(runtime, "LateUpdate");
                    Require(runtime.ActiveEscortDroneCount == 2 && SpeedIs(1.08f), "발키리를 다시 들어도 효과가 복구되지 않음");

                    tier6.RemoveEffect(pm, 1);
                    tier4.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(0.02f);
                    Require(runtime.ActiveEscortDroneCount == 1, "6→4세트 하락 때 드론이 줄지 않음");
                    tier4.RemoveEffect(pm, 1);
                    tier6.ApplyEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    results.Add("PASS 단계 전환·비장착·재계산: 0/2/4/6단계, 이동 속도 +8%, 드론 0/1/2대, 재생성 없음, 무기 해제·재장착");
                });

                Arms.RunVerificationStep(results, "자리·방향·총구·정렬", () =>
                {
                    int playerOrder = player.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder;
                    foreach (bool gatling in new[] { false, true })
                    {
                        if (gatling) rotary.ApplyEffect(pm, 1);
                        for (int dir = 0; dir < 8; dir++)
                        {
                            float rad = (dir * 45f - 90f) * Mathf.Deg2Rad;
                            Vector2 aim = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                            weapon.ApplyDirectionIndex(dir);
                            Aim(aim, false);
                            for (int i = 0; i < 90; i++) runtime.StepSimulation(1f / 60f);
                            for (int slot = 0; slot < 2; slot++)
                            {
                                ValkyrieEscortDrone drone = runtime.ActiveEscortDrones[slot];
                                float side = slot == 0 ? -1f : 1f;
                                Vector2 expected = new Vector2(side * 0.94f - aim.x * 0.2f, 0.5f - aim.y * 0.12f);
                                if ((dir == 2 && slot == 0) || (dir == 6 && slot == 1)) expected.y += 0.44f;
                                Vector2 actual = drone.AnchorPosition - player.transform.position;
                                Require(Vector2.Distance(actual, expected) < 0.01f, $"자리 오류 dir={dir}, slot={slot}: {actual} != {expected}");
                                Require(Mathf.Abs(drone.transform.position.y - drone.AnchorPosition.y) <= 0.051f, "부유 폭 초과");

                                int row = new[] { 0, 1, 2, 3, 4, 3, 2, 1 }[dir];
                                int frame = int.Parse(drone.BodyRenderer.sprite.name.Substring(drone.BodyRenderer.sprite.name.LastIndexOf('_') + 1));
                                Require(frame / 5 == row && (frame % 5 > 0) == gatling, $"그림 오류 dir={dir}: {drone.BodyRenderer.sprite.name}");
                                Require(drone.BodyRenderer.flipX == (dir >= 5), $"좌우 반전 오류 dir={dir}");
                                bool behind = dir >= 3 && dir <= 5;
                                Require(drone.BodyRenderer.sortingOrder < playerOrder == behind, $"앞뒤 정렬 오류 dir={dir}: {drone.BodyRenderer.sortingOrder}");
                                // 총구는 조준 방향 쪽 절반에 있어야 합니다.
                                Vector2 muzzleCenter = (drone.LeftMuzzle.localPosition + drone.RightMuzzle.localPosition) * 0.5f;
                                Require(Vector2.Dot(muzzleCenter.normalized, aim) > 0.9f, $"총구 방향 오류 dir={dir}: {muzzleCenter}");
                            }
                        }
                    }
                    rotary.RemoveEffect(pm, 1);
                    runtime.FlushPendingRemovals();

                    // 멀리 순간이동해도 끌려오지 않고 바로 자리 잡아야 합니다.
                    weapon.ApplyDirectionIndex(2);
                    player.transform.position = origin + new Vector3(30f, 0f, 0f);
                    Aim(Vector2.right, false);
                    runtime.StepSimulation(1f / 60f);
                    Require(Vector2.Distance(runtime.ActiveEscortDrones[1].AnchorPosition - player.transform.position, new Vector2(0.74f, 0.5f)) < 0.01f, "순간이동 뒤 자리 오류");
                    player.transform.position = origin;
                    runtime.StepSimulation(1f / 60f);
                    results.Add("PASS 자리·방향·총구·정렬: 기본/개틀링 × 8방향 × 2대, 순간이동 즉시 정렬");
                });

                Arms.RunVerificationStep(results, "탄 4조합 그림·간격·피해·엇박자", () =>
                {
                    weapon.ApplyDirectionIndex(2);
                    float baseCooldown = weaponData.cooldown;
                    var summary = new List<string>();
                    for (int combo = 0; combo < 4; combo++)
                    {
                        bool useRotary = (combo & 1) != 0;
                        bool usePlasma = (combo & 2) != 0;
                        if (useRotary) rotary.ApplyEffect(pm, 3);
                        if (usePlasma) plasma.ApplyEffect(pm, 2);
                        burst.ApplyEffect(pm, 1); // 급탄기는 드론에 영향을 주지 않아야 합니다.
                        Aim(Vector2.right, false);
                        for (int i = 0; i < 60; i++) runtime.StepSimulation(1f / 60f);
                        Arms.ReturnAllActiveProjectiles(poolRoot, pool);

                        float damage = baseDamage * 0.3f;
                        if (useRotary) damage *= rotary.EvaluateDamageMultiplier(3);
                        plasma.EvaluateLevel(2, out float directMultiplier, out float explosionRatio);
                        if (usePlasma) damage *= directMultiplier;
                        float cooldown = useRotary ? baseCooldown / 1.8f : baseCooldown;
                        string expectedName = usePlasma ? "ValkyrieEscortPlasmaProj" : "ValkyrieEscortProj";

                        ValkyrieEscortDrone[] drones = runtime.ActiveEscortDrones.ToArray();
                        int[] start = drones.Select(d => d.TotalShotsFired).ToArray();
                        var times = new[] { new List<float>(), new List<float>() };
                        Aim(Vector2.right, true);
                        const int Frames = 600;
                        for (int f = 0; f < Frames; f++)
                        {
                            int[] before = drones.Select(d => d.TotalShotsFired).ToArray();
                            runtime.StepSimulation(1f / 60f);
                            for (int i = 0; i < 2; i++)
                                if (drones[i].TotalShotsFired > before[i]) times[i].Add(f / 60f);
                            foreach (CollisionObject shot in FindShots(scene))
                            {
                                Require(shot.poolTag == expectedName, $"조합 {combo} 탄 종류 오류: {shot.poolTag}");
                                Require(Mathf.Abs(shot.damage - damage) < 0.01f, $"조합 {combo} 피해 오류: {shot.damage} != {damage}");
                                Require(shot.isChainDamage, "드론 탄이 연쇄 피해로 표시되지 않음");
                                Rigidbody2D body = shot.GetComponent<Rigidbody2D>();
                                Require(Mathf.Abs(body.velocity.magnitude - weaponData.projectileSpeed) < 0.01f && body.velocity.x > 0f, "탄 속도 오류");
                                if (usePlasma)
                                {
                                    PlasmaExplosionModifier explosion = shot.GetComponent<PlasmaExplosionModifier>();
                                    Require(explosion.IsConfigured && Mathf.Abs(explosion.ExplosionRadius - plasma.explosionRadius * 0.6f) < 0.001f &&
                                        Mathf.Abs(explosion.ExplosionDamageRatio - explosionRatio) < 0.001f, "플라즈마 폭발 값 오류");
                                }
                                pool.ReturnToPool(shot.poolTag, shot.gameObject);
                            }
                            ReturnFlashes(scene, pool);
                        }

                        float expectedShots = Frames / 60f / cooldown;
                        for (int i = 0; i < 2; i++)
                        {
                            int shots = drones[i].TotalShotsFired - start[i];
                            Require(Mathf.Abs(shots - expectedShots) <= 2f, $"조합 {combo} 드론 {i} 발사 수 오류: {shots} (기대 {expectedShots:F1})");
                        }
                        foreach (float time in times[0].Skip(2).Take(20))
                        {
                            float gap = times[1].Where(t => t >= time).DefaultIfEmpty(time + cooldown).First() - time;
                            Require(gap > cooldown * 0.2f && gap < cooldown * 0.8f, $"조합 {combo} 엇박자 오류: {gap:F3}/{cooldown:F3}");
                        }
                        Require(drones[0].IsRotaryVisual == useRotary, "유물 장착이 드론 그림에 바로 반영되지 않음");
                        summary.Add($"{(useRotary ? "개틀링" : "기본")}{(usePlasma ? "+플라즈마" : "")} {damage:F2}피해/{cooldown:F3}초");

                        if (useRotary) rotary.RemoveEffect(pm, 3);
                        if (usePlasma) plasma.RemoveEffect(pm, 2);
                        burst.RemoveEffect(pm, 1);
                        runtime.FlushPendingRemovals();
                    }

                    // 빠르게 연타해도 정해진 간격보다 빨리 쏘지 않아야 합니다.
                    ValkyrieEscortDrone tapped = runtime.ActiveEscortDrones[0];
                    ValkyrieEscortDrone other = runtime.ActiveEscortDrones[1];
                    int tapStart = tapped.TotalShotsFired, otherStart = other.TotalShotsFired;
                    for (int f = 0; f < 300; f++)
                    {
                        Aim(Vector2.right, f % 4 < 2);
                        runtime.StepSimulation(1f / 60f);
                        foreach (CollisionObject shot in FindShots(scene)) pool.ReturnToPool(shot.poolTag, shot.gameObject);
                        ReturnFlashes(scene, pool);
                    }
                    float limit = 5f / baseCooldown + 1.5f;
                    int tapShots = tapped.TotalShotsFired - tapStart, otherShots = other.TotalShotsFired - otherStart;
                    Require(tapShots <= limit && otherShots <= limit, $"연타 때 발사가 너무 빠름: {tapShots}, {otherShots} > {limit:F1}");
                    Require(tapShots > limit * 0.5f && otherShots > limit * 0.5f, $"연타 때 한쪽 드론이 쏘지 않음: {tapShots}, {otherShots}");
                    results.Add($"PASS 탄 4조합 그림·간격·피해·엇박자: {string.Join(" / ", summary)}, 연타 5초 {tapShots}+{otherShots}발");
                });

                Arms.RunVerificationStep(results, "과열 중 발사·정리", () =>
                {
                    rotary.ApplyEffect(pm, 1);
                    Aim(Vector2.right, true);
                    for (int i = 0; i < 80 && !runtime.IsRotaryOverheated; i++)
                    {
                        Arms.ResetWeaponCooldown(weapon);
                        weapon.Attack(Vector2.right, player.transform.position + Vector3.right * 6f);
                        weapon.StepRotaryBarrel(0.1f);
                        runtime.StepSimulation(0.1f);
                        foreach (CollisionObject shot in FindShots(scene)) pool.ReturnToPool(shot.poolTag, shot.gameObject);
                        ReturnFlashes(scene, pool);
                    }
                    Require(runtime.IsRotaryOverheated, "과열 상태를 만들지 못함");
                    int before = runtime.ActiveEscortDrones.Sum(d => d.TotalShotsFired);
                    for (int i = 0; i < 60; i++)
                    {
                        Arms.ResetWeaponCooldown(weapon);
                        weapon.Attack(Vector2.right, player.transform.position + Vector3.right * 6f);
                        runtime.StepSimulation(1f / 60f);
                        foreach (CollisionObject shot in FindShots(scene))
                        {
                            Require(shot.poolTag.StartsWith("ValkyrieEscort"), "과열 중 발키리가 탄을 쏨: " + shot.poolTag);
                            Require(Mathf.Abs(shot.damage - baseDamage * 0.3f * rotary.EvaluateDamageMultiplier(1)) < 0.01f, "과열 배율이 드론 탄에 적용됨");
                            pool.ReturnToPool(shot.poolTag, shot.gameObject);
                        }
                        ReturnFlashes(scene, pool);
                    }
                    Require(runtime.IsRotaryOverheated, "과열이 검사 도중 끝남");
                    int overheatedShots = runtime.ActiveEscortDrones.Sum(d => d.TotalShotsFired) - before;
                    Require(overheatedShots > 60f / 60f / weaponData.cooldown, $"과열 중 드론 발사 부족: {overheatedShots}");

                    CaptureScene(scene, pool, player, eightDir, weapon, runtime, Vector2.right, "overheated_right", false);

                    rotary.RemoveEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    ValkyrieEscortDrone kept = runtime.ActiveEscortDrones[0];
                    runtime.HandleRoomTransitionCleanup();
                    runtime.StepSimulation(1f / 60f);
                    Require(runtime.ActiveEscortDroneCount == 2 && runtime.ActiveEscortDrones[0] == kept, "방 이동 때 드론이 사라짐");
                    runtime.HandlePlayerDied();
                    Require(runtime.ActiveEscortDroneCount == 0, "사망 때 드론이 남음");
                    runtime.StepSimulation(1f / 60f);

                    tier6.RemoveEffect(pm, 1);
                    runtime.FlushPendingRemovals();
                    runtime.StepSimulation(1f / 60f);
                    Require(runtime.ActiveEscortDroneCount == 0 && SpeedIs(1f), "세트 해제 뒤 효과가 남음");
                    Require(scene.GetRootGameObjects().All(go => go.GetComponent<ValkyrieEscortDrone>() == null), "세트 해제 뒤 드론 오브젝트가 남음");
                    results.Add($"PASS 과열 중 발사·정리: 과열 1초 동안 드론만 {overheatedShots}발, 방 이동 유지, 사망·해제 정리");
                });

                Arms.RunVerificationStep(results, "캡처", () =>
                {
                    tier6.ApplyEffect(pm, 1);
                    string[] names = { "down", "downright", "right", "upright", "up", "upleft", "left", "downleft" };
                    foreach (bool upgraded in new[] { false, true })
                    {
                        if (upgraded)
                        {
                            rotary.ApplyEffect(pm, 1);
                            plasma.ApplyEffect(pm, 1);
                        }
                        for (int dir = 0; dir < 8; dir++)
                        {
                            float rad = (dir * 45f - 90f) * Mathf.Deg2Rad;
                            CaptureScene(scene, pool, player, eightDir, weapon, runtime,
                                new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)), (upgraded ? "gatplasma_" : "base_") + names[dir], true);
                        }
                    }
                    results.Add("PASS 캡처: 기본·개틀링+플라즈마 × 8방향, 과열 장면");
                });
            }
            finally
            {
                if (runtime != null)
                {
                    runtime.SetEscortVerificationOverrides(null, null);
                    Arms.InvokeOptionalLifecycle(runtime, "OnDestroy");
                }
                if (weapon != null) Arms.InvokeOptionalLifecycle(weapon, "OnDestroy");
                if (pm != null)
                {
                    // 편집 모드에서는 자동으로 불리지 않으므로 사망 이벤트 구독을 직접 해제합니다.
                    Arms.InvokeOptionalLifecycle(pm, "OnDisable");
                    Arms.InvokeOptionalLifecycle(pm, "OnDestroy");
                }
                Object.DestroyImmediate(weaponData);
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);
                if (previousScene.IsValid()) SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static List<T> FindActive<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(false)).ToList();

        private static List<CollisionObject> FindShots(Scene scene) => FindActive<CollisionObject>(scene);

        private static void ReturnFlashes(Scene scene, ObjectPoolManager pool)
        {
            foreach (SpriteMuzzleFlashEffect flash in FindActive<SpriteMuzzleFlashEffect>(scene))
                pool.ReturnToPool(flash.name.Replace("(Clone)", "").Trim(), flash.gameObject);
        }

        /// <summary>몇 발을 실제 순서대로 진행한 뒤 게임 도트 배율 4배로 캡처합니다.</summary>
        private static void CaptureScene(
            Scene scene, ObjectPoolManager pool, GameObject player, PlayerEightDirectionSprite eightDir,
            ValkyrieWeapon weapon, ValkyrieRelicRuntime runtime, Vector2 aim, string fileName, bool weaponFires)
        {
            const float Dt = 1f / 60f;
            Vector3 target = player.transform.position + (Vector3)(aim.normalized * 6f);
            eightDir.SetAimOverrideForVerification(aim);
            eightDir.SyncDirectionNow(aim);
            runtime.SetEscortVerificationOverrides(false, target);
            for (int i = 0; i < 60; i++)
            {
                weapon.SyncPoseAndVisuals(Dt);
                runtime.StepSimulation(Dt);
            }
            runtime.SetEscortVerificationOverrides(true, target);
            for (int i = 0; i < 40; i++)
            {
                ReturnFlashes(scene, pool);
                foreach (CollisionObject shot in FindShots(scene))
                {
                    shot.transform.position += (Vector3)(shot.GetComponent<Rigidbody2D>().velocity * Dt);
                    ValkyrieProjectileSortingOrder order = shot.GetComponent<ValkyrieProjectileSortingOrder>();
                    if (order != null) order.StepSortingCheck();
                }
                if (weaponFires && i % 8 == 0)
                {
                    Arms.ResetWeaponCooldown(weapon);
                    weapon.Attack(aim, target);
                }
                weapon.SyncPoseAndVisuals(Dt);
                runtime.StepSimulation(Dt);
                // 드론 불꽃이 보이는 프레임에서 멈춥니다.
                if (i > 24 && FindActive<SpriteMuzzleFlashEffect>(scene).Any(f => f.name.StartsWith("ValkyrieEscort"))) break;
            }

            GameObject lightObject = new GameObject("CaptureLight");
            Light2D light = lightObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            Camera camera = new GameObject("CaptureCamera").AddComponent<Camera>();
            camera.transform.position = player.transform.position + new Vector3(0f, 0.3f, -10f);
            camera.orthographic = true;
            camera.orthographicSize = 2.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.3f, 0.34f, 0.36f, 1f);
            RenderTexture rt = new RenderTexture(800, 640, 24, RenderTextureFormat.ARGB32);
            Texture2D texture = new Texture2D(800, 640, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                texture.ReadPixels(new Rect(0, 0, 800, 640), 0, 0);
                texture.Apply();
                Directory.CreateDirectory(OutputDir + "/capture");
                File.WriteAllBytes($"{OutputDir}/capture/{fileName}.png", texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(texture);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(lightObject);
                ReturnFlashes(scene, pool);
                foreach (CollisionObject shot in FindShots(scene)) pool.ReturnToPool(shot.poolTag, shot.gameObject);
            }
        }
    }
}

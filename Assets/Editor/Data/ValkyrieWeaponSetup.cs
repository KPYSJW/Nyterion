using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Systems;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.UI.Test;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class ValkyrieWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Valkyrie.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Valkyrie.prefab";
        public const string ProjectilePrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieProj.prefab";
        public const string MuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieMuzzle.prefab";
        public const string HitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieHit.prefab";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Valkyrie";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Valkyrie";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Valkyrie";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Valkyrie";
        private const string DefaultFireSoundPath = "Assets/Nytherion/Audio/Weapons/WhiteWing_Fire.wav";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string LegendaryPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/Legendary_Weapon.asset";
        private const string WeaponGachaTablePath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/WeaopnGachaTable.asset";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string OutlawDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset";
        private const string OutputDir = "output/valkyrie";
        private const string RequestFile = OutputDir + "/setup.request";

        private const float PixelsPerUnit = 32f;
        private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.583333f);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 MuzzlePivot = new Vector2(0.125f, 0.5f);

        private static readonly float[] BulletFrameDurations = { 0.06f, 0.06f };
        private static readonly float[] MuzzleFrameDurations = { 0.035f, 0.035f, 0.035f, 0.035f };
        private static readonly float[] HitFrameDurations = { 0.04f, 0.04f, 0.04f, 0.04f, 0.04f };

        private static readonly string[] BodySheetNames =
        {
            "Valkyrie_Back_Down.png",
            "Valkyrie_Back_DownRight.png",
            "Valkyrie_Back_Right.png",
            "Valkyrie_Back_UpRight.png",
            "Valkyrie_Back_Up.png",
            "Valkyrie_Front_Down.png",
            "Valkyrie_Front_DownRight.png",
            "Valkyrie_Front_Right.png",
            "Valkyrie_Front_UpRight.png",
            "Valkyrie_Front_Up.png"
        };

        static ValkyrieWeaponSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile))
            {
                return;
            }

            string request = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
            Directory.CreateDirectory(OutputDir);

            try
            {
                if (request == "verify")
                {
                    VerifyAll();
                }
                else if (request == "all")
                {
                    CreateAssets();
                    VerifyAll();
                }
                else
                {
                    CreateAssets();
                }
            }
            catch (Exception error)
            {
                string targetLog = request == "verify" || (request == "all" && File.Exists(OutputDir + "/setup.txt"))
                    ? OutputDir + "/verification.txt"
                    : OutputDir + "/setup.txt";
                File.WriteAllText(targetLog, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Valkyrie/발키리 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("발키리(Valkyrie) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            EnsureFolder(AnimationFolder);

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO legendaryPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(LegendaryPoolPath);
            if (spriteMaterial == null || database == null || legendaryPool == null)
            {
                throw new InvalidOperationException("Sprites-Default, ItemDatabaseSO 또는 Legendary_Weapon 풀을 찾을 수 없습니다.");
            }

            string[] originalDatabaseLines = File.ReadAllLines(DatabasePath);
            string[] originalPoolLines = File.ReadAllLines(LegendaryPoolPath);

            // 1. 몸체 10시트(96x96 x 5프레임, 피벗 0.5/0.583333), 그림자, 아이콘 임포트
            Sprite[] backDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_Down.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] backDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_DownRight.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] backRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_Right.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] backUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_UpRight.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] backUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Back_Up.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] frontDown = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_Down.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] frontDownRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_DownRight.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] frontRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_Right.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] frontUpRight = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_UpRight.png", new Vector2Int(96, 96), BodyPivot);
            Sprite[] frontUp = ImportSheet($"{WeaponSpriteFolder}/Valkyrie_Front_Up.png", new Vector2Int(96, 96), BodyPivot);

            Sprite shadowSprite = ImportSingle($"{WeaponSpriteFolder}/Valkyrie_Shadow.png", CenterPivot);
            Sprite iconSprite = ImportSingle($"{WeaponIconFolder}/Valkyrie_Icon.png", CenterPivot);

            if (backDown.Length != 5 || backDownRight.Length != 5 || backRight.Length != 5 || backUpRight.Length != 5 || backUp.Length != 5 ||
                frontDown.Length != 5 || frontDownRight.Length != 5 || frontRight.Length != 5 || frontUpRight.Length != 5 || frontUp.Length != 5 ||
                shadowSprite == null || iconSprite == null)
            {
                throw new InvalidOperationException("발키리 몸체/그림자/아이콘 스프라이트 임포트 실패");
            }

            // 2. VFX 스프라이트 임포트
            Sprite[] muzzleFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Muzzle.png", new Vector2Int(24, 24), MuzzlePivot);
            Sprite[] bulletFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Bullet.png", new Vector2Int(18, 10), CenterPivot);
            Sprite[] hitFrames = ImportSheet($"{VfxSpriteFolder}/Valkyrie_Hit.png", new Vector2Int(28, 28), CenterPivot);

            if (muzzleFrames.Length != 4 || bulletFrames.Length != 2 || hitFrames.Length != 5)
            {
                throw new InvalidOperationException(
                    $"발키리 VFX 프레임 수 불일치 (muzzle={muzzleFrames.Length}, bullet={bulletFrames.Length}, hit={hitFrames.Length})");
            }

            // 3. 애니메이션 클립 및 컨트롤러 생성
            AnimatorController bulletController = CreateTimedAnimation(
                "ValkyrieBullet", bulletFrames, BulletFrameDurations, true, null, out _);
            AnimatorController muzzleController = CreateTimedAnimation(
                "ValkyrieMuzzle", muzzleFrames, MuzzleFrameDurations, false, nameof(SpriteMuzzleFlashEffect.AnimationFinished), out AnimationClip muzzleClip);
            AnimatorController hitController = CreateTimedAnimation(
                "ValkyrieHit", hitFrames, HitFrameDurations, false, nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

            // 4. 적중·총구·투사체 프리팹 생성/갱신 (PPU 32 기준 1배)
            GameObject hitPrefab = CreateOrUpdatePrefab(HitPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = hitFrames[0];
                renderer.sharedMaterial = spriteMaterial;
                renderer.color = Color.white;
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = hitController;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;

                PooledVFXAnimationEvent pooled = EnsureComponent<PooledVFXAnimationEvent>(root);
                SerializedObject so = new SerializedObject(pooled);
                so.FindProperty("poolTag").stringValue = "ValkyrieHit";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject muzzlePrefab = CreateOrUpdatePrefab(MuzzlePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = muzzleFrames[0];
                renderer.sharedMaterial = spriteMaterial;
                renderer.color = Color.white;
                renderer.flipX = false;
                renderer.flipY = false;
                renderer.enabled = true;

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = muzzleController;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = false;

                SpriteMuzzleFlashEffect flash = EnsureComponent<SpriteMuzzleFlashEffect>(root);
                SerializedObject so = new SerializedObject(flash);
                so.FindProperty("animationClip").objectReferenceValue = muzzleClip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                // 드론은 스케일 1배이며 루트 SpriteRenderer가 없으므로 inheritMuzzleTransform=true로
                // 첫 자식(Shadow = player-2) 기준 sortingOrderOffset=4(player+2)와 총구 회전을 함께 동기화합니다.
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 4;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject projectilePrefab = CreateOrUpdatePrefab(ProjectilePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one;
                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = bulletFrames[0];
                renderer.sharedMaterial = spriteMaterial;
                renderer.color = Color.white;

                Animator animator = EnsureComponent<Animator>(root);
                animator.runtimeAnimatorController = bulletController;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                Rigidbody2D body = EnsureComponent<Rigidbody2D>(root);
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                CircleCollider2D strayCircle = root.GetComponent<CircleCollider2D>();
                if (strayCircle != null) Object.DestroyImmediate(strayCircle);

                // 탄환 그림(18x10 @ 32 PPU, 실탄 약 0.5x0.2 월드 유닛)에 맞춘 가로 캡슐 트리거
                CapsuleCollider2D collider = EnsureComponent<CapsuleCollider2D>(root);
                collider.isTrigger = true;
                collider.direction = CapsuleDirection2D.Horizontal;
                collider.offset = Vector2.zero;
                collider.size = new Vector2(0.5f, 0.2f);

                CollisionObject collision = EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = hitPrefab;
                collision.poolTag = "ValkyrieProj";
                collision.alignHitEffectToIncomingDirection = true;

                AutoReturnToPool lifetime = EnsureComponent<AutoReturnToPool>(root);
                SerializedObject so = new SerializedObject(lifetime);
                so.FindProperty("poolTag").stringValue = "ValkyrieProj";
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 5. WeaponData 에셋 생성/갱신 (uniqueID 및 기존 GUID 보존)
            WeaponData data = LoadOrCreateWeaponData(iconSprite);
            data.weaponSprite = iconSprite;
            data.icon = iconSprite;
            data.projectilePrefab = projectilePrefab;
            data.fireEffectPrefab = muzzlePrefab;
            data.hitEffectPrefab = hitPrefab;
            data.minimumRarity = Rarity.Legendary;
            data.sortingOrderOffset = -2;
            data.visualScale = 1f;
            data.visualPositionOffset = Vector3.zero;
            data.spriteRotationOffset = 0f;
            data.firePointOffset = Vector3.zero;
            data.useStaffRecoil = false;
            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1f;
            data.inventoryIconScale = 1f;
            data.inventoryIconSizeMultiplier = 1f;
            data.isArchivable = true;
            if (data.fireSound == null)
            {
                data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            }
            if (data.fireSoundVolume > 0.45f || data.fireSoundVolume <= 0f)
            {
                data.fireSoundVolume = 0.4f;
            }

            // 6. 드론 무기 프리팹 생성/갱신
            GameObject weaponPrefab = CreateOrUpdatePrefab(WeaponPrefabPath, root =>
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                SpriteRenderer strayRootRenderer = root.GetComponent<SpriteRenderer>();
                if (strayRootRenderer != null) Object.DestroyImmediate(strayRootRenderer);

                // 자식 순서 고정: Shadow(기준 -2), Back(-1), Front(+1)
                Transform shadowTransform = EnsureChild(root.transform, "Shadow");
                shadowTransform.SetSiblingIndex(0);
                shadowTransform.localPosition = Vector3.zero;
                shadowTransform.localRotation = Quaternion.identity;
                shadowTransform.localScale = Vector3.one;
                SpriteRenderer shadowRenderer = EnsureComponent<SpriteRenderer>(shadowTransform.gameObject);
                shadowRenderer.sprite = shadowSprite;
                shadowRenderer.sharedMaterial = spriteMaterial;
                shadowRenderer.color = Color.white;
                shadowRenderer.sortingOrder = -2;

                Transform backTransform = EnsureChild(root.transform, "Back");
                backTransform.SetSiblingIndex(1);
                backTransform.localPosition = Vector3.zero;
                backTransform.localRotation = Quaternion.identity;
                backTransform.localScale = Vector3.one;
                SpriteRenderer backRenderer = EnsureComponent<SpriteRenderer>(backTransform.gameObject);
                backRenderer.sprite = backRight[0];
                backRenderer.sharedMaterial = spriteMaterial;
                backRenderer.color = Color.white;
                backRenderer.sortingOrder = -1;

                Transform frontTransform = EnsureChild(root.transform, "Front");
                frontTransform.SetSiblingIndex(2);
                frontTransform.localPosition = Vector3.zero;
                frontTransform.localRotation = Quaternion.identity;
                frontTransform.localScale = Vector3.one;
                SpriteRenderer frontRenderer = EnsureComponent<SpriteRenderer>(frontTransform.gameObject);
                frontRenderer.sprite = frontRight[0];
                frontRenderer.sharedMaterial = spriteMaterial;
                frontRenderer.color = Color.white;
                frontRenderer.sortingOrder = 1;

                ValkyrieWeapon.GetMuzzleLocalOffsets(ValkyrieFacing.Right, false, out Vector2 leftDefault, out Vector2 rightDefault);

                Transform leftMuzzle = EnsureChild(root.transform, "LeftMuzzle");
                leftMuzzle.SetSiblingIndex(3);
                leftMuzzle.localPosition = new Vector3(leftDefault.x, leftDefault.y, 0f);
                leftMuzzle.localRotation = Quaternion.identity;
                leftMuzzle.localScale = Vector3.one;

                Transform rightMuzzle = EnsureChild(root.transform, "RightMuzzle");
                rightMuzzle.SetSiblingIndex(4);
                rightMuzzle.localPosition = new Vector3(rightDefault.x, rightDefault.y, 0f);
                rightMuzzle.localRotation = Quaternion.identity;
                rightMuzzle.localScale = Vector3.one;

                ValkyrieWeapon weapon = EnsureComponent<ValkyrieWeapon>(root);
                weapon.weaponData = data;
                weapon.firePoint = leftMuzzle;

                SerializedObject so = new SerializedObject(weapon);
                so.FindProperty("shadowRenderer").objectReferenceValue = shadowRenderer;
                so.FindProperty("backRenderer").objectReferenceValue = backRenderer;
                so.FindProperty("frontRenderer").objectReferenceValue = frontRenderer;
                so.FindProperty("leftMuzzle").objectReferenceValue = leftMuzzle;
                so.FindProperty("rightMuzzle").objectReferenceValue = rightMuzzle;
                so.FindProperty("shadowSprite").objectReferenceValue = shadowSprite;
                SetObjectArray(so.FindProperty("backDownFrames"), backDown);
                SetObjectArray(so.FindProperty("backDownRightFrames"), backDownRight);
                SetObjectArray(so.FindProperty("backRightFrames"), backRight);
                SetObjectArray(so.FindProperty("backUpRightFrames"), backUpRight);
                SetObjectArray(so.FindProperty("backUpFrames"), backUp);
                SetObjectArray(so.FindProperty("frontDownFrames"), frontDown);
                SetObjectArray(so.FindProperty("frontDownRightFrames"), frontDownRight);
                SetObjectArray(so.FindProperty("frontRightFrames"), frontRight);
                SetObjectArray(so.FindProperty("frontUpRightFrames"), frontUpRight);
                SetObjectArray(so.FindProperty("frontUpFrames"), frontUp);
                so.FindProperty("recoilFrameDuration").floatValue = 0.05f;
                so.FindProperty("minMuzzleAimDistance").floatValue = 0.6f;
                so.FindProperty("shotConvergeDistance").floatValue = 36f;
                so.FindProperty("bobAmplitude").floatValue = 0.045f;
                so.FindProperty("bobPeriod").floatValue = 1.6f;
                so.FindProperty("shadowMaxShrink").floatValue = 0.06f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            data.weaponPrefab = weaponPrefab.GetComponent<ValkyrieWeapon>();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 7. ItemDatabaseSO 및 Legendary_Weapon 중복 없이 등록 (기존 항목 무변경 보존)
            if (!database.allItems.Contains(data))
            {
                database.allItems.Add(data);
                EditorUtility.SetDirty(database);
            }

            if (!legendaryPool.items.Any(entry => entry.item == data))
            {
                legendaryPool.items.Add(new GachaItemRate { item = data, weight = 100 });
                EditorUtility.SetDirty(legendaryPool);
            }

            AssetDatabase.SaveAssets();
            RestorePreservedLines(DatabasePath, originalDatabaseLines);
            RestorePreservedLines(LegendaryPoolPath, originalPoolLines);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 발키리(Valkyrie) 에셋 생성 및 DB/전설 무기 풀 등록 완료\n" +
                $"Data={DataPath} (ID={data.ID}, MinRarity={data.minimumRarity})\n" +
                $"FireSound={(data.fireSound != null ? data.fireSound.name : "null")} (vol={data.fireSoundVolume:F2})\n" +
                $"WeaponPrefab={WeaponPrefabPath}, Proj={ProjectilePrefabPath}, Muzzle={MuzzlePrefabPath}, Hit={HitPrefabPath}\n";
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[ValkyrieWeaponSetup] " + summary, data);
        }

        [MenuItem("Tools/Nytherion/Valkyrie/발키리 전체 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
            {
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            List<string> results = new List<string>();

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("Valkyrie.asset을 찾을 수 없습니다.");

            VerifyAssetsAndRegistrations(data, results);
            VerifyGameplayAndBehaviors(data, results);
            VerifyShopGachaAndDebugPanel(data, results);

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);
            Debug.Log("[ValkyrieWeaponSetup] 검증 완료:\n" + report, data);
        }

        private static void VerifyAssetsAndRegistrations(WeaponData data, List<string> results)
        {
            // DB & 전설 풀 등록 각 정확히 1회
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO legendaryPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(LegendaryPoolPath);
            GachaTableSO weaponGachaTable = AssetDatabase.LoadAssetAtPath<GachaTableSO>(WeaponGachaTablePath);

            int dbCount = database != null ? database.allItems.Count(item => item == data) : 0;
            int poolCount = legendaryPool != null ? legendaryPool.items.Count(entry => entry.item == data) : 0;
            if (dbCount != 1) throw new InvalidOperationException($"ItemDatabaseSO 등록 횟수 오류: {dbCount}");
            if (poolCount != 1) throw new InvalidOperationException($"Legendary_Weapon 풀 등록 횟수 오류: {poolCount}");
            if (weaponGachaTable == null || !weaponGachaTable.gachaPools.Contains(legendaryPool))
                throw new InvalidOperationException("WeaopnGachaTable이 Legendary_Weapon 풀을 참조하지 않습니다.");

            int totalWeight = weaponGachaTable.gachaPools.Where(p => p != null && p.HasValidItems()).Sum(p => p.drawWeight);
            results.Add($"PASS DB/전설 풀 등록: ItemDatabaseSO={dbCount}회, Legendary_Weapon={poolCount}회 (전체 항목={legendaryPool.items.Count}개, WeaopnGachaTable 참조 확인, 전설 가중치={legendaryPool.drawWeight}/{totalWeight})");

            // 데이터 스펙 & 참조 검증
            if (data.weaponPrefab == null || !(data.weaponPrefab is ValkyrieWeapon))
                throw new InvalidOperationException("weaponPrefab 누락 또는 타입 불일치");
            if (data.projectilePrefab == null || data.fireEffectPrefab == null || data.hitEffectPrefab == null)
                throw new InvalidOperationException("투사체/총구/적중 프리팹 참조 누락");
            if (data.fireSound == null || data.fireSoundVolume > 0.45f)
                throw new InvalidOperationException($"발사음 누락 또는 볼륨 초과: {data.fireSoundVolume}");
            if (data.minimumRarity != Rarity.Legendary)
                throw new InvalidOperationException($"minimumRarity 불일치: {data.minimumRarity}");
            if (Mathf.Abs(data.damage - 4.5f) > 0.001f || Mathf.Abs(data.cooldown - 0.18f) > 0.001f ||
                Mathf.Abs(data.range - 12f) > 0.001f || Mathf.Abs(data.projectileSpeed - 16f) > 0.001f)
                throw new InvalidOperationException("기본 스탯(4.5 / 0.18 / 12 / 16) 불일치");
            if (data.useDiagonalIcon || data.useStaffRecoil || Mathf.Abs(data.visualScale - 1f) > 0.001f ||
                data.visualPositionOffset != Vector3.zero)
                throw new InvalidOperationException("아이콘/반동/배율/오프셋 설정 불일치");

            WeaponData outlawData = AssetDatabase.LoadAssetAtPath<WeaponData>(OutlawDataPath);
            if (outlawData != null &&
                (Mathf.Abs(data.iconSlotScale - outlawData.iconSlotScale) > 0.001f ||
                 Mathf.Abs(data.inventoryIconScale - outlawData.inventoryIconScale) > 0.001f ||
                 Mathf.Abs(data.inventoryIconSizeMultiplier - outlawData.inventoryIconSizeMultiplier) > 0.001f))
            {
                throw new InvalidOperationException("아이콘 배율이 Outlaw와 일치하지 않습니다.");
            }

            // 프리팹 누락 참조 0건
            foreach (Object asset in new Object[]
            {
                data, data.weaponPrefab.gameObject, data.projectilePrefab, data.fireEffectPrefab, data.hitEffectPrefab
            })
            {
                AssertNoMissingObjectReferences(asset);
            }

            // 프리팹 배율 1배 및 콜라이더/적중 회전 옵션 검증
            CapsuleCollider2D projCol = data.projectilePrefab.GetComponent<CapsuleCollider2D>();
            CollisionObject projCollision = data.projectilePrefab.GetComponent<CollisionObject>();
            PooledVFXAnimationEvent hitPooled = data.hitEffectPrefab.GetComponent<PooledVFXAnimationEvent>();
            if (data.projectilePrefab.transform.localScale != Vector3.one ||
                data.fireEffectPrefab.transform.localScale != Vector3.one ||
                data.hitEffectPrefab.transform.localScale != Vector3.one)
            {
                throw new InvalidOperationException("프리팹 스케일이 1배가 아닙니다.");
            }
            if (projCol == null || !projCol.isTrigger || projCol.direction != CapsuleDirection2D.Horizontal ||
                Vector2.Distance(projCol.size, new Vector2(0.5f, 0.2f)) > 0.001f)
            {
                throw new InvalidOperationException("투사체 콜라이더가 가로 0.5x0.2 트리거가 아닙니다.");
            }
            if (projCollision == null || !projCollision.alignHitEffectToIncomingDirection ||
                hitPooled == null || hitPooled.UseUprightTravelDirection)
            {
                throw new InvalidOperationException("적중 이펙트 진행 반대 방향 정렬 설정 불일치");
            }
            results.Add($"PASS 프리팹/데이터 참조: 누락 0건, 스케일 1배, 탄환 콜라이더=Capsule(0.5x0.2), alignHitEffectToIncomingDirection=true, useUprightTravelDirection=false, 발사음={data.fireSound.name}(vol={data.fireSoundVolume:F2}), uniqueID={data.ID}");

            // 임포트 설정 및 몸체 시트 6장 x 5프레임 + 피벗 (0.5, 0.583333) 검증
            string[] allPngs = Directory.GetFiles(WeaponSpriteFolder, "*.png")
                .Concat(Directory.GetFiles(WeaponIconFolder, "*.png"))
                .Concat(Directory.GetFiles(VfxSpriteFolder, "*.png"))
                .Select(p => p.Replace('\\', '/'))
                .ToArray();

            foreach (string png in allPngs)
            {
                TextureImporter importer = AssetImporter.GetAtPath(png) as TextureImporter;
                if (importer == null ||
                    Mathf.Abs(importer.spritePixelsPerUnit - PixelsPerUnit) > 0.01f ||
                    importer.filterMode != FilterMode.Point ||
                    importer.mipmapEnabled ||
                    importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    throw new InvalidOperationException($"임포트 설정 불일치: {png}");
                }
            }

            int verifiedBodySprites = 0;
            foreach (string sheetName in BodySheetNames)
            {
                string path = $"{WeaponSpriteFolder}/{sheetName}";
                Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (sprites.Length != 5)
                    throw new InvalidOperationException($"몸체 시트 프레임 수 오류: {sheetName}={sprites.Length}");
                foreach (Sprite sp in sprites)
                {
                    Vector2 normPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                    if (Mathf.Abs(normPivot.x - BodyPivot.x) > 0.0005f || Mathf.Abs(normPivot.y - BodyPivot.y) > 0.0005f)
                        throw new InvalidOperationException($"몸체 피벗 불일치: {sp.name} ({normPivot.x:F6}, {normPivot.y:F6})");
                    verifiedBodySprites++;
                }
            }

            Sprite[] muzzleSprites = AssetDatabase.LoadAllAssetsAtPath($"{VfxSpriteFolder}/Valkyrie_Muzzle.png").OfType<Sprite>().ToArray();
            Sprite[] bulletSprites = AssetDatabase.LoadAllAssetsAtPath($"{VfxSpriteFolder}/Valkyrie_Bullet.png").OfType<Sprite>().ToArray();
            Sprite[] hitSprites = AssetDatabase.LoadAllAssetsAtPath($"{VfxSpriteFolder}/Valkyrie_Hit.png").OfType<Sprite>().ToArray();
            if (muzzleSprites.Length != 4 || bulletSprites.Length != 2 || hitSprites.Length != 5)
                throw new InvalidOperationException("VFX 스프라이트 프레임 수 검증 실패");
            foreach (Sprite sp in muzzleSprites)
            {
                Vector2 normPivot = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                if (Mathf.Abs(normPivot.x - MuzzlePivot.x) > 0.001f || Mathf.Abs(normPivot.y - MuzzlePivot.y) > 0.001f)
                    throw new InvalidOperationException($"총구 화염 피벗 불일치: {sp.name} ({normPivot.x:F4}, {normPivot.y:F4})");
            }

            results.Add($"PASS 스프라이트/임포트 검증: PNG {allPngs.Length}종(32PPU/Point/Uncompressed/NoMip), 몸체 {BodySheetNames.Length}장×5프레임({verifiedBodySprites}장) 피벗=(0.500000, 0.583333), Muzzle 4프레임(0.125,0.5), Bullet 2프레임, Hit 5프레임");
        }

        private static void VerifyGameplayAndBehaviors(WeaponData sourceData, List<string> results)
        {
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            using var sceneCleanup = new EditorSceneCleanupScope();
            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData data = Object.Instantiate(sourceData);
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab == null) throw new InvalidOperationException("Player.prefab을 찾을 수 없습니다.");

            try
            {
                data.cooldown = 0f;
                data.fireEffectPrefab = null;
                data.fireSound = null;

                // 1. ObjectPoolManager 준비
                GameObject poolRoot = new GameObject("ValkyrieVerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                typeof(ObjectPoolManager).GetMethod("Awake", privateInstance).Invoke(pool, null);
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = data.projectilePrefab.name, prefab = data.projectilePrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = data.hitEffectPrefab.name, prefab = data.hitEffectPrefab, size = 16 }
                };
                pool.Initialize();
                foreach (CollisionObject proj in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                {
                    typeof(CollisionObject).GetMethod("Awake", privateInstance).Invoke(proj, null);
                }

                // 2. 실제 Player 프리팹을 프리뷰 씬에 배치 (BoxCharacter 스프라이트·콜라이더·WeaponPoint 포함)
                GameObject playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, preview);
                playerObj.transform.position = Vector3.zero;
                PlayerManager playerManager = playerObj.GetComponent<PlayerManager>() ?? playerObj.AddComponent<PlayerManager>();
                playerManager.currentPlayerData = ScriptableObject.CreateInstance<Nytherion.Data.ScriptableObjects.Player.PlayerData>();
                playerManager.currentPlayerData.rangedSpeed = 1f;
                playerManager.currentPlayerData.projectileSizeMultiplier = 1f;
                playerManager.currentPlayerData.extraProjectiles = 0f;

                PlayerCombat playerCombat = playerObj.GetComponent<PlayerCombat>();
                PlayerEightDirectionSprite eightDir = playerObj.GetComponent<PlayerEightDirectionSprite>();
                SpriteRenderer playerSprite = playerObj.GetComponent<SpriteRenderer>();
                Collider2D playerCollider = playerObj.GetComponent<Collider2D>();
                Rigidbody2D playerRb = playerObj.GetComponent<Rigidbody2D>();
                Transform weaponPoint = playerObj.transform.Find("WeaponPoint");
                if (playerCombat == null || eightDir == null || playerSprite == null || weaponPoint == null)
                {
                    throw new InvalidOperationException("Player.prefab 필수 컴포넌트 누락");
                }

                typeof(PlayerCombat).GetMethod("Awake", privateInstance).Invoke(playerCombat, null);
                typeof(PlayerEightDirectionSprite).GetMethod("Awake", privateInstance).Invoke(eightDir, null);
                playerSprite.sortingOrder = 2;

                // 2-A. 다른 무기(Outlaw) FireDirection 유지 vs Valkyrie FireDirection 확인
                WeaponData outlawData = AssetDatabase.LoadAssetAtPath<WeaponData>(OutlawDataPath);
                if (outlawData != null && outlawData.weaponPrefab != null)
                {
                    weaponPoint.rotation = Quaternion.Euler(0f, 0f, 45f);
                    GameObject outlawObj = (GameObject)PrefabUtility.InstantiatePrefab(outlawData.weaponPrefab.gameObject, preview);
                    outlawObj.transform.SetParent(weaponPoint, false);
                    playerCombat.currentWeapon = outlawObj.GetComponent<WeaponBase>();
                    Vector2 outlawFireDir = (Vector2)typeof(PlayerCombat).GetProperty("FireDirection", privateInstance).GetValue(playerCombat);
                    Vector2 expected45 = new Vector2(Mathf.Cos(45f * Mathf.Deg2Rad), Mathf.Sin(45f * Mathf.Deg2Rad));
                    if (playerCombat.currentWeapon.AimsDirectlyAtMouse || Vector2.Distance(outlawFireDir, expected45) > 0.001f)
                    {
                        throw new InvalidOperationException($"타 무기(Outlaw) FireDirection 변경 감지: {outlawFireDir}");
                    }
                    Object.DestroyImmediate(outlawObj);
                    playerCombat.currentWeapon = null;
                }

                // 3. Valkyrie 장착 및 초기화
                weaponPoint.localPosition = Vector3.zero;
                weaponPoint.localRotation = Quaternion.identity;
                weaponPoint.localScale = Vector3.one;

                GameObject weaponObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                weaponObj.transform.SetParent(weaponPoint, false);
                ValkyrieWeapon drone = weaponObj.GetComponent<ValkyrieWeapon>();
                typeof(ValkyrieWeapon).GetMethod("Awake", privateInstance).Invoke(drone, null);
                drone.Initialize(data);
                playerCombat.currentWeapon = drone;

                if (!drone.OverrideRotation || !drone.AimsDirectlyAtMouse)
                {
                    throw new InvalidOperationException("OverrideRotation 또는 AimsDirectlyAtMouse 설정 오류");
                }
                if (drone.ShadowRenderer == null || drone.ShadowRenderer.sprite == null ||
                    drone.ShadowRenderer.sprite == data.weaponSprite || drone.ShadowRenderer.sprite.name != "Valkyrie_Shadow")
                {
                    throw new InvalidOperationException($"그림자 스프라이트가 아이콘으로 덮였거나 누락됨: {drone.ShadowRenderer?.sprite?.name}");
                }

                // 정렬 순서 검증 (Player=2 -> Shadow=0, Back=1, Front=3)
                WeaponSortingOrderSync sortSync = drone.GetComponent<WeaponSortingOrderSync>();
                if (sortSync == null) throw new InvalidOperationException("WeaponSortingOrderSync 누락");
                typeof(WeaponSortingOrderSync).GetMethod("Awake", privateInstance).Invoke(sortSync, null);
                typeof(WeaponSortingOrderSync).GetMethod("LateUpdate", privateInstance).Invoke(sortSync, null);
                typeof(PlayerCombat).GetMethod("UpdateWeaponSortingOrder", privateInstance).Invoke(playerCombat, null);

                int pOrder = playerSprite.sortingOrder;
                if (drone.ShadowRenderer.sortingOrder != pOrder - 2 ||
                    drone.BackRenderer.sortingOrder != pOrder - 1 ||
                    drone.FrontRenderer.sortingOrder != pOrder + 1 ||
                    drone.ShadowRenderer.sortingLayerID != playerSprite.sortingLayerID ||
                    drone.BackRenderer.sortingLayerID != playerSprite.sortingLayerID ||
                    drone.FrontRenderer.sortingLayerID != playerSprite.sortingLayerID)
                {
                    throw new InvalidOperationException(
                        $"정렬 순서 불일치 (Player={pOrder}, Shadow={drone.ShadowRenderer.sortingOrder}, Back={drone.BackRenderer.sortingOrder}, Front={drone.FrontRenderer.sortingOrder})");
                }
                results.Add($"PASS 정렬 순서 & FireDirection: Player={pOrder} -> Shadow={drone.ShadowRenderer.sortingOrder}(-2), Back={drone.BackRenderer.sortingOrder}(-1), Front={drone.FrontRenderer.sortingOrder}(+1), 타 무기(Outlaw) FireDirection 유지 확인");

                // 4. 탑승 중 8방향별 시트·flipX·총구 좌표 검증 (0:Down, 4:Up 포함)
                var dirChecks = new (int dirIndex, ValkyrieFacing facing, bool flipX, string backSheet, string frontSheet)[]
                {
                    (0, ValkyrieFacing.Down,      false, "Valkyrie_Back_Down",      "Valkyrie_Front_Down"),
                    (1, ValkyrieFacing.DownRight, false, "Valkyrie_Back_DownRight", "Valkyrie_Front_DownRight"),
                    (2, ValkyrieFacing.Right,     false, "Valkyrie_Back_Right",     "Valkyrie_Front_Right"),
                    (3, ValkyrieFacing.UpRight,   false, "Valkyrie_Back_UpRight",   "Valkyrie_Front_UpRight"),
                    (4, ValkyrieFacing.Up,        false, "Valkyrie_Back_Up",        "Valkyrie_Front_Up"),
                    (5, ValkyrieFacing.UpRight,   true,  "Valkyrie_Back_UpRight",   "Valkyrie_Front_UpRight"),
                    (6, ValkyrieFacing.Right,     true,  "Valkyrie_Back_Right",     "Valkyrie_Front_Right"),
                    (7, ValkyrieFacing.DownRight, true,  "Valkyrie_Back_DownRight", "Valkyrie_Front_DownRight")
                };

                foreach (var check in dirChecks)
                {
                    drone.ApplyDirectionIndex(check.dirIndex);
                    ValkyrieWeapon.GetMuzzleLocalOffsets(check.facing, check.flipX, out Vector2 expectedLeft, out Vector2 expectedRight);
                    if (drone.CurrentFacing != check.facing || drone.CurrentFlipX != check.flipX ||
                        drone.BackRenderer.flipX != check.flipX || drone.FrontRenderer.flipX != check.flipX ||
                        drone.BackRenderer.sprite.texture.name != check.backSheet ||
                        drone.FrontRenderer.sprite.texture.name != check.frontSheet ||
                        Vector2.Distance(drone.LeftMuzzle.localPosition, expectedLeft) > 0.0005f ||
                        Vector2.Distance(drone.RightMuzzle.localPosition, expectedRight) > 0.0005f)
                    {
                        throw new InvalidOperationException($"방향 {check.dirIndex} 검증 실패");
                    }
                }
                drone.ApplyDirectionIndex(2); // 다시 오른쪽으로 복구
                results.Add("PASS 8방향 시트·flipX·총구 좌표: 0(Down)/1/2/3/4(Up)(flipX=false), 5/6/7(flipX=true) 시트·총구 좌표 일치 확인");

                // 5. 좌우 교대 발사 순서, 반동(1->2 / 3->4 -> 0, 연사 재시작), 조준 보정(0.6유닛/반대방향)
                Transform[] expectedMuzzles = { drone.LeftMuzzle, drone.RightMuzzle, drone.LeftMuzzle, drone.RightMuzzle };
                int[] expectedStartFrames = { 1, 3, 1, 3 };
                for (int shot = 0; shot < 4; shot++)
                {
                    ResetWeaponCooldown(drone);
                    drone.Attack(Vector2.right, new Vector3(5f, 0f, 0f));
                    if (drone.firePoint != expectedMuzzles[shot] ||
                        drone.CurrentFrameIndex != expectedStartFrames[shot] ||
                        drone.BackRenderer.sprite.name.EndsWith($"_{expectedStartFrames[shot]}") == false ||
                        drone.FrontRenderer.sprite.name.EndsWith($"_{expectedStartFrames[shot]}") == false)
                    {
                        throw new InvalidOperationException($"발사 {shot + 1}회차 좌우 교대 또는 반동 프레임 불일치");
                    }
                    drone.StepRecoil(0.05f);
                    int secondFrame = expectedStartFrames[shot] + 1;
                    if (drone.CurrentFrameIndex != secondFrame ||
                        !drone.BackRenderer.sprite.name.EndsWith($"_{secondFrame}") ||
                        !drone.FrontRenderer.sprite.name.EndsWith($"_{secondFrame}"))
                    {
                        throw new InvalidOperationException($"발사 {shot + 1}회차 반동 2단계 불일치");
                    }
                    drone.StepRecoil(0.06f);
                    if (drone.CurrentFrameIndex != 0)
                        throw new InvalidOperationException($"발사 {shot + 1}회차 반동 복귀 실패");
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int alternatingShots);
                if (alternatingShots != 4) throw new InvalidOperationException($"4회 발사 투사체 수 불일치: {alternatingShots}");

                // 연사(<0.1초) 재시작 + 근거리(0.6유닛 이내) 조준 보정 확인
                ResetWeaponCooldown(drone);
                drone.Attack(Vector2.right, new Vector3(0.4f, 0f, 0f)); // 플레이어(0,0)->마우스(0.4,0)=+X, LeftMuzzle(0.55,0.05)->마우스(-0.15,-0.05)=반대+근거리
                CollisionObject nearBullet = poolRoot.GetComponentsInChildren<CollisionObject>(true).First(c => c.gameObject.activeSelf);
                Vector2 nearVel = nearBullet.GetComponent<Rigidbody2D>().velocity.normalized;
                if (Vector2.Dot(nearVel, Vector2.right) < 0.999f)
                    throw new InvalidOperationException($"근거리/반대방향 조준 보정 실패: vel={nearVel}");
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                results.Add("PASS 좌우 교대 발사·반동·조준 보정: 왼→오른→왼→오른 순번, Back/Front 동일 프레임(1→2/3→4→0), 0.6유닛 이내/반대방향 플레이어→마우스 보정 확인");

                // 6. 적중 이펙트 진행 반대 방향(+X) 정렬 검증 (오른쪽/왼쪽/대각선)
                GameObject wall = new GameObject("ValkyrieVerifyWall");
                SceneManager.MoveGameObjectToScene(wall, preview);
                wall.tag = "Wall";
                BoxCollider2D wallCollider = wall.AddComponent<BoxCollider2D>();

                Vector2[] travelDirs = { Vector2.right, Vector2.left, new Vector2(1f, 1f).normalized };
                foreach (Vector2 travelDir in travelDirs)
                {
                    wall.transform.position = (Vector3)(travelDir * 2f);
                    GameObject bullet = pool.SpawnFromPool(data.projectilePrefab, Vector3.zero, Quaternion.identity);
                    Rigidbody2D rb = bullet.GetComponent<Rigidbody2D>();
                    rb.velocity = travelDir * 16f;
                    float angle = Mathf.Atan2(travelDir.y, travelDir.x) * Mathf.Rad2Deg;
                    bullet.transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);

                    CollisionObject col = bullet.GetComponent<CollisionObject>();
                    typeof(CollisionObject).GetMethod("OnEnable", privateInstance).Invoke(col, null);
                    typeof(CollisionObject).GetMethod("OnTriggerEnter2D", privateInstance).Invoke(col, new object[] { wallCollider });

                    PooledVFXAnimationEvent activeHit = poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true)
                        .FirstOrDefault(v => v.gameObject.activeSelf);
                    if (bullet.activeSelf || activeHit == null)
                        throw new InvalidOperationException($"적중 이펙트 생성 또는 탄환 풀 반환 실패: dir={travelDir}");

                    Vector2 hitPlusX = ((Vector2)activeHit.transform.right).normalized;
                    Vector2 expectedIncoming = -travelDir.normalized;
                    if (Vector2.Dot(hitPlusX, expectedIncoming) < 0.999f)
                        throw new InvalidOperationException($"적중 이펙트 +X 방향 불일치: travel={travelDir}, hit+X={hitPlusX}, expected={expectedIncoming}");

                    pool.ReturnToPool(data.hitEffectPrefab.name, activeHit.gameObject);
                }
                results.Add("PASS 적중 이펙트 방향 및 단독 호환: 오른쪽/왼쪽/대각선 탄환 모두 적중 이펙트 +X가 진행 반대 방향과 일치(dot>0.999), 탄환 풀 반환 확인");

                // 7. 둥실거림 동기화 (캐릭터·Back·Front·좌우 총구 동일 오프셋, 루트/콜라이더 고정, 캐시 상한, 대시 감쇠)
                Vector3 initialPlayerPos = playerObj.transform.position;
                Bounds initialColliderBounds = playerCollider != null ? playerCollider.bounds : default;

                // 원본 대기 스프라이트 기준 측정 (오프셋 0 상태)
                eightDir.StepMountPose(0f, false);
                drone.SyncPoseAndVisuals(0f);
                ValkyrieWeapon.GetMuzzleLocalOffsets(drone.CurrentFacing, drone.CurrentFlipX, out Vector2 leftBaseMuzzle, out Vector2 rightBaseMuzzle);

                // 이동/대시 중에도 달리기·대시 스프라이트가 아니라 대기/깜빡임 기반인지 확인
                if (playerRb != null) playerRb.velocity = new Vector2(5f, 0f);
                bool observedNonZeroBob = false;
                float minShadowScale = 1f;
                for (int stepIdx = 0; stepIdx < 160; stepIdx++)
                {
                    eightDir.StepMountPose(0.05f, false);
                    drone.SyncPoseAndVisuals(0.05f);

                    float expectedOffset = eightDir.CurrentVerticalOffset;
                    if (Mathf.Abs(expectedOffset) > 0.001f) observedNonZeroBob = true;

                    float baseCenterY = eightDir.CurrentBaseSprite != null ? eightDir.CurrentBaseSprite.bounds.center.y : 0f;
                    float spriteShiftY = playerSprite.sprite.bounds.center.y - baseCenterY;
                    float backY = drone.BackRenderer.transform.localPosition.y;
                    float frontY = drone.FrontRenderer.transform.localPosition.y;
                    float leftMuzzleShiftY = drone.LeftMuzzle.localPosition.y - leftBaseMuzzle.y;
                    float rightMuzzleShiftY = drone.RightMuzzle.localPosition.y - rightBaseMuzzle.y;

                    if (Mathf.Abs(spriteShiftY - expectedOffset) > 0.0005f ||
                        Mathf.Abs(backY - expectedOffset) > 0.0005f ||
                        Mathf.Abs(frontY - expectedOffset) > 0.0005f ||
                        Mathf.Abs(leftMuzzleShiftY - expectedOffset) > 0.0005f ||
                        Mathf.Abs(rightMuzzleShiftY - expectedOffset) > 0.0005f)
                    {
                        throw new InvalidOperationException(
                            $"둥실거림 오프셋 불일치 (step={stepIdx}, expected={expectedOffset:F5}, sprite={spriteShiftY:F5}, back={backY:F5}, front={frontY:F5}, L={leftMuzzleShiftY:F5}, R={rightMuzzleShiftY:F5})");
                    }

                    if (drone.ShadowRenderer.transform.localPosition != Vector3.zero)
                        throw new InvalidOperationException("그림자가 바닥에 고정되지 않음");
                    minShadowScale = Mathf.Min(minShadowScale, drone.ShadowRenderer.transform.localScale.x);
                    if (drone.ShadowRenderer.transform.localScale.x < 0.935f || drone.ShadowRenderer.transform.localScale.x > 1.001f)
                        throw new InvalidOperationException($"그림자 축소 범위 초과: {drone.ShadowRenderer.transform.localScale.x}");

                    if (playerObj.transform.position != initialPlayerPos ||
                        (playerCollider != null && playerCollider.bounds != initialColliderBounds))
                    {
                        throw new InvalidOperationException("둥실거림 중 플레이어 루트 위치 또는 콜라이더가 변경됨");
                    }
                }
                int cacheCountAfterCycles = eightDir.CachedOffsetSpriteCount;
                if (!observedNonZeroBob || cacheCountAfterCycles == 0 || cacheCountAfterCycles > 64)
                {
                    throw new InvalidOperationException($"둥실거림 미작동 또는 캐시 이상: bob={observedNonZeroBob}, cache={cacheCountAfterCycles}");
                }

                // 대시 중 부드럽게 0으로 감쇠 확인
                for (int i = 0; i < 10; i++)
                {
                    eightDir.StepMountPose(0.05f, true);
                    drone.SyncPoseAndVisuals(0.05f);
                }
                if (eightDir.CurrentBobBlend > 0.001f || Mathf.Abs(eightDir.CurrentVerticalOffset) > 0.0001f)
                {
                    throw new InvalidOperationException($"대시 중 둥실거림 0 수렴 실패: blend={eightDir.CurrentBobBlend}, offset={eightDir.CurrentVerticalOffset}");
                }
                // 다시 둥실거림 오프셋이 0이 아닌 시점까지 진행해 해제 시 원본 복구를 확실히 검증
                for (int i = 0; i < 20 && Mathf.Abs(eightDir.CurrentVerticalOffset) <= 0.001f; i++)
                {
                    eightDir.StepMountPose(0.05f, false);
                    drone.SyncPoseAndVisuals(0.05f);
                }
                if (!playerSprite.sprite.name.Contains("_Bob_"))
                {
                    throw new InvalidOperationException($"둥실거림 활성 상태에서 오프셋 스프라이트 미적용: {playerSprite.sprite.name}");
                }

                results.Add($"PASS 둥실거림 동기화: 160스텝 동안 캐릭터·Back·Front·좌우 총구 오프셋 일치, 루트/콜라이더 불변, 그림자 고정(최소 스케일={minShadowScale:F3}), 캐시 상한 유지({cacheCountAfterCycles}개), 대시 중 0 수렴 확인");

                // 8. ShadowClone 복제본 검증 (렌더러 꺼짐 유지 + 파괴가 본체 탑승 자세 미해제)
                GameObject cloneObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                cloneObj.transform.SetParent(weaponPoint, false);
                ValkyrieWeapon clone = cloneObj.GetComponent<ValkyrieWeapon>();
                clone.IsCloneWeapon = true;
                clone.firePoint = drone.firePoint;
                foreach (SpriteRenderer sr in clone.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    sr.enabled = false;
                }
                typeof(ValkyrieWeapon).GetMethod("Awake", privateInstance).Invoke(clone, null);
                clone.Initialize(data);
                typeof(ValkyrieWeapon).GetMethod("LateUpdate", privateInstance).Invoke(clone, null);
                ResetWeaponCooldown(clone);
                clone.Attack(Vector2.right, new Vector3(5f, 0f, 0f));
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int cloneShots);
                if (cloneShots != 1 || clone.GetComponentsInChildren<SpriteRenderer>(true).Any(r => r.enabled))
                {
                    throw new InvalidOperationException("분신 복제본 발사 실패 또는 렌더러가 켜짐");
                }
                typeof(ValkyrieWeapon).GetMethod("OnDisable", privateInstance).Invoke(clone, null);
                typeof(ValkyrieWeapon).GetMethod("OnDestroy", privateInstance).Invoke(clone, null);
                Object.DestroyImmediate(cloneObj);
                if (!eightDir.IsMountPoseActive)
                {
                    throw new InvalidOperationException("분신 복제본 파괴가 본체 탑승 자세를 해제했습니다.");
                }
                results.Add("PASS 분신(ShadowClone) 격리: 복제본 렌더러 3개 모두 꺼짐 유지, 발사 정상, 복제본 파괴 후 본체 탑승 자세 유지 확인");

                // 9. 무기 해제 후 탑승 자세 및 원본 스프라이트 복구 확인
                typeof(ValkyrieWeapon).GetMethod("OnDisable", privateInstance).Invoke(drone, null);
                typeof(ValkyrieWeapon).GetMethod("OnDestroy", privateInstance).Invoke(drone, null);
                if (eightDir.IsMountPoseActive || Mathf.Abs(eightDir.CurrentVerticalOffset) > 0.0001f ||
                    playerSprite.sprite == null || playerSprite.sprite.name.Contains("_Bob_"))
                {
                    throw new InvalidOperationException(
                        $"무기 해제 후 탑승 자세/원본 스프라이트 복구 실패 (mounted={eightDir.IsMountPoseActive}, sprite={playerSprite.sprite?.name})");
                }
                results.Add($"PASS 무기 해제 복구: 탑승 자세 해제, 오프셋 0 복귀, 원본 스프라이트 참조 복원({playerSprite.sprite.name}) 확인");

                // 10. PlayerEightDirectionSprite 비활성(Village 등) 대체 동작 예외 없음 확인
                eightDir.enabled = false;
                GameObject fallbackWeaponObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                fallbackWeaponObj.transform.SetParent(weaponPoint, false);
                ValkyrieWeapon fallbackDrone = fallbackWeaponObj.GetComponent<ValkyrieWeapon>();
                typeof(ValkyrieWeapon).GetMethod("Awake", privateInstance).Invoke(fallbackDrone, null);
                fallbackDrone.Initialize(data);
                fallbackDrone.SyncPoseAndVisuals(0.05f);
                Object.DestroyImmediate(fallbackWeaponObj);

                Object.DestroyImmediate(playerManager.currentPlayerData);
            }
            finally
            {
                Object.DestroyImmediate(data);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void VerifyShopGachaAndDebugPanel(WeaponData valkyrieData, List<string> results)
        {
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            const BindingFlags staticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;
            Scene preview = EditorSceneManager.NewPreviewScene();

            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            if (database == null) throw new InvalidOperationException("ItemDatabaseSO 로드 실패");

            // ItemDatabase 정적 초기화 보장 (신규 등록된 Valkyrie 포함)
            FieldInfo dbInitField = typeof(ItemDatabase).GetField("isInitialized", staticNonPublic);
            FieldInfo dbTableField = typeof(ItemDatabase).GetField("itemTable", staticNonPublic);
            bool prevInit = dbInitField != null && (bool)dbInitField.GetValue(null);
            object prevTable = dbTableField?.GetValue(null);
            dbInitField?.SetValue(null, false);
            ItemDatabase.Initialize(database);

            try
            {
                // 1. ApplyRarityStats 최소 등급 보정 + 가챠 저등급 풀 차단 확인
                WeaponData clampedClone = Object.Instantiate(valkyrieData);
                try
                {
                    clampedClone.ApplyRarityStats(Rarity.Common);
                    if (clampedClone.rarity != Rarity.Legendary)
                        throw new InvalidOperationException($"ApplyRarityStats(Common) 보정 실패: {clampedClone.rarity}");
                }
                finally
                {
                    Object.DestroyImmediate(clampedClone);
                }

                GachaPoolSO tempCommonPool = ScriptableObject.CreateInstance<GachaPoolSO>();
                try
                {
                    tempCommonPool.rarity = Rarity.Common;
                    tempCommonPool.drawWeight = 100;
                    tempCommonPool.items = new List<GachaItemRate> { new GachaItemRate { item = valkyrieData, weight = 100 } };
                    if (tempCommonPool.HasValidItems() || tempCommonPool.GetRandomItem() != null)
                        throw new InvalidOperationException("저등급 가챠 풀에서 드론이 차단되지 않았습니다.");
                }
                finally
                {
                    Object.DestroyImmediate(tempCommonPool);
                }

                // 2. ShopManager: 200회 추첨(1000개 상품)에서 전설 미만 드론 0건, 전설 가중치 0일 때 드론 0건
                GameObject shopObj = new GameObject("ValkyrieVerifyShop");
                SceneManager.MoveGameObjectToScene(shopObj, preview);
                ShopManager shop = shopObj.AddComponent<ShopManager>();
                MethodInfo rollMethod = typeof(ShopManager).GetMethod("RollEquipmentWithWeights", privateInstance);
                if (rollMethod == null)
                    throw new InvalidOperationException("ShopManager.RollEquipmentWithWeights 메서드를 찾지 못했습니다.");

                Dictionary<Rarity, int> mixedWeights = new Dictionary<Rarity, int>
                {
                    { Rarity.Common, 30 },
                    { Rarity.Uncommon, 25 },
                    { Rarity.Rare, 20 },
                    { Rarity.Epic, 15 },
                    { Rarity.Legendary, 10 }
                };

                int totalRolled = 0;
                int droneLegendaryRolled = 0;
                for (int r = 0; r < 200; r++)
                {
                    var items = (List<EquipmentData>)rollMethod.Invoke(shop, new object[] { mixedWeights, ShopManager.DrawCount });
                    foreach (var entry in items)
                    {
                        totalRolled++;
                        if (entry is WeaponData w && w.ID == valkyrieData.ID)
                        {
                            if (w.rarity < Rarity.Legendary)
                                throw new InvalidOperationException($"상점에서 전설 미만 드론 생성됨: {w.rarity}");
                            droneLegendaryRolled++;
                        }
                        if (entry != null) Object.DestroyImmediate(entry);
                    }
                }

                Dictionary<Rarity, int> nonLegendaryWeights = new Dictionary<Rarity, int>
                {
                    { Rarity.Common, 40 },
                    { Rarity.Uncommon, 30 },
                    { Rarity.Rare, 20 },
                    { Rarity.Epic, 10 },
                    { Rarity.Legendary, 0 }
                };
                for (int r = 0; r < 50; r++)
                {
                    var items = (List<EquipmentData>)rollMethod.Invoke(shop, new object[] { nonLegendaryWeights, ShopManager.DrawCount });
                    foreach (var entry in items)
                    {
                        if (entry is WeaponData w && w.ID == valkyrieData.ID)
                            throw new InvalidOperationException("전설 가중치 0 상점에서 드론이 등장했습니다.");
                        if (entry != null) Object.DestroyImmediate(entry);
                    }
                }
                results.Add($"PASS 상점/가챠 최소 등급: 상점 {totalRolled}건 추첨 중 전설 미만 드론 0건(전설 드론 {droneLegendaryRolled}건), 비전설 풀 드론 0건, 저등급 가챠 풀 차단 및 ApplyRarityStats 보정 확인");

                // 3. F12 DebugPanelUI: 발키리(전설) 1개 지급 + 인벤토리 가득 찼을 때 예외 없음 + AddWeaponAllRarities/AddAllEquipment 최소 등급 준수
                GameObject invObj = new GameObject("ValkyrieVerifyInventory");
                SceneManager.MoveGameObjectToScene(invObj, preview);
                InventoryDataManager inv = invObj.AddComponent<InventoryDataManager>();
                typeof(InventoryDataManager).GetField("maxSlotCount", privateInstance)?.SetValue(inv, 25);
                inv.Initialize();

                GameObject debugObj = new GameObject("ValkyrieVerifyDebugPanel");
                SceneManager.MoveGameObjectToScene(debugObj, preview);
                DebugPanelUI debugPanel = debugObj.AddComponent<DebugPanelUI>();
                TextMeshProUGUI statusText = new GameObject("StatusText").AddComponent<TextMeshProUGUI>();
                SceneManager.MoveGameObjectToScene(statusText.gameObject, preview);
                typeof(DebugPanelUI).GetField("inventoryDataManager", privateInstance).SetValue(debugPanel, inv);
                typeof(DebugPanelUI).GetField("statusText", privateInstance).SetValue(debugPanel, statusText);

                debugPanel.AddValkyrieLegendary();
                int droneCountAfterFirst = CountValkyrieInInventory(inv, valkyrieData.ID, out Rarity firstRarity);
                if (droneCountAfterFirst != 1 || firstRarity != Rarity.Legendary || !statusText.text.Contains("지급 완료"))
                {
                    throw new InvalidOperationException($"F12 드론 지급 불일치: count={droneCountAfterFirst}, rarity={firstRarity}, status={statusText.text}");
                }

                // 모든 슬롯을 채워 인벤토리가 가득 찬 상태에서 지급 시도 -> 예외 없이 부족 메시지 확인
                int guard = 0;
                while (inv.GetEmptySlotCount() > 0 && guard++ < 100)
                {
                    debugPanel.AddValkyrieLegendary();
                }
                int countWhenFullBefore = CountValkyrieInInventory(inv, valkyrieData.ID, out _);
                debugPanel.AddValkyrieLegendary();
                int countWhenFullAfter = CountValkyrieInInventory(inv, valkyrieData.ID, out _);
                string fullStatus = statusText.text;
                if (inv.GetEmptySlotCount() != 0 || countWhenFullAfter != countWhenFullBefore || !fullStatus.Contains("부족"))
                {
                    throw new InvalidOperationException($"인벤토리 부족 처리 실패: empty={inv.GetEmptySlotCount()}, before={countWhenFullBefore}, after={countWhenFullAfter}, status={fullStatus}");
                }

                // AddWeaponAllRarities(valkyrie) -> 전설 1개만 지급 확인
                ClearInventorySlots(inv);
                debugPanel.AddWeaponAllRarities(valkyrieData);
                int allRarityCount = CountValkyrieInInventory(inv, valkyrieData.ID, out Rarity allRarityFound);
                if (allRarityCount != 1 || allRarityFound != Rarity.Legendary)
                {
                    throw new InvalidOperationException($"AddWeaponAllRarities 드론 지급 불일치: count={allRarityCount}, rarity={allRarityFound}");
                }

                // AddAllEquipment(Common) -> 드론 미지급 확인
                ClearInventorySlots(inv);
                debugPanel.AddAllEquipment(Rarity.Common);
                int commonGrantCount = CountValkyrieInInventory(inv, valkyrieData.ID, out _);
                if (commonGrantCount != 0)
                {
                    throw new InvalidOperationException($"AddAllEquipment(Common)에서 드론이 지급됨: count={commonGrantCount}");
                }

                results.Add($"PASS F12 디버그 패널: 발키리(전설) 버튼 1개 지급(전설), 인벤토리 가득 참 예외 없음('{fullStatus}'), AddWeaponAllRarities 전설 1개, AddAllEquipment(일반) 미지급 확인");
            }
            finally
            {
                if (dbInitField != null)
                {
                    dbInitField.SetValue(null, prevInit);
                }
                if (dbTableField != null)
                {
                    dbTableField.SetValue(null, prevTable);
                }
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void ClearInventorySlots(InventoryDataManager inv)
        {
            for (int i = 0; i < inv.InventoryModel.MaxSlots; i++)
            {
                var slot = inv.InventoryModel.GetItemAt(i);
                if (slot.item != null && slot.count > 0)
                {
                    inv.RemoveItemFromSlot(i, slot.count);
                }
            }
        }

        private static int CountValkyrieInInventory(InventoryDataManager inv, string valkyrieId, out Rarity lastRarity)
        {
            int count = 0;
            lastRarity = Rarity.Common;
            for (int i = 0; i < inv.InventoryModel.MaxSlots; i++)
            {
                var slot = inv.InventoryModel.GetItemAt(i);
                if (slot.item is WeaponData w && w.ID == valkyrieId)
                {
                    count++;
                    lastRarity = w.rarity;
                }
            }
            return count;
        }

        private static void ResetWeaponCooldown(WeaponBase weapon)
        {
            FieldInfo field = typeof(WeaponBase).GetField("lastAttackTime", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(weapon, Time.time - 10f);
        }

        private static void ReturnAllActiveProjectiles(GameObject poolRoot, ObjectPoolManager pool, string tag, out int count)
        {
            CollisionObject[] active = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                .Where(p => p.gameObject.activeSelf)
                .ToArray();
            count = active.Length;
            foreach (CollisionObject proj in active)
            {
                pool.ReturnToPool(tag, proj.gameObject);
            }
        }

        private static WeaponData LoadOrCreateWeaponData(Sprite iconSprite)
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(DataPath);
            if (existing != null && !(existing is WeaponData))
            {
                throw new InvalidOperationException($"기존 에셋 타입 불일치: {DataPath}");
            }

            WeaponData data = existing as WeaponData;
            if (data != null)
            {
                return data;
            }

            data = ScriptableObject.CreateInstance<WeaponData>();
            data.itemName_KR = "발키리";
            data.itemName_EN = "Valkyrie";
            data.description_KR = "올라타서 양옆의 총을 번갈아 쏘는 드론입니다.";
            data.description_EN = "A rideable drone that fires its twin guns in turn.";
            data.icon = iconSprite;
            data.weaponSprite = iconSprite;
            data.isStackable = false;
            data.maxStack = 1;
            data.baseValue = 1600;
            data.equipmentType = EquipmentType.Weapon;
            data.traits = new List<EquipmentTrait>();
            data.statModifiers = new List<Nytherion.Core.Data.StatModifier>();

            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1f;
            data.inventoryIconScale = 1f;
            data.inventoryIconSizeMultiplier = 1f;

            data.damage = 4.5f;
            data.range = 12f;
            data.cooldown = 0.18f;
            data.weaponType = WeaponType.Ranged;
            data.minimumRarity = Rarity.Legendary;
            data.projectileSpeed = 16f;
            data.extraProjectileMode = ExtraProjectileMode.Spread;
            data.maxChargeTime = 1f;
            data.chargeThresholdTime = 0.15f;
            data.fullChargeProjectileCountMultiplier = 1;
            data.requiredRelicId = string.Empty;
            data.isArchivable = true;

            data.visualScale = 1f;
            data.visualPositionOffset = Vector3.zero;
            data.spriteRotationOffset = 0f;
            data.firePointOffset = Vector3.zero;
            data.sortingOrderOffset = -2;
            data.useFixedFacingPose = false;
            data.useStaffRecoil = false;

            data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            data.fireSoundVolume = 0.4f;

            SerializedObject serialized = new SerializedObject(data);
            serialized.FindProperty("uniqueID").stringValue = Guid.NewGuid().ToString();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EnsureFolder(Path.GetDirectoryName(DataPath).Replace('\\', '/'));
            AssetDatabase.CreateAsset(data, DataPath);
            return data;
        }

        private static Sprite ImportSingle(string path, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("이미지 임포터 누락: " + path);

            ConfigureImporter(importer, SpriteImportMode.Single);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = pivot == CenterPivot
                ? (int)SpriteAlignment.Center
                : (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSheet(string path, Vector2Int cellSize, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (texture == null || importer == null)
            {
                throw new InvalidOperationException("스프라이트 시트 로드 실패: " + path);
            }

            if (texture.width % cellSize.x != 0 || texture.height % cellSize.y != 0)
            {
                throw new InvalidOperationException($"시트 크기가 셀 크기와 맞지 않습니다: {path} ({texture.width}x{texture.height})");
            }

            ConfigureImporter(importer, SpriteImportMode.Multiple);

            int columns = texture.width / cellSize.x;
            int rows = texture.height / cellSize.y;

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);
            SpriteAlignment alignment = pivot == CenterPivot
                ? SpriteAlignment.Center
                : SpriteAlignment.Custom;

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

        private static Transform EnsureChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null) return child;
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            return obj.transform;
        }

        private static void SetObjectArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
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

        private static void AssertNoMissingObjectReferences(Object asset)
        {
            if (asset is GameObject go)
            {
                foreach (Component component in go.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                    {
                        throw new InvalidOperationException($"누락된 스크립트 컴포넌트 발견: {go.name}");
                    }
                    CheckSerializedObject(component, go.name + "/" + component.GetType().Name);
                }
            }
            else if (asset != null)
            {
                CheckSerializedObject(asset, asset.name);
            }
        }

        private static void CheckSerializedObject(Object target, string label)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.GetIterator();
            bool enterChildren = true;
            while (prop.NextVisible(enterChildren))
            {
                enterChildren = true;
                if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                    prop.objectReferenceValue == null &&
                    prop.objectReferenceInstanceIDValue != 0)
                {
                    throw new InvalidOperationException($"깨진 참조(Missing) 발견: {label}.{prop.propertyPath}");
                }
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

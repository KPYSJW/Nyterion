using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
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

        [MenuItem("Tools/Nytherion/Valkyrie/발키리 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("발키리(Valkyrie) 에셋은 편집 모드에서 생성해 주세요.");
            }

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
            Debug.Log("[ValkyrieWeaponSetup] " + summary, data);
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

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

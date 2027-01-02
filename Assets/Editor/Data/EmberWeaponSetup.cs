using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Weapons;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class EmberWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Ember.asset";
        public const string WeaponPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Ember.prefab";
        private const string Art = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Ember/";
        private const string Animations = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Ember";
        private const string ProjectilePath = "Assets/Prefabs/Gameplay/Combat/Proj/EmberProj.prefab";
        private const string HitPath = "Assets/Prefabs/Gameplay/Combat/VFX/EmberHit.prefab";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string PoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/Rare_Weapon.asset";
        private const string Output = "output/ember";

        [MenuItem("Tools/Nytherion/Ember/불씨 무기 생성")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Directory.CreateDirectory(Output);
            EnsureFolder(Animations);
            var database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            var pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(PoolPath);
            if (database == null || pool == null) throw new InvalidOperationException("아이템 데이터베이스 또는 희귀 무기 뽑기 풀 누락");
            string[] originalDatabase = File.ReadAllLines(DatabasePath);

            Sprite icon = ImportSingle("Assets/Nytherion/Art/Combat/Weapons/Icons/Ember_Icon.png", new Vector2(0.5f, 0.5f));
            // 손잡이를 회전 중심으로 두고 원본의 투명 여백은 유지합니다.
            Sprite weaponSprite = ImportSingle("Assets/Nytherion/Art/Combat/Weapons/Sprites/Ember.png", new Vector2(25f / 64f, 31f / 64f));
            Sprite[] bullets = ImportSheet("EmberBullet", 56, 16);
            Sprite[] hits = ImportSheet("EmberHit", 56, 48, new Vector2(44f / 56f, 0.5f));
            Sprite[] flashes = ImportSheet("EmberMuzzle", 40, 28, new Vector2(0f, 0.5f));
            var bulletController = CreateAnimation("EmberBullet", bullets, 16f, true);
            var hitController = CreateAnimation("EmberHit", hits, 16f, false);

            GameObject hit = SaveObject(HitPath, root =>
            {
                root.AddComponent<SpriteRenderer>().sprite = hits[0];
                root.AddComponent<Animator>().runtimeAnimatorController = hitController;
                var effect = new SerializedObject(root.AddComponent<PooledVFXAnimationEvent>());
                effect.FindProperty("useUprightTravelDirection").boolValue = true;
                effect.FindProperty("additionalContactInsetPixels").floatValue = 2f;
                effect.ApplyModifiedPropertiesWithoutUndo();
            });
            GameObject projectile = SaveObject(ProjectilePath, root =>
            {
                root.transform.localScale = Vector3.one * 0.65f;
                root.AddComponent<SpriteRenderer>().sprite = bullets[0];
                root.AddComponent<Animator>().runtimeAnimatorController = bulletController;
                root.AddComponent<ProjectileRarityVisual>();
                Rigidbody2D body = root.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.freezeRotation = true;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                // 밝은 탄두에만 판정을 두어 긴 잔상이 적보다 먼저 맞지 않도록 합니다.
                CircleCollider2D collider = root.AddComponent<CircleCollider2D>();
                collider.isTrigger = true;
                collider.offset = new Vector2(0.48f, 0f);
                collider.radius = 0.09f;
                CollisionObject collision = root.AddComponent<CollisionObject>();
                collision.hitEffectPrefab = hit;
                var serialized = new SerializedObject(collision);
                serialized.FindProperty("alignHitEffectToIncomingDirection").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var lifetime = new SerializedObject(root.AddComponent<AutoReturnToPool>());
                lifetime.FindProperty("returnDelay").floatValue = 2f;
                lifetime.ApplyModifiedPropertiesWithoutUndo();
            });

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            bool created = data == null;
            if (created)
            {
                data = ScriptableObject.CreateInstance<WeaponData>();
                data.damage = 10f;
                data.cooldown = 0.45f;
                data.range = 12f;
                data.projectileSpeed = 16f;
                data.maxChargeTime = 1f;
                data.chargeThresholdTime = 0.15f;
                data.isStackable = false;
                data.maxStack = 1;
                data.baseValue = 150;
                // 최초 생성 기본값만 지정하며 이후 Inspector에서 조정한 착용 값을 보존합니다.
                data.visualScale = 0.7f;
                data.visualPositionOffset = new Vector3(-0.5f, -0.1f, 0f);
                data.useStaffRecoil = true;
                AssetDatabase.CreateAsset(data, DataPath);
            }
            data.itemName_KR = "불씨";
            data.itemName_EN = "Ember";
            data.description_KR = "단일 대상을 타격하는 탄환을 발사하며, 충전하면 여러 발을 흩뿌립니다.";
            data.description_EN = "Fires a single-target bullet; charging releases a spread of shots.";
            data.icon = icon;
            data.weaponSprite = weaponSprite;
            data.weaponType = WeaponType.Ranged;
            data.useDiagonalIcon = false;
            data.iconSlotScale = 1f;
            data.sortingOrderOffset = 5;
            data.firePointOffset = new Vector3(0.56f, 0.05f, 0f);
            data.projectilePrefab = projectile;
            data.hitEffectPrefab = hit;
            data.extraProjectileMode = ExtraProjectileMode.Spread;
            data.requiredRelicId = string.Empty;
            // ChargedSpreadWeapon에서 충전량에 따라 1~5발을 결정합니다.
            data.fullChargeProjectileCountMultiplier = 1;
            GameObject muzzle = WeaponFireEffectAssets.CreateAndAssign(data, flashes, 0, flashes.Length - 1, 20f, 0.8f,
                Vector3.zero, "Assets/Prefabs/Gameplay/Combat/VFX/EmberMuzzle.prefab", Animations);
            string muzzlePath = AssetDatabase.GetAssetPath(muzzle);
            GameObject muzzleContents = PrefabUtility.LoadPrefabContents(muzzlePath);
            try
            {
                muzzleContents.GetComponent<SpriteRenderer>().flipX = false;
                var effect = new SerializedObject(muzzleContents.GetComponent<SpriteMuzzleFlashEffect>());
                effect.FindProperty("preserveVerticalOrientation").boolValue = true;
                effect.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(muzzleContents, muzzlePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(muzzleContents); }
            GameObject weapon = SaveObject(WeaponPath, root =>
            {
                root.AddComponent<SpriteRenderer>().sprite = weaponSprite;
                root.AddComponent<WeaponCrossbowRecoil>();
                var component = root.AddComponent<ChargedSpreadWeapon>();
                component.weaponData = data;
                component.maxProjectileCount = 5;
                component.spreadAngle = 45f;
                Transform firePoint = new GameObject("FirePoint").transform;
                firePoint.SetParent(root.transform, false);
                firePoint.localPosition = data.firePointOffset;
                component.firePoint = firePoint;
            });
            data.weaponPrefab = weapon.GetComponent<ChargedSpreadWeapon>();
            EditorUtility.SetDirty(data);
            if (!database.allItems.Contains(data)) { database.allItems.Add(data); EditorUtility.SetDirty(database); }
            if (!pool.items.Any(entry => entry.item == data))
            {
                pool.items.Add(new GachaItemRate { item = data, weight = 100 });
                EditorUtility.SetDirty(pool);
            }
            AssetDatabase.SaveAssets();
            // 기존 누락 참조를 Unity가 이번 저장에서 지우지 않도록 보존합니다.
            string[] saved = File.ReadAllLines(DatabasePath);
            for (int i = 0; i < Mathf.Min(saved.Length, originalDatabase.Length); i++)
                if (originalDatabase[i].StartsWith("  - {fileID: 11400000, guid:") && saved[i] == "  - {fileID: 0}")
                    saved[i] = originalDatabase[i];
            File.WriteAllLines(DatabasePath, saved);
            if (bullets.Length != 8 || hits.Length != 8 || flashes.Length != 8 ||
                data.weaponPrefab == null || data.projectilePrefab == null || data.fireEffectPrefab == null)
                throw new InvalidOperationException("불씨 프레임 또는 프리팹 연결 검증 실패");
            RangedProjectileTierSetup.ReapplyIfTierAssetsExist("Ember");
            File.WriteAllText(Output + "/setup.txt", "PASS 불씨 생성 및 아이템/희귀 뽑기 등록\n" +
                "일반 1발 / 충전량에 따라 최대 5발, 45도 산탄 / 유물 없이 차징\n" +
                "총알·타격·머즐 각각 8프레임 / 탄두 충돌체·비관통·풀 반환 연결\n");
            Debug.Log("[EmberWeaponSetup] 불씨 무기 생성 및 에셋 참조 검증 완료", data);
        }

        private static Sprite ImportSingle(string path, Vector2 pivot)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureImporter(importer);
            importer.spriteImportMode = SpriteImportMode.Single;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ImportSheet(string name, int width, int height, Vector2? pivot = null)
        {
            string path = Art + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            WeaponFireEffectAssets.SliceGrid(AssetDatabase.LoadAssetAtPath<Texture2D>(path), new Vector2Int(width, height), 32f);
            if (pivot.HasValue)
            {
                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var provider = factory.GetSpriteEditorDataProviderFromObject(AssetImporter.GetAtPath(path));
                provider.InitSpriteEditorDataProvider();
                var rects = provider.GetSpriteRects();
                foreach (var rect in rects)
                {
                    rect.alignment = SpriteAlignment.Custom;
                    rect.pivot = name == "EmberHit" ? ReadContactPivot(path, rect.rect) : pivot.Value;
                }
                provider.SetSpriteRects(rects);
                provider.Apply();
                ((TextureImporter)AssetImporter.GetAtPath(path)).SaveAndReimport();
            }
            return WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }

        private static Vector2 ReadContactPivot(string path, Rect rect)
        {
            // 원본 PNG를 메모리에서 읽어 임포터의 읽기 가능 설정과 스프라이트 ID를 유지합니다.
            Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException("타격 이미지 읽기 실패");
                int width = Mathf.RoundToInt(rect.width), height = Mathf.RoundToInt(rect.height);
                for (int x = width - 1; x >= 0; x--)
                {
                    int contactY = -1;
                    for (int y = 0; y < height; y++)
                    {
                        if (source.GetPixel((int)rect.x + x, (int)rect.y + y).a <= 0f) continue;
                        if (contactY < 0 || Mathf.Abs(y + 0.5f - height * 0.5f) < Mathf.Abs(contactY + 0.5f - height * 0.5f))
                            contactY = y;
                    }
                    if (contactY >= 0) return new Vector2((x + 1f) / width, (contactY + 0.5f) / height);
                }
                throw new InvalidOperationException("타격 이펙트에 빈 프레임이 있습니다.");
            }
            finally { Object.DestroyImmediate(source); }
        }

        [MenuItem("Tools/Nytherion/Ember/불씨 연출 갱신")]
        public static void UpdatePresentation()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("불씨 무기 데이터 누락");
            Vector3 originalPosition = data.visualPositionOffset;
            float originalScale = data.visualScale;
            ImportSheet("EmberHit", 56, 48, new Vector2(44f / 56f, 0.5f));
            ImportSheet("EmberMuzzle", 40, 28, new Vector2(0f, 0.5f));
            foreach (string path in new[] { HitPath, "Assets/Prefabs/Gameplay/Combat/VFX/EmberMuzzle.prefab" })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                    renderer.flipX = false;
                    renderer.flipY = false;
                    Component component = path == HitPath ? (Component)root.GetComponent<PooledVFXAnimationEvent>()
                        : root.GetComponent<SpriteMuzzleFlashEffect>();
                    var serialized = new SerializedObject(component);
                    serialized.FindProperty(path == HitPath ? "useUprightTravelDirection" : "preserveVerticalOrientation").boolValue = true;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssetIfDirty(data);
            if (data.visualPositionOffset != originalPosition || data.visualScale != originalScale)
                throw new InvalidOperationException("이펙트 갱신 중 Inspector의 착용 설정이 변경되었습니다.");
        }

        // 명시적인 보정 요청에서만 한 번 적용하며, 도메인 리로드나 이펙트 갱신에서는 호출하지 않습니다.
        [MenuItem("Tools/Nytherion/Ember/불씨 밸런스 수치 적용")]
        private static void ApplyTuning()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("불씨 무기 데이터 누락");
            data.visualPositionOffset = new Vector3(-0.5f, -0.1f, 0f);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            GameObject root = PrefabUtility.LoadPrefabContents(HitPath);
            try
            {
                var serialized = new SerializedObject(root.GetComponent<PooledVFXAnimationEvent>());
                serialized.FindProperty("additionalContactInsetPixels").floatValue = 2f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, HitPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            UpdatePresentation();
        }

        [MenuItem("Tools/Nytherion/Ember/불씨 전투 피드백 적용")]
        private static void ApplyCombatFeedback()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            var data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("불씨 무기 데이터 누락");
            Vector3 originalPosition = data.visualPositionOffset;
            float originalScale = data.visualScale;
            data.useStaffRecoil = true;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            foreach (string path in new[] { WeaponPath })
            {
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (path == WeaponPath)
                    {
                        if (root.GetComponent<WeaponCrossbowRecoil>() == null) root.AddComponent<WeaponCrossbowRecoil>();
                    }
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            if (data.visualPositionOffset != originalPosition || data.visualScale != originalScale)
                throw new InvalidOperationException("반동·벽 타격 설정 중 착용 설정이 변경되었습니다.");
        }

        private static void ConfigureImporter(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        private static AnimatorController CreateAnimation(string name, Sprite[] frames, float fps, bool loop)
        {
            string path = Animations + "/" + name;
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path + ".anim");
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path + ".anim"); }
            clip.frameRate = fps;
            var keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = loop ? frames[0] : null };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (!loop) AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent
                { time = frames.Length / fps, functionName = nameof(PooledVFXAnimationEvent.AnimationFinished) } });
            EditorUtility.SetDirty(clip);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path + ".controller");
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path + ".controller");
            var machine = controller.layers[0].stateMachine;
            var state = machine.states.FirstOrDefault().state ?? machine.AddState(name);
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static GameObject SaveObject(string path, Action<GameObject> configure)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = new GameObject(Path.GetFileNameWithoutExtension(path));
            SceneManager.MoveGameObjectToScene(root, preview);
            try { configure(root); return PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }

    }
}

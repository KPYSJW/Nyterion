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
    [InitializeOnLoad]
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

        static EmberWeaponSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Output + "/setup.request")) return;
            string request = File.ReadAllText(Output + "/setup.request").Trim();
            bool verify = request == "verify";
            File.Delete(Output + "/setup.request");
            try
            {
                if (verify) VerifyAttacks();
                else if (request == "presentation") UpdatePresentation();
                else if (request == "tuning") ApplyTuning();
                else if (request == "combat-feedback") ApplyCombatFeedback();
                else CreateAssets();
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + (verify ? "/attack-verification.txt" : "/setup.txt"), "FAIL " + error);
                Debug.LogException(error);
            }
        }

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
            data.firePointOffset = new Vector3(19f / 32f, 3f / 32f, 0f);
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

        public static void UpdatePresentation()
        {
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
            VerifyPresentation(data);
            if (data.visualPositionOffset != originalPosition || data.visualScale != originalScale)
                throw new InvalidOperationException("이펙트 갱신 중 Inspector의 착용 설정이 변경되었습니다.");
        }

        // 명시적인 보정 요청에서만 한 번 적용하며, 도메인 리로드나 이펙트 갱신에서는 호출하지 않습니다.
        private static void ApplyTuning()
        {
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
            File.WriteAllText(Output + "/tuning-verification.txt", "PASS 착용 좌표=(-0.5, -0.1, 0), 기존 크기 유지\n" +
                "PASS 이펙트 갱신 후 Inspector 착용 값 보존 / 타격 접촉점 2픽셀 추가 진입\n");
        }

        private static void ApplyCombatFeedback()
        {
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
            VerifyAttacks();
            if (data.visualPositionOffset != originalPosition || data.visualScale != originalScale)
                throw new InvalidOperationException("반동·벽 타격 설정 중 착용 설정이 변경되었습니다.");
            File.WriteAllText(Output + "/combat-feedback-verification.txt", "PASS 일반·차징 공격 반동 / 벽 타격 이펙트 및 투사체 반환\n" +
                $"PASS 착용 설정 유지: 위치={originalPosition}, 크기={originalScale}\n");
        }

        private static void VerifyPresentation(WeaponData data)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject muzzle = (GameObject)PrefabUtility.InstantiatePrefab(data.fireEffectPrefab, preview);
                GameObject hit = (GameObject)PrefabUtility.InstantiatePrefab(data.hitEffectPrefab, preview);
                GameObject source = new GameObject("불씨 방향 검증 총구");
                SceneManager.MoveGameObjectToScene(source, preview);
                var flash = muzzle.GetComponent<SpriteMuzzleFlashEffect>();
                var impact = hit.GetComponent<PooledVFXAnimationEvent>();
                var renderer = muzzle.GetComponent<SpriteRenderer>();
                var impactRenderer = hit.GetComponent<SpriteRenderer>();
                foreach (Sprite sprite in WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "EmberMuzzle.png")))
                    if (sprite.pivot != new Vector2(0f, 14f)) throw new InvalidOperationException("머즐 시작 피벗 불일치");
                foreach (Sprite sprite in WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "EmberHit.png")))
                {
                    Vector2 expected = ReadContactPivot(Art + "EmberHit.png", sprite.rect);
                    expected = Vector2.Scale(expected, sprite.rect.size);
                    if (Vector2.Distance(sprite.pivot, expected) > 0.001f) throw new InvalidOperationException("프레임별 타격 접촉 피벗 불일치");
                }
                foreach (float angle in new[] { 0f, 180f, 30f, 150f, -30f, -150f, 0f })
                {
                    source.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    source.transform.localScale = new Vector3(0.7f, Mathf.Abs(angle) > 90f ? -0.7f : 0.7f, 0.7f);
                    Vector2 direction = source.transform.right;
                    flash.Play(null, source.transform);
                    impact.AlignToTravelDirection(direction);
                    Vector3 muzzleUp = muzzle.transform.up * (renderer.flipY ? -1f : 1f);
                    Vector3 impactUp = hit.transform.up * (impactRenderer.flipY ? -1f : 1f);
                    if (renderer.flipX || impactRenderer.flipX || muzzleUp.y < 0f || impactUp.y < 0f ||
                        Vector2.Dot(muzzle.transform.right, direction) < 0.999f ||
                        Vector2.Dot(hit.transform.right, direction) < 0.999f ||
                        Vector3.Distance(muzzle.transform.position, source.transform.position) > 0.001f)
                        throw new InvalidOperationException($"불씨 방향 또는 총구 고정 검증 실패: {angle}도");
                }
                File.WriteAllText(Output + "/presentation-verification.txt", $"PASS Inspector 착용 값 유지: 크기={data.visualScale}, 위치={data.visualPositionOffset}\n" +
                    "PASS 머즐 왼쪽 시작점, 타격 오른쪽 접촉면 피벗 / 기존 스프라이트 ID 유지\n" +
                    "PASS 좌·우·상하 대각선 발사에서 진행 방향 및 이미지 위아래 유지 / 좌→우 재사용\n");
                VerifyContact(impact, preview);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void VerifyContact(PooledVFXAnimationEvent impact, Scene preview)
        {
            Texture2D texture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Sprite sprite = null;
            try
            {
                texture.SetPixels32(new Color32[32 * 32]);
                for (int x = 8; x < 24; x++)
                    for (int y = 8; y < 24; y++) texture.SetPixel(x, y, Color.white);
                texture.Apply();
                sprite = Sprite.Create(texture, new Rect(0, 0, 32, 32), Vector2.one * 0.5f, 32f);
                GameObject target = new GameObject("불씨 접촉 검증 대상");
                SceneManager.MoveGameObjectToScene(target, preview);
                var renderer = target.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                var collider = target.AddComponent<BoxCollider2D>();
                collider.size = Vector2.one * 4f;
                foreach (Vector2 direction in new[] { Vector2.right, Vector2.left, new Vector2(1, 1).normalized, new Vector2(-1, -1).normalized })
                {
                    Vector2 point = impact.GetVisibleContactPoint(collider, -direction * 2f, direction, out Transform anchor);
                    if (anchor != renderer.transform || Mathf.Abs(point.x) > 0.21f || Mathf.Abs(point.y) > 0.21f)
                        throw new InvalidOperationException($"큰 충돌체 대신 보이는 윤곽에 밀착하지 못했습니다. 방향={direction}, 접촉={point}, 기준={anchor}, 기대={renderer.transform}, 윤곽={sprite.GetPhysicsShapeCount()}");
                    impact.transform.position = point;
                    impact.FollowContact(anchor, point);
                    Vector3 movement = new Vector3(0.7f, -0.4f, 0f);
                    target.transform.position += movement;
                    typeof(PooledVFXAnimationEvent).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(impact, null);
                    if (Vector3.Distance(impact.transform.position, (Vector3)point + movement) > 0.001f)
                        throw new InvalidOperationException("이동하는 대상 접촉점 추적 실패");
                    target.transform.position = Vector3.zero;
                }
                target.SetActive(false);
                typeof(PooledVFXAnimationEvent).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(impact, null);
                Vector3 lastPosition = impact.transform.position;
                target.transform.position = Vector3.one * 10f;
                target.SetActive(true);
                typeof(PooledVFXAnimationEvent).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(impact, null);
                if (impact.transform.position != lastPosition) throw new InvalidOperationException("반환된 대상의 재사용 위치로 이펙트가 이동했습니다.");
                File.WriteAllText(Output + "/contact-verification.txt", "PASS 타격 8프레임의 불투명 오른쪽 접촉 픽셀 정렬\n" +
                    "PASS 큰 충돌체에서도 보이는 윤곽에 밀착 / 좌우·대각선 / 대상 이동 추적 / 대상 반환 후 추적 해제\n");
            }
            finally
            {
                if (sprite != null) Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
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

        // 미리보기 씬에서 실제 발사 경로와 풀 재사용을 확인합니다.
        public static void VerifyAttacks()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 실행해 주세요.");
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData data = Object.Instantiate(AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath));
            try
            {
                data.cooldown = 0f;
                data.fireEffectPrefab = null;
                data.fireSound = null;
                var poolRoot = new GameObject("불씨 발사 검증 풀");
                SceneManager.MoveGameObjectToScene(poolRoot, preview);
                var pool = poolRoot.AddComponent<ObjectPoolManager>();
                typeof(ObjectPoolManager).GetMethod("Awake", fields).Invoke(pool, null);
                pool.pools = new System.Collections.Generic.List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = data.projectilePrefab.name, prefab = data.projectilePrefab, size = 10 }
                };
                pool.Initialize();
                // 편집 모드에서는 Unity의 런타임 초기화 콜백을 명시적으로 실행합니다.
                foreach (CollisionObject projectile in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                    typeof(CollisionObject).GetMethod("Awake", fields).Invoke(projectile, null);
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                var weapon = instance.GetComponent<ChargedSpreadWeapon>();
                instance.transform.localPosition = data.visualPositionOffset;
                instance.transform.localScale = Vector3.one * data.visualScale;
                weapon.Initialize(data);
                Vector3 equippedScale = instance.transform.localScale;
                var results = new System.Collections.Generic.List<string>();
                foreach (float charge in new[] { 0f, 0.5f, 1f, 0f })
                {
                    weapon.Attack(Vector2.right);
                    if (charge > 0f)
                    {
                        typeof(ChargeableRangedWeapon).GetField("isCharging", fields).SetValue(weapon, true);
                        typeof(ChargeableRangedWeapon).GetField("currentChargeTime", fields).SetValue(weapon, charge * data.maxChargeTime);
                        typeof(ChargeableRangedWeapon).GetMethod("OnCharging", fields).Invoke(weapon, new object[] { charge });
                        if (instance.transform.localScale != equippedScale)
                            throw new InvalidOperationException("차징 중 무기 크기가 변경되었습니다.");
                    }
                    weapon.AttackEnd();
                    if (instance.transform.localScale != equippedScale)
                        throw new InvalidOperationException("발사 후 무기 크기가 변경되었습니다.");
                    var recoil = instance.GetComponent<WeaponCrossbowRecoil>();
                    if (data.useStaffRecoil)
                    {
                        if (recoil == null || !(bool)typeof(WeaponCrossbowRecoil).GetField("isRecoiling", fields).GetValue(recoil) ||
                            ((Vector3)typeof(WeaponCrossbowRecoil).GetField("recoilLocalOffset", fields).GetValue(recoil)).x >= 0f)
                            throw new InvalidOperationException("발사 반동 시작 검증 실패");
                        typeof(WeaponCrossbowRecoil).GetMethod("OnDisable", fields).Invoke(recoil, null);
                        if (instance.transform.localPosition != data.visualPositionOffset)
                            throw new InvalidOperationException("반동 종료 후 착용 위치 복원 실패");
                    }
                    CollisionObject[] active = poolRoot.GetComponentsInChildren<CollisionObject>(true)
                        .Where(projectile => projectile.gameObject.activeSelf).ToArray();
                    int expected = charge == 1f ? 5 : charge > 0f ? 3 : 1;
                    if (active.Length != expected) throw new InvalidOperationException($"충전 {charge}: {active.Length}/{expected}발");
                    foreach (CollisionObject projectile in active)
                    {
                        Vector2 velocity = projectile.GetComponent<Rigidbody2D>().velocity;
                        if (Mathf.Abs(velocity.magnitude - data.projectileSpeed) > 0.01f || velocity.x <= 0f ||
                            projectile.GetComponent<PiercingModifier>().enabled)
                            throw new InvalidOperationException("탄속·전방 발사·기본 비관통 검증 실패");
                        pool.ReturnToPool(data.projectilePrefab.name, projectile.gameObject);
                    }
                    results.Add($"PASS 충전={charge}: {expected}발, 탄속={data.projectileSpeed}, 기본 비관통, 풀 반환, 장착 크기 유지={data.visualScale}");
                }
                if (poolRoot.GetComponentsInChildren<CollisionObject>(true).Length != 10)
                    throw new InvalidOperationException("불필요한 풀 확장 발생");
                if (data.hitEffectPrefab != null || data.projectilePrefab.GetComponent<CollisionObject>().hitEffectPrefab != null)
                {
                    GameObject wall = new GameObject("불씨 벽 타격 검증");
                    SceneManager.MoveGameObjectToScene(wall, preview);
                    wall.tag = "Wall";
                    wall.transform.position = Vector3.right;
                    var wallCollider = wall.AddComponent<BoxCollider2D>();
                    GameObject bullet = pool.SpawnFromPool(data.projectilePrefab, Vector3.zero, Quaternion.identity);
                    var collision = bullet.GetComponent<CollisionObject>();
                    // 과거 벽 옵션이 꺼진 프리팹도 공통 타격 이펙트를 재생해야 합니다.
                    collision.playHitEffectOnWall = false;
                    typeof(CollisionObject).GetMethod("OnEnable", fields).Invoke(collision, null);
                    typeof(CollisionObject).GetMethod("OnTriggerEnter2D", fields).Invoke(collision, new object[] { wallCollider });
                    int hits = poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Count(effect => effect.gameObject.activeSelf);
                    if (bullet.activeSelf || hits != 1) throw new InvalidOperationException("벽 타격 이펙트 1회 생성 또는 탄 반환 실패");
                    typeof(CollisionObject).GetMethod("OnTriggerEnter2D", fields).Invoke(collision, new object[] { wallCollider });
                    if (poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Count(effect => effect.gameObject.activeSelf) != 1)
                        throw new InvalidOperationException("벽 타격 이펙트 중복 생성");
                    results.Add("PASS 기존 벽 옵션=false에서도 일반 타격 이펙트 1회 생성·탄 반환·중복 타격 방지");
                    bullet = pool.SpawnFromPool(data.projectilePrefab, Vector3.zero, Quaternion.identity);
                    collision = bullet.GetComponent<CollisionObject>();
                    typeof(CollisionObject).GetMethod("OnEnable", fields).Invoke(collision, null);
                    collision.hitEffectPrefab = null;
                    typeof(CollisionObject).GetMethod("OnTriggerEnter2D", fields).Invoke(collision, new object[] { wallCollider });
                    if (bullet.activeSelf || poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Count(effect => effect.gameObject.activeSelf) != 1)
                        throw new InvalidOperationException("타격 이펙트가 없는 탄의 벽 충돌 처리 실패");
                    results.Add("PASS 타격 이펙트 미지정 시 생성 생략·탄 반환");

                    GameObject ordinary = new GameObject("일반 충돌체 검증");
                    SceneManager.MoveGameObjectToScene(ordinary, preview);
                    var ordinaryCollider = ordinary.AddComponent<BoxCollider2D>();
                    bullet = pool.SpawnFromPool(data.projectilePrefab, Vector3.zero, Quaternion.identity);
                    collision = bullet.GetComponent<CollisionObject>();
                    typeof(CollisionObject).GetMethod("OnEnable", fields).Invoke(collision, null);
                    typeof(CollisionObject).GetMethod("OnTriggerEnter2D", fields).Invoke(collision, new object[] { ordinaryCollider });
                    if (!bullet.activeSelf || poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Count(effect => effect.gameObject.activeSelf) != 1)
                        throw new InvalidOperationException("적·벽이 아닌 충돌체에서 타격이 발생했습니다.");
                    pool.ReturnToPool(data.projectilePrefab.name, bullet);
                    results.Add("PASS 적·벽이 아닌 충돌체에는 타격 이펙트·탄 반환 없음");
                }
                Directory.CreateDirectory(Output);
                File.WriteAllLines(Output + "/attack-verification.txt", results);
            }
            finally
            {
                Object.DestroyImmediate(data);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}

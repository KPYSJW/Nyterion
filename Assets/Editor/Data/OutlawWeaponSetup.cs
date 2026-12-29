using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class OutlawWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Outlaw.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Outlaw.prefab";
        public const string ProjectilePrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/OutlawProj.prefab";
        public const string MuzzlePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/OutlawMuzzle.prefab";
        public const string HitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/OutlawHit.prefab";
        public const string ReloadBarPrefabPath = "Assets/Prefabs/UI/HUD/OutlawReloadBar.prefab";
        public const string AmmoHudPrefabPath = "Assets/Prefabs/UI/HUD/OutlawAmmoHUD.prefab";

        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Outlaw";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Outlaw";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Outlaw";
        private const string HudSpriteFolder = "Assets/Nytherion/Art/UI/HUD/Outlaw";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/Outlaw";
        private const string DefaultFireSoundPath = "Assets/Nytherion/Audio/Weapons/Ember_Fire.wav";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string RarePoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Weapon/Rare_Weapon.asset";
        private const string OutputDir = "output/outlaw";
        private const string RequestFile = OutputDir + "/setup.request";

        private const float PixelsPerUnit = 32f;
        private const float WorldScale = 0.6f;

        private static readonly float[] ReloadFrameWeights =
        {
            0.05f, 0.05f, 0.07f, 0.08f, 0.08f, 0.08f,
            0.09f, 0.06f, 0.07f,
            0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f, 0.035f,
            0.06f, 0.08f
        };

        private static readonly float[] BulletFrameDurations = { 0.05f, 0.05f, 0.05f, 0.05f };
        private static readonly float[] MuzzleFrameDurations = { 0.03f, 0.04f, 0.04f, 0.05f, 0.06f, 0.07f };
        private static readonly float[] HitFrameDurations = { 0.03f, 0.04f, 0.05f, 0.05f, 0.06f, 0.07f };
        private static readonly float[] CompleteBarDurations = { 0.04f, 0.05f, 0.05f, 0.06f };
        private static readonly float[] AmmoSpendDurations = { 0.04f, 0.05f, 0.05f, 0.06f };
        private static readonly float[] AmmoLoadDurations = { 0.04f, 0.04f, 0.05f, 0.05f };

        private static readonly (Rarity rarity, string suffix, Vector3 firePointOffset)[] TierSpecs =
        {
            (Rarity.Common, "Common", new Vector3(0.25f, 0.125f, 0f)),
            (Rarity.Uncommon, "Uncommon", new Vector3(0.40625f, 0.125f, 0f)),
            (Rarity.Rare, "Rare", new Vector3(0.53125f, 0.125f, 0f)),
            (Rarity.Epic, "Epic", new Vector3(0.53125f, 0.140625f, 0f)),
            (Rarity.Legendary, "Legendary", new Vector3(0.53125f, 0.078125f, 0f))
        };

        static OutlawWeaponSetup() => EditorApplication.update += ProcessRequest;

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

        [MenuItem("Tools/Nytherion/Outlaw/무법자 무기 생성 및 갱신")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("무법자(Outlaw) 에셋은 편집 모드에서 생성해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            EnsureFolder(AnimationFolder);

            Material spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO rarePool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RarePoolPath);
            if (spriteMaterial == null || database == null || rarePool == null)
            {
                throw new InvalidOperationException("Sprites-Default, ItemDatabaseSO 또는 Rare_Weapon 뽑기 풀을 찾을 수 없습니다.");
            }

            string[] originalDatabaseLines = File.ReadAllLines(DatabasePath);
            string[] originalPoolLines = File.ReadAllLines(RarePoolPath);

            // 1. 등급별 무기 스프라이트·아이콘·장전 18프레임 임포트
            WeaponTierVisual[] tierVisuals = new WeaponTierVisual[TierSpecs.Length];
            OutlawTierConfig[] tierConfigs = new OutlawTierConfig[TierSpecs.Length];

            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                Sprite weaponSprite = ImportSingle($"{WeaponSpriteFolder}/Outlaw_{spec.suffix}.png", new Vector2(0.5f, 0.5f));
                Sprite iconSprite = ImportSingle($"{WeaponIconFolder}/Outlaw_{spec.suffix}_Icon.png", new Vector2(0.5f, 0.5f));
                Sprite[] reloadFrames = ImportSheet(
                    $"{WeaponSpriteFolder}/Outlaw_{spec.suffix}_Reload.png",
                    new Vector2Int(64, 64),
                    new Vector2(0.5f, 0.5f));

                if (weaponSprite == null || iconSprite == null || reloadFrames.Length != 18)
                {
                    throw new InvalidOperationException(
                        $"무법자 {spec.suffix} 등급 이미지 검증 실패 (weapon={weaponSprite != null}, icon={iconSprite != null}, reload={reloadFrames.Length})");
                }

                tierVisuals[i] = new WeaponTierVisual
                {
                    rarity = spec.rarity,
                    weaponSprite = weaponSprite,
                    icon = iconSprite
                };

                tierConfigs[i] = new OutlawTierConfig
                {
                    rarity = spec.rarity,
                    reloadFrames = reloadFrames,
                    firePointOffset = spec.firePointOffset
                };
            }

            // 2. 투사체·총구·피격 VFX 임포트
            Sprite[] bulletFrames = ImportSheet($"{VfxSpriteFolder}/OutlawBullet.png", new Vector2Int(24, 16), new Vector2(0.5f, 0.5f));
            Sprite[] muzzleFrames = ImportSheet($"{VfxSpriteFolder}/OutlawMuzzle.png", new Vector2Int(56, 48), new Vector2(4f / 56f, 0.5f));
            Sprite[] hitFrames = ImportSheet($"{VfxSpriteFolder}/OutlawHit.png", new Vector2Int(48, 48), new Vector2(0.5f, 0.5f));

            if (bulletFrames.Length != 4 || muzzleFrames.Length != 6 || hitFrames.Length != 6)
            {
                throw new InvalidOperationException(
                    $"무법자 VFX 프레임 수 불일치 (bullet={bulletFrames.Length}, muzzle={muzzleFrames.Length}, hit={hitFrames.Length})");
            }

            // 3. 장전 바 & 탄약 HUD 스프라이트 임포트
            Sprite trackSprite = ImportSingle($"{HudSpriteFolder}/ReloadBar_Track.png", new Vector2(0.5f, 0.5f));
            Sprite markerSprite = ImportSingle($"{HudSpriteFolder}/ReloadBar_Marker.png", new Vector2(0.5f, 0.5f));
            Sprite[] completeFrames = ImportSheet($"{HudSpriteFolder}/ReloadBar_Complete.png", new Vector2Int(48, 17), new Vector2(0.5f, 0.5f));
            Sprite capTopSprite = ImportSingle($"{HudSpriteFolder}/Ammo_CapTop.png", new Vector2(0.5f, 0.5f));
            Sprite capBottomSprite = ImportSingle($"{HudSpriteFolder}/Ammo_CapBottom.png", new Vector2(0.5f, 0.5f));
            Sprite ammoFullSprite = ImportSingle($"{HudSpriteFolder}/Ammo_Full.png", new Vector2(0.5f, 0.5f));
            Sprite ammoEmptySprite = ImportSingle($"{HudSpriteFolder}/Ammo_Empty.png", new Vector2(0.5f, 0.5f));
            Sprite[] spendFrames = ImportSheet($"{HudSpriteFolder}/Ammo_Spend.png", new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));
            Sprite[] loadFrames = ImportSheet($"{HudSpriteFolder}/Ammo_Load.png", new Vector2Int(32, 10), new Vector2(0.5f, 0.5f));

            if (trackSprite == null || markerSprite == null || completeFrames.Length != 4 ||
                capTopSprite == null || capBottomSprite == null || ammoFullSprite == null || ammoEmptySprite == null ||
                spendFrames.Length != 4 || loadFrames.Length != 4)
            {
                throw new InvalidOperationException("무법자 장전 바 또는 탄약 HUD 스프라이트 임포트 실패");
            }

            // 4. 애니메이션 생성
            AnimatorController bulletController = CreateTimedAnimation(
                "OutlawBullet", bulletFrames, BulletFrameDurations, true, null, out _);
            AnimatorController muzzleController = CreateTimedAnimation(
                "OutlawMuzzle", muzzleFrames, MuzzleFrameDurations, false, nameof(SpriteMuzzleFlashEffect.AnimationFinished), out AnimationClip muzzleClip);
            AnimatorController hitController = CreateTimedAnimation(
                "OutlawHit", hitFrames, HitFrameDurations, false, nameof(PooledVFXAnimationEvent.AnimationFinished), out _);

            // 5. VFX·투사체·UI 프리팹 생성/갱신
            GameObject hitPrefab = CreateOrUpdatePrefab(HitPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * WorldScale;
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
                so.FindProperty("poolTag").stringValue = "OutlawHit";
                so.FindProperty("animationStates").arraySize = 0;
                so.FindProperty("useUprightTravelDirection").boolValue = false;
                so.FindProperty("additionalContactInsetPixels").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject muzzlePrefab = CreateOrUpdatePrefab(MuzzlePrefabPath, root =>
            {
                // inheritMuzzleTransform=false로 두고 자체 스케일 0.6만 적용해 이중 스케일을 방지합니다.
                root.transform.localScale = Vector3.one * WorldScale;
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
                so.FindProperty("inheritMuzzleTransform").boolValue = false;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject projectilePrefab = CreateOrUpdatePrefab(ProjectilePrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * WorldScale;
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

                // 원본 24x16 중심(12,8) 기준 탄두(16,8) 오프셋 = +4/32 = 0.125, 0.6배 뒤 반지름 0.09 -> 로컬 반지름 0.15
                CircleCollider2D collider = EnsureComponent<CircleCollider2D>(root);
                collider.isTrigger = true;
                collider.offset = new Vector2(4f / PixelsPerUnit, 0f);
                collider.radius = 0.09f / WorldScale;

                CollisionObject collision = EnsureComponent<CollisionObject>(root);
                collision.hitEffectPrefab = hitPrefab;
                collision.poolTag = "OutlawProj";
                collision.alignHitEffectToIncomingDirection = false;

                AutoReturnToPool lifetime = EnsureComponent<AutoReturnToPool>(root);
                SerializedObject so = new SerializedObject(lifetime);
                so.FindProperty("poolTag").stringValue = "OutlawProj";
                so.FindProperty("returnDelay").floatValue = 2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject reloadBarPrefab = CreateOrUpdatePrefab(ReloadBarPrefabPath, root =>
            {
                root.transform.localScale = Vector3.one * WorldScale;

                Transform trackTransform = EnsureChild(root.transform, "Track");
                trackTransform.localPosition = Vector3.zero;
                trackTransform.localRotation = Quaternion.identity;
                trackTransform.localScale = Vector3.one;
                SpriteRenderer trackRenderer = EnsureComponent<SpriteRenderer>(trackTransform.gameObject);
                trackRenderer.sprite = trackSprite;
                trackRenderer.sharedMaterial = spriteMaterial;
                trackRenderer.sortingOrder = 50;

                Transform markerTransform = EnsureChild(root.transform, "Marker");
                markerTransform.localPosition = new Vector3(-15.5f / PixelsPerUnit, 0f, 0f);
                markerTransform.localRotation = Quaternion.identity;
                markerTransform.localScale = Vector3.one;
                SpriteRenderer markerRenderer = EnsureComponent<SpriteRenderer>(markerTransform.gameObject);
                markerRenderer.sprite = markerSprite;
                markerRenderer.sharedMaterial = spriteMaterial;
                markerRenderer.sortingOrder = 51;

                Transform completeTransform = EnsureChild(root.transform, "Complete");
                completeTransform.localPosition = Vector3.zero;
                completeTransform.localRotation = Quaternion.identity;
                completeTransform.localScale = Vector3.one;
                SpriteRenderer completeRenderer = EnsureComponent<SpriteRenderer>(completeTransform.gameObject);
                completeRenderer.sprite = completeFrames[0];
                completeRenderer.sharedMaterial = spriteMaterial;
                completeRenderer.sortingOrder = 52;
                completeRenderer.enabled = false;

                OutlawReloadBar bar = EnsureComponent<OutlawReloadBar>(root);
                SerializedObject so = new SerializedObject(bar);
                so.FindProperty("trackRenderer").objectReferenceValue = trackRenderer;
                so.FindProperty("markerRenderer").objectReferenceValue = markerRenderer;
                so.FindProperty("completeRenderer").objectReferenceValue = completeRenderer;
                SetObjectArray(so.FindProperty("completeFrames"), completeFrames);
                SetFloatArray(so.FindProperty("completeFrameDurations"), CompleteBarDurations);
                so.FindProperty("barScale").floatValue = WorldScale;
                so.FindProperty("baseHeightOffset").floatValue = 0.5f;
                so.FindProperty("chargeBarClearance").floatValue = 0.08f;
                so.FindProperty("sortingOrderOffset").intValue = 20;
                so.FindProperty("fallbackSortingOrder").intValue = 50;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            GameObject ammoHudPrefab = CreateOrUpdatePrefab(AmmoHudPrefabPath, root =>
            {
                root.layer = 5;
                Canvas canvas = EnsureComponent<Canvas>(root);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.pixelPerfect = true;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 290;

                CanvasScaler scaler = EnsureComponent<CanvasScaler>(root);
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referencePixelsPerUnit = PixelsPerUnit;

                CanvasGroup canvasGroup = EnsureComponent<CanvasGroup>(root);
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;

                GraphicRaycaster strayRaycaster = root.GetComponent<GraphicRaycaster>();
                if (strayRaycaster != null) Object.DestroyImmediate(strayRaycaster);

                // 화면 오른쪽 아래(CurrencyLayout 위)에 배치해 기존 HUD와 겹치지 않도록 합니다.
                RectTransform panelRect = EnsureUIChild(root.transform, "AmmoPanel");
                panelRect.anchorMin = new Vector2(1f, 0f);
                panelRect.anchorMax = new Vector2(1f, 0f);
                panelRect.pivot = new Vector2(1f, 0f);
                panelRect.anchoredPosition = new Vector2(-36f, 184f);
                panelRect.sizeDelta = new Vector2(20f * 4f, 50f * 4f);

                RectTransform capTopRect = EnsureUIChild(panelRect, "CapTop");
                capTopRect.anchorMin = new Vector2(0.5f, 1f);
                capTopRect.anchorMax = new Vector2(0.5f, 1f);
                capTopRect.pivot = new Vector2(0.5f, 1f);
                capTopRect.anchoredPosition = Vector2.zero;
                capTopRect.sizeDelta = new Vector2(20f * 4f, 7f * 4f);
                Image capTopImage = EnsureComponent<Image>(capTopRect.gameObject);
                capTopImage.sprite = capTopSprite;
                capTopImage.raycastTarget = false;

                RectTransform slotsRect = EnsureUIChild(panelRect, "Slots");
                slotsRect.anchorMin = Vector2.zero;
                slotsRect.anchorMax = Vector2.one;
                slotsRect.pivot = new Vector2(0.5f, 0.5f);
                slotsRect.offsetMin = Vector2.zero;
                slotsRect.offsetMax = Vector2.zero;

                RectTransform capBottomRect = EnsureUIChild(panelRect, "CapBottom");
                capBottomRect.anchorMin = new Vector2(0.5f, 1f);
                capBottomRect.anchorMax = new Vector2(0.5f, 1f);
                capBottomRect.pivot = new Vector2(0.5f, 1f);
                capBottomRect.anchoredPosition = new Vector2(0f, -43f * 4f);
                capBottomRect.sizeDelta = new Vector2(20f * 4f, 7f * 4f);
                Image capBottomImage = EnsureComponent<Image>(capBottomRect.gameObject);
                capBottomImage.sprite = capBottomSprite;
                capBottomImage.raycastTarget = false;

                OutlawAmmoHUD hud = EnsureComponent<OutlawAmmoHUD>(root);
                SerializedObject so = new SerializedObject(hud);
                so.FindProperty("panelRoot").objectReferenceValue = panelRect;
                so.FindProperty("capTopRect").objectReferenceValue = capTopRect;
                so.FindProperty("capTopImage").objectReferenceValue = capTopImage;
                so.FindProperty("capBottomRect").objectReferenceValue = capBottomRect;
                so.FindProperty("capBottomImage").objectReferenceValue = capBottomImage;
                so.FindProperty("slotsContainer").objectReferenceValue = slotsRect;
                so.FindProperty("capTopSprite").objectReferenceValue = capTopSprite;
                so.FindProperty("capBottomSprite").objectReferenceValue = capBottomSprite;
                so.FindProperty("ammoFullSprite").objectReferenceValue = ammoFullSprite;
                so.FindProperty("ammoEmptySprite").objectReferenceValue = ammoEmptySprite;
                SetObjectArray(so.FindProperty("spendFrames"), spendFrames);
                SetFloatArray(so.FindProperty("spendFrameDurations"), AmmoSpendDurations);
                SetObjectArray(so.FindProperty("loadFrames"), loadFrames);
                SetFloatArray(so.FindProperty("loadFrameDurations"), AmmoLoadDurations);
                so.FindProperty("pixelScale").floatValue = 4f;
                so.ApplyModifiedPropertiesWithoutUndo();
            });

            // 6. OutlawWeaponData 에셋 생성/갱신 (기존 조정값 및 uniqueID 보존)
            OutlawWeaponData data = LoadOrCreateWeaponData(tierVisuals, tierConfigs);
            data.tierVisuals = tierVisuals;
            data.tierConfigs = tierConfigs;
            data.weaponSprite = tierVisuals[0].weaponSprite;
            data.icon = tierVisuals[0].icon;
            data.firePointOffset = tierConfigs[0].firePointOffset;
            data.projectilePrefab = projectilePrefab;
            data.fireEffectPrefab = muzzlePrefab;
            data.hitEffectPrefab = hitPrefab;
            data.reloadBarPrefab = reloadBarPrefab;
            data.ammoHudPrefab = ammoHudPrefab;
            if (data.fireSound == null)
            {
                data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            }
            if (data.reloadFrameWeights == null || data.reloadFrameWeights.Length != ReloadFrameWeights.Length)
            {
                data.reloadFrameWeights = (float[])ReloadFrameWeights.Clone();
            }

            // 7. 무기 프리팹 생성/갱신
            GameObject weaponPrefab = CreateOrUpdatePrefab(WeaponPrefabPath, root =>
            {
                SpriteRenderer renderer = EnsureComponent<SpriteRenderer>(root);
                renderer.sprite = tierVisuals[0].weaponSprite;
                renderer.sharedMaterial = spriteMaterial;
                renderer.sortingOrder = 5;

                EnsureComponent<WeaponCrossbowRecoil>(root);

                Transform firePoint = EnsureChild(root.transform, "FirePoint");
                firePoint.localPosition = tierConfigs[0].firePointOffset;
                firePoint.localRotation = Quaternion.identity;
                firePoint.localScale = Vector3.one;

                OutlawWeapon weapon = EnsureComponent<OutlawWeapon>(root);
                weapon.weaponData = data;
                weapon.firePoint = firePoint;
            });

            data.weaponPrefab = weaponPrefab.GetComponent<OutlawWeapon>();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 8. ItemDatabaseSO와 희귀 무기 뽑기 풀에 뒤에 추가 (기존 항목 무변경 보존)
            if (!database.allItems.Contains(data))
            {
                database.allItems.Add(data);
                EditorUtility.SetDirty(database);
            }

            if (!rarePool.items.Any(entry => entry.item == data))
            {
                rarePool.items.Add(new GachaItemRate { item = data, weight = 100 });
                EditorUtility.SetDirty(rarePool);
            }

            AssetDatabase.SaveAssets();
            RestorePreservedLines(DatabasePath, originalDatabaseLines);
            RestorePreservedLines(RarePoolPath, originalPoolLines);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string summary = "PASS 무법자(Outlaw) 에셋 생성 및 DB/희귀 무기 뽑기 풀 등록 완료\n" +
                $"Data={DataPath} (ID={data.ID})\n" +
                $"FireSound={(data.fireSound != null ? data.fireSound.name : "null")} (vol={data.fireSoundVolume:F2})\n" +
                $"Tiers={data.tierVisuals.Length}, ReloadConfigs={data.tierConfigs.Length}, ReloadFramesPerTier={data.tierConfigs[0].reloadFrames.Length}\n";
            File.WriteAllText(OutputDir + "/setup.txt", summary, Encoding.UTF8);
            Debug.Log("[OutlawWeaponSetup] " + summary, data);
        }

        [MenuItem("Tools/Nytherion/Outlaw/무법자 에셋 및 장전 상태 검증")]
        public static void VerifyAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || ObjectPoolManager.Instance != null)
            {
                throw new InvalidOperationException("실행 중인 오브젝트 풀이 없는 편집 모드에서 검증해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            List<string> results = new List<string>();

            OutlawWeaponData data = AssetDatabase.LoadAssetAtPath<OutlawWeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("Outlaw.asset을 찾을 수 없습니다.");

            VerifyAssetsAndReferences(data, results);
            VerifyReloadAndCombatBehavior(data, results);

            string report = string.Join("\n", results) + "\n";
            File.WriteAllText(OutputDir + "/verification.txt", report, Encoding.UTF8);
            Debug.Log("[OutlawWeaponSetup] 검증 완료:\n" + report, data);
        }

        private static void VerifyAssetsAndReferences(OutlawWeaponData data, List<string> results)
        {
            if (data.weaponPrefab == null || !(data.weaponPrefab is OutlawWeapon))
                throw new InvalidOperationException("weaponPrefab 누락 또는 타입 불일치");
            if (data.projectilePrefab == null || data.fireEffectPrefab == null || data.hitEffectPrefab == null)
                throw new InvalidOperationException("투사체/총구/피격 프리팹 참조 누락");
            if (data.reloadBarPrefab == null || data.reloadBarPrefab.GetComponent<OutlawReloadBar>() == null)
                throw new InvalidOperationException("reloadBarPrefab 누락");
            if (data.ammoHudPrefab == null || data.ammoHudPrefab.GetComponent<OutlawAmmoHUD>() == null)
                throw new InvalidOperationException("ammoHudPrefab 누락");
            if (data.ammoHudPrefab.GetComponent<GraphicRaycaster>() != null)
                throw new InvalidOperationException("AmmoHUD에 GraphicRaycaster가 남아 있습니다.");
            if (data.fireSound == null)
                throw new InvalidOperationException("fireSound 누락");
            if (data.tierVisuals == null || data.tierVisuals.Length != 5)
                throw new InvalidOperationException("tierVisuals 5등급 구성 누락");
            if (data.tierConfigs == null || data.tierConfigs.Length != 5)
                throw new InvalidOperationException("tierConfigs 5등급 구성 누락");

            for (int i = 0; i < TierSpecs.Length; i++)
            {
                var spec = TierSpecs[i];
                if (!data.TryGetTierVisual(spec.rarity, out WeaponTierVisual visual) ||
                    visual.weaponSprite == null || visual.icon == null)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 스프라이트 또는 아이콘 누락");
                }
                if (!data.TryGetTierConfig(spec.rarity, out OutlawTierConfig config) ||
                    config.reloadFrames == null || config.reloadFrames.Length != 18 ||
                    config.reloadFrames.Any(frame => frame == null))
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 장전 18프레임 누락");
                }
                if (Vector3.Distance(config.firePointOffset, spec.firePointOffset) > 0.0001f)
                {
                    throw new InvalidOperationException($"{spec.suffix} 등급 총구 오프셋 불일치");
                }
            }

            // 프리팹 및 데이터 내부 직렬화 참조 누락 검사
            foreach (Object asset in new Object[]
            {
                data, data.weaponPrefab.gameObject, data.projectilePrefab, data.fireEffectPrefab,
                data.hitEffectPrefab, data.reloadBarPrefab, data.ammoHudPrefab
            })
            {
                AssertNoMissingObjectReferences(asset);
            }

            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            GachaPoolSO rarePool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RarePoolPath);
            if (database == null || !database.allItems.Contains(data))
                throw new InvalidOperationException("ItemDatabaseSO에 Outlaw가 등록되지 않았습니다.");
            if (rarePool == null || !rarePool.items.Any(entry => entry.item == data))
                throw new InvalidOperationException("Rare_Weapon 뽑기 풀에 Outlaw가 등록되지 않았습니다.");

            // 임포터 설정 확인
            string[] allPngs = Directory.GetFiles(WeaponSpriteFolder, "*.png")
                .Concat(Directory.GetFiles(WeaponIconFolder, "*.png"))
                .Concat(Directory.GetFiles(VfxSpriteFolder, "*.png"))
                .Concat(Directory.GetFiles(HudSpriteFolder, "*.png"))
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

            results.Add($"PASS 에셋/참조 검증: 누락 0건, 5등급 스프라이트·아이콘·장전 18프레임 연결, PNG {allPngs.Length}종 임포트(32PPU/Point/Uncompressed/NoMip) 확인");
            results.Add($"PASS 등록 검증: ItemDatabaseSO 및 Rare_Weapon 등록, 발사음={data.fireSound.name} (vol={data.fireSoundVolume:F2})");
        }

        private static void VerifyReloadAndCombatBehavior(OutlawWeaponData sourceData, List<string> results)
        {
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            Scene preview = EditorSceneManager.NewPreviewScene();
            OutlawWeaponData data = Object.Instantiate(sourceData);
            try
            {
                data.cooldown = 0f;
                data.fireEffectPrefab = null;
                data.fireSound = null;

                // 1. ObjectPoolManager 준비
                GameObject poolRoot = new GameObject("OutlawVerifyPool");
                SceneManager.MoveGameObjectToScene(poolRoot, preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                typeof(ObjectPoolManager).GetMethod("Awake", privateInstance).Invoke(pool, null);
                pool.pools = new List<ObjectPoolManager.Pool>
                {
                    new ObjectPoolManager.Pool { tag = data.projectilePrefab.name, prefab = data.projectilePrefab, size = 16 },
                    new ObjectPoolManager.Pool { tag = data.hitEffectPrefab.name, prefab = data.hitEffectPrefab, size = 8 }
                };
                pool.Initialize();
                foreach (CollisionObject proj in poolRoot.GetComponentsInChildren<CollisionObject>(true))
                {
                    typeof(CollisionObject).GetMethod("Awake", privateInstance).Invoke(proj, null);
                }

                // 2. 무기 인스턴스 생성 및 초기화
                GameObject ownerObj = new GameObject("OutlawVerifyOwner");
                SceneManager.MoveGameObjectToScene(ownerObj, preview);
                PlayerManager mockPlayerManager = ownerObj.AddComponent<PlayerManager>();
                mockPlayerManager.currentPlayerData = ScriptableObject.CreateInstance<Nytherion.Data.ScriptableObjects.Player.PlayerData>();
                mockPlayerManager.currentPlayerData.rangedSpeed = 1f;
                mockPlayerManager.currentPlayerData.projectileSizeMultiplier = 1f;
                mockPlayerManager.currentPlayerData.extraProjectiles = 0f;

                GameObject weaponObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                weaponObj.transform.SetParent(ownerObj.transform, false);
                weaponObj.transform.localPosition = data.visualPositionOffset;
                weaponObj.transform.localScale = Vector3.one * data.visualScale;

                OutlawWeapon weapon = weaponObj.GetComponent<OutlawWeapon>();
                typeof(OutlawWeapon).GetMethod("Awake", privateInstance).Invoke(weapon, null);
                weapon.Initialize(data);

                // 등급별 외형·아이콘·장전 18프레임·총구 위치 적용 검증
                foreach (var spec in TierSpecs)
                {
                    OutlawWeaponData tierClone = Object.Instantiate(sourceData);
                    try
                    {
                        tierClone.ApplyRarityStats(spec.rarity);
                        Sprite[] frames = tierClone.GetReloadFrames(spec.rarity);
                        if (tierClone.weaponSprite == null || tierClone.icon == null ||
                            frames.Length != 18 || Vector3.Distance(tierClone.firePointOffset, spec.firePointOffset) > 0.0001f)
                        {
                            throw new InvalidOperationException($"등급 ApplyRarityStats 검증 실패: {spec.suffix}");
                        }
                    }
                    finally
                    {
                        Object.DestroyImmediate(tierClone);
                    }
                }
                results.Add("PASS 등급별 ApplyRarityStats: 5등급 외형·아이콘·장전 18프레임·총구 오프셋 정상 적용");

                Sprite baseSprite = weapon.GetComponent<SpriteRenderer>().sprite;
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready || !weapon.CanAttack())
                    throw new InvalidOperationException("초기 장착 상태(6발/Ready/CanAttack) 검증 실패");
                if (!weapon.HasReloadBarInstance || !weapon.HasAmmoHudInstance || weapon.AmmoHudInstance.SlotCount != 6)
                    throw new InvalidOperationException("초기 UI(장전 바/탄약 HUD 6칸) 생성 검증 실패");

                // 2-1. 추가 투사체(+2 -> 3발 발사)여도 탄약은 1발만 소모되는지 검증
                mockPlayerManager.currentPlayerData.extraProjectiles = 2f;
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int spreadFired);
                if (spreadFired != 3 || weapon.CurrentAmmo != 5)
                    throw new InvalidOperationException($"추가 투사체 1발 소모 검증 실패 (발사={spreadFired}, 잔탄={weapon.CurrentAmmo})");
                mockPlayerManager.currentPlayerData.extraProjectiles = 0f;
                weapon.Initialize(data); // 6발로 재초기화
                results.Add("PASS 시나리오 0: 추가 투사체 +2(총 3발 발사) 시 탄약 1발만 소모 확인");

                // 3. 시나리오 A: 6발 소모 -> 0.2초 뒤 자동 장전 -> 장전 중 공격 불가 -> 1.1초 뒤 6발 복구
                for (int shot = 1; shot <= 6; shot++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                    if (weapon.CurrentAmmo != 6 - shot)
                        throw new InvalidOperationException($"발사 {shot}회 후 탄 수 불일치: {weapon.CurrentAmmo}");
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int firedSix);
                if (firedSix != 6) throw new InvalidOperationException($"6발 발사 투사체 수 불일치: {firedSix}");

                if (weapon.CurrentReloadState != OutlawReloadState.PendingEmpty || weapon.CanAttack())
                    throw new InvalidOperationException("0발 직후 PendingEmpty 및 공격 불가 검증 실패");

                weapon.TickReload(0.15f);
                if (weapon.CurrentReloadState != OutlawReloadState.PendingEmpty || weapon.CanAttack())
                    throw new InvalidOperationException("0.2초 경과 전 장전 조기 진입 또는 공격 허용 오류");

                weapon.TickReload(0.06f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingEmpty || weapon.CanAttack())
                    throw new InvalidOperationException("0.2초 뒤 ReloadingEmpty 진입 또는 공격 불가 검증 실패");
                if (!weapon.ReloadBarInstance.IsShowingProgress || weapon.AmmoHudInstance.DisplayedFullCount != 0)
                    throw new InvalidOperationException("0발 장전 중 장전 바 표시 또는 HUD 실제 탄수(0) 유지 검증 실패");

                // 0발 장전 중 공격 및 공용 차징 입력은 장전을 취소하거나 발사하면 안 됨
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                weapon.OnGenericChargePressStarted();
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int blockedShots);
                if (blockedShots != 0 || weapon.CurrentReloadState != OutlawReloadState.ReloadingEmpty)
                    throw new InvalidOperationException("0발 장전 중 공격 차단 또는 취소 방지 검증 실패");

                weapon.TickReload(0.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingEmpty ||
                    weapon.ReloadBarInstance.MarkerPixelX < 2 || weapon.ReloadBarInstance.MarkerPixelX > 33)
                    throw new InvalidOperationException("0발 장전 중 마커 이동 범위 검증 실패");

                weapon.TickReload(0.56f);
                ResetWeaponCooldown(weapon);
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready || !weapon.CanAttack())
                    throw new InvalidOperationException("0발 장전 완료 후 6발 복구 검증 실패");
                if (weapon.GetComponent<SpriteRenderer>().sprite != baseSprite)
                    throw new InvalidOperationException("장전 완료 후 기본 스프라이트 복원 실패");
                if (!weapon.ReloadBarInstance.IsPlayingComplete || weapon.AmmoHudInstance.DisplayedFullCount != 6)
                    throw new InvalidOperationException("장전 완료 후 완료 섬광 또는 HUD 6발 갱신 검증 실패");
                weapon.ReloadBarInstance.TickCompleteFlash(0.25f);
                if (weapon.ReloadBarInstance.IsVisible)
                    throw new InvalidOperationException("완료 섬광 종료 후 장전 바 숨김 실패");

                results.Add("PASS 시나리오 1·2: 6발 소모 → 0.2초 지연 → 0발 자동 장전(공격 불가·취소 불가) → 1.1초 완료 시 6발 복구 및 완료 섬광");

                // 4. 시나리오 B: 3발 남은 상태에서 1.5초 유휴 -> 장전 시작 -> 그 장전 중 공격 시 같은 프레임 발사 & 2발 남음
                for (int i = 0; i < 3; i++)
                {
                    ResetWeaponCooldown(weapon);
                    weapon.Attack(Vector2.right);
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                if (weapon.CurrentAmmo != 3) throw new InvalidOperationException("3발 소모 후 잔탄 불일치");

                weapon.TickReload(1.4f);
                if (weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("1.5초 이전 유휴 장전 조기 시작");

                weapon.TickReload(0.15f);
                ResetWeaponCooldown(weapon);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle || !weapon.CanAttack())
                    throw new InvalidOperationException("3발 1.5초 후 ReloadingIdle 진입 또는 CanAttack=true 검증 실패");
                if (!weapon.ReloadBarInstance.IsShowingProgress || weapon.AmmoHudInstance.DisplayedFullCount != 3)
                    throw new InvalidOperationException("유휴 장전 중 HUD 미리 채움 방지(3발 유지) 검증 실패");

                // 유휴 장전 중 공격 -> 즉시 취소 + 같은 프레임 발사 + 잔탄 2발 + 완료 섬광 없음
                weapon.TickReload(0.5f);
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right);
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int interruptShot);
                if (interruptShot != 1 || weapon.CurrentAmmo != 2 || weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException(
                        $"유휴 장전 중 공격 실패 (발사={interruptShot}, 잔탄={weapon.CurrentAmmo}, 상태={weapon.CurrentReloadState})");
                if (weapon.GetComponent<SpriteRenderer>().sprite != baseSprite ||
                    weapon.ReloadBarInstance.IsVisible || weapon.ReloadBarInstance.IsPlayingComplete)
                    throw new InvalidOperationException("유휴 장전 취소 후 스프라이트 복원 또는 완료 섬광 없는 장전 바 숨김 실패");

                // 취소 후 유휴 대기 시간 리셋 확인 (1.0초 뒤에는 아직 대기 중, 0.55초 더 지나면 재시작)
                weapon.TickReload(1.0f);
                if (weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("취소 뒤 유휴 대기 시간 초기화 실패");
                weapon.TickReload(0.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle)
                    throw new InvalidOperationException("취소 뒤 1.5초 경과 후 유휴 장전 재시작 실패");

                // 유휴 장전 완료 -> 6발 복구, 채워진 4칸(0..3)에만 Load 연출 재생 확인
                weapon.TickReload(1.15f);
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("유휴 장전 완료 후 6발 복구 실패");
                for (int slot = 0; slot < 6; slot++)
                {
                    bool expectedLoad = slot < 4;
                    if (weapon.AmmoHudInstance.IsSlotEffectPlaying(slot) != expectedLoad)
                        throw new InvalidOperationException($"채워진 칸 Load 연출 불일치: slot={slot}");
                }

                results.Add("PASS 시나리오 3·4·5: 3발→1.5초 유휴 장전→장전 중 같은 프레임 발사(잔탄 2발·섬광 없이 취소·대기 초기화)→완료 시 6발 및 채워진 칸 Load 연출");

                // 5. 시나리오 C: 공용 차징 시작 시 취소, 공격 버튼 유지 중 유휴 장전 억제, 만탄 시 미장전
                ResetWeaponCooldown(weapon);
                weapon.Attack(Vector2.right); // 5발
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out _);
                weapon.SetAttackHeld(true);
                weapon.TickReload(2.0f);
                if (weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("공격 버튼 유지 중 유휴 장전 억제 실패");
                weapon.SetAttackHeld(false);
                weapon.TickReload(1.55f);
                if (weapon.CurrentReloadState != OutlawReloadState.ReloadingIdle)
                    throw new InvalidOperationException("5발 유휴 장전 시작 실패");
                weapon.OnGenericChargePressStarted();
                if (weapon.CurrentReloadState != OutlawReloadState.Ready || weapon.CurrentAmmo != 5 || weapon.ReloadBarInstance.IsVisible)
                    throw new InvalidOperationException("공용 차징 입력 시작 시 유휴 장전 취소 실패");

                // 만탄 상태에서 장전 시작 안 함 확인
                weapon.TickReload(1.55f);
                weapon.TickReload(1.15f);
                weapon.TickReload(5.0f);
                if (weapon.CurrentAmmo != 6 || weapon.CurrentReloadState != OutlawReloadState.Ready)
                    throw new InvalidOperationException("만탄 상태에서 불필요한 장전 시작");

                results.Add("PASS 시나리오 6: 버튼 유지 중 유휴 장전 억제 / 공용 차징 시작 시 즉시 취소 / 만탄 시 미장전");

                // 6. 시나리오 D: 분신 복제 무기는 탄 미소모·미장전·HUD/장전 바 미생성
                GameObject cloneObj = (GameObject)PrefabUtility.InstantiatePrefab(data.weaponPrefab.gameObject, preview);
                OutlawWeapon cloneWeapon = cloneObj.GetComponent<OutlawWeapon>();
                cloneWeapon.IsCloneWeapon = true;
                typeof(OutlawWeapon).GetMethod("Awake", privateInstance).Invoke(cloneWeapon, null);
                cloneWeapon.Initialize(data);

                if (cloneWeapon.HasReloadBarInstance || cloneWeapon.HasAmmoHudInstance)
                    throw new InvalidOperationException("분신 무기가 장전 바 또는 탄약 HUD를 생성했습니다.");

                for (int i = 0; i < 10; i++)
                {
                    ResetWeaponCooldown(cloneWeapon);
                    if (!cloneWeapon.CanAttack()) throw new InvalidOperationException($"분신 무기 {i + 1}회차 공격 불가");
                    cloneWeapon.Attack(Vector2.right);
                }
                ReturnAllActiveProjectiles(poolRoot, pool, data.projectilePrefab.name, out int cloneShots);
                if (cloneShots != 10 || cloneWeapon.CurrentAmmo != 6 || cloneWeapon.IsReloading)
                    throw new InvalidOperationException($"분신 무기 미소모/미장전 실패 (발사={cloneShots}, 잔탄={cloneWeapon.CurrentAmmo})");

                results.Add("PASS 시나리오 7: 분신 복제 무기 10회 연속 발사(탄 미소모·미장전·HUD/장전 바 미생성)");

                // 7. 시나리오 E: RandomArchiveWeapon 등 외부 무기에서 OutlawProj 단독 발사·충돌 호환성
                GameObject wall = new GameObject("OutlawVerifyWall");
                SceneManager.MoveGameObjectToScene(wall, preview);
                wall.tag = "Wall";
                wall.transform.position = Vector3.right;
                BoxCollider2D wallCollider = wall.AddComponent<BoxCollider2D>();

                GameObject soloBullet = pool.SpawnFromPool(data.projectilePrefab, Vector3.zero, Quaternion.identity);
                CollisionObject soloCollision = soloBullet.GetComponent<CollisionObject>();
                typeof(CollisionObject).GetMethod("OnEnable", privateInstance).Invoke(soloCollision, null);
                typeof(CollisionObject).GetMethod("OnTriggerEnter2D", privateInstance).Invoke(soloCollision, new object[] { wallCollider });
                int activeHits = poolRoot.GetComponentsInChildren<PooledVFXAnimationEvent>(true).Count(vfx => vfx.gameObject.activeSelf);
                if (soloBullet.activeSelf || activeHits != 1)
                    throw new InvalidOperationException("OutlawProj 단독 충돌/피격 이펙트/풀 반환 검증 실패");

                results.Add("PASS 시나리오 8: OutlawProj 단독 발사·벽 충돌·피격 이펙트 생성·풀 반환(RandomArchiveWeapon 호환)");

                // 8. 시나리오 F: 탄창 크기 변경 반영 및 비활성화/파괴 시 정리
                data.magazineSize = 8;
                weapon.AmmoHudInstance.SyncAmmo(weapon.CurrentAmmo, weapon.MagazineSize, true);
                if (weapon.AmmoHudInstance.SlotCount != 8)
                    throw new InvalidOperationException("탄창 크기 변경 시 HUD 칸 수 갱신 실패");

                typeof(OutlawWeapon).GetMethod("OnDisable", privateInstance).Invoke(weapon, null);
                typeof(OutlawWeapon).GetMethod("OnDestroy", privateInstance).Invoke(weapon, null);
                if (weapon.HasReloadBarInstance || weapon.HasAmmoHudInstance)
                    throw new InvalidOperationException("무기 파괴 시 장전 바/HUD 정리 실패");

                Object.DestroyImmediate(mockPlayerManager.currentPlayerData);
                results.Add("PASS 시나리오 9: 탄창 크기 변경(8칸) 반영 및 무기 해제/파괴 시 장전 바·HUD 정리 완료");
            }
            finally
            {
                Object.DestroyImmediate(data);
                EditorSceneManager.ClosePreviewScene(preview);
            }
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

        private static OutlawWeaponData LoadOrCreateWeaponData(WeaponTierVisual[] tierVisuals, OutlawTierConfig[] tierConfigs)
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(DataPath);
            if (existing != null && !(existing is OutlawWeaponData))
            {
                throw new InvalidOperationException($"기존 에셋 타입 불일치: {DataPath}");
            }

            OutlawWeaponData data = existing as OutlawWeaponData;
            if (data != null)
            {
                return data;
            }

            data = ScriptableObject.CreateInstance<OutlawWeaponData>();
            data.itemName_KR = "무법자";
            data.itemName_EN = "Outlaw";
            data.description_KR = "여섯 발을 쏘고 장전하는 리볼버입니다.";
            data.description_EN = "A revolver that fires six shots before reloading.";
            data.isStackable = false;
            data.maxStack = 1;
            data.baseValue = 150;
            data.equipmentType = EquipmentType.Weapon;
            data.traits = new List<EquipmentTrait>();
            data.statModifiers = new List<Nytherion.Core.Data.StatModifier>();

            data.useDiagonalIcon = false;
            data.iconRotationOffset = 0f;
            data.iconSlotScale = 1f;
            data.inventoryIconScale = 1f;
            data.inventoryIconSizeMultiplier = 1f;

            data.damage = 12f;
            data.range = 12f;
            data.cooldown = 0.28f;
            data.weaponType = WeaponType.Ranged;
            data.projectileSpeed = 16f;
            data.extraProjectileMode = ExtraProjectileMode.Spread;
            data.maxChargeTime = 1f;
            data.chargeThresholdTime = 0.15f;
            data.fullChargeProjectileCountMultiplier = 1;
            data.requiredRelicId = string.Empty;
            data.isArchivable = true;

            data.visualScale = WorldScale;
            data.visualPositionOffset = new Vector3(0.2531f, 0.0656f, 0f);
            data.spriteRotationOffset = 0f;
            data.sortingOrderOffset = 5;
            data.useFixedFacingPose = false;
            data.useStaffRecoil = true;

            data.fireSound = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultFireSoundPath);
            data.fireSoundVolume = 0.65f;

            data.magazineSize = 6;
            data.reloadDuration = 1.1f;
            data.idleReloadDelay = 1.5f;
            data.emptyReloadDelay = 0.2f;
            data.handPivotOffset = new Vector2(0.26f, -0.10f);
            data.handPivotFacingHysteresis = 0.08f;
            data.handPivotDeadZoneRadius = 0.15f;
            data.tierVisuals = tierVisuals;
            data.tierConfigs = tierConfigs;
            data.reloadFrameWeights = (float[])ReloadFrameWeights.Clone();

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
            settings.spriteAlignment = pivot == new Vector2(0.5f, 0.5f)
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
            SpriteAlignment alignment = pivot == new Vector2(0.5f, 0.5f)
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

        private static RectTransform EnsureUIChild(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            if (child != null)
            {
                RectTransform existingRect = child as RectTransform ?? child.gameObject.AddComponent<RectTransform>();
                child.gameObject.layer = 5;
                return existingRect;
            }
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.layer = 5;
            RectTransform rect = obj.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void SetObjectArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static void SetFloatArray(SerializedProperty property, float[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).floatValue = values[i];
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

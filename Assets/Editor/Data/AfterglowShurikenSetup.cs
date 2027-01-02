using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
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
    /// <summary>잔향 표창의 휘두르기·비행 잔상·차징·발사 이펙트 그림·프리팹·데이터 연결과 검증을 수행합니다.</summary>
    public static class AfterglowShurikenSetup
    {
        private const string LegacyOutput = "output/afterglow-shuriken";
        public const string FxOutput = "output/afterglow-fx";
        public const string FxApplyRequest = FxOutput + "/apply.request";
        public const string FxResultPath = FxOutput + "/result.txt";

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Afterglow/";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Afterglow/";
        private const string IconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Afterglow/";
        private const string TemplatePath = "Assets/Prefabs/Gameplay/Combat/Weapons/Templates/RangedWeapon_Template.prefab";
        private const string WeaponPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Afterglow.prefab";
        private const string ProjectilePath = "Assets/Prefabs/Gameplay/Combat/Proj/AfterglowProj.prefab";
        private const string ChargePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AfterglowCharging.prefab";
        private const string ChargedFlashPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AfterglowChargedFlash.prefab";
        private const string ChargedFlashAnimFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/AfterglowChargedFlash";
        private const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Afterglow.asset";

        private const float WeaponScale = 0.6f;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TailPivot = new Vector2(0.8259f, 0.4896f);
        private static readonly Vector2 ReleasePivot = new Vector2(0.1667f, 0.5f);

        [MenuItem("Tools/Nytherion/Afterglow/표창 및 이펙트 적용 및 검증")]
        public static void Apply() => Apply(FxResultPath);

        public static void Apply(string reportPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            var tiers = new ShurikenWeapon.TierFrames[5];
            for (int i = 0; i < tiers.Length; i++)
            {
                string tier = ((Rarity)i).ToString();
                tiers[i] = new ShurikenWeapon.TierFrames
                {
                    spin = Slice(SpriteFolder + "Shuriken_" + tier + "_Spin.png", new Vector2Int(64, 64), CenterPivot, 8),
                    trail = Slice(SpriteFolder + "Shuriken_" + tier + "_Trail.png", new Vector2Int(64, 64), CenterPivot, 32),
                    glow = Slice(SpriteFolder + "Shuriken_" + tier + "_Glow.png", new Vector2Int(64, 64), CenterPivot, 32),
                    tail = Slice(SpriteFolder + "Shuriken_" + tier + "_Tail.png", new Vector2Int(112, 48), TailPivot, 12)
                };
            }

            Sprite[] swing = Slice(SpriteFolder + "AfterglowSwing.png", new Vector2Int(96, 96), CenterPivot, 10);
            Sprite[] chargeAll = Slice(VfxSpriteFolder + "AfterglowCharge.png", new Vector2Int(80, 80), CenterPivot, 48);
            Sprite[] chargeGather = chargeAll.Take(36).ToArray();
            Sprite[] chargeLoop = chargeAll.Skip(36).Take(12).ToArray();
            Sprite[] release = Slice(VfxSpriteFolder + "AfterglowRelease.png", new Vector2Int(96, 64), ReleasePivot, 5);

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            Require(data != null, "잔향 데이터");

            ShurikenWeapon weapon = BuildWeapon(tiers, swing, data.tierVisuals[0].weaponSprite);
            AddProjectileVisual();
            ConfigureChargePrefab(chargeGather, chargeLoop);
            ConfigureChargedFlashPrefab(release);

            // 피해·사거리·재사용 시간·탄속·차징 시간은 바꾸지 않습니다.
            Undo.RecordObject(data, "잔향 표창 이펙트 적용");
            data.weaponPrefab = weapon;
            data.visualScale = WeaponScale;
            data.visualPositionOffset = Vector3.zero;
            data.firePointOffset = Vector3.zero;
            data.useStaffRecoil = false;
            data.chargeEffectPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChargePrefabPath);
            data.chargedFireEffectPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChargedFlashPrefabPath);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            Debug.Log("[AfterglowShurikenSetup] 잔향 표창 및 이펙트 적용 완료");
        }

        private static Sprite[] Slice(string path, Vector2Int cell, Vector2 pivot, int expectedCount)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(sheet != null, path);
            if (sheet.width % cell.x != 0 || sheet.height % cell.y != 0)
                throw new InvalidOperationException($"{path} 크기({sheet.width}x{sheet.height})가 칸({cell.x}x{cell.y})으로 나누어지지 않습니다.");

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, path + " TextureImporter");

            int columns = sheet.width / cell.x;
            int rows = sheet.height / cell.y;
            bool isCenter = Vector2.Distance(pivot, CenterPivot) < 0.0001f;
            SpriteAlignment alignment = isCenter ? SpriteAlignment.Center : SpriteAlignment.Custom;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] previous = provider.GetSpriteRects();
            var rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);

            for (int i = 0; i < rects.Length; i++)
            {
                var rect = new Rect((i % columns) * cell.x, (rows - 1 - (i / columns)) * cell.y, cell.x, cell.y);
                SpriteRect existing = previous.FirstOrDefault(value => value.rect == rect);
                rects[i] = new SpriteRect
                {
                    name = existing != null ? existing.name : prefix + "_" + i,
                    rect = rect,
                    alignment = alignment,
                    pivot = pivot,
                    spriteID = existing != null ? existing.spriteID : GUID.Generate()
                };
            }

            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            // 위에서 아래, 왼쪽에서 오른쪽 순서로 정렬합니다.
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.y).ThenBy(sprite => sprite.rect.x).ToArray();
            Require(frames.Length == expectedCount, $"{path} 프레임 {frames.Length} != {expectedCount}");
            return frames;
        }

        private static ShurikenWeapon BuildWeapon(ShurikenWeapon.TierFrames[] tiers, Sprite[] swing, Sprite sprite)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) == null)
                Require(AssetDatabase.CopyAsset(TemplatePath, WeaponPath), "무기 프리팹 복사");

            GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
            try
            {
                root.name = "Afterglow";
                ShurikenWeapon weapon = root.GetComponent<ShurikenWeapon>();
                if (weapon == null)
                {
                    GenericRangedWeapon generic = root.GetComponent<GenericRangedWeapon>();
                    Require(generic != null, "템플릿 무기 컴포넌트");
                    Transform firePoint = generic.firePoint;
                    string poolTag = generic.projectilePoolTag;
                    Object.DestroyImmediate(generic);
                    weapon = root.AddComponent<ShurikenWeapon>();
                    weapon.firePoint = firePoint;
                    weapon.projectilePoolTag = poolTag;
                }

                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                Transform swingTransform = root.transform.Find("SwingArc");
                if (swingTransform == null)
                {
                    swingTransform = new GameObject("SwingArc").transform;
                    swingTransform.SetParent(root.transform, false);
                }
                if (!swingTransform.TryGetComponent(out SpriteRenderer swingRenderer))
                    swingRenderer = swingTransform.gameObject.AddComponent<SpriteRenderer>();
                swingRenderer.gameObject.layer = root.layer;
                swingRenderer.sharedMaterial = renderer.sharedMaterial;
                swingRenderer.sortingLayerID = renderer.sortingLayerID;
                swingRenderer.sortingOrder = renderer.sortingOrder;
                swingRenderer.sprite = null;

                var serialized = new SerializedObject(weapon);
                SerializedProperty list = serialized.FindProperty("tierFrames");
                list.arraySize = tiers.Length;
                for (int i = 0; i < tiers.Length; i++)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    SetSprites(element.FindPropertyRelative("spin"), tiers[i].spin);
                    SetSprites(element.FindPropertyRelative("trail"), tiers[i].trail);
                    SetSprites(element.FindPropertyRelative("glow"), tiers[i].glow);
                    SetSprites(element.FindPropertyRelative("tail"), tiers[i].tail);
                }
                SetSprites(serialized.FindProperty("swingFrames"), swing);
                serialized.FindProperty("swingRenderer").objectReferenceValue = swingRenderer;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath).GetComponent<ShurikenWeapon>();
        }

        private static void ConfigureChargePrefab(Sprite[] gatherFrames, Sprite[] loopFrames)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ChargePrefabPath);
            try
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                Animator oldAnimator = root.GetComponent<Animator>();
                if (oldAnimator != null) Object.DestroyImmediate(oldAnimator);

                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    visual = new GameObject("Visual").transform;
                    visual.SetParent(root.transform, false);
                }
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                visual.localScale = Vector3.one;

                SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
                if (sr == null) sr = visual.gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = gatherFrames[0];
                sr.sortingOrder = 2;

                AfterglowChargeEffect effect = root.GetComponent<AfterglowChargeEffect>();
                if (effect == null) effect = root.AddComponent<AfterglowChargeEffect>();
                var so = new SerializedObject(effect);
                so.FindProperty("visualRenderer").objectReferenceValue = sr;
                SetSprites(so.FindProperty("gatherFrames"), gatherFrames);
                SetSprites(so.FindProperty("loopFrames"), loopFrames);
                so.FindProperty("fullLoopFps").floatValue = 36f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, ChargePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureChargedFlashPrefab(Sprite[] releaseFrames)
        {
            const float fps = 25f; // 0.04s per frame, 5 frames = 0.20s
            string clipPath = ChargedFlashAnimFolder + "/AfterglowChargedFlash.anim";
            string controllerPath = ChargedFlashAnimFolder + "/AfterglowChargedFlash.controller";

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = fps;
            clip.wrapMode = WrapMode.Once;
            var keys = new ObjectReferenceKeyframe[releaseFrames.Length];
            for (int i = 0; i < releaseFrames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = releaseFrames[i] };

            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.startTime = 0f;
            settings.stopTime = releaseFrames.Length / fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent { time = releaseFrames.Length / fps, functionName = nameof(SpriteMuzzleFlashEffect.AnimationFinished) }
            });
            EditorUtility.SetDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller != null && controller.layers.Length > 0)
            {
                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                if (sm.defaultState != null) sm.defaultState.motion = clip;
                EditorUtility.SetDirty(controller);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(ChargedFlashPrefabPath);
            try
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = new Vector3(WeaponScale, WeaponScale, WeaponScale);

                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr != null) sr.sprite = releaseFrames[0];

                Animator anim = root.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.enabled = false;
                    if (controller != null) anim.runtimeAnimatorController = controller;
                }

                SpriteMuzzleFlashEffect muzzle = root.GetComponent<SpriteMuzzleFlashEffect>();
                Require(muzzle != null, "AfterglowChargedFlash SpriteMuzzleFlashEffect");
                var so = new SerializedObject(muzzle);
                so.FindProperty("animationClip").objectReferenceValue = clip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = false;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = false;
                so.FindProperty("sortingOrderOffset").intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, ChargedFlashPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void SetSprites(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void AddProjectileVisual()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ProjectilePath);
            try
            {
                if (root.GetComponent<ShurikenProjectileVisual>() != null) return;
                root.AddComponent<ShurikenProjectileVisual>();
                PrefabUtility.SaveAsPrefabAsset(root, ProjectilePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("잔향 표창 검증 실패: " + label);
        }
    }
}

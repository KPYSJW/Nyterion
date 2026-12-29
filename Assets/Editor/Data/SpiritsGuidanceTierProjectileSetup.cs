using System;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Nytherion.Editor
{
    /// <summary>정령의 인도 등급별 × 3색 투사체 시트를 임포트하고 클립·오버라이드 컨트롤러·무기 데이터·프리팹을 연결합니다.</summary>
    public static class SpiritsGuidanceTierProjectileSetup
    {
        private const string DataPath = HomingMagicSetup.DataPath;
        private const string ProjectilePath = HomingMagicSetup.ProjectilePath;
        private const string BaseControllerPath = HomingMagicSetup.ControllerPath;
        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/SpiritsGuidance/Tiers";
        private const string AnimationParentFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Homing";
        private const string OutputAnimationFolder = AnimationParentFolder + "/Tiers";

        private const int FrameCount = 4;
        private const float FrameRate = 12f;
        private const float PixelsPerUnit = 32f;

        private static readonly (Rarity rarity, string name, int cellSize)[] Tiers =
        {
            (Rarity.Common, "Common", 32),
            (Rarity.Uncommon, "Uncommon", 32),
            (Rarity.Rare, "Rare", 32),
            (Rarity.Epic, "Epic", 48),
            (Rarity.Legendary, "Legendary", 48)
        };

        private static readonly string[] Colors = { "Green", "Violet", "Amber" };

        [MenuItem("Tools/Nytherion/Homing Magic/Apply Tier Projectile Variants")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
                throw new InvalidOperationException("정령의 인도 WeaponData를 찾을 수 없습니다: " + DataPath);

            if (data.projectileAnimationVariants == null || data.projectileAnimationVariants.Length != Colors.Length)
                throw new InvalidOperationException("정령의 인도 기본 projectileAnimationVariants 3종을 먼저 확인해 주세요.");

            RuntimeAnimatorController baseController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(BaseControllerPath);
            if (baseController == null)
                throw new InvalidOperationException("기본 컨트롤러를 찾을 수 없습니다: " + BaseControllerPath);

            AnimationClip originalClip = baseController.animationClips.FirstOrDefault();
            if (originalClip == null)
                throw new InvalidOperationException("기본 컨트롤러에 원본 AnimationClip이 없습니다: " + BaseControllerPath);

            EnsureFolder(OutputAnimationFolder);

            int totalCount = Tiers.Length * Colors.Length;
            RuntimeAnimatorController[] tierVariants = new RuntimeAnimatorController[totalCount];

            for (int tierIndex = 0; tierIndex < Tiers.Length; tierIndex++)
            {
                var tier = Tiers[tierIndex];
                for (int colorIndex = 0; colorIndex < Colors.Length; colorIndex++)
                {
                    string colorName = Colors[colorIndex];
                    string baseName = $"SpiritsGuidanceProj_{tier.name}_{colorName}";
                    string texturePath = $"{SpriteFolder}/{baseName}.png";

                    Sprite[] frames = ImportAndSliceSheet(texturePath, baseName, tier.cellSize);
                    AnimationClip clip = CreateOrUpdateClip(tier.name, colorName, frames);
                    AnimatorOverrideController overrideController = CreateOrUpdateOverrideController(
                        tier.name, colorName, baseController, originalClip, clip);

                    int flatIndex = (int)tier.rarity * Colors.Length + colorIndex;
                    tierVariants[flatIndex] = overrideController;
                }
            }

            data.rarityProjectileAnimationVariants = tierVariants;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            EnsureProjectileRarityVisual();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            Verify(baseController, originalClip);
            Debug.Log($"[SpiritsGuidanceTierProjectileSetup] PASS: 정령의 인도 등급별 × 3색 투사체 {totalCount}종 연결 및 검증 완료");
        }

        private static Sprite[] ImportAndSliceSheet(string texturePath, string baseName, int cellSize)
        {
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("텍스처 임포터를 찾을 수 없습니다: " + texturePath);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null || texture.width != cellSize * FrameCount || texture.height != cellSize)
                throw new InvalidOperationException(
                    $"투사체 시트 크기가 예상({cellSize * FrameCount}x{cellSize})과 다릅니다: {texturePath} ({texture?.width}x{texture?.height})");

            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] existing = provider.GetSpriteRects() ?? Array.Empty<SpriteRect>();
            SpriteRect[] rects = new SpriteRect[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                string frameName = $"{baseName}_{i}";
                SpriteRect previous = existing.FirstOrDefault(r => r.name == frameName);
                GUID spriteId = previous != null && !previous.spriteID.Empty() ? previous.spriteID : GUID.Generate();
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i * cellSize, 0f, cellSize, cellSize),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    spriteID = spriteId
                };
            }

            provider.SetSpriteRects(rects);
            ISpriteNameFileIdDataProvider nameFileIdProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                nameFileIdProvider.SetNameFileIdPairs(
                    rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            }
            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] loaded = AssetDatabase.LoadAllAssetsAtPath(texturePath).OfType<Sprite>().ToArray();
            Sprite[] frames = new Sprite[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                string expectedName = $"{baseName}_{i}";
                frames[i] = loaded.FirstOrDefault(sprite => sprite.name == expectedName);
                if (frames[i] == null)
                    throw new InvalidOperationException($"슬라이스된 스프라이트를 찾을 수 없습니다: {texturePath} / {expectedName}");
            }

            return frames;
        }

        private static AnimationClip CreateOrUpdateClip(string tierName, string colorName, Sprite[] frames)
        {
            string clipName = $"SpiritsGuidanceLoop_{tierName}_{colorName}";
            string clipPath = $"{OutputAnimationFolder}/{clipName}.anim";

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = clipName };
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.ClearCurves();
            clip.frameRate = FrameRate;

            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[FrameCount];
            for (int i = 0; i < FrameCount; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / FrameRate,
                    value = frames[i]
                };
            }

            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = true;
            clipSettings.startTime = 0f;
            clipSettings.stopTime = FrameCount / FrameRate;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            return clip;
        }

        private static AnimatorOverrideController CreateOrUpdateOverrideController(
            string tierName,
            string colorName,
            RuntimeAnimatorController baseController,
            AnimationClip originalClip,
            AnimationClip overrideClip)
        {
            string controllerName = $"SpiritsGuidanceVariant_{tierName}_{colorName}";
            string controllerPath = $"{OutputAnimationFolder}/{controllerName}.overrideController";

            AnimatorOverrideController controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(controllerPath);
            if (controller == null)
            {
                controller = new AnimatorOverrideController(baseController) { name = controllerName };
                AssetDatabase.CreateAsset(controller, controllerPath);
            }
            else if (controller.runtimeAnimatorController != baseController)
            {
                controller.runtimeAnimatorController = baseController;
            }

            controller[originalClip] = overrideClip;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static void EnsureProjectileRarityVisual()
        {
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
            if (prefabAsset == null)
                throw new InvalidOperationException("투사체 프리팹을 찾을 수 없습니다: " + ProjectilePath);

            if (prefabAsset.GetComponent<ProjectileRarityVisual>() != null)
                return;

            GameObject root = PrefabUtility.LoadPrefabContents(ProjectilePath);
            try
            {
                if (root.GetComponent<ProjectileRarityVisual>() == null)
                {
                    root.AddComponent<ProjectileRarityVisual>();
                    PrefabUtility.SaveAsPrefabAsset(root, ProjectilePath);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Verify(RuntimeAnimatorController baseController, AnimationClip originalClip)
        {
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
                throw new InvalidOperationException("검증 실패: WeaponData를 불러올 수 없습니다.");

            if (data.projectileAnimationVariants == null || data.projectileAnimationVariants.Length != Colors.Length ||
                data.projectileAnimationVariants.Any(variant => variant == null))
                throw new InvalidOperationException("검증 실패: 기본 projectileAnimationVariants 3종이 손상되었습니다.");

            int expectedCount = Tiers.Length * Colors.Length;
            if (data.rarityProjectileAnimationVariants == null || data.rarityProjectileAnimationVariants.Length != expectedCount)
                throw new InvalidOperationException(
                    $"검증 실패: rarityProjectileAnimationVariants 길이 불일치 ({data.rarityProjectileAnimationVariants?.Length ?? 0} != {expectedCount})");

            EditorCurveBinding spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            float expectedLength = FrameCount / FrameRate;

            for (int tierIndex = 0; tierIndex < Tiers.Length; tierIndex++)
            {
                var tier = Tiers[tierIndex];
                for (int colorIndex = 0; colorIndex < Colors.Length; colorIndex++)
                {
                    string colorName = Colors[colorIndex];
                    int flatIndex = (int)tier.rarity * Colors.Length + colorIndex;
                    RuntimeAnimatorController entry = data.rarityProjectileAnimationVariants[flatIndex];
                    if (entry == null)
                        throw new InvalidOperationException($"검증 실패: 인덱스 {flatIndex} ({tier.name}/{colorName})가 null입니다.");

                    AnimatorOverrideController overrideController = entry as AnimatorOverrideController;
                    if (overrideController == null || overrideController.runtimeAnimatorController != baseController)
                        throw new InvalidOperationException(
                            $"검증 실패: 인덱스 {flatIndex}의 기본 컨트롤러가 Homing.controller가 아닙니다.");

                    AnimationClip clip = overrideController[originalClip];
                    if (clip == null)
                        throw new InvalidOperationException($"검증 실패: 인덱스 {flatIndex}의 오버라이드 클립이 null입니다.");

                    if (!Mathf.Approximately(clip.frameRate, FrameRate))
                        throw new InvalidOperationException($"검증 실패: {clip.name}의 frameRate가 {FrameRate}가 아닙니다 ({clip.frameRate}).");

                    AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                    if (!clipSettings.loopTime)
                        throw new InvalidOperationException($"검증 실패: {clip.name}에 loopTime이 켜져 있지 않습니다.");

                    if (Mathf.Abs(clip.length - expectedLength) > 0.001f)
                        throw new InvalidOperationException(
                            $"검증 실패: {clip.name}의 길이가 {expectedLength:0.####}초가 아닙니다 ({clip.length:0.####}초).");

                    ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, spriteBinding);
                    if (keys == null || keys.Length != FrameCount)
                        throw new InvalidOperationException(
                            $"검증 실패: {clip.name}의 스프라이트 키프레임 수가 {FrameCount}가 아닙니다 ({keys?.Length ?? 0}).");

                    string expectedBaseName = $"SpiritsGuidanceProj_{tier.name}_{colorName}";
                    string expectedTexturePath = $"{SpriteFolder}/{expectedBaseName}.png";
                    for (int f = 0; f < FrameCount; f++)
                    {
                        Sprite sprite = keys[f].value as Sprite;
                        if (sprite == null)
                            throw new InvalidOperationException($"검증 실패: {clip.name} 프레임 {f}의 스프라이트가 null입니다.");

                        string actualPath = AssetDatabase.GetAssetPath(sprite);
                        if (!string.Equals(actualPath, expectedTexturePath, StringComparison.Ordinal))
                            throw new InvalidOperationException(
                                $"검증 실패: {clip.name} 프레임 {f}가 잘못된 시트를 참조합니다 ({actualPath} != {expectedTexturePath}).");

                        string expectedSpriteName = $"{expectedBaseName}_{f}";
                        if (!string.Equals(sprite.name, expectedSpriteName, StringComparison.Ordinal))
                            throw new InvalidOperationException(
                                $"검증 실패: {clip.name} 프레임 {f}의 스프라이트 이름이 다릅니다 ({sprite.name} != {expectedSpriteName}).");

                        Rect expectedRect = new Rect(f * tier.cellSize, 0f, tier.cellSize, tier.cellSize);
                        if (sprite.rect != expectedRect)
                            throw new InvalidOperationException(
                                $"검증 실패: {clip.name} 프레임 {f}의 영역이 다릅니다 ({sprite.rect} != {expectedRect}).");
                    }
                }
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
            if (prefab == null || prefab.GetComponent<ProjectileRarityVisual>() == null)
                throw new InvalidOperationException("검증 실패: 투사체 프리팹에 ProjectileRarityVisual이 없습니다.");
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int slash = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, slash);
            string name = folderPath.Substring(slash + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}

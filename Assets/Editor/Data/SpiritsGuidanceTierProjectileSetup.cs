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

            Debug.Log($"[SpiritsGuidanceTierProjectileSetup] 정령의 인도 등급별 × 3색 투사체 {totalCount}종 연결 완료");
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

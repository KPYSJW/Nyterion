using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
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
    public static class IgnitionMuzzleSetup
    {

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Ignition/TierMuzzle";
        private const string AnimFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/IgnitionTierMuzzle";
        private const string PrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string IgnitionAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Ignition.asset";
        private const string FrenzyAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Frenzy.asset";

        private const float PixelsPerUnit = 32f;
        private const float ClipFps = 25f;
        private static readonly Vector2Int NormalCell = new Vector2Int(128, 64);
        private static readonly Vector2 NormalPivot = new Vector2(0.5f, 0.5f);
        private const int NormalFrameCount = 8;

        private static readonly Vector2Int ChargedCell = new Vector2Int(160, 96);
        private static readonly Vector2 ChargedPivot = new Vector2(0.4f, 0.5f);
        private const int ChargedFrameCount = 10;

        internal static readonly string[] TierNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        internal static readonly Rarity[] Tiers =
        {
            Rarity.Common,
            Rarity.Uncommon,
            Rarity.Rare,
            Rarity.Epic,
            Rarity.Legendary
        };

        [MenuItem("Tools/Nytherion/발사 연출/인화 등급별 발사 이펙트 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            EnsureFolder(AnimFolder);
            EnsureFolder(PrefabFolder);

            WeaponData ignition = AssetDatabase.LoadAssetAtPath<WeaponData>(IgnitionAssetPath);
            if (ignition == null)
            {
                throw new InvalidOperationException("Ignition.asset을 찾을 수 없습니다: " + IgnitionAssetPath);
            }

            var normalPrefabs = new GameObject[TierNames.Length];
            var chargedPrefabs = new GameObject[TierNames.Length];
            var log = new List<string>();

            for (int i = 0; i < TierNames.Length; i++)
            {
                string tier = TierNames[i];

                string normalName = "IgnitionMuzzle_" + tier;
                string normalSheetPath = SpriteFolder + "/" + normalName + ".png";
                SliceSheet(normalSheetPath, NormalCell, NormalFrameCount, NormalPivot);
                Sprite[] normalFrames = LoadFrames(normalSheetPath);
                if (normalFrames.Length != NormalFrameCount)
                {
                    throw new InvalidOperationException($"{normalName} 프레임 수 불일치: {normalFrames.Length}");
                }
                normalPrefabs[i] = CreateOrUpdateEffectAssets(normalName, normalFrames);
                log.Add($"PASS {normalName}: {normalFrames.Length}f, {ClipFps}fps, pivot {NormalPivot}");

                string chargedName = "IgnitionCharged_" + tier;
                string chargedSheetPath = SpriteFolder + "/" + chargedName + ".png";
                SliceSheet(chargedSheetPath, ChargedCell, ChargedFrameCount, ChargedPivot);
                Sprite[] chargedFrames = LoadFrames(chargedSheetPath);
                if (chargedFrames.Length != ChargedFrameCount)
                {
                    throw new InvalidOperationException($"{chargedName} 프레임 수 불일치: {chargedFrames.Length}");
                }
                chargedPrefabs[i] = CreateOrUpdateEffectAssets(chargedName, chargedFrames);
                log.Add($"PASS {chargedName}: {chargedFrames.Length}f, {ClipFps}fps, pivot {ChargedPivot}");
            }

            var serializedIgnition = new SerializedObject(ignition);
            AssignObjectArray(serializedIgnition.FindProperty("rarityFireEffectPrefabs"), normalPrefabs);
            AssignObjectArray(serializedIgnition.FindProperty("rarityChargedFireEffectPrefabs"), chargedPrefabs);
            serializedIgnition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ignition);
            AssetDatabase.SaveAssets();

            Debug.Log("[IgnitionMuzzleSetup] 인화 등급별 발사 이펙트 10종 적용 완료");
        }


        internal static void SliceSheet(string assetPath, Vector2Int cell, int expectedFrames, Vector2 pivot, float pixelsPerUnit = PixelsPerUnit)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("텍스처 임포터를 찾을 수 없습니다: " + assetPath);
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
            {
                throw new InvalidOperationException("텍스처를 로드할 수 없습니다: " + assetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();

            // 텍스처 원본 크기 재확인
            tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            int columns = tex.width / cell.x;
            int rows = tex.height / cell.y;
            if (tex.width % cell.x != 0 || tex.height % cell.y != 0 || columns * rows != expectedFrames)
            {
                throw new InvalidOperationException(
                    $"{assetPath} 크기({tex.width}x{tex.height})가 {cell.x}x{cell.y} x {expectedFrames}와 맞지 않습니다.");
            }

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            SpriteRect[] previous = provider.GetSpriteRects();
            var rects = new SpriteRect[expectedFrames];
            string prefix = Path.GetFileNameWithoutExtension(assetPath);
            SpriteAlignment alignment = pivot == new Vector2(0.5f, 0.5f)
                ? SpriteAlignment.Center
                : SpriteAlignment.Custom;

            for (int i = 0; i < expectedFrames; i++)
            {
                var rect = new Rect((i % columns) * cell.x, (rows - 1 - i / columns) * cell.y, cell.x, cell.y);
                SpriteRect existing = previous.FirstOrDefault(v => v.rect == rect);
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
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        internal static Sprite[] LoadFrames(string sheetPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(sheetPath)
                .OfType<Sprite>()
                .OrderByDescending(s => s.rect.y)
                .ThenBy(s => s.rect.x)
                .ToArray();
        }

        private static GameObject CreateOrUpdateEffectAssets(string assetName, Sprite[] frames)
        {
            return CreateOrUpdateEffectAssets(AnimFolder, PrefabFolder, assetName, frames, ClipFps);
        }

        internal static GameObject CreateOrUpdateEffectAssets(
            string animFolder,
            string prefabFolder,
            string assetName,
            Sprite[] frames,
            float clipFps = ClipFps)
        {
            string clipPath = animFolder + "/" + assetName + ".anim";
            string controllerPath = animFolder + "/" + assetName + ".controller";
            string prefabPath = prefabFolder + "/" + assetName + ".prefab";

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = clipFps;
            clip.wrapMode = WrapMode.Once;
            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / clipFps, value = frames[i] };
            }
            AnimationUtility.SetObjectReferenceCurve(
                clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                keys);

            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = false;
            clipSettings.startTime = 0f;
            clipSettings.stopTime = frames.Length / clipFps;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);

            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent
                {
                    time = keys[frames.Length - 1].time,
                    functionName = nameof(SpriteMuzzleFlashEffect.AnimationFinished)
                }
            });
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Fire");
            if (state == null) state = machine.AddState("Fire");
            state.motion = clip;
            state.speed = 1f;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject root = existingPrefab != null ? PrefabUtility.LoadPrefabContents(prefabPath) : new GameObject(assetName);
            GameObject saved;
            try
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                var effect = root.GetComponent<SpriteMuzzleFlashEffect>() ?? root.AddComponent<SpriteMuzzleFlashEffect>();
                var so = new SerializedObject(effect);
                so.FindProperty("animationClip").objectReferenceValue = clip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = true;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = false;
                so.FindProperty("lockPoseAndSortingOnPlay").boolValue = false;
                so.FindProperty("followWeaponOrigin").boolValue = true;
                so.FindProperty("replaceActiveOnSameMuzzle").boolValue = true;
                so.FindProperty("sortingOrderOffset").intValue = 2;
                so.FindProperty("minimumSortingOrder").intValue = -32768;
                so.ApplyModifiedPropertiesWithoutUndo();

                var renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                if (renderer.sharedMaterial == null)
                {
                    renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                }
                renderer.enabled = true;

                var animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = false;

                saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                if (existingPrefab != null) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            return saved;
        }

        internal static void AssignObjectArray(SerializedProperty arrayProp, GameObject[] items)
        {
            arrayProp.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        internal static int GetDefaultExecutionOrder(Type type)
        {
            var attr = type.GetCustomAttribute<DefaultExecutionOrder>();
            return attr != null ? attr.order : 0;
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}

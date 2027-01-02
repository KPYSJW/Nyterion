using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class LightningSpriteSetup
    {
        private const string Sheet = "Assets/Nytherion/Art/Combat/VFX/Sprites/Shared/LightningSpriteSheet.png";
        private const string Animation = "Assets/Nytherion/Art/Combat/VFX/Animations/LightningSprite.anim";
        private const string Controller = "Assets/Nytherion/Art/Combat/VFX/Animations/LightningSprite.controller";
        private const string Segment = "Assets/Prefabs/Gameplay/Combat/VFX/LightningSpriteSegment.prefab";
        private const string Original = "Assets/Prefabs/Gameplay/Combat/VFX/ChainLightningVFX.prefab";
        private const string SpriteEffect = "Assets/Prefabs/Gameplay/Combat/VFX/ChainLightningSpriteVFX.prefab";
        private const string Weapon = "Assets/Prefabs/Gameplay/Combat/Proj/StormbringerProj.prefab";
        private const string LaserSheet = "Assets/Nytherion/Art/Combat/VFX/Sprites/Shared/LaserEffect.png";
        private const string LaserSegment = "Assets/Prefabs/Gameplay/Combat/VFX/StormbringerLaserSegment.prefab";
        private const string LaserEffect = "Assets/Prefabs/Gameplay/Combat/VFX/StormbringerLaserVFX.prefab";
        private const string Relics = "Assets/Nytherion/Data/ScriptableObjects/Relics/";

        [MenuItem("Tools/Nytherion/번개 이펙트/번개부르미 LaserEffect 적용")]
        public static void ApplyLaser()
        {
            RequireEditMode();
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(LaserSheet);
            Require(sheet != null && sheet.width == 384 && sheet.height == 64, "LaserEffect 시트 384×64");
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(sheet);
            Require(frames.Length == 6 && frames.All(frame => frame.rect.size == new Vector2(64f, 64f)), "LaserEffect 64×64 6프레임");
            Require(frames.All(frame => frame.border == Vector4.zero && frame.pivot == new Vector2(32f, 32f)), "LaserEffect 중앙 피벗·테두리 없음");

            // 원본 슬라이스와 GUID를 보존하고 타일 표시에 필요한 전체 사각형 메시만 보장합니다.
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(LaserSheet);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                frames = WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(LaserSheet));
            }

            GameObject segment = new GameObject("StormbringerLaserSegment");
            GameObject savedSegment;
            try
            {
                SpriteRenderer renderer = segment.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.tileMode = SpriteTileMode.Continuous;
                renderer.size = frames[0].bounds.size;
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                savedSegment = PrefabUtility.SaveAsPrefabAsset(segment, LaserSegment);
            }
            finally { Object.DestroyImmediate(segment); }

            GameObject root = PrefabUtility.LoadPrefabContents(
                AssetDatabase.LoadAssetAtPath<GameObject>(LaserEffect) != null ? LaserEffect : SpriteEffect);
            try
            {
                root.name = "StormbringerLaserVFX";
                ChainLightningVFX effect = root.GetComponent<ChainLightningVFX>();
                SerializedObject serialized = new SerializedObject(effect);
                serialized.FindProperty("spriteSegmentPrefab").objectReferenceValue = savedSegment.GetComponent<SpriteRenderer>();
                serialized.FindProperty("spriteHeight").floatValue = 1f;
                SerializedProperty spriteFrames = serialized.FindProperty("spriteFrames");
                spriteFrames.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) spriteFrames.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                // 기존 번개의 0.2초 수명 안에서 원본의 여섯 프레임을 함께 재생합니다.
                serialized.FindProperty("spriteFramesPerSecond").floatValue = 30f;
                serialized.FindProperty("spriteFrameOffset").intValue = 0;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                effect.duration = 0.2f;
                root.GetComponent<LineRenderer>().enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, LaserEffect);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            ChainLightningVFX prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LaserEffect).GetComponent<ChainLightningVFX>();
            GameObject weapon = PrefabUtility.LoadPrefabContents(Weapon);
            try
            {
                SerializedObject serialized = new SerializedObject(weapon.GetComponent<LightningProj>());
                serialized.FindProperty("lightningEffectPrefab").objectReferenceValue = prefab;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(weapon, Weapon);
            }
            finally { PrefabUtility.UnloadPrefabContents(weapon); }

            Debug.Log("[LightningSpriteSetup] 번개부르미에 LaserEffect 적용 완료");
        }

        [MenuItem("Tools/Nytherion/번개 이펙트/새 스프라이트 번개 적용")]
        public static void CreateAndApply()
        {
            RequireEditMode();
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(Sheet);
            Require(sheet != null && sheet.width == 384 && sheet.height == 64, "원본 시트 384×64");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(64, 64), 64f);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(sheet);
            Require(frames.Length == 6 && frames.All(frame => frame.rect.size == new Vector2(64f, 64f)), "64×64 6프레임");

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Animation);
            if (clip == null) { clip = new AnimationClip { name = "LightningSprite" }; AssetDatabase.CreateAsset(clip, Animation); }
            clip.frameRate = 30f;
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                frames.Select((frame, index) => new ObjectReferenceKeyframe { time = index / 30f, value = frame }).ToArray());
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = true;
            clipSettings.startTime = 0f;
            clipSettings.stopTime = frames.Length / 30f;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(item => item.state).FirstOrDefault(item => item.name == "Lightning");
            if (state == null) state = machine.AddState("Lightning");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(Segment);
            GameObject segment = existing != null ? PrefabUtility.LoadPrefabContents(Segment) : new GameObject("LightningSpriteSegment");
            GameObject savedSegment;
            try
            {
                SpriteRenderer renderer = segment.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = segment.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.drawMode = SpriteDrawMode.Tiled;
                renderer.tileMode = SpriteTileMode.Continuous;
                renderer.size = Vector2.one;
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                Animator animator = segment.GetComponent<Animator>();
                if (animator == null) animator = segment.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // 조각 사이의 프레임 차이는 상위 번개가 공통 시간 기준으로 갱신합니다.
                animator.enabled = false;
                savedSegment = PrefabUtility.SaveAsPrefabAsset(segment, Segment);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(segment);
                else Object.DestroyImmediate(segment);
            }

            existing = AssetDatabase.LoadAssetAtPath<GameObject>(SpriteEffect);
            GameObject root = PrefabUtility.LoadPrefabContents(existing != null ? SpriteEffect : Original);
            try
            {
                root.name = "ChainLightningSpriteVFX";
                ChainLightningVFX effect = root.GetComponent<ChainLightningVFX>();
                SerializedObject serialized = new SerializedObject(effect);
                serialized.FindProperty("spriteSegmentPrefab").objectReferenceValue = savedSegment.GetComponent<SpriteRenderer>();
                serialized.FindProperty("spriteHeight").floatValue = 1f;
                SerializedProperty spriteFrames = serialized.FindProperty("spriteFrames");
                spriteFrames.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) spriteFrames.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                serialized.FindProperty("spriteFramesPerSecond").floatValue = clip.frameRate;
                serialized.FindProperty("spriteFrameOffset").intValue = 1;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                effect.duration = frames.Length / clip.frameRate;
                root.GetComponent<LineRenderer>().enabled = false;
                PrefabUtility.SaveAsPrefabAsset(root, SpriteEffect);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            ChainLightningVFX prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SpriteEffect).GetComponent<ChainLightningVFX>();
            Assign(prefab);
            Debug.Log("[LightningSpriteSetup] 64×64 6프레임 번개 적용 완료. Tools/Nytherion/번개 이펙트에서 기존 번개로 전환할 수 있습니다.");
        }

        [MenuItem("Tools/Nytherion/번개 이펙트/기존 번개 적용")]
        public static void ApplyOriginal()
        {
            RequireEditMode();
            Assign(AssetDatabase.LoadAssetAtPath<GameObject>(Original).GetComponent<ChainLightningVFX>());
            Debug.Log("[LightningSpriteSetup] 번개부르미·폭풍사수·연쇄 폭풍에 기존 번개 적용 완료");
        }

        [MenuItem("Tools/Nytherion/번개 이펙트/새 스프라이트 번개 적용", true)]
        [MenuItem("Tools/Nytherion/번개 이펙트/기존 번개 적용", true)]
        [MenuItem("Tools/Nytherion/번개 이펙트/번개부르미 LaserEffect 적용", true)]
        private static bool CanApply() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static void Assign(ChainLightningVFX prefab)
        {
            Require(prefab != null, "번개 프리팹");
            GameObject weapon = PrefabUtility.LoadPrefabContents(Weapon);
            try
            {
                SerializedObject serialized = new SerializedObject(weapon.GetComponent<LightningProj>());
                serialized.FindProperty("lightningEffectPrefab").objectReferenceValue = prefab;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(weapon, Weapon);
            }
            finally { PrefabUtility.UnloadPrefabContents(weapon); }
            RelicTranscendenceData storm = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(Relics + "LightningPursuitTranscendence.asset");
            foreach (DashChainLightningEffect effect in storm.effectModules.SelectMany(module => module.effects).OfType<DashChainLightningEffect>())
                effect.lightningEffectPrefab = prefab;
            EditorUtility.SetDirty(storm);
            AssetDatabase.SaveAssetIfDirty(storm);
            RelicSetBonusData archer = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(Relics + "StormArcherSet.asset");
            foreach (CriticalChainLightningEffect effect in archer.bonusModules.SelectMany(module => module.effects).OfType<CriticalChainLightningEffect>())
                effect.lightningEffectPrefab = prefab;
            EditorUtility.SetDirty(archer);
            AssetDatabase.SaveAssetIfDirty(archer);
            Require(storm.effectModules.SelectMany(module => module.effects).OfType<DashChainLightningEffect>().All(effect => effect.lightningEffectPrefab == prefab) &&
                archer.bonusModules.SelectMany(module => module.effects).OfType<CriticalChainLightningEffect>().All(effect => effect.lightningEffectPrefab == prefab), "유물 번개 연결");
            var weaponReference = new SerializedObject(AssetDatabase.LoadAssetAtPath<GameObject>(Weapon).GetComponent<LightningProj>());
            Require(weaponReference.FindProperty("lightningEffectPrefab").objectReferenceValue == prefab, "번개부르미 연결");
        }

        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("플레이 모드를 종료하고 전환해 주세요.");
        }

        private static void Require(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("스프라이트 번개 검증 실패: " + label);
        }
    }
}

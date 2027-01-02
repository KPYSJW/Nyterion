using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class LightningImpactSetup
    {
        private const string Sheet = "Assets/Nytherion/Art/Combat/VFX/Sprites/Shared/LightningImpactSheet.png";
        private const string Clip = "Assets/Nytherion/Art/Combat/VFX/Animations/LightningImpact.anim";
        private const string Controller = "Assets/Nytherion/Art/Combat/VFX/Animations/LightningImpact.controller";
        private const string Prefab = "Assets/Prefabs/Gameplay/Combat/VFX/LightningImpactVFX.prefab";
        private static readonly string[] Beams =
        {
            "Assets/Prefabs/Gameplay/Combat/VFX/ChainLightningVFX.prefab",
            "Assets/Prefabs/Gameplay/Combat/VFX/ChainLightningSpriteVFX.prefab"
        };

        [MenuItem("Tools/Nytherion/번개 이펙트/대상 중심 피격 번개 설정")]
        public static void CreateAndAssign()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("편집 모드에서 설정해 주세요.");
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(Sheet);
            Require(sheet != null && sheet.width == 128 && sheet.height == 32, "128×32 원본 시트");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(32, 32), 32f);
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(sheet);
            Require(frames.Length == 4 && frames.All(frame => frame.rect.size == new Vector2(32f, 32f)), "32×32 4프레임");
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Clip);
            if (clip == null) { clip = new AnimationClip { name = "LightningImpact" }; AssetDatabase.CreateAsset(clip, Clip); }
            clip.frameRate = 20f;
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                frames.Select((frame, index) => new ObjectReferenceKeyframe { time = index / 20f, value = frame }).ToArray());
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = false;
            clipSettings.startTime = 0f;
            clipSettings.stopTime = frames.Length / 20f;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(item => item.state).FirstOrDefault(item => item.name == "Impact");
            if (state == null) state = machine.AddState("Impact");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            GameObject root = existing != null ? PrefabUtility.LoadPrefabContents(Prefab) : new GameObject("LightningImpactVFX");
            GameObject saved;
            try
            {
                LightningImpactVFX effect = root.GetComponent<LightningImpactVFX>();
                if (effect == null) effect = root.AddComponent<LightningImpactVFX>();
                SerializedObject serialized = new SerializedObject(effect);
                serialized.FindProperty("animationClip").objectReferenceValue = clip;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
                Animator animator = root.GetComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.enabled = false;
                saved = PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            foreach (string beam in Beams)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(beam);
                try
                {
                    SerializedObject serialized = new SerializedObject(contents.GetComponent<ChainLightningVFX>());
                    serialized.FindProperty("impactEffectPrefab").objectReferenceValue = saved.GetComponent<LightningImpactVFX>();
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(contents, beam);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                Require(AssetDatabase.LoadAssetAtPath<GameObject>(beam).GetComponent<ChainLightningVFX>().HasImpactEffect, "번개 프리팹 피격 애니메이션 연결");
            }
            Debug.Log("[LightningImpactSetup] 적 몸체 중심 피격 번개 설정 및 검증 완료");
        }

        private static void Require(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("피격 번개 검증 실패: " + label);
        }
    }
}

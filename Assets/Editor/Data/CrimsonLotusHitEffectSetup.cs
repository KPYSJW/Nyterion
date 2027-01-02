using System;
using System.IO;
using System.Linq;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    public static class CrimsonLotusHitEffectSetup
    {
        private const string AnimationRoot = "Assets/Nytherion/Art/Combat/VFX/Animations";
        private const string ControllerPath = AnimationRoot + "/CrimsonLotusHit.controller";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/CrimsonLotusHitVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/CrimsonLotus.asset";
        private static readonly string[] States = { "Hit1", "Hit3" };
        private static string SheetPath(int index) => $"Assets/Nytherion/Art/Combat/VFX/Sprites/CrimsonLotus{States[index]}.png";

        [MenuItem("Tools/Nytherion/CrimsonLotus/타격 애니메이션 2종 연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState entry in machine.states)
            {
                if (entry.state.name == "Hit2") machine.RemoveState(entry.state);
            }
            Sprite firstSprite = null;
            for (int i = 0; i < States.Length; i++)
            {
                string path = SheetPath(i);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                int count = 6;
                Require(sheet != null && sheet.width == count * 64 && sheet.height == 64, "64×64 가로 시트");
                WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(64, 64), 64f);
                Sprite[] frames = WeaponFireEffectAssets.LoadFrames(sheet);
                Require(frames.Length == count, "시트 프레임 수");
                if (i == 0) firstSprite = frames[0];
                string clipPath = AnimationRoot + $"/CrimsonLotus{States[i]}.anim";
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                if (clip == null)
                {
                    clip = new AnimationClip { name = "CrimsonLotus" + States[i] };
                    AssetDatabase.CreateAsset(clip, clipPath);
                }
                clip.frameRate = 20f;
                clip.wrapMode = WrapMode.Once;
                AnimationUtility.SetObjectReferenceCurve(clip,
                    EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                    frames.Select((frame, index) => new ObjectReferenceKeyframe { time = index / 20f, value = frame }).ToArray());
                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = false;
                settings.startTime = 0f;
                settings.stopTime = count / 20f;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                // 마지막 프레임도 한 프레임 동안 표시한 뒤 풀로 반환합니다.
                AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent
                {
                    time = count / 20f, functionName = nameof(PooledVFXAnimationEvent.AnimationFinished)
                } });
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssetIfDirty(clip);
                AnimatorState state = machine.states.Select(entry => entry.state).FirstOrDefault(entry => entry.name == States[i]);
                if (state == null) state = machine.AddState(States[i]);
                state.motion = clip;
                state.speed = 1f;
                if (i == 0) machine.defaultState = state;
                EditorUtility.SetDirty(state);
            }
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = existing != null ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("CrimsonLotusHitVFX");
            if (existing == null) SceneManager.MoveGameObjectToScene(root, preview);
            GameObject prefab;
            try
            {
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = firstSprite;
                renderer.color = Color.white;
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                var effect = root.GetComponent<PooledVFXAnimationEvent>();
                if (effect == null) effect = root.AddComponent<PooledVFXAnimationEvent>();
                var serialized = new SerializedObject(effect);
                serialized.FindProperty("poolTag").stringValue = "CrimsonLotusHitVFX";
                SerializedProperty states = serialized.FindProperty("animationStates");
                states.arraySize = States.Length;
                for (int i = 0; i < States.Length; i++) states.GetArrayElementAtIndex(i).stringValue = States[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
                prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
            CrimsonLotusWeaponData data = AssetDatabase.LoadAssetAtPath<CrimsonLotusWeaponData>(DataPath);
            Require(data != null && prefab != null, "무기·타격 프리팹");
            data.hitEffectPrefab = prefab;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }

        private static void Require(bool condition, string detail)
        {
            if (!condition) throw new InvalidOperationException("CrimsonLotus 타격 검증 실패: " + detail);
        }
    }
}

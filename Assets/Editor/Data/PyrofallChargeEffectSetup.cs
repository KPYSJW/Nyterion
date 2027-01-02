using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    public static class PyrofallChargeEffectSetup
    {
        public const string ImagePath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Pyrofall/PyrofallCharging.png";
        public const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/PyrofallCharging.prefab";
        private const string AnimationFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/PyrofallCharging";

        [MenuItem("Tools/Nytherion/Pyrofall/Create Charging Effect")]
        public static void Create()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 차징 이펙트를 생성해 주세요.");
            AssetDatabase.ImportAsset(ImagePath, ImportAssetOptions.ForceSynchronousImport);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(ImagePath);
            if (sheet == null || sheet.width != 384 || sheet.height != 64)
                throw new InvalidOperationException("차징 이미지의 64×64, 6프레임 구성을 확인해 주세요.");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(64, 64), 32f);
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(sheet);
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(PyrofallWeaponSetup.DataPath);
            if (data == null || frames.Length != 6)
                throw new InvalidOperationException("파이로폴 데이터 또는 차징 프레임이 누락되었습니다.");
            if (!AssetDatabase.IsValidFolder(AnimationFolder))
                AssetDatabase.CreateFolder("Assets/Nytherion/Art/Combat/VFX/Animations/Weapons", "PyrofallCharging");
            string clipPath = AnimationFolder + "/PyrofallCharging.anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.frameRate = 12f;
            clip.wrapMode = WrapMode.Loop;
            // 마지막 프레임도 같은 시간 동안 유지한 후 첫 프레임으로 돌아갑니다.
            var keys = new ObjectReferenceKeyframe[7];
            for (int i = 0; i < 6; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / 12f, value = frames[i] };
            keys[6] = new ObjectReferenceKeyframe { time = 0.5f, value = frames[0] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("Visual", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.startTime = 0f;
            settings.stopTime = 0.5f;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            string controllerPath = AnimationFolder + "/PyrofallCharging.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(entry => entry.state).FirstOrDefault(entry => entry.name == "Charging");
            if (state == null) state = machine.AddState("Charging");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            GameObject root = existing != null ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("PyrofallCharging");
            try
            {
                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    visual = new GameObject("Visual").transform;
                    visual.SetParent(root.transform, false);
                }
                visual.localPosition = new Vector3(0f, 0.68f, 0f);
                visual.localScale = Vector3.one * 0.75f;
                SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = visual.gameObject.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                renderer.sortingOrder = 2;
                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                data.chargeEffectPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (existing != null) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log("[PyrofallCharging] 6프레임 차징 애니메이션 생성 및 WeaponData 연결 완료.");
        }
    }
}


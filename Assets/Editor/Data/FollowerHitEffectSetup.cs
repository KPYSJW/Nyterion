using System;
using System.IO;
using System.Linq;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class FollowerHitEffectSetup
    {
        private const string Art = "Assets/Nytherion/Art/Characters/Companions/Drone/Effects/";
        private const string Combat = "Assets/Prefabs/Gameplay/Combat/";
        private const string Request = "output/follower-hit/setup.request";
        private const float Fps = 25f;

        static FollowerHitEffectSetup()
        {
            if (File.Exists(Request))
                EditorApplication.update += ProcessRequest;
        }

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.update -= ProcessRequest;
            if (!File.Exists(Request)) return;
            File.Delete(Request);
            Apply();
        }

        [MenuItem("Nytherion/동반 유물 타격 효과 설정")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            foreach (string name in new[] { "Sentinel", "Venenus", "Glacia", "Malleus", "Daemon", "Lumen", "Ignis", "Fulmen" })
            {
                string projectile = Combat + "Proj/" + name + "Proj.prefab";
                bool directional = name == "Sentinel" || name == "Venenus";
                string sheet = Art + name + "_Hit.png";
                AssetDatabase.ImportAsset(sheet, ImportAssetOptions.ForceSynchronousImport);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(sheet);
                if (texture == null || texture.width != 432 || texture.height != 48)
                    throw new InvalidOperationException(sheet);
                WeaponFireEffectAssets.SliceGrid(texture, new Vector2Int(48, 48), 32f);
                var sprites = WeaponFireEffectAssets.LoadFrames(AssetDatabase.LoadAssetAtPath<Texture2D>(sheet));
                if (sprites.Length != 9) throw new InvalidOperationException(sheet);
                var clip = CreateClip(name, sprites);
                var controller = CreateController(name, clip);
                var effect = CreateEffect(name, sprites, clip, controller, directional);
                if (effect == null) throw new InvalidOperationException(name);
                using (var scope = new PrefabUtility.EditPrefabContentsScope(projectile))
                {
                    var collision = scope.prefabContentsRoot.GetComponent<CollisionObject>();
                    collision.hitEffectPrefab = effect;
                    collision.alignHitEffectToIncomingDirection = directional;
                }

                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(projectile).GetComponent<CollisionObject>();
                if (saved.hitEffectPrefab != effect || saved.alignHitEffectToIncomingDirection != directional ||
                    effect.GetComponent<PooledVFXAnimationEvent>().UseUprightTravelDirection != directional ||
                    effect.GetComponent<Animator>().runtimeAnimatorController != controller ||
                    controller.layers[0].stateMachine.defaultState.motion != clip ||
                    clip.isLooping || Mathf.Abs(clip.length - 9f / Fps) > 0.001f ||
                    AnimationUtility.GetAnimationEvents(clip).Single().functionName != nameof(PooledVFXAnimationEvent.AnimationFinished))
                    throw new InvalidOperationException(projectile);
                Debug.Log($"[FollowerHit] {name} 9프레임 연결 확인");
            }
        }

        private static AnimationClip CreateClip(string name, Sprite[] sprites)
        {
            string path = Art + name + "_Hit.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = Fps;
            clip.wrapMode = WrapMode.Once;
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"),
                sprites.Select((sprite, i) => new ObjectReferenceKeyframe { time = i / Fps, value = sprite }).ToArray());
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.startTime = 0f;
            settings.stopTime = sprites.Length / Fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent
            {
                time = sprites.Length / Fps,
                functionName = nameof(PooledVFXAnimationEvent.AnimationFinished)
            } });
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            return clip;
        }

        private static AnimatorController CreateController(string name, AnimationClip clip)
        {
            string path = Art + name + "_Hit.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            var state = machine.defaultState;
            if (state == null) state = machine.AddState("Hit");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static GameObject CreateEffect(string name, Sprite[] sprites, AnimationClip clip,
            AnimatorController controller, bool directional)
        {
            string tag = "Follower" + name + "HitVFX";
            string path = Combat + "VFX/" + tag + ".prefab";
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            var preview = EditorSceneManager.NewPreviewScene();
            var root = exists ? PrefabUtility.LoadPrefabContents(path) : new GameObject(tag);
            try
            {
                if (!exists) SceneManager.MoveGameObjectToScene(root, preview);
                if (!root.TryGetComponent(out SpriteRenderer renderer)) renderer = root.AddComponent<SpriteRenderer>();
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
                renderer.sharedMaterial = name == "Fulmen" || name == "Lumen"
                    ? AssetDatabase.LoadAssetAtPath<Material>(Art + name + "Palette.mat")
                    : AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                if (!root.TryGetComponent(out Animator animator)) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (!root.TryGetComponent(out PooledVFXAnimationEvent pooled)) pooled = root.AddComponent<PooledVFXAnimationEvent>();
                var data = new SerializedObject(pooled);
                data.FindProperty("poolTag").stringValue = tag;
                data.FindProperty("useUprightTravelDirection").boolValue = directional;
                data.ApplyModifiedPropertiesWithoutUndo();
                for (int i = 0; i < sprites.Length; i++)
                {
                    clip.SampleAnimation(root, (i + 0.5f) / Fps);
                    if (renderer.sprite != sprites[i] || sprites[i].pivot != new Vector2(24, 24))
                        throw new InvalidOperationException(tag + " 프레임 " + i);
                }
                renderer.sprite = sprites[0];
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}

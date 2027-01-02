using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ChainStormSetup
    {
        private const string Output = "output/chain-storm";
        private const string Root = "Assets/Nytherion/Data/ScriptableObjects/Relics/";
        private const string Sheet = "Assets/Nytherion/Art/Combat/VFX/Sprites/Shared/WindBlastProj.png";
        private const string Clip = "Assets/Nytherion/Art/Combat/VFX/Animations/WindBlastProjectile.anim";
        private const string Controller = "Assets/Nytherion/Art/Combat/VFX/Animations/WindBlastProjectile.controller";
        private const string Prefab = "Assets/Prefabs/Gameplay/Combat/Projectiles/WindBlastProjectile.prefab";

        [MenuItem("Tools/Nytherion/유물/폭풍 아이콘 이름 정리")]
        private static void RenameStormIcon()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            RelicTranscendenceData storm = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(Root + "LightningPursuitTranscendence.asset");
            Sprite icon = storm.statusIcon;
            string source = AssetDatabase.GetAssetPath(icon);
            const string destination = "Assets/Nytherion/Art/UI/Relics/ChainStormIcon.png";
            Require(icon != null && (source == "Assets/Nytherion/Art/UI/Relics/ChainLightningIcon.png" || source == destination), "연쇄 폭풍 아이콘 경로");
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(icon, out string guid, out long localId);
            if (source != destination)
            {
                Require(!File.Exists(destination), "아이콘 이름 충돌 없음");
                string error = AssetDatabase.RenameAsset(source, "ChainStormIcon");
                Require(string.IsNullOrEmpty(error), "아이콘 이름 변경: " + error);
            }
            Sprite renamed = AssetDatabase.LoadAssetAtPath<Sprite>(destination);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renamed, out string newGuid, out long newLocalId);
            Require(guid == newGuid && localId == newLocalId && storm.statusIcon == renamed, "아이콘 GUID·로컬 ID·초월 참조 보존");
            File.WriteAllText(Output + "/rename.txt", "PASS ChainLightningIcon.png → ChainStormIcon.png\nPASS GUID·로컬 ID·연쇄 폭풍 아이콘 참조 보존\n");
        }

        [MenuItem("Tools/Nytherion/유물/연쇄 폭풍·돌풍 투사체 설정")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Directory.CreateDirectory(Output);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(Sheet);
            if (sheet == null || sheet.width != 256 || sheet.height != 64) throw new InvalidOperationException("돌풍 시트는 64×64 프레임 4장이어야 합니다.");
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(64, 64), 64f);
            Sprite[] frames = WeaponFireEffectAssets.LoadFrames(sheet);
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Clip);
            if (clip == null)
            {
                clip = new AnimationClip { name = "WindBlastProjectile" };
                AssetDatabase.CreateAsset(clip, Clip);
            }
            clip.frameRate = 12f;
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"),
                frames.Select((sprite, index) => new ObjectReferenceKeyframe { time = index / 12f, value = sprite }).ToArray());
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.startTime = 0f;
            settings.stopTime = 4f / 12f;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.Select(item => item.state).FirstOrDefault(item => item.name == "WindBlast");
            if (state == null) state = machine.AddState("WindBlast");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            string folder = Path.GetDirectoryName(Prefab).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Prefabs/Gameplay/Combat", "Projectiles");
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (existing != null && existing.GetComponent<WindBlastProjectile>() == null) throw new InvalidOperationException("다른 용도의 프리팹이 있습니다.");
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = null;
            WindBlastProjectile prefab;
            try
            {
                root = existing != null ? PrefabUtility.LoadPrefabContents(Prefab) : new GameObject("WindBlastProjectile");
                if (existing == null) SceneManager.MoveGameObjectToScene(root, preview);
                WindBlastProjectile projectile = root.GetComponent<WindBlastProjectile>() ?? root.AddComponent<WindBlastProjectile>();
                SerializedObject serialized = new SerializedObject(projectile);
                serialized.FindProperty("obstacleLayers").intValue = LayerMask.GetMask("Wall", "Obstacle", "map");
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sortingOrder = 100;
                renderer.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
                root.GetComponent<Animator>().runtimeAnimatorController = controller;
                root.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
                prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefab).GetComponent<WindBlastProjectile>();
            }
            finally
            {
                if (existing != null && root != null) PrefabUtility.UnloadPrefabContents(root);
                EditorSceneManager.ClosePreviewScene(preview);
            }

            RelicSetBonusData wind = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(Root + "MobileWarriorSet.asset");
            foreach (RelicEffectModule module in wind.bonusModules)
            {
                ChainSynergyCondition condition = module.condition as ChainSynergyCondition;
                if (condition == null || condition.requiredChainLength < 4) continue;
                DashWindProjectileEffect effect = module.effects.OfType<DashWindProjectileEffect>().FirstOrDefault();
                if (effect == null) { effect = new DashWindProjectileEffect(); module.effects.Add(effect); }
                effect.projectilePrefab = prefab;
                effect.chargesPerDash = 1;
                effect.damageRatio = condition.requiredChainLength >= 6 ? 1f : 0.75f;
                // 기존 단계 능력치 설명은 보존하고 추가 효과를 표시합니다.
                const string korean = " 대시 시 돌풍 투사체를 발사합니다.";
                module.description_KR = module.description_KR.Replace(" 대시 후 공격 시 돌풍 투사체를 발사합니다.", "");
                const string english = " Dashing fires a wind projectile.";
                module.description_EN = module.description_EN.Replace(" An attack after dashing fires a wind projectile.", "");
                if (!module.description_KR.Contains(korean.Trim())) module.description_KR += korean;
                if (!module.description_EN.Contains(english.Trim())) module.description_EN += english;
            }
            wind.description_KR = "기동력을 높이고 대시 시 돌풍 투사체를 발사합니다.";
            wind.description_EN = "Improve mobility and fire a wind projectile when dashing.";
            EditorUtility.SetDirty(wind);
            AssetDatabase.SaveAssetIfDirty(wind);

            RelicTranscendenceData storm = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(Root + "LightningPursuitTranscendence.asset");
            DashChainLightningEffect stormEffect = storm.effectModules.SelectMany(module => module.effects).OfType<DashChainLightningEffect>().Single();
            stormEffect.projectilePrefab = prefab;
            stormEffect.chargesPerDash = 3;
            stormEffect.projectileDamageRatio = 1f;
            storm.effectName_KR = "연쇄 폭풍";
            storm.effectName_EN = "Chain Storm";
            storm.description_KR = "대시하면 돌풍을 발사하고 공격 적중의 번개와 번개 피격 적의 돌풍이 각각 확률적으로 발동합니다.";
            storm.description_EN = "Dash to fire wind projectiles, while hits can trigger lightning and lightning-struck enemies can release wind projectiles.";
            foreach (RelicEffectModule module in storm.effectModules)
            {
                module.description_KR = storm.description_KR;
                module.description_EN = storm.description_EN;
            }
            EditorUtility.SetDirty(storm);
            AssetDatabase.SaveAssetIfDirty(storm);
            Sync(LocalizationKeys.RelicTranscendenceName(storm.name), storm.effectName_KR, storm.effectName_EN);
            Sync(LocalizationKeys.RelicTranscendenceDescription(storm.name), storm.description_KR, storm.description_EN);
            Sync(LocalizationKeys.RelicSetDescription(wind.synergySeriesId), wind.description_KR, wind.description_EN);
            ConnectLightningVFX();
        }

        private static ChainLightningVFX GetWeaponLightningVFX()
        {
            GameObject weaponProjectile = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Combat/Proj/StormbringerProj.prefab");
            LightningProj lightning = weaponProjectile != null ? weaponProjectile.GetComponent<LightningProj>() : null;
            Require(lightning != null, "번개부르미 투사체 참조");
            ChainLightningVFX effect = new SerializedObject(lightning).FindProperty("lightningEffectPrefab").objectReferenceValue as ChainLightningVFX;
            Require(effect != null && effect.GetComponent<LineRenderer>() != null, "번개부르미 번개 선 프리팹");
            return effect;
        }

        [MenuItem("Tools/Nytherion/유물/연쇄 폭풍 번개 VFX 연결")]
        private static void ConnectLightningVFXMenu()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            ConnectLightningVFX();
        }

        private static void ConnectLightningVFX()
        {
            RelicTranscendenceData storm = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(Root + "LightningPursuitTranscendence.asset");
            DashChainLightningEffect effect = storm.effectModules.SelectMany(module => module.effects).OfType<DashChainLightningEffect>().Single();
            effect.lightningEffectPrefab = GetWeaponLightningVFX();
            EditorUtility.SetDirty(storm);
            AssetDatabase.SaveAssetIfDirty(storm);
        }

        [MenuItem("Tools/Nytherion/유물/폭풍사수 번개 VFX 연결")]
        private static void ConnectStormArcherVFX()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            RelicSetBonusData archer = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(Root + "StormArcherSet.asset");
            CriticalChainLightningEffect[] effects = archer.bonusModules.SelectMany(module => module.effects)
                .OfType<CriticalChainLightningEffect>().ToArray();
            Require(effects.Length == 2, "폭풍사수 4·6세트 치명타 번개 모듈");
            ChainLightningVFX prefab = GetWeaponLightningVFX();
            foreach (CriticalChainLightningEffect effect in effects) effect.lightningEffectPrefab = prefab;
            EditorUtility.SetDirty(archer);
            AssetDatabase.SaveAssetIfDirty(archer);
            Require(effects.All(effect => effect.lightningEffectPrefab == prefab), "폭풍사수 번개부르미 이펙트 참조");
        }

        private static void Sync(string key, string korean, string english)
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (collection == null) return;
            foreach (StringTable table in collection.StringTables)
            {
                string locale = table.LocaleIdentifier.Code;
                if (locale != "ko" && locale != "en") continue;
                string value = locale == "ko" ? korean : english;
                var entry = table.GetEntry(key);
                if (entry == null) table.AddEntry(key, value);
                else entry.Value = value;
                EditorUtility.SetDirty(table);
                AssetDatabase.SaveAssetIfDirty(table);
            }
            EditorUtility.SetDirty(collection.SharedData);
            AssetDatabase.SaveAssetIfDirty(collection.SharedData);
        }

        private static void Require(bool success, string label)
        {
            if (!success) throw new InvalidOperationException("연쇄 폭풍 검증 실패: " + label);
        }
    }
}

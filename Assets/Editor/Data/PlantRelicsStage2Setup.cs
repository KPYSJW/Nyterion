using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor.Data
{
    /// <summary>
    /// 2단계 식물 설정: 확정된 새싹·해바라기 그림 연결, 복제초·인삼의 식물 강화 전환, 쓰지 않는 루티 강화 유물과 스킬 끄기.
    /// 1단계 설정 도구를 다시 실행해도 옛 그림으로 돌아가지 않도록 1단계 마지막에서도 호출합니다.
    /// </summary>
    public static class PlantRelicsStage2Setup
    {
        private const string SproutDir = "Assets/Nytherion/Art/Skills/Sprites/Plants/Sprout";
        private const string SunflowerHitPath = "Assets/Nytherion/Art/Skills/Sprites/Plants/Sunflower/Sun_Hit0.png";
        private const string PlantDataDir = "Assets/Nytherion/Data/ScriptableObjects/Relics/Plants";
        private const string SkillRelicsDir = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics";
        private const string TurretSkillPath = "Assets/Nytherion/Data/ScriptableObjects/Skill/Turret_Skill.asset";
        private const string SproutHitClipPath = "Assets/Nytherion/Art/Skills/Animations/Plants/SproutHit.anim";
        private const string ProjectilePrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/RootiSeedProjectile.prefab";
        private const string VfxPrefabDir = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const float EffectFps = 1000f / 60f;

        [MenuItem("Tools/Nytherion/식물 유물/2단계 에셋 설정")]
        public static void RunStage2Setup()
        {
            Vector2 bodyPivot = new Vector2(0.5f, 17f / 48f);
            PlantRelicsStage1Setup.ConfigureStrip(SproutDir + "/Sprout_Idle.png", 44, 48, 6, bodyPivot);
            PlantRelicsStage1Setup.ConfigureStrip(SproutDir + "/Sprout_Attack.png", 44, 48, 5, bodyPivot);
            PlantRelicsStage1Setup.ConfigureStrip(SproutDir + "/Sprout_Grow.png", 44, 48, 7, bodyPivot);
            PlantRelicsStage1Setup.ConfigureStrip(SproutDir + "/Sprout_Shot.png", 44, 19, 8, new Vector2(33.5f / 44f, 0.5f));
            PlantRelicsStage1Setup.ConfigureStrip(SproutDir + "/Sprout_Hit.png", 36, 33, 5, new Vector2(27f / 36f, 0.5f));
            PlantRelicsStage1Setup.ConfigureStrip(SunflowerHitPath, 36, 33, 5, new Vector2(27f / 36f, 0.5f));

            RestoreVfxComponent<PlantGroundSummonVFX>("NepenthesSummonVFX");
            RestoreVfxComponent<PlantPooledFrameVFX>("NepenthesBiteHitVFX");
            RestoreVfxComponent<PlantBeamVFX>("SunflowerBeamVFX");
            RestoreVfxComponent<PlantPooledFrameVFX>("SunflowerHitVFX");
            ConfigureSproutHit();
            ConfigureSproutProjectile();
            ConfigureContactHit("SproutHitVFX");
            ConfigureContactHit("SunflowerHitVFX");
            UpdateSproutData();
            UpdateSunflowerData();

            ConvertToPlantUpgrade("EchoFlower", new PlantUpgradeRelicEffect { upgradeType = PlantUpgradeType.BonusSeed });
            ConvertToPlantUpgrade("Ginseng", new PlantUpgradeRelicEffect { upgradeType = PlantUpgradeType.MaxPlantCount });

            // 에셋·코드·데이터베이스 등록·저장 ID는 그대로 두고 등장만 막습니다.
            DisableRelic("AzureBerry");
            DisableRelic("BounceBerry");
            DisableRelic("PurpleRadish");
            SkillData turretSkill = Load<SkillData>(TurretSkillPath);
            turretSkill.isDisabled = true;
            Save(turretSkill);

            Debug.Log("[PlantRelicsStage2Setup] 2단계 식물 에셋 설정 완료.");
        }

        // 클래스가 다른 이름의 파일에 있어 프리팹 연결이 비어 있던 이펙트 컴포넌트를 복구합니다.
        private static void RestoreVfxComponent<T>(string prefabName) where T : Component
        {
            EditPrefab($"{VfxPrefabDir}/{prefabName}.prefab", contents =>
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(contents);
                if (!contents.TryGetComponent(out T component)) component = contents.AddComponent<T>();
                if (!(component is PlantBeamVFX)) return;
                SerializedObject so = new SerializedObject(component);
                so.FindProperty("beamRenderer").objectReferenceValue = contents.GetComponentInChildren<SpriteRenderer>(true);
                so.FindProperty("beamMask").objectReferenceValue = contents.GetComponentInChildren<SpriteMask>(true);
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void ConfigureSproutHit()
        {
            Sprite[] frames = PlantRelicsStage1Setup.LoadOrderedSprites(SproutDir + "/Sprout_Hit.png");
            AnimationClip clip = Load<AnimationClip>(SproutHitClipPath);
            clip.frameRate = EffectFps;
            EditorCurveBinding binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };
            AnimationUtility.SetObjectReferenceCurve(clip, binding,
                frames.Select((sprite, i) => new ObjectReferenceKeyframe { time = i / EffectFps, value = sprite }).ToArray());
            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent { time = frames.Length / EffectFps, functionName = nameof(PooledVFXAnimationEvent.AnimationFinished) }
            });
            Save(clip);

            EditPrefab($"{VfxPrefabDir}/SproutHitVFX.prefab", contents =>
                contents.GetComponent<SpriteRenderer>().sprite = frames[0]);
        }

        private static void ConfigureSproutProjectile()
        {
            Sprite[] frames = PlantRelicsStage1Setup.LoadOrderedSprites(SproutDir + "/Sprout_Shot.png");
            EditPrefab(ProjectilePrefabPath, contents => contents.GetComponent<SpriteRenderer>().sprite = frames[0]);
        }

        // 타격을 진행 방향으로 돌려 맞은 면에 확정된 크기 그대로 놓습니다.
        private static void ConfigureContactHit(string prefabName)
        {
            EditPrefab($"{VfxPrefabDir}/{prefabName}.prefab", contents =>
            {
                if (!contents.TryGetComponent(out PooledVFXAnimationEvent contact))
                    contact = contents.AddComponent<PooledVFXAnimationEvent>();
                SerializedObject so = new SerializedObject(contact);
                so.FindProperty("poolTag").stringValue = prefabName;
                so.FindProperty("useUprightTravelDirection").boolValue = true;
                so.FindProperty("disableRandomTransform").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            });
        }

        private static void UpdateSproutData()
        {
            PlantTurretData data = Load<PlantTurretData>(PlantDataDir + "/Plant_Sprout.asset");
            data.growFrames = PlantRelicsStage1Setup.LoadOrderedSprites(SproutDir + "/Sprout_Grow.png");
            data.idleFps = 1000f / 130f;
            PlantDirectionSprites body = data.directionSets[0];
            body.idleFrames = PlantRelicsStage1Setup.LoadOrderedSprites(SproutDir + "/Sprout_Idle.png");
            body.attackFrames = PlantRelicsStage1Setup.LoadOrderedSprites(SproutDir + "/Sprout_Attack.png");
            body.fireOffset = new Vector2(0.19f, -0.05f);
            PlantProjectileAttackBehavior attack = (PlantProjectileAttackBehavior)data.attackBehavior;
            attack.projectileFrames = PlantRelicsStage1Setup.LoadOrderedSprites(SproutDir + "/Sprout_Shot.png");
            attack.projectileFps = EffectFps;
            Save(data);
        }

        private static void UpdateSunflowerData()
        {
            PlantTurretData data = Load<PlantTurretData>(PlantDataDir + "/Plant_Sunflower.asset");
            ((PlantBeamAttackBehavior)data.attackBehavior).hitFrames = PlantRelicsStage1Setup.LoadOrderedSprites(SunflowerHitPath);
            Save(data);
        }

        private static void ConvertToPlantUpgrade(string assetName, PlantUpgradeRelicEffect effect)
        {
            RelicData relic = Load<RelicData>($"{SkillRelicsDir}/{assetName}.asset");
            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule { effects = new List<RelicEffectBase> { effect } }
            };
            RelicDescriptionSetup.ApplyDescription(relic);
            Save(relic);
        }

        private static void DisableRelic(string assetName)
        {
            RelicData relic = Load<RelicData>($"{SkillRelicsDir}/{assetName}.asset");
            relic.isDisabled = true;
            Save(relic);
        }

        private static void EditPrefab(string path, Action<GameObject> edit)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException("식물 2단계 설정에 필요한 에셋이 없습니다.", path);
            return asset;
        }

        private static void Save(UnityEngine.Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }
}

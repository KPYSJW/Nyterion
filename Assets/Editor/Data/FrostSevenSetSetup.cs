using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class FrostSevenSetSetup
    {
        private const string FrostSetPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/FrostWardenSet.asset";
        private const string IceSplinterPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/IceSplinterTranscendence.asset";
        private const string ThermalShockPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/ThermalShockTranscendence.asset";

        private const string Tier7DescriptionKr =
            "공격에 냉기를 부여하고 확률적으로 냉기를 소모해 추가 피해를 주며, 소모할 때 서리 파편을 발사합니다.";
        private const string Tier7DescriptionEn =
            "Attacks apply Ice and can consume it to deal additional damage, firing frost shards when consumed.";

        private const BindingFlags NonPublicInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [MenuItem("Tools/Nytherion/유물/만년서리 7세트 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            RelicSetBonusData frostSet = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(FrostSetPath);
            if (frostSet == null)
            {
                throw new InvalidOperationException("FrostWardenSet.asset을 찾지 못했습니다.");
            }

            RelicTranscendenceData iceSplinterData = AssetDatabase.LoadAssetAtPath<RelicTranscendenceData>(IceSplinterPath);
            if (iceSplinterData == null)
            {
                throw new InvalidOperationException("IceSplinterTranscendence.asset을 찾지 못했습니다.");
            }

            if (frostSet.bonusModules == null || frostSet.bonusModules.Count < 2)
            {
                throw new InvalidOperationException("만년서리 3·5세트 모듈이 먼저 존재해야 합니다.");
            }

            RelicEffectModule tier5Module = frostSet.bonusModules.FirstOrDefault(module =>
                module?.condition is ChainSynergyCondition cond && cond.requiredChainLength == 5);
            if (tier5Module == null)
            {
                throw new InvalidOperationException("만년서리 5세트 모듈을 찾지 못했습니다.");
            }

            ChainSynergyCondition tier5Condition = (ChainSynergyCondition)tier5Module.condition;
            FrostSetBonusEffect tier5FrostEffect = tier5Module.effects?.OfType<FrostSetBonusEffect>().FirstOrDefault();
            if (tier5FrostEffect == null)
            {
                throw new InvalidOperationException("만년서리 5세트의 FrostSetBonusEffect를 찾지 못했습니다.");
            }

            IceSplinterEffect sourceSplinter = iceSplinterData.effectModules?
                .Where(module => module != null && module.effects != null)
                .SelectMany(module => module.effects)
                .OfType<IceSplinterEffect>()
                .FirstOrDefault();
            if (sourceSplinter == null)
            {
                throw new InvalidOperationException("IceSplinterTranscendence.asset의 IceSplinterEffect를 찾지 못했습니다.");
            }

            // 기존 3·5단계 모듈과 rid는 그대로 두고, 7단계 모듈만 새 인스턴스로 구성합니다.
            RelicEffectModule tier7Module = new RelicEffectModule
            {
                description_KR = Tier7DescriptionKr,
                description_EN = Tier7DescriptionEn,
                condition = new ChainSynergyCondition
                {
                    targetSeriesId = frostSet.synergySeriesId,
                    measure = tier5Condition.measure,
                    requiredChainLength = 7
                },
                effects = new List<RelicEffectBase>
                {
                    new FrostSetBonusEffect
                    {
                        chillDuration = tier5FrostEffect.chillDuration,
                        shatterChance = tier5FrostEffect.shatterChance,
                        enableShatter = tier5FrostEffect.enableShatter,
                        shatterDamageRatio = tier5FrostEffect.shatterDamageRatio,
                        shatterRadius = tier5FrostEffect.shatterRadius,
                        maxShatterTargets = tier5FrostEffect.maxShatterTargets,
                        shatterEffectPrefab = tier5FrostEffect.shatterEffectPrefab,
                        shardTexture = tier5FrostEffect.shardTexture,
                        shardHitEffect = tier5FrostEffect.shardHitEffect
                    },
                    new IceSplinterEffect
                    {
                        projectileTexture = sourceSplinter.projectileTexture,
                        shardDamageRatio = 0.35f,
                        maxShardTargets = 2,
                        searchRadius = 7f
                    }
                }
            };

            int existingTier7Index = frostSet.bonusModules.FindIndex(module =>
                module?.condition is ChainSynergyCondition cond && cond.requiredChainLength == 7);
            if (existingTier7Index >= 0)
            {
                frostSet.bonusModules[existingTier7Index] = tier7Module;
            }
            else
            {
                frostSet.bonusModules.Add(tier7Module);
            }

            EditorUtility.SetDirty(frostSet);
            AssetDatabase.SaveAssetIfDirty(frostSet);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[FrostSevenSetSetup] 만년서리 7세트 모듈을 적용했습니다.", frostSet);
        }

        private readonly struct FrostRuntimeSnapshot : IEquatable<FrostRuntimeSnapshot>
        {
            public readonly bool AppliesChill;
            public readonly float ChillDuration;
            public readonly float ShatterChance;
            public readonly bool EnableShatter;
            public readonly float ShatterDamageRatio;
            public readonly float ShatterRadius;
            public readonly int MaxShatterTargets;

            public FrostRuntimeSnapshot(
                bool appliesChill,
                float chillDuration,
                float shatterChance,
                bool enableShatter,
                float shatterDamageRatio,
                float shatterRadius,
                int maxShatterTargets)
            {
                AppliesChill = appliesChill;
                ChillDuration = chillDuration;
                ShatterChance = shatterChance;
                EnableShatter = enableShatter;
                ShatterDamageRatio = shatterDamageRatio;
                ShatterRadius = shatterRadius;
                MaxShatterTargets = maxShatterTargets;
            }

            public bool Equals(FrostRuntimeSnapshot other)
            {
                return AppliesChill == other.AppliesChill &&
                       Mathf.Approximately(ChillDuration, other.ChillDuration) &&
                       Mathf.Approximately(ShatterChance, other.ShatterChance) &&
                       EnableShatter == other.EnableShatter &&
                       Mathf.Approximately(ShatterDamageRatio, other.ShatterDamageRatio) &&
                       Mathf.Approximately(ShatterRadius, other.ShatterRadius) &&
                       MaxShatterTargets == other.MaxShatterTargets;
            }

            public override string ToString()
            {
                return $"AppliesChill={AppliesChill}, ChillDuration={ChillDuration}, ShatterChance={ShatterChance}, " +
                       $"EnableShatter={EnableShatter}, ShatterDamageRatio={ShatterDamageRatio}, " +
                       $"ShatterRadius={ShatterRadius}, MaxShatterTargets={MaxShatterTargets}";
            }
        }

    }
}

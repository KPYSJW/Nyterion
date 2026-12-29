using System;
using Nytherion.Core.Enums;
using TMPro;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Dungeon
{
    [Serializable]
    public class StatueTrialReward
    {
        public string title;
        public StatType stat;
        public Color color = Color.white;
        [Tooltip("각 단계에서 종료할 때 받는 총 증가율입니다. 0.03은 3%입니다.")]
        public float[] bonuses = { 0.03f, 0.06f, 0.10f };
    }

    [CreateAssetMenu(menuName = "Data/Dungeon/Statue Trial Settings")]
    public sealed class StatueTrialSettings : ScriptableObject
    {
        [Range(0f, 1f)] public float spawnChance = 0.15f;
        [Min(0)] public int maxPerFloor = 2;
        [Min(0)] public int maxPerRun = 3;
        public Sprite sprite;
        public RuntimeAnimatorController animator;
        public TMP_FontAsset font;
        [Min(0f)] public float countdown = 2f;
        [Tooltip("단계별 전체 몬스터 수입니다. 엘리트 수를 포함합니다.")]
        public int[] monsterCounts = { 4, 6, 5 };
        public int[] eliteCounts = { 0, 0, 1 };
        public StatueTrialReward[] rewards =
        {
            new StatueTrialReward { title = "힘의 석상", stat = StatType.RangedDamage,
                color = new Color(1f, 0.65f, 0.5f) },
            new StatueTrialReward { title = "생명의 석상", stat = StatType.MaxHealth,
                color = new Color(0.5f, 1f, 0.65f), bonuses = new[] { 0.05f, 0.10f, 0.15f } },
            new StatueTrialReward { title = "신속의 석상", stat = StatType.RangedSpeed,
                color = new Color(0.55f, 0.8f, 1f), bonuses = new[] { 0.03f, 0.05f, 0.08f } }
        };

        public int StageCount => Mathf.Min(3, monsterCounts?.Length ?? 0);
        public bool IsUsableReward(StatueTrialReward reward) => reward != null &&
            (reward.stat == StatType.RangedDamage || reward.stat == StatType.MaxHealth ||
             reward.stat == StatType.RangedSpeed) && reward.bonuses != null &&
            reward.bonuses.Length >= StageCount && StageCount > 0 &&
            Array.TrueForAll(reward.bonuses, value => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value));
    }
}

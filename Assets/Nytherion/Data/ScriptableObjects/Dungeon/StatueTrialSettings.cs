using System;
using Nytherion.Core.Enums;
using TMPro;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Dungeon
{
    [Serializable]
    public class StatueTrialFrameAnimation
    {
        public Sprite[] frames;
        [Tooltip("각 프레임의 재생 시간(초)입니다.")]
        public float[] frameDurations;
        public bool loop = true;

        public bool HasFrames => frames != null && frames.Length > 0;
        public int FrameCount => frames?.Length ?? 0;

        public float GetFrameDuration(int index)
        {
            if (frameDurations != null && index >= 0 && index < frameDurations.Length && frameDurations[index] > 0f)
            {
                return frameDurations[index];
            }

            return 0.1f;
        }

        public float TotalDuration
        {
            get
            {
                int count = FrameCount;
                if (count == 0) return 0f;
                float sum = 0f;
                for (int i = 0; i < count; i++)
                {
                    sum += GetFrameDuration(i);
                }

                return sum;
            }
        }
    }

    [Serializable]
    public class StatueTrialReward
    {
        public string title;
        public StatType stat;
        public Color color = Color.white;
        [Tooltip("각 단계에서 종료할 때 받는 총 증가율입니다. 0.03은 3%입니다.")]
        public float[] bonuses = { 0.03f, 0.06f, 0.10f };
        public StatueTrialFrameAnimation idleAnimation;
        public StatueTrialFrameAnimation clearAnimation;
        public StatueTrialFrameAnimation clearedAnimation;
        public StatueTrialFrameAnimation failAnimation;
        public StatueTrialFrameAnimation failedAnimation;
        public Sprite panelSprite;
        public Sprite seatDoneSprite;
        public Sprite seatNowSprite;
        public Sprite linkActiveSprite;
        public Sprite hudBarSprite;

        public bool HasCustomVisuals =>
            (idleAnimation != null && idleAnimation.HasFrames) ||
            (clearAnimation != null && clearAnimation.HasFrames) ||
            (clearedAnimation != null && clearedAnimation.HasFrames) ||
            (failAnimation != null && failAnimation.HasFrames) ||
            (failedAnimation != null && failedAnimation.HasFrames);
    }

    [Serializable]
    public class StatueTrialUiTheme
    {
        public TMP_FontAsset boldFont;
        public TMP_FontAsset regularFont;
        public Color offSeatTextColor = new Color(0.4667f, 0.5020f, 0.6039f, 1f);
        public Sprite seatOffSprite;
        public Sprite linkOffSprite;
        public Sprite enemyIcon;
        public Sprite timeIcon;
        public Sprite buttonGoNormal;
        public Sprite buttonGoSelected;
        public Sprite buttonTakeNormal;
        public Sprite buttonTakeSelected;
        public Sprite hudFrameSprite;
        public Sprite hudBarLowSprite;

        public bool HasChoiceSprites =>
            seatOffSprite != null &&
            linkOffSprite != null &&
            enemyIcon != null &&
            timeIcon != null &&
            buttonGoNormal != null &&
            buttonGoSelected != null &&
            buttonTakeNormal != null &&
            buttonTakeSelected != null;

        public bool HasHudSprites =>
            hudFrameSprite != null &&
            hudBarLowSprite != null &&
            enemyIcon != null &&
            timeIcon != null;
    }

    [CreateAssetMenu(menuName = "Data/Dungeon/Statue Trial Settings")]
    public sealed class StatueTrialSettings : ScriptableObject
    {
        public const float DefaultStageTimeLimit = 30f;

        [Range(0f, 1f)] public float spawnChance = 0.15f;
        [Min(0)] public int maxPerFloor = 2;
        [Min(0)] public int maxPerRun = 3;
        public Sprite sprite;
        public RuntimeAnimatorController animator;
        public TMP_FontAsset font;
        public StatueTrialUiTheme uiTheme;
        [Min(0f)] public float countdown = 2f;
        [Tooltip("단계별 제한 시간(초)입니다.")]
        public float[] stageTimeLimits = { 30f, 40f, 40f };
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

        public float GetStageTimeLimit(int stageIndex)
        {
            if (stageTimeLimits == null || stageIndex < 0 || stageIndex >= stageTimeLimits.Length)
            {
                return DefaultStageTimeLimit;
            }

            float value = stageTimeLimits[stageIndex];
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value)
                ? value
                : DefaultStageTimeLimit;
        }
        public bool IsUsableReward(StatueTrialReward reward) => reward != null &&
            (reward.stat == StatType.RangedDamage || reward.stat == StatType.MaxHealth ||
             reward.stat == StatType.RangedSpeed) && reward.bonuses != null &&
            reward.bonuses.Length >= StageCount && StageCount > 0 &&
            Array.TrueForAll(reward.bonuses, value => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value));
    }
}

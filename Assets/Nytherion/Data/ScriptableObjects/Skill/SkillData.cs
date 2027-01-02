using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    public enum SkillCategory { None, MagicBolt }

    [CreateAssetMenu(fileName = "NewSkillData", menuName = "Data/Skill")]
    public class SkillData : ScriptableObject
    {
        [Header("Skill ID")]
        public string skillID;

        [Tooltip("폐기된 스킬은 획득, 장착 및 저장 데이터 복원에서 제외합니다.")]
        public bool isDisabled;
        public bool IsRuntimeAvailable => !isDisabled;
        
        [Header("Skill Type")]
        public SkillType skillType;

        public SkillCategory Category => skillType switch
        {
            SkillType.Fireball or SkillType.IceShot or SkillType.MagicMissile or SkillType.LightBolt
                or SkillType.DarkBolt or SkillType.Thunderbolt or SkillType.SoulEater => SkillCategory.MagicBolt,
            _ => SkillCategory.None
        };

        public int GetManaCost(int boltDiscount) =>
            Mathf.Max(0, manaCost - (Category == SkillCategory.MagicBolt ? boltDiscount : 0));

        [Header("Skill Info")]
        public string skillName;
        [TextArea(3, 5)] 
        public string description;
        public string DisplayName => LocalizationText.Get(
            LocalizationTables.Skills,
            LocalizationKeys.SkillName(skillID),
            skillName,
            skillName);
        public string Description => GetDescription(0);
        public string GetDescription(int boltDiscount) => LocalizationText.Get(
            LocalizationTables.Skills,
            LocalizationKeys.SkillDescription(skillID),
            description,
            description) + "\n" + LocalizationText.Get(LocalizationTables.UI,
                "ui.skill.mana_cost", "마나 : [{0}]", "Mana : [{0}]", GetManaCost(boltDiscount));
        public int skillLevel;
        public int exp;
        public float coolDown;
        [Min(0)] public int manaCost;
        public float damage;
        [Min(0f), Tooltip("레벨당 기본 피해 증가율입니다. 0.1이면 레벨마다 기본 피해의 10%를 더합니다.")]
        public float baseDamageGrowthPerLevel;
        public float GetBaseDamageMultiplier(int level) => 1f + baseDamageGrowthPerLevel * Mathf.Max(0, level - 1);
        public float range;

        [Header("Skill Icon")]
        public Sprite icon;

        [Tooltip("장착칸(팔각 슬롯) 전용 아이콘입니다. 비어 있으면 기본 스킬 아이콘을 사용합니다.")]
        public Sprite equipIcon;
        public bool HasEquipIcon => equipIcon != null;
        public Sprite EquipIcon => equipIcon != null ? equipIcon : icon;

        [Tooltip("퀵슬롯 전용 아이콘입니다. 비어 있으면 기본 스킬 아이콘을 사용합니다.")]
        public Sprite quickSlotIcon;
        public Sprite QuickSlotIcon => quickSlotIcon != null ? quickSlotIcon : icon;

        [Tooltip("지속 버프 표시용 아이콘입니다. 비어 있으면 스킬 아이콘을 사용합니다.")]
        public Sprite buffIcon;
        public Sprite BuffIcon => buffIcon != null ? buffIcon : icon;

        [Header("Skill Prefab")]
        public GameObject skillPrefab;

        [Header("스킬 효과음")]
        public AudioClip castSound;
        [Range(0f, 1f)] public float castSoundVolume = 0.7f;
        [Tooltip("적중, 착탄, 방어 또는 게이트 통과 시 재생합니다.")]
        public AudioClip impactSound;
        [Range(0f, 1f)] public float impactSoundVolume = 0.5f;

        [Header("Unlock Settings")]
        [Tooltip("이 스킬을 해금하기 위해 필요한 마일스톤 ID (비어있으면 기본 해금)")]
        public string unlockMilestoneID;

    }
}

using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.Core.Utils;

namespace Nytherion.Data.ScriptableObjects.Skill
{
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

        [Header("Skill Info")]
        public string skillName;
        [TextArea(3, 5)] 
        public string description;
        public string DisplayName => LocalizationText.Get(
            LocalizationTables.Skills,
            LocalizationKeys.SkillName(skillID),
            skillName,
            skillName);
        public string Description => LocalizationText.Get(
            LocalizationTables.Skills,
            LocalizationKeys.SkillDescription(skillID),
            description,
            description) + "\n" + LocalizationText.Get(LocalizationTables.UI,
                "ui.skill.mana_cost", "마나 : [{0}]", "Mana : [{0}]", Mathf.Max(0, manaCost));
        public int skillLevel;
        public int exp;
        public float coolDown;
        [Min(0)] public int manaCost;
        public float damage;
        public float range;

        [Header("Skill Icon")]
        public Sprite icon;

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

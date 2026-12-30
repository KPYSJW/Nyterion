using Nytherion.Core.Managers;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace Nytherion.GamePlay.Characters.Player
{
    /// <summary>
    /// 플레이어의 스킬 장착, 관리 및 사용자 입력을 통한 스킬 실행을 담당하는 클래스
    /// </summary>
    public class PlayerSkillManager : MonoBehaviour
    {
        /// <summary> 스킬이 발사될 위치 /// </summary>
        public Transform weaponPoint;

        /// <summary> 현재 플레이어가 장착 중인 스킬들의 배열 /// </summary>
        public SkillBase[] equippedSkills = new SkillBase[3];

        /// <summary> 생성된 스킬 인스턴스들을 자식으로 담아둘 부모 오브젝트/// </summary>
        public Transform skillHolder;

        private IProgressionManager progressionManager;

        public float MaxMana { get; private set; } = 100f;
        public float CurrentMana { get; private set; } = 100f;
        public event System.Action<float, float> ManaChanged;
        public event System.Action<SkillBase> SkillUsed;
        public event System.Action<SkillBase> SkillUseSucceeded;
        public event System.Action ManaSpent;

        private readonly List<float> manaCostMultipliers = new List<float>();

        public float ManaCostMultiplier
        {
            get
            {
                float mult = 1f;
                for (int i = 0; i < manaCostMultipliers.Count; i++)
                {
                    mult *= manaCostMultipliers[i];
                }
                return Mathf.Max(0f, mult);
            }
        }

        public void AddManaCostMultiplier(float multiplier)
        {
            if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier < 0f) return;
            manaCostMultipliers.Add(multiplier);
        }

        public void RemoveManaCostMultiplier(float multiplier)
        {
            manaCostMultipliers.Remove(multiplier);
        }

        public int GetAdjustedManaCost(int baseCost)
        {
            if (baseCost <= 0) return 0;
            return Mathf.Max(0, Mathf.RoundToInt(baseCost * ManaCostMultiplier));
        }

        internal void NotifySkillUsed(SkillBase skill) => SkillUsed?.Invoke(skill);
        private float manaRegenPerSecond = 1f;
        public float ManaRegenPerSecond => manaRegenPerSecond;
        // 테스트 상태는 원본 능력치나 저장 데이터에 기록하지 않습니다.
        public bool DebugInfiniteMana { get; private set; }

        public void SetDebugInfiniteMana(bool enabled) => DebugInfiniteMana = enabled;
        private PlayerHealth health;

        private void Awake() => health = GetComponent<PlayerHealth>();

        public void InitializeMana(float maximum, float regeneration)
        {
            MaxMana = Mathf.Max(0f, maximum);
            CurrentMana = MaxMana;
            manaRegenPerSecond = Mathf.Max(0f, regeneration);
            ManaChanged?.Invoke(CurrentMana, MaxMana);
        }

        public void UpdateManaStats(float maximum, float regeneration)
        {
            MaxMana = Mathf.Max(0f, maximum);
            manaRegenPerSecond = Mathf.Max(0f, regeneration);
            // 최대 마나가 늘어도 현재 마나는 충전하지 않아 반복 장착으로 회복할 수 없습니다.
            CurrentMana = Mathf.Min(CurrentMana, MaxMana);
            ManaChanged?.Invoke(CurrentMana, MaxMana);
        }

        public bool HasMana(float cost) => !float.IsNaN(cost) && !float.IsInfinity(cost) &&
            (DebugInfiniteMana || CurrentMana >= Mathf.Max(0f, cost));

        public bool TrySpendMana(float cost)
        {
            if (!HasMana(cost)) return false;
            if (cost <= 0f || DebugInfiniteMana) return true;
            CurrentMana -= cost;
            ManaChanged?.Invoke(CurrentMana, MaxMana);
            ManaSpent?.Invoke();
            return true;
        }

        public float RestoreMana(float amount)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f) return 0f;
            float restored = Mathf.Min(amount, Mathf.Max(0f, MaxMana - CurrentMana));
            if (restored <= 0f) return 0f;
            CurrentMana += restored;
            ManaChanged?.Invoke(CurrentMana, MaxMana);
            return restored;
        }

        private void Update()
        {
            if (CurrentMana >= MaxMana || manaRegenPerSecond <= 0f || Time.deltaTime <= 0f ||
                (health != null && health.CurrentHealth <= 0f)) return;
            CurrentMana = Mathf.Min(MaxMana, CurrentMana + manaRegenPerSecond * Time.deltaTime);
            ManaChanged?.Invoke(CurrentMana, MaxMana);
        }

        public float DebugCooldownReduction { get; private set; }
        public bool DebugFireballHoming { get; private set; }
        public bool DebugIceShotHoming { get; private set; }
        // null이면 실제 스킬 레벨을 따릅니다. 테스트 상태는 저장하지 않습니다.
        public bool? DebugRapierEnhanced { get; set; }
        public bool DebugThunderboltHoming { get; private set; }
        public float DebugFireballHomingTurnSpeed { get; private set; } = 180f;
        public float DebugFireballHomingStraightTime { get; private set; } = 0f;

        public void SetDebugFireballHoming(bool enabled) => DebugFireballHoming = enabled;
        public void SetDebugIceShotHoming(bool enabled) => DebugIceShotHoming = enabled;
        public void SetDebugThunderboltHoming(bool enabled) => DebugThunderboltHoming = enabled;

        public void SetDebugFireballHomingSettings(float turnSpeed, float straightTime)
        {
            if (float.IsNaN(turnSpeed) || float.IsInfinity(turnSpeed) ||
                float.IsNaN(straightTime) || float.IsInfinity(straightTime)) return;
            DebugFireballHomingTurnSpeed = Mathf.Clamp(turnSpeed, 45f, 720f);
            DebugFireballHomingStraightTime = Mathf.Clamp(straightTime, 0f, 1f);
        }

        public void ResetDebugFireballHomingSettings() => SetDebugFireballHomingSettings(180f, 0f);

        public void SetDebugCooldownReduction(float reduction)
        {
            if (float.IsNaN(reduction) || float.IsInfinity(reduction)) return;
            DebugCooldownReduction = Mathf.Clamp01(reduction);
            foreach (SkillBase skill in equippedSkills)
            {
                if (skill != null) skill.SetDebugCooldownReduction(DebugCooldownReduction);
            }
        }

        // 슬롯을 옮기거나 보관함으로 돌려도 동일한 스킬의 쿨타임·충전 상태를 재사용한다.
        private readonly Dictionary<string, SkillBase.CooldownState> cooldownStates =
            new Dictionary<string, SkillBase.CooldownState>();

        private static string GetSkillKey(SkillData data) => string.IsNullOrEmpty(data.skillID)
            ? "instance:" + data.GetInstanceID() : "skill:" + data.skillID;

        [Inject]
        public void Construct(IProgressionManager progressionManager)
        {
            this.progressionManager = progressionManager;
        }

        void Start()
        {
            // InputManager의 스킬 입력 이벤트에 스킬 사용 메서드를 구독
            if (InputManager.Instance != null)
                InputManager.Instance.onSkillInput += SkillInput;
        }

        private void OnDestroy()
        {
            // 메모리 누수 방지를 위해 오브젝트 파괴 시 이벤트 구독을 해제
            if (InputManager.Instance != null)
                InputManager.Instance.onSkillInput -= SkillInput;
        }

        /// <summary>
        /// InputManager로부터 전달받은 인덱스에 해당하는 스킬을 사용
        /// </summary>
        /// <param name="index">사용할 스킬의 슬롯 번호</param>
        void SkillInput(int index)
        {
            // 인덱스가 배열 범위를 벗어나지 않고, 해당 슬롯에 장착된 스킬이 있을 때만 실행
            if (index >= 0 && index < equippedSkills.Length && equippedSkills[index] != null)
            {
                if (equippedSkills[index].TryUse())
                {
                    GetComponent<PlayerController>()?.NotifyCombatActivity();
                    SkillUseSucceeded?.Invoke(equippedSkills[index]);
                }
            }
        }

        /// <summary>
        /// 여러 개의 스킬 데이터를 배열 형태로 한 번에 장착
        /// 주로 로드 할 때 전체 스킬 세팅 변경 시 사용
        /// </summary>
        /// <param name="newSkills">장착할 스킬 데이터 배열</param>
        public void SetEquippedSkills(SkillData[] newSkills)
        {
            // 교환 전 모든 슬롯의 상태를 먼저 기록해야 앞 슬롯을 바꾸는 도중의 초기화를 막을 수 있다.
            foreach (SkillBase skill in equippedSkills)
            {
                if (skill != null && skill.skillData != null)
                    cooldownStates[GetSkillKey(skill.skillData)] = skill.CaptureCooldownState();
            }

            var assignedSkills = new HashSet<string>();
            for (int i = 0; i < equippedSkills.Length; i++)
            {
                SkillData data = newSkills != null && i < newSkills.Length ? newSkills[i] : null;
                if (data != null && (!data.IsRuntimeAvailable || data.skillPrefab == null ||
                    !assignedSkills.Add(GetSkillKey(data)))) data = null;

                // 표시 갱신이나 레벨 변경 이벤트만으로 실행 중인 스킬을 재생성하지 않는다.
                if (equippedSkills[i] != null && equippedSkills[i].skillData == data) continue;
                EquipSkill(data, i);
            }
        }

        /// <summary>
        /// 특정 슬롯에 스킬을 새롭게 장착, 필요한 컴포넌트 초기화
        /// 기존에 장착된 스킬이 있다면 파괴하고 교체
        /// </summary>
        /// <param name="newSkillData">장착할 스킬 데이터</param>
        /// <param name="slotIndex">스킬을 장착할 슬롯의 인덱스</param>
        private void EquipSkill(SkillData newSkillData, int slotIndex)
        {
            // 슬롯 번호가 유효하지 않으면 조기 종료
            if (slotIndex < 0 || slotIndex >= equippedSkills.Length) return;

            // 이미 해당 슬롯에 장착된 스킬이 있다면 기존 오브젝트를 메모리에서 제거 
            if (equippedSkills[slotIndex] != null)
            {
                equippedSkills[slotIndex].gameObject.SetActive(false);
                Destroy(equippedSkills[slotIndex].gameObject);
                equippedSkills[slotIndex] = null;
            }

            // 새로운 스킬 데이터와 생성할 프리팹이 존재하는 경우 인스턴스화
            if (newSkillData != null && newSkillData.IsRuntimeAvailable && newSkillData.skillPrefab != null)
            {
                // 별도의 부모 오브젝트가 없다면 플레이어 자신을 부모로 설정 
                Transform parentTransform = skillHolder != null ? skillHolder : transform;
                GameObject skillInstance = Instantiate(newSkillData.skillPrefab, parentTransform);

                // 프리팹에 스킬 로직을 담당하는 SkillBase 컴포넌트가 있는지 확인
                if (skillInstance.TryGetComponent(out SkillBase skillBase))
                {

                    // 스킬 초기화: 데이터, 시전자, 발사 위치 할당
                    skillBase.skillData = newSkillData;
                    skillBase.caster = transform;
                    skillBase.firePoint = weaponPoint;
                    skillBase.SetDebugCooldownReduction(DebugCooldownReduction);

                    if (cooldownStates.TryGetValue(GetSkillKey(newSkillData), out SkillBase.CooldownState state))
                        skillBase.RestoreCooldownState(state);

                    // 장착된 스킬 배열에 스킬 등록
                    equippedSkills[slotIndex] = skillBase;
                }
                else
                {
                    // 컴포넌트 누락으로 인한 오류 발생 시, 생성된 객체를 즉시 파괴
                    Debug.LogError($"[PlayerSkillManager] {newSkillData.skillName} 스킬 프리팹에 SkillBase(또는 상속 클래스)가 없습니다! 객체가 파괴되지 않고 쌓이게 됩니다.");
                    Destroy(skillInstance); 
                }
            }
        }
    }
}

using System;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Relics
{
    public enum PlantTraitType
    {
        None = 0,
        AttackSpeed = 1,
        Damage = 2,
        Duration = 3
    }

    public enum PlantDirectionMode
    {
        SingleHorizontalFlip = 0,
        SixDirection = 1
    }

    [Serializable]
    public sealed class PlantDirectionSprites
    {
        public Sprite[] idleFrames;
        public Sprite[] attackFrames;
        [Tooltip("피벗 기준 발사 또는 빛 시작 로컬 위치(오른쪽 기준, 왼쪽은 X 반전)")]
        public Vector2 fireOffset;
        [Tooltip("켜면 공격 빛줄기를 식물 본체 뒤에 그립니다(예: 해바라기 RU).")]
        public bool renderAttackBehindPlant;
    }

    /// <summary>
    /// 식물 유물 한 종의 수치·연출·공격 방식·연결 특성을 담는 데이터 에셋입니다.
    /// </summary>
    [CreateAssetMenu(fileName = "PlantTurretData", menuName = "Data/Relics/PlantTurretData")]
    public sealed class PlantTurretData : ScriptableObject
    {
        [Header("기본 정보")]
        public string plantId;
        public GameObject turretPrefab;

        [Header("씨앗 투척 · 배치")]
        public Sprite[] seedFrames;
        [Min(1f)] public float seedFps = 16f;
        [Min(0.1f)] public float throwInterval = 8f;
        [Min(0.1f)] public float duration = 10f;
        [Min(0.05f)] public float throwFlightDuration = 0.45f;
        [Min(0f)] public float throwFlightHeight = 0.8f;
        [Min(0f)] public float minThrowDistance = 0.6f;
        [Min(0.1f)] public float maxThrowDistance = 3f;
        public string floorAreaName = "Floor";

        [Header("자라남 · 소멸")]
        public Sprite[] growFrames;
        [Min(1f)] public float growFps = 14f;
        [Min(0f)] public float firstAttackDelayReduction = 0.3f;

        [Header("본체 방향 · 애니메이션")]
        public PlantDirectionMode directionMode = PlantDirectionMode.SingleHorizontalFlip;
        [Min(1f)] public float idleFps = 8.3f;
        [Min(1f)] public float attackFps = 10f;
        [Min(0)] public int attackFireFrameIndex = 2;
        [Min(0f)] public float facingDeadZoneX = 0.15f;
        [Tooltip("1방향 모드는 [0]만 사용, 6방향 모드는 [0]=RD, [1]=R, [2]=RU 순서로 사용합니다.")]
        public PlantDirectionSprites[] directionSets;

        [Header("전투 능력치")]
        [Min(0f)] public float baseDamage = 12f;
        [Min(0f)] public float damageGrowthPerLevel = 0.16f;
        [Min(0.05f)] public float attackInterval = 1f;
        [Min(0.1f)] public float attackRange = 4f;
        public LayerMask obstacleLayers = (1 << 9) | (1 << 11);

        [Header("나눠 주는 특성")]
        public PlantTraitType traitType = PlantTraitType.None;
        [Min(0f)] public float traitValue;

        [Header("공격 방식 부품")]
        [SerializeReference] public PlantAttackBehavior attackBehavior;

        public float GrowDuration =>
            growFrames != null && growFrames.Length > 0
                ? growFrames.Length / Mathf.Max(1f, growFps)
                : 0.5f;

        public float GetDamageForLevel(int relicLevel)
        {
            int extraLevels = Mathf.Max(0, relicLevel - 1);
            return Mathf.Max(0f, baseDamage) * (1f + Mathf.Max(0f, damageGrowthPerLevel) * extraLevels);
        }

        public PlantDirectionSprites GetDirectionSet(int index)
        {
            if (directionSets == null || directionSets.Length == 0) return null;
            int clamped = Mathf.Clamp(index, 0, directionSets.Length - 1);
            return directionSets[clamped];
        }
    }
}

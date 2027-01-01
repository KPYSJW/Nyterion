using System;

namespace Nytherion.Core.Enums
{
    /// <summary>
    /// 유물 보관함 효과 필터 분류용 비트 플래그입니다.
    /// 직렬화된 유물 에셋(.asset)에 비트 값이 직접 저장되므로 기존 항목의 값과 순서를 변경하지 않습니다.
    /// </summary>
    [Flags]
    public enum RelicKeyword
    {
        None = 0,
        Attack = 1 << 0,
        AttackSpeed = 1 << 1,
        Critical = 1 << 2,
        Health = 1 << 3,
        Defense = 1 << 4,
        Movement = 1 << 5,
        SkillGain = 1 << 6,
        SkillPower = 1 << 7,
        Mana = 1 << 8,
        Projectile = 1 << 9,
        Summon = 1 << 10,
        Charge = 1 << 11,
        Range = 1 << 12,
        StatusEffect = 1 << 13,
        Placement = 1 << 14,
        WeaponSpecific = 1 << 15,
        Boss = 1 << 16,
        Gold = 1 << 17,
    }
}

using System;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Enemy
{
    public enum EliteAttackPattern
    {
        Auto, None, Frog, Goblin, Knight, MeleeBat, RangedBat, MeleeTree,
        RangedTree, Mushroom, Bag, Eel, SwordFish, Shark, Police, Shooter, Swordsman
    }

    [Serializable]
    public sealed class EliteEnemySettings
    {
        public bool enabled = true;
        public EliteAttackPattern pattern = EliteAttackPattern.Auto;
        [Min(1f)] public float healthMultiplier = 2f;
        [Min(1f)] public float damageMultiplier = 1.25f;
        [Min(1f)] public float goldMultiplier = 2f;
        [Range(1f, 1.5f)] public float visualScale = 1.15f;
        public Color tint = new Color(1f, 0.45f, 0.7f, 1f);
        [Range(0f, 1f)] public float tintStrength = 0.25f;
        public Color outlineColor = new Color(1f, 0.73f, 0.15f, 1f);
        [Range(0f, 4f)] public float outlineWidth = 1f;

        [Header("Pattern Tuning")]
        [Min(0), Tooltip("0 uses two attacks, or three bursts for Shooter.")]
        public int attackCount;
        [Min(0), Tooltip("0 uses three projectiles, or five lightning strikes for Eel.")]
        public int projectileCount;
        [Min(0.05f)] public float attackInterval = 0.18f;
        [Range(0f, 90f)] public float spreadAngle = 30f;
        [Min(1f)] public float rangeMultiplier = 1.5f;
        [Min(0f)] public float recoveryDuration = 0.7f;
        [Min(1f)] public float speedMultiplier = 1.35f;
        [Min(1f)] public float knockbackMultiplier = 1.5f;
        [Min(1)] public int focusedFinalVolleys = 2;
        [Min(0f)] public float targetScatterRadius = 1f;

        public EliteAttackPattern ResolvePattern(string enemyName)
        {
            if (pattern != EliteAttackPattern.Auto) return pattern;
            switch (enemyName)
            {
                case "Monster_Frog_Melee": return EliteAttackPattern.Frog;
                case "Monster_Goblin_Melee": return EliteAttackPattern.Goblin;
                case "Monster_Knight_Melee": return EliteAttackPattern.Knight;
                case "Monster_Bat_Melee": return EliteAttackPattern.MeleeBat;
                case "Monster_Bat_Ranged": return EliteAttackPattern.RangedBat;
                case "Monster_Tree_Melee": return EliteAttackPattern.MeleeTree;
                case "Monster_Tree_Ranged": return EliteAttackPattern.RangedTree;
                case "Monster_Mushroom_Ranged": return EliteAttackPattern.Mushroom;
                case "Monster_Bag_Ranged": return EliteAttackPattern.Bag;
                case "Monster_Eel_Ranged": return EliteAttackPattern.Eel;
                case "Monster_SwordFish_Melee": return EliteAttackPattern.SwordFish;
                case "Monster_SharkSwordsman_Melee": return EliteAttackPattern.Shark;
                case "Monster_PoliceZombie_Hybrid": return EliteAttackPattern.Police;
                case "Monster_ShooterZombie_Ranged": return EliteAttackPattern.Shooter;
                case "Monster_SwordsmanZombie_Melee": return EliteAttackPattern.Swordsman;
                default: return EliteAttackPattern.None;
            }
        }
    }
}

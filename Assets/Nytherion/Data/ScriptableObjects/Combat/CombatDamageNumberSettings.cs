using DamageNumbersPro;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Combat
{
    [CreateAssetMenu(menuName = "Nytherion/Combat/Damage Number Settings")]
    public sealed class CombatDamageNumberSettings : ScriptableObject
    {
        public DamageNumberMesh popupPrefab;
        public Color normalColor = Color.white;
        public Color criticalColor = new Color(1f, 0.8f, 0.15f);
        public Color damageOverTimeColor = new Color(0.75f, 0.4f, 1f);
        [Min(0.1f)] public float popupScale = 0.8f;
        public Vector3 positionOffset = new Vector3(0f, 0.15f, 0f);

        public Color GetColor(bool isCritical, bool isDamageOverTime)
        {
            // A critical DoT tick retains the DoT color so its source remains readable.
            return isDamageOverTime ? damageOverTimeColor : isCritical ? criticalColor : normalColor;
        }
    }
}

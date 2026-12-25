using Nytherion.Core.Systems;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    // Damage and projectile destruction remain owned by EnemyProjectiles.
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class EnemyProjectileImpact : MonoBehaviour
    {
        [SerializeField] private GameObject impactPrefab;
        [SerializeField, Min(0.01f)] private float impactDuration = 1f / 3f;
        [SerializeField, Min(0.1f)] private float lifetime = 6f;
        private bool impacted;

        private void Start() => Destroy(gameObject, lifetime);

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (impacted) return;
            DecoyDummy dummy = other.GetComponentInParent<DecoyDummy>();
            var crystal = other.GetComponentInParent<Nytherion.GamePlay.Dungeon.CrystalDefenseEncounter>();
            if (!other.CompareTag(Tags.Wall) && other.GetComponentInParent<PlayerHealth>() == null &&
                (dummy == null || !dummy.IsAlive) && (crystal == null || !crystal.IsDefending)) return;
            impacted = true;
            if (impactPrefab == null) return;
            GameObject effect = Instantiate(impactPrefab, transform.position, transform.rotation);
            effect.transform.localScale = transform.lossyScale;
            Destroy(effect, impactDuration);
        }
    }
}

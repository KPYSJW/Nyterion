using System.Collections;
using System.Collections.Generic;
using Nytherion.Core.Systems;
using Nytherion.GamePlay.Characters.Player;
using Unity.VisualScripting;
using UnityEngine;
using Nytherion.GamePlay.Combat;

public class MeleeAttackCollider : MonoBehaviour
{
    [SerializeField, Min(0f)] private float knockbackSpeed;
    [SerializeField, Min(0f)] private float knockbackDuration = 0.15f;
    [SerializeField] private Transform knockbackOrigin;
    private float damage;
    private bool hashit;
    private float knockbackMultiplier = 1f;

    public void Initialize(float damage, float knockbackMultiplier = 1f)
    {
        this.damage=damage;
        this.knockbackMultiplier = knockbackMultiplier;
        hashit=false;
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        if(hashit)return;

        // Zero speed preserves existing melee attacks without additional player lookups.
        PlayerHealth player = knockbackSpeed > 0f && knockbackDuration > 0f
            ? other.GetComponentInParent<PlayerHealth>() : null;
        float previousHealth = player != null ? player.CurrentHealth : 0f;
        float previousShield = player != null ? player.CurrentShield : 0f;
        int previousAbsorbCount = player != null ? player.DamageAbsorbCount : 0;
        bool canKnockBack = player != null && !player.IsInvulnerable && previousHealth > 0f;
        hashit = EnemyAttackTarget.TryDamage(other, damage, other.ClosestPoint(transform.position));
        if (!hashit || !canKnockBack || player.CurrentHealth <= 0f) return;
        // Ignore rejected damage; shield absorption still counts as a successful hit.
        if (player.CurrentHealth >= previousHealth &&
            player.CurrentShield >= previousShield &&
            player.DamageAbsorbCount == previousAbsorbCount) return;
        PlayerController controller = player.GetComponent<PlayerController>();
        if (controller == null) return;
        Vector2 origin = knockbackOrigin != null ? knockbackOrigin.position : transform.position;
        Vector2 direction = (Vector2)controller.transform.position - origin;
        if (direction.sqrMagnitude <= 0.001f) direction = (Vector2)other.bounds.center - origin;
        controller.ApplyKnockback(direction, knockbackSpeed * knockbackMultiplier, knockbackDuration);
    }
}

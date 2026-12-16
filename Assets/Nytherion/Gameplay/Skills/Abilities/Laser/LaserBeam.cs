using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Combat;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
public class LaserBeam : MonoBehaviour
{
    [Header("Components")]
    [SerializeField] private Animator animator;
    [SerializeField] private BoxCollider2D hitBox;
    
    private float damage;
    private float fireDuration;
    private float tickRate;
    private string poolTag;
    
    private Transform caster;
    private Transform firePoint;
    
    private enum LaserState { None, Charging, Firing, Vanishing }
    private LaserState currentState = LaserState.None;
    
    private float stateTimer = 0f;
    private float nextTickTime = 0f;
    
    private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
    private readonly List<Collider2D> damageHits = new List<Collider2D>();
    private readonly List<RaycastHit2D> obstacleHits = new List<RaycastHit2D>();
    private SpriteRenderer beamRenderer;
    private Vector3 originalScale;

    private void Awake()
    {
        originalScale = transform.localScale;
        beamRenderer = GetComponent<SpriteRenderer>();
    }
    
    public void Initialize(Transform caster, Transform firePoint, float damage, float fireDuration, float tickRate, string poolTag)
    {
        this.caster = caster;
        this.firePoint = firePoint;
        this.damage = damage;
        this.fireDuration = fireDuration;
        this.tickRate = tickRate;
        this.poolTag = poolTag;
        
        hitTargets.Clear();
        damageHits.Clear();
        transform.localScale = originalScale;
        hitBox.enabled = false;
        
        ChangeState(LaserState.Charging);
    }
    
    private void Update()
    {
        if (currentState == LaserState.None) return;
        
        UpdatePositionAndRotation();
        if (currentState == LaserState.None) return;
        
        if (animator == null) return;
        
        AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
        
        switch (currentState)
        {
            case LaserState.Charging:
                if (stateInfo.IsName("Laser_Charge"))
                {
                    if (stateInfo.normalizedTime >= 0.95f)
                    {
                        ChangeState(LaserState.Firing);
                    }
                }
                break;
                
            case LaserState.Firing:
                stateTimer -= Time.deltaTime;
                
                if (Time.time >= nextTickTime)
                {
                    DealTickDamage();
                    nextTickTime = Time.time + tickRate;
                }
                
                if (stateTimer <= 0f)
                {
                    ChangeState(LaserState.Vanishing);
                }
                break;
                
            case LaserState.Vanishing:
                if (stateInfo.IsName("Laser_Vanish"))
                {
                    if (stateInfo.normalizedTime >= 0.95f)
                    {
                        ReturnToPool();
                    }
                }
                break;
        }
    }
    
    private void ChangeState(LaserState newState)
    {
        currentState = newState;
        
        switch (newState)
        {
            case LaserState.Charging:
                animator.Play("Laser_Charge", 0, 0f);
                hitBox.enabled = false;
                break;
                
            case LaserState.Firing:
                animator.Play("Laser_Fire", 0, 0f);
                hitBox.enabled = true;
                stateTimer = fireDuration;
                nextTickTime = Time.time;
                break;
                
            case LaserState.Vanishing:
                animator.Play("Laser_Vanish", 0, 0f);
                hitBox.enabled = false;
                break;
        }
    }
    
    private void UpdatePositionAndRotation()
    {
        if (caster == null)
        {
            ReturnToPool();
            return;
        }
        
        Transform spawnBase = firePoint != null ? firePoint : caster;
        transform.position = spawnBase.position;
        
        if (Camera.main != null)
        {
            Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            mouseWorldPos.z = 0f;
            Vector3 direction = (mouseWorldPos - transform.position).normalized;
            
            if (direction != Vector3.zero)
            {
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }
    
    private void LateUpdate()
    {
        if (currentState != LaserState.None) UpdateBeamGeometry();
    }

    private void UpdateBeamGeometry()
    {
        float localLength = hitBox.offset.x + hitBox.size.x * 0.5f;
        if (beamRenderer != null && beamRenderer.sprite != null)
            localLength = Mathf.Max(localLength, beamRenderer.sprite.bounds.max.x);
        float parentScaleX = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.x) : 1f;
        float parentScaleY = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.y) : 1f;
        float length = Mathf.Max(0.001f, localLength * Mathf.Abs(originalScale.x) * parentScaleX);
        float width = hitBox.size.y * Mathf.Abs(originalScale.y) * parentScaleY;
        float blockedLength = CollisionObject.GetBlockedBeamLength(transform.position, transform.right,
            length, width, caster, obstacleHits);
        transform.localScale = new Vector3(originalScale.x * blockedLength / length,
            originalScale.y, originalScale.z);
    }
    
    private void DealTickDamage()
    {
        UpdateBeamGeometry();
        if (Mathf.Abs(transform.localScale.x) < 0.00001f) return;
        damageHits.Clear();
        hitTargets.Clear();
        ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
        Vector2 scale = transform.lossyScale;
        Vector2 size = Vector2.Scale(hitBox.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        Physics2D.OverlapBox(transform.TransformPoint(hitBox.offset), size, transform.eulerAngles.z,
            filter, damageHits);
        foreach (Collider2D hit in damageHits)
        {
            if (hit == null || (caster != null && hit.transform.IsChildOf(caster))) continue;
            IDamageable target = hit.GetComponentInParent<IDamageable>();
            if (target is MonoBehaviour mb && mb.isActiveAndEnabled && hitTargets.Add(target))
                target.TakeDamage(damage);
        }
    }
    
    private void ReturnToPool()
    {
        currentState = LaserState.None;
        hitBox.enabled = false;
        hitTargets.Clear();
        transform.localScale = originalScale;
        
        if (ObjectPoolManager.Instance != null && !string.IsNullOrEmpty(poolTag))
        {
            ObjectPoolManager.Instance.ReturnToPool(poolTag, gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }
}
}

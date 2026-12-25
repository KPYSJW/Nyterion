using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Dungeon;
using System;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
public class SoulEaterProj : MonoBehaviour
{
    [Header("영혼 이펙트")]
    [SerializeField] private Sprite[] launchFrames;
    [SerializeField] private Sprite[] flightFrames;
    [SerializeField] private Sprite[] hitFrames;
    [SerializeField, Min(1f)] private float animationFps = 12f;
    [SerializeField] private SoulEaterVFX killEffectPrefab;

    private SpriteRenderer spriteRenderer;
    private Collider2D hitCollider;
    private float elapsed;
    private bool isImpact;
    private float damage;
    private float speed;
    private float range;
    private string poolTag;
    private readonly MagicBoltFlight flight = new MagicBoltFlight();
    private Vector2 direction;
    private float traveled;
    private bool isInitialized = false;
    internal SkillAudio Sounds { private get; set; }
    private Action onKillCallback;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        hitCollider = GetComponent<Collider2D>();
    }

    internal void Initialize(MagicBoltCast cast, float damage, float speed, float range, string poolTag, Action onKillCallback = null)
    {
        this.damage = damage;
        this.speed = speed;
        this.range = range;
        this.poolTag = poolTag;
        this.onKillCallback = onKillCallback;
        traveled = 0f;
        direction = transform.right;
        flight.Begin(cast, transform.position, direction);
        elapsed = 0f;
        isImpact = false;
        isInitialized = true;
        hitCollider.enabled = true;
        // 왼쪽을 향할 때 회전으로 뒤집힌 그림만 보정한다.
        spriteRenderer.flipY = transform.right.x < 0f;
        SetFlightFrame(0);
    }

    private void SetFlightFrame(int frame)
    {
        // 발사 직후에는 이동한 만큼만 꼬리가 보이는 프레임을 사용한다.
        if (launchFrames != null && frame < launchFrames.Length)
            spriteRenderer.sprite = launchFrames[frame];
        else if (flightFrames != null && flightFrames.Length > 0)
            spriteRenderer.sprite = flightFrames[frame % flightFrames.Length];
    }

    void Update()
    {
        if (!isInitialized) return;

        elapsed += Time.deltaTime;
        int frame = Mathf.FloorToInt(elapsed * Mathf.Max(1f, animationFps));
        if (isImpact)
        {
            if (hitFrames == null || frame >= hitFrames.Length) ReturnToPool();
            else spriteRenderer.sprite = hitFrames[frame];
            return;
        }
        SetFlightFrame(frame);

        flight.Steer(transform, ref direction, Time.deltaTime);
        spriteRenderer.flipY = direction.x < 0f;
        float distance = speed * Time.deltaTime;
        transform.position += (Vector3)(direction * distance);
        traveled += distance;

        if (traveled >= range)
        {
            ReturnToPool();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isInitialized || isImpact) return;
        if (TilemapVisualizer.IsProjectilePassThroughWall(other)) return;
        if (other.CompareTag("Player") || other.CompareTag("Weapon"))
        {
            return;
        }

        bool hitValidTarget = false;

        EnemyBase enemy = other.GetComponentInParent<EnemyBase>();
        if (enemy != null && !flight.TryHit(enemy)) return;
        IDamageable damageable = enemy != null ? enemy : other.GetComponent<IDamageable>();
        if (damageable != null)
        {
            bool wasDead = false;
            Vector3 footPosition = other.bounds.center;
            float bodyHeight = Mathf.Max(0.3f, other.bounds.size.y);
            if (enemy != null)
            {
                wasDead = enemy.isDead;
                // 사망 처리로 몸체가 비활성화되기 전에 발 위치와 크기를 보관합니다.
                footPosition = enemy.GetFootPosition();
                if (enemy.BodyRenderer != null) bodyHeight = Mathf.Max(0.3f, enemy.BodyRenderer.bounds.size.y);
            }

            float hitDamage = damage;
            bool stop = enemy == null || flight.Resolve(transform.position, transform, ref direction, ref damage) == BoltHit.Stop;
            if (stop) BeginImpact(other);
            if (Sounds != null) Sounds.PlayImpact();
            damageable.TakeDamage(hitDamage);

            if (enemy != null && !wasDead && enemy.isDead)
            {
                PlayEffect(killEffectPrefab, footPosition, Quaternion.identity,
                    Vector3.one * (bodyHeight / 2f), bodyHeight * 0.6f);
                if (onKillCallback != null)
                {
                    onKillCallback.Invoke();
                }
            }
            hitValidTarget = stop;
        }
        else if (other.CompareTag("Wall"))
        {
            BeginImpact(other);
            hitValidTarget = true;
        }

        if (hitValidTarget && (hitFrames == null || hitFrames.Length == 0))
        {
            ReturnToPool();
        }
    }

    private void BeginImpact(Collider2D target)
    {
        isImpact = true;
        elapsed = 0f;
        // 충돌체를 끄기 전에 대상 표면의 접촉점을 구한다.
        var contact = hitCollider.Distance(target);
        Vector2 point = contact.isValid ? contact.pointB : target.ClosestPoint(transform.position);
        hitCollider.enabled = false;
        transform.position = new Vector3(point.x, point.y, transform.position.z);
        if (hitFrames != null && hitFrames.Length > 0) spriteRenderer.sprite = hitFrames[0];
    }

    private void PlayEffect(SoulEaterVFX prefab, Vector3 position, Quaternion rotation, Vector3 scale, float rise)
    {
        if (prefab == null) return;
        ObjectPoolManager pool = ObjectPoolManager.Instance;
        GameObject instance = pool != null
            ? pool.SpawnFromPool(prefab.gameObject, position, rotation)
            : Instantiate(prefab.gameObject, position, rotation);
        if (instance != null && instance.TryGetComponent(out SoulEaterVFX effect))
            effect.Play(pool, scale, rise);
    }

    private void OnDisable()
    {
        isInitialized = false;
        isImpact = false;
        elapsed = 0f;
        onKillCallback = null;
        Sounds = null;
        if (hitCollider != null) hitCollider.enabled = false;
    }

    private void ReturnToPool()
    {
        isInitialized = false;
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

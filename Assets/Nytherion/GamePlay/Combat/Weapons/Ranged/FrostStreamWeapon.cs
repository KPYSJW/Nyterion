using System;
using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Combat.Weapons
{
    [Serializable]
    public sealed class FrostStreamEmissionFrame
    {
        public Sprite sprite;
        public Vector2[] points;
    }

    /// <summary>공격 버튼을 누르는 동안 냉기를 방사하고 현재 이미지 윤곽 안의 적을 주기적으로 타격합니다.</summary>
    public sealed class FrostStreamWeapon : RangedWeapon
    {
        [Header("냉기 방사")]
        [SerializeField] private Sprite[] frames;
        [SerializeField, Tooltip("발사를 시작할 때 한 번 재생한 뒤 반복 프레임으로 이어집니다.")]
        private Sprite[] startupFrames;
        [SerializeField, Tooltip("발사를 멈출 때 한 번 재생한 뒤 방사를 끄는 마무리 프레임입니다.")]
        private Sprite[] endFrames;
        [SerializeField, Min(1f)] private float framesPerSecond = 16f;
        [SerializeField] private LayerMask enemyLayers;

        [Header("방사 관성 (끄면 기존 직선 방식)")]
        [SerializeField] private bool useInertia = true;
        [SerializeField, Range(0.02f, 0.6f)] private float tipFollowDelay = 0.2f;
        [SerializeField, Range(0f, 85f)] private float maximumBendAngle = 65f;

        [Header("남는 서리 입자")]
        [SerializeField, Tooltip("작은 눈 결정을 가져올 ChillStatusSheet 첫 프레임")]
        private Sprite frostParticleSource;
        [SerializeField] private bool leaveFrostParticles = true;
        [SerializeField, Min(0f), Tooltip("방사 중 초당 떨어져 나올 서리 입자 수")]
        private float frostParticlesPerSecond = 32f;
        [SerializeField, Range(0.1f, 2f), Tooltip("발사를 멈춘 뒤에도 남아 있을 입자의 최대 수명")]
        private float frostParticleLifetime = 0.75f;
        [SerializeField, Range(0f, 89f), Tooltip("공격 방향을 기준으로 입자가 퍼질 좌우 최대 각도")]
        private float frostParticleSpreadHalfAngle = 35f;
        [SerializeField, HideInInspector] private FrostStreamEmissionFrame[] particleEmissionFrames;

        private readonly List<Vector2> shape = new List<Vector2>();
        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();
        private Collider2D[] hits = new Collider2D[64];
        private GameObject stream;
        private SpriteRenderer streamRenderer;
        private PolygonCollider2D streamCollider;
        private SpriteRenderer weaponRenderer;
        private FrostStreamDeformation deformation;
        private FrostStreamResidue residue;
        private bool firing;
        private bool ending;
        private float startedAt;
        private float endSequenceStartTime;
        private float nextDamageAt;
        private Sprite currentFrame;
        private FrostStreamBackpack backpack;

        // 편집 모드 검증에서 프레임 단위 시간 진행을 결정적으로 제어할 때만 사용합니다.
        private float testTime = -1f;
        public bool IsFiring => firing;
        public bool IsEnding => ending;
        public bool IsStreamActive => stream != null && stream.activeSelf;
        public Sprite CurrentStreamFrame => currentFrame;
#if UNITY_EDITOR
        public void SetTestTimeForVerification(float time) => testTime = time;
        public void StepStreamForVerification(float deltaTime) => StepStream(deltaTime);
#endif

        private float CurrentTime => testTime >= 0f ? testTime : Time.time;

        // 지속 방사는 누름/해제 입력을 그대로 사용합니다.
        public override bool SupportsGenericCharging => false;

        public override bool CanAttack()
        {
            if (firing || firePoint == null || weaponData == null || frames == null || frames.Length != 8)
                return false;
            return testTime >= 0f ? CurrentTime - lastAttackTime >= EffectiveCooldown : base.CanAttack();
        }

        public override void Initialize(WeaponData data)
        {
            StopStreamImmediate();
            base.Initialize(data);
            if (backpack == null) backpack = GetComponent<FrostStreamBackpack>();
            if (backpack != null) backpack.NotifyWeaponDataChanged();
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack()) return;
            EnsureStreamObjects();
            float now = CurrentTime;
            stream.SetActive(true);
            firing = true;
            ending = false;
            startedAt = now;
            endSequenceStartTime = 0f;
            nextDamageAt = now;
            currentFrame = null;
            if (residue != null) residue.ResetEmission();
            deformation.ResetDirection(firePoint.TransformVector(Vector3.right));
            lastAttackTime = now;
        }

        private void EnsureStreamObjects()
        {
            if (stream != null) return;
            // 무기 본체의 축소/좌우 반전과 독립된 월드 크기로 관리합니다.
            stream = new GameObject("FrostStream");
            if (gameObject.scene.IsValid())
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(stream, gameObject.scene);
            streamRenderer = stream.AddComponent<SpriteRenderer>();
            weaponRenderer = GetComponent<SpriteRenderer>();
            if (weaponRenderer != null) streamRenderer.sharedMaterial = weaponRenderer.sharedMaterial;
            streamCollider = stream.AddComponent<PolygonCollider2D>();
            streamCollider.isTrigger = true;
            // 물리 충돌 이벤트 없이 OverlapCollider 조회에만 사용합니다.
            streamCollider.enabled = false;
            deformation = stream.AddComponent<FrostStreamDeformation>();
        }

        private void LateUpdate()
        {
            StepStream(Time.deltaTime);
        }

        internal void StepStream(float deltaTime)
        {
            if (!firing && !ending) return;
            if (weaponData == null || firePoint == null) { StopStreamImmediate(); return; }
            if (weaponRenderer == null) weaponRenderer = GetComponent<SpriteRenderer>();

            float now = CurrentTime;
            float fps = Mathf.Max(1f, framesPerSecond);
            int startupCount = startupFrames != null ? startupFrames.Length : 0;
            Sprite frame;
            if (firing)
            {
                int elapsedFrames = Mathf.Max(0, Mathf.FloorToInt((now - startedAt) * fps));
                frame = elapsedFrames < startupCount
                    ? startupFrames[elapsedFrames]
                    : frames[(elapsedFrames - startupCount) % frames.Length];
            }
            else
            {
                if (endFrames == null || endFrames.Length == 0)
                {
                    StopStreamImmediate();
                    return;
                }

                if (now < endSequenceStartTime && startupCount > 0)
                {
                    int startupIndex = Mathf.Clamp(Mathf.FloorToInt((now - startedAt) * fps), 0, startupCount - 1);
                    frame = startupFrames[startupIndex];
                }
                else
                {
                    int endIndex = Mathf.Max(0, Mathf.FloorToInt((now - endSequenceStartTime) * fps));
                    if (endIndex >= endFrames.Length)
                    {
                        StopStreamImmediate();
                        return;
                    }
                    frame = endFrames[endIndex];
                }
            }

            if (frame == null) { StopStreamImmediate(); return; }

            bool damageDue = firing && now >= nextDamageAt;
            bool drawInertia = useInertia && deformation.SetVisible(true);
            if (!drawInertia) deformation.SetVisible(false);
            if (frame != currentFrame || !drawInertia)
            {
                currentFrame = frame;
                streamRenderer.sprite = frame;
            }
            // 물리 윤곽은 실제 피해 틱에만 필요하며, 입자는 별도의 픽셀 위치를 사용합니다.
            if (damageDue && !drawInertia)
            {
                streamCollider.pathCount = frame.GetPhysicsShapeCount();
                for (int i = 0; i < streamCollider.pathCount; i++)
                {
                    frame.GetPhysicsShape(i, shape);
                    streamCollider.SetPath(i, shape);
                }
            }

            Vector2 aim = firePoint.TransformVector(Vector3.right);
            Vector2 muzzleUp = firePoint.TransformVector(Vector3.up);
            // 좌우 어느 방향을 보더라도 방사 이미지의 위쪽이 화면 위를 향하도록 폭 부호를 맞춥니다.
            float widthSign = aim.x * muzzleUp.y - aim.y * muzzleUp.x < 0f ? -1f : 1f;
            int sortingLayerId = weaponRenderer != null ? weaponRenderer.sortingLayerID : 0;

            // 이미지의 왼쪽 끝은 총구에, 오른쪽 끝은 조준 방향에 맞춥니다.
            stream.transform.SetPositionAndRotation(firePoint.position,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg));
            float streamScale = Mathf.Max(0.01f, weaponData.range) * EffectSizeMultiplier / frame.bounds.size.x;
            stream.transform.localScale = new Vector3(streamScale, streamScale * widthSign, 1f);
            streamRenderer.sortingLayerID = sortingLayerId;
            // 무기 순서 대신 공용 광선 기준을 사용해 바닥 위, 적 본체 아래에 표시합니다.
            streamRenderer.sortingOrder = WeaponVFXHelper.BackgroundBeamSortingOrder;
            streamRenderer.enabled = !drawInertia;
            if (drawInertia)
            {
                // 메시에 사용한 변형을 피해 윤곽에도 동일하게 적용합니다.
                stream.transform.SetPositionAndRotation(firePoint.position, Quaternion.identity);
                stream.transform.localScale = Vector3.one;
                deformation.Draw(frame, aim, Mathf.Max(0.01f, weaponData.range) * EffectSizeMultiplier,
                    tipFollowDelay, maximumBendAngle, deltaTime, streamCollider,
                    sortingLayerId, WeaponVFXHelper.BackgroundBeamSortingOrder, widthSign, damageDue);
            }

            if (!firing) return;

            if (leaveFrostParticles && frostParticlesPerSecond > 0f && frostParticleSource != null)
            {
                if (residue == null)
                {
                    // 방사 오브젝트와 분리해 버튼을 놓아도 이미 나온 입자는 수명을 유지합니다.
                    GameObject particles = new GameObject("FrostStream 서리 입자");
                    if (gameObject.scene.IsValid())
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(particles, gameObject.scene);
                    residue = particles.AddComponent<FrostStreamResidue>();
                    residue.Initialize(frostParticleSource);
                }
                Vector2[] points = GetEmissionPoints(frame);
                residue.EmitFrom(stream.transform, frame, points, drawInertia ? deformation : null,
                    Mathf.Max(0.01f, weaponData.range) * EffectSizeMultiplier, aim, frostParticleSpreadHalfAngle,
                    frostParticlesPerSecond, frostParticleLifetime, EffectSizeMultiplier, deltaTime,
                    sortingLayerId, WeaponVFXHelper.BackgroundBeamSortingOrder - 1);
            }
            if (!damageDue) return;
            nextDamageAt = now + EffectiveCooldown;
            DealStreamDamage();
        }

        private Vector2[] GetEmissionPoints(Sprite frame)
        {
            if (particleEmissionFrames == null) return null;
            foreach (FrostStreamEmissionFrame entry in particleEmissionFrames)
                if (entry != null && entry.sprite == frame) return entry.points;
            return null;
        }

        private void DealStreamDamage()
        {
            streamCollider.enabled = true;
            Physics2D.SyncTransforms();
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(enemyLayers);
            int count;
            do
            {
                count = streamCollider.OverlapCollider(filter, hits);
                if (count < hits.Length) break;
                Array.Resize(ref hits, hits.Length * 2);
            } while (true);
            streamCollider.enabled = false;
            damagedTargets.Clear();
            float damage = Mathf.Max(0f, weaponData.damage * EffectiveDamageMultiplier);
            for (int i = 0; i < count; i++)
            {
                Collider2D hit = hits[i];
                if (hit == null) continue;
                IDamageable target = hit.GetComponentInParent<IDamageable>();
                if (target == null || !damagedTargets.Add(target)) continue;
                if (target is MonoBehaviour behaviour && !behaviour.gameObject.activeInHierarchy) continue;
                Vector3 hitPosition = hit.bounds.center;
                DealAttackDamage(target, damage);
                ApplyStatusEffects(target);
                WeaponVFXHelper.PlayHitEffect(weaponData.hitEffectPrefab, hitPosition);
            }
            Array.Clear(hits, 0, count);
        }

        public override void AttackEnd()
        {
            if (!firing) return;
            firing = false;
            damagedTargets.Clear();

            if (endFrames == null || endFrames.Length == 0 || stream == null || !stream.activeSelf)
            {
                StopStreamImmediate();
                return;
            }

            float now = CurrentTime;
            float fps = Mathf.Max(1f, framesPerSecond);
            int startupCount = startupFrames != null ? startupFrames.Length : 0;
            float startupEndTime = startedAt + startupCount / fps;
            // 시작 프레임이 아직 남아 있으면 피해 없이 끝까지 재생한 뒤 마무리 프레임으로 이어집니다.
            endSequenceStartTime = now < startupEndTime ? startupEndTime : now;
            ending = true;
        }

        private void StopStreamImmediate()
        {
            firing = false;
            ending = false;
            currentFrame = null;
            if (stream != null) stream.SetActive(false);
            if (deformation != null) deformation.SetVisible(false);
            damagedTargets.Clear();
        }

        private void OnDisable() => StopStreamImmediate();

        private void OnDestroy()
        {
            StopStreamImmediate();
            if (residue != null) residue.Release();
            if (stream != null)
            {
                if (Application.isPlaying) Destroy(stream);
                else DestroyImmediate(stream);
            }
        }
    }
}

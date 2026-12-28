using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 그믐: 손에 든 낫을 휘둘러 던지고, 되돌아온 낫을 다시 쥡니다.
    /// 낫이 날아가는 동안에는 손이 비며 다시 공격할 수 없습니다.
    /// </summary>
    public sealed class WaningMoonWeapon : RangedWeapon
    {
        [Header("휘둘러 던지기")]
        [Tooltip("낫을 뒤로 젖히며 당기는 시간(초)")]
        [SerializeField, Min(0f)] private float windupTime = 0.13f;
        [Tooltip("조준 방향에서 뒤로 젖히는 각도")]
        [SerializeField] private float windupAngle = 160f;
        [Tooltip("젖히면서 조준 반대쪽으로 낫을 당기는 거리")]
        [SerializeField, Min(0f)] private float pullBackDistance = 0.35f;
        [Tooltip("끝까지 당긴 채 힘을 모으는 시간(초). 길수록 묵직하지만 반응이 느려집니다.")]
        [SerializeField, Min(0f)] private float holdTime = 0.06f;
        [Tooltip("앞으로 휘둘러 놓을 때까지의 시간(초)")]
        [SerializeField, Min(0f)] private float swingTime = 0.07f;
        [Tooltip("휘두르기의 어느 시점에 궤적 이펙트를 낼지 정합니다. 0은 시작, 1은 놓는 순간입니다.")]
        [SerializeField, Range(0f, 1f)] private float swingEffectPoint = 0f;
        [Tooltip("놓는 순간 조준 방향으로 손을 뻗는 거리")]
        [SerializeField, Min(0f)] private float releaseReach = 0.3f;
        [Tooltip("이미지 중심에서 손잡이까지의 거리입니다. 이 점을 축으로 휘두릅니다.")]
        [SerializeField] private Vector2 gripOffset = new Vector2(-0.375f, 0.25f);

        [Header("다시 쥐기")]
        [SerializeField, Min(0f)] private float catchTime = 0.1f;
        [SerializeField] private float catchAngle = -60f;

        [Header("공격 속도")]
        [Tooltip("이 쿨타임을 기준으로, 쿨타임이 짧아진 만큼 휘두르기와 비행도 빨라집니다.")]
        [SerializeField, Min(0.1f)] private float referenceCooldown = 1.1f;
        [SerializeField, Min(1f)] private float maxPace = 3f;

        private readonly List<ReturningProj> thrownScythes = new List<ReturningProj>();
        private SpriteRenderer weaponRenderer;
        private WeaponSwingEffect swingEffect;
        private Coroutine poseRoutine;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private bool isPosing;
        private bool isThrowing;
        private bool isHidden;
        private float pace = 1f;

        protected override void Awake()
        {
            base.Awake();
            weaponRenderer = GetComponent<SpriteRenderer>();
            swingEffect = GetComponent<WeaponSwingEffect>();
        }

        public override bool CanAttack() => !isThrowing && thrownScythes.Count == 0 && base.CanAttack();

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack()) return;
            StopPose();
            lastAttackTime = Time.time;
            isThrowing = true;
            pace = Mathf.Clamp(referenceCooldown / Mathf.Max(0.02f, EffectiveCooldown), 0.5f, maxPace);
            // 차징 배율은 공격 직후 초기화될 수 있으므로 휘두르기 시작할 때의 피해를 보관합니다.
            poseRoutine = StartCoroutine(SwingAndThrow(direction, EffectiveDamageMultiplier));
        }

        public override void AttackEnd() { }

        private IEnumerator SwingAndThrow(Vector2 direction, float damageAtStart)
        {
            BeginPose();
            // 힘을 모으는 동안에도 조금 더 당겨져 멈춘 것처럼 보이지 않게 합니다.
            const float drawRatio = 0.9f;
            float duration = windupTime / pace;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float t = time / duration;
                float draw = drawRatio * (1f - (1f - t) * (1f - t));
                SetPose(windupAngle * draw, -pullBackDistance * draw);
                yield return null;
            }

            duration = holdTime / pace;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float draw = Mathf.Lerp(drawRatio, 1f, time / duration);
                SetPose(windupAngle * draw, -pullBackDistance * draw);
                yield return null;
            }

            bool effectPlayed = false;
            duration = swingTime / pace;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float t = time / duration;
                float swing = t * t;
                SetPose(windupAngle * (1f - swing), Mathf.Lerp(-pullBackDistance, releaseReach, swing));
                if (!effectPlayed && t >= swingEffectPoint)
                {
                    PlaySwingEffect();
                    effectPlayed = true;
                }
                yield return null;
            }

            // 휘두른 끝 자세 그대로 투사체로 바꿔 손의 낫이 날아가는 것처럼 이어 줍니다.
            SetPose(0f, releaseReach);
            if (!effectPlayed) PlaySwingEffect();
            float currentDamage = EffectiveDamageMultiplier;
            FireProjectiles(direction, 1,
                projectileDamageMultiplier: currentDamage > 0f ? damageAtStart / currentDamage : 1f);
            EndPose();
            poseRoutine = null;
            isThrowing = false;
            if (thrownScythes.Count > 0) HideWeapon();
        }

        protected override void ConfigureSpawnedProjectile(GameObject projectile, Vector2 direction, float chargePercent)
        {
            // 손에 든 낫과 같은 크기로, 왼쪽으로 던질 때는 같은 방향으로 뒤집어 날립니다.
            projectile.transform.localScale = Vector3.one * Mathf.Abs(transform.lossyScale.x);
            if (projectile.TryGetComponent(out SpriteRenderer projectileRenderer))
                projectileRenderer.flipY = direction.x < 0f;
            if (!projectile.TryGetComponent(out ReturningProj scythe)) return;

            scythe.Launch(pace, transform);
            scythe.Finished += HandleScytheFinished;
            thrownScythes.Add(scythe);
        }

        private void HandleScytheFinished(ReturningProj scythe)
        {
            scythe.Finished -= HandleScytheFinished;
            thrownScythes.Remove(scythe);
            // 추가 투사체가 있으면 마지막 낫이 끝날 때 다시 쥡니다.
            if (thrownScythes.Count > 0 || !isActiveAndEnabled || isThrowing) return;
            ShowWeapon();
            StopPose();
            poseRoutine = StartCoroutine(CatchScythe());
        }

        private IEnumerator CatchScythe()
        {
            BeginPose();
            float duration = catchTime / pace;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float t = time / duration;
                SetPose(catchAngle * (1f - t) * (1f - t), 0f);
                yield return null;
            }
            EndPose();
            poseRoutine = null;
        }

        private void BeginPose()
        {
            if (isPosing) return;
            restPosition = transform.localPosition;
            restRotation = transform.localRotation;
            isPosing = true;
        }

        private void SetPose(float angle, float reach)
        {
            // 무기 축이 뒤집혀도 부모의 좌우 반전이 휘두르는 방향까지 함께 뒤집습니다.
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle) * restRotation;
            Vector3 grip = Vector3.Scale(gripOffset, transform.localScale);
            transform.localRotation = rotation;
            transform.localPosition = restPosition + restRotation * grip - rotation * grip + Vector3.right * reach;
        }

        private void PlaySwingEffect()
        {
            if (swingEffect != null) swingEffect.Play(GripPosition(0f), restRotation, pace);
        }

        private Vector3 GripPosition(float reach) =>
            restPosition + restRotation * Vector3.Scale(gripOffset, transform.localScale) + Vector3.right * reach;

        private void EndPose()
        {
            if (!isPosing) return;
            transform.localPosition = restPosition;
            transform.localRotation = restRotation;
            isPosing = false;
        }

        private void StopPose()
        {
            if (poseRoutine != null) StopCoroutine(poseRoutine);
            poseRoutine = null;
            EndPose();
        }

        private void HideWeapon()
        {
            // 분신의 무기처럼 이미 숨겨진 이미지는 나중에 다시 켜지 않습니다.
            if (weaponRenderer == null || !weaponRenderer.enabled) return;
            weaponRenderer.enabled = false;
            isHidden = true;
        }

        private void ShowWeapon()
        {
            if (!isHidden) return;
            weaponRenderer.enabled = true;
            isHidden = false;
        }

        private void OnDisable()
        {
            for (int i = 0; i < thrownScythes.Count; i++)
                if (thrownScythes[i] != null) thrownScythes[i].Finished -= HandleScytheFinished;
            thrownScythes.Clear();
            isThrowing = false;
            StopPose();
            ShowWeapon();
            CancelPendingProjectileSpawns();
        }
    }
}

using System;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 근접 무기처럼 몸에 붙여 쥐고, 보이지 않는 팔로 젖혔다가 뿌리는 표창 무기 "잔향"입니다.
    /// 위로 뿌리기와 옆으로 뿌리기를 번갈아 쓰며, 공격 속도가 빠르면 허리춤으로 돌아가는 동작을 생략합니다.
    /// </summary>
    // PlayerCombat이 표시 순서를 정한 뒤에 손 위치와 앞뒤 순서를 덮어씁니다.
    [DefaultExecutionOrder(100)]
    public class ShurikenWeapon : RangedWeapon
    {
        [Serializable]
        public class TierFrames
        {
            [Tooltip("회전 8장")] public Sprite[] spin;
            [Tooltip("잔상 8열 x 4행(가까움, 중간, 멂, 명중 흰빛)")] public Sprite[] trail;
        }

        private const int SpinFrameCount = 8;
        private const float FastInterval = 0.4f;
        private const float ReturnSpeed = 5f;
        private const float ChargeSpinRate = 30f;

        // 몸 중심 기준 손 위치입니다. x는 조준 방향, y는 조준의 위쪽입니다. 0번은 위로, 1번은 옆으로 뿌리기입니다.
        private static readonly Vector2 IdleHand = new Vector2(0.17f, -0.13f);
        private static readonly Vector2 GrabHand = new Vector2(-0.18f, -0.06f);
        private static readonly Vector2[] BackHand = { new Vector2(-0.34f, 0.25f), new Vector2(-0.36f, -0.07f) };
        private static readonly Vector2[] TopHand = { new Vector2(-0.06f, 0.43f), new Vector2(-0.02f, -0.24f) };
        private static readonly Vector2[] ReleaseHand = { new Vector2(0.42f, 0.17f), new Vector2(0.45f, -0.03f) };
        private static readonly Vector2 FrontFirePoint = new Vector2(0.45f, 0f);

        [Header("표창 그림 (Common부터 Legendary 순서)")]
        [SerializeField] private TierFrames[] tierFrames;
        [Tooltip("휘두르는 자국 3장 x 2종(위로, 옆으로)")]
        [SerializeField] private Sprite[] swingFrames;
        [SerializeField] private SpriteRenderer swingRenderer;

        [Header("던지는 동작")]
        [Tooltip("누른 뒤 표창이 손을 떠나기까지의 최대 시간입니다.")]
        [SerializeField, Min(0f)] private float maxReleaseDelay = 0.1f;
        [Tooltip("공격 간격 중 던지기 준비에 쓸 수 있는 최대 비율입니다.")]
        [SerializeField, Range(0f, 0.9f)] private float releaseDelayRatio = 0.35f;

        private PlayerCombat ownerCombat;
        private SpriteRenderer ownerRenderer;
        private SpriteRenderer weaponRenderer;
        private Vector2 hand = IdleHand;
        private Vector2 windupStart = IdleHand;
        private Vector2 pendingDirection;
        private Vector3 pendingTarget;
        private bool isThrowPending;
        private float throwStartedAt;
        private float releaseDelay;
        private float releasedAt = float.NegativeInfinity;
        private bool handEmpty;
        private int throwKind;
        private int releasedKind;

        public override bool UseHandPivotAim => true;
        public override Vector2 HandPivotOffset => Vector2.zero;
        public bool IsThrowPending => isThrowPending;
        /// <summary>손에 표창이 보이지 않는 동안 true입니다.</summary>
        public bool IsHandEmpty => handEmpty;

        private int TierIndex => weaponData != null ? (int)weaponData.rarity : 0;

        private TierFrames CurrentFrames
        {
            get
            {
                if (tierFrames == null || tierFrames.Length == 0) return null;
                return tierFrames[Mathf.Clamp(TierIndex, 0, tierFrames.Length - 1)];
            }
        }

        protected override void Awake()
        {
            base.Awake();
            weaponRenderer = GetComponent<SpriteRenderer>();
            ownerCombat = GetComponentInParent<PlayerCombat>();
            if (ownerCombat != null) ownerRenderer = ownerCombat.GetComponentInChildren<SpriteRenderer>();
        }

        public override void Initialize(WeaponData data)
        {
            base.Initialize(data);
            ResetPose();
        }

        private void OnDisable()
        {
            CancelPendingProjectileSpawns();
            ResetPose();
        }

        private void ResetPose()
        {
            isThrowPending = false;
            handEmpty = false;
            releasedAt = float.NegativeInfinity;
            hand = IdleHand;
            throwKind = 0;
            if (swingRenderer != null) swingRenderer.sprite = null;
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack()) return;
            if (isThrowPending) ReleaseThrow();
            lastAttackTime = Time.time;

            // 분신은 보이지 않고, 차징은 이미 팔을 젖힌 상태이므로 바로 던집니다.
            if (IsCloneWeapon)
            {
                FireProjectiles(direction, 1, aimPoint: targetPosition);
                return;
            }

            pendingDirection = direction;
            pendingTarget = targetPosition;
            if (IsFiringGenericChargedAttack)
            {
                throwKind = 1;
                ReleaseThrow();
                return;
            }

            isThrowPending = true;
            throwStartedAt = Time.time;
            releaseDelay = Mathf.Min(maxReleaseDelay, EffectiveCooldown * releaseDelayRatio);
            windupStart = handEmpty ? GrabHand : hand;
            handEmpty = false;
        }

        public override void AttackEnd() { }

        // 일반 던지기는 휘두르는 자국만 보여 주고, 차징은 기존 발사 연출을 유지합니다.
        protected override bool ShouldSpawnFireEffect() => IsFiringGenericChargedAttack;

        private void Update()
        {
            if (isThrowPending && Time.time - throwStartedAt >= releaseDelay) ReleaseThrow();
        }

        private void ReleaseThrow()
        {
            isThrowPending = false;
            releasedKind = throwKind;
            throwKind = 1 - throwKind;
            releasedAt = Time.time;
            hand = ReleaseHand[releasedKind];
            handEmpty = true;
            PlaceFirePoint(false);
            FireProjectiles(pendingDirection, 1, aimPoint: pendingTarget);
        }

        protected override void ConfigureSpawnedProjectile(GameObject projectile, Vector2 direction, float chargePercent)
        {
            TierFrames frames = CurrentFrames;
            if (frames == null || !projectile.TryGetComponent(out ShurikenProjectileVisual visual)) return;
            float side = 0f;
            if (!IsCloneWeapon)
            {
                bool mirrored = transform.parent != null && transform.parent.localScale.y < 0f;
                side = ReleaseHand[releasedKind].y * (mirrored ? -1f : 1f);
            }
            visual.Launch(frames.spin, frames.trail, direction, side, weaponData != null ? weaponData.visualScale : 1f);
        }

        private void LateUpdate()
        {
            if (IsCloneWeapon) return;
            bool charging = ownerCombat != null && ownerCombat.currentWeapon == this && ownerCombat.IsGenericCharging;
            int spin = 0;
            bool behind = false;
            if (isThrowPending) spin = UpdateWindup();
            else if (charging)
            {
                handEmpty = false;
                hand = Vector2.MoveTowards(hand, BackHand[1], ReturnSpeed * Time.deltaTime);
                spin = Mathf.FloorToInt(Time.time * ChargeSpinRate);
            }
            else behind = UpdateRecovery();

            transform.localPosition = new Vector3(hand.x, hand.y, 0f);
            transform.localRotation = Quaternion.identity;
            PlaceFirePoint(charging);
            ShowHeldShuriken(spin);
            UpdateSwing();
            if (behind) MoveBehindOwner();
        }

        /// <summary>뒤로 젖힌 다음 머리 위나 허리 아래를 지나 앞으로 뿌립니다. 반환값은 회전 장면입니다.</summary>
        private int UpdateWindup()
        {
            float progress = releaseDelay > 0f ? Mathf.Clamp01((Time.time - throwStartedAt) / releaseDelay) : 1f;
            if (progress < 0.55f)
            {
                float back = Mathf.SmoothStep(0f, 1f, progress / 0.55f);
                hand = Vector2.Lerp(windupStart, BackHand[throwKind], back);
                return -Mathf.RoundToInt(back * 4f);
            }

            float snap = (progress - 0.55f) / 0.45f;
            hand = snap < 0.5f
                ? Vector2.Lerp(BackHand[throwKind], TopHand[throwKind], snap * 2f)
                : Vector2.Lerp(TopHand[throwKind], ReleaseHand[throwKind], snap * 2f - 1f);
            return Mathf.RoundToInt(-4f + snap * 8f);
        }

        /// <summary>던진 뒤 등 뒤에서 새 표창을 꺼냅니다. 반환값이 true면 몸 뒤에 그립니다.</summary>
        private bool UpdateRecovery()
        {
            float interval = EffectiveCooldown;
            float grabAt = Mathf.Min(0.21f, interval * 0.46f);
            float since = Time.time - releasedAt;
            if (since < grabAt)
            {
                handEmpty = true;
                return false;
            }

            if (handEmpty)
            {
                handEmpty = false;
                hand = GrabHand;
            }

            bool keepThrowing = IsAttackHeld && interval < FastInterval;
            Vector2 target = keepThrowing ? BackHand[throwKind] : IdleHand;
            hand = Vector2.MoveTowards(hand, target, ReturnSpeed * Time.deltaTime);
            return since < grabAt + 0.05f;
        }

        /// <summary>탄은 조준선 위에서 출발해야 빗나가지 않으므로 손이 아닌 몸 앞을 발사 지점으로 씁니다. 차징 연출만 손의 표창에 붙입니다.</summary>
        private void PlaceFirePoint(bool atHand)
        {
            if (firePoint == null) return;
            Transform parent = transform.parent;
            firePoint.position = atHand || parent == null
                ? transform.position
                : parent.TransformPoint(FrontFirePoint);
        }

        private void ShowHeldShuriken(int spinFrame)
        {
            if (weaponRenderer == null) return;
            Sprite[] spin = CurrentFrames?.spin;
            if (handEmpty || spin == null || spin.Length == 0)
            {
                weaponRenderer.sprite = handEmpty ? null : weaponData != null ? weaponData.weaponSprite : weaponRenderer.sprite;
                return;
            }
            weaponRenderer.sprite = spin[(int)Mathf.Repeat(spinFrame, Mathf.Min(SpinFrameCount, spin.Length))];
        }

        private void UpdateSwing()
        {
            if (swingRenderer == null) return;
            int frame = -1;
            int kind = releasedKind;
            float since = Time.time - releasedAt;
            if (isThrowPending)
            {
                if (releaseDelay - (Time.time - throwStartedAt) <= 0.03f)
                {
                    frame = 0;
                    kind = throwKind;
                }
            }
            else if (since < 0.035f) frame = 1;
            else if (since < 0.075f) frame = 2;

            int index = kind * 3 + frame;
            swingRenderer.sprite = frame >= 0 && swingFrames != null && index < swingFrames.Length ? swingFrames[index] : null;
            // 자국은 손이 아니라 몸 중심을 기준으로 그립니다.
            if (transform.parent != null) swingRenderer.transform.position = transform.parent.position;
        }

        private void MoveBehindOwner()
        {
            if (weaponRenderer == null || ownerRenderer == null || weaponRenderer.sortingOrder < ownerRenderer.sortingOrder) return;
            int shift = ownerRenderer.sortingOrder - 1 - weaponRenderer.sortingOrder;
            weaponRenderer.sortingOrder += shift;
            // PlayerCombat이 다음 프레임에 상대 순서로 복원하므로 자국도 같은 만큼 옮깁니다.
            if (swingRenderer != null) swingRenderer.sortingOrder += shift;
        }
    }
}

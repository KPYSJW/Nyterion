using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Dungeon;
using Nytherion.Gameplay.Relics.Modules;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 창, 봉, 쌍검, 대검이 함께 쓰는 근접 콤보 무기입니다.
    /// 동작은 틱(1/30초) 단위의 자세 목록이며, 이펙트와 피해 판정도 같은 틱에 맞춰 나옵니다.
    /// 등급이 높거나 효과 범위가 커지면 이펙트와 판정만 커지고 무기 이미지는 그대로 유지합니다.
    /// </summary>
    [DefaultExecutionOrder(900)] // 조준 회전이 끝난 뒤, 무기 정렬(1000)보다 먼저 자세를 정합니다.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ComboMeleeWeapon : WeaponBase
    {
        private const float PixelsPerUnit = 32f;
        private const float TickTime = 1f / 30f;
        private const string ConstantSpinRelicId = "BrokenFan";
        private const float SpinLingerTime = 0.05f;
        private const string LockedStepRelicId = "SpearSash";
        private const string FlurryRelicId = "FlurryBracelet";
        private const float FlurryLingerTime = 0.05f;
        private const string SwordWaveRelicId = "AncientBlade";

        [Serializable]
        public struct Pose
        {
            [Tooltip("조준 방향을 0도로 둔 무기 각도")]
            public float angle;
            [Tooltip("조준 방향으로 손을 뻗는 거리(픽셀)")]
            public float reach;
            [Tooltip("날을 뒤집어 듭니다.")]
            public bool flip;
            [Tooltip("이미지 왼쪽 끝에서 손잡이까지의 거리(픽셀)")]
            public float grip;
            public float secondAngle;
            public float secondReach;
            public bool secondFlip;
        }

        [Serializable]
        public sealed class EffectCue
        {
            [Min(0)] public int tick;
            [Tooltip("조준 방향 기준 위치(픽셀)")]
            public Vector2 offset;
            [Tooltip("조준 방향을 0도로 둔 이펙트 각도")]
            public float angle;
            [Tooltip("일반, 고급, 희귀 등급의 프레임입니다. 한 틱에 한 장씩 보여 줍니다.")]
            public Sprite[] frames;
            public Sprite[] epicFrames;
            public Sprite[] legendaryFrames;

            public Sprite[] GetFrames(Rarity rarity)
            {
                if (rarity >= Rarity.Legendary && legendaryFrames != null && legendaryFrames.Length > 0) return legendaryFrames;
                if (rarity >= Rarity.Epic && epicFrames != null && epicFrames.Length > 0) return epicFrames;
                return frames;
            }
        }

        public enum HitShape { Arc, Line }

        [Serializable]
        public sealed class HitCue
        {
            [Min(0)] public int tick;
            [Tooltip("판정을 유지하는 틱 수입니다. 같은 적은 한 번만 맞습니다.")]
            [Min(1)] public int activeTicks = 2;
            [Min(0f)] public float damageRatio = 1f;
            public HitShape shape;
            [Tooltip("부채꼴의 반지름 또는 찌르기가 닿는 거리(픽셀)")]
            [Min(1f)] public float range = 40f;
            [Tooltip("부채꼴의 중심 각도")]
            public float arcCenter;
            [Tooltip("부채꼴의 전체 각도")]
            [Range(1f, 360f)] public float arcAngle = 180f;
            [Tooltip("찌르기 판정의 전체 폭(픽셀)")]
            [Min(1f)] public float lineWidth = 16f;
            [Tooltip("찌르기 판정이 시작되는 위치(픽셀). 음수면 등 뒤까지 닿습니다.")]
            public float lineStart = -8f;
        }

        [Serializable]
        public struct SoundCue
        {
            [Min(0)] public int tick;
            [Tooltip("휘두르기 소리 묶음의 번호")]
            [Min(0)] public int set;
        }

        [Serializable]
        public sealed class Step
        {
            public string name;
            public Pose[] poses;
            public EffectCue[] effects;
            public HitCue[] hits;
            public SoundCue[] sounds;
        }

        [Serializable]
        public sealed class SoundSet
        {
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.5f;
        }

        [Header("콤보")]
        [SerializeField] private Step[] comboSteps;
        [Tooltip("대시 중이나 대시 직후에 공격하면 나오는 동작")]
        [SerializeField] private Step dashStep;
        [Tooltip("동작이 끝난 뒤 이 시간(초) 안에 다시 공격하면 다음 콤보로 이어집니다.")]
        [SerializeField, Min(0f)] private float comboResetTime = 0.6f;
        [Tooltip("대시가 시작된 뒤 대시 공격을 낼 수 있는 시간(초)")]
        [SerializeField, Min(0f)] private float dashAttackWindow = 0.35f;

        [Header("붉은 창끈 유물")]
        [Tooltip("유물을 장착한 동안 콤보 대신 반복할 동작의 번호입니다. 0이 첫 번째이고, -1이면 이 무기에는 유물이 적용되지 않습니다.")]
        [SerializeField, Min(-1)] private int lockedStepIndex = -1;
        [Tooltip("반복하는 동작의 공격 속도 배율입니다. 0.7이면 30% 느려집니다. 대시 공격에는 적용하지 않습니다.")]
        [SerializeField, Range(0.1f, 1f)] private float lockedStepSpeed = 0.7f;
        [Tooltip("반복하는 동작의 범위 배율입니다. 1.1이면 이펙트와 피해 판정의 길이와 폭이 10% 커집니다. 대시 공격에는 적용하지 않습니다.")]
        [SerializeField, Min(0.1f)] private float lockedStepSize = 1.1f;
        [Tooltip("유물 레벨이 3, 5, 7이 될 때마다 범위 배율에 더하는 값입니다. 0.05면 5%씩 커집니다.")]
        [SerializeField, Min(0f)] private float lockedStepSizePerLevel = 0.05f;
        [Tooltip("반복하는 동작의 피해 비율에 더하는 값입니다. 0.6이면 공격력의 60%만큼 늘어납니다.")]
        [SerializeField, Min(0f)] private float lockedStepDamageBonus = 0.6f;
        [Tooltip("유물 레벨이 2, 4, 6이 될 때마다 피해 비율에 더하는 값입니다. 0.4면 공격력의 40%씩 늘어납니다.")]
        [SerializeField, Min(0f)] private float lockedStepDamagePerLevel = 0.4f;

        [Header("쌍검 팔찌 유물")]
        [Tooltip("유물을 장착하고 공격을 누르고 있거나 연타하는 동안 차례로 반복하는 연속 찌르기입니다. 비워 두면 이 무기에는 유물이 적용되지 않습니다.")]
        [SerializeField] private Step[] flurrySteps;
        [Tooltip("찌르기 한 번의 길이(틱)입니다. 찌르기가 끝날 때마다 조준을 다시 맞추고, 공격을 멈췄는지 확인합니다.")]
        [SerializeField, Min(1)] private int flurryTicksPerStab = 3;
        [Tooltip("마지막으로 공격을 누른 뒤 이 시간 안에 다시 누르면 찌르기가 끊기지 않습니다.")]
        [SerializeField, Range(0f, 1f)] private float flurryReleaseTime = 0.18f;
        [Tooltip("유물 레벨이 1 오를 때마다 타격당 피해 비율에 더하는 값입니다. 0.05면 공격력의 5%씩 늘어납니다.")]
        [SerializeField, Min(0f)] private float flurryDamagePerLevel = 0.05f;
        [Tooltip("켜면 연속 찌르기 동안 무기 그림을 숨기고 이펙트만 보여 줍니다.")]
        [SerializeField] private bool flurryHidesWeapon = true;
        [Tooltip("연속 찌르기의 휘두르기 소리 배율")]
        [SerializeField, Range(0f, 1f)] private float flurryVolume = 0.6f;
        [Tooltip("연속 찌르기의 타격 이펙트 크기")]
        [SerializeField, Min(0.1f)] private float flurryHitEffectScale = 0.7f;

        [Header("선풍기 유물")]
        [Tooltip("유물을 장착하고 공격을 누르고 있거나 연타하는 동안 반복하는 회전입니다. 비워 두면 이 무기에는 유물이 적용되지 않습니다. 자세의 수가 타격 주기를 정합니다.")]
        [SerializeField] private Step constantSpinStep;
        [Tooltip("마지막으로 공격을 누른 뒤 이 시간 안에 다시 누르면 회전이 끊기지 않습니다.")]
        [SerializeField, Range(0f, 1f)] private float constantSpinReleaseTime = 0.3f;
        [Tooltip("유물 레벨이 1 오를 때마다 타격당 피해 비율에 더하는 값입니다. 0.05면 공격력의 5%씩 늘어납니다.")]
        [SerializeField, Min(0f)] private float constantSpinDamagePerLevel = 0.05f;
        [Tooltip("1초에 도는 바퀴 수입니다. 보이는 속도만 바뀌고 타격 횟수는 그대로입니다. 너무 빠르면 무기가 여러 개로 겹쳐 보입니다.")]
        [SerializeField, Range(0.5f, 8f)] private float constantSpinTurnsPerSecond = 4f;
        [Tooltip("계속 도는 이펙트가 1초에 넘기는 그림 수입니다. 공격 속도가 빨라지면 함께 빨라집니다.")]
        [SerializeField, Range(10f, 120f)] private float constantSpinEffectFps = 50f;
        [Tooltip("계속 도는 이펙트의 불투명도")]
        [SerializeField, Range(0f, 1f)] private float constantSpinEffectAlpha = 0.75f;
        [Tooltip("켜면 도는 동안 무기 그림을 숨기고 이펙트만 보여 줍니다.")]
        [SerializeField] private bool constantSpinHidesWeapon = true;
        [Tooltip("켜면 계속 도는 이펙트를 캐릭터 뒤에 그려 캐릭터가 가려지지 않게 합니다.")]
        [SerializeField] private bool constantSpinEffectBehindOwner = false;
        [Tooltip("계속 도는 동안의 휘두르기 소리 배율")]
        [SerializeField, Range(0f, 1f)] private float constantSpinVolume = 0.4f;
        [Tooltip("계속 도는 동안의 타격 이펙트 크기")]
        [SerializeField, Min(0.1f)] private float constantSpinHitEffectScale = 0.7f;

        [Header("고대의 칼날 유물")]
        [Tooltip("유물을 장착한 동안 번갈아 쓸 콤보 동작의 번호입니다. 비워 두면 이 무기에는 유물이 적용되지 않습니다.")]
        [SerializeField] private int[] waveStepIndices;
        [Tooltip("발사할 검기 프리팹입니다.")]
        [SerializeField] private SwordWaveProjectile wavePrefab;
        [Tooltip("첫 판정이 시작된 뒤 검기가 나가기까지의 틱 수입니다.")]
        [SerializeField, Min(0)] private int waveDelayTicks = 1;
        [Tooltip("손에서 검기가 생기는 거리(픽셀)입니다. 범위 배율이 함께 적용됩니다.")]
        [SerializeField, Min(0f)] private float waveStartDistance = 24f;
        [Tooltip("1레벨 검기의 공격력 배율입니다.")]
        [SerializeField, Min(0f)] private float waveDamageRatio = 0.7f;
        [Tooltip("유물 레벨이 1 오를 때마다 검기 피해 비율에 더하는 값입니다. 0.1이면 공격력의 10%씩 늘어납니다.")]
        [SerializeField, Min(0f)] private float waveDamagePerLevel = 0.1f;

        [Header("자세")]
        [SerializeField] private Pose idlePose;
        [Tooltip("몸 중심에서 손까지의 위치(픽셀)")]
        [SerializeField] private Vector2 handOffset = new Vector2(0f, -2f);
        [Tooltip("공격이 끝나고 원래 자세로 돌아오는 시간(초)")]
        [SerializeField, Min(0f)] private float recoverTime = 0.1f;
        [Tooltip("쌍검처럼 같은 무기를 양손에 듭니다. 두 번째 무기는 몸 뒤쪽 손에 그립니다.")]
        [SerializeField] private bool hasSecondBlade;

        [Header("소리")]
        [SerializeField] private SoundSet[] swingSounds;

        [Header("속성 이펙트")]
        [Tooltip("무기에 속성이 붙었을 때 대신 보여 줄 공격 이펙트 목록입니다. 비워 두면 기본 이펙트를 그대로 사용합니다.")]
        [SerializeField] private MeleeElementEffectData elementEffects;

        [Header("공격 속도와 범위")]
        [Tooltip("이 쿨타임일 때 원래 속도로 휘두릅니다. 쿨타임이 짧아진 만큼 동작도 빨라집니다.")]
        [SerializeField, Min(0.05f)] private float referenceCooldown = 0.3f;
        [SerializeField, Min(1f)] private float maxPace = 3f;
        [Tooltip("일반, 고급, 희귀, 영웅, 전설 순서의 기본 범위 배율입니다. 이펙트와 판정에만 적용합니다.")]
        [SerializeField] private float[] raritySizeMultipliers = { 1f, 1.08f, 1.16f, 1.25f, 1.35f };
        [Tooltip("효과 범위 증가로 커질 수 있는 최대 배율입니다. 등급별 기본 범위에 곱합니다.")]
        [SerializeField, Min(1f)] private float maxSizeMultiplier = 2f;

        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private Collider2D[] overlapBuffer = new Collider2D[32];
        private SpriteRenderer weaponRenderer;
        private SpriteRenderer secondRenderer;
        private SpriteRenderer effectRenderer;
        private SpriteRenderer ownerRenderer;
        private PlayerController playerController;
        private Transform owner;

        private Step currentStep;
        private float stepTime;
        private float pace = 1f;
        private float damageAtStart;
        private float sizeAtStart = 1f;
        private float swingAngle;
        private float swingMirror = 1f;
        private int processedTick;
        private int hitWindowCue = -1;
        private int nextStepIndex;
        private float lastStepEndTime = float.NegativeInfinity;
        private float usedDashTime = float.NegativeInfinity;

        private Pose shownPose;
        private Pose stepStartPose;
        private float recoverElapsed;
        private bool poseReady;

        private Sprite[] effectFrames;
        private Vector2 effectOffset;
        private float effectAngle;
        private float effectTime;
        private bool effectLoops;
        private float spinCarryTime;
        private float spinAngle;
        private float spinLinger;
        private float constantSpinBonus;
        private float lockedStepBonus;
        private float bladeWorldAngle;
        private bool isFlurrying;
        private int nextFlurryIndex;
        private float flurryCarryTime;
        private float flurryLinger;
        private float flurryBonus;
        private int swordWaveLevelAtStart;
        private bool swordWaveFired;
        private readonly List<StabEffect> stabEffects = new List<StabEffect>();
        private readonly List<EquipmentTrait> elementCandidates = new List<EquipmentTrait>();
        private EquipmentTrait swingElement;
        private int elementCycleIndex;

        /// <summary>연속 찌르기에서 서로 겹쳐 보이는 찌르기 이펙트 하나입니다.</summary>
        private sealed class StabEffect
        {
            public SpriteRenderer renderer;
            public Sprite[] frames;
            public Vector2 offset;
            public float angle;
            public float mirror;
            public float size;
            public float time;
        }

        // 분신이 복제한 무기는 이미지가 꺼져 있으므로 피해만 주고 그림과 소리는 내지 않습니다.
        private bool IsVisible => weaponRenderer != null && weaponRenderer.enabled;

        protected override void Awake()
        {
            base.Awake();
            weaponRenderer = GetComponent<SpriteRenderer>();
            playerController = GetComponentInParent<PlayerController>();
            owner = playerController != null ? playerController.transform : transform.root;
            if (transform.parent != null) ownerRenderer = transform.parent.GetComponentInParent<SpriteRenderer>();
            shownPose = idlePose;
            stepStartPose = idlePose;
            recoverElapsed = recoverTime;
        }

        /// <summary>선풍기 유물의 활성 레벨입니다. 장착하지 않았거나 침묵되었으면 0입니다.</summary>
        private int ConstantSpinLevel => HasPoses(constantSpinStep) && playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers.GetActiveLevel(ConstantSpinRelicId) : 0;

        /// <summary>붉은 창끈 유물의 활성 레벨입니다. 장착하지 않았거나 침묵되었으면 0입니다.</summary>
        private int LockedStepLevel => lockedStepIndex >= 0 && lockedStepIndex < comboSteps.Length &&
            HasPoses(comboSteps[lockedStepIndex]) && playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers.GetActiveLevel(LockedStepRelicId) : 0;

        /// <summary>쌍검 팔찌 유물의 활성 레벨입니다. 장착하지 않았거나 침묵되었으면 0입니다.</summary>
        private int FlurryLevel => flurrySteps != null && flurrySteps.Length > 0 &&
            playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers.GetActiveLevel(FlurryRelicId) : 0;

        /// <summary>고대의 칼날 유물의 활성 레벨입니다. 장착하지 않았거나 침묵되었으면 0입니다.</summary>
        private int SwordWaveLevel => HasValidWaveSteps() && playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers.GetActiveLevel(SwordWaveRelicId) : 0;

        private bool HasValidWaveSteps()
        {
            if (wavePrefab == null || waveStepIndices == null || waveStepIndices.Length == 0 ||
                comboSteps == null || comboSteps.Length == 0) return false;
            for (int i = 0; i < waveStepIndices.Length; i++)
            {
                int index = waveStepIndices[i];
                if (index < 0 || index >= comboSteps.Length || !HasPoses(comboSteps[index])) return false;
            }
            return true;
        }

        private bool IsConstantSpinning => currentStep != null && currentStep == constantSpinStep;

        // 한 주기가 끝나고 다음 주기가 시작되기 전의 한 프레임에도 회전을 멈추지 않습니다.
        private bool IsSpinShown => IsConstantSpinning || spinLinger > 0f;

        // 한 묶음이 끝나고 다음 묶음이 시작되기 전의 한 프레임에도 무기를 다시 보이지 않게 합니다.
        private bool IsFlurryShown => isFlurrying || flurryLinger > 0f;

        // 분신의 무기는 버튼 상태를 받지 않으므로 시작한 주기를 끝까지 돕니다.
        private bool KeepsSpinning => !IsVisible || IsAttackHeld || Time.time - LastAttackPressTime < constantSpinReleaseTime;

        // 분신의 무기는 버튼 상태를 받지 않으므로 시작한 묶음을 끝까지 찌릅니다.
        private bool KeepsFlurrying => !IsVisible || IsAttackHeld || Time.time - LastAttackPressTime < flurryReleaseTime;

        public override bool WantsAutoAttack => currentStep == null && weaponData != null && IsVisible &&
            ((KeepsSpinning && ConstantSpinLevel > 0) || (KeepsFlurrying && FlurryLevel > 0));

        // 누르는 동안 이어지는 공격과 겹치므로, 선풍기나 쌍검 팔찌를 장착한 동안에는 마나 차저의 차징 공격을 쓸 수 없습니다.
        public override bool SupportsGenericCharging => ConstantSpinLevel <= 0 && FlurryLevel <= 0;

        public override bool CanAttack()
        {
            if (weaponData == null || comboSteps == null || comboSteps.Length == 0) return false;
            // 대시 공격은 진행 중인 콤보를 끊고 바로 나옵니다.
            return currentStep == null || CanDashAttack();
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack()) return;

            if (CanDashAttack())
            {
                usedDashTime = playerController.LastDashTime;
                nextStepIndex = 0;
                BeginStep(dashStep, direction);
                return;
            }

            if (ConstantSpinLevel > 0)
            {
                BeginStep(constantSpinStep, direction);
                return;
            }

            int flurryLevel = FlurryLevel;
            if (flurryLevel > 0)
            {
                BeginFlurry(direction, flurryLevel);
                return;
            }

            int lockedStepLevel = LockedStepLevel;
            if (lockedStepLevel > 0)
            {
                nextStepIndex = 0;
                BeginStep(comboSteps[lockedStepIndex], direction);
                pace *= lockedStepSpeed;
                // 짝수 레벨에는 피해가, 3레벨부터 홀수 레벨에는 범위가 오릅니다.
                sizeAtStart *= lockedStepSize + lockedStepSizePerLevel * ((lockedStepLevel - 1) / 2);
                lockedStepBonus = lockedStepDamageBonus + lockedStepDamagePerLevel * (lockedStepLevel / 2);
                return;
            }

            int swordWaveLevel = SwordWaveLevel;
            if (swordWaveLevel > 0)
            {
                if (Time.time - lastStepEndTime > comboResetTime) nextStepIndex = 0;
                nextStepIndex %= waveStepIndices.Length;
                Step waveStep = comboSteps[waveStepIndices[nextStepIndex]];
                nextStepIndex++;
                BeginStep(waveStep, direction);
                if (currentStep != null) swordWaveLevelAtStart = swordWaveLevel;
                return;
            }

            if (Time.time - lastStepEndTime > comboResetTime) nextStepIndex = 0;
            nextStepIndex %= comboSteps.Length;
            Step step = comboSteps[nextStepIndex];
            nextStepIndex++;
            BeginStep(step, direction);
        }

        public override void AutoAttack(Vector2 direction, Vector3 targetPosition)
        {
            if (!WantsAutoAttack) return;
            if (ConstantSpinLevel > 0) BeginStep(constantSpinStep, direction);
            else BeginFlurry(direction, FlurryLevel);
        }

        private void BeginFlurry(Vector2 direction, int level)
        {
            float carryTime = flurryCarryTime;
            nextStepIndex = 0;
            nextFlurryIndex %= flurrySteps.Length;
            BeginStep(flurrySteps[nextFlurryIndex], direction);
            nextFlurryIndex++;
            isFlurrying = currentStep != null;
            stepTime = carryTime;
            flurryBonus = flurryDamagePerLevel * Mathf.Max(0, level - 1);
        }

        public override void AttackEnd() { }

        private bool CanDashAttack()
        {
            // 선풍기 유물을 장착한 동안에는 대시 공격 대신 회전만 합니다.
            return ConstantSpinLevel <= 0 && playerController != null && HasPoses(dashStep) &&
                playerController.LastDashTime > usedDashTime &&
                (playerController.IsDashing || Time.time - playerController.LastDashTime <= dashAttackWindow);
        }

        private static bool HasPoses(Step step) => step != null && step.poses != null && step.poses.Length > 0;

        private void BeginStep(Step step, Vector2 direction)
        {
            if (!HasPoses(step)) return;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;

            bool wasSpinning = IsSpinShown;
            lastAttackTime = Time.time;
            currentStep = step;
            stepTime = 0f;
            processedTick = -1;
            hitWindowCue = -1;
            hitTargets.Clear();
            stepStartPose = shownPose;
            bool constantSpin = step == constantSpinStep;
            spinLinger = 0f;
            // 이어서 도는 동안에는 이펙트를 끊지 않습니다.
            if (!constantSpin || !effectLoops) effectFrames = null;

            // 휘두르는 도중에 능력치나 조준이 바뀌어도 시작할 때의 값으로 끝까지 진행합니다.
            pace = Mathf.Clamp(referenceCooldown / Mathf.Max(0.02f, EffectiveCooldown), 0.5f, maxPace);
            damageAtStart = weaponData.damage * EffectiveDamageMultiplier;
            sizeAtStart = GetRaritySize() * Mathf.Clamp(EffectSizeMultiplier, 0.25f, maxSizeMultiplier);
            swingAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            swingMirror = direction.x < 0f ? -1f : 1f;
            swingElement = SelectSwingElement();
            if (constantSpin)
            {
                constantSpinBonus = constantSpinDamagePerLevel * Mathf.Max(0, ConstantSpinLevel - 1);
                // 조준이 바뀌어도 회전이 튀지 않도록 월드 방향을 기준으로 돕니다.
                swingAngle = 0f;
                swingMirror = 1f;
                stepTime = spinCarryTime;
                if (!wasSpinning) spinAngle = bladeWorldAngle;
            }
            else if (wasSpinning)
            {
                // 회전 중에 유물이 꺼져도 돌던 각도에서 다음 공격으로 이어지게 합니다.
                stepStartPose.angle = (bladeWorldAngle - swingAngle) * swingMirror;
            }
            spinCarryTime = 0f;
            lockedStepBonus = 0f;
            isFlurrying = false;
            flurryCarryTime = 0f;
            flurryLinger = 0f;
            flurryBonus = 0f;
            swordWaveLevelAtStart = 0;
            swordWaveFired = false;
        }

        private float GetRaritySize()
        {
            if (raritySizeMultipliers == null || raritySizeMultipliers.Length == 0) return 1f;
            int index = Mathf.Clamp((int)weaponData.rarity, 0, raritySizeMultipliers.Length - 1);
            return Mathf.Max(0.1f, raritySizeMultipliers[index]);
        }

        private EquipmentTrait SelectSwingElement()
        {
            if (elementEffects == null) return EquipmentTrait.None;

            elementCandidates.Clear();
            List<EquipmentTrait> traits = GetTraits();
            if (traits != null)
            {
                for (int i = 0; i < traits.Count; i++)
                {
                    AddElementCandidate(traits[i]);
                }
            }

            if (playerManager != null &&
                playerManager.TryGetComponent(out FrostSetBonusRuntime frostSet) &&
                frostSet.AppliesChill)
            {
                AddElementCandidate(EquipmentTrait.Ice);
            }

            if (elementCandidates.Count == 0) return EquipmentTrait.None;

            int index = elementCycleIndex % elementCandidates.Count;
            elementCycleIndex = (index + 1) % elementCandidates.Count;
            return elementCandidates[index];
        }

        private void AddElementCandidate(EquipmentTrait trait)
        {
            if (elementEffects.HasElement(trait) && !elementCandidates.Contains(trait))
            {
                elementCandidates.Add(trait);
            }
        }

        private Sprite[] ResolveEffectFrames(EffectCue cue)
        {
            Sprite[] frames = cue.GetFrames(weaponData != null ? weaponData.rarity : Rarity.Common);
            return elementEffects != null ? elementEffects.GetFrames(swingElement, frames) : frames;
        }

        private void LateUpdate()
        {
            if (currentStep != null)
            {
                AdvanceStep(Time.deltaTime * pace);
            }
            else
            {
                if (flurryLinger > 0f) flurryLinger = Mathf.Max(0f, flurryLinger - Time.deltaTime);
                if (spinLinger > 0f) spinLinger -= Time.deltaTime;
                else recoverElapsed += Time.deltaTime;
            }

            if (IsSpinShown)
                spinAngle = Mathf.Repeat(spinAngle - 360f * constantSpinTurnsPerSecond * Time.deltaTime, 360f);

            DrawWeapon();
            DrawEffect(Time.deltaTime * pace);
            DrawStabEffects(Time.deltaTime * pace);
        }

        private void AdvanceStep(float deltaTime)
        {
            int tick = Mathf.FloorToInt(stepTime / TickTime);
            int lastTick = currentStep.poses.Length - 1;
            // 프레임이 끊겨도 건너뛴 틱의 판정과 이펙트를 빠짐없이 처리합니다.
            while (processedTick < Mathf.Min(tick, lastTick))
            {
                processedTick++;
                // 버튼을 놓았으면 반 바퀴 지점에서 멈춥니다. 타격 횟수가 늘지 않도록 이 지점과 주기의 끝에서만 확인합니다.
                if (IsConstantSpinning && processedTick == currentStep.poses.Length / 2 && !KeepsSpinning)
                {
                    spinCarryTime = 0f;
                    spinLinger = 0f;
                    EndStep();
                    return;
                }
                if (isFlurrying && processedTick > 0 && processedTick % flurryTicksPerStab == 0)
                {
                    // 공격을 멈췄으면 지금 찌르기까지만 하고 끝냅니다.
                    if (!KeepsFlurrying)
                    {
                        flurryLinger = 0f;
                        EndStep();
                        return;
                    }
                    AimNextStab();
                }
                ProcessTick(processedTick);
                if (currentStep == null) return; // 타격 이벤트로 무기가 꺼진 경우
            }

            if (tick > lastTick)
            {
                if (IsConstantSpinning)
                {
                    // 남은 시간을 다음 주기로 넘겨 타격 간격을 일정하게 유지합니다.
                    bool keepsSpinning = KeepsSpinning;
                    float length = currentStep.poses.Length * TickTime;
                    spinCarryTime = keepsSpinning ? Mathf.Min(stepTime - length + deltaTime, length * 0.5f) : 0f;
                    spinLinger = keepsSpinning ? SpinLingerTime : 0f;
                }
                else
                {
                    shownPose = currentStep.poses[lastTick];
                    spinCarryTime = 0f;
                    // 남은 시간을 다음 묶음으로 넘겨 찌르는 간격을 일정하게 유지합니다.
                    if (isFlurrying && KeepsFlurrying)
                    {
                        flurryCarryTime = Mathf.Min(stepTime - currentStep.poses.Length * TickTime + deltaTime,
                            flurryTicksPerStab * TickTime);
                        flurryLinger = FlurryLingerTime;
                    }
                    else
                    {
                        flurryLinger = 0f;
                    }
                }
                EndStep();
                return;
            }

            stepTime += deltaTime;
        }

        /// <summary>연속으로 찌르는 동안 조준을 따라가도록 찌르기마다 방향을 다시 정합니다.</summary>
        private void AimNextStab()
        {
            Transform aimPoint = transform.parent;
            if (aimPoint == null) return;
            swingAngle = aimPoint.eulerAngles.z;
            swingMirror = aimPoint.localScale.y < 0f ? -1f : 1f;
        }

        private void EndStep()
        {
            stepStartPose = shownPose;
            currentStep = null;
            isFlurrying = false;
            recoverElapsed = 0f;
            lastStepEndTime = Time.time;
        }

        private void ProcessTick(int tick)
        {
            Step step = currentStep;
            if (step.effects != null)
                foreach (EffectCue cue in step.effects)
                    if (cue.tick == tick) StartEffect(cue);

            if (step.sounds != null && IsVisible)
                foreach (SoundCue cue in step.sounds)
                    if (cue.tick == tick) PlaySwingSound(cue.set);

            if (step.hits != null)
            {
                for (int i = 0; i < step.hits.Length; i++)
                {
                    HitCue hit = step.hits[i];
                    if (tick < hit.tick || tick >= hit.tick + Mathf.Max(1, hit.activeTicks)) continue;
                    if (i < hitWindowCue) continue;
                    if (i > hitWindowCue)
                    {
                        // 다음 판정이 시작되면 같은 적을 다시 맞힐 수 있습니다.
                        hitWindowCue = i;
                        hitTargets.Clear();
                    }
                    DealHit(hit);
                    if (currentStep != step) return;
                }
            }

            if (swordWaveLevelAtStart > 0 && !swordWaveFired && step.hits != null && step.hits.Length > 0)
            {
                int waveTick = Mathf.Clamp(step.hits[0].tick + Mathf.Max(0, waveDelayTicks), 0, step.poses.Length - 1);
                if (tick == waveTick) FireSwordWave();
            }
        }

        private void FireSwordWave()
        {
            swordWaveFired = true;
            if (wavePrefab == null) return;

            int level = swordWaveLevelAtStart;
            Vector2 direction = Quaternion.Euler(0f, 0f, swingAngle) * Vector2.right;
            Vector2 spawnPosition = HandPosition + direction * (waveStartDistance / PixelsPerUnit * sizeAtStart);
            Vector3 worldPosition = new Vector3(spawnPosition.x, spawnPosition.y, owner != null ? owner.position.z : transform.position.z);
            Quaternion rotation = Quaternion.Euler(0f, 0f, swingAngle);

            GameObject instance = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance.SpawnFromPool(wavePrefab.gameObject, worldPosition, rotation)
                : Instantiate(wavePrefab.gameObject, worldPosition, rotation);
            if (instance == null || !instance.TryGetComponent(out SwordWaveProjectile wave)) return;

            float waveDamage = damageAtStart * (waveDamageRatio + waveDamagePerLevel * Mathf.Max(0, level - 1));
            wave.Launch(this, HandPosition, direction, waveDamage, sizeAtStart, weaponRenderer, elementEffects, swingElement);
        }

        private void DealHit(HitCue hit)
        {
            Vector2 origin = HandPosition;
            float range = hit.range / PixelsPerUnit * sizeAtStart;
            int count;
            do
            {
                count = hit.shape == HitShape.Line
                    ? OverlapLine(hit, origin, range)
                    : Physics2D.OverlapCircleNonAlloc(origin, range, overlapBuffer);
                if (count < overlapBuffer.Length) break;
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            for (int i = 0; i < count; i++)
            {
                Collider2D target = overlapBuffer[i];
                // 앞선 타격으로 파괴되거나 꺼진 대상은 건너뜁니다.
                if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
                if (hit.shape == HitShape.Arc && !IsInsideArc(hit, origin, target)) continue;
                TryHit(target, origin, damageAtStart * (hit.damageRatio + lockedStepBonus + flurryBonus + (IsConstantSpinning ? constantSpinBonus : 0f)));
            }
            Array.Clear(overlapBuffer, 0, count);
        }

        private int OverlapLine(HitCue hit, Vector2 origin, float range)
        {
            float start = hit.lineStart / PixelsPerUnit * sizeAtStart;
            float width = hit.lineWidth / PixelsPerUnit * sizeAtStart;
            Vector2 forward = Quaternion.Euler(0f, 0f, swingAngle) * Vector2.right;
            Vector2 center = origin + forward * ((start + range) * 0.5f);
            return Physics2D.OverlapBoxNonAlloc(center, new Vector2(Mathf.Max(0.01f, range - start), width),
                swingAngle, overlapBuffer);
        }

        private bool IsInsideArc(HitCue hit, Vector2 origin, Collider2D target)
        {
            if (hit.arcAngle >= 359f || target.OverlapPoint(origin)) return true;
            Bounds bounds = target.bounds;
            Vector2 toTarget = (Vector2)bounds.center - origin;
            float distance = toTarget.magnitude;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.y);
            if (distance <= radius) return true;
            // 몸이 부채꼴에 걸치기만 해도 맞도록 대상의 두께만큼 각도를 넓힙니다.
            float margin = Mathf.Asin(Mathf.Clamp01(radius / distance)) * Mathf.Rad2Deg;
            float center = swingAngle + hit.arcCenter * swingMirror;
            float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(center, angle)) <= hit.arcAngle * 0.5f + margin;
        }

        private void TryHit(Collider2D collision, Vector2 origin, float damage)
        {
            if (!MeleeHitFilter.TryGetTarget(collision, out IDamageable target, out DestructibleObstacle obstacle) ||
                hitTargets.Contains(target)) return;

            // 마지막 타격으로 충돌체가 꺼지기 전에 맞은 위치를 구합니다.
            Vector2 hitPoint = collision.ClosestPoint(origin);
            if (MeleeHitFilter.IsBehindWall(origin, hitPoint, collision)) return;
            hitTargets.Add(target);
            Vector2 effectPoint = Vector2.Lerp(hitPoint, collision.bounds.center, 0.5f);

            if (obstacle != null)
            {
                obstacle.RegisterHit();
            }
            else
            {
                DealAttackDamage(target, damage, hitPoint);
                ApplyStatusEffects(target);
            }

            if (weaponData != null && weaponData.hitEffectPrefab != null)
            {
                bool alignHitEffect = weaponData.hitEffectPrefab.TryGetComponent(out PooledVFXAnimationEvent directionalEffect) &&
                    directionalEffect.UseUprightTravelDirection;
                // PlayHitEffect는 입사 반대 방향을 받아 내부에서 부호를 뒤집어 진행 방향에 맞춥니다.
                Vector2 hitDirection = alignHitEffect
                    ? -(Vector2)(Quaternion.Euler(0f, 0f, swingAngle) * Vector2.right)
                    : hitPoint - origin;
                WeaponVFXHelper.PlayHitEffect(weaponData.hitEffectPrefab, effectPoint,
                    direction: hitDirection,
                    alignToDirection: alignHitEffect,
                    fixedScale: IsConstantSpinning ? constantSpinHitEffectScale : isFlurrying ? flurryHitEffectScale : 1f);
            }
        }

        private void PlaySwingSound(int set)
        {
            if (swingSounds == null || set < 0 || set >= swingSounds.Length) return;
            AudioClip[] clips = swingSounds[set].clips;
            if (clips == null || clips.Length == 0) return;
            float volume = swingSounds[set].volume * (IsConstantSpinning ? constantSpinVolume : isFlurrying ? flurryVolume : 1f);
            PlayWeaponSound(clips[UnityEngine.Random.Range(0, clips.Length)], volume);
        }

        private void DrawWeapon()
        {
            bool hideWeapon = (constantSpinHidesWeapon && IsSpinShown) || (flurryHidesWeapon && IsFlurryShown);
            if (weaponRenderer != null) weaponRenderer.forceRenderingOff = hideWeapon;
            if (secondRenderer != null) secondRenderer.forceRenderingOff = hideWeapon;
            if (!IsVisible)
            {
                if (secondRenderer != null) secondRenderer.enabled = false;
                return;
            }

            // 공격 중에는 시작할 때의 방향을 유지하고, 평소에는 조준을 따라갑니다.
            float aim = swingAngle;
            float mirror = swingMirror;
            if (IsSpinShown)
            {
                // 틱마다 끊어 돌리면 무기가 두 개로 겹쳐 보이므로 매 프레임 조금씩 돌립니다.
                Pose spin = constantSpinStep.poses[0];
                shownPose.angle = spinAngle;
                shownPose.flip = spin.flip;
                shownPose.reach = Mathf.MoveTowards(shownPose.reach, spin.reach, 200f * Time.deltaTime);
                shownPose.grip = Mathf.MoveTowards(shownPose.grip, spin.grip, 200f * Time.deltaTime);
                stepStartPose = shownPose;
            }
            else if (currentStep != null)
            {
                int tick = Mathf.Clamp(processedTick, 0, currentStep.poses.Length - 1);
                Pose from = tick > 0 ? currentStep.poses[tick - 1] : stepStartPose;
                float progress = Mathf.Clamp01((stepTime / TickTime - tick) * 2f);
                shownPose = Blend(from, currentStep.poses[tick], progress, tick == 0);
            }
            else
            {
                float progress = recoverTime > 0f ? Mathf.Clamp01(recoverElapsed / recoverTime) : 1f;
                shownPose = Blend(stepStartPose, idlePose, progress, true);
                Transform aimPoint = transform.parent;
                if (aimPoint != null)
                {
                    mirror = aimPoint.localScale.y < 0f ? -1f : 1f;
                    aim = progress >= 1f || recoverTime <= 0f
                        ? aimPoint.eulerAngles.z
                        : Mathf.LerpAngle(swingAngle, aimPoint.eulerAngles.z, progress);
                }
            }

            bladeWorldAngle = aim + shownPose.angle * mirror;
            PlaceBlade(transform, weaponRenderer.sprite, aim, mirror,
                shownPose.angle, shownPose.reach, shownPose.flip, shownPose.grip);
            if (hasSecondBlade) DrawSecondBlade(aim, mirror);
        }

        private static Pose Blend(Pose from, Pose to, float progress, bool shortestAngle)
        {
            Pose pose = to;
            // 연속 회전은 정해진 방향으로 돌리고, 동작 사이에서는 가까운 쪽으로 이어 줍니다.
            pose.angle = shortestAngle ? Mathf.LerpAngle(from.angle, to.angle, progress) : Mathf.Lerp(from.angle, to.angle, progress);
            pose.secondAngle = shortestAngle
                ? Mathf.LerpAngle(from.secondAngle, to.secondAngle, progress)
                : Mathf.Lerp(from.secondAngle, to.secondAngle, progress);
            pose.reach = Mathf.Lerp(from.reach, to.reach, progress);
            pose.secondReach = Mathf.Lerp(from.secondReach, to.secondReach, progress);
            pose.grip = Mathf.Lerp(from.grip, to.grip, progress);
            return pose;
        }

        private Vector2 HandPosition =>
            (Vector2)(owner != null ? owner.position : transform.position) + handOffset / PixelsPerUnit;

        /// <summary>손잡이를 축으로 회전한 위치에 무기를 놓습니다. 부모의 좌우 반전은 상쇄합니다.</summary>
        private void PlaceBlade(Transform blade, Sprite sprite, float aim, float mirror,
            float angle, float reach, bool flip, float grip)
        {
            float scale = weaponData != null && weaponData.visualScale > 0f ? weaponData.visualScale : 1f;
            float halfWidth = sprite != null ? sprite.rect.width * 0.5f : 32f;
            float worldAngle = aim + angle * mirror;
            Vector2 forward = Quaternion.Euler(0f, 0f, worldAngle) * Vector2.right;
            Vector2 aimForward = Quaternion.Euler(0f, 0f, aim) * Vector2.right;
            Vector2 position = HandPosition + aimForward * (reach / PixelsPerUnit) +
                forward * ((halfWidth - grip) * scale / PixelsPerUnit);
            Place(blade, position, worldAngle, scale, mirror * (flip ? -1f : 1f));
        }

        private void Place(Transform item, Vector2 position, float worldAngle, float scale, float vertical)
        {
            Transform parent = item.parent;
            float parentAngle = parent != null ? parent.eulerAngles.z : 0f;
            float parentMirror = parent != null && parent.localScale.y < 0f ? -1f : 1f;
            item.position = new Vector3(position.x, position.y, owner != null ? owner.position.z : item.position.z);
            item.localRotation = Quaternion.Euler(0f, 0f, (worldAngle - parentAngle) * parentMirror);
            item.localScale = new Vector3(scale, scale * vertical * parentMirror, 1f);
        }

        private void DrawSecondBlade(float aim, float mirror)
        {
            if (secondRenderer == null) secondRenderer = CreateRenderer("SecondBlade");
            secondRenderer.enabled = true;
            secondRenderer.forceRenderingOff = weaponRenderer.forceRenderingOff;
            secondRenderer.sprite = weaponRenderer.sprite;
            secondRenderer.color = weaponRenderer.color;
            secondRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            // 앞을 볼 때는 두 번째 검을 몸 뒤쪽 손에, 위를 볼 때는 첫 번째 검과 함께 몸 뒤에 둡니다.
            int order = weaponRenderer.sortingOrder - 1;
            if (ownerRenderer != null) order = Mathf.Min(order, ownerRenderer.sortingOrder - 1);
            secondRenderer.sortingOrder = order;
            PlaceBlade(secondRenderer.transform, secondRenderer.sprite, aim, mirror,
                shownPose.secondAngle, shownPose.secondReach, shownPose.secondFlip, shownPose.grip);
        }

        private void StartEffect(EffectCue cue)
        {
            if (!IsVisible) return;
            if (isFlurrying)
            {
                StartStabEffect(cue);
                return;
            }
            bool keepLoop = IsConstantSpinning && effectLoops && effectFrames != null;
            effectLoops = IsConstantSpinning;
            effectFrames = ResolveEffectFrames(cue);
            if (keepLoop) return;
            effectOffset = cue.offset;
            effectAngle = cue.angle;
            effectTime = 0f;
        }

        private void DrawEffect(float deltaTime)
        {
            int frame = Mathf.FloorToInt(effectTime / TickTime);
            if (effectLoops)
            {
                // 마지막 그림이 첫 그림으로 이어지도록 그려져 있어 그대로 되풀이합니다.
                int length = effectFrames != null ? Mathf.Max(1, effectFrames.Length) : 1;
                frame = Mathf.FloorToInt(effectTime * constantSpinEffectFps) % length;
                // 회전이 멈추면 바로 끕니다.
                if (!IsSpinShown) effectFrames = null;
            }
            if (effectFrames == null || frame >= effectFrames.Length || !IsVisible)
            {
                effectFrames = null;
                effectLoops = false;
                if (effectRenderer != null) effectRenderer.enabled = false;
                return;
            }

            if (effectRenderer == null) effectRenderer = CreateRenderer("SwingEffect");
            effectRenderer.enabled = true;
            effectRenderer.sprite = effectFrames[frame];
            effectRenderer.color = new Color(1f, 1f, 1f, effectLoops ? constantSpinEffectAlpha : 1f);
            effectRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            effectRenderer.sortingOrder = (ownerRenderer != null
                ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                : weaponRenderer.sortingOrder) + 2;
            if (effectLoops && constantSpinEffectBehindOwner && ownerRenderer != null)
                effectRenderer.sortingOrder = ownerRenderer.sortingOrder - 1;

            Vector2 offset = new Vector2(effectOffset.x, effectOffset.y * swingMirror) * (sizeAtStart / PixelsPerUnit);
            Vector2 position = HandPosition + (Vector2)(Quaternion.Euler(0f, 0f, swingAngle) * offset);
            Place(effectRenderer.transform, position, swingAngle + effectAngle * swingMirror, sizeAtStart, swingMirror);
            effectTime += deltaTime;
        }

        /// <summary>앞선 찌르기의 잔상이 끊기지 않도록 찌르기마다 이펙트를 따로 재생합니다.</summary>
        private void StartStabEffect(EffectCue cue)
        {
            StabEffect stab = null;
            foreach (StabEffect item in stabEffects)
            {
                if (item.frames != null) continue;
                stab = item;
                break;
            }
            if (stab == null)
            {
                stab = new StabEffect { renderer = CreateRenderer("StabEffect") };
                stabEffects.Add(stab);
            }
            stab.frames = ResolveEffectFrames(cue);
            stab.mirror = swingMirror;
            stab.size = sizeAtStart;
            stab.angle = swingAngle + cue.angle * swingMirror;
            stab.offset = Quaternion.Euler(0f, 0f, swingAngle) *
                (new Vector2(cue.offset.x, cue.offset.y * swingMirror) * (sizeAtStart / PixelsPerUnit));
            stab.time = 0f;
        }

        private void DrawStabEffects(float deltaTime)
        {
            foreach (StabEffect stab in stabEffects)
            {
                if (stab.frames == null) continue;
                int frame = Mathf.FloorToInt(stab.time / TickTime);
                if (frame >= stab.frames.Length || !IsVisible)
                {
                    stab.frames = null;
                    stab.renderer.enabled = false;
                    continue;
                }

                stab.renderer.enabled = true;
                stab.renderer.sprite = stab.frames[frame];
                stab.renderer.sortingLayerID = weaponRenderer.sortingLayerID;
                stab.renderer.sortingOrder = (ownerRenderer != null
                    ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                    : weaponRenderer.sortingOrder) + 2;
                Place(stab.renderer.transform, HandPosition + stab.offset, stab.angle, stab.size, stab.mirror);
                stab.time += deltaTime;
            }
        }

        private SpriteRenderer CreateRenderer(string objectName)
        {
            // 무기 자세와 크기에 영향을 받지 않도록 무기 옆에 별도 오브젝트로 그립니다.
            var item = new GameObject(objectName);
            item.layer = gameObject.layer;
            item.transform.SetParent(transform.parent, false);
            SpriteRenderer itemRenderer = item.AddComponent<SpriteRenderer>();
            itemRenderer.sharedMaterial = weaponRenderer.sharedMaterial;
            return itemRenderer;
        }

        private void OnDisable()
        {
            currentStep = null;
            isFlurrying = false;
            flurryCarryTime = 0f;
            flurryLinger = 0f;
            swordWaveLevelAtStart = 0;
            swordWaveFired = false;
            effectFrames = null;
            effectLoops = false;
            swingElement = EquipmentTrait.None;
            spinCarryTime = 0f;
            spinLinger = 0f;
            if (weaponRenderer != null) weaponRenderer.forceRenderingOff = false;
            hitTargets.Clear();
            shownPose = idlePose;
            stepStartPose = idlePose;
            recoverElapsed = recoverTime;
            if (secondRenderer != null)
            {
                secondRenderer.enabled = false;
                secondRenderer.forceRenderingOff = false;
            }
            if (effectRenderer != null) effectRenderer.enabled = false;
            foreach (StabEffect stab in stabEffects)
            {
                stab.frames = null;
                if (stab.renderer != null) stab.renderer.enabled = false;
            }
        }

        private void OnDestroy()
        {
            foreach (StabEffect stab in stabEffects)
                if (stab.renderer != null) Destroy(stab.renderer.gameObject);
            if (secondRenderer != null) Destroy(secondRenderer.gameObject);
            if (effectRenderer != null) Destroy(effectRenderer.gameObject);
        }
    }
}

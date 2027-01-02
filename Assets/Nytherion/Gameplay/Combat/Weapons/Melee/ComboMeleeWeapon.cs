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
    /// 창, 봉, 쌍검, 대검, 채찍, 카타나, 건틀릿이 함께 쓰는 근접 콤보 무기입니다.
    /// 동작은 틱(1/30초) 단위의 자세 목록이며, 이펙트와 피해 판정도 같은 틱에 맞춰 나옵니다.
    /// 등급이 높거나 효과 범위가 커지면 이펙트와 판정만 커지고 무기 이미지는 그대로 유지합니다.
    /// </summary>
    [DefaultExecutionOrder(900)] // 조준 회전이 끝난 뒤, 무기 정렬(1000)보다 먼저 자세를 정합니다.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed partial class ComboMeleeWeapon : WeaponBase
    {
        private const float PixelsPerUnit = 32f;
        private const float TickTime = 1f / 30f;
        private const string ConstantSpinRelicId = "BrokenFan";
        private const float SpinLingerTime = 0.05f;
        private const string LockedStepRelicId = "SpearSash";
        private const string FlurryRelicId = "FlurryBracelet";
        private const float FlurryLingerTime = 0.05f;
        private const string SwordWaveRelicId = "AncientBlade";
        private const string ReplacementRelicId = "TatamiRoll";
        private const string TipDamageRelicId = "IronWeight";
        private const float AfterimageDelay = 0.2f;
        private const float AfterimageFrameTicks = 2f;
        private static readonly Color32[] AfterimageTintPalette =
        {
            new Color32(143, 150, 255, 215),
            new Color32(118, 120, 235, 190),
            new Color32(96, 92, 205, 160),
            new Color32(78, 72, 170, 125),
            new Color32(66, 60, 140, 90)
        };
        // 45도까지는 바닥 선을 당기지 않고, 67.5도 이상 위로 찍을 때만 상하를 뒤집습니다.
        private const float GroundPullStartSin = 0.7072f;
        private const float GroundUpwardFlipSin = 0.9238f;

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
            [Tooltip("조준 방향의 왼쪽으로 손을 옮기는 거리(픽셀)입니다. 왼쪽을 볼 때는 위아래가 뒤집힙니다.")]
            public float side;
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
            [Tooltip("쇠추 유물을 장착했을 때 쓰는 일반, 고급, 희귀 등급의 프레임입니다. 비워 두면 기본 프레임을 씁니다.")]
            public Sprite[] tipRelicFrames;
            public Sprite[] tipRelicEpicFrames;
            public Sprite[] tipRelicLegendaryFrames;
            [Tooltip("바닥 충격파입니다. 조준 방향으로 돌리지 않고 별도 렌더러에서 수평으로 그립니다.")]
            public bool ground;
            [Tooltip("그림 안 충격파 중심의 가로 위치(픽셀, 피벗 기준)입니다. 이 거리만큼 조준 방향으로 떨어진 곳에 중심을 둡니다.")]
            public float groundCenter;
            [Tooltip("위아래로 찍을 때 바닥 선을 무기 끝에 붙이기 위해 손 쪽으로 당기는 최대 거리(픽셀)입니다.")]
            public float groundPull;
            [Tooltip("다음 동작이 시작돼도 끝까지 재생합니다.")]
            public bool keepPlaying;
            [Tooltip("캐릭터 뒤에 그립니다. 끝까지 재생하는 이펙트에만 적용합니다.")]
            public bool behindOwner;
            [Tooltip("동작 중인 무기 본체보다 위에 그립니다. 끝까지 재생하는 이펙트에만 적용합니다.")]
            public bool aboveWeapon;
            [Tooltip("겹치는 이펙트의 앞뒤를 정할 때 그리는 순서에 더하는 값입니다. 끝까지 재생하는 이펙트에만 적용합니다.")]
            public int orderOffset;
            [Tooltip("앞으로 나아가는 이펙트의 앞 끝이 첫 틱에 있는 거리(픽셀)")]
            [Min(0f)] public float travelStart;
            [Tooltip("앞 끝이 한 틱에 나아가는 거리(픽셀)입니다. 0보다 크면 벽에 닿을 때 사라집니다.")]
            [Min(0f)] public float travelSpeed;
            [Tooltip("일반~전설 순서의 등급별 프레임입니다. 채우면 위의 세 묶음 대신 씁니다.")]
            public BodyFrameSet[] rarityFrames;

            public Sprite[] GetTipRelicFrames(Rarity rarity)
            {
                if (rarity >= Rarity.Legendary && tipRelicLegendaryFrames != null && tipRelicLegendaryFrames.Length > 0) return tipRelicLegendaryFrames;
                if (rarity >= Rarity.Epic && tipRelicEpicFrames != null && tipRelicEpicFrames.Length > 0) return tipRelicEpicFrames;
                return tipRelicFrames != null && tipRelicFrames.Length > 0 ? tipRelicFrames : null;
            }

            public Sprite[] GetFrames(Rarity rarity) => GetFrames(rarity, false);

            public Sprite[] GetFrames(Rarity rarity, bool useTipRelicFrames)
            {
                if (useTipRelicFrames)
                {
                    Sprite[] tipFrames = GetTipRelicFrames(rarity);
                    if (tipFrames != null) return tipFrames;
                }
                if (rarityFrames != null && rarityFrames.Length > 0)
                {
                    int index = Mathf.Clamp((int)rarity, 0, rarityFrames.Length - 1);
                    BodyFrameSet set = rarityFrames[index];
                    if (set != null && set.frames != null && set.frames.Length > 0) return set.frames;
                }
                if (rarity >= Rarity.Legendary && legendaryFrames != null && legendaryFrames.Length > 0) return legendaryFrames;
                if (rarity >= Rarity.Epic && epicFrames != null && epicFrames.Length > 0) return epicFrames;
                return frames;
            }
        }

        public enum HitShape { Arc, Line }

        public enum RestStyle
        {
            AimBehind = 0,
            Shoulder = 1,
            Legacy = 2
        }

        private const float AimBehindReachBonus = 5f;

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
            [Tooltip("부채꼴(Arc) 판정의 원 중심을 조준 방향으로 옮기는 거리(픽셀)입니다.")]
            public float forwardOffset;
            [Tooltip("부채꼴의 중심 각도")]
            public float arcCenter;
            [Tooltip("부채꼴의 전체 각도")]
            [Range(1f, 360f)] public float arcAngle = 180f;
            [Tooltip("찌르기 판정의 전체 폭(픽셀)")]
            [Min(1f)] public float lineWidth = 16f;
            [Tooltip("찌르기 판정이 시작되는 위치(픽셀). 음수면 등 뒤까지 닿습니다.")]
            public float lineStart = -8f;
            [Tooltip("전용 차징 공격의 레이저를 따라 벽이나 카메라 끝까지 닿습니다. 거리(range) 대신 레이저 머리의 위치를 씁니다.")]
            public bool followsBeam;
            [Tooltip("반대로 휘두르는 동작에서 타격 이펙트를 조준축 기준으로 뒤집습니다.")]
            public bool reverseHitEffect;
            [Tooltip("이 타격에만 쓸 타격 이펙트입니다. 비워 두면 무기의 기본 타격 이펙트를 씁니다.")]
            public GameObject hitEffectPrefab;
            [Tooltip("이 타격의 타격 이펙트에 보여 줄 그림입니다. 한 틱에 한 장이며, 무기에 속성이 붙으면 속성 그림으로 바뀝니다. 비워 두면 프리팹의 원래 그림을 씁니다.")]
            public Sprite[] hitEffectFrames;
            [Tooltip("일반~전설 순서의 등급별 타격 이펙트 프레임입니다. 채우면 위의 기본 타격 프레임 대신 씁니다.")]
            public BodyFrameSet[] hitEffectRarityFrames;
            [Tooltip("끝부분 판정에 쓰는 타원의 중심(픽셀, 손 기준 조준 방향이 +x)")]
            public Vector2 tipCenter;
            [Tooltip("끝부분 판정에 쓰는 타원의 가로·세로 반지름(픽셀)입니다. 0이면 끝부분 추가 피해가 없습니다.")]
            public Vector2 tipRadii;
            [Tooltip("타원의 중심을 0, 가장자리를 1로 볼 때 끝부분이 시작되는 위치입니다.")]
            [Range(0f, 1f)] public float tipStart = 0.75f;
            [Tooltip("끝부분에 맞은 적에게 더하는 피해 비율입니다. 0이면 끝부분 기본 추가 피해가 없습니다.")]
            [Min(0f)] public float tipDamageBonus = 0f;
            [Tooltip("끝부분에 맞았을 때 기본 타격 이펙트 대신 보여 줄 이펙트입니다.")]
            public GameObject tipHitEffectPrefab;
            [Tooltip("일반~전설 순서의 끝부분 타격 이펙트 프레임입니다.")]
            public BodyFrameSet[] tipHitEffectRarityFrames;

            /// <summary>손 기준 위치가 색이 바뀌는 끝부분 구간에 있는지 확인합니다.</summary>
            public bool IsTip(Vector2 fromHand, float aimAngle, float mirror, float size)
            {
                if (tipRadii.x <= 0f || tipRadii.y <= 0f || size <= 0f) return false;
                Vector2 local = Quaternion.Euler(0f, 0f, -aimAngle) * fromHand;
                local *= PixelsPerUnit / size;
                local.y *= mirror;
                float x = (local.x - tipCenter.x) / tipRadii.x;
                float y = (local.y - tipCenter.y) / tipRadii.y;
                return x * x + y * y >= tipStart * tipStart;
            }

            public Sprite[] GetTipHitEffectFrames(Rarity rarity)
            {
                if (tipHitEffectRarityFrames == null || tipHitEffectRarityFrames.Length == 0) return null;
                BodyFrameSet set = tipHitEffectRarityFrames[Mathf.Clamp((int)rarity, 0, tipHitEffectRarityFrames.Length - 1)];
                return set != null && set.frames != null && set.frames.Length > 0 ? set.frames : null;
            }

            public Sprite[] GetHitEffectFrames(Rarity rarity)
            {
                if (hitEffectRarityFrames != null && hitEffectRarityFrames.Length > 0)
                {
                    int index = Mathf.Clamp((int)rarity, 0, hitEffectRarityFrames.Length - 1);
                    BodyFrameSet set = hitEffectRarityFrames[index];
                    if (set != null && set.frames != null && set.frames.Length > 0) return set.frames;
                }
                return hitEffectFrames != null && hitEffectFrames.Length > 0 ? hitEffectFrames : null;
            }
        }

        [Serializable]
        public sealed class BodyFrameSet
        {
            public Sprite[] frames;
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
            [Tooltip("일반~전설 순서로 틱마다 보여 줄 무기 본체 그림입니다. 비워 두면 기본 무기 그림을 회전해 그립니다.")]
            public BodyFrameSet[] bodyFrames;
            [Tooltip("콤보를 이 동작에서 멈췄을 때 원래 모양으로 되감는 그림입니다. 일반~전설 순서입니다.")]
            public BodyFrameSet[] rewindFrames;
            [Tooltip("이 틱 동안 본체 크기를 1에서 범위 배율까지 키웁니다. 0이면 처음부터 범위 배율을 씁니다.")]
            [Min(0)] public int bodyGrowTicks;
            [Tooltip("동작의 마지막 이 틱 동안 본체 크기를 범위 배율에서 1로 줄입니다. 0이면 줄이지 않습니다.")]
            [Min(0)] public int bodyShrinkTicks;
            [Tooltip("본체 그림을 무기 자세의 각도와 위치에 맞춰 그립니다. 범위 배율로 커지지 않습니다.")]
            public bool bodyFollowsPose;
            [Tooltip("일반~전설 순서로 자세의 옆 위치와 이펙트의 세로 위치에 곱하는 값입니다. 비워 두면 1입니다.")]
            public float[] raritySideScale;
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
        [Tooltip("계속 도는 동안 쓸 타격 이펙트입니다. 비우면 무기 기본 타격 이펙트를 씁니다.")]
        [SerializeField] private GameObject constantSpinHitEffectPrefab;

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

        [Header("동작을 바꾸는 유물")]
        [Tooltip("유물을 장착한 동안 다른 동작으로 바꿀 콤보 번호입니다. 0이 첫 번째이고, -1이면 이 무기에는 적용되지 않습니다.")]
        [SerializeField, Min(-1)] private int replacedStepIndex = -1;
        [Tooltip("원래 콤보 동작 대신 나가는 동작입니다.")]
        [SerializeField] private Step replacementStep;
        [Tooltip("유물 레벨이 1 오를 때마다 타격당 피해 비율에 더하는 값입니다.")]
        [SerializeField, Min(0f)] private float replacementDamagePerLevel = 0.05f;

        [Header("끝부분 피해 유물")]
        [Tooltip("쇠추 유물 1레벨일 때 끝부분 추가 피해 비율에 더하는 값입니다. 1.0이면 100%p 늘어납니다.")]
        [SerializeField, Min(0f)] private float tipRelicDamageBonus = 1f;
        [Tooltip("유물 레벨이 1 오를 때마다 끝부분 추가 피해 비율에 더하는 값입니다. 0.1이면 10%p씩 늘어납니다.")]
        [SerializeField, Min(0f)] private float tipRelicDamagePerLevel = 0.1f;

        [Header("자세")]
        [SerializeField] private Pose idlePose;
        [Tooltip("몸 중심에서 손까지의 위치(픽셀)")]
        [SerializeField] private Vector2 handOffset = new Vector2(0f, -2f);
        [Tooltip("공격이 끝나고 원래 자세로 돌아오는 시간(초)")]
        [SerializeField, Min(0f)] private float recoverTime = 0.1f;
        [Tooltip("쌍검처럼 같은 무기를 양손에 듭니다. 두 번째 무기는 몸 뒤쪽 손에 그립니다.")]
        [SerializeField] private bool hasSecondBlade;
        [Tooltip("공격하는 동안 무기 그림과 뻗는 거리를 범위 배율만큼 키웁니다. 무기가 직접 날아가 때리는 경우에 씁니다.")]
        [SerializeField] private bool scaleWithRange;
        [Tooltip("공격하지 않을 때 위아래로 떠다니는 폭(픽셀)입니다. 0이면 움직이지 않습니다.")]
        [SerializeField, Min(0f)] private float idleFloat;

        [Header("쉬는 자세")]
        [SerializeField] private RestStyle restStyle = RestStyle.AimBehind;
        [Tooltip("오른쪽을 볼 때 쉬는 자세의 무기 각도(0=오른쪽, 90=위, 반시계)")]
        [SerializeField] private float restAngle = 150f;
        [Tooltip("보이는 픽셀의 손잡이 끝(왼쪽 끝)에서 어깨 기준점까지의 거리(1/32유닛)")]
        [SerializeField] private float restHandleDistance = 12f;
        [Tooltip("오른쪽을 볼 때 플레이어 중심 기준 어깨 기준점 위치(1/32유닛)")]
        [SerializeField] private Vector2 restPosition = new Vector2(11f, 1f);
        [Tooltip("스프라이트 내 보이는 픽셀의 왼쪽 끝 X(픽셀)")]
        [SerializeField] private float restVisibleLeftPx = 0f;
        [Tooltip("스프라이트 피벗 대비 보이는 픽셀 세로 중심 오프셋(픽셀, 위쪽이 +)")]
        [SerializeField] private float restVisibleCenterYOffsetPx = 0f;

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
        [Tooltip("무기 전체의 이펙트와 판정에 일관되게 곱하는 기본 크기 배율입니다.")]
        [SerializeField, Min(0.1f)] private float baseAttackSizeMultiplier = 1f;
        [Tooltip("효과 범위 증가로 커질 수 있는 최대 배율입니다. 등급별 기본 범위에 곱합니다.")]
        [SerializeField, Min(1f)] private float maxSizeMultiplier = 2f;

        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private Collider2D[] overlapBuffer = new Collider2D[32];
        private SpriteRenderer weaponRenderer;
        private SpriteRenderer secondRenderer;
        private SpriteRenderer bodyRenderer;
        private SpriteRenderer effectRenderer;
        private SpriteRenderer groundRenderer;
        private SpriteRenderer ownerRenderer;
        private PlayerController playerController;
        private PlayerEightDirectionSprite ownerEightDirectionSprite;
        private Transform owner;

        private Step currentStep;
        private Step lastEndedStep;
        private float stepTime;
        private float pace = 1f;
        private float damageAtStart;
        private float sizeAtStart = 1f;
        private int fullChargeAttackIdAtStart;
        private float swingAngle;
        private float swingMirror = 1f;
        private int processedTick;
        private int hitWindowCue = -1;
        private int nextStepIndex;
        private float lastStepEndTime = float.NegativeInfinity;
        private float usedDashTime = float.NegativeInfinity;

        private Pose shownPose;
        private Pose stepStartPose;
        private float shownSize = 1f;
        private float stepStartSize = 1f;
        private Sprite[] currentBodyFrames;
        private float recoverElapsed;
        private bool poseReady;
        private bool hasLastDrawnBlade;
        private Vector2 lastDrawnBladeOffset;
        private float lastDrawnBladeAngle;
        private float lastDrawnBladeVertical = 1f;
        private bool useWorldSpaceRecover;
        private Vector2 recoverStartOffset;
        private float recoverStartWorldAngle;
        private float recoverStartVertical = 1f;
        private bool useWorldSpaceAttackBlend;
        private Vector2 attackBlendStartOffset;
        private float attackBlendStartWorldAngle;
        private float attackBlendStartVertical = 1f;

        private Sprite[] effectFrames;
        private Vector2 effectOffset;
        private float effectAngle;
        private float effectTime;
        private bool effectLoops;
        private Sprite[] groundFrames;
        private float groundAngle;
        private float groundMirror = 1f;
        private float groundSize = 1f;
        private float groundCenter;
        private float groundPull;
        private float groundTime;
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
        private float replacementBonus;
        private bool hasTipRelicAtStart;
        private float tipRelicBonusAtStart;
        private int swordWaveLevelAtStart;
        private bool swordWaveFired;
        private readonly List<StabEffect> stabEffects = new List<StabEffect>();
        private readonly List<AfterimageInstance> afterimages = new List<AfterimageInstance>();
        private readonly List<AfterimageVisual> afterimageVisuals = new List<AfterimageVisual>();
        private AfterimageInstance activeAttackAfterimage;
        private int activeAttackAfterimageGeneration;
        private int nextAfterimageGeneration;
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
            public bool behindOwner;
            public bool aboveWeapon;
            public int orderOffset;
            public float aim;
            public EffectCue cue;
        }

        private readonly struct AimChange
        {
            public readonly int tick;
            public readonly float angle;
            public readonly float mirror;

            public AimChange(int tick, float angle, float mirror)
            {
                this.tick = tick;
                this.angle = angle;
                this.mirror = mirror;
            }
        }

        /// <summary>잔상 세트 효과로 0.2초 뒤 독립 재생되는 공격 1회 상태입니다.</summary>
        private sealed class AfterimageInstance
        {
            public bool active;
            public int generation;
            public Step step;
            public float delayRemaining;
            public float stepTime;
            public float pace;
            public int processedTick;
            public int sourceLastProcessedTick;
            public bool sourceEnded;
            public int hitWindowCue;
            public readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
            public int chainHitCount;
            public Vector2 chainPoint;
            public readonly List<AimChange> aimChanges = new List<AimChange>();
            public int nextAimChangeIndex;
            public Vector2 origin;
            public float damageAtStart;
            public float levelDamageBonus;
            public bool hasTipRelic;
            public float tipRelicBonus;
            public float afterimageDamageRatio;
            public float sizeAtStart;
            public float swingAngle;
            public float swingMirror;
            public bool isFlurry;
            public bool isConstantSpin;
        }

        /// <summary>잔상 이펙트 1개를 2틱당 1프레임으로 재생하는 재사용 슬롯입니다.</summary>
        private sealed class AfterimageVisual
        {
            public SpriteRenderer renderer;
            public Sprite[] frames;
            public Vector2 origin;
            public Vector2 offset;
            public float angle;
            public float mirror;
            public float size;
            public float pace;
            public float time;
            public bool ground;
            public float groundCenter;
            public float groundPull;
            public bool isConstantSpin;
            public bool behindOwner;
            public float aim;
            public EffectCue cue;
        }

        // 분신이 복제한 무기는 이미지가 꺼져 있으므로 피해만 주고 그림과 소리는 내지 않습니다.
        private bool IsVisible => weaponRenderer != null && weaponRenderer.enabled;

        protected override void Awake()
        {
            base.Awake();
            weaponRenderer = GetComponent<SpriteRenderer>();
            playerController = GetComponentInParent<PlayerController>();
            ownerCombat = GetComponentInParent<PlayerCombat>();
            owner = playerController != null ? playerController.transform : transform.root;
            ownerEightDirectionSprite = owner != null ? owner.GetComponent<PlayerEightDirectionSprite>() : null;
            if (transform.parent != null) ownerRenderer = transform.parent.GetComponentInParent<SpriteRenderer>();
            shownPose = GetRestIdlePose();
            stepStartPose = shownPose;
            shownSize = 1f;
            stepStartSize = 1f;
            recoverElapsed = recoverTime;
        }

        private bool IsResting => currentStep == null && !IsSpinShown && !IsFlurryShown;

        private bool UseShoulderRest
        {
            get
            {
                if (restStyle != RestStyle.Shoulder) return false;
                if (ownerEightDirectionSprite == null && owner != null)
                    ownerEightDirectionSprite = owner.GetComponent<PlayerEightDirectionSprite>();
                return ownerEightDirectionSprite != null && ownerEightDirectionSprite.IsActive;
            }
        }

        private Pose GetRestIdlePose()
        {
            Pose pose = idlePose;
            if (restStyle == RestStyle.AimBehind)
            {
                pose.reach += AimBehindReachBonus;
                if (hasSecondBlade) pose.secondReach += AimBehindReachBonus;
            }
            return pose;
        }

        /// <summary>쉬는 자세일 때 플레이어 본체 기준 무기 표시 순서 오프셋을 반환합니다.</summary>
        public bool TryGetRestSortingOffset(bool isFacingUp, out int offset)
        {
            offset = 0;
            if (!IsResting) return false;
            if (restStyle == RestStyle.Shoulder)
            {
                offset = isFacingUp ? 1 : -1;
                return true;
            }
            if (restStyle == RestStyle.AimBehind)
            {
                offset = -1;
                return true;
            }
            return false;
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

        /// <summary>동작을 바꾸는 유물(다다미 묶음)의 활성 레벨입니다. 옮겨 감기가 켜져 있거나 장착하지 않았거나 침묵되었으면 0입니다.</summary>
        private int ReplacementRelicLevel => (chainHop == null || !chainHop.enabled) &&
            comboSteps != null && replacedStepIndex >= 0 && replacedStepIndex < comboSteps.Length &&
            HasPoses(replacementStep) && playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers.GetActiveLevel(ReplacementRelicId) : 0;

        /// <summary>끝부분 피해를 강화하는 유물(쇠추)의 활성 레벨입니다. 장착하지 않았거나 침묵되었으면 0입니다.</summary>
        private int TipDamageRelicLevel => playerManager != null && playerManager.playerRelicManager != null
            ? playerManager.playerRelicManager.CombatModifiers.GetActiveLevel(TipDamageRelicId) : 0;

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

            // 끝까지 모은 공격은 대시 직후에 놓아도 전용 차징 공격으로 나갑니다.
            if (isChargedRequest)
            {
                nextStepIndex = 0;
                BeginStep(chargedAttack.step, direction);
                return;
            }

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
                SyncScheduledAfterimageModifiers();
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
            int stepIndex = nextStepIndex;
            nextStepIndex++;
            bool usesChainHop = stepIndex == replacedStepIndex && chainHop != null && chainHop.enabled && HasPoses(replacementStep);
            int replacementLevel = !usesChainHop && stepIndex == replacedStepIndex ? ReplacementRelicLevel : 0;
            if ((usesChainHop || replacementLevel > 0) && CanBeginReplacement(direction))
            {
                BeginStep(replacementStep, direction);
                if (currentStep != null)
                {
                    replacementBonus = replacementDamagePerLevel * Mathf.Max(0, replacementLevel - 1);
                    SyncScheduledAfterimageModifiers();
                }
                return;
            }
            BeginStep(comboSteps[stepIndex], direction);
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
            SyncScheduledAfterimageModifiers();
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

            // 대시 공격 등으로 진행 중인 이전 공격을 끊는 경우, 실제로 처리된 틱까지만 잔상을 제한합니다.
            if (currentStep != null)
            {
                FinishActiveAttackAfterimage(processedTick);
            }

            bool wasSpinning = IsSpinShown;
            bool wasResting = currentStep == null && !wasSpinning;
            lastAttackTime = Time.time;
            currentStep = step;
            lastEndedStep = null;
            stepTime = 0f;
            processedTick = -1;
            hitWindowCue = -1;
            hitTargets.Clear();
            stepStartPose = shownPose;
            stepStartSize = shownSize;
            bool constantSpin = step == constantSpinStep;
            useWorldSpaceRecover = false;
            if (wasResting && !constantSpin && UseShoulderRest && hasLastDrawnBlade)
            {
                useWorldSpaceAttackBlend = true;
                attackBlendStartOffset = lastDrawnBladeOffset;
                attackBlendStartWorldAngle = lastDrawnBladeAngle;
                attackBlendStartVertical = lastDrawnBladeVertical;
            }
            else
            {
                useWorldSpaceAttackBlend = false;
            }
            spinLinger = 0f;
            // 이어서 도는 동안에는 이펙트를 끊지 않습니다.
            if (!constantSpin || !effectLoops) effectFrames = null;

            // 휘두르는 도중에 능력치나 조준이 바뀌어도 시작할 때의 값으로 끝까지 진행합니다.
            pace = Mathf.Clamp(referenceCooldown / Mathf.Max(0.02f, EffectiveCooldown), 0.5f, maxPace);
            damageAtStart = weaponData.damage * EffectiveDamageMultiplier;
            sizeAtStart = GetAttackSize();
            float scheduledAfterimageRatio = 0f;
            if (!IsCloneWeapon && playerManager != null &&
                playerManager.TryGetComponent(out AfterimageRelicRuntime afterimageRuntime))
            {
                MeleeAttackTriggerResult trigger = afterimageRuntime.RegisterMeleeAttack(this);
                if (trigger.TriggerMetronome)
                {
                    damageAtStart *= trigger.MetronomeDamageMultiplier;
                    sizeAtStart *= trigger.MetronomeSizeMultiplier;
                }
                if (trigger.TriggerAfterimage && trigger.AfterimageDamageRatio > 0f)
                {
                    scheduledAfterimageRatio = trigger.AfterimageDamageRatio;
                }
            }
            fullChargeAttackIdAtStart = ActiveFullChargeAttackId;
            swingAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            swingMirror = direction.x < 0f ? -1f : 1f;
            swingElement = TakeSwingElement();
            Sprite[] rawBodyFrames = GetRarityFrames(step.bodyFrames);
            currentBodyFrames = rawBodyFrames != null && elementEffects != null
                ? elementEffects.GetFrames(swingElement, rawBodyFrames)
                : rawBodyFrames;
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
            replacementBonus = 0f;
            int tipRelicLevel = TipDamageRelicLevel;
            hasTipRelicAtStart = tipRelicLevel > 0;
            tipRelicBonusAtStart = tipRelicLevel > 0
                ? tipRelicDamageBonus + tipRelicDamagePerLevel * Mathf.Max(0, tipRelicLevel - 1)
                : 0f;
            chainHitCount = 0;
            swordWaveLevelAtStart = 0;
            swordWaveFired = false;
            if (scheduledAfterimageRatio > 0f)
            {
                AfterimageInstance scheduled = ScheduleAfterimage(step, scheduledAfterimageRatio, constantSpin);
                activeAttackAfterimage = scheduled;
                activeAttackAfterimageGeneration = scheduled.generation;
            }
            else
            {
                activeAttackAfterimage = null;
                activeAttackAfterimageGeneration = 0;
            }
        }

        private float GetAttackSize() =>
            Mathf.Max(0.1f, baseAttackSizeMultiplier) * GetRaritySize() * Mathf.Clamp(EffectSizeMultiplier, 0.25f, maxSizeMultiplier);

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
            Sprite[] frames = cue.GetFrames(weaponData != null ? weaponData.rarity : Rarity.Common, hasTipRelicAtStart);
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

            UpdateChargeState(Time.deltaTime);
            DrawWeapon();
            DrawChargedAttack(Time.deltaTime, Time.deltaTime * pace);
            DrawEffect(Time.deltaTime * pace);
            DrawGroundEffect(Time.deltaTime * pace);
            DrawStabEffects(Time.deltaTime * pace);
            DrawChainVisuals(Time.deltaTime);
            StepAfterimages(Time.deltaTime);
        }

        private void AdvanceStep(float deltaTime)
        {
            int tick = Mathf.FloorToInt(stepTime / TickTime);
            int lastTick = currentStep.poses.Length - 1;
            // 프레임이 끊겨도 건너뛴 틱의 판정과 이펙트를 빠짐없이 처리합니다.
            while (processedTick < Mathf.Min(tick, lastTick))
            {
                int nextTick = processedTick + 1;
                // 버튼을 놓았으면 반 바퀴 지점에서 멈춥니다. 타격 횟수가 늘지 않도록 이 지점과 주기의 끝에서만 확인합니다.
                if (IsConstantSpinning && nextTick == currentStep.poses.Length / 2 && !KeepsSpinning)
                {
                    spinCarryTime = 0f;
                    spinLinger = 0f;
                    EndStep();
                    return;
                }
                if (isFlurrying && nextTick > 0 && nextTick % flurryTicksPerStab == 0)
                {
                    // 공격을 멈췄으면 지금 찌르기까지만 하고 끝냅니다.
                    if (!KeepsFlurrying)
                    {
                        flurryLinger = 0f;
                        EndStep();
                        return;
                    }
                    AimNextStab(nextTick);
                }
                processedTick = nextTick;
                ProcessTick(processedTick);
                if (currentStep == null) return; // 타격 이벤트로 무기가 꺼진 경우
                RecordActiveAttackProcessedTick(processedTick);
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
                    shownPose = GetScaledStepPose(currentStep, lastTick);
                    shownSize = sizeAtStart;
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
        private void AimNextStab(int tick)
        {
            Transform aimPoint = transform.parent;
            if (aimPoint == null) return;
            swingAngle = aimPoint.eulerAngles.z;
            swingMirror = aimPoint.localScale.y < 0f ? -1f : 1f;
            AfterimageInstance instance = GetActiveAttackAfterimage();
            if (instance != null)
            {
                instance.aimChanges.Add(new AimChange(tick, swingAngle, swingMirror));
            }
        }

        private void EndStep()
        {
            FinishActiveAttackAfterimage(processedTick);
            lastEndedStep = !IsConstantSpinning && !isFlurrying ? currentStep : null;
            stepStartPose = shownPose;
            stepStartSize = shownSize;
            useWorldSpaceAttackBlend = false;
            if (UseShoulderRest && hasLastDrawnBlade)
            {
                useWorldSpaceRecover = true;
                recoverStartOffset = lastDrawnBladeOffset;
                recoverStartWorldAngle = lastDrawnBladeAngle;
                recoverStartVertical = lastDrawnBladeVertical;
            }
            else
            {
                useWorldSpaceRecover = false;
            }
            currentStep = null;
            currentBodyFrames = null;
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

            if (HasChargedAttack && step == chargedAttack.step && tick == chargedAttack.beam.tick) StartBeam();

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

            if (IsChainHopStep(step))
            {
                ProcessChainHop(tick);
                if (currentStep != step) return;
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

        private static Vector2 GetArcHitCenter(Vector2 handOrigin, HitCue hit, float aimAngle, float size)
        {
            if (hit.shape != HitShape.Arc || Mathf.Approximately(hit.forwardOffset, 0f)) return handOrigin;
            Vector2 forward = Quaternion.Euler(0f, 0f, aimAngle) * Vector2.right;
            return handOrigin + forward * (hit.forwardOffset / PixelsPerUnit * size);
        }

        private void DealHit(HitCue hit)
        {
            Vector2 handOrigin = HandPosition;
            Vector2 hitCenter = GetArcHitCenter(handOrigin, hit, swingAngle, sizeAtStart);
            float range = hit.followsBeam
                ? GetBeamHitRange(processedTick - hit.tick, handOrigin, swingAngle, sizeAtStart)
                : hit.range / PixelsPerUnit * sizeAtStart;
            int count;
            do
            {
                count = hit.shape == HitShape.Line
                    ? OverlapLine(hit, handOrigin, range)
                    : Physics2D.OverlapCircleNonAlloc(hitCenter, range, overlapBuffer);
                if (count < overlapBuffer.Length) break;
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            for (int i = 0; i < count; i++)
            {
                Collider2D target = overlapBuffer[i];
                // 앞선 타격으로 파괴되거나 꺼진 대상은 건너뜁니다.
                if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
                if (hit.shape == HitShape.Arc && !IsInsideArc(hit, hitCenter, target)) continue;
                TryHit(target, handOrigin, hitCenter, damageAtStart * (hit.damageRatio + lockedStepBonus + flurryBonus + replacementBonus + (IsConstantSpinning ? constantSpinBonus : 0f)), hit);
            }
            Array.Clear(overlapBuffer, 0, count);
        }

        private int OverlapLine(HitCue hit, Vector2 origin, float range)
        {
            return OverlapLine(hit, origin, range, sizeAtStart, swingAngle);
        }

        private int OverlapLine(HitCue hit, Vector2 origin, float range, float size, float angle)
        {
            float start = hit.lineStart / PixelsPerUnit * size;
            float width = hit.lineWidth / PixelsPerUnit * size;
            Vector2 forward = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
            Vector2 center = origin + forward * ((start + range) * 0.5f);
            return Physics2D.OverlapBoxNonAlloc(center, new Vector2(Mathf.Max(0.01f, range - start), width),
                angle, overlapBuffer);
        }

        private bool IsInsideArc(HitCue hit, Vector2 origin, Collider2D target)
        {
            return IsInsideArc(hit, origin, target, swingAngle, swingMirror);
        }

        private bool IsInsideArc(HitCue hit, Vector2 origin, Collider2D target, float aimAngle, float mirror)
        {
            return hit.arcAngle >= 359f || IsInsideAngle(origin, target, aimAngle + hit.arcCenter * mirror, hit.arcAngle * 0.5f);
        }

        private static bool IsInsideAngle(Vector2 origin, Collider2D target, float centerAngle, float halfAngle)
        {
            if (target.OverlapPoint(origin)) return true;
            Bounds bounds = target.bounds;
            Vector2 toTarget = (Vector2)bounds.center - origin;
            float distance = toTarget.magnitude;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.y);
            if (distance <= radius) return true;
            // 몸이 부채꼴에 걸치기만 해도 맞도록 대상의 두께만큼 각도를 넓힙니다.
            float margin = Mathf.Asin(Mathf.Clamp01(radius / distance)) * Mathf.Rad2Deg;
            float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(centerAngle, angle)) <= halfAngle + margin;
        }

        private void TryHit(Collider2D collision, Vector2 wallOrigin, Vector2 hitOrigin, float damage, HitCue hit)
        {
            if (!MeleeHitFilter.TryGetTarget(collision, out IDamageable target, out DestructibleObstacle obstacle) ||
                hitTargets.Contains(target)) return;

            // 마지막 타격으로 충돌체가 꺼지기 전에 맞은 위치를 구합니다.
            Vector2 hitPoint = collision.ClosestPoint(hitOrigin);
            if (MeleeHitFilter.IsBehindWall(wallOrigin, hitPoint, collision)) return;
            hitTargets.Add(target);
            Vector2 effectPoint = Vector2.Lerp(hitPoint, collision.bounds.center, 0.5f);
            float tipBonus = hit.tipDamageBonus + tipRelicBonusAtStart;
            bool isTip = obstacle == null && (tipBonus > 0f || hasTipRelicAtStart) &&
                hit.IsTip((Vector2)collision.bounds.center - wallOrigin, swingAngle, swingMirror, sizeAtStart);

            if (obstacle != null)
            {
                obstacle.RegisterHit();
            }
            else
            {
                if (isTip) damage *= 1f + tipBonus;
                DealAttackDamage(target, damage, hitPoint, fullChargeAttackIdAtStart);
                ApplyStatusEffects(target);
            }

            bool useConstantSpinPrefab = IsConstantSpinning && constantSpinHitEffectPrefab != null;
            bool useTipEffect = isTip && !useConstantSpinPrefab && hit.tipHitEffectPrefab != null;
            GameObject hitEffectPrefab = useConstantSpinPrefab
                ? constantSpinHitEffectPrefab
                : useTipEffect ? hit.tipHitEffectPrefab
                : (hit.hitEffectPrefab != null ? hit.hitEffectPrefab : (weaponData != null ? weaponData.hitEffectPrefab : null));
            if (hitEffectPrefab != null)
            {
                bool alignHitEffect = hitEffectPrefab.TryGetComponent(out PooledVFXAnimationEvent directionalEffect) &&
                    directionalEffect.UseUprightTravelDirection;
                // PlayHitEffect는 입사 반대 방향을 받아 내부에서 부호를 뒤집어 진행 방향에 맞춥니다.
                Vector2 hitDirection = alignHitEffect
                    ? -(Vector2)(Quaternion.Euler(0f, 0f, swingAngle) * Vector2.right)
                    : hitPoint - hitOrigin;
                Rarity rarity = weaponData != null ? weaponData.rarity : Rarity.Common;
                Sprite[] rawHitFrames = !useConstantSpinPrefab
                    ? (useTipEffect ? hit.GetTipHitEffectFrames(rarity) : hit.GetHitEffectFrames(rarity))
                    : null;
                Sprite[] hitFrames = rawHitFrames != null
                    ? (elementEffects != null ? elementEffects.GetFrames(swingElement, rawHitFrames) : rawHitFrames)
                    : null;
                WeaponVFXHelper.PlayHitEffect(hitEffectPrefab, effectPoint,
                    direction: hitDirection,
                    alignToDirection: alignHitEffect,
                    fixedScale: IsConstantSpinning ? constantSpinHitEffectScale : isFlurrying ? flurryHitEffectScale : 1f,
                    mirrored: hit.reverseHitEffect,
                    frames: hitFrames);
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
                if (bodyRenderer != null) bodyRenderer.enabled = false;
                return;
            }

            // 공격 중에는 시작할 때의 방향을 유지하고, 평소에는 조준을 따라갑니다.
            float aim = swingAngle;
            float mirror = swingMirror;
            float drawSide;
            bool placedByWorldSpace = false;
            float rangeScale = 1f;
            if (IsSpinShown)
            {
                // 틱마다 끊어 돌리면 무기가 두 개로 겹쳐 보이므로 매 프레임 조금씩 돌립니다.
                Pose spin = constantSpinStep.poses[0];
                shownPose.angle = spinAngle;
                shownPose.flip = spin.flip;
                shownPose.reach = Mathf.MoveTowards(shownPose.reach, spin.reach, 200f * Time.deltaTime);
                shownPose.grip = Mathf.MoveTowards(shownPose.grip, spin.grip, 200f * Time.deltaTime);
                stepStartPose = shownPose;
                stepStartSize = shownSize;
                drawSide = shownPose.side;
                rangeScale = scaleWithRange ? shownSize : 1f;
            }
            else if (currentStep != null)
            {
                int tick = Mathf.Clamp(processedTick, 0, currentStep.poses.Length - 1);
                Pose from = tick > 0 ? GetScaledStepPose(currentStep, tick - 1) : stepStartPose;
                Pose to = GetScaledStepPose(currentStep, tick);
                float progress = Mathf.Clamp01((stepTime / TickTime - tick) * 2f);
                shownPose = Blend(from, to, progress, tick == 0);
                shownSize = tick == 0 ? Mathf.Lerp(stepStartSize, sizeAtStart, progress) : sizeAtStart;
                drawSide = shownPose.side;
                rangeScale = scaleWithRange ? shownSize : 1f;

                if (tick == 0 && useWorldSpaceAttackBlend && progress < 1f)
                {
                    float toRangeScale = scaleWithRange ? sizeAtStart : 1f;
                    ComputeBladePlacement(weaponRenderer.sprite, aim, mirror,
                        to.angle, to.reach + chargeShake.x, to.flip, to.grip, to.side + chargeShake.y, toRangeScale,
                        out Vector2 toPos, out float toAngle, out float toScale, out float toVertical);
                    Vector2 ownerPos = OwnerPosition;
                    Vector2 blendedPos = Vector2.Lerp(ownerPos + attackBlendStartOffset, toPos, progress);
                    float blendedAngle = Mathf.LerpAngle(attackBlendStartWorldAngle, toAngle, progress);
                    float blendedVertical = progress < 0.5f ? attackBlendStartVertical : toVertical;
                    float baseScale = weaponData != null && weaponData.visualScale > 0f ? weaponData.visualScale : 1f;
                    float blendedScale = Mathf.Lerp(baseScale, toScale, progress);
                    PlaceAndRecordBlade(blendedPos, blendedAngle, blendedScale, blendedVertical);
                    bladeWorldAngle = blendedAngle;
                    placedByWorldSpace = true;
                }
                else if (tick > 0 || progress >= 1f)
                {
                    useWorldSpaceAttackBlend = false;
                }
            }
            else if (UseShoulderRest)
            {
                float progress = recoverTime > 0f ? Mathf.Clamp01(recoverElapsed / recoverTime) : 1f;
                shownPose = Blend(stepStartPose, idlePose, progress, true);
                shownSize = Mathf.Lerp(stepStartSize, 1f, progress);
                drawSide = shownPose.side;
                rangeScale = scaleWithRange ? shownSize : 1f;
                Transform aimPoint = transform.parent;
                if (aimPoint != null)
                {
                    mirror = aimPoint.localScale.y < 0f ? -1f : 1f;
                    aim = progress >= 1f || recoverTime <= 0f
                        ? aimPoint.eulerAngles.z
                        : Mathf.LerpAngle(swingAngle, aimPoint.eulerAngles.z, progress);
                }

                ComputeShoulderRestPose(weaponRenderer.sprite,
                    out Vector2 targetOffset, out float targetAngle, out float targetVertical, out float baseScale);
                Vector2 ownerPos = OwnerPosition;
                if (useWorldSpaceRecover && progress < 1f)
                {
                    Vector2 blendedOffset = Vector2.Lerp(recoverStartOffset, targetOffset, progress);
                    float blendedAngle = Mathf.LerpAngle(recoverStartWorldAngle, targetAngle, progress);
                    float blendedVertical = progress < 0.5f ? recoverStartVertical : targetVertical;
                    float blendedScale = baseScale * rangeScale;
                    PlaceAndRecordBlade(ownerPos + blendedOffset, blendedAngle, blendedScale, blendedVertical);
                    bladeWorldAngle = blendedAngle;
                }
                else
                {
                    useWorldSpaceRecover = false;
                    PlaceAndRecordBlade(ownerPos + targetOffset, targetAngle, baseScale, targetVertical);
                    bladeWorldAngle = targetAngle;
                }
                placedByWorldSpace = true;
            }
            else
            {
                useWorldSpaceRecover = false;
                float progress = recoverTime > 0f ? Mathf.Clamp01(recoverElapsed / recoverTime) : 1f;
                Pose targetIdlePose = GetRestIdlePose();
                shownPose = Blend(stepStartPose, targetIdlePose, progress, true);
                shownSize = Mathf.Lerp(stepStartSize, 1f, progress);
                drawSide = shownPose.side;
                rangeScale = scaleWithRange ? shownSize : 1f;
                if (!IsFlurryShown && idleFloat > 0f)
                {
                    drawSide += Mathf.Sin(Time.time * 4f) * idleFloat * progress;
                }
                Transform aimPoint = transform.parent;
                if (aimPoint != null)
                {
                    mirror = aimPoint.localScale.y < 0f ? -1f : 1f;
                    aim = progress >= 1f || recoverTime <= 0f
                        ? aimPoint.eulerAngles.z
                        : Mathf.LerpAngle(swingAngle, aimPoint.eulerAngles.z, progress);
                }
            }

            if (!placedByWorldSpace)
            {
                bladeWorldAngle = aim + shownPose.angle * mirror;
                ComputeBladePlacement(weaponRenderer.sprite, aim, mirror,
                    shownPose.angle, shownPose.reach + chargeShake.x, shownPose.flip, shownPose.grip, drawSide + chargeShake.y, rangeScale,
                    out Vector2 pos, out float worldAngle, out float scale, out float vertical);
                PlaceAndRecordBlade(pos, worldAngle, scale, vertical);
            }
            if (hasSecondBlade) DrawSecondBlade(aim, mirror);
            if (TryDrawBody(aim, mirror, drawSide, rangeScale))
            {
                weaponRenderer.forceRenderingOff = true;
            }
            else if (bodyRenderer != null)
            {
                bodyRenderer.enabled = false;
            }
        }

        private bool TryDrawBody(float aim, float mirror, float drawSide, float rangeScale)
        {
            if (IsSpinShown || IsFlurryShown) return false;

            if (currentStep != null)
            {
                Sprite[] body = currentBodyFrames;
                if (body == null || body.Length == 0) return false;
                int tick = Mathf.Clamp(processedTick, 0, body.Length - 1);
                Sprite frame = body[tick];
                if (frame == null) return false;
                DrawBodySprite(frame, aim, mirror, GetBodyScale(currentStep, tick), currentStep.bodyFollowsPose, drawSide, rangeScale);
                return true;
            }

            if (lastEndedStep == null) return false;
            Sprite[] rewind = GetRarityFrames(lastEndedStep.rewindFrames);
            if (rewind == null || rewind.Length == 0)
            {
                lastEndedStep = null;
                return false;
            }

            int rewindTick = Mathf.FloorToInt(recoverElapsed / TickTime);
            if (rewindTick > rewind.Length)
            {
                lastEndedStep = null;
                return false;
            }

            Sprite rewindFrame;
            float scale;
            if (rewindTick <= 0)
            {
                Sprite[] endedBody = GetRarityFrames(lastEndedStep.bodyFrames);
                rewindFrame = endedBody != null && endedBody.Length > 0 ? endedBody[endedBody.Length - 1] : null;
                scale = sizeAtStart;
            }
            else
            {
                rewindFrame = rewind[rewindTick - 1];
                float shrinkProgress = Mathf.Clamp01((float)rewindTick / rewind.Length);
                scale = Mathf.Lerp(sizeAtStart, 1f, shrinkProgress);
            }

            if (rewindFrame == null) return false;
            DrawBodySprite(rewindFrame, aim, mirror, scale, false, 0f, 1f);
            return true;
        }

        private void DrawBodySprite(Sprite frame, float aim, float mirror, float scale, bool followPose, float drawSide, float rangeScale)
        {
            if (bodyRenderer == null) bodyRenderer = CreateRenderer("WeaponBody");
            bodyRenderer.enabled = true;
            bodyRenderer.sprite = frame;
            bodyRenderer.color = weaponRenderer.color;
            bodyRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            if (followPose)
            {
                bool inFrontOfOwner = ownerRenderer == null || weaponRenderer.sortingOrder >= ownerRenderer.sortingOrder;
                bodyRenderer.sortingOrder = inFrontOfOwner
                    ? weaponRenderer.sortingOrder + 3
                    : weaponRenderer.sortingOrder;
                float baseScale = weaponData != null && weaponData.visualScale > 0f ? weaponData.visualScale : 1f;
                float visualScale = baseScale * rangeScale;
                float worldAngle = aim + shownPose.angle * mirror;
                Quaternion aimRotation = Quaternion.Euler(0f, 0f, aim);
                Vector2 aimForward = aimRotation * Vector2.right;
                Vector2 aimSide = aimRotation * Vector2.up;
                Vector2 position = HandPosition + aimForward * (shownPose.reach * rangeScale / PixelsPerUnit) +
                    aimSide * (mirror * drawSide * rangeScale / PixelsPerUnit);
                Place(bodyRenderer.transform, position, worldAngle, visualScale, mirror * (shownPose.flip ? -1f : 1f));
            }
            else
            {
                bodyRenderer.sortingOrder = weaponRenderer.sortingOrder;
                Place(bodyRenderer.transform, HandPosition, aim, scale, mirror);
            }
        }

        private float GetBodyScale(Step step, int tick)
        {
            float factor = 1f;
            if (step.bodyGrowTicks > 0 && tick < step.bodyGrowTicks)
            {
                factor = Mathf.Min(factor, (float)tick / step.bodyGrowTicks);
            }

            int totalTicks = step.poses != null ? step.poses.Length : 0;
            if (step.bodyShrinkTicks > 0 && totalTicks > 0)
            {
                int shrinkStart = totalTicks - step.bodyShrinkTicks;
                if (tick >= shrinkStart)
                {
                    float shrinkProgress = Mathf.Clamp01((float)(tick - shrinkStart + 1) / step.bodyShrinkTicks);
                    factor = Mathf.Min(factor, 1f - shrinkProgress);
                }
            }

            return Mathf.Lerp(1f, sizeAtStart, factor);
        }

        private Sprite[] GetRarityFrames(BodyFrameSet[] sets)
        {
            if (sets == null || sets.Length == 0) return null;
            int rarityIndex = weaponData != null ? (int)weaponData.rarity : 0;
            int index = Mathf.Clamp(rarityIndex, 0, sets.Length - 1);
            BodyFrameSet set = sets[index];
            return set != null && set.frames != null && set.frames.Length > 0 ? set.frames : null;
        }

        private float GetRaritySideScale(Step step)
        {
            if (step == null || step.raritySideScale == null || step.raritySideScale.Length == 0) return 1f;
            int rarityIndex = weaponData != null ? (int)weaponData.rarity : 0;
            int index = Mathf.Clamp(rarityIndex, 0, step.raritySideScale.Length - 1);
            return step.raritySideScale[index];
        }

        private Pose GetScaledStepPose(Step step, int tick)
        {
            Pose pose = step.poses[tick];
            pose.side *= GetRaritySideScale(step);
            return pose;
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
            pose.side = Mathf.Lerp(from.side, to.side, progress);
            return pose;
        }

        private Vector2 OwnerPosition => (Vector2)(owner != null ? owner.position : transform.position);

        private Vector2 HandPosition => OwnerPosition + handOffset / PixelsPerUnit;

        private void ComputeShoulderRestPose(Sprite sprite, out Vector2 offsetFromOwner, out float worldAngle, out float vertical, out float scale)
        {
            float baseScale = weaponData != null && weaponData.visualScale > 0f ? weaponData.visualScale : 1f;
            scale = baseScale;
            float ppu = sprite != null && sprite.pixelsPerUnit > 0f ? sprite.pixelsPerUnit : PixelsPerUnit;
            float pivotX = sprite != null ? sprite.pivot.x : 32f;
            float anchorFromPivotX = ((restVisibleLeftPx - pivotX) / ppu) * baseScale + restHandleDistance / PixelsPerUnit;
            float anchorFromPivotY = (restVisibleCenterYOffsetPx / ppu) * baseScale;

            float rad = restAngle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector2 rotatedAnchor = new Vector2(
                anchorFromPivotX * cos - anchorFromPivotY * sin,
                anchorFromPivotX * sin + anchorFromPivotY * cos);
            Vector2 rightOffset = restPosition / PixelsPerUnit - rotatedAnchor;

            bool facingLeft = ownerEightDirectionSprite != null && ownerEightDirectionSprite.IsActive
                ? ownerEightDirectionSprite.DirectionIndex >= 5
                : (ownerRenderer != null && ownerRenderer.flipX);

            if (facingLeft)
            {
                offsetFromOwner = new Vector2(-rightOffset.x, rightOffset.y);
                worldAngle = 180f - restAngle;
                vertical = -1f;
            }
            else
            {
                offsetFromOwner = rightOffset;
                worldAngle = restAngle;
                vertical = 1f;
            }
        }

        private void ComputeBladePlacement(Sprite sprite, float aim, float mirror,
            float angle, float reach, bool flip, float grip, float side, float sizeScale,
            out Vector2 position, out float worldAngle, out float scale, out float vertical)
        {
            float baseScale = weaponData != null && weaponData.visualScale > 0f ? weaponData.visualScale : 1f;
            scale = baseScale * sizeScale;
            float halfWidth = sprite != null ? sprite.rect.width * 0.5f : 32f;
            worldAngle = aim + angle * mirror;
            Quaternion aimRotation = Quaternion.Euler(0f, 0f, aim);
            Vector2 forward = Quaternion.Euler(0f, 0f, worldAngle) * Vector2.right;
            Vector2 aimForward = aimRotation * Vector2.right;
            Vector2 aimSide = aimRotation * Vector2.up;
            position = HandPosition + aimForward * (reach * sizeScale / PixelsPerUnit) +
                aimSide * (mirror * side * sizeScale / PixelsPerUnit) +
                forward * ((halfWidth - grip) * scale / PixelsPerUnit);
            vertical = mirror * (flip ? -1f : 1f);
        }

        private void PlaceAndRecordBlade(Vector2 position, float worldAngle, float scale, float vertical)
        {
            Place(transform, position, worldAngle, scale, vertical);
            lastDrawnBladeOffset = position - OwnerPosition;
            lastDrawnBladeAngle = worldAngle;
            lastDrawnBladeVertical = vertical;
            hasLastDrawnBlade = true;
        }

        /// <summary>손잡이를 축으로 회전한 위치에 무기를 놓습니다. 부모의 좌우 반전은 상쇄합니다.</summary>
        private void PlaceBlade(Transform blade, Sprite sprite, float aim, float mirror,
            float angle, float reach, bool flip, float grip, float side = 0f, float sizeScale = 1f)
        {
            ComputeBladePlacement(sprite, aim, mirror, angle, reach, flip, grip, side, sizeScale,
                out Vector2 position, out float worldAngle, out float scale, out float vertical);
            Place(blade, position, worldAngle, scale, vertical);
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
            if (cue.ground)
            {
                StartGroundEffect(cue);
                return;
            }
            if (isFlurrying || cue.keepPlaying)
            {
                StartStabEffect(cue);
                return;
            }
            bool keepLoop = IsConstantSpinning && effectLoops && effectFrames != null;
            effectLoops = IsConstantSpinning;
            effectFrames = ResolveEffectFrames(cue);
            if (keepLoop) return;
            effectOffset = new Vector2(cue.offset.x, cue.offset.y * GetRaritySideScale(currentStep));
            effectAngle = cue.angle;
            effectTime = 0f;
        }

        private void StartGroundEffect(EffectCue cue)
        {
            // 재생 중 다음 공격이 시작돼도 충격파 방향과 위치가 바뀌지 않도록 시작 값을 저장합니다.
            groundFrames = ResolveEffectFrames(cue);
            groundAngle = swingAngle;
            groundMirror = swingMirror;
            groundSize = sizeAtStart;
            groundCenter = cue.groundCenter;
            groundPull = cue.groundPull;
            groundTime = 0f;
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

        private void DrawGroundEffect(float deltaTime)
        {
            int frame = Mathf.FloorToInt(groundTime / TickTime);
            if (groundFrames == null || frame >= groundFrames.Length || !IsVisible)
            {
                groundFrames = null;
                if (groundRenderer != null) groundRenderer.enabled = false;
                return;
            }

            if (groundRenderer == null) groundRenderer = CreateRenderer("GroundEffect");
            groundRenderer.enabled = true;
            groundRenderer.sprite = groundFrames[frame];
            groundRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            groundRenderer.sortingOrder = (ownerRenderer != null
                ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                : weaponRenderer.sortingOrder) + 3;

            float rad = groundAngle * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            float pull = groundPull * Mathf.Max(0f, (Mathf.Abs(s) - GroundPullStartSin) / (1f - GroundPullStartSin)) * Mathf.Sign(s);
            Vector2 offset = new Vector2(groundCenter * c - groundCenter * groundMirror, groundCenter * s - pull) * (groundSize / PixelsPerUnit);
            Vector2 position = HandPosition + offset;
            // 왼쪽 조준에서는 180도 회전과 상하 반전을 합쳐 좌우만 뒤집습니다.
            bool flipUpward = s > GroundUpwardFlipSin;
            Place(groundRenderer.transform, position, groundMirror < 0f ? 180f : 0f, groundSize, groundMirror * (flipUpward ? -1f : 1f));
            groundTime += deltaTime;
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
            float sideScale = GetRaritySideScale(currentStep);
            stab.offset = Quaternion.Euler(0f, 0f, swingAngle) *
                (new Vector2(cue.offset.x, cue.offset.y * sideScale * swingMirror) * (sizeAtStart / PixelsPerUnit));
            stab.time = 0f;
            stab.behindOwner = cue.behindOwner;
            stab.aboveWeapon = cue.aboveWeapon;
            stab.orderOffset = cue.orderOffset;
            stab.aim = swingAngle;
            stab.cue = cue;
        }

        private void DrawStabEffects(float deltaTime)
        {
            foreach (StabEffect stab in stabEffects)
            {
                if (stab.frames == null) continue;
                int frame = Mathf.FloorToInt(stab.time / TickTime);
                if (frame >= stab.frames.Length || !IsVisible || IsBlockedByWall(stab.cue, frame, HandPosition, stab.aim, stab.size))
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
                    : weaponRenderer.sortingOrder) + (stab.aboveWeapon ? 4 : 2);
                if (stab.behindOwner && ownerRenderer != null) stab.renderer.sortingOrder = ownerRenderer.sortingOrder - 1;
                stab.renderer.sortingOrder += stab.orderOffset;
                Place(stab.renderer.transform, HandPosition + stab.offset, stab.angle, stab.size, stab.mirror);
                stab.time += deltaTime;
            }
        }

        /// <summary>앞으로 나아가는 이펙트의 앞 끝이 벽을 넘었는지 확인합니다.</summary>
        private static bool IsBlockedByWall(EffectCue cue, int frame, Vector2 origin, float aim, float size)
        {
            if (cue == null || cue.travelSpeed <= 0f) return false;
            float distance = (cue.travelStart + cue.travelSpeed * frame) / PixelsPerUnit * size;
            Vector2 direction = Quaternion.Euler(0f, 0f, aim) * Vector2.right;
            return MeleeHitFilter.TryGetWallDistance(origin, direction, distance, out _);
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

        private AfterimageInstance ScheduleAfterimage(Step step, float ratio, bool isConstantSpin)
        {
            AfterimageInstance instance = null;
            for (int i = 0; i < afterimages.Count; i++)
            {
                if (!afterimages[i].active)
                {
                    instance = afterimages[i];
                    break;
                }
            }
            if (instance == null)
            {
                instance = new AfterimageInstance();
                afterimages.Add(instance);
            }

            instance.active = true;
            instance.generation = ++nextAfterimageGeneration;
            instance.step = step;
            instance.delayRemaining = AfterimageDelay;
            instance.stepTime = 0f;
            instance.pace = pace;
            instance.processedTick = -1;
            instance.sourceLastProcessedTick = -1;
            instance.sourceEnded = false;
            instance.hitWindowCue = -1;
            instance.hitTargets.Clear();
            instance.aimChanges.Clear();
            instance.nextAimChangeIndex = 0;
            instance.chainHitCount = 0;
            instance.origin = HandPosition;
            instance.damageAtStart = damageAtStart;
            instance.levelDamageBonus = isConstantSpin ? constantSpinBonus : 0f;
            instance.hasTipRelic = hasTipRelicAtStart;
            instance.tipRelicBonus = tipRelicBonusAtStart;
            instance.afterimageDamageRatio = ratio;
            instance.sizeAtStart = sizeAtStart;
            instance.swingAngle = swingAngle;
            instance.swingMirror = swingMirror;
            instance.isFlurry = false;
            instance.isConstantSpin = isConstantSpin;
            return instance;
        }

        private AfterimageInstance GetActiveAttackAfterimage()
        {
            if (activeAttackAfterimage == null ||
                !activeAttackAfterimage.active ||
                activeAttackAfterimage.generation != activeAttackAfterimageGeneration)
            {
                return null;
            }
            return activeAttackAfterimage;
        }

        private void RecordActiveAttackProcessedTick(int tick)
        {
            AfterimageInstance instance = GetActiveAttackAfterimage();
            if (instance != null && tick > instance.sourceLastProcessedTick)
            {
                instance.sourceLastProcessedTick = tick;
            }
        }

        private void FinishActiveAttackAfterimage(int lastExecutedTick)
        {
            AfterimageInstance instance = GetActiveAttackAfterimage();
            if (instance != null)
            {
                instance.sourceLastProcessedTick = lastExecutedTick;
                instance.sourceEnded = true;
            }
            activeAttackAfterimage = null;
            activeAttackAfterimageGeneration = 0;
        }

        private void SyncScheduledAfterimageModifiers()
        {
            AfterimageInstance instance = GetActiveAttackAfterimage();
            if (instance == null) return;
            instance.pace = pace;
            instance.sizeAtStart = sizeAtStart;
            instance.isFlurry = isFlurrying;
            instance.levelDamageBonus = lockedStepBonus + flurryBonus + replacementBonus + (instance.isConstantSpin ? constantSpinBonus : 0f);
        }

        public void StepAfterimages(float deltaTime)
        {
            if (deltaTime < 0f) return;
            for (int i = 0; i < afterimages.Count; i++)
            {
                AfterimageInstance instance = afterimages[i];
                if (!instance.active) continue;
                AdvanceAfterimage(instance, deltaTime);
            }
            DrawAfterimageVisuals(deltaTime);
        }

        private static void DeactivateAfterimage(AfterimageInstance instance)
        {
            instance.active = false;
            instance.step = null;
            instance.hitTargets.Clear();
            instance.aimChanges.Clear();
            instance.nextAimChangeIndex = 0;
        }

        private void AdvanceAfterimage(AfterimageInstance instance, float deltaTime)
        {
            if (instance.step == null || instance.step.poses == null || instance.step.poses.Length == 0)
            {
                DeactivateAfterimage(instance);
                return;
            }

            if (instance.sourceEnded && instance.sourceLastProcessedTick < 0)
            {
                DeactivateAfterimage(instance);
                return;
            }

            if (instance.delayRemaining > 0f)
            {
                instance.delayRemaining -= deltaTime;
                if (instance.delayRemaining > 0f) return;
                deltaTime = -instance.delayRemaining;
                instance.delayRemaining = 0f;
            }

            float scaledDelta = deltaTime * instance.pace;
            int stepLastTick = instance.step.poses.Length - 1;
            int allowedLastTick = Mathf.Min(stepLastTick, instance.sourceLastProcessedTick);
            int tick = Mathf.FloorToInt(instance.stepTime / TickTime);

            while (instance.processedTick < Mathf.Min(tick, allowedLastTick))
            {
                instance.processedTick++;
                ApplyAfterimageAimChanges(instance, instance.processedTick);
                ProcessAfterimageTick(instance, instance.processedTick);
                if (!instance.active || !isActiveAndEnabled) return;
            }

            if (instance.sourceEnded && tick > allowedLastTick)
            {
                DeactivateAfterimage(instance);
                return;
            }

            // 원래 공격이 아직 진행 중이면 프레임이 밀려도 원래 공격의 처리 틱을 앞지르지 않게 합니다.
            float nextStepTime = instance.stepTime + scaledDelta;
            if (!instance.sourceEnded)
            {
                float maxAllowedTime = (allowedLastTick + 1) * TickTime;
                if (nextStepTime > maxAllowedTime) nextStepTime = maxAllowedTime;
            }
            instance.stepTime = nextStepTime;
        }

        private static void ApplyAfterimageAimChanges(AfterimageInstance instance, int tick)
        {
            while (instance.nextAimChangeIndex < instance.aimChanges.Count &&
                   instance.aimChanges[instance.nextAimChangeIndex].tick <= tick)
            {
                AimChange change = instance.aimChanges[instance.nextAimChangeIndex];
                instance.swingAngle = change.angle;
                instance.swingMirror = change.mirror;
                instance.nextAimChangeIndex++;
            }
        }

        private void ProcessAfterimageTick(AfterimageInstance instance, int tick)
        {
            Step step = instance.step;
            if (step.effects != null && IsVisible)
            {
                for (int i = 0; i < step.effects.Length; i++)
                {
                    EffectCue cue = step.effects[i];
                    if (cue != null && cue.tick == tick) StartAfterimageVisual(instance, cue);
                }
            }

            if (IsVisible && HasChargedAttack && step == chargedAttack.step && tick == chargedAttack.beam.tick)
                PlayBeam(instance.origin, instance.swingAngle, instance.swingMirror, instance.sizeAtStart, instance.pace, EquipmentTrait.None, true);

            if (IsChainHopStep(step))
            {
                ProcessAfterimageChainHop(instance, tick);
                if (!instance.active || !isActiveAndEnabled) return;
            }

            if (step.hits != null)
            {
                for (int i = 0; i < step.hits.Length; i++)
                {
                    HitCue hit = step.hits[i];
                    if (hit == null || tick < hit.tick || tick >= hit.tick + Mathf.Max(1, hit.activeTicks)) continue;
                    if (i < instance.hitWindowCue) continue;
                    if (i > instance.hitWindowCue)
                    {
                        instance.hitWindowCue = i;
                        instance.hitTargets.Clear();
                    }
                    DealAfterimageHit(instance, hit);
                    if (!instance.active || !isActiveAndEnabled) return;
                }
            }
        }

        private void DealAfterimageHit(AfterimageInstance instance, HitCue hit)
        {
            Vector2 handOrigin = instance.origin;
            Vector2 hitCenter = GetArcHitCenter(handOrigin, hit, instance.swingAngle, instance.sizeAtStart);
            float range = hit.followsBeam
                ? GetBeamHitRange(instance.processedTick - hit.tick, handOrigin, instance.swingAngle, instance.sizeAtStart)
                : hit.range / PixelsPerUnit * instance.sizeAtStart;
            int count;
            do
            {
                count = hit.shape == HitShape.Line
                    ? OverlapLine(hit, handOrigin, range, instance.sizeAtStart, instance.swingAngle)
                    : Physics2D.OverlapCircleNonAlloc(hitCenter, range, overlapBuffer);
                if (count < overlapBuffer.Length) break;
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            float damage = instance.damageAtStart * (hit.damageRatio + instance.levelDamageBonus) * instance.afterimageDamageRatio;
            for (int i = 0; i < count; i++)
            {
                Collider2D target = overlapBuffer[i];
                if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
                if (hit.shape == HitShape.Arc && !IsInsideArc(hit, hitCenter, target, instance.swingAngle, instance.swingMirror)) continue;
                TryAfterimageHit(instance, target, hitCenter, damage, hit);
                if (!instance.active || !isActiveAndEnabled) break;
            }
            Array.Clear(overlapBuffer, 0, count);
        }

        private void TryAfterimageHit(AfterimageInstance instance, Collider2D collision, Vector2 hitOrigin, float damage, HitCue hit)
        {
            if (!MeleeHitFilter.TryGetTarget(collision, out IDamageable target, out DestructibleObstacle obstacle) ||
                instance.hitTargets.Contains(target)) return;

            // 잔상은 파괴 가능한 장애물을 치지 않습니다.
            if (obstacle != null) return;

            Vector2 hitPoint = collision.ClosestPoint(hitOrigin);
            if (MeleeHitFilter.IsBehindWall(instance.origin, hitPoint, collision)) return;
            instance.hitTargets.Add(target);
            Vector2 effectPoint = Vector2.Lerp(hitPoint, collision.bounds.center, 0.5f);

            float tipBonus = hit.tipDamageBonus + instance.tipRelicBonus;
            bool isTip = (tipBonus > 0f || instance.hasTipRelic) &&
                hit.IsTip((Vector2)collision.bounds.center - instance.origin,
                    instance.swingAngle, instance.swingMirror, instance.sizeAtStart);
            if (isTip) damage *= 1f + tipBonus;

            // 치명타·피해 이벤트는 동일하게 처리하되 상태 이상과 최대 충전 공격 ID는 전달하지 않습니다.
            DealAttackDamage(target, damage, hitPoint, 0);

            bool useConstantSpinPrefab = instance.isConstantSpin && constantSpinHitEffectPrefab != null;
            bool useTipEffect = isTip && !useConstantSpinPrefab && hit.tipHitEffectPrefab != null;
            GameObject hitEffectPrefab = useConstantSpinPrefab
                ? constantSpinHitEffectPrefab
                : useTipEffect ? hit.tipHitEffectPrefab
                : (hit.hitEffectPrefab != null ? hit.hitEffectPrefab : (weaponData != null ? weaponData.hitEffectPrefab : null));
            if (hitEffectPrefab != null)
            {
                bool alignHitEffect = hitEffectPrefab.TryGetComponent(out PooledVFXAnimationEvent directionalEffect) &&
                    directionalEffect.UseUprightTravelDirection;
                Vector2 hitDirection = alignHitEffect
                    ? -(Vector2)(Quaternion.Euler(0f, 0f, instance.swingAngle) * Vector2.right)
                    : hitPoint - hitOrigin;
                Rarity rarity = weaponData != null ? weaponData.rarity : Rarity.Common;
                Sprite[] hitFrames = !useConstantSpinPrefab
                    ? (useTipEffect ? hit.GetTipHitEffectFrames(rarity) : hit.GetHitEffectFrames(rarity))
                    : null;
                WeaponVFXHelper.PlayHitEffect(hitEffectPrefab, effectPoint,
                    direction: hitDirection,
                    alignToDirection: alignHitEffect,
                    fixedScale: instance.isConstantSpin ? constantSpinHitEffectScale : instance.isFlurry ? flurryHitEffectScale : 1f,
                    mirrored: hit.reverseHitEffect,
                    frames: hitFrames);
            }
        }

        private void StartAfterimageVisual(AfterimageInstance instance, EffectCue cue)
        {
            Rarity rarity = weaponData != null ? weaponData.rarity : Rarity.Common;
            Sprite[] visualFrames = instance.hasTipRelic ? cue.GetTipRelicFrames(rarity) : null;
            if (visualFrames == null) visualFrames = GetRarityFrames(cue.rarityFrames);
            if (visualFrames == null) visualFrames = cue.frames;
            if (visualFrames == null || visualFrames.Length == 0 || !IsVisible) return;

            AfterimageVisual visual = null;
            for (int i = 0; i < afterimageVisuals.Count; i++)
            {
                if (afterimageVisuals[i].frames == null)
                {
                    visual = afterimageVisuals[i];
                    break;
                }
            }
            if (visual == null)
            {
                visual = new AfterimageVisual { renderer = CreateRenderer("AfterimageEffect") };
                afterimageVisuals.Add(visual);
            }

            visual.frames = visualFrames;
            visual.origin = instance.origin;
            visual.mirror = instance.swingMirror;
            visual.size = instance.sizeAtStart;
            visual.pace = instance.pace;
            visual.time = 0f;
            visual.ground = cue.ground;
            visual.groundCenter = cue.groundCenter;
            visual.groundPull = cue.groundPull;
            visual.isConstantSpin = instance.isConstantSpin;
            visual.behindOwner = cue.behindOwner;
            visual.aim = instance.swingAngle;
            visual.cue = cue;
            if (cue.ground)
            {
                visual.angle = instance.swingAngle;
                visual.offset = Vector2.zero;
            }
            else
            {
                float sideScale = GetRaritySideScale(instance.step);
                visual.angle = instance.swingAngle + cue.angle * instance.swingMirror;
                visual.offset = Quaternion.Euler(0f, 0f, instance.swingAngle) *
                    (new Vector2(cue.offset.x, cue.offset.y * sideScale * instance.swingMirror) * (instance.sizeAtStart / PixelsPerUnit));
            }
        }

        private void DrawAfterimageVisuals(float deltaTime)
        {
            float frameDuration = TickTime * AfterimageFrameTicks;
            for (int i = 0; i < afterimageVisuals.Count; i++)
            {
                AfterimageVisual visual = afterimageVisuals[i];
                if (visual.frames == null) continue;

                int frame = Mathf.FloorToInt(visual.time / frameDuration);
                if (frame >= visual.frames.Length || !IsVisible || visual.renderer == null ||
                    IsBlockedByWall(visual.cue, frame, visual.origin, visual.aim, visual.size))
                {
                    visual.frames = null;
                    if (visual.renderer != null) visual.renderer.enabled = false;
                    continue;
                }

                visual.renderer.enabled = true;
                visual.renderer.sprite = visual.frames[frame];
                visual.renderer.color = GetAfterimageColor(frame, visual.frames.Length);
                visual.renderer.sortingLayerID = weaponRenderer.sortingLayerID;

                int baseOrder = ownerRenderer != null
                    ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                    : weaponRenderer.sortingOrder;
                if (visual.ground)
                {
                    visual.renderer.sortingOrder = baseOrder + 2;
                    float rad = visual.angle * Mathf.Deg2Rad;
                    float c = Mathf.Cos(rad);
                    float s = Mathf.Sin(rad);
                    float pull = visual.groundPull * Mathf.Max(0f, (Mathf.Abs(s) - GroundPullStartSin) / (1f - GroundPullStartSin)) * Mathf.Sign(s);
                    Vector2 offset = new Vector2(visual.groundCenter * c - visual.groundCenter * visual.mirror, visual.groundCenter * s - pull) * (visual.size / PixelsPerUnit);
                    bool flipUpward = s > GroundUpwardFlipSin;
                    Place(visual.renderer.transform, visual.origin + offset, visual.mirror < 0f ? 180f : 0f, visual.size, visual.mirror * (flipUpward ? -1f : 1f));
                }
                else
                {
                    int order = baseOrder + 1;
                    if (((visual.isConstantSpin && constantSpinEffectBehindOwner) || visual.behindOwner) && ownerRenderer != null)
                        order = ownerRenderer.sortingOrder - 2;
                    order += visual.cue != null ? visual.cue.orderOffset : 0;
                    visual.renderer.sortingOrder = order;
                    Place(visual.renderer.transform, visual.origin + visual.offset, visual.angle, visual.size, visual.mirror);
                }

                visual.time += deltaTime * visual.pace;
            }
        }

        public static Color32 GetAfterimageColor(int frame, int totalFrames)
        {
            if (frame < 0) frame = 0;
            if (frame < AfterimageTintPalette.Length) return AfterimageTintPalette[frame];

            Color32 last = AfterimageTintPalette[AfterimageTintPalette.Length - 1];
            int extraFrames = Mathf.Max(1, totalFrames - (AfterimageTintPalette.Length - 1));
            int stepPastLast = frame - (AfterimageTintPalette.Length - 1);
            float ratio = Mathf.Clamp01(1f - (float)stepPastLast / extraFrames);
            return new Color32(last.r, last.g, last.b, (byte)Mathf.RoundToInt(last.a * ratio));
        }

        public void ClearAfterimages()
        {
            activeAttackAfterimage = null;
            activeAttackAfterimageGeneration = 0;
            for (int i = 0; i < afterimages.Count; i++)
            {
                DeactivateAfterimage(afterimages[i]);
            }
            for (int i = 0; i < afterimageVisuals.Count; i++)
            {
                AfterimageVisual visual = afterimageVisuals[i];
                visual.frames = null;
                if (visual.renderer != null) visual.renderer.enabled = false;
            }
            StopChainVisuals(afterimagesOnly: true);
            StopAfterimageBeams();
        }

        private void OnEnable()
        {
            PlayerHealth.OnPlayerDied += ClearAfterimages;
        }

        private void OnDisable()
        {
            PlayerHealth.OnPlayerDied -= ClearAfterimages;
            currentStep = null;
            lastEndedStep = null;
            currentBodyFrames = null;
            isFlurrying = false;
            flurryCarryTime = 0f;
            flurryLinger = 0f;
            swordWaveLevelAtStart = 0;
            swordWaveFired = false;
            hasTipRelicAtStart = false;
            tipRelicBonusAtStart = 0f;
            effectFrames = null;
            effectLoops = false;
            groundFrames = null;
            swingElement = EquipmentTrait.None;
            spinCarryTime = 0f;
            spinLinger = 0f;
            if (weaponRenderer != null) weaponRenderer.forceRenderingOff = false;
            hitTargets.Clear();
            shownPose = GetRestIdlePose();
            stepStartPose = shownPose;
            shownSize = 1f;
            stepStartSize = 1f;
            recoverElapsed = recoverTime;
            hasLastDrawnBlade = false;
            useWorldSpaceRecover = false;
            useWorldSpaceAttackBlend = false;
            if (secondRenderer != null)
            {
                secondRenderer.enabled = false;
                secondRenderer.forceRenderingOff = false;
            }
            if (bodyRenderer != null) bodyRenderer.enabled = false;
            if (effectRenderer != null) effectRenderer.enabled = false;
            if (groundRenderer != null) groundRenderer.enabled = false;
            foreach (StabEffect stab in stabEffects)
            {
                stab.frames = null;
                if (stab.renderer != null) stab.renderer.enabled = false;
            }
            ClearAfterimages();
            StopChainVisuals(afterimagesOnly: false);
            ResetChargedAttack();
        }

        private void OnDestroy()
        {
            PlayerHealth.OnPlayerDied -= ClearAfterimages;
            foreach (StabEffect stab in stabEffects)
                if (stab.renderer != null) DestroyRendererObject(stab.renderer.gameObject);
            foreach (AfterimageVisual visual in afterimageVisuals)
                if (visual.renderer != null) DestroyRendererObject(visual.renderer.gameObject);
            if (secondRenderer != null) DestroyRendererObject(secondRenderer.gameObject);
            if (bodyRenderer != null) DestroyRendererObject(bodyRenderer.gameObject);
            if (effectRenderer != null) DestroyRendererObject(effectRenderer.gameObject);
            if (groundRenderer != null) DestroyRendererObject(groundRenderer.gameObject);
            DestroyChainVisuals();
            DestroyChargedAttackRenderers();
        }

        private static void DestroyRendererObject(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }
    }
}

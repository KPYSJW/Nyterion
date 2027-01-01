using System;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    /// <summary>
    /// 비상 버튼(DroneEmergencyButton):
    /// 발키리 탑승 중 치명 피해를 받으면 사망을 막고 비상 탈출해 비상 권총으로 싸우다가,
    /// 게이지가 가득 차면 새 드론에 자동으로 재탑승합니다.
    /// </summary>
    [Serializable, RelicDisplayName("발키리 비상 탈출")]
    public sealed class DroneEmergencyButtonRelicEffect : RelicEffectBase
    {
        [Header("재사용 대기시간 (레벨 1~7, 초)")]
        public float[] cooldownByLevel = { 120f, 115f, 110f, 105f, 100f, 95f, 90f };

        [Header("발동·탈출 설정")]
        [Range(0.05f, 1f)] public float surviveHealthRatio = 0.20f;
        [Min(0.1f)] public float ejectInvulnerabilitySeconds = 1.0f;
        [Min(0.2f)] public float ejectDuration = 0.90f;
        [Min(0f)] public float retreatDistance = 1.9f;
        [Min(0.1f)] public float ejectPeakHeight = 1.4f;
        [Range(0.05f, 0.5f)] public float parachuteOpenProgress = 0.16f;

        [Header("부서진 드론 연출 설정")]
        [Min(0.05f)] public float wreckDropDuration = 0.25f;
        [Min(0f)] public float wreckDropDistance = 0.15f;
        [Min(0.1f)] public float wreckExplosionDelay = 0.45f;
        [Min(0.01f)] public float wreckExplosionFrameDuration = 0.05f;
        [Min(1)] public int wreckBurstFrameNumber = 6;
        [Min(0.2f)] public float wreckChunkLifetime = 1.0f;

        [Header("바닥·그림자·폭발 Y 오프셋")]
        public float wreckExplosionOffsetY = -0.58f;
        public float wreckChunkGroundOffsetY = -0.55f;
        public float wreckShadowOffsetY = -0.50f;
        public float descendingShadowOffsetY = -0.50f;
        public float remountSmokeOffsetY = -0.50f;
        public float ejectPlayerShadowOffsetY = -0.40f;

        [Header("맨몸 전투·게이지 설정")]
        [Min(0f)] public float onFootMoveSpeedBonus = 0.10f;
        [Min(1f)] public float passiveGaugeFillSeconds = 20f;
        [Min(1f)] public float targetPistolHitFillSeconds = 9f;
        [Min(1f)] public float minGaugeFillSeconds = 6f;

        [Header("재탑승 설정")]
        [Min(0.2f)] public float remountDescentDuration = 0.80f;
        [Min(0.05f)] public float remountHopDuration = 0.25f;
        [Range(0.05f, 1f)] public float remountHealRatio = 0.20f;
        [Min(0.1f)] public float remountInvulnerabilitySeconds = 0.5f;

        [Header("에셋 참조")]
        public WeaponData emergencyPistolData;
        public GameObject rescueBarPrefab;
        public Sprite[] wreckFrames;
        public Sprite[] wreckExplosionFrames;
        public Sprite[] wreckChunkFrames;
        public Sprite[] playerParachuteFrames;
        public Sprite[] droneParachuteFrames;
        public Sprite[] smokeFrames;
        public Sprite shadowSprite;
        public Sprite descendingDroneBackSprite;
        public Sprite descendingDroneFrontSprite;

        [NonSerialized] private ValkyrieEmergencyRuntime runtime;

        public float EvaluateCooldown(int level)
        {
            if (cooldownByLevel == null || cooldownByLevel.Length == 0)
            {
                return Mathf.Max(10f, 120f - 5f * Mathf.Max(0, level - 1));
            }
            int idx = Mathf.Clamp(level - 1, 0, cooldownByLevel.Length - 1);
            return Mathf.Max(1f, cooldownByLevel[idx]);
        }

        public override void ApplyEffect(PlayerManager playerManager, int level)
        {
            if (playerManager == null) return;
            runtime = ValkyrieEmergencyRuntime.GetOrCreate(playerManager);
            runtime.ApplyEmergencyButton(this, level);
        }

        public override void RemoveEffect(PlayerManager playerManager, int level)
        {
            if (runtime != null)
            {
                runtime.RequestRemoveEmergencyButton(this);
            }
            runtime = null;
        }
    }
}

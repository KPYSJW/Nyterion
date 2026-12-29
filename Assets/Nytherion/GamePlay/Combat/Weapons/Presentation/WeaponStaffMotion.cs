using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 지팡이 발사 시 무기별 모션(HeavyRecoil, Float, Shock)을 적용하는 연출 컴포넌트입니다.
    /// PlayerCombat 등 게임플레이 LateUpdate 이후에 자세를 적용하고,
    /// WeaponStaffMotionRestorer가 다음 프레임 가장 이른 Update에서 기본 자세로 되돌립니다.
    /// </summary>
    [DefaultExecutionOrder(950)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(WeaponStaffMotionRestorer))]
    public class WeaponStaffMotion : MonoBehaviour
    {
        private const float HeavyRecoilDefaultDuration = 0.4f;
        private const float FloatDefaultDuration = 0.35f;
        private const float ShockDefaultDuration = 0.2f;
        private static readonly Vector3 DefaultHandleLocalPivot = new Vector3(-1.2f, 0f, 0f);

        [Tooltip("회전 중심으로 사용할 손잡이의 무기 로컬 좌표(스케일 적용 전)입니다.")]
        [SerializeField] private Vector3 handleLocalPivot = DefaultHandleLocalPivot;

        private WeaponStaffMotionRestorer restorer;
        private StaffMotionType motionType = StaffMotionType.Recoil;
        private float configuredStrength = 1f;
        private float configuredDuration;

        private Vector3 restLocalPosition;
        private Quaternion restLocalRotation;
        private bool hasRestPose;
        private bool isPoseApplied;
        private bool isPlaying;

        private float activeStrength;
        private float activeDuration;
        private float elapsed;

        private void Awake()
        {
            EnsureRestorer();
        }

        private void OnEnable()
        {
            EnsureRestorer();
            if (restorer != null)
            {
                restorer.enabled = true;
            }
        }

        /// <summary>
        /// 무기 데이터의 지팡이 모션 설정을 반영하고 진행 중인 이전 모션 상태를 초기화합니다.
        /// </summary>
        public void Configure(StaffMotionType type, float strength, float duration)
        {
            StopAndRestore();
            motionType = type;
            configuredStrength = Mathf.Max(0f, strength);
            configuredDuration = Mathf.Max(0f, duration);
        }

        /// <summary>
        /// 설정된 지팡이 발사 모션을 처음부터 재생합니다.
        /// 재생 중 다시 호출하면 기본 자세로 복원한 뒤 새 기본 자세를 저장하고 처음부터 시작합니다.
        /// </summary>
        public void Play(float strengthMultiplier = 1f, float maxDuration = 0f)
        {
            if (motionType == StaffMotionType.Recoil)
            {
                return;
            }

            RestoreRestPose();
            restLocalPosition = transform.localPosition;
            restLocalRotation = transform.localRotation;
            hasRestPose = true;

            float baseDuration = configuredDuration > 0f ? configuredDuration : GetDefaultDuration(motionType);
            float resolvedDuration = maxDuration > 0f ? Mathf.Min(baseDuration, maxDuration) : baseDuration;
            float resolvedStrength = Mathf.Max(0f, strengthMultiplier) * configuredStrength;

            if (resolvedDuration <= 0.0001f || resolvedStrength <= 0f)
            {
                isPlaying = false;
                hasRestPose = false;
                elapsed = 0f;
                activeDuration = 0f;
                activeStrength = 0f;
                return;
            }

            activeDuration = resolvedDuration;
            activeStrength = resolvedStrength;
            elapsed = 0f;
            isPlaying = true;
        }

        /// <summary>
        /// 진행 중인 모션을 취소하지 않고 무기를 기본 자세로 되돌립니다.
        /// </summary>
        public void RestoreRestPose()
        {
            if (!isPoseApplied || !hasRestPose)
            {
                return;
            }

            transform.localPosition = restLocalPosition;
            transform.localRotation = restLocalRotation;
            isPoseApplied = false;
        }

        /// <summary>
        /// 진행 중인 모션을 중단하고 기본 자세로 되돌린 뒤 내부 상태를 비웁니다.
        /// </summary>
        public void StopAndRestore()
        {
            RestoreRestPose();
            isPlaying = false;
            hasRestPose = false;
            elapsed = 0f;
            activeDuration = 0f;
            activeStrength = 0f;
        }

        private void LateUpdate()
        {
            if (!isPlaying || !hasRestPose)
            {
                return;
            }

            elapsed += Time.deltaTime;
            if (elapsed >= activeDuration)
            {
                StopAndRestore();
                return;
            }

            float p = Mathf.Clamp01(elapsed / activeDuration);
            EvaluateMotion(p, out Vector3 localOffset, out float angleDegrees);
            ApplyPose(localOffset, angleDegrees);
        }

        private void OnDisable()
        {
            StopAndRestore();
            if (restorer != null)
            {
                restorer.enabled = false;
            }
        }

        private void EnsureRestorer()
        {
            if (restorer == null)
            {
                restorer = GetComponent<WeaponStaffMotionRestorer>();
            }

            if (restorer != null)
            {
                restorer.Bind(this);
            }
        }

        private void EvaluateMotion(float p, out Vector3 localOffset, out float angleDegrees)
        {
            switch (motionType)
            {
                case StaffMotionType.HeavyRecoil:
                {
                    float backDistance = 0.2f * EvaluatePeakSmoothstep(p, 0.1f) * activeStrength;
                    localOffset = new Vector3(-backDistance, 0f, 0f);
                    angleDegrees = 12f * EvaluatePeakSmoothstep(p, 0.15f) * activeStrength;
                    return;
                }
                case StaffMotionType.Float:
                {
                    float factor = EvaluatePeakSmoothstep(p, 0.35f) * activeStrength;
                    Vector3 localUp = GetParentLocalUp();
                    localOffset = localUp * (0.14f * factor);
                    angleDegrees = 4f * factor;
                    return;
                }
                case StaffMotionType.Shock:
                {
                    float oneMinusP = 1f - p;
                    float a = oneMinusP * oneMinusP;
                    float localX = -0.05f * a * Mathf.Min(1f, 12f * p) * activeStrength;
                    float localY = 0.05f * a * Mathf.Sin(38f * p) * activeStrength;
                    localOffset = new Vector3(localX, localY, 0f);
                    angleDegrees = 9f * a * Mathf.Sin(44f * p) * activeStrength;
                    return;
                }
                default:
                {
                    localOffset = Vector3.zero;
                    angleDegrees = 0f;
                    return;
                }
            }
        }

        private void ApplyPose(Vector3 localOffset, float angleDegrees)
        {
            // 부모가 왼쪽 조준 시 Y 스케일이 -1로 반전되므로 양수 Z 회전만으로 양쪽 조준 모두 끝이 위로 들립니다.
            Quaternion motionRotation = Quaternion.Euler(0f, 0f, angleDegrees);
            Quaternion targetRotation = restLocalRotation * motionRotation;
            Vector3 scaledHandle = Vector3.Scale(transform.localScale, handleLocalPivot);
            Vector3 pivotCompensation = (restLocalRotation * scaledHandle) - (targetRotation * scaledHandle);

            transform.localPosition = restLocalPosition + localOffset + pivotCompensation;
            transform.localRotation = targetRotation;
            isPoseApplied = true;
        }

        private Vector3 GetParentLocalUp()
        {
            Transform parentTransform = transform.parent;
            if (parentTransform == null)
            {
                return Vector3.up;
            }

            // 스케일 반전을 포함한 InverseTransformVector로 변환해야 왼쪽 조준에서도 월드 위쪽을 유지합니다.
            Vector3 localUp = parentTransform.InverseTransformVector(Vector3.up);
            localUp.z = 0f;
            float sqrMagnitude = localUp.sqrMagnitude;
            if (sqrMagnitude > 0.000001f)
            {
                return localUp / Mathf.Sqrt(sqrMagnitude);
            }

            return Vector3.up;
        }

        private static float EvaluatePeakSmoothstep(float p, float peakP)
        {
            if (p <= 0f || p >= 1f)
            {
                return 0f;
            }

            if (p < peakP)
            {
                return Mathf.SmoothStep(0f, 1f, p / peakP);
            }

            return Mathf.SmoothStep(1f, 0f, (p - peakP) / (1f - peakP));
        }

        private static float GetDefaultDuration(StaffMotionType type)
        {
            switch (type)
            {
                case StaffMotionType.HeavyRecoil:
                    return HeavyRecoilDefaultDuration;
                case StaffMotionType.Float:
                    return FloatDefaultDuration;
                case StaffMotionType.Shock:
                    return ShockDefaultDuration;
                default:
                    return 0f;
            }
        }
    }
}

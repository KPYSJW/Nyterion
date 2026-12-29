using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// Update 단계 가장 이른 시점에 지팡이 발사 모션 자세를 기본 자세로 복원합니다.
    /// WeaponStaffMotion의 LateUpdate와 실행 순서를 분리하기 위한 전용 복원 컴포넌트입니다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public class WeaponStaffMotionRestorer : MonoBehaviour
    {
        private WeaponStaffMotion staffMotion;

        private void Awake()
        {
            if (staffMotion == null)
            {
                staffMotion = GetComponent<WeaponStaffMotion>();
            }
        }

        internal void Bind(WeaponStaffMotion motion)
        {
            staffMotion = motion;
        }

        private void Update()
        {
            if (staffMotion != null)
            {
                staffMotion.RestoreRestPose();
            }
        }
    }
}

using Nytherion.GamePlay.Skills;
using UnityEngine;

namespace Nytherion.Data.ScriptableObjects.Skill
{
    [CreateAssetMenu(fileName = "PyroTank_Skill", menuName = "Data/Skill/Pyro Tank")]
    public class PyroTankSkillData : SkillData
    {
        [Header("조준 방향 등장")]
        [Min(0f)] public float spawnForwardOffset = 1.05f;
        [Min(0f)] public float jumpDistance = 1f;
        [Tooltip("이전 점프 등장용 호환 필드입니다.")]
        [Min(0f)] public float jumpDuration = 0.45f;
        [Tooltip("이전 점프 등장용 호환 필드입니다.")]
        [Min(0f)] public float jumpHeight = 0.55f;
        public AnimationClip jumpAnimation;

        [Header("바닥 철문 등장")]
        [Tooltip("철문이 열리고 전차가 출발하기까지의 대기 시간입니다.")]
        [Min(0f)] public float emergeDuration = 0.55f;
        [Min(0f)] public float riseStartTime = 0.15f;
        [Min(1f)] public float riseFramesPerSecond = 20f;
        [Min(1f)] public float hatchFramesPerSecond = 20f;
        [Min(1f)] public float burnoutFramesPerSecond = 20f;
        [Tooltip("출발 자리 뒤쪽 바닥선에서 번아웃 이펙트가 나오는 거리입니다.")]
        [Min(0f)] public float burnoutBackOffset = 0.3f;
        [Tooltip("본체 기준점에서 바닥선까지의 아래쪽 오프셋입니다(배율 1 기준).")]
        [Min(0f)] public float floorLineOffset = 0.21f;
        public Sprite[] riseFrames;
        public Sprite[] hatchFrames;
        public Sprite[] burnoutFrames;

        [Header("전차 돌진")]
        [Tooltip("탐색 반경은 기본 사거리(range)를 사용하며 전차의 현재 위치가 중심입니다.")]
        [Min(0.01f)] public float moveSpeed = 6f;
        [Min(0.01f)] public float lifetime = 10f;
        [Tooltip("적이 없을 때 플레이어와 유지하는 거리입니다.")]
        [Min(0f)] public float followDistance = 0.8f;
        [Tooltip("적이 없을 때 플레이어와의 거리가 이 값을 넘으면 따라가기 시작합니다.")]
        [Min(0f)] public float followStartDistance = 1.8f;
        [Min(0.01f)] public float collisionRadius = 0.33f;
        [Tooltip("원본 이미지의 앞부분이 왼쪽인 경우에만 켭니다. 폭열 전차 원본은 오른쪽이 앞입니다.")]
        public bool invertFacing = false;
        public LayerMask enemyLayers;
        public LayerMask obstacleLayers;
        public PyroTankController tankPrefab;

        [Header("폭발")]
        [Min(0.01f)] public float explosionRadius = 1f;
        public AnimationClip explosionAnimation;

        public float ExplosionDuration => explosionAnimation != null ? explosionAnimation.length : 0.65f;
    }
}

using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class FollowerProjectileVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] castFrames;
        [SerializeField] private Sprite[] launchFrames;
        [SerializeField] private Sprite[] flightFrames;
        [SerializeField, Min(1)] private int framesPerSecond = 50;

        public Sprite[] CastFrames => castFrames;

        private SpriteRenderer target;
        private float startTime;

        private void Awake()
        {
            target = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            // 풀에서 재사용할 때 이전 발사의 꼬리를 남기지 않습니다.
            startTime = Time.time;
            UpdateFrame(0);
        }

        private void Update()
        {
            UpdateFrame(Mathf.FloorToInt((Time.time - startTime) * framesPerSecond));
        }

        private void UpdateFrame(int index)
        {
            if (flightFrames == null || flightFrames.Length == 0)
                return;

            Sprite frame = launchFrames != null && index < launchFrames.Length
                ? launchFrames[index]
                : flightFrames[index % flightFrames.Length];
            if (target.sprite != frame)
                target.sprite = frame;
        }
    }
}

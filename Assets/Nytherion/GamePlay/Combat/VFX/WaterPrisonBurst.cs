using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    // 감금 해제 후에도 물방울이 적을 따라가지 않도록 터진 위치를 유지합니다.
    [DefaultExecutionOrder(1100)]
    public sealed class WaterPrisonBurst : MonoBehaviour
    {
        private SpriteRenderer visual;
        private Sprite[] frames;
        private Vector3 center;
        private float scale;
        private float startedAt;
        private float fps;

        public void Play(SpriteRenderer bubble, Sprite[] sprites, float framesPerSecond, float elapsed)
        {
            visual = bubble;
            frames = sprites;
            center = transform.position;
            // 두 시트는 같은 PPU를 사용하며 물보라가 구체 가장자리 너머까지 퍼지게 합니다.
            scale = Mathf.Abs(transform.lossyScale.x) * 1.25f;
            startedAt = Time.time - elapsed;
            fps = Mathf.Max(1f, framesPerSecond);
            enabled = true;
            DrawFrame();
        }

        private void LateUpdate() => DrawFrame();

        private void DrawFrame()
        {
            int index = Mathf.FloorToInt((Time.time - startedAt) * fps);
            if (index >= frames.Length || frames[index] == null)
            {
                enabled = false;
                return;
            }

            visual.sprite = frames[index];
            transform.SetPositionAndRotation(center, Quaternion.identity);
            Vector3 parentScale = transform.parent.lossyScale;
            transform.localScale = new Vector3(scale / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                scale / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)), 1f);
        }

        private void OnDisable()
        {
            if (visual != null) visual.enabled = false;
            frames = null;
            enabled = false;
        }
    }
}

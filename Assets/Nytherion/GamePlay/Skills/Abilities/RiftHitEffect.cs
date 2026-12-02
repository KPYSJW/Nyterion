using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>적의 실제 그림 중앙 부근에서 무작위 방향으로 한 번 재생한 뒤 로컬 풀에 반환합니다.</summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class RiftHitEffect : MonoBehaviour
    {
        private SpriteRenderer visual;
        private SpriteRenderer body;
        private Sprite bodySprite;
        private Matrix4x4 bodyMatrix;
        private bool flipX;
        private bool flipY;
        private RiftSkillData data;
        private Vector2 offset;
        private float elapsed;
        private bool started;
        private int spawnFrame;
        private float baseScale;

        public void Play(RiftSkillData skill, SpriteRenderer target, float sizeMultiplier)
        {
            data = skill;
            body = target;
            if (visual == null) visual = GetComponent<SpriteRenderer>();
            if (body == null || body.sprite == null || data.hitFrames == null || data.hitFrames.Length != 8)
            { gameObject.SetActive(false); return; }
            offset = Random.value < data.hitCenterChance ? Vector2.zero : Random.insideUnitCircle * data.hitOffsetRatio;
            elapsed = 0f;
            started = false;
            spawnFrame = Time.frameCount;
            CaptureBody();
            visual.sortingLayerID = body.sortingLayerID;
            visual.sortingOrder = Mathf.Max(WeaponVFXHelper.HitEffectSortingOrder, body.sortingOrder + 1);
            visual.flipX = Random.value < 0.5f;
            visual.flipY = false;
            visual.color = Color.white;
            visual.sprite = data.hitFrames[0];
            transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            baseScale = Mathf.Max(0.01f, data.hitVisualScale * sizeMultiplier * Random.Range(0.9f, 1.1f));
            transform.localScale = Vector3.one * baseScale;
            gameObject.SetActive(true);
            UpdatePosition();
        }

        private void CaptureBody()
        {
            bodySprite = body.sprite;
            bodyMatrix = body.transform.localToWorldMatrix;
            flipX = body.flipX;
            flipY = body.flipY;
        }

        private void LateUpdate()
        {
            if (data == null) return;
            if (body != null && body.enabled && body.gameObject.activeInHierarchy && body.sprite != null) CaptureBody();
            else body = null; // 사망·풀 반환 후에는 마지막 적 위치에 남아 재생을 마칩니다.
            if (started && Time.frameCount != spawnFrame) elapsed += Time.deltaTime;
            if (elapsed * Mathf.Max(1f, data.hitFramesPerSecond) >= data.hitFrames.Length)
            { gameObject.SetActive(false); return; }
            UpdatePosition();
            visual.sprite = data.hitFrames[Mathf.Min(7, Mathf.FloorToInt(elapsed * Mathf.Max(1f, data.hitFramesPerSecond)))];
        }

        private void UpdatePosition()
        {
            Bounds bounds = HolyVisibleSpriteBounds.GetLocalBounds(bodySprite, out bool pending);
            // 투명 여백을 제거한 경계가 준비된 뒤 첫 프레임부터 재생합니다.
            if (!started && pending) { visual.enabled = false; return; }
            if (!started)
            {
                // 투명 여백과 회전의 영향을 제외하고 실제 그림의 긴 축을 기준으로 시전당 한 번 정합니다.
                float width = bodyMatrix.MultiplyVector(Vector3.right * bounds.size.x).magnitude;
                float height = bodyMatrix.MultiplyVector(Vector3.up * bounds.size.y).magnitude;
                transform.localScale = Vector3.one * Mathf.Max(0.01f, baseScale * data.GetHitBodySizeMultiplier(Mathf.Max(width, height)));
            }
            Vector3 position = bounds.center + new Vector3(offset.x * bounds.extents.x, offset.y * bounds.extents.y);
            if (flipX) position.x = -position.x;
            if (flipY) position.y = -position.y;
            transform.position = bodyMatrix.MultiplyPoint3x4(position);
            visual.enabled = true;
            started = true;
        }

        private void OnDisable()
        {
            data = null;
            body = null;
            bodySprite = null;
            if (visual != null) visual.enabled = false;
        }
    }
}

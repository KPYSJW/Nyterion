using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class DivineSwordHitEffect : MonoBehaviour
    {
        private DivineSwordSkillData data;
        private EnemyBase enemy;
        private SpriteRenderer body, visual;
        private Sprite bodySprite;
        private Matrix4x4 bodyMatrix;
        private bool flipX, flipY;
        private float elapsed, scale;
        private int spawnFrame;

        public void Play(DivineSwordSkillData skill, EnemyBase target, float sizeMultiplier)
        {
            data = skill;
            enemy = target;
            body = target != null ? target.BodyRenderer : null;
            if (visual == null) visual = GetComponent<SpriteRenderer>();
            if (body == null || body.sprite == null || !data.HasValidHitFrames)
            { gameObject.SetActive(false); return; }
            elapsed = 0f;
            scale = Mathf.Max(0.01f, data.hitVisualScale * sizeMultiplier);
            spawnFrame = Time.frameCount;
            CaptureBody();
            visual.sortingLayerID = body.sortingLayerID;
            visual.sortingOrder = Mathf.Max(WeaponVFXHelper.HitEffectSortingOrder, body.sortingOrder + 1);
            visual.color = Color.white;
            visual.enabled = true;
            visual.sprite = data.hitFrames[0];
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
            if (data != null) Advance(spawnFrame == Time.frameCount ? 0f : Time.deltaTime);
        }

        private void Advance(float deltaTime)
        {
            if (data == null) return;
            if (enemy != null && !enemy.isDead && body != null && body.enabled && body.gameObject.activeInHierarchy && body.sprite != null)
                CaptureBody();
            else { enemy = null; body = null; }
            elapsed += Mathf.Max(0f, deltaTime);
            int frame = Mathf.FloorToInt(elapsed * Mathf.Max(1f, data.hitFps) + 0.00001f);
            if (frame >= data.hitFrames.Length)
            {
                visual.enabled = false;
                gameObject.SetActive(false);
                return;
            }
            visual.sprite = data.hitFrames[frame];
            UpdatePosition();
        }

        private void UpdatePosition()
        {
            Bounds bounds = data.TryGetSourceSpriteBounds(bodySprite, out Bounds source)
                ? source : HolyVisibleSpriteBounds.GetLocalBounds(bodySprite);
            Vector3 center = bounds.center;
            if (flipX) center.x = -center.x;
            if (flipY) center.y = -center.y;
            // 피벗·콜라이더·투명 여백 대신 원본 이미지의 실제 알파 경계 중심을 사용합니다.
            transform.SetPositionAndRotation(bodyMatrix.MultiplyPoint3x4(center), Quaternion.identity);
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(scale / SafeScale(parentScale.x), scale / SafeScale(parentScale.y), 1f);
        }

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.001f ? 0.001f : value;

        private void OnDisable()
        {
            data = null;
            enemy = null;
            body = null;
            bodySprite = null;
            if (visual != null) visual.enabled = false;
        }
    }
}

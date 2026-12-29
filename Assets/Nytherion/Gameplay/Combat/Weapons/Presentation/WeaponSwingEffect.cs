using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 무기를 휘두른 궤적을 프레임 이미지로 보여 줍니다.
    /// 무기 이미지가 숨겨진 뒤에도 끝까지 재생되도록 무기 옆에 별도 오브젝트로 그립니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class WeaponSwingEffect : MonoBehaviour
    {
        [Tooltip("이미지 중심이 휘두르는 축에 놓입니다.")]
        [SerializeField] private Sprite[] frames;
        [Tooltip("프레임 하나를 보여 주는 시간(초)")]
        [SerializeField, Min(0.01f)] private float frameTime = 0.04f;
        [Tooltip("무기 크기에 대한 이펙트 배율")]
        [SerializeField, Min(0.1f)] private float sizeRatio = 1f;
        [SerializeField] private Color tint = Color.white;
        [Tooltip("무기보다 뒤에 그리려면 음수로 둡니다.")]
        [SerializeField] private int sortingOffset = -1;

        private SpriteRenderer weaponRenderer;
        private SpriteRenderer effectRenderer;
        private float elapsed;
        private float pace = 1f;

        private void Awake() => weaponRenderer = GetComponent<SpriteRenderer>();

        /// <summary>무기의 부모 기준 위치와 회전에서 재생을 시작합니다.</summary>
        public void Play(Vector3 localPosition, Quaternion localRotation, float speedPace)
        {
            // 분신의 무기처럼 숨겨진 무기는 궤적도 그리지 않습니다.
            if (frames == null || frames.Length == 0 || !weaponRenderer.enabled) return;
            if (effectRenderer == null)
            {
                var effect = new GameObject("SwingEffect");
                effect.transform.SetParent(transform.parent, false);
                effectRenderer = effect.AddComponent<SpriteRenderer>();
                effectRenderer.sharedMaterial = weaponRenderer.sharedMaterial;
            }

            pace = Mathf.Max(0.1f, speedPace);
            elapsed = 0f;
            effectRenderer.color = tint;
            effectRenderer.transform.localPosition = localPosition;
            effectRenderer.transform.localRotation = localRotation;
            effectRenderer.transform.localScale = transform.localScale * sizeRatio;
            effectRenderer.enabled = true;
            Draw(0);
        }

        private void LateUpdate()
        {
            if (effectRenderer == null || !effectRenderer.enabled) return;
            int frame = Mathf.FloorToInt(elapsed * pace / frameTime);
            if (frame >= frames.Length)
            {
                effectRenderer.enabled = false;
                return;
            }
            Draw(frame);
            elapsed += Time.deltaTime;
        }

        private void Draw(int frame)
        {
            effectRenderer.sprite = frames[frame];
            effectRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            effectRenderer.sortingOrder = weaponRenderer.sortingOrder + sortingOffset;
        }

        private void OnDisable()
        {
            if (effectRenderer != null) effectRenderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (effectRenderer != null) Destroy(effectRenderer.gameObject);
        }
    }
}

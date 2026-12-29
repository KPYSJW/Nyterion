using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.HUD
{
    /// <summary>
    /// 무법자 리볼버의 탄창 상태를 화면 오른쪽 아래에 표시하는 전용 탄약 HUD입니다.
    /// 위에서부터 탄을 소모하며 탄창 크기 변경에 맞춰 칸 수를 동적으로 조정합니다.
    /// </summary>
    public class OutlawAmmoHUD : MonoBehaviour
    {
        private const float CapWidthPixels = 20f;
        private const float CapHeightPixels = 7f;
        private const float BulletWidthPixels = 16f;
        private const float BulletHeightPixels = 6f;
        private const float EffectWidthPixels = 32f;
        private const float EffectHeightPixels = 10f;

        private sealed class AmmoSlotView
        {
            public RectTransform Root;
            public Image BulletImage;
            public Image EffectImage;
            public Sprite[] ActiveFrames;
            public float[] ActiveDurations;
            public float Elapsed;
            public bool IsPlayingEffect;
        }

        [Header("레이아웃 참조")]
        [SerializeField] private RectTransform panelRoot;
        [SerializeField] private RectTransform capTopRect;
        [SerializeField] private Image capTopImage;
        [SerializeField] private RectTransform capBottomRect;
        [SerializeField] private Image capBottomImage;
        [SerializeField] private RectTransform slotsContainer;

        [Header("스프라이트")]
        [SerializeField] private Sprite capTopSprite;
        [SerializeField] private Sprite capBottomSprite;
        [SerializeField] private Sprite ammoFullSprite;
        [SerializeField] private Sprite ammoEmptySprite;

        [Header("소모·장전 연출 프레임")]
        [SerializeField] private Sprite[] spendFrames;
        [SerializeField] private float[] spendFrameDurations = { 0.04f, 0.05f, 0.05f, 0.06f };
        [SerializeField] private Sprite[] loadFrames;
        [SerializeField] private float[] loadFrameDurations = { 0.04f, 0.04f, 0.05f, 0.05f };

        [Header("표시 배율")]
        [SerializeField, Min(1f)] private float pixelScale = 4f;

        private readonly List<AmmoSlotView> slotViews = new List<AmmoSlotView>();
        private int displayedFullCount;

        public int SlotCount => slotViews.Count;
        public int DisplayedFullCount => displayedFullCount;

        public bool IsSlotEffectPlaying(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < slotViews.Count && slotViews[slotIndex].IsPlayingEffect;
        }

        public void SetVisible(bool visible)
        {
            if (!visible)
            {
                StopAllSlotEffects();
            }

            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }

        public void SyncAmmo(int currentAmmo, int magazineSize, bool stopEffects = false)
        {
            int clampedSize = Mathf.Max(1, magazineSize);
            int clampedAmmo = Mathf.Clamp(currentAmmo, 0, clampedSize);

            EnsureSlotCount(clampedSize);

            if (stopEffects)
            {
                StopAllSlotEffects();
            }

            int emptyCount = clampedSize - clampedAmmo;
            for (int i = 0; i < slotViews.Count; i++)
            {
                bool isFull = i >= emptyCount;
                slotViews[i].BulletImage.sprite = isFull ? ammoFullSprite : ammoEmptySprite;
            }

            displayedFullCount = clampedAmmo;
        }

        public void OnAmmoSpent(int spentSlotIndex, int currentAmmo, int magazineSize)
        {
            SyncAmmo(currentAmmo, magazineSize, false);
            PlaySlotEffect(spentSlotIndex, spendFrames, spendFrameDurations);
        }

        public void OnReloadCompleted(int previousAmmo, int currentAmmo, int magazineSize)
        {
            int clampedSize = Mathf.Max(1, magazineSize);
            int clampedPrev = Mathf.Clamp(previousAmmo, 0, clampedSize);
            int clampedCurrent = Mathf.Clamp(currentAmmo, 0, clampedSize);

            SyncAmmo(clampedCurrent, clampedSize, false);

            int firstRefilled = clampedSize - clampedCurrent;
            int lastRefilledExclusive = clampedSize - clampedPrev;
            for (int i = firstRefilled; i < lastRefilledExclusive; i++)
            {
                PlaySlotEffect(i, loadFrames, loadFrameDurations);
            }
        }

        private void Update()
        {
            TickEffects(Time.deltaTime);
        }

        public void TickEffects(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            for (int i = 0; i < slotViews.Count; i++)
            {
                AmmoSlotView slot = slotViews[i];
                if (!slot.IsPlayingEffect) continue;

                slot.Elapsed += deltaTime;
                int frameCount = slot.ActiveFrames != null ? slot.ActiveFrames.Length : 0;
                if (frameCount == 0)
                {
                    StopSlotEffect(slot);
                    continue;
                }

                float accumulated = 0f;
                bool active = false;
                for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    float duration = slot.ActiveDurations != null && frameIndex < slot.ActiveDurations.Length
                        ? Mathf.Max(0.005f, slot.ActiveDurations[frameIndex])
                        : 0.05f;
                    accumulated += duration;
                    if (slot.Elapsed < accumulated)
                    {
                        slot.EffectImage.sprite = slot.ActiveFrames[frameIndex];
                        active = true;
                        break;
                    }
                }

                if (!active)
                {
                    StopSlotEffect(slot);
                }
            }
        }

        private void EnsureSlotCount(int magazineSize)
        {
            if (panelRoot == null || slotsContainer == null) return;

            float scale = Mathf.Max(1f, pixelScale);
            float totalHeight = (CapHeightPixels + magazineSize * BulletHeightPixels + CapHeightPixels) * scale;
            panelRoot.sizeDelta = new Vector2(CapWidthPixels * scale, totalHeight);

            if (capTopRect != null)
            {
                capTopRect.anchorMin = new Vector2(0.5f, 1f);
                capTopRect.anchorMax = new Vector2(0.5f, 1f);
                capTopRect.pivot = new Vector2(0.5f, 1f);
                capTopRect.sizeDelta = new Vector2(CapWidthPixels * scale, CapHeightPixels * scale);
                capTopRect.anchoredPosition = Vector2.zero;
            }
            if (capTopImage != null && capTopSprite != null)
            {
                capTopImage.sprite = capTopSprite;
                capTopImage.raycastTarget = false;
            }

            if (capBottomRect != null)
            {
                capBottomRect.anchorMin = new Vector2(0.5f, 1f);
                capBottomRect.anchorMax = new Vector2(0.5f, 1f);
                capBottomRect.pivot = new Vector2(0.5f, 1f);
                capBottomRect.sizeDelta = new Vector2(CapWidthPixels * scale, CapHeightPixels * scale);
                capBottomRect.anchoredPosition = new Vector2(0f, -(CapHeightPixels + magazineSize * BulletHeightPixels) * scale);
            }
            if (capBottomImage != null && capBottomSprite != null)
            {
                capBottomImage.sprite = capBottomSprite;
                capBottomImage.raycastTarget = false;
            }

            if (slotViews.Count == magazineSize) return;

            for (int i = slotsContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = slotsContainer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            slotViews.Clear();

            for (int i = 0; i < magazineSize; i++)
            {
                GameObject slotObj = new GameObject($"AmmoSlot_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                slotObj.layer = gameObject.layer;
                RectTransform slotRect = slotObj.GetComponent<RectTransform>();
                slotRect.SetParent(slotsContainer, false);
                slotRect.anchorMin = new Vector2(0.5f, 1f);
                slotRect.anchorMax = new Vector2(0.5f, 1f);
                slotRect.pivot = new Vector2(0.5f, 1f);
                slotRect.sizeDelta = new Vector2(BulletWidthPixels * scale, BulletHeightPixels * scale);
                slotRect.anchoredPosition = new Vector2(0f, -(CapHeightPixels + i * BulletHeightPixels) * scale);

                Image bulletImage = slotObj.GetComponent<Image>();
                bulletImage.sprite = ammoFullSprite;
                bulletImage.color = Color.white;
                bulletImage.raycastTarget = false;
                bulletImage.preserveAspect = false;

                GameObject effectObj = new GameObject("Effect", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                effectObj.layer = gameObject.layer;
                RectTransform effectRect = effectObj.GetComponent<RectTransform>();
                effectRect.SetParent(slotRect, false);
                effectRect.anchorMin = new Vector2(0.5f, 0.5f);
                effectRect.anchorMax = new Vector2(0.5f, 0.5f);
                effectRect.pivot = new Vector2(0.5f, 0.5f);
                effectRect.sizeDelta = new Vector2(EffectWidthPixels * scale, EffectHeightPixels * scale);
                effectRect.anchoredPosition = Vector2.zero;

                Image effectImage = effectObj.GetComponent<Image>();
                effectImage.color = Color.white;
                effectImage.raycastTarget = false;
                effectImage.preserveAspect = false;
                effectImage.enabled = false;

                slotViews.Add(new AmmoSlotView
                {
                    Root = slotRect,
                    BulletImage = bulletImage,
                    EffectImage = effectImage
                });
            }
        }

        private void PlaySlotEffect(int slotIndex, Sprite[] frames, float[] durations)
        {
            if (slotIndex < 0 || slotIndex >= slotViews.Count) return;
            if (frames == null || frames.Length == 0) return;

            AmmoSlotView slot = slotViews[slotIndex];
            slot.ActiveFrames = frames;
            slot.ActiveDurations = durations;
            slot.Elapsed = 0f;
            slot.IsPlayingEffect = true;
            slot.EffectImage.sprite = frames[0];
            slot.EffectImage.enabled = true;
        }

        private void StopAllSlotEffects()
        {
            for (int i = 0; i < slotViews.Count; i++)
            {
                StopSlotEffect(slotViews[i]);
            }
        }

        private static void StopSlotEffect(AmmoSlotView slot)
        {
            slot.IsPlayingEffect = false;
            slot.Elapsed = 0f;
            slot.ActiveFrames = null;
            slot.ActiveDurations = null;
            if (slot.EffectImage != null)
            {
                slot.EffectImage.enabled = false;
                slot.EffectImage.sprite = null;
            }
        }
    }
}

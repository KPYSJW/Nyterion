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
            public Sprite OverrideFullSprite;
            public Sprite[] OverrideSpendFrames;
            public Sprite[] OverrideLoadFrames;
            public Sprite[] OverrideShineFrames;
            public Sprite[] ActiveFrames;
            public float[] ActiveDurations;
            public float Elapsed;
            public bool IsPlayingEffect;
            public bool IsShining;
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

        [Header("등급 반짝임 연출")]
        [SerializeField, Min(0.1f), Tooltip("전설 등급 탄약 반짝임이 다시 시작되기까지의 간격(초)입니다.")]
        private float shineInterval = 4f;
        [SerializeField, Min(0f), Tooltip("위 칸부터 다음 칸으로 반짝임이 번지는 지연 시간(초)입니다.")]
        private float shineSlotDelay = 0.06f;
        [SerializeField, Min(0.01f), Tooltip("반짝임 애니메이션의 프레임당 재생 시간(초)입니다.")]
        private float shineFrameDuration = 0.05f;

        [Header("표시 배율")]
        [SerializeField, Min(1f)] private float pixelScale = 4f;

        private readonly List<AmmoSlotView> slotViews = new List<AmmoSlotView>();
        private int displayedFullCount;

        private Sprite activeFullSprite;
        private Sprite activeEmptySprite;
        private Sprite[] activeSpendFrames;
        private Sprite[] activeLoadFrames;
        private Sprite[] activeShineFrames;

        private float shineWaitTimer;
        private float shineWaveElapsed;
        private bool isShineWaveActive;

        private Sprite ResolvedFullSprite => activeFullSprite != null ? activeFullSprite : ammoFullSprite;
        private Sprite ResolvedEmptySprite => activeEmptySprite != null ? activeEmptySprite : ammoEmptySprite;
        private Sprite[] ResolvedSpendFrames => activeSpendFrames != null && activeSpendFrames.Length > 0 ? activeSpendFrames : spendFrames;
        private Sprite[] ResolvedLoadFrames => activeLoadFrames != null && activeLoadFrames.Length > 0 ? activeLoadFrames : loadFrames;

        public int SlotCount => slotViews.Count;
        public int DisplayedFullCount => displayedFullCount;
        public bool HasShine => HasAnyShineFrames();
        public bool IsShinePlaying => isShineWaveActive;

        public Sprite GetSlotBulletSprite(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < slotViews.Count ? slotViews[slotIndex].BulletImage.sprite : null;
        }

        public Sprite GetSlotEffectSprite(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < slotViews.Count && slotViews[slotIndex].EffectImage != null
                ? slotViews[slotIndex].EffectImage.sprite
                : null;
        }

        public bool IsSlotEffectPlaying(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < slotViews.Count && slotViews[slotIndex].IsPlayingEffect;
        }

        /// <summary>특정 탄약 칸의 속성별 그림을 설정합니다. 비어 있는 항목은 현재 등급의 기본 그림을 사용합니다.</summary>
        public void SetSlotSprites(
            int slotIndex,
            Sprite fullSprite,
            Sprite[] slotSpendFrames,
            Sprite[] slotLoadFrames,
            Sprite[] slotShineFrames)
        {
            if (slotIndex < 0 || slotIndex >= slotViews.Count) return;

            AmmoSlotView slot = slotViews[slotIndex];
            slot.OverrideFullSprite = fullSprite;
            slot.OverrideSpendFrames = slotSpendFrames != null && slotSpendFrames.Length > 0 ? slotSpendFrames : null;
            slot.OverrideLoadFrames = slotLoadFrames != null && slotLoadFrames.Length > 0 ? slotLoadFrames : null;
            slot.OverrideShineFrames = slotShineFrames != null && slotShineFrames.Length > 0 ? slotShineFrames : null;

            int emptyCount = slotViews.Count - Mathf.Clamp(displayedFullCount, 0, slotViews.Count);
            if (slotIndex >= emptyCount && !slot.IsShining)
            {
                slot.BulletImage.sprite = ResolveSlotFullSprite(slot);
            }
        }

        /// <summary>모든 탄약 칸의 개별 그림 재정의를 해제하고 기본 등급 그림으로 되돌립니다.</summary>
        public void ClearAllSlotSprites()
        {
            for (int i = 0; i < slotViews.Count; i++)
            {
                AmmoSlotView slot = slotViews[i];
                slot.OverrideFullSprite = null;
                slot.OverrideSpendFrames = null;
                slot.OverrideLoadFrames = null;
                slot.OverrideShineFrames = null;
            }
        }

        private Sprite ResolveSlotFullSprite(AmmoSlotView slot)
        {
            return slot != null && slot.OverrideFullSprite != null ? slot.OverrideFullSprite : ResolvedFullSprite;
        }

        private Sprite[] ResolveSlotSpendFrames(AmmoSlotView slot)
        {
            return slot != null && slot.OverrideSpendFrames != null && slot.OverrideSpendFrames.Length > 0
                ? slot.OverrideSpendFrames
                : ResolvedSpendFrames;
        }

        private Sprite[] ResolveSlotLoadFrames(AmmoSlotView slot)
        {
            return slot != null && slot.OverrideLoadFrames != null && slot.OverrideLoadFrames.Length > 0
                ? slot.OverrideLoadFrames
                : ResolvedLoadFrames;
        }

        private Sprite[] ResolveSlotShineFrames(AmmoSlotView slot)
        {
            return slot != null && slot.OverrideShineFrames != null && slot.OverrideShineFrames.Length > 0
                ? slot.OverrideShineFrames
                : activeShineFrames;
        }

        private bool HasAnyShineFrames()
        {
            if (activeShineFrames != null && activeShineFrames.Length > 0) return true;
            for (int i = 0; i < slotViews.Count; i++)
            {
                if (slotViews[i].OverrideShineFrames != null && slotViews[i].OverrideShineFrames.Length > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>무기 등급에 맞는 탄약 HUD 그림을 설정합니다. 비어 있는 항목은 프리팹 기본 그림을 사용합니다.</summary>
        public void SetTierSprites(
            Sprite fullSprite,
            Sprite emptySprite,
            Sprite[] tierSpendFrames,
            Sprite[] tierLoadFrames,
            Sprite[] tierShineFrames)
        {
            Sprite nextFull = fullSprite != null ? fullSprite : ammoFullSprite;
            Sprite nextEmpty = emptySprite != null ? emptySprite : ammoEmptySprite;
            Sprite[] nextSpend = tierSpendFrames != null && tierSpendFrames.Length > 0 ? tierSpendFrames : spendFrames;
            Sprite[] nextLoad = tierLoadFrames != null && tierLoadFrames.Length > 0 ? tierLoadFrames : loadFrames;
            Sprite[] nextShine = tierShineFrames != null && tierShineFrames.Length > 0 ? tierShineFrames : null;

            bool changed =
                nextFull != ResolvedFullSprite ||
                nextEmpty != ResolvedEmptySprite ||
                !ReferenceEquals(nextSpend, ResolvedSpendFrames) ||
                !ReferenceEquals(nextLoad, ResolvedLoadFrames) ||
                !ReferenceEquals(nextShine, activeShineFrames);

            activeFullSprite = nextFull;
            activeEmptySprite = nextEmpty;
            activeSpendFrames = nextSpend;
            activeLoadFrames = nextLoad;
            activeShineFrames = nextShine;

            if (!changed) return;

            StopAllSlotEffects();
            ResetShine();
            RedrawAllSlots();
        }

        public void SetVisible(bool visible)
        {
            if (!visible)
            {
                StopAllSlotEffects();
                ResetShine();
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
                ResetShine();
            }

            Sprite emptySprite = ResolvedEmptySprite;
            int emptyCount = clampedSize - clampedAmmo;
            for (int i = 0; i < slotViews.Count; i++)
            {
                AmmoSlotView slot = slotViews[i];
                bool isFull = i >= emptyCount;
                if (!isFull)
                {
                    slot.IsShining = false;
                    slot.BulletImage.sprite = emptySprite;
                }
                else if (!slot.IsShining || stopEffects)
                {
                    slot.BulletImage.sprite = ResolveSlotFullSprite(slot);
                }
            }

            displayedFullCount = clampedAmmo;
        }

        public void OnAmmoSpent(int spentSlotIndex, int currentAmmo, int magazineSize)
        {
            SyncAmmo(currentAmmo, magazineSize, false);
            AmmoSlotView slot = spentSlotIndex >= 0 && spentSlotIndex < slotViews.Count ? slotViews[spentSlotIndex] : null;
            PlaySlotEffect(spentSlotIndex, ResolveSlotSpendFrames(slot), spendFrameDurations);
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
                PlaySlotEffect(i, ResolveSlotLoadFrames(slotViews[i]), loadFrameDurations);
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

            TickShine(deltaTime);
        }

        private void TickShine(float deltaTime)
        {
            int slotCount = slotViews.Count;
            if (!HasAnyShineFrames() || slotCount == 0) return;

            float interval = Mathf.Max(0.1f, shineInterval);
            if (!isShineWaveActive)
            {
                shineWaitTimer += deltaTime;
                if (shineWaitTimer < interval) return;

                shineWaveElapsed = shineWaitTimer - interval;
                shineWaitTimer = 0f;
                isShineWaveActive = true;
            }
            else
            {
                shineWaveElapsed += deltaTime;
            }

            int emptyCount = slotCount - Mathf.Clamp(displayedFullCount, 0, slotCount);
            float frameDuration = Mathf.Max(0.01f, shineFrameDuration);
            float delay = Mathf.Max(0f, shineSlotDelay);
            float waveTotalDuration = 0f;
            Sprite emptySprite = ResolvedEmptySprite;

            for (int i = 0; i < slotCount; i++)
            {
                AmmoSlotView slot = slotViews[i];
                Sprite[] slotShineFrames = ResolveSlotShineFrames(slot);
                int slotFrameCount = slotShineFrames != null ? slotShineFrames.Length : 0;
                float slotDuration = slotFrameCount * frameDuration;
                if (slotFrameCount > 0)
                {
                    float slotEnd = i * delay + slotDuration;
                    if (slotEnd > waveTotalDuration) waveTotalDuration = slotEnd;
                }

                bool isFull = i >= emptyCount;
                if (!isFull)
                {
                    if (slot.IsShining)
                    {
                        slot.IsShining = false;
                        slot.BulletImage.sprite = emptySprite;
                    }
                    continue;
                }

                Sprite slotFullSprite = ResolveSlotFullSprite(slot);
                if (slot.IsPlayingEffect || slotFrameCount == 0)
                {
                    if (slot.IsShining)
                    {
                        slot.IsShining = false;
                        slot.BulletImage.sprite = slotFullSprite;
                    }
                    continue;
                }

                float localTime = shineWaveElapsed - i * delay;
                if (localTime >= 0f && localTime < slotDuration)
                {
                    int frameIndex = Mathf.Clamp(Mathf.FloorToInt(localTime / frameDuration), 0, slotFrameCount - 1);
                    Sprite shineSprite = slotShineFrames[frameIndex];
                    if (shineSprite != null)
                    {
                        slot.BulletImage.sprite = shineSprite;
                        slot.IsShining = true;
                    }
                }
                else if (slot.IsShining)
                {
                    slot.IsShining = false;
                    slot.BulletImage.sprite = slotFullSprite;
                }
            }

            if (waveTotalDuration <= 0f || shineWaveElapsed >= waveTotalDuration)
            {
                isShineWaveActive = false;
                shineWaveElapsed = 0f;
                shineWaitTimer = 0f;
            }
        }

        private void RedrawAllSlots()
        {
            if (slotViews.Count == 0) return;

            Sprite emptySprite = ResolvedEmptySprite;
            int emptyCount = slotViews.Count - Mathf.Clamp(displayedFullCount, 0, slotViews.Count);
            for (int i = 0; i < slotViews.Count; i++)
            {
                AmmoSlotView slot = slotViews[i];
                slot.IsShining = false;
                slot.BulletImage.sprite = i >= emptyCount ? ResolveSlotFullSprite(slot) : emptySprite;
            }
        }

        private void ResetShine()
        {
            shineWaitTimer = 0f;
            shineWaveElapsed = 0f;
            isShineWaveActive = false;

            if (slotViews.Count == 0) return;

            Sprite emptySprite = ResolvedEmptySprite;
            int emptyCount = slotViews.Count - Mathf.Clamp(displayedFullCount, 0, slotViews.Count);
            for (int i = 0; i < slotViews.Count; i++)
            {
                AmmoSlotView slot = slotViews[i];
                if (!slot.IsShining) continue;
                slot.IsShining = false;
                slot.BulletImage.sprite = i >= emptyCount ? ResolveSlotFullSprite(slot) : emptySprite;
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

            ResetShine();

            for (int i = slotsContainer.childCount - 1; i >= 0; i--)
            {
                GameObject child = slotsContainer.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            slotViews.Clear();

            Sprite fullSprite = ResolvedFullSprite;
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
                bulletImage.sprite = fullSprite;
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
            if (slot.IsShining)
            {
                slot.IsShining = false;
                int emptyCount = slotViews.Count - Mathf.Clamp(displayedFullCount, 0, slotViews.Count);
                slot.BulletImage.sprite = slotIndex >= emptyCount ? ResolveSlotFullSprite(slot) : ResolvedEmptySprite;
            }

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

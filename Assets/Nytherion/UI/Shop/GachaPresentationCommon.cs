using System;
using Nytherion.Core.Enums;
using Nytherion.UI.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.Shop
{
    public interface IGachaSlotInteractionHandler
    {
        void HandleSlotPointerEnter(int index);
        void HandleSlotPointerExit(int index);
        void HandleSlotPointerClick(int index);
    }

    public readonly struct HighRevealTimings
    {
        public readonly float BurstStart;
        public readonly float CardShow;
        public readonly float NameShow;
        public readonly float CompleteTime;

        public HighRevealTimings(float burstStart, float cardShow, float nameShow, float completeTime)
        {
            BurstStart = burstStart;
            CardShow = cardShow;
            NameShow = nameShow;
            CompleteTime = completeTime;
        }
    }

    /// <summary>
    /// 장비 뽑기(별 구슬)와 유물 뽑기(달빛 룬 석판)가 함께 쓰는 연출 계산·고등급 공개·재질 관리 공용 유틸리티.
    /// 시간표(u, gatherStart, landedTime 등)와 칸 수·좌표를 인자로 받아 장비 뽑기 동작을 바꾸지 않고 재사용한다.
    /// </summary>
    public static class GachaPresentationCommon
    {
        public const float DotScale = 8f;
        public const float UiDotScale = 5f;
        public const float RevealScale = 7.5f;
        public const float WhiteFlashDuration = 0.15f;

        public const float HighFrameDuration = 0.05f;
        public const float HighFrameEpsilon = 0.01f;
        public const float HighCardRevealDuration = 0.25f;
        public const float HighDimmerMaxAlpha = 0.74f;
        public const float HighDimmerFadeInDuration = 0.40f;
        public const float HighDimmerFadeOutLead = 0.45f;
        public const float HighDimmerFadeOutDuration = 0.42f;
        public const int OpenCoreStartBurstFrame = 3;
        public const int OpenCoreEndBurstFrame = 17; // 3~16번(14장)

        public static readonly Color HighEpicFlashColor = new Color32(0xF3, 0xA8, 0xFF, 255);      // #f3a8ff
        public static readonly Color HighLegendaryFlashColor = new Color32(0xFF, 0xE8, 0x73, 255); // #ffe873

        public static readonly Vector2Int[] LegendaryShakeDots =
        {
            new Vector2Int(0, 2), new Vector2Int(-2, -2), new Vector2Int(2, 1),
            new Vector2Int(-1, 2), new Vector2Int(1, -1), new Vector2Int(-1, 1),
            new Vector2Int(0, -1), new Vector2Int(0, 0)
        };

        public static readonly Vector2Int[] EpicShakeDots =
        {
            new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(0, -1), new Vector2Int(0, 0)
        };

        public static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        public static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");

        /// <summary>
        /// Linear 색 공간에서 검은 반투명 막이 감마 합성 시안과 같은 어둡기로 보이도록 알파를 변환한다.
        /// Gamma 색 공간에서는 입력 값을 그대로 돌려준다.
        /// </summary>
        public static float ConvertDimmerAlphaForColorSpace(float gammaAlpha)
        {
            float clamped = Mathf.Clamp01(gammaAlpha);
            if (QualitySettings.activeColorSpace != ColorSpace.Linear || clamped <= 0f || clamped >= 1f)
            {
                return clamped;
            }
            return 1f - Mathf.Pow(1f - clamped, 2.2f);
        }

        /// <summary>
        /// Linear 색 공간에서 어두운 배경 위 밝은 빛무리(Glow)의 코드 알파가 감마 합성과 같은 밝기로 보이도록 변환한다.
        /// Gamma 색 공간에서는 입력 값을 그대로 돌려준다.
        /// </summary>
        public static float ConvertGlowAlphaForColorSpace(float gammaAlpha)
        {
            float clamped = Mathf.Clamp01(gammaAlpha);
            if (QualitySettings.activeColorSpace != ColorSpace.Linear || clamped <= 0f || clamped >= 1f)
            {
                return clamped;
            }
            return Mathf.Pow(clamped, 2.2f);
        }

        public static HighRevealTimings GetHighRevealTimings(Rarity rarity)
        {
            return rarity >= Rarity.Legendary
                ? new HighRevealTimings(1.50f, 2.35f, 2.55f, 3.35f)
                : new HighRevealTimings(1.20f, 1.30f, 2.30f, 2.90f);
        }

        public static float EaseOutCubic(float u)
        {
            float clamped = Mathf.Clamp01(u);
            float inv = 1f - clamped;
            return 1f - inv * inv * inv;
        }

        public static Vector2 ComputeBurstShakePx(float t, float burstTime, int highestTier, bool isDrawing, float dotScale = DotScale)
        {
            if (!isDrawing || highestTier <= 0 || t < burstTime) return Vector2.zero;
            float duration = highestTier == 2 ? 0.35f : 0.20f;
            if (t >= burstTime + duration) return Vector2.zero;

            int k = Mathf.RoundToInt((t - burstTime) * 20f);
            Vector2Int dot = highestTier == 2
                ? LegendaryShakeDots[Mathf.Clamp(k, 0, LegendaryShakeDots.Length - 1)]
                : EpicShakeDots[Mathf.Clamp(k, 0, EpicShakeDots.Length - 1)];
            return new Vector2(dot.x * dotScale, -dot.y * dotScale);
        }

        public static float ComputeDrawDimmerAlpha(
            float t,
            bool isDrawing,
            float gatherStartTime,
            float burstTime,
            float fallStartOffset,
            float landedTime)
        {
            if (!isDrawing) return 0f;

            float dim = 0f;
            if (t < burstTime && t > gatherStartTime)
            {
                float span = Mathf.Max(0.0001f, burstTime - gatherStartTime);
                dim = 0.4f * Mathf.Clamp01((t - gatherStartTime) / span);
            }
            else if (t >= burstTime && t < burstTime + 1.6f)
            {
                float e = t - burstTime;
                dim = 0.4f + 0.05f * Mathf.Clamp01(e / 0.3f);
            }
            else if (t >= burstTime + 1.6f && t < landedTime)
            {
                float d0 = burstTime + fallStartOffset;
                dim = 0.45f * (1f - Mathf.Clamp01((t - d0 - 0.3f) / 0.4f));
            }
            return ConvertDimmerAlphaForColorSpace(dim);
        }

        public static float ComputeHighRevealDimmerAlpha(float t, float earliestStart, float latestEnd)
        {
            float fadeIn = EaseOutCubic((t - earliestStart) / HighDimmerFadeInDuration);
            float fadeOut = Mathf.Clamp01((t - (latestEnd - HighDimmerFadeOutLead)) / HighDimmerFadeOutDuration);
            float dm = HighDimmerMaxAlpha * fadeIn * (1f - fadeOut);
            return ConvertDimmerAlphaForColorSpace(Mathf.Max(0f, dm));
        }

        public static Color ComputeWhiteFlashColor(float t, bool isDrawing, float burstTime)
        {
            if (isDrawing && t >= burstTime && t < burstTime + WhiteFlashDuration)
            {
                float gammaAlpha = (150f / 255f) * (1f - (t - burstTime) / WhiteFlashDuration);
                float a = ConvertGlowAlphaForColorSpace(gammaAlpha);
                return new Color(1f, 250f / 255f, 230f / 255f, a);
            }
            return Color.clear;
        }

        public static Sprite SampleFrameByTime(Sprite[] frames, float elapsed, float frameDuration = HighFrameDuration, float epsilon = 0f)
        {
            if (frames == null || frames.Length == 0 || elapsed < 0f) return null;
            int idx = Mathf.FloorToInt(elapsed / frameDuration + epsilon);
            if (idx < 0 || idx >= frames.Length) return null;
            return frames[idx];
        }

        public static void RenderHighRevealBurstAndCore(
            bool activeNow,
            float elapsed,
            float burstStart,
            bool isLegendary,
            Vector2 center,
            Image fgImg,
            Image coreImg,
            Sprite[] revealEpicFrames,
            Sprite[] revealLegendaryFrames,
            Sprite[] openCoreLegendaryFrames)
        {
            int burstFrameIdx = -1;
            if (activeNow && elapsed >= burstStart)
            {
                burstFrameIdx = Mathf.FloorToInt((elapsed - burstStart) / HighFrameDuration + HighFrameEpsilon);
            }

            if (fgImg != null)
            {
                Sprite[] burstFrames = isLegendary ? revealLegendaryFrames : revealEpicFrames;
                if (burstFrameIdx >= 0 && burstFrames != null && burstFrameIdx < burstFrames.Length && burstFrames[burstFrameIdx] != null)
                {
                    Sprite sp = burstFrames[burstFrameIdx];
                    fgImg.sprite = sp;
                    fgImg.rectTransform.anchoredPosition = center;
                    fgImg.rectTransform.sizeDelta = sp.rect.size * RevealScale;
                    fgImg.enabled = true;
                }
                else
                {
                    fgImg.enabled = false;
                }
            }

            if (coreImg != null)
            {
                if (isLegendary && burstFrameIdx >= OpenCoreStartBurstFrame && burstFrameIdx < OpenCoreEndBurstFrame &&
                    openCoreLegendaryFrames != null)
                {
                    int coreIdx = burstFrameIdx - OpenCoreStartBurstFrame;
                    if (coreIdx >= 0 && coreIdx < openCoreLegendaryFrames.Length && openCoreLegendaryFrames[coreIdx] != null)
                    {
                        Sprite sp = openCoreLegendaryFrames[coreIdx];
                        coreImg.sprite = sp;
                        coreImg.rectTransform.anchoredPosition = center;
                        coreImg.rectTransform.sizeDelta = sp.rect.size * RevealScale;
                        coreImg.enabled = true;
                    }
                    else
                    {
                        coreImg.enabled = false;
                    }
                }
                else
                {
                    coreImg.enabled = false;
                }
            }
        }

        public static void ApplyOverlayCardFlash(
            float elapsed,
            float cardShowTime,
            bool isLegendary,
            Image cardBg,
            Image cardIcon,
            ref Material flashMatSlot,
            ref Shader cachedFlashShader)
        {
            float k = 1f - Mathf.Clamp01((elapsed - cardShowTime) / HighCardRevealDuration);
            if (k > 0.0001f)
            {
                Color flashColor = k >= 0.6f ? Color.white : (isLegendary ? HighLegendaryFlashColor : HighEpicFlashColor);
                float amount = k * 0.95f;
                Material mat = EnsureFlashMaterial(ref flashMatSlot, ref cachedFlashShader);
                if (mat != null)
                {
                    mat.SetColor(FlashColorId, flashColor);
                    mat.SetFloat(FlashAmountId, amount);
                    if (cardBg != null) cardBg.material = mat;
                    if (cardIcon != null) cardIcon.material = mat;
                }
            }
            else
            {
                ClearOverlayCardFlash(cardBg, cardIcon);
            }
        }

        public static void ClearOverlayCardFlash(Image cardBg, Image cardIcon)
        {
            if (cardBg != null && cardBg.material != null) cardBg.material = null;
            if (cardIcon != null && cardIcon.material != null) cardIcon.material = null;
        }

        public static Material EnsureFlashMaterial(ref Material slot, ref Shader cachedFlashShader)
        {
            if (slot != null) return slot;
            if (cachedFlashShader == null)
            {
                cachedFlashShader = Shader.Find("Custom/SpriteFlash");
            }
            if (cachedFlashShader == null) return null;
            slot = new Material(cachedFlashShader) { hideFlags = HideFlags.DontSave };
            return slot;
        }

        public static void DestroyMaterialSafe(ref Material mat)
        {
            if (mat == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(mat);
            else UnityEngine.Object.DestroyImmediate(mat);
            mat = null;
        }

        public static void FitTextToWidth(TextMeshProUGUI text, float maxWidth, float defaultSize, float minSize)
        {
            if (text == null) return;
            text.fontSize = defaultSize;
            float pref = text.GetPreferredValues(text.text).x;
            if (pref > maxWidth && pref > 0.01f)
            {
                text.fontSize = Mathf.Max(minSize, Mathf.Floor(defaultSize * (maxWidth / pref)));
            }
        }

        /// <summary>
        /// 전체 열기 예약 공용 로직.
        /// lowFirst=false (장비): 인덱스 순으로 interval 간격, 고등급은 첫 고등급 시각에 함께 시작.
        /// lowFirst=true (유물): 희귀 이하를 인덱스 순으로 interval 간격, 마지막 희귀 이하 뒤 highDelayAfterLow에 고등급을 함께 시작.
        /// </summary>
        public static int ScheduleOpenAll(
            int slotCount,
            float simTime,
            float interval,
            bool lowFirst,
            float highDelayAfterLow,
            Func<int, bool> isHighRarity,
            bool[] slotOpenStarted,
            float[] slotOpenStartTimes,
            bool[] slotOpenFinished)
        {
            int scheduled = 0;
            if (!lowFirst)
            {
                float highSharedStart = -1f;
                for (int i = 0; i < slotCount; i++)
                {
                    if (slotOpenStarted[i]) continue;
                    slotOpenStarted[i] = true;
                    slotOpenFinished[i] = false;
                    if (isHighRarity(i))
                    {
                        if (highSharedStart < 0f)
                        {
                            highSharedStart = simTime + scheduled * interval;
                        }
                        slotOpenStartTimes[i] = highSharedStart;
                    }
                    else
                    {
                        slotOpenStartTimes[i] = simTime + scheduled * interval;
                    }
                    scheduled++;
                }
                return scheduled;
            }

            float lastLowStart = -1f;
            int lowOrder = 0;
            for (int i = 0; i < slotCount; i++)
            {
                if (slotOpenStarted[i] || isHighRarity(i)) continue;
                slotOpenStarted[i] = true;
                slotOpenFinished[i] = false;
                float start = simTime + lowOrder * interval;
                slotOpenStartTimes[i] = start;
                lastLowStart = start;
                lowOrder++;
                scheduled++;
            }

            float highStart = lastLowStart >= 0f ? lastLowStart + highDelayAfterLow : simTime;
            for (int i = 0; i < slotCount; i++)
            {
                if (slotOpenStarted[i] || !isHighRarity(i)) continue;
                slotOpenStarted[i] = true;
                slotOpenFinished[i] = false;
                slotOpenStartTimes[i] = highStart;
                scheduled++;
            }

            return scheduled;
        }
    }
}

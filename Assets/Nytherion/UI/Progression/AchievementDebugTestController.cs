#if UNITY_EDITOR || DEVELOPMENT_BUILD
// 임시 업적 테스트 컨트롤러 (에디터 및 개발 빌드 전용 — 추후 통째로 삭제 가능)
using System;
using System.Collections.Generic;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Progression;
using TMPro;
using UnityEngine;
using VContainer.Unity;

namespace Nytherion.UI.Progression
{
    /// <summary>
    /// 업적 책이 열려 있을 때 F11 / Shift+F11 / Ctrl+F11로 업적 진행·달성·되돌리기를 테스트하는 임시 클래스.
    /// 실제 저장 파일에 테스트 결과가 기록되지 않도록 ProgressionManager의 임시 스냅샷을 사용한다.
    /// </summary>
    public sealed class AchievementDebugTestController : IInitializable, ITickable, IDisposable
    {
        private const string IdleGuideText = "F11 진행 · Shift+F11 달성 · Ctrl+F11 되돌리기";
        private const string ActiveGuideText = "테스트 중 · 저장 안 됨 (Ctrl+F11 되돌리기)";
        private static readonly Color32 IdleColor = new Color32(220, 238, 240, 255);   // #dceef0
        private static readonly Color32 ActiveColor = new Color32(255, 217, 125, 255); // #ffd97d

        private readonly ProgressionManager progressionManager;
        private readonly MilestoneUIController milestoneUIController;
        private readonly GameSceneUIRefs uiRefs;

        private TextMeshProUGUI bannerText;
        private bool isInitialized;

        public AchievementDebugTestController(
            IProgressionManager progressionManager,
            MilestoneUIController milestoneUIController,
            GameSceneUIRefs uiRefs)
        {
            this.progressionManager = progressionManager as ProgressionManager;
            this.milestoneUIController = milestoneUIController;
            this.uiRefs = uiRefs;
        }

        public void Initialize()
        {
            if (isInitialized) return;
            isInitialized = true;

            CreateBanner();
            if (progressionManager != null)
            {
                progressionManager.OnProgressionDataLoaded += RefreshBanner;
            }
            RefreshBanner();
        }

        public void Tick()
        {
            if (milestoneUIController == null || progressionManager == null) return;

            bool open = milestoneUIController.IsOpen;
            if (bannerText != null && bannerText.gameObject.activeSelf != open)
            {
                bannerText.gameObject.SetActive(open);
            }

            if (!open) return;

            RefreshBanner();

            if (!Input.GetKeyDown(KeyCode.F11)) return;

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

            if (ctrl)
            {
                RevertTestState();
            }
            else if (shift)
            {
                CompleteTargetMilestone();
            }
            else
            {
                AdvanceTargetMilestoneQuarter();
            }
        }

        public MilestoneData ResolveTargetMilestone(MilestoneData overrideTarget = null)
        {
            if (overrideTarget != null) return overrideTarget;

            MilestoneData hovered = milestoneUIController != null ? milestoneUIController.HoveredMilestone : null;
            if (hovered != null) return hovered;

            if (progressionManager == null) return null;
            List<MilestoneData> all = progressionManager.GetAllMilestones();
            if (all == null) return null;

            for (int i = 0; i < all.Count; i++)
            {
                MilestoneData candidate = all[i];
                if (candidate != null && !progressionManager.IsMilestoneCompleted(candidate.milestoneID))
                {
                    return candidate;
                }
            }

            return null;
        }

        public bool AdvanceTargetMilestoneQuarter(MilestoneData overrideTarget = null)
        {
            if (progressionManager == null) return false;

            MilestoneData target = ResolveTargetMilestone(overrideTarget);
            if (target == null || progressionManager.IsMilestoneCompleted(target.milestoneID)) return false;

            progressionManager.BeginDebugTestSessionIfNeeded();
            int step = Mathf.Max(1, Mathf.CeilToInt(target.targetValue / 4f));
            progressionManager.AddProgress(target, step);
            RefreshBanner();
            return true;
        }

        public bool CompleteTargetMilestone(MilestoneData overrideTarget = null)
        {
            if (progressionManager == null) return false;

            MilestoneData target = ResolveTargetMilestone(overrideTarget);
            if (target == null || progressionManager.IsMilestoneCompleted(target.milestoneID)) return false;

            progressionManager.BeginDebugTestSessionIfNeeded();
            progressionManager.SetProgress(target, target.targetValue);
            RefreshBanner();
            return true;
        }

        public bool RevertTestState()
        {
            if (progressionManager == null) return false;

            bool reverted = progressionManager.RevertDebugTestSession();
            RefreshBanner();
            return reverted;
        }

        private void CreateBanner()
        {
            if (uiRefs == null || uiRefs.ProgressionMainPanel == null) return;

            var go = new GameObject("AchievementDebugTestBanner", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.layer = 5;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(uiRefs.ProgressionMainPanel.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 14f);
            rect.sizeDelta = new Vector2(1200f, 36f);

            bannerText = go.GetComponent<TextMeshProUGUI>();
            bannerText.font = uiRefs.ProgressionRegularFont != null
                ? uiRefs.ProgressionRegularFont
                : (uiRefs.ProgressionTitleText != null ? uiRefs.ProgressionTitleText.font : TMP_Settings.defaultFontAsset);
            bannerText.fontSize = 24f;
            bannerText.alignment = TextAlignmentOptions.Center;
            bannerText.enableWordWrapping = false;
            bannerText.raycastTarget = false;
            go.SetActive(false);
        }

        private void RefreshBanner()
        {
            if (bannerText == null) return;

            bool active = progressionManager != null && progressionManager.IsDebugTestSessionActive;
            bannerText.text = active ? ActiveGuideText : IdleGuideText;
            bannerText.color = active ? ActiveColor : IdleColor;
        }

        public void Dispose()
        {
            if (progressionManager != null)
            {
                progressionManager.OnProgressionDataLoaded -= RefreshBanner;
            }

            if (bannerText != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(bannerText.gameObject);
                else UnityEngine.Object.DestroyImmediate(bannerText.gameObject);
                bannerText = null;
            }
        }
    }
}
#endif

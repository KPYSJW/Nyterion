using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.UI.Relics.Gacha;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace Nytherion.UI.Controllers
{
    /// <summary>
    /// 유료 유물 상자 상호작용 시 열리는 유물 뽑기 전용 UI 컨트롤러.
    /// 상점 창(ShopUI)과 동일한 UIPanelBase 열기·닫기·입력 차단·DI 등록 방식을 사용한다.
    /// 닫혀 있을 때는 연출 뷰 오브젝트를 비활성화해 갱신 비용이 들지 않게 한다.
    /// </summary>
    public class RelicGachaUI : UIPanelBase, IInitializable
    {
        private GameSceneUIRefs gameSceneUIRefs;
        private GachaManager gachaManager;
        private CurrencyDataManager currencyDataManager;
        private EventManager eventManager;
        private RelicGachaPresentationView presentationView;

        [Inject]
        public void Construct(
            GameSceneUIRefs gameSceneUIRefs,
            GachaManager gachaManager,
            CurrencyDataManager currencyDataManager,
            EventManager eventManager)
        {
            this.gameSceneUIRefs = gameSceneUIRefs;
            this.gachaManager = gachaManager;
            this.currencyDataManager = currencyDataManager;
            this.eventManager = eventManager;

            if (gameSceneUIRefs != null)
            {
                if (controlledCanvasGroup == null)
                {
                    controlledCanvasGroup = gameSceneUIRefs.RelicGachaCanvasGroup;
                }
                presentationView = gameSceneUIRefs.RelicGachaPresentationView;
            }
        }

        protected override void Awake()
        {
            base.Awake();
        }

        public void Initialize()
        {
            if (controlledCanvasGroup == null)
            {
                controlledCanvasGroup = GetComponent<CanvasGroup>();
            }
            if (presentationView == null)
            {
                presentationView = GetComponentInChildren<RelicGachaPresentationView>(true);
            }

            if (presentationView != null)
            {
                if (gameSceneUIRefs != null && gameSceneUIRefs.RelicTooltip != null)
                {
                    presentationView.BindTooltip(gameSceneUIRefs.RelicTooltip);
                }
                presentationView.OnDrawRequested -= HandleDrawRequested;
                presentationView.OnDrawRequested += HandleDrawRequested;
                presentationView.OnCloseRequested -= Close;
                presentationView.OnCloseRequested += Close;
                presentationView.OnSoundRequested -= PlayUISound;
                presentationView.OnSoundRequested += PlayUISound;
                presentationView.gameObject.SetActive(false);
            }

            if (currencyDataManager != null)
            {
                currencyDataManager.OnDataChanged -= OnCurrencyDataChanged;
                currencyDataManager.OnDataChanged += OnCurrencyDataChanged;
            }

            if (eventManager != null)
            {
                eventManager.OnInteraction -= HandleOtherInteraction;
                eventManager.OnInteraction += HandleOtherInteraction;
            }

            Close();
        }

        public override void Open(bool closeOthers = true)
        {
            if (IsOpen || Time.timeScale <= 0f) return;

            base.Open(closeOthers);
            if (!IsOpen) return;

            if (presentationView != null)
            {
                presentationView.gameObject.SetActive(true);
                presentationView.ResetToIdle();
                SyncTokenSnapshot();
            }
        }

        public override void Close()
        {
            if (presentationView != null)
            {
                presentationView.Cleanup();
                presentationView.gameObject.SetActive(false);
            }

            gameSceneUIRefs?.RelicTooltip?.Hide();
            base.Close();
        }

        private void HandleDrawRequested(int count)
        {
            if (!IsOpen || presentationView == null || gachaManager == null) return;
            if (count != 1 && count != 10) return;

            int tokensBefore = currencyDataManager != null
                ? currencyDataManager.GetCurrency(CurrencyType.Token)
                : 0;

            RelicDrawResult result = gachaManager.DrawRelics(count);
            SyncTokenSnapshot();

            if (result.Success)
            {
                PlayUISound(UISoundType.ShopTransaction);
                presentationView.StartDrawPresentation(result.Entries, tokensBefore);
            }
            else
            {
                PlayUISound(UISoundType.Error);
                if (result.FailureReason == RelicDrawFailureReason.InsufficientToken)
                {
                    presentationView.ShowFeedback(RelicGachaPresentationView.GetInsufficientTokenMessage());
                }
            }
        }

        private void SyncTokenSnapshot()
        {
            if (presentationView == null) return;
            int tokens = currencyDataManager != null ? currencyDataManager.GetCurrency(CurrencyType.Token) : 0;
            presentationView.SetTokenSnapshot(tokens);
        }

        private void OnCurrencyDataChanged(CurrencyChangeData changeData)
        {
            if (!IsOpen || changeData.currencyType != CurrencyType.Token) return;
            SyncTokenSnapshot();
        }

        private void HandleOtherInteraction(InteractableType _)
        {
            if (IsOpen) Close();
        }

        private void OnDestroy()
        {
            if (presentationView != null)
            {
                presentationView.OnDrawRequested -= HandleDrawRequested;
                presentationView.OnCloseRequested -= Close;
                presentationView.OnSoundRequested -= PlayUISound;
                presentationView.Cleanup();
            }

            if (currencyDataManager != null)
            {
                currencyDataManager.OnDataChanged -= OnCurrencyDataChanged;
            }

            if (eventManager != null)
            {
                eventManager.OnInteraction -= HandleOtherInteraction;
            }
        }
    }
}

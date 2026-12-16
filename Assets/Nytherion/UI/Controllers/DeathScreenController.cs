using System;
using Nytherion.Core.Data;
using Nytherion.Core.Managers;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;
using VContainer.Unity;

namespace Nytherion.UI.Controllers
{
    public sealed class DeathScreenController : IInitializable, IDisposable
    {
        private readonly StageManager stages;
        private readonly SaveLoadManager saves;
        private readonly SceneTransitionManager transitions;
        private readonly InputManager input;
        private readonly GlobalUIManager panels;
        private readonly AudioManager audio;
        private DeathScreenView view;
        private bool resultShown;
        private bool choosing;

        public DeathScreenController(StageManager stages, SaveLoadManager saves,
            SceneTransitionManager transitions, InputManager input, GlobalUIManager panels, AudioManager audio)
        {
            this.stages = stages;
            this.saves = saves;
            this.transitions = transitions;
            this.input = input;
            this.panels = panels;
            this.audio = audio;
        }

        public void Initialize()
        {
            PlayerHealth.OnPlayerDied += ShowDeath;
            stages.OnGameCleared += ShowClear;
        }

        private void ShowDeath() => Show(false);
        private void ShowClear() => Show(true);

        private void Show(bool isVictory)
        {
            if (resultShown) return;
            resultShown = true;
            view = DeathScreenView.Create(Resources.Load<DeathScreenSettings>("UI/DeathScreenSettings"), input, isVictory);
            view.ConstructParent(panels, audio);
            view.RestartRequested += Restart;
            view.TitleRequested += ReturnToTitle;
            view.Open();
        }

        private void Restart() => Leave("GameScene");
        private void ReturnToTitle() => Leave("Title");

        private void Leave(string sceneName)
        {
            if (choosing || transitions.IsTransitioning) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                view.ShowError("이동할 씬을 찾을 수 없습니다.");
                return;
            }
            if (!saves.HasLoadedData || saves.IsSaveBlocked || saves.CurrentSaveData == null)
            {
                view.ShowError("저장 상태를 확인할 수 없습니다. 콘솔을 확인해 주세요.");
                return;
            }

            choosing = true;
            view.SetBusy(true);
            if (!stages.ResetToStartingStage())
            {
                choosing = false;
                view.ShowError("첫 스테이지가 지정되지 않았습니다.");
                return;
            }

            // Preserve owned equipment/relics and currency. Death penalties are handled by GameManager only.
            // Discard the old checkpoint, including unclaimed floor rewards.
            saves.CurrentSaveData.dungeonMapData = new DungeonMapSaveData();
            saves.ForceSaveGame();
            if (!string.IsNullOrEmpty(saves.LastError))
            {
                choosing = false;
                view.ShowError("저장에 실패했습니다. 다시 선택해 주세요.");
                return;
            }

            transitions.LoadScene(sceneName);
        }

        public void Dispose()
        {
            PlayerHealth.OnPlayerDied -= ShowDeath;
            stages.OnGameCleared -= ShowClear;
            if (view == null) return;
            view.RestartRequested -= Restart;
            view.TitleRequested -= ReturnToTitle;
            view.Release();
            UnityEngine.Object.Destroy(view.gameObject);
            view = null;
        }
    }
}

using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

public class DashState : PlayerState
{
    private float dashTimer;

    public override void Enter(PlayerController playerController)
    {
        //playerController.PlayAnimation("Dash");
        playerController.IsDashing = true;
        playerController.LastDashTime = Time.time;
        playerController.NotifyDashStarted();
        playerController.BeginDashProtection();

        DashAfterimageVFX afterimageEffect = playerController.GetComponent<DashAfterimageVFX>();
        if (afterimageEffect == null)
        {
            afterimageEffect = playerController.gameObject.AddComponent<DashAfterimageVFX>();
        }
        // 거리를 속도로 나누어 대쉬 지속 시간을 계산합니다.
        float dashDistance = playerController.DashDistance;
        float calculatedDuration = dashDistance / playerController.PlayerData.dashSpeed;
        dashTimer = calculatedDuration;

        playerController.ApplyDashVelocity();
        afterimageEffect.Play(playerController.GetComponent<Rigidbody2D>().velocity.normalized,
            dashDistance, calculatedDuration);
    }

    public override void Execute(PlayerController playerController)
    {
        dashTimer -= Time.deltaTime;
        if (dashTimer <= 0)
        {
            playerController.ChangeState(new IdleState());
            return;
        }
    }

    public override void Exit(PlayerController playerController)
    {
        playerController.IsDashing = false;
        playerController.EndDashProtection();
        DashAfterimageVFX afterimageEffect = playerController.GetComponent<DashAfterimageVFX>();
        if (afterimageEffect != null)
        {
            afterimageEffect.Stop();
        }
        playerController.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
    }
}

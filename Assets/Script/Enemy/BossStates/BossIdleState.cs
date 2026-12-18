using UnityEngine;

public class BossIdleState : EnemyBaseState
{
    private Enemy_Boss boss;

    public BossIdleState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        enemy.anim.SetBool("isIdle", true);
        enemy.StopMoving();
    }

    public override void LogicUpdate()
    {
        // Khi phát hiện Player (trong tầm 15m), chuyển ngay sang rượt đuổi
        if (enemy.CheckPlayerDetected())
        {
            stateMachine.ChangeState(boss.ChaseState);
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isIdle", false);
    }
}

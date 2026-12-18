using UnityEngine;

public class GoblinIdleState : EnemyBaseState
{
    private Enemy_torchGoblin goblin;
    private float idleTimer;
    private float idleDuration = 2f;

    public GoblinIdleState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        goblin = (Enemy_torchGoblin)enemy;
    }

    public override void Enter()
    {
        enemy.anim.SetBool("isIdle", true);
        enemy.StopMoving();
        idleTimer = Random.Range(1.5f, idleDuration);
    }

    public override void LogicUpdate()
    {
        // 1. Nếu thấy Player -> Chuyển sang rượt đuổi ngay
        if (enemy.CheckPlayerDetected())
        {
            stateMachine.ChangeState(goblin.ChaseState);
            return;
        }

        // 2. Hết giờ đứng yên -> Đi tuần quanh khu vực
        idleTimer -= Time.deltaTime;
        if (idleTimer <= 0)
        {
            stateMachine.ChangeState(goblin.PatrolState);
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isIdle", false);
    }
}
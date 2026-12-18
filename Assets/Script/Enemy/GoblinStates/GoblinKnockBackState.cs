using UnityEngine;

public class GoblinKnockBackState : EnemyBaseState
{
    private Enemy_torchGoblin goblin;
    private float stunTimer;

    public GoblinKnockBackState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        goblin = (Enemy_torchGoblin)enemy;
    }

    public void SetStunTime(float duration)
    {
        stunTimer = duration;
    }

    public override void Enter()
    {
        enemy.anim.SetBool("isIdle", true);
    }

    public override void LogicUpdate()
    {
        stunTimer -= Time.deltaTime;
        if (stunTimer <= 0)
        {
            // Hết choáng -> Tự quay lại rượt Finn hoặc Idle
            if (enemy.CheckPlayerDetected())
                stateMachine.ChangeState(goblin.ChaseState);
            else
                stateMachine.ChangeState(goblin.IdleState);
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isIdle", false);
        enemy.StopMoving();
    }
}
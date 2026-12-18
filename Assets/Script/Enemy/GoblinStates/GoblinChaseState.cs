using UnityEngine;

public class GoblinChaseState : EnemyBaseState
{
    private Enemy_torchGoblin goblin;

    public GoblinChaseState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        goblin = (Enemy_torchGoblin)enemy;
    }

    public override void Enter()
    {
        enemy.anim.SetBool("isMoving", true);
    }

    public override void LogicUpdate()
    {
        // 1. Mất dấu người chơi -> Quay về đứng yên
        if (!enemy.CheckPlayerDetected())
        {
            stateMachine.ChangeState(goblin.IdleState);
            return;
        }

        // 2. Vào tầm đánh & đã hồi chiêu -> Đánh
        if (enemy.IsPlayerInAttackRange() && enemy.attackCooldownTimer <= 0)
        {
            stateMachine.ChangeState(goblin.AttackState);
            return;
        }
    }

    public override void PhysicsUpdate()
    {
        if (enemy.player != null)
        {
            enemy.MoveTowards(enemy.player.position, enemy.moveSpeed);
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isMoving", false);
        enemy.StopMoving();
    }
}
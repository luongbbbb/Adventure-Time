using UnityEngine;

public class GoblinAttackState : EnemyBaseState
{
    private Enemy_torchGoblin goblin;

    public GoblinAttackState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        goblin = (Enemy_torchGoblin)enemy;
    }

    public override void Enter()
    {
        enemy.StopMoving();
        enemy.anim.SetBool("isAttacking", true);
        enemy.attackCooldownTimer = enemy.attackCooldown;
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isAttacking", false);
    }
}
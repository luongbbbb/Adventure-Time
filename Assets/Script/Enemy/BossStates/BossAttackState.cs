using UnityEngine;

public class BossAttackState : EnemyBaseState
{
    private Enemy_Boss boss;
    private float safetyWatchdogTimer = 0f;
    private const float MAX_ATTACK_DURATION = 1.6f;

    public BossAttackState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        boss.hasSuperArmor = true;
        enemy.StopMoving();

        // Xoay mặt Boss về phía Người chơi khi bắt đầu chém
        if (enemy.player != null)
        {
            enemy.CheckFlip(enemy.player.position.x - enemy.transform.position.x);
        }

        enemy.anim.SetBool("isAttacking", true);
        enemy.attackCooldownTimer = enemy.attackCooldown;
        safetyWatchdogTimer = 0f;
    }

    public override void LogicUpdate()
    {
        // Bộ đếm an toàn: nếu Animation Event không kích hoạt sau 1.6s, tự động phục hồi trạng thái
        safetyWatchdogTimer += Time.deltaTime;
        if (safetyWatchdogTimer >= MAX_ATTACK_DURATION)
        {
            boss.FinishAttack();
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isAttacking", false);
        boss.hasSuperArmor = false;
    }
}

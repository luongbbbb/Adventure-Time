using UnityEngine;

public class BossChaseState : EnemyBaseState
{
    private Enemy_Boss boss;

    public BossChaseState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        enemy.anim.SetBool("isMoving", true);
    }

    public override void LogicUpdate()
    {
        // 1. Mất dấu người chơi (ra khỏi tầm 15m) -> Quay về Idle
        if (!enemy.CheckPlayerDetected())
        {
            stateMachine.ChangeState(boss.IdleState);
            return;
        }

        // 2. Vào cự ly cận chiến & đã hồi chiêu đánh thường -> Vung vũ khí
        if (enemy.IsPlayerInAttackRange() && enemy.attackCooldownTimer <= 0)
        {
            stateMachine.ChangeState(boss.AttackState);
            return;
        }

        // 3. Chiêu thức Phase 2 đặc trưng của Dark Finn (từ darkfinn.png)
        if (boss.isDarkFinn && boss.isEnraged && enemy.player != null)
        {
            float distP2 = Vector2.Distance(boss.transform.position, enemy.player.position);

            // Chiêu 2: Phóng 5 luồng Kiếm Khí Hắc Ám (Shadow Wave) ở tầm trung-xa
            if (boss.shadowWaveCooldownTimer <= 0f && distP2 >= 2.8f && distP2 <= 11f)
            {
                stateMachine.ChangeState(boss.ShadowWaveState);
                return;
            }

            // Chiêu 1: Dịch Chuyển Bóng Tối (Shadow Blink) trồi lên sau lưng Finn chém bất ngờ
            if (boss.shadowBlinkCooldownTimer <= 0f && distP2 >= 3.2f && distP2 <= 12f)
            {
                stateMachine.ChangeState(boss.ShadowBlinkState);
                return;
            }
        }

        // 4. Người chơi ở cự ly tầm trung (3.5m - 8m) & hồi chiêu Lướt đã sẵn sàng -> Tung đòn Lao tới chém
        if (boss.dashCooldownTimer <= 0 && enemy.player != null)
        {
            float dist = Vector2.Distance(boss.transform.position, enemy.player.position);
            if (dist >= boss.dashMinDistance && dist <= boss.dashMaxDistance)
            {
                stateMachine.ChangeState(boss.DashState);
                return;
            }
        }
    }

    public override void PhysicsUpdate()
    {
        if (enemy.player != null)
        {
            // Di chuyển rượt đuổi thông minh kết hợp né tường/vật cản tự động
            enemy.MoveTowards(enemy.player.position, enemy.moveSpeed);
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isMoving", false);
        enemy.StopMoving();
    }
}

using UnityEngine;

public class BossEnrageState : EnemyBaseState
{
    private Enemy_Boss boss;
    private float enrageDuration = 1.2f;
    private float timer;

    public BossEnrageState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        boss.isEnraged = true;
        boss.hasSuperArmor = true;
        enemy.StopMoving();

        enemy.anim.SetBool("isIdle", true);
        timer = enrageDuration;

        // Đổi màu Boss sang sắc đỏ rực cuồng nộ
        if (boss.SpriteRenderer != null)
        {
            boss.SpriteRenderer.color = new Color(1f, 0.4f, 0.4f, 1f);
        }
    }

    public override void LogicUpdate()
    {
        timer -= Time.deltaTime;

        if (timer <= 0)
        {
            // Tăng cường toàn bộ chỉ số cho Giai đoạn 2 (Phase 2)
            enemy.moveSpeed = 3.2f;        // Chạy nhanh hơn (từ 2.0 lên 3.2)
            enemy.attackCooldown = 1.5f;   // Tần suất chém tăng gấp đôi (hồi chiêu từ 3.0s giảm còn 1.5s)
            boss.dashCooldown = 4.5f;      // Lướt thường xuyên hơn (hồi chiêu từ 8.0s giảm còn 4.5s)
            boss.dashCooldownTimer = 1.5f; // Sẵn sàng lướt sau 1.5s

            stateMachine.ChangeState(boss.ChaseState);
        }
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isIdle", false);
        boss.hasSuperArmor = false;
    }
}

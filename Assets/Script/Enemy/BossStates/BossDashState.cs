using UnityEngine;

public class BossDashState : EnemyBaseState
{
    private Enemy_Boss boss;
    private Vector2 dashDirection;
    private float stateTimer;
    private int dashPhase; // 0: Chuẩn bị (Windup), 1: Lao tới (Dash Rush)

    private const float WINDUP_DURATION = 0.35f;
    private const float DASH_DURATION = 0.4f;

    private Color originalColor;

    public BossDashState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        boss = (Enemy_Boss)enemy;
    }

    public override void Enter()
    {
        boss.hasSuperArmor = true;
        enemy.StopMoving();
        dashPhase = 0;
        stateTimer = 0f;

        if (boss.SpriteRenderer != null)
        {
            originalColor = boss.SpriteRenderer.color;
            // Nhấp nháy nhẹ màu cam cảnh báo đòn đánh nguy hiểm
            boss.SpriteRenderer.color = new Color(1f, 0.7f, 0.2f, 1f);
        }

        // Nhắm hướng người chơi
        if (enemy.player != null)
        {
            dashDirection = ((Vector2)enemy.player.position - (Vector2)boss.transform.position).normalized;
            enemy.CheckFlip(dashDirection.x);
        }
        else
        {
            dashDirection = Vector2.right;
        }

        enemy.anim.SetBool("isIdle", true);
    }

    public override void LogicUpdate()
    {
        stateTimer += Time.deltaTime;

        if (dashPhase == 0) // Giai đoạn tụ lực cảnh báo
        {
            if (stateTimer >= WINDUP_DURATION)
            {
                dashPhase = 1;
                stateTimer = 0f;

                enemy.anim.SetBool("isIdle", false);
                enemy.anim.SetBool("isMoving", true);
                enemy.anim.speed = 1.6f;

                if (boss.SpriteRenderer != null)
                {
                    boss.SpriteRenderer.color = boss.isEnraged ? new Color(1f, 0.4f, 0.4f, 1f) : originalColor;
                }
            }
        }
        else if (dashPhase == 1) // Giai đoạn phóng nhanh tới mục tiêu
        {
            // Nếu đã áp sát người chơi hoặc hết thời gian lướt -> Tung đòn chém ngay lập tức!
            if (enemy.player != null && Vector2.Distance(boss.transform.position, enemy.player.position) <= boss.attackRange)
            {
                stateMachine.ChangeState(boss.AttackState);
                return;
            }

            if (stateTimer >= DASH_DURATION)
            {
                stateMachine.ChangeState(boss.AttackState);
                return;
            }
        }
    }

    public override void PhysicsUpdate()
    {
        if (dashPhase == 1)
        {
            float speed = boss.moveSpeed * boss.dashSpeedMultiplier;
            enemy.rb.velocity = dashDirection * speed;
        }
    }

    public override void Exit()
    {
        enemy.anim.speed = 1.0f;
        enemy.anim.SetBool("isMoving", false);
        enemy.anim.SetBool("isIdle", false);
        enemy.StopMoving();

        boss.hasSuperArmor = false;
        boss.dashCooldownTimer = boss.dashCooldown;

        if (boss.SpriteRenderer != null)
        {
            boss.SpriteRenderer.color = boss.isEnraged ? new Color(1f, 0.4f, 0.4f, 1f) : originalColor;
        }
    }
}

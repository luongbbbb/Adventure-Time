using UnityEngine;

public class GoblinPatrolState : EnemyBaseState
{
    private Enemy_torchGoblin goblin;
    private Vector2 patrolTarget;
    private float patrolSpeed;
    private float patrolDuration;
    private Vector2 lastPosition;
    private float stuckCheckTimer;

    public GoblinPatrolState(EnemyBase enemy, EnemyStateMachine stateMachine) : base(enemy, stateMachine)
    {
        goblin = (Enemy_torchGoblin)enemy;
    }

    public override void Enter()
    {
        enemy.anim.SetBool("isMoving", true);
        patrolSpeed = enemy.moveSpeed * 0.5f; // Đi tuần chậm rãi
        patrolTarget = goblin.GetRandomPatrolPoint();
        patrolDuration = Random.Range(2.0f, 3.5f); // Mỗi lượt đi tuần tối đa 2 - 3.5 giây
        lastPosition = enemy.transform.position;
        stuckCheckTimer = 0.4f;
    }

    public override void LogicUpdate()
    {
        // 1. Thấy người chơi là bỏ đi tuần, chuyển sang rượt đuổi ngay
        if (enemy.CheckPlayerDetected())
        {
            stateMachine.ChangeState(goblin.ChaseState);
            return;
        }

        // 2. Nếu đã đến gần đích tuần tra (< 0.35m) -> Chuyển sang đứng nghỉ (Idle)
        if (Vector2.Distance(enemy.transform.position, patrolTarget) < 0.35f)
        {
            stateMachine.ChangeState(goblin.IdleState);
            return;
        }

        // 3. Hết thời gian một lượt đi tuần -> Dừng lại đứng nghỉ
        patrolDuration -= Time.deltaTime;
        if (patrolDuration <= 0f)
        {
            stateMachine.ChangeState(goblin.IdleState);
            return;
        }

        // 4. Phát hiện bị kẹt vật cản: nếu sau 0.4s mà vị trí quái không di chuyển được
        stuckCheckTimer -= Time.deltaTime;
        if (stuckCheckTimer <= 0f)
        {
            stuckCheckTimer = 0.4f;
            if (Vector2.Distance(enemy.transform.position, lastPosition) < 0.05f)
            {
                // Bị vướng vật cản không đi tiếp được -> Dừng lại vào Idle ngay, lượt sau sẽ chọn hướng khác
                stateMachine.ChangeState(goblin.IdleState);
                return;
            }
            lastPosition = enemy.transform.position;
        }
    }

    public override void PhysicsUpdate()
    {
        enemy.MoveTowards(patrolTarget, patrolSpeed);
    }

    public override void Exit()
    {
        enemy.anim.SetBool("isMoving", false);
        enemy.StopMoving();
    }
}
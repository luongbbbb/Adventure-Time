using UnityEngine;

public class Enemy_torchGoblin : EnemyBase
{
    public GoblinIdleState IdleState { get; private set; }
    public GoblinPatrolState PatrolState { get; private set; }
    public GoblinChaseState ChaseState { get; private set; }
    public GoblinAttackState AttackState { get; private set; }
    public GoblinKnockBackState KnockBackState { get; private set; }

    [Header("Patrol Settings")]
    public float patrolRadius = 4f;
    private Vector2 spawnPoint;

    protected override void Awake()
    {
        base.Awake();
        spawnPoint = transform.position;

        // Tự động tìm detectionPoint & attackPoint nếu chưa kéo vào Inspector
        if (detectionPoint == null)
        {
            Transform t = transform.Find("detectionPoint");
            if (t != null) detectionPoint = t;
            else detectionPoint = transform;
        }

        if (attackPoint == null)
        {
            Transform t = transform.Find("attackPoint");
            if (t != null) attackPoint = t;
            else attackPoint = transform;
        }

        if (playerLayer.value == 0)
        {
            playerLayer = LayerMask.GetMask("Player");
        }

        // Khởi tạo các State
        IdleState = new GoblinIdleState(this, StateMachine);
        PatrolState = new GoblinPatrolState(this, StateMachine);
        ChaseState = new GoblinChaseState(this, StateMachine);
        AttackState = new GoblinAttackState(this, StateMachine);
        KnockBackState = new GoblinKnockBackState(this, StateMachine);
    }

    private void Start()
    {
        StateMachine.Initialize(IdleState);
    }

    public Vector2 GetRandomPatrolPoint()
    {
        if (obstacleLayer.value == 0)
        {
            obstacleLayer = LayerMask.GetMask("Default");
        }

        // Thử tìm điểm tuần tra thoáng đãng và có đường đi không bị chặn
        for (int i = 0; i < 15; i++)
        {
            Vector2 randomPoint = spawnPoint + (Random.insideUnitCircle * patrolRadius);

            // 1. Điểm đến không được nằm trong vật cản
            Collider2D col = Physics2D.OverlapCircle(randomPoint, 0.35f, obstacleLayer);
            if (col != null && !col.isTrigger) continue;

            // 2. Đường đi từ vị trí hiện tại tới điểm đó không được đâm xuyên qua tường/tháp
            Vector2 dir = randomPoint - (Vector2)transform.position;
            RaycastHit2D hit = Physics2D.Raycast(transform.position, dir.normalized, dir.magnitude, obstacleLayer);
            if (hit.collider != null && !hit.collider.isTrigger && hit.collider.transform.root != transform.root)
            {
                continue; // Đường đi bị chặn bởi vật cản, thử điểm khác!
            }

            return randomPoint;
        }

        return spawnPoint;
    }

    // Hàm nhận Animation Event từ đòn đánh
    // Khớp 100% với animation AT.anim hiện có trong game!
    public void FinishAttack()
    {
        if (CheckPlayerDetected())
            StateMachine.ChangeState(ChaseState);
        else
            StateMachine.ChangeState(IdleState);
    }

    // Hỗ trợ sự kiện ChangeState(0) cũ nếu có trong Animation
    public void ChangeState(int stateCode)
    {
        FinishAttack();
    }
}   
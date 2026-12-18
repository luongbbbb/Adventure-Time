using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public abstract class EnemyBase : MonoBehaviour
{
    [Header("Movement & Detection")]
    public float moveSpeed = 2.5f;
    public float attackRange = 1.5f;
    public float playerDetectRange = 5f;
    public float attackCooldown = 2f;
    [HideInInspector] public float attackCooldownTimer;

    [Header("References")]
    public Transform detectionPoint;
    public Transform attackPoint;
    public LayerMask playerLayer;

    public Rigidbody2D rb { get; private set; }
    public Animator anim { get; private set; }
    public Transform player { get; protected set; }
    public EnemyStateMachine StateMachine { get; protected set; }

    [Header("FSM Debug (Hiển thị trực tiếp trạng thái hiện tại)")]
    public string currentFsmState;

    [Tooltip("-1 nếu sprite gốc nhìn sang trái, 1 nếu sprite gốc nhìn sang phải")]
    public int facingDirection = -1;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        StateMachine = new EnemyStateMachine();

        if (obstacleLayer.value == 0)
        {
            obstacleLayer = LayerMask.GetMask("Default");
        }
    }

    protected virtual void Update()
    {
        if (attackCooldownTimer > 0)
        {
            attackCooldownTimer -= Time.deltaTime;
        }

        if (StateMachine != null && StateMachine.CurrentState != null)
        {
            currentFsmState = StateMachine.CurrentState.GetType().Name;
            StateMachine.CurrentState.LogicUpdate();
        }
    }

    protected virtual void FixedUpdate()
    {
        if (StateMachine != null && StateMachine.CurrentState != null)
        {
            StateMachine.CurrentState.PhysicsUpdate();
        }
    }

    // Kiểm tra người chơi trong tầm phát hiện
    public bool CheckPlayerDetected()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(detectionPoint.position, playerDetectRange, playerLayer);
        if (hits.Length > 0)
        {
            player = hits[0].transform;
            return true;
        }
        player = null;
        return false;
    }

    // Kiểm tra người chơi trong tầm đánh
    public bool IsPlayerInAttackRange()
    {
        if (player == null) return false;
        return Vector2.Distance(transform.position, player.position) <= attackRange;
    }

    // Di chuyển đến tọa độ đích
    [Header("Obstacle Avoidance (Né vật cản)")]
    [Tooltip("Chọn Layer của ngôi nhà/tường, thường là Layer 'Default'")]
    public LayerMask obstacleLayer;
    public float obstacleCheckDistance = 1.0f; // Khoảng cách nhìn thấy vật cản phía trước
    public float obstacleCheckRadius = 0.35f;   // Độ rộng của tia dò (gần bằng bán kính quái)

    private int avoidSide = 0; // -1: đang né trái, 1: đang né phải, 0: đi thẳng
    private float avoidTimer = 0f; // Bộ đếm duy trì hướng né tránh dao động liên tục

    // Di chuyển thông minh có né vật cản
    public void MoveTowards(Vector2 targetPosition, float speed)
    {
        Vector2 desiredDir = (targetPosition - (Vector2)transform.position).normalized;
        Vector2 finalDir = CalculateAvoidanceDirection(desiredDir, targetPosition);

        rb.velocity = finalDir * speed;
        CheckFlip(finalDir.x);
    }

    // Thuật toán quét tìm đường thoát khi gặp vật cản (Bypass / Wall-Follow)
    private Vector2 CalculateAvoidanceDirection(Vector2 desiredDir, Vector2 targetPosition)
    {
        if (obstacleLayer.value == 0) return desiredDir;

        float distToTarget = Vector2.Distance(transform.position, targetPosition);

        // 1. Kiểm tra xem đường thẳng nối từ Quái tới Mục Tiêu (Player hoặc Điểm tuần tra) có bị vật cản chặn không
        RaycastHit2D hitTowardsTarget = CastForObstacle(desiredDir, Mathf.Min(distToTarget, 10f));

        // Nếu đường tới mục tiêu hoàn toàn thông thoáng -> Đã vượt qua vật cản, lao thẳng tới mục tiêu!
        if (hitTowardsTarget.collider == null)
        {
            avoidSide = 0;
            avoidTimer = 0f;
            return desiredDir;
        }

        // 2. Xác định pháp tuyến của bức tường cản đường
        RaycastHit2D frontHit = CastForObstacle(desiredDir, obstacleCheckDistance);
        Vector2 normal = Vector2.zero;

        if (frontHit.collider != null && frontHit.normal != Vector2.zero)
            normal = frontHit.normal;
        else if (hitTowardsTarget.normal != Vector2.zero)
            normal = hitTowardsTarget.normal;
        else
            normal = -desiredDir;

        // Tính 2 tiếp tuyến men theo mép tường:
        // tangentCW: vòng theo chiều kim đồng hồ (+90 độ)
        // tangentCCW: vòng ngược chiều kim đồng hồ (-90 độ)
        Vector2 tangentCW = new Vector2(normal.y, -normal.x);
        Vector2 tangentCCW = -tangentCW;

        // 3. Khóa hướng vòng (avoidSide = 1 là CW, -1 là CCW)
        avoidTimer -= Time.deltaTime;
        if (avoidSide == 0 || avoidTimer <= 0)
        {
            // Kiểm tra xem hướng nào không bị cụt
            bool cwBlocked = CastForObstacle(tangentCW, obstacleCheckDistance).collider != null;
            bool ccwBlocked = CastForObstacle(tangentCCW, obstacleCheckDistance).collider != null;

            if (!cwBlocked && ccwBlocked)
            {
                avoidSide = 1; // Chọn CW
            }
            else if (cwBlocked && !ccwBlocked)
            {
                avoidSide = -1; // Chọn CCW
            }
            else
            {
                // Cả 2 đều thoáng hoặc đều vướng: chọn hướng có độ lệch gần Mục Tiêu hơn
                Vector2 diff = targetPosition - (Vector2)transform.position;
                float dotCW = Vector2.Dot(tangentCW, diff);
                float dotCCW = Vector2.Dot(tangentCCW, diff);

                if (Mathf.Abs(dotCW - dotCCW) > 0.15f)
                {
                    avoidSide = dotCW > dotCCW ? 1 : -1;
                }
                else
                {
                    // Nếu đứng ngang hàng hoặc chính diện -> chọn cố định 1 hướng không để giật cục
                    avoidSide = (avoidSide != 0) ? avoidSide : 1;
                }
            }

            avoidTimer = 2.0f; // Khóa hướng né 2 giây để đi hết chiều dài vật cản
        }

        Vector2 chosenTangent = (avoidSide == 1) ? tangentCW : tangentCCW;

        // 4. Nếu hướng đã chọn bị đụng góc tường cụt, tự động đảo sang hướng ngược lại
        if (CastForObstacle(chosenTangent, obstacleCheckDistance).collider != null)
        {
            avoidSide = -avoidSide;
            chosenTangent = (avoidSide == 1) ? tangentCW : tangentCCW;
            avoidTimer = 2.0f;
        }

        return chosenTangent.normalized;
    }

    private RaycastHit2D CastForObstacle(Vector2 dir, float distance)
    {
        RaycastHit2D[] hits = Physics2D.CircleCastAll(transform.position, obstacleCheckRadius, dir, distance, obstacleLayer);

        foreach (var h in hits)
        {
            if (h.collider == null) continue;

            // Bỏ qua chính bản thân hoặc object con
            if (h.collider.transform.root == transform.root) continue;

            // BỎ QUA HOÀN TOÀN CÁC TRIGGER (confinder, camera bounds, shop, hội thoại, chuyển cảnh...)
            if (h.collider.isTrigger) continue;

            // Bỏ qua nếu chạm phải Người chơi hoặc Quái khác
            if (h.collider.CompareTag("Player") || h.collider.CompareTag("Enemy")) continue;

            // Đây mới là vật cản cứng thực sự (Tường, Nhà, Tháp gỗ)
            return h;
        }

        return new RaycastHit2D();
    }

    public void StopMoving()
    {
        rb.velocity = Vector2.zero;
    }

    // Xoay lật hướng mặt
    public void CheckFlip(float moveX)
    {
        if (moveX > 0.05f && facingDirection == -1)
        {
            Flip();
        }
        else if (moveX < -0.05f && facingDirection == 1)
        {
            Flip();
        }
    }

    private void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    // Vẽ Gizmos bán kính phát hiện và đánh
    protected virtual void OnDrawGizmosSelected()
    {
        if (detectionPoint != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(detectionPoint.position, playerDetectRange);
        }
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
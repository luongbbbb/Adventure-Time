using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_Movement : MonoBehaviour
{
    [Header("Movement Settings (Bản gốc - Chưa có FSM)")]
    public float speed = 2f;
    public float attackRange = 1.5f;
    public float attackCooldown = 2f;
    public float playerDetectRange = 5f;

    [Header("References")]
    public Transform detectionPoint;
    public LayerMask playerLayer;

    private float attackCooldownTimer;
    private int facingDirection = -1;
    private EnemyState enemyState;

    private Animator anim;
    private Rigidbody2D rb;
    private Transform player;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
    }

    void Start()
    {
        ChangeState(EnemyState.Idle);
    }

    void Update()
    {
        if (enemyState != EnemyState.KnockBack)
        {
            CheckForPlayer();

            if (attackCooldownTimer > 0)
            {
                attackCooldownTimer -= Time.deltaTime;
            }

            if (enemyState == EnemyState.Chasing)
            {
                Chase();
            }
            else if (enemyState == EnemyState.Attacking)
            {
                rb.velocity = Vector2.zero;
            }
        }
    }

    // Chuyển động nguyên bản: Cắm đầu chạy thẳng một mạch theo đường chim bay
    // (Gặp tường/nhà sẽ đâm thẳng vào và giậm chân tại chỗ)
    void Chase()
    {
        if (player == null) return;

        if (player.position.x > transform.position.x && facingDirection == -1 ||
            player.position.x < transform.position.x && facingDirection == 1)
        {
            Flip();
        }

        // Đường thẳng tắp tới người chơi, không hề né tránh vật cản
        Vector2 direction = (player.position - transform.position).normalized;
        rb.velocity = direction * speed;
    }

    void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    private void CheckForPlayer()
    {
        if (detectionPoint == null) return;

        Collider2D[] hits = Physics2D.OverlapCircleAll(detectionPoint.position, playerDetectRange, playerLayer);

        if (hits.Length > 0)
        {
            player = hits[0].transform;

            if (Vector2.Distance(transform.position, player.position) <= attackRange && attackCooldownTimer <= 0)
            {
                attackCooldownTimer = attackCooldown;
                ChangeState(EnemyState.Attacking);
            }
            else if (Vector2.Distance(transform.position, player.position) > attackRange && enemyState != EnemyState.Attacking)
            {
                ChangeState(EnemyState.Chasing);
            }
        }
        else
        {
            player = null;
            rb.velocity = Vector2.zero;
            ChangeState(EnemyState.Idle);
        }
    }

    public void ChangeState(EnemyState newState)
    {
        if (anim == null)
            anim = GetComponent<Animator>();

        if (anim != null)
        {
            if (enemyState == EnemyState.Idle)
                anim.SetBool("isIdle", false);
            else if (enemyState == EnemyState.Chasing)
                anim.SetBool("isMoving", false);
            else if (enemyState == EnemyState.Attacking)
                anim.SetBool("isAttacking", false);
        }

        enemyState = newState;

        if (anim != null)
        {
            if (enemyState == EnemyState.Idle)
                anim.SetBool("isIdle", true);
            else if (enemyState == EnemyState.Chasing)
                anim.SetBool("isMoving", true);
            else if (enemyState == EnemyState.Attacking)
                anim.SetBool("isAttacking", true);
        }
    }

    public void ChangeState(int newStateIndex)
    {
        ChangeState((EnemyState)newStateIndex);
    }

    public void FinishAttack()
    {
        ChangeState(EnemyState.Idle);
    }

    private void OnDrawGizmosSelected()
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

public enum EnemyState
{
    Idle,
    Chasing,
    Attacking,
    KnockBack
}

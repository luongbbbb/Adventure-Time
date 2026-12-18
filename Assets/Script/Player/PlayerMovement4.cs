using System.Collections;
using UnityEngine;

public class PlayerMovement4 : MonoBehaviour
{
    public int facingDirection = 1;

    private Rigidbody2D rb;
    public Animator animator;

    private float x;
    private float y;

    private Vector2 input;
    private bool moving;
    private bool isKnockedBack;
    private Coroutine knockbackRoutine;

    public PLayer_Combat pLayer_Combat;
    private PlayerHealth playerHealth;

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        if (pLayer_Combat == null) pLayer_Combat = GetComponent<PLayer_Combat>();
        if (animator == null) animator = GetComponent<Animator>();
        playerHealth = GetComponent<PlayerHealth>();
    }

    private bool IsCurrentlyAttacking => pLayer_Combat != null && pLayer_Combat.IsAttacking;

    private void Update()
    {
        GetInput();
        Animate();

        // Không cho tấn công khi đang bị đẩy lùi (Knockback)
        if (isKnockedBack) return;

        bool attackPressed = Input.GetButtonDown("Slash")
                             || Input.GetMouseButtonDown(0)
                             || Input.GetKeyDown(KeyCode.K)
                             || Input.GetKeyDown(KeyCode.J)
                             || Input.GetKeyDown(KeyCode.Space);

        if (attackPressed)
        {
            if (pLayer_Combat == null) pLayer_Combat = GetComponent<PLayer_Combat>();

            if (pLayer_Combat != null && pLayer_Combat.enabled)
            {
                // Dừng ngay vận tốc để đứng yên tại chỗ vung kiếm
                if (rb != null) rb.velocity = Vector2.zero;
                pLayer_Combat.Attack();
            }
        }
    }

    private void Animate()
    {
        // Khi đang tấn công hoặc đang bị đẩy lùi -> đứng yên, không chạy animation di chuyển
        if (IsCurrentlyAttacking || isKnockedBack)
        {
            moving = false;
            if (animator != null) animator.SetBool("Moving", false);
            return;
        }

        moving = input.magnitude > 0.1f;

        if (moving && animator != null)
        {
            animator.SetFloat("X", x);
            animator.SetFloat("Y", y);
        }

        if (animator != null)
        {
            animator.SetBool("Moving", moving);
        }
    }

    private void FixedUpdate()
    {
        if (rb == null) return;

        // 1. Đang bị Knockback -> giữ nguyên lực đẩy lùi ra khỏi quái
        if (isKnockedBack) return;

        // 2. Đang tấn công -> đứng yên hoàn toàn tại chỗ để đánh, không vừa đánh vừa di chuyển
        if (IsCurrentlyAttacking)
        {
            rb.velocity = Vector2.zero;
            return;
        }

        // 3. Di chuyển bình thường (có tính hệ số làm chậm từ Băng Giá / Frozen Ground nếu có)
        float speed = (StatManager.Instance != null && StatManager.Instance.moveSpeed > 0) ? StatManager.Instance.moveSpeed : 5f;
        speed *= PlayerFrostEffect.GetSpeedMultiplier(gameObject);
        rb.velocity = input * speed;

        if ((x > 0 && transform.localScale.x < 0) || (x < 0 && transform.localScale.x > 0))
        {
            Flip();
        }
    }

    private void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }

    private void GetInput()
    {
        x = Input.GetAxisRaw("Horizontal");
        y = Input.GetAxisRaw("Vertical");

        input = new Vector2(x, y);
        input.Normalize();
    }

    public void Knockback(Transform enemy, float force, float stunTime)
    {
        if (enemy == null || DeathScreenManager.IsDead) return;

        // Nếu đang trong I-frames (và không phải chính đòn đánh vừa trúng ở frame này) -> miễn nhiễm Knockback!
        if (playerHealth != null && playerHealth.IsInvincible && !playerHealth.WasJustHitThisFrame)
        {
            return;
        }

        // Hủy trạng thái đánh nếu đang vung kiếm dở
        if (pLayer_Combat != null && pLayer_Combat.IsAttacking)
        {
            pLayer_Combat.CancelAttack();
        }

        isKnockedBack = true;
        Vector2 direction = ((Vector2)transform.position - (Vector2)enemy.position).normalized;
        if (direction.sqrMagnitude < 0.001f) direction = Vector2.down;

        // Knockback ngắn và gọn hơn để người chơi dễ kiểm soát khoảng cách rút lui
        float effectiveForce = Mathf.Clamp(force * 0.5f, 3.0f, 4.6f);
        float effectiveStun  = Mathf.Clamp(stunTime * 0.6f, 0.11f, 0.17f);

        if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
        knockbackRoutine = StartCoroutine(KnockbackCounter(direction * effectiveForce, effectiveStun));
    }

    private IEnumerator KnockbackCounter(Vector2 initialVelocity, float stunTime)
    {
        float t = 0f;
        while (t < stunTime)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / stunTime);
            if (rb != null)
            {
                // Giảm tốc mượt dần về 0 thay vì trôi xa đột ngột
                rb.velocity = Vector2.Lerp(initialVelocity, Vector2.zero, p);
            }
            yield return null;
        }

        if (rb != null)
        {
            rb.velocity = Vector2.zero;
        }
        isKnockedBack = false;
        knockbackRoutine = null;
    }
}

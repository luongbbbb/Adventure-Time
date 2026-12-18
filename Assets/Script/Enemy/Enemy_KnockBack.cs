using System.Collections;
using UnityEngine;

public class Enemy_KnockBack : MonoBehaviour
{
    private Rigidbody2D rb;
    private Enemy_torchGoblin goblin;
    private Enemy_Boss boss;
    private Enemy_Movement enemy_Movement;

    private void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        goblin = GetComponent<Enemy_torchGoblin>();
        boss = GetComponent<Enemy_Boss>();
        enemy_Movement = GetComponent<Enemy_Movement>();
    }

    public void KnockBack(Transform playerTransform, float knockbackForce, float knockbackTime, float stunTime)
    {
        // Nếu quái đã chết / đang tan biến tại chỗ -> KHÔNG áp lực knockback!
        Enemy_Health eh = GetComponent<Enemy_Health>();
        if (eh != null && (eh.IsDying || eh.currentHealth <= 0))
        {
            return;
        }

        // 1. Nếu là Boss (Dark Finn)
        if (boss != null && boss.enabled)
        {
            if (boss.hasSuperArmor)
            {
                // Boss có giáp trụ siêu cấp (khi chém, lướt hoặc cuồng nộ) -> không bị khựng hay lùi
                return;
            }

            // Boss chỉ bị giật lùi nhẹ 15% lực để thể hiện thể trọng và uy lực của Boss lớn
            Vector2 bossDir = (transform.position - playerTransform.position).normalized;
            rb.velocity = bossDir * (knockbackForce * 0.15f);
            StartCoroutine(StopKnockback(knockbackTime * 0.5f, 0.05f));
            return;
        }

        // 2. Nếu là Quái thường FSM (Goblin)
        if (goblin != null && goblin.enabled)
        {
            goblin.KnockBackState.SetStunTime(stunTime + knockbackTime);
            goblin.StateMachine.ChangeState(goblin.KnockBackState);
        }
        // 3. Nếu đang dùng script cũ non-FSM (để quay video so sánh)
        else if (enemy_Movement != null && enemy_Movement.enabled)
        {
            enemy_Movement.ChangeState(EnemyState.KnockBack);
        }

        Vector2 direction = (transform.position - playerTransform.position).normalized;
        rb.velocity = direction * knockbackForce;
        StartCoroutine(StopKnockback(knockbackTime, stunTime));
    }

    private IEnumerator StopKnockback(float knockbackTime, float stunTime)
    {
        yield return new WaitForSeconds(knockbackTime);
        rb.velocity = Vector2.zero;
        yield return new WaitForSeconds(stunTime);

        if (enemy_Movement != null && enemy_Movement.enabled)
        {
            enemy_Movement.ChangeState(EnemyState.Idle);
        }
    }
}

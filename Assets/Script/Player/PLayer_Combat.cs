using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PLayer_Combat : MonoBehaviour
{
    public Transform attackPoint;
    public LayerMask enemyLayer;
    public StatsUI statsUI;
    public Animator animator;

    public float cooldown = 0.5f; // Thời gian giãn cách giữa các đòn chém
    public float timer;
    public bool IsAttacking { get; private set; }
    private float attackSafetyTimer = 0f;

    private void Start()
    {
        if (animator == null) animator = GetComponent<Animator>();

        if (attackPoint == null)
        {
            Transform t = transform.Find("attackPoint");
            attackPoint = (t != null) ? t : transform;
        }

        if (statsUI == null)
        {
            statsUI = FindObjectOfType<StatsUI>();
        }

        // Mặc định layer của Enemy nếu chưa thiết lập
        if (enemyLayer.value == 0)
        {
            enemyLayer = LayerMask.GetMask("Enemy");
        }
    }

    private void Update()
    {
        if (timer > 0)
        {
            timer -= Time.deltaTime;
        }

        // Bộ đếm an toàn: tự mở khóa đứng yên nếu Animation Event FinishAttacking bị ngắt
        if (IsAttacking)
        {
            attackSafetyTimer -= Time.deltaTime;
            if (attackSafetyTimer <= 0f)
            {
                FinishAttacking();
            }
        }
    }

    public void Attack()
    {
        if (timer <= 0 && !IsAttacking)
        {
            IsAttacking = true;
            attackSafetyTimer = 0.45f;
            if (animator != null)
            {
                animator.SetBool("isAttacking", true);
            }
            timer = cooldown;
        }
    }

    public void CancelAttack()
    {
        IsAttacking = false;
        attackSafetyTimer = 0f;
        if (animator != null)
        {
            animator.SetBool("isAttacking", false);
        }
    }

    // Animation Event: Gọi từ frame chém kiếm trong hoạt ảnh
    public void DealDamage()
    {
        if (statsUI != null)
        {
            statsUI.UpdateDamage();
        }

        Vector3 pos = (attackPoint != null) ? attackPoint.position : transform.position;
        float baseRange = (StatManager.Instance != null && StatManager.Instance.weaponRange > 0) ? StatManager.Instance.weaponRange : 1.2f;
        int baseDmg = (StatManager.Instance != null && StatManager.Instance.damage > 0) ? StatManager.Instance.damage : 1;
        float kbForce = (StatManager.Instance != null) ? StatManager.Instance.knockbackForce : 10f;
        float kbTime = (StatManager.Instance != null) ? StatManager.Instance.knockbackTime : 0.15f;
        float sTime = (StatManager.Instance != null) ? StatManager.Instance.stunTime : 0.2f;

        // Cộng chỉ số & hiệu ứng từ vũ khí đang trang bị trong WeaponSystemManager
        WeaponType equippedType = WeaponType.DefaultSword;
        float bonusRange = 0f;
        int bonusDmg = 0;
        if (WeaponSystemManager.Instance != null)
        {
            var def = WeaponSystemManager.Instance.GetEquippedDefinition();
            equippedType = def.type;
            bonusRange = def.bonusRange;
            bonusDmg = def.bonusDamage;
        }

        float range = baseRange + bonusRange;
        int dmg = baseDmg + bonusDmg;

        Collider2D[] enemies = Physics2D.OverlapCircleAll(pos, range, enemyLayer);
        bool healedThisSwing = false;

        foreach (Collider2D enemy in enemies)
        {
            if (enemy == null) continue;

            Enemy_Health eh = enemy.GetComponent<Enemy_Health>();
            if (eh != null)
            {
                eh.ChangeHealth(-dmg);

                // Hiệu ứng Kiếm Quỷ: Nguyền rủa đốt máu liên tục 4 giây (2 DMG / giây = tổng 8 DMG đốt)
                if (equippedType == WeaponType.DemonSword)
                {
                    eh.ApplyCurseBurn(2, 4, 1.0f);
                }

                // Hiệu ứng Kiếm Lá: Chém trúng hồi +2 HP cho Finn
                if (equippedType == WeaponType.GrassSword && !healedThisSwing)
                {
                    healedThisSwing = true;
                    PlayerHealth ph = GetComponent<PlayerHealth>();
                    if (ph != null && StatManager.Instance != null && StatManager.Instance.currentHealth < StatManager.Instance.maxHealth)
                    {
                        ph.ChangeHealth(2);
                        StartCoroutine(HealFlashGreenRoutine());
                    }
                }
            }

            Enemy_KnockBack kb = enemy.GetComponent<Enemy_KnockBack>();
            if (kb != null)
            {
                kb.KnockBack(transform, kbForce, kbTime, sTime);
            }
        }
    }

    private IEnumerator HealFlashGreenRoutine()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) yield break;
        sr.color = new Color(0.45f, 1f, 0.55f, 1f);
        yield return new WaitForSeconds(0.14f);
        if (sr != null) sr.color = Color.white;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 pos = (attackPoint != null) ? attackPoint.position : transform.position;
        float range = (StatManager.Instance != null && StatManager.Instance.weaponRange > 0) ? StatManager.Instance.weaponRange : 1.2f;
        Gizmos.DrawWireSphere(pos, range);
    }

    // Animation Event: Kết thúc hoạt ảnh chém
    public void FinishAttacking()
    {
        IsAttacking = false;
        attackSafetyTimer = 0f;
        if (animator != null)
        {
            animator.SetBool("isAttacking", false);
        }
    }
}

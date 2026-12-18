using System.Collections;
using UnityEngine;

public class Enemy_Health : MonoBehaviour
{
    public int expReward = 3;

    public delegate void MonsterDefeated(int exp);
    public static event MonsterDefeated OnMonsterDefeated;
    public int currentHealth;
    public int maxHealth;

    [Header("Hiệu ứng chớp đỏ khi bị đánh")]
    public Color hitFlashColor = new Color(1f, 0.2f, 0.2f, 1f);
    public float hitFlashDuration = 0.12f;

    private SpriteRenderer spriteRenderer;
    private WorldHealthBar healthBar;
    private Coroutine flashRoutine;
    private Coroutine curseBurnRoutine;
    private bool isDying = false;
    public bool IsDying => isDying;
    private bool isBoss = false;
    private string bossUniqueId;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        isBoss = GetComponent<Enemy_Boss>() != null;
        if (isBoss)
        {
            bossUniqueId = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + "_" + gameObject.name;
            if (SaveLoadManager.IsBossDefeated(bossUniqueId))
            {
                // Boss đã bị đánh bại trước đó -> không spawn lại khi quay vào map!
                Destroy(gameObject);
                return;
            }
        }
    }

    public void Start()
    {
        currentHealth = maxHealth;

        // Tự động gắn thanh máu trên đầu cho tất cả Quái thường (Boss đã có BossHealthBarUI cỡ lớn ở cạnh dưới màn hình)
        if (!isBoss)
        {
            healthBar = WorldHealthBar.AttachTo(transform, false, 1.0f, 0.13f);
            if (healthBar != null) healthBar.SetHealth(currentHealth, maxHealth);
        }
    }

    public void ChangeHealth(int amount)
    {
        if (isDying) return;

        // Nếu là Boss đang trong trạng thái bất tử (đang chuyển Phase 2 hoặc ẩn thân bóng tối) -> bỏ qua sát thương
        Enemy_Boss bossComp = isBoss ? GetComponent<Enemy_Boss>() : null;
        if (bossComp != null && bossComp.isInvulnerable && amount < 0)
        {
            return;
        }

        currentHealth += amount;

        if (currentHealth > maxHealth)
        {
            currentHealth = maxHealth;
        }
        else if (currentHealth <= 0)
        {
            // Boss Tháp Băng 2 Phase (Marceline -> Dơi Quỷ | Ice King -> Giáp Băng)
            IceTowerBossController towerBoss = GetComponent<IceTowerBossController>();
            if (towerBoss != null && towerBoss.TryTriggerPhase2())
            {
                currentHealth = 1;
                return;
            }

            // Dark Finn hết máu Phase 1 -> KHÔNG chết, mà gục xuống nói thoại & hồi đầy cây máu vào Phase 2!
            if (bossComp != null && !bossComp.useCustomController && bossComp.isDarkFinn && !bossComp.hasTriggeredPhase2)
            {
                currentHealth = 1;
                bossComp.TriggerDarkFinnPhase2();
                return;
            }

            currentHealth = 0;
            if (healthBar != null) healthBar.SetHealth(0, maxHealth);
            isDying = true;

            if (isBoss)
            {
                SaveLoadManager.MarkBossDefeated(bossUniqueId);

                // Trao thưởng vũ khí đặc biệt khi đánh bại Boss tương ứng
                string lowerBossName = gameObject.name.ToLower();
                if (WeaponSystemManager.Instance != null)
                {
                    if (bossComp != null && bossComp.isDarkFinn)
                    {
                        WeaponSystemManager.Instance.UnlockWeapon(WeaponType.DemonSword);
                    }
                    else if (lowerBossName.Contains("marauder"))
                    {
                        WeaponSystemManager.Instance.UnlockWeapon(WeaponType.GrassSword);
                    }
                }

                if (SaveLoadManager.Instance != null)
                {
                    string toastMsg;
                    if (bossComp != null && bossComp.isDarkFinn)
                        toastMsg = "Đã đánh bại Dark Finn! Nhận Kiếm Quỷ & Mở khóa Vương Quốc Băng!";
                    else if (lowerBossName.Contains("marauder"))
                        toastMsg = "Đã đánh bại Marauder Leader! Nhận Kiếm Lá & Mở cầu thang Tầng 2!";
                    else if (lowerBossName.Contains("marceline"))
                        toastMsg = "Đã đánh bại Marceline! Cầu thang lên Phòng Ngai Vàng Băng đã mở!";
                    else
                        toastMsg = "Đã đánh bại Vua Băng Giá Ice King! Chúc mừng bạn đã chinh phục Lâu Đài Băng!";

                    SaveLoadManager.Instance.ShowToast(toastMsg, new Color(0.42f, 0.95f, 0.58f, 1f));
                }
            }

            OnMonsterDefeated?.Invoke(expReward);
            StartCoroutine(DeathFlashAndDestroy());
            return;
        }

        if (healthBar != null)
        {
            healthBar.SetHealth(currentHealth, maxHealth);
        }

        if (amount < 0)
        {
            TriggerHitFlash();
        }
    }

    /// <summary>
    /// Hiệu ứng Kiếm Quỷ: Nguyền rủa đốt máu liên tục theo thời gian (DoT)
    /// </summary>
    public void ApplyCurseBurn(int damagePerTick, int ticks, float interval)
    {
        if (isDying) return;
        if (curseBurnRoutine != null) StopCoroutine(curseBurnRoutine);
        curseBurnRoutine = StartCoroutine(CurseBurnRoutine(damagePerTick, ticks, interval));
    }

    private IEnumerator CurseBurnRoutine(int damagePerTick, int ticks, float interval)
    {
        for (int i = 0; i < ticks; i++)
        {
            yield return new WaitForSeconds(interval);
            if (isDying) yield break;

            // Hiệu ứng nháy màu tím đỏ nguyền rủa trước khi trừ máu
            if (spriteRenderer != null)
                spriteRenderer.color = new Color(0.75f, 0.12f, 0.85f, 1f);

            ChangeHealth(-damagePerTick);
        }
        curseBurnRoutine = null;
    }

    private void TriggerHitFlash()
    {
        if (spriteRenderer == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        // Lưu lại màu gốc trước khi chớp (hỗ trợ cả Boss đang Enrage có màu riêng)
        Color originalColor = spriteRenderer.color;
        if (originalColor == hitFlashColor) originalColor = Color.white;

        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);

        if (spriteRenderer != null)
        {
            // Nếu Boss đang ở trạng thái Enrage thì giữ tông màu Enrage, ngược lại trả về màu gốc
            Enemy_Boss boss = GetComponent<Enemy_Boss>();
            if (boss != null && boss.isEnraged)
                spriteRenderer.color = new Color(1f, 0.45f, 0.45f, 1f);
            else
                spriteRenderer.color = originalColor;
        }

        flashRoutine = null;
    }

    private IEnumerator DeathFlashAndDestroy()
    {
        // Dừng ngay mọi coroutine flash/curse và khóa cứng quái tại chỗ (KHÔNG bị knockback khi chết!)
        if (flashRoutine != null) { StopCoroutine(flashRoutine); flashRoutine = null; }
        if (curseBurnRoutine != null) { StopCoroutine(curseBurnRoutine); curseBurnRoutine = null; }

        foreach (var col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;

        // Tắt AI & Knockback để quái đứng yên hoàn toàn tại chỗ khi tan biến
        if (TryGetComponent<Enemy_torchGoblin>(out var goblin)) goblin.enabled = false;
        if (TryGetComponent<Enemy_Boss>(out var boss)) boss.enabled = false;
        if (TryGetComponent<IceTowerBossController>(out var towerBoss)) towerBoss.enabled = false;
        if (TryGetComponent<Enemy_Movement>(out var oldMove)) oldMove.enabled = false;
        if (TryGetComponent<Enemy_KnockBack>(out var kb)) { kb.StopAllCoroutines(); kb.enabled = false; }
        if (TryGetComponent<Animator>(out var anim)) anim.enabled = false;

        if (TryGetComponent<Rigidbody2D>(out var rb))
        {
            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.bodyType = RigidbodyType2D.Static;
        }

        // Ẩn thanh máu trên đầu quái ngay khi chết
        if (healthBar != null) healthBar.gameObject.SetActive(false);

        // 1. Chớp đỏ ngắn báo hiệu đòn kết liễu
        if (spriteRenderer != null)
            spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(0.08f);

        // 2. Biến mất từ từ tại chỗ (mờ dần alpha 1 -> 0 trong 0.55s)
        float fadeDur = 0.55f;
        float t = 0f;
        while (t < fadeDur && spriteRenderer != null)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / fadeDur);
            Color c = Color.Lerp(hitFlashColor, new Color(0.85f, 0.85f, 0.9f, 1f), p * 0.6f);
            c.a = 1f - p;
            spriteRenderer.color = c;
            yield return null;
        }

        Destroy(gameObject);
    }
}

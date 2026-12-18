using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    public Sprite EmtyHeart;
    public Sprite fullHeart;
    public Sprite Heart1;
    public Sprite Heart2;
    public Sprite Heart3;
    public Sprite Heart4;
    public Image[] hearts;
    public Animator healthAnim;
    public AudioSource gethit;
    public TMP_Text healthText;

    [Header("Hiệu ứng chớp đỏ & I-frames (Bất tử tạm thời)")]
    public Color damageFlashColor = new Color(1f, 0.2f, 0.2f, 1f);
    public float damageFlashDuration = 0.14f;
    [Tooltip("Thời gian bất tử sau khi bị đánh (0.5 - 1.5 giây), nhân vật sẽ nhấp nháy để kịp rút lui")]
    public float invincibilityDuration = 1.0f;

    public bool IsInvincible { get; private set; }
    public bool WasJustHitThisFrame => lastHitFrame == Time.frameCount;

    private int lastHitFrame = -1;
    private SpriteRenderer playerSprite;
    private Coroutine invincibilityRoutine;
    private Coroutine uiFlashRoutine;
    private static Sprite cachedSparkSprite;

    private void Awake()
    {
        playerSprite = GetComponent<SpriteRenderer>();
        if (playerSprite == null)
            playerSprite = GetComponentInChildren<SpriteRenderer>();
    }

    public void ChangeHealth(int amount)
    {
        if (DeathScreenManager.IsDead) return;
        if (StatManager.Instance == null) return;

        // Nếu đang trong thời gian I-frames (bất tử tạm thời) -> miễn nhiễm hoàn toàn sát thương!
        if (amount < 0 && IsInvincible)
        {
            return;
        }

        StatManager.Instance.currentHealth = Mathf.Clamp(
            StatManager.Instance.currentHealth + amount,
            0,
            StatManager.Instance.maxHealth);

        StatManager.Instance.result = (float)StatManager.Instance.currentHealth /
            Mathf.Max(1, StatManager.Instance.maxHealth);

        if (healthText != null)
        {
            healthText.text = StatManager.Instance.currentHealth + "/" + StatManager.Instance.maxHealth;
        }

        if (amount < 0)
        {
            lastHitFrame = Time.frameCount;
            if (gethit != null) gethit.Play();
            TriggerHealthBarUIFlash();
            SpawnPlayerHitVFX();
            StartCoroutine(HitImpactJuiceRoutine());
            if (DeathScreenManager.Instance != null)
                DeathScreenManager.Instance.FlashScreenDamage();

            // Kích hoạt I-frames bất tử + nhấp nháy nếu Finn vẫn còn sống
            if (StatManager.Instance.currentHealth > 0)
            {
                TriggerInvincibilityFrames();
            }
        }

        if (healthAnim != null) healthAnim.Play("HealthUI");

        if (hearts != null && hearts.Length > 0 && hearts[0] != null)
        {
            if (StatManager.Instance.currentHealth <= 0)
            {
                hearts[0].sprite = EmtyHeart;
            }
            else if (StatManager.Instance.result <= 0.21f)
            {
                hearts[0].sprite = Heart1;
            }
            else if (StatManager.Instance.result <= 0.41f)
            {
                hearts[0].sprite = Heart2;
            }
            else if (StatManager.Instance.result <= 0.61f)
            {
                hearts[0].sprite = Heart3;
            }
            else if (StatManager.Instance.result < 1f)
            {
                hearts[0].sprite = Heart4;
            }
            else
            {
                hearts[0].sprite = fullHeart;
            }
        }

        if (StatManager.Instance.currentHealth <= 0)
        {
            Die();
        }
    }

    private void TriggerInvincibilityFrames()
    {
        if (playerSprite == null)
        {
            playerSprite = GetComponent<SpriteRenderer>();
            if (playerSprite == null) playerSprite = GetComponentInChildren<SpriteRenderer>();
        }

        if (invincibilityRoutine != null) StopCoroutine(invincibilityRoutine);
        invincibilityRoutine = StartCoroutine(InvincibilityBlinkRoutine());
    }

    /// <summary>
    /// Chớp đỏ ngay khi trúng đòn rồi nhấp nháy mờ-rõ suốt thời gian I-frames (0.5 - 1.5s)
    /// </summary>
    private IEnumerator InvincibilityBlinkRoutine()
    {
        IsInvincible = true;

        // 1. Chớp đỏ rực báo trúng đòn
        if (playerSprite != null) playerSprite.color = damageFlashColor;
        yield return new WaitForSeconds(damageFlashDuration);

        // 2. Nhấp nháy mờ-rõ liên tục trong thời gian còn lại của I-frames
        float remaining = Mathf.Max(0.2f, invincibilityDuration - damageFlashDuration);
        float elapsed = 0f;
        bool dim = true;
        float blinkInterval = 0.085f;

        while (elapsed < remaining)
        {
            if (playerSprite != null)
            {
                playerSprite.color = dim
                    ? new Color(1f, 1f, 1f, 0.28f)
                    : new Color(1f, 1f, 1f, 1f);
            }
            dim = !dim;
            yield return new WaitForSeconds(blinkInterval);
            elapsed += blinkInterval;
        }

        if (playerSprite != null) playerSprite.color = Color.white;
        IsInvincible = false;
        invincibilityRoutine = null;
    }

    private void TriggerHealthBarUIFlash()
    {
        if (uiFlashRoutine != null) StopCoroutine(uiFlashRoutine);
        uiFlashRoutine = StartCoroutine(FlashHealthBarUIRoutine());
    }

    private IEnumerator FlashHealthBarUIRoutine()
    {
        Color origTextColor = healthText != null ? healthText.color : Color.white;
        Vector3 origHeartScale = (hearts != null && hearts.Length > 0 && hearts[0] != null)
            ? hearts[0].rectTransform.localScale
            : Vector3.one;

        for (int pulse = 0; pulse < 2; pulse++)
        {
            if (hearts != null)
            {
                foreach (var h in hearts)
                {
                    if (h != null)
                    {
                        h.color = new Color(1f, 0.15f, 0.15f, 1f);
                        h.rectTransform.localScale = origHeartScale * 1.12f;
                    }
                }
            }
            if (healthText != null) healthText.color = new Color(1f, 0.25f, 0.25f, 1f);

            yield return new WaitForSecondsRealtime(0.08f);

            if (hearts != null)
            {
                foreach (var h in hearts)
                {
                    if (h != null)
                    {
                        h.color = Color.white;
                        h.rectTransform.localScale = origHeartScale;
                    }
                }
            }
            if (healthText != null) healthText.color = origTextColor;

            yield return new WaitForSecondsRealtime(0.06f);
        }

        uiFlashRoutine = null;
    }

    /// <summary>
    /// Hiệu ứng tia va chạm đỏ-trắng bắn tỏa ra từ Finn khi bị đánh trúng
    /// </summary>
    private void SpawnPlayerHitVFX()
    {
        Sprite spark = GetSparkSprite();
        int count = 10;
        for (int i = 0; i < count; i++)
        {
            GameObject p = new GameObject("PlayerHitSpark");
            p.transform.position = transform.position + new Vector3(0f, 0.35f, 0f);
            float size = Random.Range(0.10f, 0.22f);
            p.transform.localScale = Vector3.one * size;

            SpriteRenderer psr = p.AddComponent<SpriteRenderer>();
            psr.sprite = spark;
            psr.sortingOrder = 20;
            psr.color = (i % 2 == 0) ? new Color(1f, 0.22f, 0.22f, 1f) : new Color(1f, 0.92f, 0.85f, 1f);

            float angle = (i * (360f / count) + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(2.4f, 4.8f);
            StartCoroutine(AnimateSparkRoutine(p, psr, vel, Random.Range(0.18f, 0.30f)));
        }
    }

    private IEnumerator AnimateSparkRoutine(GameObject obj, SpriteRenderer psr, Vector2 velocity, float dur)
    {
        float t = 0f;
        Color startC = psr.color;
        Vector3 startScale = obj.transform.localScale;
        while (t < dur && obj != null)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / dur);
            obj.transform.position += (Vector3)(velocity * (1f - p * 0.6f) * Time.unscaledDeltaTime);
            obj.transform.localScale = startScale * (1f - p * 0.7f);
            psr.color = new Color(startC.r, startC.g, startC.b, 1f - p);
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    /// <summary>
    /// Hiệu ứng khựng nhẹ (Hitstop 0.04s) + co giãn người nhẹ khi dính đòn
    /// </summary>
    private IEnumerator HitImpactJuiceRoutine()
    {
        float prevScale = Time.timeScale;
        if (prevScale > 0.1f)
        {
            Time.timeScale = 0.08f;
            yield return new WaitForSecondsRealtime(0.042f);
            if (!DeathScreenManager.IsDead && Time.timeScale > 0f)
                Time.timeScale = 1f;
        }
    }

    private static Sprite GetSparkSprite()
    {
        if (cachedSparkSprite != null) return cachedSparkSprite;
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                tex.SetPixel(x, y, Color.white);
        tex.Apply();
        cachedSparkSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        return cachedSparkSprite;
    }

    public void Die()
    {
        IsInvincible = false;
        if (invincibilityRoutine != null)
        {
            StopCoroutine(invincibilityRoutine);
            invincibilityRoutine = null;
        }
        if (playerSprite != null) playerSprite.color = Color.white;

        if (DeathScreenManager.Instance != null)
        {
            DeathScreenManager.Instance.TriggerDeathSequence();
        }
    }
}

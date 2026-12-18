using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class SceneChanger : MonoBehaviour
{
    [Header("Cấu hình chuyển Scene")]
    public string SceneToLoad;
    public Vector2 newPlayerPosition;

    [Tooltip("Bật nếu muốn tự động đưa nhân vật tới điểm Player_SpawnPoint trong map mới (rất tiện cho IceKingdom)")]
    public bool useAutoSpawnPoint = false;

    [Header("Khóa cổng khi Boss còn sống")]
    [Tooltip("Tự động khóa cổng không cho tele thoát ra ngoài nếu trong map hiện tại vẫn còn Boss chưa bị tiêu diệt")]
    public bool lockWhileBossAlive = true;
    public Sprite lockedSprite;
    public Sprite unlockedSprite;

    private Light2D portalLight;
    private SpriteRenderer portalSr;
    private float lastWarningTime = -10f;

    private void Awake()
    {
        portalLight = GetComponent<Light2D>();
        portalSr = GetComponent<SpriteRenderer>();

        // Chỉ gắn hoạt ảnh mở cửa vào bên trong cho duy nhất Cửa Lối Vào đầu tiên của Tháp Băng (giữ nguyên cầu thang các tầng)
        if (gameObject.name == "Portal_To_IceTower_Floor1" && GetComponent<TowerDoorAnimator>() == null)
        {
            gameObject.AddComponent<TowerDoorAnimator>();
        }
    }

    private void Update()
    {
        // Đổi màu ánh sáng & sprite cổng trực quan: Đỏ/Đóng = Đang bị khóa/phong ấn | Xanh/Mở = Đã mở khóa
        if (lockWhileBossAlive || HasProgressionCondition())
        {
            bool locked = IsLockedByBoss(out _) || IsLockedByProgression(out _);
            if (portalLight != null)
            {
                portalLight.color = locked
                    ? new Color(1f, 0.18f, 0.18f, 1f)
                    : new Color(0.25f, 0.85f, 1f, 1f);
            }

            if (portalSr != null)
            {
                if (locked && lockedSprite != null && portalSr.sprite != lockedSprite)
                    portalSr.sprite = lockedSprite;
                else if (!locked && unlockedSprite != null && portalSr.sprite != unlockedSprite)
                    portalSr.sprite = unlockedSprite;
            }
        }
    }

    private bool HasProgressionCondition()
    {
        if (string.IsNullOrEmpty(SceneToLoad)) return false;
        string target = SceneToLoad.ToLowerInvariant();
        string current = SceneManager.GetActiveScene().name.ToLowerInvariant();

        if (target.Contains("rpg1") && !current.Contains("rpg1")) return true;
        if (target.Contains("icekingdom") && !current.Contains("icekingdom") && !current.Contains("icetower")) return true;
        if (target.Contains("icetower_floor1")) return true;
        return false;
    }

    public bool IsLockedByProgression(out string lockReason)
    {
        lockReason = null;
        if (string.IsNullOrEmpty(SceneToLoad)) return false;

        string target = SceneToLoad.ToLowerInvariant();
        string current = SceneManager.GetActiveScene().name.ToLowerInvariant();
        int playerLv = ExpManager.GetCurrentPlayerLevel();

        // 1. Vào Vương Quốc Kẹo (Rpg1 - Boss Dark Finn): Yêu cầu Level >= 4
        if (target.Contains("rpg1") && !current.Contains("rpg1"))
        {
            if (playerLv < 4)
            {
                lockReason = $"Cần đạt Level 4 để vào Vương Quốc Kẹo! (Hiện tại: Level {playerLv})";
                return true;
            }
        }

        // 2. Vào Vương Quốc Băng (IceKingdom): Chỉ cần đánh bại Dark Finn là mở khóa ngay (không yêu cầu Level)
        if (target.Contains("icekingdom") && !current.Contains("icekingdom") && !current.Contains("icetower"))
        {
            if (!SaveLoadManager.IsDarkFinnDefeated())
            {
                lockReason = "Vương Quốc Băng đang bị phong ấn! Hãy đánh bại Dark Finn để mở khóa!";
                return true;
            }
        }

        // 3. Vào Lâu Đài Băng / Tháp Băng (IceTower_Floor1): Yêu cầu đạt Level đầu vào của Boss Marceline (Level >= 10)
        if (target.Contains("icetower_floor1"))
        {
            if (playerLv < 10)
            {
                lockReason = $"Cần đạt Level 10 để vào Lâu Đài Băng! (Hiện tại: Level {playerLv})";
                return true;
            }
        }

        return false;
    }

    private bool IsLockedByBoss(out string bossDisplayName)
    {
        bossDisplayName = "Boss";
        if (!lockWhileBossAlive) return false;

        Enemy_Boss boss = FindObjectOfType<Enemy_Boss>();
        if (boss == null) return false;

        Enemy_Health hp = boss.Health != null ? boss.Health : boss.GetComponent<Enemy_Health>();
        if (hp != null && hp.currentHealth <= 0 && (!boss.isDarkFinn || boss.hasTriggeredPhase2))
        {
            return false;
        }

        string lower = boss.gameObject.name.ToLower();
        if (lower.Contains("marauder")) bossDisplayName = "Marauder Leader";
        else if (lower.Contains("marceline")) bossDisplayName = "Marceline";
        else if (lower.Contains("ice")) bossDisplayName = "Ice King";
        else bossDisplayName = "Dark Finn";
        return true;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;
        if (SceneTransitionManager.IsTransitioning) return;
        if (Time.unscaledTime < SceneTransitionManager.PortalCooldownUntil) return;
        if (string.IsNullOrEmpty(SceneToLoad)) return;

        // 1. Chặn không cho tele quay lại nếu Boss trong phòng vẫn còn sống!
        if (IsLockedByBoss(out string bossName))
        {
            if (Time.unscaledTime - lastWarningTime >= 2.2f)
            {
                lastWarningTime = Time.unscaledTime;
                string msg = $"Cổng bị phong ấn! Hãy đánh bại {bossName} để mở lối thoát!";
                if (SaveLoadManager.Instance != null)
                {
                    SaveLoadManager.Instance.ShowToast(msg, new Color(1f, 0.32f, 0.32f, 1f));
                }
                Debug.Log($"<color=red>[SceneChanger]</color> {msg}");
            }
            return;
        }

        // 2. Kiểm tra điều kiện tiến trình mở khóa màn chơi (Level / Đánh bại Dark Finn)
        if (IsLockedByProgression(out string progressionMsg))
        {
            if (Time.unscaledTime - lastWarningTime >= 2.2f)
            {
                lastWarningTime = Time.unscaledTime;
                if (SaveLoadManager.Instance != null)
                {
                    SaveLoadManager.Instance.ShowToast(progressionMsg, new Color(1f, 0.55f, 0.25f, 1f));
                }
                Debug.Log($"<color=orange>[SceneChanger]</color> {progressionMsg}");
            }
            return;
        }

        if (SceneTransitionManager.Instance != null)
        {
            // Ghi nhớ tọa độ cánh cổng hiện tại để khi tele quay về map này sẽ đứng ngay chỗ cổng vừa tele!
            SceneTransitionManager.RememberExitPortal(SceneManager.GetActiveScene().name, transform.position);
            SceneTransitionManager.Instance.TransitionToScene(SceneToLoad, newPlayerPosition, useAutoSpawnPoint, true);
        }
        else
        {
            collision.transform.position = newPlayerPosition;
            SceneManager.LoadScene(SceneToLoad);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.45f);
        BoxCollider2D box = GetComponent<BoxCollider2D>();
        if (box != null)
        {
            Gizmos.DrawCube(transform.position + (Vector3)box.offset, box.size);
        }
        else
        {
            Gizmos.DrawWireSphere(transform.position, 0.8f);
        }
    }
}

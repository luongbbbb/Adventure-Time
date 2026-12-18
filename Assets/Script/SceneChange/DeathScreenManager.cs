using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DeathScreenManager : MonoBehaviour
{
    public static DeathScreenManager Instance { get; private set; }
    public static bool IsDead { get; private set; }

    private CanvasGroup deathOverlayGroup;
    private Text deathTitleText;
    private Text deathSubText;

    private CanvasGroup redFlashGroup;
    private Coroutine redFlashRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        DeathScreenManager existing = FindObjectOfType<DeathScreenManager>();
        if (existing != null) return;

        GameObject go = new GameObject("DeathScreenManager");
        go.AddComponent<DeathScreenManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildDeathAndFlashUI();
    }

    /// <summary>
    /// Hiệu ứng màn hình ửng đỏ thoáng chốc khi người chơi bị trúng đòn
    /// </summary>
    public void FlashScreenDamage()
    {
        if (redFlashGroup == null) return;
        if (redFlashRoutine != null) StopCoroutine(redFlashRoutine);
        redFlashRoutine = StartCoroutine(RedScreenFlashRoutine());
    }

    private IEnumerator RedScreenFlashRoutine()
    {
        redFlashGroup.alpha = 0.28f;
        float t = 0f;
        float duration = 0.22f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            redFlashGroup.alpha = Mathf.Lerp(0.28f, 0f, t / duration);
            yield return null;
        }
        redFlashGroup.alpha = 0f;
        redFlashRoutine = null;
    }

    /// <summary>
    /// Kích hoạt Death Scene: Tối dần màn hình -> Hiện thông báo hy sinh -> Quay lại điểm Save gần nhất
    /// </summary>
    public void TriggerDeathSequence()
    {
        if (IsDead) return;
        StartCoroutine(DeathSequenceRoutine());
    }

    private IEnumerator DeathSequenceRoutine()
    {
        IsDead = true;
        Time.timeScale = 1f;

        // 1. Khóa di chuyển & ngắt vận tốc của nhân vật
        GameObject playerObj = GameObject.FindWithTag("Player");
        PlayerMovement4 moveComp = null;
        if (playerObj != null)
        {
            if (playerObj.TryGetComponent<Rigidbody2D>(out var rb))
                rb.velocity = Vector2.zero;

            moveComp = playerObj.GetComponent<PlayerMovement4>();
            if (moveComp != null) moveComp.enabled = false;
        }

        bool hasSave = SaveLoadManager.Instance != null && SaveLoadManager.Instance.HasSaveFile();
        if (deathTitleText != null) deathTitleText.text = "BẠN ĐÃ HY SINH";
        if (deathSubText != null)
            deathSubText.text = hasSave
                ? "Đang quay lại điểm lưu gần nhất..."
                : "Chưa có bản lưu • Đang hồi sinh tại đầu khu vực...";

        // 2. Tối dần màn hình (Fade to Black)
        deathOverlayGroup.blocksRaycasts = true;
        float t = 0f;
        float fadeInDur = 0.85f;
        while (t < fadeInDur)
        {
            t += Time.unscaledDeltaTime;
            deathOverlayGroup.alpha = Mathf.Clamp01(t / fadeInDur);
            yield return null;
        }
        deathOverlayGroup.alpha = 1f;

        // 3. Giữ màn hình tối một lúc để tạo kịch tính
        yield return new WaitForSecondsRealtime(1.5f);

        // 4. Quay lại điểm Save gần nhất (hoặc hồi sinh đầy máu tại điểm đầu bản đồ nếu chưa từng Save)
        if (hasSave)
        {
            SaveLoadManager.Instance.LoadGame();
            // Đợi SceneTransitionManager (nếu chuyển map) hoàn tất hoặc 1 frame nếu cùng map
            yield return new WaitForSecondsRealtime(0.2f);
            while (SceneTransitionManager.IsTransitioning)
            {
                yield return null;
            }
        }
        else
        {
            // Chưa từng Save -> Hồi đầy máu và reload lại chính Scene hiện tại để reset Boss & quái vật
            if (StatManager.Instance != null)
            {
                StatManager.Instance.currentHealth = StatManager.Instance.maxHealth;
                StatManager.Instance.UpdateMaxHealth(0);
            }

            string currentScene = SceneManager.GetActiveScene().name;
            if (SceneTransitionManager.Instance != null)
            {
                SceneTransitionManager.Instance.TransitionToScene(currentScene, null, true);
                yield return new WaitForSecondsRealtime(0.2f);
                while (SceneTransitionManager.IsTransitioning)
                {
                    yield return null;
                }
            }
            else
            {
                SceneManager.LoadScene(currentScene);
                yield return null;
            }
        }

        // Mở khóa lại điều khiển và đảm bảo màu sprite trở lại bình thường
        GameObject revivedPlayer = GameObject.FindWithTag("Player");
        if (revivedPlayer != null)
        {
            if (revivedPlayer.TryGetComponent<PlayerMovement4>(out var pm)) pm.enabled = true;
            if (revivedPlayer.TryGetComponent<SpriteRenderer>(out var sr)) sr.color = Color.white;
        }
        else if (moveComp != null)
        {
            moveComp.enabled = true;
        }

        // 5. Làm sáng màn hình trở lại (Fade Out)
        t = 0f;
        float fadeOutDur = 0.65f;
        while (t < fadeOutDur)
        {
            t += Time.unscaledDeltaTime;
            deathOverlayGroup.alpha = 1f - Mathf.Clamp01(t / fadeOutDur);
            yield return null;
        }

        deathOverlayGroup.alpha = 0f;
        deathOverlayGroup.blocksRaycasts = false;
        IsDead = false;
    }

    private void BuildDeathAndFlashUI()
    {
        GameObject canvasObj = new GameObject("DeathAndFlashCanvas");
        canvasObj.transform.SetParent(transform);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1010; // Nằm trên cùng khi chết

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // --- A. LỚP CHỚP ĐỎ MÀN HÌNH KHI MẤT MÁU ---
        GameObject flashObj = new GameObject("RedDamageFlash");
        flashObj.transform.SetParent(canvasObj.transform, false);
        RectTransform flashRect = flashObj.AddComponent<RectTransform>();
        flashRect.anchorMin = Vector2.zero;
        flashRect.anchorMax = Vector2.one;
        flashRect.offsetMin = Vector2.zero;
        flashRect.offsetMax = Vector2.zero;

        Image flashImg = flashObj.AddComponent<Image>();
        flashImg.color = new Color(0.85f, 0.05f, 0.05f, 1f);
        flashImg.raycastTarget = false;

        redFlashGroup = flashObj.AddComponent<CanvasGroup>();
        redFlashGroup.alpha = 0f;
        redFlashGroup.blocksRaycasts = false;
        redFlashGroup.interactable = false;

        // --- B. MÀN HÌNH TỐI KHI CHẾT (DEATH OVERLAY) ---
        GameObject deathObj = new GameObject("DeathOverlay");
        deathObj.transform.SetParent(canvasObj.transform, false);
        RectTransform deathRect = deathObj.AddComponent<RectTransform>();
        deathRect.anchorMin = Vector2.zero;
        deathRect.anchorMax = Vector2.one;
        deathRect.offsetMin = Vector2.zero;
        deathRect.offsetMax = Vector2.zero;

        Image deathBg = deathObj.AddComponent<Image>();
        deathBg.color = new Color(0.02f, 0.01f, 0.02f, 0.96f);

        deathOverlayGroup = deathObj.AddComponent<CanvasGroup>();
        deathOverlayGroup.alpha = 0f;
        deathOverlayGroup.blocksRaycasts = false;
        deathOverlayGroup.interactable = false;

        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 64);

        // Chữ tiêu đề đỏ máu "BẠN ĐÃ HY SINH"
        GameObject titleObj = new GameObject("DeathTitle");
        titleObj.transform.SetParent(deathObj.transform, false);
        RectTransform tRect = titleObj.AddComponent<RectTransform>();
        tRect.anchoredPosition = new Vector2(0f, 36f);
        tRect.sizeDelta = new Vector2(1100f, 100f);

        deathTitleText = titleObj.AddComponent<Text>();
        deathTitleText.font = vnFont;
        deathTitleText.fontSize = 68;
        deathTitleText.fontStyle = FontStyle.Bold;
        deathTitleText.alignment = TextAnchor.MiddleCenter;
        deathTitleText.color = new Color(0.92f, 0.16f, 0.16f, 1f);
        deathTitleText.raycastTarget = false;

        Shadow shadow = titleObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(3f, -3f);

        // Phụ đề
        GameObject subObj = new GameObject("DeathSubtitle");
        subObj.transform.SetParent(deathObj.transform, false);
        RectTransform sRect = subObj.AddComponent<RectTransform>();
        sRect.anchoredPosition = new Vector2(0f, -45f);
        sRect.sizeDelta = new Vector2(1000f, 60f);

        deathSubText = subObj.AddComponent<Text>();
        deathSubText.font = vnFont;
        deathSubText.fontSize = 26;
        deathSubText.fontStyle = FontStyle.Italic;
        deathSubText.alignment = TextAnchor.MiddleCenter;
        deathSubText.color = new Color(0.85f, 0.85f, 0.88f, 0.95f);
        deathSubText.raycastTarget = false;
    }
}

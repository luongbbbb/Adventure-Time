using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Điểm lưu (Checkpoint) theo phong cách bia đá cổ ngữ.
/// Khi Finn tiến lại gần và nhấn phím E:
/// 1. Phát hoạt ảnh bia đá bừng sáng (activate -> active).
/// 2. Màn hình tối đen dần lại, hiện thông báo Checkpoint.
/// 3. Hồi FULL 100% máu cho Finn & tự động lưu tiến trình (SaveLoadManager).
/// 4. Màn hình sáng trở lại để tiếp tục phiêu lưu.
/// </summary>
public class Checkpoint : MonoBehaviour
{
    [Header("Phím tương tác")]
    public KeyCode interactKey = KeyCode.E;

    [Header("Sprites hoạt ảnh (tự gán sẵn trong Prefab)")]
    public Sprite inactiveSprite;
    public Sprite[] activateFrames;
    public Sprite[] activeFrames;
    public float animationFps = 10f;

    [Header("Hiệu ứng đèn xanh ngọc")]
    public Light2D checkpointLight;

    private SpriteRenderer sr;
    private bool playerInRange = false;
    private bool isActivated = false;
    private bool isInteracting = false;

    private float animTimer = 0f;
    private int activeFrameIdx = 0;

    // UI dùng chung cho tất cả các Checkpoint trong game (Prompt nhấn E + Màn hình đen Fade)
    private static CanvasGroup promptGroup;
    private static Text promptText;
    private static CanvasGroup fadeOverlayGroup;
    private static Text fadeTitleText;
    private static Text fadeSubText;
    private static bool uiBuilt = false;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (checkpointLight == null) checkpointLight = GetComponent<Light2D>();

        if (sr != null && inactiveSprite != null)
            sr.sprite = inactiveSprite;

        if (checkpointLight != null)
        {
            checkpointLight.color = new Color(0.28f, 0.96f, 0.68f, 1f);
            checkpointLight.intensity = 0.45f;
        }

        EnsureCheckpointUI();
    }

    private void Update()
    {
        // Lặp hoạt ảnh phát sáng khi đã kích hoạt
        if (isActivated && !isInteracting && activeFrames != null && activeFrames.Length > 0 && sr != null)
        {
            animTimer += Time.deltaTime;
            if (animTimer >= 1f / animationFps)
            {
                animTimer = 0f;
                activeFrameIdx = (activeFrameIdx + 1) % activeFrames.Length;
                sr.sprite = activeFrames[activeFrameIdx];
            }

            if (checkpointLight != null)
            {
                checkpointLight.intensity = 1.45f + Mathf.Sin(Time.time * 3.5f) * 0.25f;
            }
        }

        // Kiểm tra nhấn phím tương tác E khi đứng gần
        if (playerInRange && !isInteracting && !DeathScreenManager.IsDead && !SceneTransitionManager.IsTransitioning)
        {
            if (Input.GetKeyDown(interactKey))
            {
                StartCoroutine(ActivateAndRestRoutine());
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = true;
        ShowPrompt(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = false;
        ShowPrompt(false);
    }

    private void OnDisable()
    {
        if (playerInRange)
        {
            playerInRange = false;
            ShowPrompt(false);
        }
    }

    private IEnumerator ActivateAndRestRoutine()
    {
        isInteracting = true;
        ShowPrompt(false);

        // 1. Khóa tạm thời di chuyển của Finn trong lúc nghỉ ngơi
        GameObject playerObj = GameObject.FindWithTag("Player");
        PlayerMovement4 moveComp = null;
        if (playerObj != null)
        {
            if (playerObj.TryGetComponent<Rigidbody2D>(out var rb))
                rb.velocity = Vector2.zero;

            moveComp = playerObj.GetComponent<PlayerMovement4>();
            if (moveComp != null) moveComp.enabled = false;
        }

        // 2. Phát hoạt ảnh bia đá bừng sáng (activate/000..009)
        if (activateFrames != null && activateFrames.Length > 0 && sr != null)
        {
            for (int i = 0; i < activateFrames.Length; i++)
            {
                sr.sprite = activateFrames[i];
                if (checkpointLight != null)
                {
                    float p = (float)(i + 1) / activateFrames.Length;
                    checkpointLight.intensity = Mathf.Lerp(0.6f, 2.4f, p);
                }
                yield return new WaitForSeconds(0.065f);
            }
        }

        isActivated = true;

        // 3. Màn hình tối đen dần lại (Fade to Black)
        if (fadeOverlayGroup != null)
        {
            fadeTitleText.text = "ĐIỂM LƯU ĐÃ ĐƯỢC KÍCH HOẠT";
            fadeSubText.text = "Đã hồi phục toàn bộ sinh mệnh • Tiến trình đã được lưu";
            fadeOverlayGroup.blocksRaycasts = true;

            float t = 0f;
            float fadeInDur = 0.45f;
            while (t < fadeInDur)
            {
                t += Time.unscaledDeltaTime;
                fadeOverlayGroup.alpha = Mathf.Clamp01(t / fadeInDur);
                yield return null;
            }
            fadeOverlayGroup.alpha = 1f;
        }

        // 4. HỒI FULL 100% MÁU & LƯU GAME TẠI CHECKPOINT
        RestoreFullHealth(playerObj);
        if (SaveLoadManager.Instance != null)
        {
            SaveLoadManager.Instance.SaveGame("Checkpoint");
        }

        // Giữ màn hình đen trong chốc lát để cảm nhận khoảnh khắc hồi phục
        yield return new WaitForSecondsRealtime(0.95f);

        // 5. Làm sáng màn hình trở lại (Fade Out)
        if (fadeOverlayGroup != null)
        {
            float t = 0f;
            float fadeOutDur = 0.50f;
            while (t < fadeOutDur)
            {
                t += Time.unscaledDeltaTime;
                fadeOverlayGroup.alpha = 1f - Mathf.Clamp01(t / fadeOutDur);
                yield return null;
            }
            fadeOverlayGroup.alpha = 0f;
            fadeOverlayGroup.blocksRaycasts = false;
        }

        // Mở khóa di chuyển cho Finn
        if (moveComp != null) moveComp.enabled = true;
        isInteracting = false;

        if (playerInRange) ShowPrompt(true);
    }

    private void RestoreFullHealth(GameObject playerObj)
    {
        if (StatManager.Instance != null)
        {
            StatManager.Instance.currentHealth = StatManager.Instance.maxHealth;
            StatManager.Instance.UpdateMaxHealth(0);
        }

        PlayerHealth ph = playerObj != null ? playerObj.GetComponent<PlayerHealth>() : FindObjectOfType<PlayerHealth>();
        if (ph != null)
        {
            ph.ChangeHealth(0); // Cập nhật lại hình trái tim đầy (fullHeart) và text HP ngay lập tức
        }
    }

    private void ShowPrompt(bool visible)
    {
        if (promptGroup == null) return;
        promptGroup.alpha = visible ? 1f : 0f;
        if (visible && promptText != null)
        {
            promptText.text = $"[{interactKey}]  Nghỉ ngơi • Hồi đầy máu & Lưu Checkpoint";
        }
    }

    private static void EnsureCheckpointUI()
    {
        if (uiBuilt && promptGroup != null && fadeOverlayGroup != null) return;
        uiBuilt = true;

        GameObject uiRoot = new GameObject("CheckpointSystemUI");
        DontDestroyOnLoad(uiRoot);

        Canvas canvas = uiRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 980;

        CanvasScaler scaler = uiRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 32);

        // --- A. THANH NHẮC NHẤN [E] PHÍA DƯỚI MÀN HÌNH ---
        GameObject pObj = new GameObject("CheckpointPrompt");
        pObj.transform.SetParent(uiRoot.transform, false);
        RectTransform pRect = pObj.AddComponent<RectTransform>();
        pRect.anchorMin = new Vector2(0.5f, 0f);
        pRect.anchorMax = new Vector2(0.5f, 0f);
        pRect.pivot = new Vector2(0.5f, 0f);
        pRect.sizeDelta = new Vector2(640f, 56f);
        pRect.anchoredPosition = new Vector2(0f, 130f);

        Image pBg = pObj.AddComponent<Image>();
        pBg.color = new Color(0.05f, 0.10f, 0.12f, 0.86f);
        pBg.raycastTarget = false;

        Outline pOut = pObj.AddComponent<Outline>();
        pOut.effectColor = new Color(0.28f, 0.96f, 0.68f, 0.9f);
        pOut.effectDistance = new Vector2(2f, -2f);

        promptGroup = pObj.AddComponent<CanvasGroup>();
        promptGroup.alpha = 0f;
        promptGroup.blocksRaycasts = false;
        promptGroup.interactable = false;

        GameObject ptObj = new GameObject("PromptText");
        ptObj.transform.SetParent(pObj.transform, false);
        RectTransform ptRect = ptObj.AddComponent<RectTransform>();
        ptRect.anchorMin = Vector2.zero;
        ptRect.anchorMax = Vector2.one;
        ptRect.offsetMin = Vector2.zero;
        ptRect.offsetMax = Vector2.zero;

        promptText = ptObj.AddComponent<Text>();
        promptText.font = vnFont;
        promptText.fontSize = 24;
        promptText.fontStyle = FontStyle.Bold;
        promptText.alignment = TextAnchor.MiddleCenter;
        promptText.color = new Color(0.75f, 1f, 0.88f, 1f);
        promptText.raycastTarget = false;

        // --- B. MÀN HÌNH TỐI ĐEN KHI TƯƠNG TÁC CHECKPOINT ---
        GameObject fObj = new GameObject("CheckpointFadeOverlay");
        fObj.transform.SetParent(uiRoot.transform, false);
        RectTransform fRect = fObj.AddComponent<RectTransform>();
        fRect.anchorMin = Vector2.zero;
        fRect.anchorMax = Vector2.one;
        fRect.offsetMin = Vector2.zero;
        fRect.offsetMax = Vector2.zero;

        Image fBg = fObj.AddComponent<Image>();
        fBg.color = new Color(0.01f, 0.02f, 0.03f, 0.97f);

        fadeOverlayGroup = fObj.AddComponent<CanvasGroup>();
        fadeOverlayGroup.alpha = 0f;
        fadeOverlayGroup.blocksRaycasts = false;
        fadeOverlayGroup.interactable = false;

        GameObject titleObj = new GameObject("CheckpointTitle");
        titleObj.transform.SetParent(fObj.transform, false);
        RectTransform tRect = titleObj.AddComponent<RectTransform>();
        tRect.anchoredPosition = new Vector2(0f, 28f);
        tRect.sizeDelta = new Vector2(1100f, 80f);

        fadeTitleText = titleObj.AddComponent<Text>();
        fadeTitleText.font = vnFont;
        fadeTitleText.fontSize = 48;
        fadeTitleText.fontStyle = FontStyle.Bold;
        fadeTitleText.alignment = TextAnchor.MiddleCenter;
        fadeTitleText.color = new Color(0.35f, 0.98f, 0.72f, 1f);
        fadeTitleText.raycastTarget = false;

        GameObject subObj = new GameObject("CheckpointSub");
        subObj.transform.SetParent(fObj.transform, false);
        RectTransform sRect = subObj.AddComponent<RectTransform>();
        sRect.anchoredPosition = new Vector2(0f, -38f);
        sRect.sizeDelta = new Vector2(1000f, 50f);

        fadeSubText = subObj.AddComponent<Text>();
        fadeSubText.font = vnFont;
        fadeSubText.fontSize = 25;
        fadeSubText.fontStyle = FontStyle.Italic;
        fadeSubText.alignment = TextAnchor.MiddleCenter;
        fadeSubText.color = new Color(0.88f, 0.94f, 0.92f, 0.95f);
        fadeSubText.raycastTarget = false;
    }
}

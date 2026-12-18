using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Thanh máu Boss cách điệu Gothic Vàng Đồng (phong cách Dark Souls / Elden Ring).
/// Tự động hiện khi giao chiến với Boss (Dark Finn / Ice King), có thanh tụt chậm,
/// vệt sáng trắng ở mép máu và hộp thoại chuyển Phase 2.
/// </summary>
public class BossHealthBarUI : MonoBehaviour
{
    public static BossHealthBarUI Instance { get; private set; }

    private CanvasGroup barGroup;
    private Image trailFillImage;
    private Image mainFillImage;
    private RectTransform edgeGlowRect;
    private Text bossNameText;
    private Text bossHpText;

    // Hộp thoại Boss (hiện khi Dark Finn gục xuống chuyển Phase 2)
    private CanvasGroup dialogueGroup;
    private Text dialogueSpeakerText;
    private Text dialogueBodyText;
    private Coroutine dialogueRoutine;

    private Enemy_Boss activeBoss;
    private float displayedRatio = 1f;
    private float trailRatio = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        BossHealthBarUI existing = FindObjectOfType<BossHealthBarUI>();
        if (existing != null) return;

        GameObject go = new GameObject("BossHealthBarUI");
        go.AddComponent<BossHealthBarUI>();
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
        BuildGothicBossBarUI();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        activeBoss = null;
        if (barGroup != null) barGroup.alpha = 0f;
        if (dialogueGroup != null) dialogueGroup.alpha = 0f;
    }

    public void ShowBossDialogue(string speaker, string message, float staySeconds = 2.4f)
    {
        if (dialogueGroup == null) return;
        if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
        dialogueRoutine = StartCoroutine(BossDialogueRoutine(speaker, message, staySeconds));
    }

    private IEnumerator BossDialogueRoutine(string speaker, string message, float staySeconds)
    {
        dialogueSpeakerText.text = speaker;
        dialogueBodyText.text = "";

        float t = 0f;
        while (t < 0.25f)
        {
            t += Time.unscaledDeltaTime;
            dialogueGroup.alpha = Mathf.Clamp01(t / 0.25f);
            yield return null;
        }
        dialogueGroup.alpha = 1f;

        // Hiệu ứng gõ chữ từng ký tự (Typewriter)
        for (int i = 0; i < message.Length; i++)
        {
            dialogueBodyText.text = message.Substring(0, i + 1);
            yield return new WaitForSecondsRealtime(0.032f);
        }

        yield return new WaitForSecondsRealtime(staySeconds);

        t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            dialogueGroup.alpha = 1f - Mathf.Clamp01(t / 0.45f);
            yield return null;
        }
        dialogueGroup.alpha = 0f;
        dialogueRoutine = null;
    }

    private void Update()
    {
        if (activeBoss == null)
        {
            activeBoss = FindObjectOfType<Enemy_Boss>();
            if (activeBoss == null)
            {
                FadeBar(false);
                return;
            }
            displayedRatio = 1f;
            trailRatio = 1f;
        }

        Enemy_Health hp = activeBoss.Health != null ? activeBoss.Health : activeBoss.GetComponent<Enemy_Health>();
        if (hp == null || (hp.currentHealth <= 0 && (!activeBoss.isDarkFinn || activeBoss.hasTriggeredPhase2)))
        {
            FadeBar(false);
            return;
        }

        GameObject playerObj = GameObject.FindWithTag("Player");
        bool shouldShow = hp.currentHealth < hp.maxHealth || activeBoss.hasTriggeredPhase2;
        if (!shouldShow && playerObj != null)
        {
            float dist = Vector2.Distance(playerObj.transform.position, activeBoss.transform.position);
            shouldShow = dist <= Mathf.Max(activeBoss.playerDetectRange + 2f, 14f);
        }

        FadeBar(shouldShow);
        if (!shouldShow) return;

        // Tên Boss cách điệu chữ hoa giãn chữ phong cách Dark Souls
        string baseName = GetBossDisplayName(activeBoss.gameObject.name);
        if (activeBoss.isEnraged)
        {
            bossNameText.text = baseName + "  —  P H A S E  I I";
            bossNameText.color = new Color(1f, 0.86f, 0.88f, 1f);
            mainFillImage.color = new Color(0.68f, 0.08f, 0.24f, 1f); // Đỏ tím hắc ám đậm
        }
        else
        {
            bossNameText.text = baseName;
            bossNameText.color = new Color(0.95f, 0.92f, 0.84f, 1f); // Trắng ngà cổ điển
            mainFillImage.color = new Color(0.56f, 0.06f, 0.07f, 1f); // Đỏ máu thẫm cổ điển
        }

        float targetRatio = hp.maxHealth > 0 ? Mathf.Clamp01((float)hp.currentHealth / hp.maxHealth) : 0f;

        // Thanh máu chính mượt (khi hồi máu Phase 2 cũng chạy mượt từ 0 lên 100%)
        displayedRatio = Mathf.MoveTowards(displayedRatio, targetRatio, Time.deltaTime * 1.8f);
        mainFillImage.rectTransform.anchorMax = new Vector2(displayedRatio, 1f);

        // Thanh tụt chậm màu trắng-vàng phía sau
        if (trailRatio < displayedRatio)
            trailRatio = displayedRatio;
        else
            trailRatio = Mathf.MoveTowards(trailRatio, displayedRatio, Time.deltaTime * 0.45f);
        trailFillImage.rectTransform.anchorMax = new Vector2(trailRatio, 1f);

        // Vệt sáng trắng dọc ngay mép phải của thanh máu (như ảnh mẫu)
        if (edgeGlowRect != null)
        {
            edgeGlowRect.gameObject.SetActive(displayedRatio > 0.01f && displayedRatio < 0.995f);
            edgeGlowRect.anchorMin = new Vector2(displayedRatio, 0f);
            edgeGlowRect.anchorMax = new Vector2(displayedRatio, 1f);
            edgeGlowRect.anchoredPosition = Vector2.zero;
        }

        bossHpText.text = $"{Mathf.Max(0, hp.currentHealth)} / {hp.maxHealth}";
    }

    private void FadeBar(bool visible)
    {
        if (barGroup == null) return;
        float target = visible ? 1f : 0f;
        barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, target, Time.unscaledDeltaTime * 3.5f);
    }

    private string GetBossDisplayName(string rawName)
    {
        string lower = rawName.ToLower();
        if (lower.Contains("marauder")) return "M A R A U D E R   L E A D E R";
        if (lower.Contains("marceline")) return "M A R C E L I N E ,  V A M P I R E  Q U E E N";
        if (lower.Contains("ice")) return "I C E   K I N G";
        return "D A R K   F I N N ,  T H E  S H A D O W  O F  O O O";
    }

    private void BuildGothicBossBarUI()
    {
        GameObject canvasObj = new GameObject("BossHealthBarCanvas");
        canvasObj.transform.SetParent(transform);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Font serifFont = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman", "Cambria", "Segoe UI" }, 34);
        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 28);

        // --- A. KHUNG THANH MÁU BOSS GOTHIC (Đặt cạnh dưới màn hình cho thoáng tầm nhìn) ---
        GameObject panel = new GameObject("GothicBossBarPanel");
        panel.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.sizeDelta = new Vector2(1060f, 165f);
        panelRect.anchoredPosition = new Vector2(0f, 18f);

        barGroup = panel.AddComponent<CanvasGroup>();
        barGroup.alpha = 0f;
        barGroup.blocksRaycasts = false;
        barGroup.interactable = false;

        // 1. Tên Boss chữ có chân phía trên khung
        GameObject nameObj = new GameObject("BossName");
        nameObj.transform.SetParent(panel.transform, false);
        RectTransform nameRect = nameObj.AddComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0f, 0.72f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;

        bossNameText = nameObj.AddComponent<Text>();
        bossNameText.font = serifFont;
        bossNameText.fontSize = 30;
        bossNameText.alignment = TextAnchor.LowerCenter;
        bossNameText.color = new Color(0.95f, 0.92f, 0.84f, 1f);
        bossNameText.raycastTarget = false;

        Shadow nameShadow = nameObj.AddComponent<Shadow>();
        nameShadow.effectColor = new Color(0f, 0f, 0f, 0.95f);
        nameShadow.effectDistance = new Vector2(2f, -2f);

        // 2. Vùng ruột thanh máu (khớp chuẩn tỉ lệ cửa sổ bên trong BossBarFrame.png: x=74..950 / 1024, y=26..64 / 128)
        GameObject frameContainer = new GameObject("FrameContainer");
        frameContainer.transform.SetParent(panel.transform, false);
        RectTransform fcRect = frameContainer.AddComponent<RectTransform>();
        fcRect.anchorMin = new Vector2(0f, 0f);
        fcRect.anchorMax = new Vector2(1f, 0.75f);
        fcRect.offsetMin = Vector2.zero;
        fcRect.offsetMax = Vector2.zero;

        GameObject innerBar = new GameObject("InnerBarArea");
        innerBar.transform.SetParent(frameContainer.transform, false);
        RectTransform ibRect = innerBar.AddComponent<RectTransform>();
        ibRect.anchorMin = new Vector2(76f / 1024f, 64f / 128f);
        ibRect.anchorMax = new Vector2(948f / 1024f, 102f / 128f);
        ibRect.offsetMin = Vector2.zero;
        ibRect.offsetMax = Vector2.zero;

        Image darkBg = innerBar.AddComponent<Image>();
        darkBg.color = new Color(0.05f, 0.04f, 0.05f, 0.94f);
        darkBg.raycastTarget = false;

        // Thanh tụt chậm trắng-vàng
        GameObject trailObj = new GameObject("TrailFill");
        trailObj.transform.SetParent(innerBar.transform, false);
        RectTransform trailRect = trailObj.AddComponent<RectTransform>();
        trailRect.anchorMin = new Vector2(0f, 0f);
        trailRect.anchorMax = new Vector2(1f, 1f);
        trailRect.offsetMin = Vector2.zero;
        trailRect.offsetMax = Vector2.zero;
        trailFillImage = trailObj.AddComponent<Image>();
        trailFillImage.color = new Color(0.92f, 0.85f, 0.72f, 0.85f);
        trailFillImage.raycastTarget = false;

        // Thanh máu đỏ thẫm chính
        GameObject mainObj = new GameObject("MainFill");
        mainObj.transform.SetParent(innerBar.transform, false);
        RectTransform mainRect = mainObj.AddComponent<RectTransform>();
        mainRect.anchorMin = new Vector2(0f, 0f);
        mainRect.anchorMax = new Vector2(1f, 1f);
        mainRect.offsetMin = Vector2.zero;
        mainRect.offsetMax = Vector2.zero;
        mainFillImage = mainObj.AddComponent<Image>();
        mainFillImage.color = new Color(0.56f, 0.06f, 0.07f, 1f);
        mainFillImage.raycastTarget = false;

        // Lớp bóng tối nhẹ nửa dưới tạo cảm giác 3D tròn khối cho thanh máu
        GameObject glossObj = new GameObject("BottomShade");
        glossObj.transform.SetParent(mainObj.transform, false);
        RectTransform glossRect = glossObj.AddComponent<RectTransform>();
        glossRect.anchorMin = new Vector2(0f, 0f);
        glossRect.anchorMax = new Vector2(1f, 0.45f);
        glossRect.offsetMin = Vector2.zero;
        glossRect.offsetMax = Vector2.zero;
        Image glossImg = glossObj.AddComponent<Image>();
        glossImg.color = new Color(0f, 0f, 0f, 0.35f);
        glossImg.raycastTarget = false;

        // Vệt sáng trắng sắc nét ở mép phải thanh máu (như ảnh mẫu)
        GameObject edgeObj = new GameObject("EdgeWhiteGlow");
        edgeObj.transform.SetParent(innerBar.transform, false);
        edgeGlowRect = edgeObj.AddComponent<RectTransform>();
        edgeGlowRect.sizeDelta = new Vector2(6f, 0f);
        Image edgeImg = edgeObj.AddComponent<Image>();
        edgeImg.color = new Color(1f, 0.96f, 0.92f, 0.95f);
        edgeImg.raycastTarget = false;

        // 3. Khung vàng đồng Gothic phủ lên trên cùng (BossBarFrame.png)
        GameObject frameImgObj = new GameObject("GothicFrameOverlay");
        frameImgObj.transform.SetParent(frameContainer.transform, false);
        RectTransform fiRect = frameImgObj.AddComponent<RectTransform>();
        fiRect.anchorMin = Vector2.zero;
        fiRect.anchorMax = Vector2.one;
        fiRect.offsetMin = Vector2.zero;
        fiRect.offsetMax = Vector2.zero;

        Image frameImg = frameImgObj.AddComponent<Image>();
        frameImg.raycastTarget = false;
        Texture2D frameTex = Resources.Load<Texture2D>("UI/BossBarFrame");
        if (frameTex != null)
        {
            frameTex.filterMode = FilterMode.Bilinear;
            frameImg.sprite = Sprite.Create(frameTex, new Rect(0, 0, frameTex.width, frameTex.height), new Vector2(0.5f, 0.5f));
            frameImg.color = Color.white;
        }
        else
        {
            frameImg.color = new Color(0f, 0f, 0f, 0f);
        }

        // 4. Số HP tinh tế giữa thanh máu
        GameObject hpObj = new GameObject("BossHPText");
        hpObj.transform.SetParent(innerBar.transform, false);
        RectTransform hpRect = hpObj.AddComponent<RectTransform>();
        hpRect.anchorMin = Vector2.zero;
        hpRect.anchorMax = Vector2.one;
        hpRect.offsetMin = Vector2.zero;
        hpRect.offsetMax = Vector2.zero;

        bossHpText = hpObj.AddComponent<Text>();
        bossHpText.font = vnFont;
        bossHpText.fontSize = 18;
        bossHpText.fontStyle = FontStyle.Bold;
        bossHpText.alignment = TextAnchor.MiddleCenter;
        bossHpText.color = new Color(1f, 0.95f, 0.88f, 0.90f);
        bossHpText.raycastTarget = false;

        // --- B. HỘP THOẠI BOSS CHUYỂN PHASE 2 ---
        GameObject dlgObj = new GameObject("BossDialogueBox");
        dlgObj.transform.SetParent(canvasObj.transform, false);
        RectTransform dlgRect = dlgObj.AddComponent<RectTransform>();
        dlgRect.anchorMin = new Vector2(0.5f, 0.5f);
        dlgRect.anchorMax = new Vector2(0.5f, 0.5f);
        dlgRect.sizeDelta = new Vector2(860f, 130f);
        dlgRect.anchoredPosition = new Vector2(0f, -210f);

        Image dlgBg = dlgObj.AddComponent<Image>();
        dlgBg.color = new Color(0.05f, 0.03f, 0.07f, 0.88f);
        dlgBg.raycastTarget = false;

        Outline dlgOutline = dlgObj.AddComponent<Outline>();
        dlgOutline.effectColor = new Color(0.86f, 0.72f, 0.38f, 0.95f);
        dlgOutline.effectDistance = new Vector2(2f, -2f);

        dialogueGroup = dlgObj.AddComponent<CanvasGroup>();
        dialogueGroup.alpha = 0f;
        dialogueGroup.blocksRaycasts = false;
        dialogueGroup.interactable = false;

        GameObject spkObj = new GameObject("Speaker");
        spkObj.transform.SetParent(dlgObj.transform, false);
        RectTransform spkRect = spkObj.AddComponent<RectTransform>();
        spkRect.anchorMin = new Vector2(0f, 0.58f);
        spkRect.anchorMax = new Vector2(1f, 0.95f);
        spkRect.offsetMin = new Vector2(20f, 0f);
        spkRect.offsetMax = new Vector2(-20f, 0f);
        dialogueSpeakerText = spkObj.AddComponent<Text>();
        dialogueSpeakerText.font = serifFont;
        dialogueSpeakerText.fontSize = 24;
        dialogueSpeakerText.fontStyle = FontStyle.Bold;
        dialogueSpeakerText.alignment = TextAnchor.MiddleCenter;
        dialogueSpeakerText.color = new Color(0.95f, 0.78f, 0.42f, 1f);
        dialogueSpeakerText.raycastTarget = false;

        GameObject bodyObj = new GameObject("Body");
        bodyObj.transform.SetParent(dlgObj.transform, false);
        RectTransform bodyRect = bodyObj.AddComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0f, 0.08f);
        bodyRect.anchorMax = new Vector2(1f, 0.58f);
        bodyRect.offsetMin = new Vector2(24f, 0f);
        bodyRect.offsetMax = new Vector2(-24f, 0f);
        dialogueBodyText = bodyObj.AddComponent<Text>();
        dialogueBodyText.font = vnFont;
        dialogueBodyText.fontSize = 28;
        dialogueBodyText.fontStyle = FontStyle.Italic;
        dialogueBodyText.alignment = TextAnchor.MiddleCenter;
        dialogueBodyText.color = Color.white;
        dialogueBodyText.raycastTarget = false;
    }
}

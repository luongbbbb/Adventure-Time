using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AreaBannerManager : MonoBehaviour
{
    public static AreaBannerManager Instance { get; private set; }

    [Serializable]
    public struct RegionInfo
    {
        public string sceneName;
        public string displayTitle;
        public string subtitle;
        public Color accentColor;
    }

    [Header("Danh sách vùng đất theo tên Scene")]
    public List<RegionInfo> regions = new List<RegionInfo>
    {
        new RegionInfo
        {
            sceneName = "SampleScene",
            displayTitle = "NHÀ CÂY CỦA FINN",
            subtitle = "Vùng đồng cỏ bình yên • Xứ sở Ooo",
            accentColor = new Color(0.45f, 0.90f, 0.50f, 1f)
        },
        new RegionInfo
        {
            sceneName = "Rpg1",
            displayTitle = "VƯƠNG QUỐC KẸO",
            subtitle = "Lâu đài Kẹo Ngọt • Nơi bóng tối trỗi dậy",
            accentColor = new Color(1f, 0.48f, 0.72f, 1f)
        },
        new RegionInfo
        {
            sceneName = "IceKingdom",
            displayTitle = "VƯƠNG QUỐC BĂNG",
            subtitle = "Đỉnh núi tuyết vĩnh cửu của Ice King",
            accentColor = new Color(0.36f, 0.88f, 1f, 1f)
        },
        new RegionInfo
        {
            sceneName = "IceTower_Floor1",
            displayTitle = "THÁP BĂNG • TẦNG 1",
            subtitle = "Đấu Trường Hoàng Kim • Marauder Leader",
            accentColor = new Color(1f, 0.84f, 0.30f, 1f)
        },
        new RegionInfo
        {
            sceneName = "IceTower_Floor2",
            displayTitle = "THÁP BĂNG • TẦNG 2",
            subtitle = "Huyết Điện Ma Cà Rồng • Marceline",
            accentColor = new Color(1f, 0.30f, 0.38f, 1f)
        },
        new RegionInfo
        {
            sceneName = "IceTower_Floor3",
            displayTitle = "THÁP BĂNG • ĐỈNH THÁP",
            subtitle = "Ngai Vàng Băng Giá • Ice King",
            accentColor = new Color(0.42f, 0.90f, 1f, 1f)
        }
    };

    [Header("Tùy chọn: Gắn UI Banner có sẵn (Để trống để tự động tạo đẹp sẵn)")]
    public CanvasGroup customBannerGroup;
    public TMP_Text customTitleTMP;
    public TMP_Text customSubtitleTMP;
    public Text customTitleLegacy;
    public Text customSubtitleLegacy;

    [Header("Thời gian hiệu ứng Banner (giây)")]
    public float fadeInDuration = 0.55f;
    public float stayDuration = 2.6f;
    public float fadeOutDuration = 0.75f;
    public float slideDistance = 42f;

    private CanvasGroup runtimeGroup;
    private RectTransform runtimePanelRect;
    private Text runtimeTitleText;
    private Text runtimeSubtitleText;
    private Image runtimeTopLine;
    private Image runtimeBottomLine;

    private Vector2 baseAnchoredPos;
    private Coroutine currentRoutine;

    // Tự động khởi tạo khi chạy game từ BẤT KỲ Scene nào mà không cần kéo thả thủ công
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;

        AreaBannerManager existing = FindObjectOfType<AreaBannerManager>();
        if (existing != null) return;

        GameObject go = new GameObject("AreaBannerManager");
        go.AddComponent<AreaBannerManager>();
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

        if (customBannerGroup == null)
        {
            BuildDefaultBannerUI();
        }
        else
        {
            runtimeGroup = customBannerGroup;
            runtimePanelRect = customBannerGroup.GetComponent<RectTransform>();
            if (runtimePanelRect != null) baseAnchoredPos = runtimePanelRect.anchoredPosition;
            runtimeGroup.alpha = 0f;
            runtimeGroup.blocksRaycasts = false;
            runtimeGroup.interactable = false;
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        // Hiển thị banner ngay cho Scene đầu tiên nếu không phải Menu
        ShowBannerForScene(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ShowBannerForScene(scene.name);
    }

    public void ShowBannerForScene(string sceneName)
    {
        foreach (var region in regions)
        {
            if (string.Equals(region.sceneName, sceneName, StringComparison.OrdinalIgnoreCase))
            {
                ShowBanner(region.displayTitle, region.subtitle, region.accentColor);
                return;
            }
        }

        // Nếu là Menu hoặc scene không nằm trong danh sách -> ẩn banner
        HideImmediately();
    }

    public void ShowBanner(string title, string subtitle, Color accentColor)
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);

        if (customBannerGroup != null)
        {
            if (customTitleTMP != null) customTitleTMP.text = title;
            if (customSubtitleTMP != null) customSubtitleTMP.text = subtitle;
            if (customTitleLegacy != null) customTitleLegacy.text = title;
            if (customSubtitleLegacy != null) customSubtitleLegacy.text = subtitle;
        }
        else
        {
            if (runtimeTitleText != null)
            {
                runtimeTitleText.text = title;
                runtimeTitleText.color = Color.Lerp(Color.white, accentColor, 0.25f);
            }
            if (runtimeSubtitleText != null)
            {
                runtimeSubtitleText.text = subtitle;
            }
            if (runtimeTopLine != null) runtimeTopLine.color = accentColor;
            if (runtimeBottomLine != null) runtimeBottomLine.color = accentColor;
        }

        currentRoutine = StartCoroutine(AnimateBannerRoutine());
    }

    private void HideImmediately()
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        if (runtimeGroup != null) runtimeGroup.alpha = 0f;
    }

    private IEnumerator AnimateBannerRoutine()
    {
        if (runtimeGroup == null) yield break;

        Vector2 startPos = baseAnchoredPos + new Vector2(0f, slideDistance);
        Vector2 endPos = baseAnchoredPos + new Vector2(0f, slideDistance * 0.6f);

        // 1. Trượt xuống + Hiện dần (Fade In)
        float t = 0f;
        while (t < fadeInDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / fadeInDuration);
            float ease = 1f - Mathf.Pow(1f - p, 3f); // EaseOutCubic
            runtimeGroup.alpha = ease;
            if (runtimePanelRect != null)
                runtimePanelRect.anchoredPosition = Vector2.Lerp(startPos, baseAnchoredPos, ease);
            yield return null;
        }

        runtimeGroup.alpha = 1f;
        if (runtimePanelRect != null) runtimePanelRect.anchoredPosition = baseAnchoredPos;

        // 2. Giữ hiển thị để người chơi đọc
        yield return new WaitForSecondsRealtime(stayDuration);

        // 3. Mờ dần & Trượt nhẹ lên (Fade Out)
        t = 0f;
        while (t < fadeOutDuration)
        {
            t += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01(t / fadeOutDuration);
            float ease = p * p; // EaseInQuad
            runtimeGroup.alpha = 1f - ease;
            if (runtimePanelRect != null)
                runtimePanelRect.anchoredPosition = Vector2.Lerp(baseAnchoredPos, endPos, ease);
            yield return null;
        }

        runtimeGroup.alpha = 0f;
        currentRoutine = null;
    }

    private void BuildDefaultBannerUI()
    {
        // Canvas riêng luôn hiển thị trên cùng, không chắn tương tác chuột
        GameObject canvasObj = new GameObject("AreaBannerCanvas");
        canvasObj.transform.SetParent(transform);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 950;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Khung dải Banner đặt phía trên màn hình
        GameObject panelObj = new GameObject("BannerPanel");
        panelObj.transform.SetParent(canvasObj.transform, false);

        runtimePanelRect = panelObj.AddComponent<RectTransform>();
        runtimePanelRect.anchorMin = new Vector2(0.5f, 1f);
        runtimePanelRect.anchorMax = new Vector2(0.5f, 1f);
        runtimePanelRect.pivot = new Vector2(0.5f, 1f);
        runtimePanelRect.sizeDelta = new Vector2(820f, 136f);
        baseAnchoredPos = new Vector2(0f, -72f);
        runtimePanelRect.anchoredPosition = baseAnchoredPos;

        Image bg = panelObj.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.08f, 0.14f, 0.80f);
        bg.raycastTarget = false;

        runtimeGroup = panelObj.AddComponent<CanvasGroup>();
        runtimeGroup.alpha = 0f;
        runtimeGroup.blocksRaycasts = false;
        runtimeGroup.interactable = false;

        // 2 đường viền phát sáng trên và dưới banner
        runtimeTopLine = CreateAccentBar(panelObj.transform, "TopAccentLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -2f), 4f);
        runtimeBottomLine = CreateAccentBar(panelObj.transform, "BottomAccentLine", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 2f), 4f);

        // Dùng font hệ thống Windows để hiển thị tiếng Việt có dấu 100% sắc nét, không bị ô vuông
        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 46);

        // Chữ tiêu đề chính
        GameObject titleObj = new GameObject("TitleText");
        titleObj.transform.SetParent(panelObj.transform, false);
        RectTransform titleRect = titleObj.AddComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 0.42f);
        titleRect.anchorMax = new Vector2(1f, 0.94f);
        titleRect.offsetMin = new Vector2(24f, 0f);
        titleRect.offsetMax = new Vector2(-24f, -6f);

        runtimeTitleText = titleObj.AddComponent<Text>();
        runtimeTitleText.font = vnFont;
        runtimeTitleText.fontSize = 46;
        runtimeTitleText.fontStyle = FontStyle.Bold;
        runtimeTitleText.alignment = TextAnchor.MiddleCenter;
        runtimeTitleText.color = Color.white;
        runtimeTitleText.raycastTarget = false;

        Shadow titleShadow = titleObj.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        titleShadow.effectDistance = new Vector2(2f, -2f);

        // Chữ phụ đề mô tả vùng đất
        GameObject subObj = new GameObject("SubtitleText");
        subObj.transform.SetParent(panelObj.transform, false);
        RectTransform subRect = subObj.AddComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0f, 0.08f);
        subRect.anchorMax = new Vector2(1f, 0.44f);
        subRect.offsetMin = new Vector2(24f, 4f);
        subRect.offsetMax = new Vector2(-24f, 0f);

        runtimeSubtitleText = subObj.AddComponent<Text>();
        runtimeSubtitleText.font = vnFont;
        runtimeSubtitleText.fontSize = 24;
        runtimeSubtitleText.fontStyle = FontStyle.Italic;
        runtimeSubtitleText.alignment = TextAnchor.MiddleCenter;
        runtimeSubtitleText.color = new Color(0.86f, 0.90f, 0.96f, 0.95f);
        runtimeSubtitleText.raycastTarget = false;

        Shadow subShadow = subObj.AddComponent<Shadow>();
        subShadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
        subShadow.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private Image CreateAccentBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, float height)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(-40f, height);
        rect.anchoredPosition = pos;

        Image img = obj.AddComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = false;
        return img;
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }
    public static bool IsTransitioning { get; private set; }
    public static float PortalCooldownUntil { get; private set; }

    // Ghi nhớ tọa độ cánh cổng cuối cùng người chơi vừa bước vào ở mỗi Scene
    // để khi tele quay về (nhất là về Nhà Cây SampleScene), Finn xuất hiện đúng ngay chỗ cổng vừa tele!
    private static readonly Dictionary<string, Vector2> LastExitPortalByScene = new Dictionary<string, Vector2>();

    public static void RememberExitPortal(string fromSceneName, Vector2 portalPosition)
    {
        if (!string.IsNullOrEmpty(fromSceneName))
        {
            LastExitPortalByScene[fromSceneName.ToLower()] = portalPosition;
        }
    }

    [Header("Cấu hình thời gian chuyển cảnh")]
    public float fadeDuration = 0.35f;
    public float minimumLoadingTime = 0.75f;

    private CanvasGroup overlayGroup;
    private Image progressBarFill;
    private Text loadingTitleText;
    private Text loadingPercentText;
    private Text loadingTipText;

    private static readonly string[] LoadingTips = new[]
    {
        "Mẹo: Nhấn F5 để lưu nhanh tiến trình và F9 để tải lại bất cứ lúc nào.",
        "Mẹo: Nhấn ESC để mở bảng Tạm dừng, Lưu/Tải game hoặc về Menu chính.",
        "Mẹo: Nâng cấp cây kỹ năng để mở khóa chiêu Sword Slash và tăng sức mạnh.",
        "Mẹo: Cẩn thận với Ice King ở phía Bắc Vương Quốc Băng — hắn sẽ cuồng nộ khi còn dưới 50% máu!"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        SceneTransitionManager existing = FindObjectOfType<SceneTransitionManager>();
        if (existing != null) return;

        GameObject go = new GameObject("SceneTransitionManager");
        go.AddComponent<SceneTransitionManager>();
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
        BuildLoadingUI();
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
        EnsureSingleEventSystem();
        CleanupDuplicatePlayersAndCameras();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureSingleEventSystem();
        CleanupDuplicatePlayersAndCameras();
    }

    /// <summary>
    /// Đảm bảo LUÔN CÓ ĐÚNG 1 EventSystem sống xuyên suốt mọi Scene
    /// -> Khắc phục 100% lỗi không bấm được bảng Kỹ năng, Inventory, Shop khi sang map khác!
    /// </summary>
    private void EnsureSingleEventSystem()
    {
        EventSystem[] systems = FindObjectsOfType<EventSystem>(true);
        if (systems.Length == 0)
        {
            GameObject esObj = new GameObject("PersistentEventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
            DontDestroyOnLoad(esObj);
            return;
        }

        // Giữ lại 1 EventSystem (ưu tiên cái đã nằm trong DontDestroyOnLoad) và bảo vệ nó
        EventSystem keeper = systems[0];
        foreach (var es in systems)
        {
            if (es.gameObject.scene.name == "DontDestroyOnLoad")
            {
                keeper = es;
                break;
            }
        }

        if (keeper.transform.parent == null && keeper.gameObject.scene.name != "DontDestroyOnLoad")
        {
            DontDestroyOnLoad(keeper.gameObject);
        }

        foreach (var es in systems)
        {
            if (es != keeper)
            {
                Destroy(es.gameObject);
            }
        }
    }

    /// <summary>
    /// Tự động xóa Finn (Player) hoặc Main Camera bị trùng lặp khi chuyển sang Scene mới (vd: IceKingdom)
    /// </summary>
    private void CleanupDuplicatePlayersAndCameras()
    {
        // 1. Dọn Player trùng -> giữ lại duy nhất Finn trong DontDestroyOnLoad
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        if (players.Length > 1)
        {
            GameObject keeper = null;
            foreach (var p in players)
            {
                if (p.scene.name == "DontDestroyOnLoad")
                {
                    keeper = p;
                    break;
                }
            }
            if (keeper == null) keeper = players[0];

            foreach (var p in players)
            {
                if (p != keeper)
                {
                    Destroy(p);
                }
            }
        }

        // 2. Dọn Main Camera lẻ nếu đã có Camera trong DontDestroyOnLoad
        Camera[] cams = FindObjectsOfType<Camera>();
        if (cams.Length > 1)
        {
            bool hasPersistentCam = false;
            foreach (var c in cams)
            {
                if (c.gameObject.scene.name == "DontDestroyOnLoad")
                {
                    hasPersistentCam = true;
                    break;
                }
            }

            if (hasPersistentCam)
            {
                foreach (var c in cams)
                {
                    if (c.gameObject.scene.name != "DontDestroyOnLoad" && c.CompareTag("MainCamera"))
                    {
                        Destroy(c.gameObject);
                    }
                }
            }
        }
    }

    public void TransitionToScene(string sceneName, Vector2? targetPlayerPosition = null, bool autoFindSpawnPoint = false, bool fromPortal = false)
    {
        if (IsTransitioning || string.IsNullOrEmpty(sceneName)) return;
        StartCoroutine(TransitionRoutine(sceneName, targetPlayerPosition, autoFindSpawnPoint, fromPortal));
    }

    private IEnumerator TransitionRoutine(string sceneName, Vector2? targetPlayerPosition, bool autoFindSpawnPoint, bool fromPortal)
    {
        IsTransitioning = true;
        Time.timeScale = 1f;
        string sourceSceneName = SceneManager.GetActiveScene().name;

        if (loadingTitleText != null)
            loadingTitleText.text = "ĐANG TIẾN VÀO " + GetFriendlyRegionName(sceneName);

        if (loadingTipText != null)
            loadingTipText.text = LoadingTips[UnityEngine.Random.Range(0, LoadingTips.Length)];

        SetProgress(0f);

        // 1. Fade In màn hình Loading
        overlayGroup.blocksRaycasts = true;
        yield return FadeCanvas(0f, 1f, fadeDuration);

        GameObject playerBefore = GetPersistentOrActivePlayer();
        if (playerBefore != null && playerBefore.TryGetComponent<Rigidbody2D>(out var rbBefore))
        {
            rbBefore.velocity = Vector2.zero;
        }

        // 2. Tải Scene bất đồng bộ (AsyncOperation)
        AsyncOperation asyncOp = SceneManager.LoadSceneAsync(sceneName);
        if (asyncOp == null)
        {
            Debug.LogError($"[SceneTransitionManager] Không thể tải Scene '{sceneName}'! Hãy kiểm tra File -> Build Settings đã thêm Scene này chưa.");
            yield return FadeCanvas(1f, 0f, fadeDuration);
            overlayGroup.blocksRaycasts = false;
            IsTransitioning = false;
            yield break;
        }

        asyncOp.allowSceneActivation = false;
        float elapsed = 0f;

        while (!asyncOp.isDone)
        {
            elapsed += Time.unscaledDeltaTime;
            float realProgress = Mathf.Clamp01(asyncOp.progress / 0.9f);
            float visualProgress = Mathf.Min(realProgress, Mathf.Clamp01(elapsed / minimumLoadingTime));
            SetProgress(visualProgress);

            if (asyncOp.progress >= 0.9f && elapsed >= minimumLoadingTime)
            {
                SetProgress(1f);
                asyncOp.allowSceneActivation = true;
            }
            yield return null;
        }

        // Chờ 1 frame để các đối tượng trong Scene mới khởi tạo xong
        yield return null;

        // Dọn dẹp trùng lặp và đảm bảo EventSystem hoạt động
        EnsureSingleEventSystem();
        CleanupDuplicatePlayersAndCameras();

        // 3. Đặt vị trí Player AN TOÀN BÊN TRONG MAP MỚI
        GameObject playerAfter = GetPersistentOrActivePlayer();
        if (playerAfter != null && !string.Equals(sceneName, "Menu", System.StringComparison.OrdinalIgnoreCase))
        {
            Vector3 finalPos = ResolveSafeSpawnPosition(sourceSceneName, sceneName, playerAfter.transform.position, targetPlayerPosition, autoFindSpawnPoint, fromPortal);
            playerAfter.transform.position = finalPos;

            if (playerAfter.TryGetComponent<Rigidbody2D>(out var rbAfter))
            {
                rbAfter.velocity = Vector2.zero;
            }
        }

        // Làm mới lại Camera Confiner cho bản đồ mới
        Confinder conf = FindObjectOfType<Confinder>();
        if (conf != null) conf.RefreshConfiner();

        // Thời gian hồi cổng 1.5 giây để tránh vừa sang đã bật ngược lại cổng cũ
        PortalCooldownUntil = Time.unscaledTime + 1.5f;

        // 4. Fade Out mở ra vùng đất mới
        yield return FadeCanvas(1f, 0f, fadeDuration + 0.1f);
        overlayGroup.blocksRaycasts = false;
        IsTransitioning = false;
    }

    private GameObject GetPersistentOrActivePlayer()
    {
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");
        foreach (var p in players)
        {
            if (p.scene.name == "DontDestroyOnLoad") return p;
        }
        return players.Length > 0 ? players[0] : null;
    }

    /// <summary>
    /// Tính toán vị trí xuất hiện an toàn — nếu tọa độ đích nằm ngoài Confinder của bản đồ mới,
    /// tự động kéo Finn vào đúng lối vào bên trong map để không bao giờ bị rơi ra ngoài bản đồ!
    /// </summary>
    private Vector3 ResolveSafeSpawnPosition(string sourceSceneName, string targetSceneName, Vector3 currentPos, Vector2? targetPos, bool autoFindSpawnPoint, bool fromPortal)
    {
        float z = currentPos.z;
        string lowerScene = targetSceneName.ToLower();

        // Ưu tiên 0: Khi đi qua cổng quay về Nhà Cây (SampleScene)
        // -> Tự tìm ĐÚNG cánh cổng tương ứng với map bạn vừa đi về (từ Rpg1 về ra cổng Kẹo, từ IceKingdom về ra cổng Băng!)
        if (fromPortal && lowerScene.Contains("sample"))
        {
            SceneChanger[] portalsInTarget = FindObjectsOfType<SceneChanger>();
            foreach (var portal in portalsInTarget)
            {
                if (portal != null && string.Equals(portal.SceneToLoad, sourceSceneName, System.StringComparison.OrdinalIgnoreCase))
                {
                    Vector2 portalCenter = portal.transform.position;
                    Collider2D pCol = portal.GetComponent<Collider2D>();
                    if (pCol != null) portalCenter = pCol.bounds.center;

                    // Đặt Finn đứng ngay phía dưới mép cổng để không đè kẹt vào trigger
                    return new Vector3(portalCenter.x, portalCenter.y - 1.4f, z);
                }
            }

            if (LastExitPortalByScene.TryGetValue(lowerScene, out Vector2 rememberedPortalPos))
            {
                return new Vector3(rememberedPortalPos.x, rememberedPortalPos.y - 1.4f, z);
            }
        }

        GameObject spawnMarker = GameObject.Find("Player_SpawnPoint");
        PolygonCollider2D confinerPoly = null;
        GameObject confObj = GameObject.FindWithTag("Confinder");
        if (confObj != null) confinerPoly = confObj.GetComponent<PolygonCollider2D>();

        // Ưu tiên 1: Nếu bật autoFindSpawnPoint và map có Player_SpawnPoint
        if (autoFindSpawnPoint && spawnMarker != null)
        {
            return new Vector3(spawnMarker.transform.position.x, spawnMarker.transform.position.y, z);
        }

        // Ưu tiên 2: Dùng tọa độ đích targetPos nếu hợp lệ và nằm TRONG bản đồ
        if (targetPos.HasValue)
        {
            Vector2 candidate = targetPos.Value;
            if (confinerPoly == null || confinerPoly.OverlapPoint(candidate))
            {
                return new Vector3(candidate.x, candidate.y, z);
            }
        }

        // Ưu tiên 3 (Cứu hộ khi tọa độ rơi ra ngoài map): Dùng Player_SpawnPoint hoặc điểm vào phía Nam giữa Confinder
        if (spawnMarker != null)
        {
            return new Vector3(spawnMarker.transform.position.x, spawnMarker.transform.position.y, z);
        }

        if (confinerPoly != null)
        {
            Bounds b = confinerPoly.bounds;
            Vector2 safeInside = new Vector2(b.center.x, b.min.y + Mathf.Min(4.5f, b.size.y * 0.25f));
            if (confinerPoly.OverlapPoint(safeInside))
                return new Vector3(safeInside.x, safeInside.y, z);

            return new Vector3(b.center.x, b.center.y, z);
        }

        return targetPos.HasValue ? new Vector3(targetPos.Value.x, targetPos.Value.y, z) : currentPos;
    }

    private string GetFriendlyRegionName(string sceneName)
    {
        string lower = sceneName.ToLower();
        if (lower.Contains("sample")) return "NHÀ CÂY CỦA FINN...";
        if (lower.Contains("rpg1")) return "VƯƠNG QUỐC KẸO...";
        if (lower.Contains("floor1")) return "THÁP BĂNG • TẦNG 1...";
        if (lower.Contains("floor2")) return "THÁP BĂNG • TẦNG 2...";
        if (lower.Contains("floor3")) return "THÁP BĂNG • ĐỈNH THÁP...";
        if (lower.Contains("ice")) return "VƯƠNG QUỐC BĂNG...";
        if (lower.Contains("menu")) return "MÀN HÌNH CHÍNH...";
        return sceneName.ToUpper() + "...";
    }

    private void SetProgress(float p)
    {
        if (progressBarFill != null)
        {
            progressBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1f);
        }
        if (loadingPercentText != null) loadingPercentText.text = Mathf.RoundToInt(p * 100f) + "%";
    }

    private IEnumerator FadeCanvas(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            overlayGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        overlayGroup.alpha = to;
    }

    private void BuildLoadingUI()
    {
        GameObject canvasObj = new GameObject("LoadingScreenCanvas");
        canvasObj.transform.SetParent(transform);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject panel = new GameObject("LoadingOverlay");
        panel.transform.SetParent(canvasObj.transform, false);
        RectTransform panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Image bg = panel.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.06f, 0.11f, 1f);

        overlayGroup = panel.AddComponent<CanvasGroup>();
        overlayGroup.alpha = 0f;
        overlayGroup.blocksRaycasts = false;
        overlayGroup.interactable = false;

        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 40);

        loadingTitleText = CreateText(panel.transform, vnFont, "ĐANG TẢI BẢN ĐỒ...", 42, FontStyle.Bold, Color.white, new Vector2(0f, 55f), new Vector2(1000f, 70f));

        GameObject barBgObj = new GameObject("ProgressBarBg");
        barBgObj.transform.SetParent(panel.transform, false);
        RectTransform barBgRect = barBgObj.AddComponent<RectTransform>();
        barBgRect.anchoredPosition = new Vector2(0f, -20f);
        barBgRect.sizeDelta = new Vector2(720f, 26f);
        Image barBgImg = barBgObj.AddComponent<Image>();
        barBgImg.color = new Color(0.16f, 0.22f, 0.34f, 1f);

        GameObject barFillObj = new GameObject("ProgressBarFill");
        barFillObj.transform.SetParent(barBgObj.transform, false);
        RectTransform barFillRect = barFillObj.AddComponent<RectTransform>();
        barFillRect.anchorMin = new Vector2(0f, 0f);
        barFillRect.anchorMax = new Vector2(0f, 1f);
        barFillRect.offsetMin = new Vector2(3f, 3f);
        barFillRect.offsetMax = new Vector2(-3f, -3f);

        progressBarFill = barFillObj.AddComponent<Image>();
        progressBarFill.color = new Color(0.32f, 0.85f, 1f, 1f);

        loadingPercentText = CreateText(panel.transform, vnFont, "0%", 26, FontStyle.Bold, new Color(0.6f, 0.92f, 1f), new Vector2(0f, -65f), new Vector2(200f, 40f));
        loadingTipText = CreateText(panel.transform, vnFont, "", 22, FontStyle.Italic, new Color(0.75f, 0.80f, 0.88f), new Vector2(0f, -155f), new Vector2(1100f, 50f));
    }

    private Text CreateText(Transform parent, Font font, string text, int size, FontStyle style, Color color, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;

        Text t = go.AddComponent<Text>();
        t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }
}

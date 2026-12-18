using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Rương Kho Báu chứa vũ khí (mặc định chứa Kiếm Trắng đặt ở Map Nhà Cây SampleScene).
/// Finn tiến lại gần nhấn phím E để mở rương và nhận vũ khí vào Bảng Trang Bị Vũ Khí.
/// </summary>
public class WeaponChest : MonoBehaviour
{
    public WeaponType rewardWeapon = WeaponType.WhiteSword;
    public KeyCode interactKey = KeyCode.E;

    public Sprite closedSprite;
    public Sprite openSprite;
    public Light2D chestLight;

    private SpriteRenderer sr;
    private bool playerInRange = false;
    private bool isOpened = false;

    private static CanvasGroup promptGroup;
    private static Text promptText;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (chestLight == null) chestLight = GetComponent<Light2D>();
        EnsurePromptUI();
    }

    private void Start()
    {
        // Nếu người chơi đã sở hữu vũ khí này rồi -> rương ở trạng thái đã mở
        if (WeaponSystemManager.Instance != null && WeaponSystemManager.Instance.IsUnlocked(rewardWeapon))
        {
            SetOpenedVisual();
        }
        else if (sr != null && closedSprite != null)
        {
            sr.sprite = closedSprite;
        }
    }

    private void Update()
    {
        if (isOpened) return;

        if (chestLight != null)
        {
            chestLight.intensity = 1.2f + Mathf.Sin(Time.time * 4f) * 0.3f;
        }

        if (playerInRange && Input.GetKeyDown(interactKey))
        {
            OpenChest();
        }
    }

    private void OpenChest()
    {
        if (isOpened) return;
        SetOpenedVisual();
        ShowPrompt(false);

        if (WeaponSystemManager.Instance != null)
        {
            WeaponSystemManager.Instance.UnlockWeapon(rewardWeapon, autoEquip: true);
        }
    }

    private void SetOpenedVisual()
    {
        isOpened = true;
        if (sr != null && openSprite != null) sr.sprite = openSprite;
        if (chestLight != null) chestLight.intensity = 0.25f;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isOpened || !other.CompareTag("Player")) return;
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

    private void ShowPrompt(bool visible)
    {
        if (promptGroup == null) return;
        promptGroup.alpha = visible ? 1f : 0f;
        if (visible && promptText != null)
        {
            promptText.text = $"[{interactKey}]  Mở Rương Kho Báu";
        }
    }

    private static void EnsurePromptUI()
    {
        if (promptGroup != null) return;

        GameObject root = new GameObject("ChestPromptCanvas");
        DontDestroyOnLoad(root);

        Canvas c = root.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 975;

        CanvasScaler cs = root.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;

        GameObject box = new GameObject("PromptBox");
        box.transform.SetParent(root.transform, false);
        RectTransform br = box.AddComponent<RectTransform>();
        br.anchorMin = new Vector2(0.5f, 0f);
        br.anchorMax = new Vector2(0.5f, 0f);
        br.pivot = new Vector2(0.5f, 0f);
        br.sizeDelta = new Vector2(420f, 52f);
        br.anchoredPosition = new Vector2(0f, 130f);

        Image bg = box.AddComponent<Image>();
        bg.color = new Color(0.10f, 0.08f, 0.04f, 0.88f);
        bg.raycastTarget = false;

        Outline ol = box.AddComponent<Outline>();
        ol.effectColor = new Color(1f, 0.84f, 0.30f, 0.95f);
        ol.effectDistance = new Vector2(2f, -2f);

        promptGroup = box.AddComponent<CanvasGroup>();
        promptGroup.alpha = 0f;
        promptGroup.blocksRaycasts = false;
        promptGroup.interactable = false;

        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 24);
        GameObject tObj = new GameObject("Text");
        tObj.transform.SetParent(box.transform, false);
        RectTransform tr = tObj.AddComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = Vector2.zero;
        tr.offsetMax = Vector2.zero;

        promptText = tObj.AddComponent<Text>();
        promptText.font = vnFont;
        promptText.fontSize = 24;
        promptText.fontStyle = FontStyle.Bold;
        promptText.alignment = TextAnchor.MiddleCenter;
        promptText.color = new Color(1f, 0.92f, 0.55f, 1f);
        promptText.raycastTarget = false;
    }
}

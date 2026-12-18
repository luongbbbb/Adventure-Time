using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public enum WeaponType
{
    DefaultSword = 0, // Kiếm cơ bản có sẵn từ đầu
    WhiteSword   = 1, // Kiếm Trắng: Tầm đánh xa hơn — Nhận từ Rương ở Map Nhà Cây (SampleScene)
    GrassSword   = 2, // Kiếm Lá: Chém hồi máu — Nhận sau khi đánh bại Boss đầu tiên ở Tháp Băng (Marauder Leader)
    DemonSword   = 3  // Kiếm Quỷ: Đốt máu nguyền rủa liên tục — Nhận sau khi đánh bại Dark Finn (Rpg1)
}

public class WeaponDefinition
{
    public WeaponType type;
    public string displayName;
    public string effectDesc;
    public string obtainHint;
    public string resourceName;
    public int bonusDamage;
    public float bonusRange;
    public Color themeColor;
}

/// <summary>
/// Hệ thống Bảng Trang Bị Vũ Khí (Phím B để mở/đóng, phím 1-4 để đổi nhanh).
/// Tự động quản lý mở khóa, trang bị, hiển thị HUD vũ khí hiện tại và tích hợp Save/Load JSON.
/// </summary>
public class WeaponSystemManager : MonoBehaviour
{
    public static WeaponSystemManager Instance { get; private set; }

    public KeyCode togglePanelKey = KeyCode.B;

    private readonly HashSet<WeaponType> unlockedWeapons = new HashSet<WeaponType> { WeaponType.DefaultSword };
    public WeaponType EquippedWeapon { get; private set; } = WeaponType.DefaultSword;

    private static readonly WeaponDefinition[] AllWeapons = new[]
    {
        new WeaponDefinition
        {
            type = WeaponType.DefaultSword,
            displayName = "KIẾM CƠ BẢN",
            effectDesc = "Vũ khí khởi đầu cân bằng của Finn.",
            obtainHint = "Có sẵn từ đầu",
            resourceName = "Weapons/weapon_default",
            bonusDamage = 0,
            bonusRange = 0f,
            themeColor = new Color(0.85f, 0.85f, 0.90f, 1f)
        },
        new WeaponDefinition
        {
            type = WeaponType.WhiteSword,
            displayName = "KIẾM TRẮNG",
            effectDesc = "Tầm đánh xa vượt trội (+1.25 tầm chém, +1 DMG).",
            obtainHint = "Tìm thấy trong Rương Kho Báu ở Map Nhà Cây",
            resourceName = "Weapons/weapon_white",
            bonusDamage = 1,
            bonusRange = 1.25f,
            themeColor = new Color(0.70f, 0.92f, 1f, 1f)
        },
        new WeaponDefinition
        {
            type = WeaponType.GrassSword,
            displayName = "KIẾM LÁ",
            effectDesc = "Chém trúng kẻ địch tự động hồi +2 HP (+1 DMG).",
            obtainHint = "Đánh bại Boss Tầng 1 Tháp Băng (Marauder Leader)",
            resourceName = "Weapons/weapon_grass",
            bonusDamage = 1,
            bonusRange = 0.25f,
            themeColor = new Color(0.36f, 0.96f, 0.45f, 1f)
        },
        new WeaponDefinition
        {
            type = WeaponType.DemonSword,
            displayName = "KIẾM QUỶ",
            effectDesc = "Nguyền rủa đốt máu 2 DMG/giây trong 4s (+2 DMG).",
            obtainHint = "Đánh bại Boss Dark Finn ở Vương Quốc Kẹo",
            resourceName = "Weapons/weapon_demon",
            bonusDamage = 2,
            bonusRange = 0.2f,
            themeColor = new Color(1f, 0.28f, 0.36f, 1f)
        }
    };

    private readonly Dictionary<WeaponType, Sprite> weaponSprites = new Dictionary<WeaponType, Sprite>();

    // Runtime UI
    private GameObject panelOverlay;
    private GameObject hudBadge;
    private Image hudWeaponIcon;
    private Text hudWeaponName;
    private bool isPanelOpen = false;

    private struct CardUI
    {
        public WeaponType type;
        public Image borderImg;
        public Image iconImg;
        public Text titleText;
        public Text descText;
        public Button equipBtn;
        public Text btnText;
        public Image btnBg;
    }

    private readonly List<CardUI> cardUIs = new List<CardUI>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        WeaponSystemManager existing = FindObjectOfType<WeaponSystemManager>();
        if (existing != null) return;

        GameObject go = new GameObject("WeaponSystemManager");
        go.AddComponent<WeaponSystemManager>();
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

        LoadWeaponSprites();
        BuildWeaponUI();
        RefreshAllUI();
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
        bool isMenu = string.Equals(scene.name, "Menu", StringComparison.OrdinalIgnoreCase);
        if (hudBadge != null) hudBadge.SetActive(!isMenu);
        if (isMenu && isPanelOpen) SetPanelOpen(false);
    }

    private void Update()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (string.Equals(activeScene, "Menu", StringComparison.OrdinalIgnoreCase)) return;
        if (DeathScreenManager.IsDead || SceneTransitionManager.IsTransitioning) return;

        if (Input.GetKeyDown(togglePanelKey))
        {
            SetPanelOpen(!isPanelOpen);
        }

        // Phím tắt 1-4 đổi nhanh vũ khí đã mở khóa
        if (!isPanelOpen)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) TryEquipQuick(WeaponType.DefaultSword);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) TryEquipQuick(WeaponType.WhiteSword);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) TryEquipQuick(WeaponType.GrassSword);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) TryEquipQuick(WeaponType.DemonSword);
        }
        else if (Input.GetKeyDown(KeyCode.Escape))
        {
            SetPanelOpen(false);
        }
    }

    public WeaponDefinition GetEquippedDefinition()
    {
        return GetDefinition(EquippedWeapon);
    }

    public WeaponDefinition GetDefinition(WeaponType type)
    {
        foreach (var def in AllWeapons)
            if (def.type == type) return def;
        return AllWeapons[0];
    }

    public bool IsUnlocked(WeaponType type)
    {
        return unlockedWeapons.Contains(type);
    }

    public void UnlockWeapon(WeaponType type, bool autoEquip = false)
    {
        bool isNew = unlockedWeapons.Add(type);
        var def = GetDefinition(type);

        if (autoEquip || isNew)
        {
            if (autoEquip) EquippedWeapon = type;
            RefreshAllUI();

            if (isNew && SaveLoadManager.Instance != null)
            {
                SaveLoadManager.Instance.ShowToast(
                    $"Nhận được vũ khí mới: {def.displayName}! (Nhấn B để trang bị)",
                    def.themeColor);
            }
        }
    }

    public bool EquipWeapon(WeaponType type)
    {
        if (!unlockedWeapons.Contains(type)) return false;

        EquippedWeapon = type;
        RefreshAllUI();

        var def = GetDefinition(type);
        if (SaveLoadManager.Instance != null)
        {
            SaveLoadManager.Instance.ShowToast($"Đã trang bị: {def.displayName}", def.themeColor);
        }
        return true;
    }

    private void TryEquipQuick(WeaponType type)
    {
        if (!unlockedWeapons.Contains(type))
        {
            var def = GetDefinition(type);
            if (SaveLoadManager.Instance != null)
                SaveLoadManager.Instance.ShowToast($"Chưa mở khóa {def.displayName}!", new Color(1f, 0.65f, 0.35f));
            return;
        }
        EquipWeapon(type);
    }

    // Dữ liệu hỗ trợ Save/Load JSON
    public List<int> GetUnlockedWeaponIds()
    {
        List<int> list = new List<int>();
        foreach (var w in unlockedWeapons) list.Add((int)w);
        return list;
    }

    public void RestoreWeaponSaveData(List<int> unlockedIds, int equippedId)
    {
        unlockedWeapons.Clear();
        unlockedWeapons.Add(WeaponType.DefaultSword);
        if (unlockedIds != null)
        {
            foreach (int id in unlockedIds)
            {
                if (Enum.IsDefined(typeof(WeaponType), id))
                    unlockedWeapons.Add((WeaponType)id);
            }
        }

        WeaponType eq = Enum.IsDefined(typeof(WeaponType), equippedId) ? (WeaponType)equippedId : WeaponType.DefaultSword;
        EquippedWeapon = unlockedWeapons.Contains(eq) ? eq : WeaponType.DefaultSword;
        RefreshAllUI();
    }

    public void SetPanelOpen(bool open)
    {
        isPanelOpen = open;
        Time.timeScale = open ? 0f : 1f;
        if (panelOverlay != null) panelOverlay.SetActive(open);
        if (open) RefreshAllUI();
    }

    private void LoadWeaponSprites()
    {
        foreach (var def in AllWeapons)
        {
            Texture2D tex = Resources.Load<Texture2D>(def.resourceName);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                weaponSprites[def.type] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
        }
    }

    private void RefreshAllUI()
    {
        var eqDef = GetEquippedDefinition();
        if (hudWeaponName != null)
        {
            hudWeaponName.text = $"{eqDef.displayName}\n[B] Đổi vũ khí";
            hudWeaponName.color = eqDef.themeColor;
        }
        if (hudWeaponIcon != null && weaponSprites.TryGetValue(EquippedWeapon, out var sp))
        {
            hudWeaponIcon.sprite = sp;
            hudWeaponIcon.color = Color.white;
        }

        foreach (var card in cardUIs)
        {
            bool unlocked = unlockedWeapons.Contains(card.type);
            bool equipped = EquippedWeapon == card.type;
            var def = GetDefinition(card.type);

            if (card.iconImg != null)
            {
                card.iconImg.color = unlocked ? Color.white : new Color(0.18f, 0.18f, 0.22f, 0.85f);
            }

            if (card.titleText != null)
            {
                card.titleText.text = unlocked ? def.displayName : "??? (" + def.displayName + ")";
                card.titleText.color = unlocked ? def.themeColor : new Color(0.55f, 0.55f, 0.62f, 1f);
            }

            if (card.descText != null)
            {
                card.descText.text = unlocked ? def.effectDesc : ("Cách nhận: " + def.obtainHint);
                card.descText.color = unlocked ? new Color(0.92f, 0.94f, 0.98f, 1f) : new Color(0.65f, 0.65f, 0.72f, 1f);
            }

            if (card.borderImg != null)
            {
                card.borderImg.color = equipped
                    ? new Color(1f, 0.84f, 0.28f, 1f)
                    : (unlocked ? new Color(0.28f, 0.36f, 0.48f, 1f) : new Color(0.16f, 0.18f, 0.24f, 1f));
            }

            if (card.equipBtn != null)
            {
                card.equipBtn.interactable = unlocked && !equipped;
                card.btnText.text = equipped ? "ĐANG TRANG BỊ" : (unlocked ? "TRANG BỊ" : "CHƯA MỞ KHÓA");
                card.btnBg.color = equipped
                    ? new Color(0.75f, 0.58f, 0.15f, 1f)
                    : (unlocked ? new Color(0.16f, 0.55f, 0.38f, 1f) : new Color(0.22f, 0.22f, 0.26f, 1f));
            }
        }
    }

    private void BuildWeaponUI()
    {
        GameObject canvasObj = new GameObject("WeaponSystemCanvas");
        canvasObj.transform.SetParent(transform);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 920;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        Font vnFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 24);

        // --- A. Ô HUD NHỎ GÓC DƯỚI BÊN TRÁI HIỆN VŨ KHÍ ĐANG CẦM (BẤM VÀO ĐỂ MỞ BẢNG) ---
        hudBadge = new GameObject("EquippedWeaponHUD");
        hudBadge.transform.SetParent(canvasObj.transform, false);
        RectTransform hudRect = hudBadge.AddComponent<RectTransform>();
        hudRect.anchorMin = new Vector2(0f, 0f);
        hudRect.anchorMax = new Vector2(0f, 0f);
        hudRect.pivot = new Vector2(0f, 0f);
        hudRect.sizeDelta = new Vector2(270f, 82f);
        hudRect.anchoredPosition = new Vector2(24f, 24f);

        Image hudBg = hudBadge.AddComponent<Image>();
        hudBg.color = new Color(0.06f, 0.09f, 0.15f, 0.85f);
        Outline hudOut = hudBadge.AddComponent<Outline>();
        hudOut.effectColor = new Color(0.45f, 0.72f, 0.95f, 0.85f);
        hudOut.effectDistance = new Vector2(2f, -2f);

        Button hudBtn = hudBadge.AddComponent<Button>();
        hudBtn.targetGraphic = hudBg;
        hudBtn.onClick.AddListener(() => SetPanelOpen(!isPanelOpen));

        GameObject hIconObj = new GameObject("Icon");
        hIconObj.transform.SetParent(hudBadge.transform, false);
        RectTransform hiRect = hIconObj.AddComponent<RectTransform>();
        hiRect.anchorMin = new Vector2(0f, 0.5f);
        hiRect.anchorMax = new Vector2(0f, 0.5f);
        hiRect.sizeDelta = new Vector2(58f, 58f);
        hiRect.anchoredPosition = new Vector2(42f, 0f);
        hudWeaponIcon = hIconObj.AddComponent<Image>();
        hudWeaponIcon.preserveAspect = true;
        hudWeaponIcon.raycastTarget = false;

        GameObject hTextObj = new GameObject("Name");
        hTextObj.transform.SetParent(hudBadge.transform, false);
        RectTransform htRect = hTextObj.AddComponent<RectTransform>();
        htRect.anchorMin = new Vector2(0f, 0f);
        htRect.anchorMax = new Vector2(1f, 1f);
        htRect.offsetMin = new Vector2(82f, 6f);
        htRect.offsetMax = new Vector2(-10f, -6f);
        hudWeaponName = hTextObj.AddComponent<Text>();
        hudWeaponName.font = vnFont;
        hudWeaponName.fontSize = 19;
        hudWeaponName.fontStyle = FontStyle.Bold;
        hudWeaponName.alignment = TextAnchor.MiddleLeft;
        hudWeaponName.raycastTarget = false;

        // --- B. BẢNG TRANG BỊ VŨ KHÍ (PHÍM B) ---
        panelOverlay = new GameObject("WeaponPanelOverlay");
        panelOverlay.transform.SetParent(canvasObj.transform, false);
        RectTransform ovRect = panelOverlay.AddComponent<RectTransform>();
        ovRect.anchorMin = Vector2.zero;
        ovRect.anchorMax = Vector2.one;
        ovRect.offsetMin = Vector2.zero;
        ovRect.offsetMax = Vector2.zero;
        Image ovBg = panelOverlay.AddComponent<Image>();
        ovBg.color = new Color(0f, 0f, 0f, 0.68f);

        GameObject window = new GameObject("WeaponWindow");
        window.transform.SetParent(panelOverlay.transform, false);
        RectTransform winRect = window.AddComponent<RectTransform>();
        winRect.sizeDelta = new Vector2(960f, 640f);
        Image winBg = window.AddComponent<Image>();
        winBg.color = new Color(0.07f, 0.10f, 0.17f, 0.97f);
        Outline winOut = window.AddComponent<Outline>();
        winOut.effectColor = new Color(0.85f, 0.72f, 0.36f, 0.95f);
        winOut.effectDistance = new Vector2(2f, -2f);

        CreateText(window.transform, vnFont, "BẢNG TRANG BỊ VŨ KHÍ", 34, FontStyle.Bold, new Color(1f, 0.88f, 0.48f), new Vector2(0f, 272f), new Vector2(700f, 52f));
        CreateText(window.transform, vnFont, "Nhấn phím [B] để đóng • Phím [1 - 4] để đổi nhanh khi chiến đấu", 19, FontStyle.Italic, new Color(0.75f, 0.82f, 0.90f), new Vector2(0f, 232f), new Vector2(780f, 32f));

        // 4 thẻ vũ khí xếp gọn 2x2
        Vector2[] cardPositions =
        {
            new Vector2(-225f,  75f),
            new Vector2( 225f,  75f),
            new Vector2(-225f, -135f),
            new Vector2( 225f, -135f),
        };

        for (int i = 0; i < AllWeapons.Length; i++)
        {
            var def = AllWeapons[i];
            cardUIs.Add(CreateWeaponCard(window.transform, vnFont, def, cardPositions[i], i + 1));
        }

        // Nút đóng phía dưới
        GameObject closeObj = new GameObject("CloseBtn");
        closeObj.transform.SetParent(window.transform, false);
        RectTransform cRect = closeObj.AddComponent<RectTransform>();
        cRect.anchoredPosition = new Vector2(0f, -278f);
        cRect.sizeDelta = new Vector2(220f, 46f);
        Image cImg = closeObj.AddComponent<Image>();
        cImg.color = new Color(0.62f, 0.22f, 0.26f, 1f);
        Button cBtn = closeObj.AddComponent<Button>();
        cBtn.targetGraphic = cImg;
        cBtn.onClick.AddListener(() => SetPanelOpen(false));
        CreateText(closeObj.transform, vnFont, "ĐÓNG (B)", 22, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(200f, 40f));

        panelOverlay.SetActive(false);
    }

    private CardUI CreateWeaponCard(Transform parent, Font font, WeaponDefinition def, Vector2 pos, int hotkeyNum)
    {
        GameObject borderObj = new GameObject("Card_" + def.type);
        borderObj.transform.SetParent(parent, false);
        RectTransform bRect = borderObj.AddComponent<RectTransform>();
        bRect.anchoredPosition = pos;
        bRect.sizeDelta = new Vector2(420f, 185f);
        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.color = new Color(0.28f, 0.36f, 0.48f, 1f);

        GameObject inner = new GameObject("Inner");
        inner.transform.SetParent(borderObj.transform, false);
        RectTransform iRect = inner.AddComponent<RectTransform>();
        iRect.anchorMin = Vector2.zero;
        iRect.anchorMax = Vector2.one;
        iRect.offsetMin = new Vector2(3f, 3f);
        iRect.offsetMax = new Vector2(-3f, -3f);
        Image innerBg = inner.AddComponent<Image>();
        innerBg.color = new Color(0.10f, 0.14f, 0.22f, 1f);

        // Khung Icon kiếm bên trái
        GameObject iconFrame = new GameObject("IconFrame");
        iconFrame.transform.SetParent(inner.transform, false);
        RectTransform ifRect = iconFrame.AddComponent<RectTransform>();
        ifRect.anchoredPosition = new Vector2(-142f, 10f);
        ifRect.sizeDelta = new Vector2(104f, 104f);
        Image ifBg = iconFrame.AddComponent<Image>();
        ifBg.color = new Color(0.05f, 0.08f, 0.13f, 1f);

        GameObject iconObj = new GameObject("WeaponIcon");
        iconObj.transform.SetParent(iconFrame.transform, false);
        RectTransform icRect = iconObj.AddComponent<RectTransform>();
        icRect.anchorMin = Vector2.zero;
        icRect.anchorMax = Vector2.one;
        icRect.offsetMin = new Vector2(10f, 10f);
        icRect.offsetMax = new Vector2(-10f, -10f);
        Image iconImg = iconObj.AddComponent<Image>();
        iconImg.preserveAspect = true;
        if (weaponSprites.TryGetValue(def.type, out var sp)) iconImg.sprite = sp;

        CreateText(inner.transform, font, $"[{hotkeyNum}]", 18, FontStyle.Bold, new Color(0.65f, 0.72f, 0.85f), new Vector2(-142f, -62f), new Vector2(80f, 26f));

        // Tên & Mô tả hiệu ứng
        Text titleText = CreateText(inner.transform, font, def.displayName, 22, FontStyle.Bold, def.themeColor, new Vector2(56f, 54f), new Vector2(270f, 34f), TextAnchor.MiddleLeft);
        Text descText  = CreateText(inner.transform, font, def.effectDesc, 17, FontStyle.Normal, Color.white, new Vector2(56f, 4f), new Vector2(270f, 64f), TextAnchor.MiddleLeft);

        // Nút Trang Bị
        GameObject btnObj = new GameObject("EquipBtn");
        btnObj.transform.SetParent(inner.transform, false);
        RectTransform btnRect = btnObj.AddComponent<RectTransform>();
        btnRect.anchoredPosition = new Vector2(56f, -56f);
        btnRect.sizeDelta = new Vector2(250f, 40f);
        Image btnBg = btnObj.AddComponent<Image>();
        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnBg;
        WeaponType capturedType = def.type;
        btn.onClick.AddListener(() => EquipWeapon(capturedType));
        Text btnText = CreateText(btnObj.transform, font, "TRANG BỊ", 18, FontStyle.Bold, Color.white, Vector2.zero, new Vector2(240f, 36f));

        return new CardUI
        {
            type = def.type,
            borderImg = borderImg,
            iconImg = iconImg,
            titleText = titleText,
            descText = descText,
            equipBtn = btn,
            btnText = btnText,
            btnBg = btnBg
        };
    }

    private Text CreateText(Transform parent, Font font, string content, int size, FontStyle style, Color color, Vector2 pos, Vector2 sizeDelta, TextAnchor align = TextAnchor.MiddleCenter)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;

        Text t = go.AddComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }
}

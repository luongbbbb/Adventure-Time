using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class SkillSaveEntry
{
    public string skillName;
    public int currentLevel;
    public bool isUnlocked;
}

[Serializable]
public class InventorySaveEntry
{
    public int slotIndex;
    public string itemName;
    public int quantity;
}

[Serializable]
public class GameSaveData
{
    public string saveId;
    public string savedTime;
    public string sceneName;
    public string areaDisplayName;
    public string saveSource;
    public float playTimeSeconds;
    public string screenshotFileName;

    public float playerPosX;
    public float playerPosY;
    public float playerPosZ;

    // StatManager
    public int maxHealth;
    public int currentHealth;
    public int damage;
    public float moveSpeed;
    public float weaponRange;

    // ExpManager
    public int level;
    public int currentExp;
    public int expToLevel;

    // SkillTreeManager & Combat
    public int availableSkillPoints;
    public bool combatEnabled;
    public List<SkillSaveEntry> skills = new List<SkillSaveEntry>();

    // InventoryManager
    public int gold;
    public List<InventorySaveEntry> inventoryItems = new List<InventorySaveEntry>();

    // Danh sách Boss đã bị tiêu diệt (không spawn lại khi ra vào map)
    public List<string> defeatedBosses = new List<string>();

    // Hệ thống Vũ khí đã mở khóa & Vũ khí đang trang bị
    public List<int> unlockedWeaponIds = new List<int>();
    public int equippedWeaponId = 0;
}

[Serializable]
public class GameSaveArchive
{
    public List<GameSaveData> records = new List<GameSaveData>();
}

public class SaveLoadManager : MonoBehaviour
{
    public static SaveLoadManager Instance { get; private set; }
    private static readonly HashSet<string> defeatedBossIds = new HashSet<string>();

    public const int MaxSaveRecords = 8; // Lưu tối đa 8 bản ghi gần nhất (luôn đảm bảo >= 5 bản ghi)

    public static void MarkBossDefeated(string bossId)
    {
        if (!string.IsNullOrEmpty(bossId))
            defeatedBossIds.Add(bossId);
    }

    public static bool IsBossDefeated(string bossId)
    {
        return !string.IsNullOrEmpty(bossId) && defeatedBossIds.Contains(bossId);
    }

    public static bool IsDarkFinnDefeated()
    {
        foreach (string id in defeatedBossIds)
        {
            if (string.IsNullOrEmpty(id)) continue;
            string lower = id.ToLowerInvariant();
            if (lower.StartsWith("rpg1_") || lower.Contains("darkfinn") || lower.Contains("dark_finn"))
                return true;
        }
        return false;
    }

    public static void ClearDefeatedBosses()
    {
        defeatedBossIds.Clear();
    }

    public static void ResetPlayTimeForNewGame()
    {
        if (Instance != null)
        {
            Instance.currentPlayTimeSeconds = 0f;
        }
        ClearDefeatedBosses();
    }

    [Header("Phím tắt Save / Load / Pause")]
    public KeyCode quickSaveKey = KeyCode.F5;
    public KeyCode quickLoadKey = KeyCode.F9;
    public KeyCode pauseMenuKey = KeyCode.Escape;

    private string LegacySaveFilePath => Path.Combine(Application.persistentDataPath, "jakeventure_save.json");
    private string ArchiveFilePath    => Path.Combine(Application.persistentDataPath, "jakeventure_saves.json");
    private string ThumbnailDirectory => Path.Combine(Application.persistentDataPath, "SaveThumbnails");

    private GameSaveData pendingLoadData;
    private bool isPaused = false;
    private bool isLoadMenuOpen = false;
    private bool loadMenuOpenedFromPause = false;
    private float currentPlayTimeSeconds = 0f;

    // Runtime UI (Pause Menu + Load Record Picker + Toast Notification)
    private Font uiFont;
    private GameObject pausePanel;
    private Button loadButton;
    private Text saveInfoText;

    private GameObject loadMenuPanel;
    private Transform loadListContent;
    private Text loadMenuSubtitleText;
    private Button loadSelectedButton;
    private Text loadSelectedButtonText;
    private GameObject mainMenuLoadShortcut;
    private Text mainMenuLoadShortcutText;
    private int selectedRecordIndex = 0;
    private readonly List<GameSaveData> displayedRecords = new List<GameSaveData>();
    private readonly List<Image> cardBorderImages = new List<Image>();
    private readonly List<Texture2D> loadedThumbnails = new List<Texture2D>();

    private CanvasGroup toastGroup;
    private Text toastText;
    private Coroutine toastRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        if (Instance != null) return;
        SaveLoadManager existing = FindObjectOfType<SaveLoadManager>();
        if (existing != null) return;

        GameObject go = new GameObject("SaveLoadManager");
        go.AddComponent<SaveLoadManager>();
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
        MigrateLegacySaveIfNeeded();
        BuildSaveLoadUI();
        RefreshMainMenuShortcut();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        ClearLoadedThumbnailTextures();
    }

    private void Update()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        bool isMenuScene = string.Equals(activeScene, "Menu", StringComparison.OrdinalIgnoreCase);

        // Tích lũy tổng thời gian chơi thực tế khi đang ở trong màn chơi (không tạm dừng)
        if (!isMenuScene && !isPaused && !isLoadMenuOpen && !DeathScreenManager.IsDead && !SceneTransitionManager.IsTransitioning)
        {
            currentPlayTimeSeconds += Time.deltaTime;
        }

        if (Input.GetKeyDown(pauseMenuKey))
        {
            if (isLoadMenuOpen)
            {
                CloseLoadMenu();
                return;
            }

            if (!isMenuScene)
            {
                TogglePauseMenu();
            }
        }

        if (!isMenuScene && !isLoadMenuOpen && Input.GetKeyDown(quickSaveKey))
        {
            SaveGame("Lưu nhanh (F5)");
        }

        if (Input.GetKeyDown(quickLoadKey))
        {
            if (isLoadMenuOpen)
                CloseLoadMenu();
            else
                OpenLoadMenu(false);
        }
    }

    public bool HasSaveFile()
    {
        var archive = ReadSaveArchive();
        return archive.records != null && archive.records.Count > 0;
    }

    public List<GameSaveData> GetSavedRecords()
    {
        var archive = ReadSaveArchive();
        return archive.records ?? new List<GameSaveData>();
    }

    // =========================================================================
    // 1. LƯU GAME (LƯU NHIỀU BẢN GHI GẦN NHẤT + CHỤP ẢNH NỀN KHU VỰC ĐANG ĐỨNG)
    // =========================================================================
    public bool SaveGame(string source = "Lưu thủ công")
    {
        string sceneName = SceneManager.GetActiveScene().name;
        if (string.Equals(sceneName, "Menu", StringComparison.OrdinalIgnoreCase))
        {
            ShowToast("Không thể lưu ở màn hình Menu!", new Color(1f, 0.5f, 0.4f));
            return false;
        }

        string uniqueId = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        string areaTitle = GetVietnameseAreaName(sceneName);
        string thumbFile = CaptureAreaThumbnail(uniqueId);

        GameSaveData data = new GameSaveData
        {
            saveId = uniqueId,
            savedTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"),
            sceneName = sceneName,
            areaDisplayName = areaTitle,
            saveSource = string.IsNullOrEmpty(source) ? "Lưu thủ công" : source,
            playTimeSeconds = currentPlayTimeSeconds,
            screenshotFileName = thumbFile
        };

        // Vị trí nhân vật & trạng thái mở khóa chiến đấu
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            Vector3 p = playerObj.transform.position;
            data.playerPosX = p.x;
            data.playerPosY = p.y;
            data.playerPosZ = p.z;

            PLayer_Combat combat = playerObj.GetComponent<PLayer_Combat>();
            if (combat != null) data.combatEnabled = combat.enabled;
        }

        // Chỉ số (StatManager)
        StatManager stats = StatManager.Instance != null ? StatManager.Instance : FindObjectOfType<StatManager>();
        if (stats != null)
        {
            data.maxHealth = stats.maxHealth;
            data.currentHealth = stats.currentHealth;
            data.damage = stats.damage;
            data.moveSpeed = stats.moveSpeed;
            data.weaponRange = stats.weaponRange;
        }

        // Kinh nghiệm & Cấp độ (ExpManager)
        ExpManager exp = FindObjectOfType<ExpManager>();
        if (exp != null)
        {
            data.level = exp.level;
            data.currentExp = exp.currentExp;
            data.expToLevel = exp.expToLevel;
        }

        // Cây kỹ năng (SkillTreeManager)
        SkillTreeManager skillTree = FindObjectOfType<SkillTreeManager>(true);
        if (skillTree != null)
        {
            data.availableSkillPoints = skillTree.availablePoints;
            if (skillTree.skillSlots != null)
            {
                foreach (var slot in skillTree.skillSlots)
                {
                    if (slot == null || slot.skillSO == null) continue;
                    data.skills.Add(new SkillSaveEntry
                    {
                        skillName = slot.skillSO.skillName,
                        currentLevel = slot.currentLevel,
                        isUnlocked = slot.isUnlocked
                    });
                }
            }
        }

        // Tiền vàng & Kho đồ (InventoryManager)
        InventoryManager inv = FindObjectOfType<InventoryManager>(true);
        if (inv != null)
        {
            data.gold = inv.gold;
            if (inv.itemSlots != null)
            {
                for (int i = 0; i < inv.itemSlots.Length; i++)
                {
                    var slot = inv.itemSlots[i];
                    if (slot != null && slot.itemSO != null && slot.quantity > 0)
                    {
                        data.inventoryItems.Add(new InventorySaveEntry
                        {
                            slotIndex = i,
                            itemName = slot.itemSO.name,
                            quantity = slot.quantity
                        });
                    }
                }
            }
        }

        // Lưu danh sách Boss đã bị hạ
        data.defeatedBosses = new List<string>(defeatedBossIds);

        // Lưu trạng thái Vũ khí đã mở khóa & đang trang bị
        if (WeaponSystemManager.Instance != null)
        {
            data.unlockedWeaponIds = WeaponSystemManager.Instance.GetUnlockedWeaponIds();
            data.equippedWeaponId = (int)WeaponSystemManager.Instance.EquippedWeapon;
        }

        try
        {
            GameSaveArchive archive = ReadSaveArchive();
            if (archive.records == null) archive.records = new List<GameSaveData>();

            // Chèn bản lưu mới nhất lên đầu danh sách
            archive.records.Insert(0, data);

            // Giữ tối đa MaxSaveRecords bản ghi gần nhất và dọn ảnh thừa của các bản quá cũ
            while (archive.records.Count > MaxSaveRecords)
            {
                GameSaveData oldest = archive.records[archive.records.Count - 1];
                DeleteThumbnailFile(oldest != null ? oldest.screenshotFileName : null);
                archive.records.RemoveAt(archive.records.Count - 1);
            }

            WriteSaveArchive(archive);

            // Đồng thời cập nhật file đơn lẻ cũ để tương thích ngược tuyệt đối
            File.WriteAllText(LegacySaveFilePath, JsonUtility.ToJson(data, true));

            RefreshPauseUIState();
            if (isLoadMenuOpen) RefreshLoadMenuUI();

            ShowToast($"Đã lưu: {areaTitle} • Lv.{data.level} ({FormatPlayTime(data.playTimeSeconds)})", new Color(0.45f, 0.95f, 0.55f));
            Debug.Log($"<color=lime>[SaveLoadManager]</color> Đã lưu bản ghi #{archive.records.Count} tại: {ArchiveFilePath}");
            return true;
        }
        catch (Exception ex)
        {
            ShowToast("Lỗi khi lưu file game!", new Color(1f, 0.35f, 0.35f));
            Debug.LogError("[SaveLoadManager] Lỗi ghi file save: " + ex);
            return false;
        }
    }

    /// <summary>
    /// Chụp trực tiếp khung hình khu vực đang đứng từ Camera.main vào RenderTexture (16:9).
    /// Bỏ qua hoàn toàn các lớp UI Overlay (Pause Menu, màn hình đen Checkpoint...) nên ảnh nền khu vực luôn sắc nét!
    /// </summary>
    private string CaptureAreaThumbnail(string saveId)
    {
        Camera cam = Camera.main;
        if (cam == null) cam = FindObjectOfType<Camera>();
        if (cam == null) return "";

        const int width = 426;
        const int height = 240;

        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture prevActive = RenderTexture.active;
        RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);

        try
        {
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            byte[] pngBytes = tex.EncodeToPNG();
            Destroy(tex);

            if (!Directory.Exists(ThumbnailDirectory))
                Directory.CreateDirectory(ThumbnailDirectory);

            string fileName = $"thumb_{saveId}.png";
            File.WriteAllBytes(Path.Combine(ThumbnailDirectory, fileName), pngBytes);
            return fileName;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveLoadManager] Không thể chụp ảnh nền khu vực: " + ex.Message);
            return "";
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    // =========================================================================
    // 2. TẢI GAME (TẢI BẢN MỚI NHẤT HOẶC TẢI BẤT KỲ BẢN GHI NÀO ĐƯỢC CHỌN)
    // =========================================================================
    public bool LoadGame()
    {
        return LoadSaveByIndex(0);
    }

    public bool LoadLatestSave()
    {
        return LoadSaveByIndex(0);
    }

    public bool LoadSaveByIndex(int index)
    {
        var records = GetSavedRecords();
        if (records == null || records.Count == 0)
        {
            ShowToast("Chưa có bản lưu nào!", new Color(1f, 0.7f, 0.35f));
            return false;
        }

        if (index < 0 || index >= records.Count)
        {
            ShowToast("Bản lưu được chọn không hợp lệ!", new Color(1f, 0.35f, 0.35f));
            return false;
        }

        return LoadSaveRecord(records[index]);
    }

    public bool LoadSaveRecord(GameSaveData data)
    {
        if (data == null || string.IsNullOrEmpty(data.sceneName))
        {
            ShowToast("File lưu bị lỗi hoặc trống!", new Color(1f, 0.35f, 0.35f));
            return false;
        }

        try
        {
            CloseLoadMenuImmediate();
            SetPauseState(false);

            // Khôi phục tổng thời gian chơi theo đúng bản ghi này
            currentPlayTimeSeconds = Mathf.Max(0f, data.playTimeSeconds);

            // Khôi phục danh sách Boss đã bị hạ theo đúng thời điểm Save
            defeatedBossIds.Clear();
            if (data.defeatedBosses != null)
            {
                foreach (var id in data.defeatedBosses)
                    defeatedBossIds.Add(id);
            }

            // Khôi phục vũ khí đã mở khóa & vũ khí đang trang bị
            if (WeaponSystemManager.Instance != null)
            {
                WeaponSystemManager.Instance.RestoreWeaponSaveData(data.unlockedWeaponIds, data.equippedWeaponId);
            }

            // LUÔN reload lại Scene đích để reset 100% vị trí Boss, thanh máu Boss, quái vật và trạng thái FSM ban đầu!
            pendingLoadData = data;
            if (SceneTransitionManager.Instance != null)
                SceneTransitionManager.Instance.TransitionToScene(data.sceneName, new Vector2(data.playerPosX, data.playerPosY), false);
            else
                SceneManager.LoadScene(data.sceneName);

            return true;
        }
        catch (Exception ex)
        {
            ShowToast("Lỗi khi tải bản lưu!", new Color(1f, 0.35f, 0.35f));
            Debug.LogError("[SaveLoadManager] Lỗi tải bản lưu: " + ex);
            return false;
        }
    }

    public void DeleteSaveByIndex(int index)
    {
        GameSaveArchive archive = ReadSaveArchive();
        if (archive.records == null || index < 0 || index >= archive.records.Count) return;

        GameSaveData removed = archive.records[index];
        DeleteThumbnailFile(removed != null ? removed.screenshotFileName : null);
        archive.records.RemoveAt(index);
        WriteSaveArchive(archive);

        if (archive.records.Count > 0)
            File.WriteAllText(LegacySaveFilePath, JsonUtility.ToJson(archive.records[0], true));
        else if (File.Exists(LegacySaveFilePath))
            File.Delete(LegacySaveFilePath);

        if (selectedRecordIndex >= archive.records.Count)
            selectedRecordIndex = Mathf.Max(0, archive.records.Count - 1);

        RefreshPauseUIState();
        RefreshMainMenuShortcut();
        if (isLoadMenuOpen) RefreshLoadMenuUI();
        ShowToast("Đã xóa bản lưu!", new Color(1f, 0.65f, 0.4f));
    }

    public void DeleteSaveFile()
    {
        GameSaveArchive archive = ReadSaveArchive();
        if (archive.records != null)
        {
            foreach (var rec in archive.records)
                DeleteThumbnailFile(rec != null ? rec.screenshotFileName : null);
        }

        if (File.Exists(ArchiveFilePath)) File.Delete(ArchiveFilePath);
        if (File.Exists(LegacySaveFilePath)) File.Delete(LegacySaveFilePath);

        RefreshPauseUIState();
        if (isLoadMenuOpen) RefreshLoadMenuUI();
        ShowToast("Đã xóa toàn bộ dữ liệu lưu!", new Color(1f, 0.65f, 0.4f));
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        CloseLoadMenuImmediate();
        SetPauseState(false);
        RefreshMainMenuShortcut();

        if (pendingLoadData != null && string.Equals(scene.name, pendingLoadData.sceneName, StringComparison.OrdinalIgnoreCase))
        {
            GameSaveData dataToApply = pendingLoadData;
            pendingLoadData = null;
            StartCoroutine(ApplyLoadedDataDelayed(dataToApply));
        }
    }

    private IEnumerator ApplyLoadedDataDelayed(GameSaveData data)
    {
        yield return null;
        ApplyLoadedData(data);
        string area = !string.IsNullOrEmpty(data.areaDisplayName) ? data.areaDisplayName : GetVietnameseAreaName(data.sceneName);
        ShowToast($"Đã tải: {area} • Lv.{data.level} ({FormatPlayTime(data.playTimeSeconds)})", new Color(0.4f, 0.85f, 1f));
    }

    private void ApplyLoadedData(GameSaveData data)
    {
        // 1. Khôi phục vị trí nhân vật & chiến đấu
        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerObj.transform.position = new Vector3(data.playerPosX, data.playerPosY, data.playerPosZ);
            Rigidbody2D rb = playerObj.GetComponent<Rigidbody2D>();
            if (rb != null) rb.velocity = Vector2.zero;

            PLayer_Combat combat = playerObj.GetComponent<PLayer_Combat>();
            if (combat != null) combat.enabled = data.combatEnabled;
        }

        // 2. Khôi phục chỉ số (StatManager)
        StatManager stats = StatManager.Instance != null ? StatManager.Instance : FindObjectOfType<StatManager>();
        if (stats != null && data.maxHealth > 0)
        {
            stats.maxHealth = data.maxHealth;
            stats.currentHealth = Mathf.Clamp(data.currentHealth, 1, data.maxHealth);
            stats.damage = Mathf.Max(1, data.damage);
            stats.moveSpeed = Mathf.Max(1f, data.moveSpeed);
            if (data.weaponRange > 0f) stats.weaponRange = data.weaponRange;
            stats.UpdateMaxHealth(0);
            if (stats.statsUI != null) stats.statsUI.UpdateAllStats();
        }

        // 3. Khôi phục cấp độ & EXP (ExpManager)
        ExpManager exp = FindObjectOfType<ExpManager>();
        if (exp != null)
        {
            exp.level = data.level;
            exp.currentExp = data.currentExp;
            exp.expToLevel = Mathf.Max(1, data.expToLevel);
            exp.UpdateUI();
        }

        // 4. Khôi phục cây kỹ năng (SkillTreeManager)
        SkillTreeManager skillTree = FindObjectOfType<SkillTreeManager>(true);
        if (skillTree != null)
        {
            skillTree.availablePoints = data.availableSkillPoints;
            if (skillTree.skillSlots != null && data.skills != null)
            {
                foreach (var savedSkill in data.skills)
                {
                    foreach (var slot in skillTree.skillSlots)
                    {
                        if (slot != null && slot.skillSO != null && slot.skillSO.skillName == savedSkill.skillName)
                        {
                            slot.currentLevel = savedSkill.currentLevel;
                            slot.isUnlocked = savedSkill.isUnlocked;
                            slot.UpdateUI();
                            break;
                        }
                    }
                }
            }
            skillTree.UpdateAbilitiyPoints(0);
        }

        // 5. Khôi phục tiền vàng & Kho đồ (InventoryManager)
        InventoryManager inv = FindObjectOfType<InventoryManager>(true);
        if (inv != null)
        {
            inv.gold = data.gold;
            if (inv.goldText != null) inv.goldText.text = inv.gold.ToString();

            if (inv.itemSlots != null)
            {
                foreach (var slot in inv.itemSlots)
                {
                    if (slot == null) continue;
                    slot.itemSO = null;
                    slot.quantity = 0;
                    slot.UpdateUI();
                }

                ItemSO[] allItems = Resources.FindObjectsOfTypeAll<ItemSO>();
                Dictionary<string, ItemSO> itemLookup = new Dictionary<string, ItemSO>();
                foreach (var item in allItems)
                {
                    if (item != null && !itemLookup.ContainsKey(item.name))
                        itemLookup[item.name] = item;
                }

                if (data.inventoryItems != null)
                {
                    foreach (var entry in data.inventoryItems)
                    {
                        if (entry.slotIndex >= 0 && entry.slotIndex < inv.itemSlots.Length && itemLookup.TryGetValue(entry.itemName, out ItemSO foundItem))
                        {
                            inv.itemSlots[entry.slotIndex].itemSO = foundItem;
                            inv.itemSlots[entry.slotIndex].quantity = entry.quantity;
                            inv.itemSlots[entry.slotIndex].UpdateUI();
                        }
                    }
                }
            }
        }

        Debug.Log($"<color=cyan>[SaveLoadManager]</color> Đã khôi phục bản lưu {data.saveId} ({data.sceneName}, Lv.{data.level})!");
    }

    // =========================================================================
    // 3. QUẢN LÝ FILE LƯU TRỮ JSON & THUMBNAIL
    // =========================================================================
    private void MigrateLegacySaveIfNeeded()
    {
        if (File.Exists(ArchiveFilePath)) return;
        if (!File.Exists(LegacySaveFilePath)) return;

        try
        {
            string json = File.ReadAllText(LegacySaveFilePath);
            GameSaveData legacy = JsonUtility.FromJson<GameSaveData>(json);
            if (legacy != null && !string.IsNullOrEmpty(legacy.sceneName))
            {
                if (string.IsNullOrEmpty(legacy.saveId)) legacy.saveId = "legacy_save";
                if (string.IsNullOrEmpty(legacy.areaDisplayName)) legacy.areaDisplayName = GetVietnameseAreaName(legacy.sceneName);
                if (string.IsNullOrEmpty(legacy.saveSource)) legacy.saveSource = "Bản lưu cũ";

                GameSaveArchive archive = new GameSaveArchive();
                archive.records.Add(legacy);
                WriteSaveArchive(archive);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveLoadManager] Không thể chuyển đổi file save cũ: " + ex.Message);
        }
    }

    private GameSaveArchive ReadSaveArchive()
    {
        MigrateLegacySaveIfNeeded();

        if (!File.Exists(ArchiveFilePath))
            return new GameSaveArchive();

        try
        {
            string json = File.ReadAllText(ArchiveFilePath);
            GameSaveArchive archive = JsonUtility.FromJson<GameSaveArchive>(json);
            if (archive == null || archive.records == null)
                return new GameSaveArchive();
            return archive;
        }
        catch (Exception ex)
        {
            Debug.LogError("[SaveLoadManager] Lỗi đọc archive save: " + ex.Message);
            return new GameSaveArchive();
        }
    }

    private void WriteSaveArchive(GameSaveArchive archive)
    {
        string json = JsonUtility.ToJson(archive, true);
        File.WriteAllText(ArchiveFilePath, json);
    }

    private void DeleteThumbnailFile(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        try
        {
            string fullPath = Path.Combine(ThumbnailDirectory, fileName);
            if (File.Exists(fullPath)) File.Delete(fullPath);
        }
        catch { }
    }

    private Texture2D LoadThumbnailTexture(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return null;
        string fullPath = Path.Combine(ThumbnailDirectory, fileName);
        if (!File.Exists(fullPath)) return null;

        try
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (tex.LoadImage(bytes))
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                loadedThumbnails.Add(tex);
                return tex;
            }
            Destroy(tex);
        }
        catch { }

        return null;
    }

    private void ClearLoadedThumbnailTextures()
    {
        for (int i = 0; i < loadedThumbnails.Count; i++)
        {
            if (loadedThumbnails[i] != null) Destroy(loadedThumbnails[i]);
        }
        loadedThumbnails.Clear();
    }

    public static string FormatPlayTime(float totalSeconds)
    {
        int sec = Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
        int h = sec / 3600;
        int m = (sec % 3600) / 60;
        int s = sec % 60;
        return $"{h:00}:{m:00}:{s:00}";
    }

    public static string GetVietnameseAreaName(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return "Khu Vực Chưa Xác Định";
        string lower = sceneName.ToLowerInvariant();
        if (lower.Contains("samplescene"))     return "NHÀ CÂY CỦA FINN";
        if (lower.Contains("rpg1"))            return "VƯƠNG QUỐC KẸO";
        if (lower.Contains("icekingdom"))      return "VƯƠNG QUỐC BĂNG";
        if (lower.Contains("icetower_floor1")) return "THÁP BĂNG • TẦNG 1";
        if (lower.Contains("icetower_floor2")) return "THÁP BĂNG • TẦNG 2";
        if (lower.Contains("icetower_floor3")) return "THÁP BĂNG • ĐỈNH THÁP";
        return sceneName;
    }

    private static Color GetAreaAccentColor(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return new Color(0.45f, 0.85f, 1f, 1f);
        string lower = sceneName.ToLowerInvariant();
        if (lower.Contains("samplescene"))     return new Color(0.42f, 0.92f, 0.52f, 1f);
        if (lower.Contains("rpg1"))            return new Color(1f, 0.48f, 0.72f, 1f);
        if (lower.Contains("icekingdom"))      return new Color(0.36f, 0.88f, 1f, 1f);
        if (lower.Contains("icetower_floor1")) return new Color(1f, 0.84f, 0.30f, 1f);
        if (lower.Contains("icetower_floor2")) return new Color(1f, 0.36f, 0.44f, 1f);
        if (lower.Contains("icetower_floor3")) return new Color(0.48f, 0.92f, 1f, 1f);
        return new Color(0.55f, 0.82f, 1f, 1f);
    }

    // =========================================================================
    // 4. PAUSE MENU (ESC) & BẢNG CHỌN BẢN GHI LOAD GAME (5+ BẢN GHI GẦN NHẤT)
    // =========================================================================
    public void TogglePauseMenu()
    {
        SetPauseState(!isPaused);
    }

    private void SetPauseState(bool pause)
    {
        isPaused = pause;
        if (!isLoadMenuOpen)
        {
            Time.timeScale = pause ? 0f : 1f;
        }

        if (pausePanel != null)
        {
            pausePanel.SetActive(pause && !isLoadMenuOpen);
            if (pause) RefreshPauseUIState();
        }
    }

    public void OpenLoadMenu(bool fromPauseMenu = false)
    {
        EnsureEventSystemExists();

        isLoadMenuOpen = true;
        loadMenuOpenedFromPause = fromPauseMenu;

        string activeScene = SceneManager.GetActiveScene().name;
        bool isMenuScene = string.Equals(activeScene, "Menu", StringComparison.OrdinalIgnoreCase);
        if (!isMenuScene) Time.timeScale = 0f;

        if (pausePanel != null) pausePanel.SetActive(false);
        if (mainMenuLoadShortcut != null) mainMenuLoadShortcut.SetActive(false);
        if (loadMenuPanel != null)
        {
            loadMenuPanel.SetActive(true);
            selectedRecordIndex = 0;
            RefreshLoadMenuUI();
        }
    }

    public void CloseLoadMenu()
    {
        bool returnToPause = loadMenuOpenedFromPause;
        CloseLoadMenuImmediate();

        string activeScene = SceneManager.GetActiveScene().name;
        bool isMenuScene = string.Equals(activeScene, "Menu", StringComparison.OrdinalIgnoreCase);

        if (!isMenuScene && returnToPause)
        {
            SetPauseState(true);
        }
        else
        {
            Time.timeScale = 1f;
            RefreshMainMenuShortcut();
        }
    }

    private void CloseLoadMenuImmediate()
    {
        isLoadMenuOpen = false;
        loadMenuOpenedFromPause = false;
        if (loadMenuPanel != null) loadMenuPanel.SetActive(false);
        ClearLoadedThumbnailTextures();
    }

    private void EnsureEventSystemExists()
    {
        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }
    }

    private void RefreshPauseUIState()
    {
        var records = GetSavedRecords();
        bool hasSave = records.Count > 0;
        if (loadButton != null) loadButton.interactable = hasSave;

        if (saveInfoText != null)
        {
            if (hasSave)
            {
                var d = records[0];
                string area = !string.IsNullOrEmpty(d.areaDisplayName) ? d.areaDisplayName : GetVietnameseAreaName(d.sceneName);
                saveInfoText.text = $"Mới nhất ({records.Count}/{MaxSaveRecords}): {area} • Lv.{d.level} • {FormatPlayTime(d.playTimeSeconds)}";
            }
            else
            {
                saveInfoText.text = "Chưa có bản lưu nào (Nhấn F5 hoặc tới Checkpoint để lưu)";
            }
        }
    }

    private void RefreshLoadMenuUI()
    {
        if (loadListContent == null) return;

        // Dọn thẻ cũ & giải phóng Texture cũ
        for (int i = loadListContent.childCount - 1; i >= 0; i--)
        {
            Destroy(loadListContent.GetChild(i).gameObject);
        }
        cardBorderImages.Clear();
        displayedRecords.Clear();
        ClearLoadedThumbnailTextures();

        var records = GetSavedRecords();
        displayedRecords.AddRange(records);

        if (loadMenuSubtitleText != null)
        {
            loadMenuSubtitleText.text = records.Count > 0
                ? $"Hiển thị {records.Count} bản lưu gần nhất (lưu trữ tối đa {MaxSaveRecords} bản ghi) • Chọn bản ghi để tải lại tiến trình"
                : "Chưa có bản ghi nào! Hãy vào game và nhấn F5 hoặc tương tác Bia Checkpoint để tạo bản lưu.";
        }

        if (records.Count == 0)
        {
            CreateEmptySaveNoticeCard(loadListContent);
            UpdateSelectedCardHighlight();
            return;
        }

        if (selectedRecordIndex < 0 || selectedRecordIndex >= records.Count)
            selectedRecordIndex = 0;

        for (int i = 0; i < records.Count; i++)
        {
            CreateSaveRecordCard(loadListContent, records[i], i);
        }

        UpdateSelectedCardHighlight();
    }

    private void UpdateSelectedCardHighlight()
    {
        bool hasSelection = displayedRecords.Count > 0 && selectedRecordIndex >= 0 && selectedRecordIndex < displayedRecords.Count;

        for (int i = 0; i < cardBorderImages.Count; i++)
        {
            if (cardBorderImages[i] == null) continue;
            bool isSel = hasSelection && (i == selectedRecordIndex);
            cardBorderImages[i].color = isSel
                ? new Color(1f, 0.84f, 0.28f, 1f)
                : new Color(0.26f, 0.36f, 0.52f, 0.85f);
        }

        if (loadSelectedButton != null)
            loadSelectedButton.interactable = hasSelection;

        if (loadSelectedButtonText != null)
        {
            if (hasSelection)
            {
                var rec = displayedRecords[selectedRecordIndex];
                string area = !string.IsNullOrEmpty(rec.areaDisplayName) ? rec.areaDisplayName : GetVietnameseAreaName(rec.sceneName);
                loadSelectedButtonText.text = $"TẢI BẢN GHI #{selectedRecordIndex + 1} • {area}";
            }
            else
            {
                loadSelectedButtonText.text = "CHƯA CÓ BẢN GHI ĐỂ TẢI";
            }
        }
    }

    public void ShowToast(string message, Color textColor)
    {
        if (toastGroup == null || toastText == null) return;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastText.text = message;
        toastText.color = textColor;
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.4f);
        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.unscaledDeltaTime;
            toastGroup.alpha = 1f - Mathf.Clamp01(t / 0.6f);
            yield return null;
        }
        toastGroup.alpha = 0f;
    }

    // =========================================================================
    // 5. DỰNG TOÀN BỘ GIAO DIỆN RUNTIME (TOAST + PAUSE MENU + LOAD PICKER)
    // =========================================================================
    private void BuildSaveLoadUI()
    {
        GameObject canvasObj = new GameObject("SaveLoadCanvas");
        canvasObj.transform.SetParent(transform);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 990;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObj.AddComponent<GraphicRaycaster>();

        uiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI Semibold", "Segoe UI", "Tahoma", "Arial" }, 28);

        BuildToastUI(canvasObj.transform);
        BuildPauseMenuUI(canvasObj.transform);
        BuildLoadPickerUI(canvasObj.transform);
        BuildMainMenuLoadShortcutUI(canvasObj.transform);
    }

    private void BuildMainMenuLoadShortcutUI(Transform canvasRoot)
    {
        mainMenuLoadShortcut = new GameObject("MainMenuLoadShortcut");
        mainMenuLoadShortcut.transform.SetParent(canvasRoot, false);
        RectTransform rect = mainMenuLoadShortcut.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(310f, 64f);
        rect.anchoredPosition = new Vector2(-32f, 32f);

        Image img = mainMenuLoadShortcut.AddComponent<Image>();
        img.color = new Color(0.16f, 0.42f, 0.72f, 0.95f);

        Outline ol = mainMenuLoadShortcut.AddComponent<Outline>();
        ol.effectColor = new Color(0.55f, 0.90f, 1f, 0.85f);
        ol.effectDistance = new Vector2(2f, -2f);

        Button btn = mainMenuLoadShortcut.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => OpenLoadMenu(false));

        mainMenuLoadShortcutText = CreateAnchoredText(
            mainMenuLoadShortcut.transform,
            "TẢI GAME (F9)",
            22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        mainMenuLoadShortcut.SetActive(false);
    }

    private void RefreshMainMenuShortcut()
    {
        if (mainMenuLoadShortcut == null) return;
        bool isMenuScene = string.Equals(SceneManager.GetActiveScene().name, "Menu", StringComparison.OrdinalIgnoreCase);
        mainMenuLoadShortcut.SetActive(isMenuScene && !isLoadMenuOpen);
        if (isMenuScene && mainMenuLoadShortcutText != null)
        {
            int cnt = GetSavedRecords().Count;
            mainMenuLoadShortcutText.text = cnt > 0 ? $"TẢI GAME ({cnt} BẢN LƯU)" : "TẢI GAME (CHƯA CÓ LƯU)";
        }
    }

    private void BuildToastUI(Transform canvasRoot)
    {
        GameObject toastObj = new GameObject("ToastPanel");
        toastObj.transform.SetParent(canvasRoot, false);
        RectTransform toastRect = toastObj.AddComponent<RectTransform>();
        toastRect.anchorMin = new Vector2(1f, 1f);
        toastRect.anchorMax = new Vector2(1f, 1f);
        toastRect.pivot = new Vector2(1f, 1f);
        toastRect.sizeDelta = new Vector2(620f, 64f);
        toastRect.anchoredPosition = new Vector2(-24f, -24f);

        Image toastBg = toastObj.AddComponent<Image>();
        toastBg.color = new Color(0.06f, 0.09f, 0.15f, 0.90f);
        toastBg.raycastTarget = false;

        toastGroup = toastObj.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;

        GameObject toastTextObj = new GameObject("ToastText");
        toastTextObj.transform.SetParent(toastObj.transform, false);
        RectTransform ttRect = toastTextObj.AddComponent<RectTransform>();
        ttRect.anchorMin = Vector2.zero;
        ttRect.anchorMax = Vector2.one;
        ttRect.offsetMin = new Vector2(16f, 6f);
        ttRect.offsetMax = new Vector2(-16f, -6f);

        toastText = toastTextObj.AddComponent<Text>();
        toastText.font = uiFont;
        toastText.fontSize = 23;
        toastText.alignment = TextAnchor.MiddleCenter;
        toastText.raycastTarget = false;
    }

    private void BuildPauseMenuUI(Transform canvasRoot)
    {
        pausePanel = new GameObject("PauseMenuOverlay");
        pausePanel.transform.SetParent(canvasRoot, false);
        RectTransform overlayRect = pausePanel.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayBg = pausePanel.AddComponent<Image>();
        overlayBg.color = new Color(0f, 0f, 0f, 0.65f);

        GameObject box = new GameObject("MenuBox");
        box.transform.SetParent(pausePanel.transform, false);
        RectTransform boxRect = box.AddComponent<RectTransform>();
        boxRect.anchorMin = new Vector2(0.5f, 0.5f);
        boxRect.anchorMax = new Vector2(0.5f, 0.5f);
        boxRect.sizeDelta = new Vector2(580f, 480f);

        Image boxBg = box.AddComponent<Image>();
        boxBg.color = new Color(0.08f, 0.12f, 0.20f, 0.97f);

        Outline boxOut = box.AddComponent<Outline>();
        boxOut.effectColor = new Color(0.35f, 0.78f, 1f, 0.55f);
        boxOut.effectDistance = new Vector2(2f, -2f);

        CreateLabel(box.transform, uiFont, "TẠM DỪNG • LƯU & TẢI GAME", 32, FontStyle.Bold, new Color(0.45f, 0.88f, 1f), new Vector2(0f, 190f), new Vector2(540f, 50f));
        saveInfoText = CreateLabel(box.transform, uiFont, "", 18, FontStyle.Italic, new Color(0.84f, 0.88f, 0.94f), new Vector2(0f, 142f), new Vector2(540f, 36f));

        CreateMenuButton(box.transform, uiFont, "TIẾP TỤC CHƠI (ESC)", new Color(0.18f, 0.55f, 0.35f), new Vector2(0f, 68f), new Vector2(430f, 58f), () => SetPauseState(false));
        CreateMenuButton(box.transform, uiFont, "LƯU GAME MỚI (F5)", new Color(0.16f, 0.45f, 0.74f), new Vector2(0f, -8f), new Vector2(430f, 58f), () => SaveGame("Lưu thủ công"));
        loadButton = CreateMenuButton(box.transform, uiFont, "CHỌN BẢN LƯU ĐỂ TẢI (F9)", new Color(0.45f, 0.35f, 0.74f), new Vector2(0f, -84f), new Vector2(430f, 58f), () => OpenLoadMenu(true));
        CreateMenuButton(box.transform, uiFont, "VỀ MENU CHÍNH", new Color(0.65f, 0.24f, 0.26f), new Vector2(0f, -160f), new Vector2(430f, 58f), () =>
        {
            SetPauseState(false);
            SceneManager.LoadScene("Menu");
        });

        pausePanel.SetActive(false);
    }

    private void BuildLoadPickerUI(Transform canvasRoot)
    {
        loadMenuPanel = new GameObject("LoadRecordPickerOverlay");
        loadMenuPanel.transform.SetParent(canvasRoot, false);
        RectTransform overlayRect = loadMenuPanel.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        Image overlayBg = loadMenuPanel.AddComponent<Image>();
        overlayBg.color = new Color(0.02f, 0.03f, 0.06f, 0.80f);

        // Khung cửa sổ lớn chứa danh sách 5+ bản ghi
        GameObject window = new GameObject("LoadPickerWindow");
        window.transform.SetParent(loadMenuPanel.transform, false);
        RectTransform winRect = window.AddComponent<RectTransform>();
        winRect.anchorMin = new Vector2(0.5f, 0.5f);
        winRect.anchorMax = new Vector2(0.5f, 0.5f);
        winRect.sizeDelta = new Vector2(1140f, 880f);

        Image winBg = window.AddComponent<Image>();
        winBg.color = new Color(0.06f, 0.09f, 0.16f, 0.98f);

        Outline winOut = window.AddComponent<Outline>();
        winOut.effectColor = new Color(0.38f, 0.80f, 1f, 0.65f);
        winOut.effectDistance = new Vector2(2.5f, -2.5f);

        // Tiêu đề phía trên
        CreateLabel(window.transform, uiFont, "DANH SÁCH BẢN LƯU • TẢI LẠI TIẾN TRÌNH", 34, FontStyle.Bold, new Color(0.52f, 0.90f, 1f), new Vector2(0f, 396f), new Vector2(1060f, 48f));
        loadMenuSubtitleText = CreateLabel(window.transform, uiFont, "", 19, FontStyle.Italic, new Color(0.80f, 0.86f, 0.94f), new Vector2(0f, 355f), new Vector2(1060f, 32f));

        // Vùng cuộn ScrollRect chứa 5+ thẻ bản ghi (hiển thị vừa đẹp 5 thẻ ngay trên màn hình, cuộn mượt tới bản thứ 8)
        GameObject scrollObj = new GameObject("SaveScrollView");
        scrollObj.transform.SetParent(window.transform, false);
        RectTransform scrollRectTf = scrollObj.AddComponent<RectTransform>();
        scrollRectTf.anchorMin = new Vector2(0.5f, 0.5f);
        scrollRectTf.anchorMax = new Vector2(0.5f, 0.5f);
        scrollRectTf.sizeDelta = new Vector2(1068f, 650f);
        scrollRectTf.anchoredPosition = new Vector2(0f, 4f);

        Image scrollBg = scrollObj.AddComponent<Image>();
        scrollBg.color = new Color(0.04f, 0.06f, 0.11f, 0.85f);

        ScrollRect scroll = scrollObj.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;

        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollObj.transform, false);
        RectTransform vpRect = viewport.AddComponent<RectTransform>();
        vpRect.anchorMin = Vector2.zero;
        vpRect.anchorMax = Vector2.one;
        vpRect.offsetMin = new Vector2(8f, 8f);
        vpRect.offsetMax = new Vector2(-8f, -8f);
        viewport.AddComponent<RectMask2D>();

        GameObject content = new GameObject("Content");
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRect = content.AddComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.padding = new RectOffset(6, 6, 6, 6);
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = vpRect;
        scroll.content = contentRect;
        loadListContent = content.transform;

        // Thanh nút chân cửa sổ
        CreateMenuButton(window.transform, uiFont, "ĐÓNG / QUAY LẠI (ESC)", new Color(0.32f, 0.36f, 0.46f), new Vector2(-320f, -374f), new Vector2(360f, 60f), () => CloseLoadMenu());

        loadSelectedButton = CreateMenuButton(window.transform, uiFont, "TẢI BẢN GHI ĐÃ CHỌN", new Color(0.16f, 0.60f, 0.42f), new Vector2(180f, -374f), new Vector2(600f, 60f), () =>
        {
            LoadSaveByIndex(selectedRecordIndex);
        });
        loadSelectedButtonText = loadSelectedButton.GetComponentInChildren<Text>();

        loadMenuPanel.SetActive(false);
    }

    private void CreateSaveRecordCard(Transform parent, GameSaveData data, int index)
    {
        Color accent = GetAreaAccentColor(data.sceneName);
        string areaTitle = !string.IsNullOrEmpty(data.areaDisplayName) ? data.areaDisplayName : GetVietnameseAreaName(data.sceneName);
        string playTimeStr = FormatPlayTime(data.playTimeSeconds);
        string sourceLabel = !string.IsNullOrEmpty(data.saveSource) ? data.saveSource : "Bản lưu";
        Texture2D areaTex = LoadThumbnailTexture(data.screenshotFileName);

        // Khung viền ngoài (sáng màu vàng khi được chọn)
        GameObject cardFrame = new GameObject($"SaveCard_{index + 1}");
        cardFrame.transform.SetParent(parent, false);
        RectTransform frameRect = cardFrame.AddComponent<RectTransform>();
        frameRect.sizeDelta = new Vector2(0f, 122f);

        LayoutElement le = cardFrame.AddComponent<LayoutElement>();
        le.preferredHeight = 122f;
        le.minHeight = 122f;

        Image borderImg = cardFrame.AddComponent<Image>();
        borderImg.color = new Color(0.26f, 0.36f, 0.52f, 0.85f);
        cardBorderImages.Add(borderImg);

        // Bấm vào toàn bộ thẻ để chọn bản ghi
        Button cardSelectBtn = cardFrame.AddComponent<Button>();
        cardSelectBtn.targetGraphic = borderImg;
        int capturedIndex = index;
        cardSelectBtn.onClick.AddListener(() =>
        {
            selectedRecordIndex = capturedIndex;
            UpdateSelectedCardHighlight();
        });

        // Phần ruột bên trong có RectMask2D để hiển thị ảnh nền khu vực phủ kín thẻ
        GameObject inner = new GameObject("InnerCard");
        inner.transform.SetParent(cardFrame.transform, false);
        RectTransform innerRect = inner.AddComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(3f, 3f);
        innerRect.offsetMax = new Vector2(-3f, -3f);
        inner.AddComponent<RectMask2D>();

        // 1. ẢNH NỀN KHU VỰC ĐANG ĐỨNG (phủ toàn bộ nền thẻ!)
        if (areaTex != null)
        {
            GameObject bgPhotoObj = new GameObject("AreaBackgroundPhoto");
            bgPhotoObj.transform.SetParent(inner.transform, false);
            RectTransform bgPhotoRect = bgPhotoObj.AddComponent<RectTransform>();
            bgPhotoRect.anchorMin = new Vector2(0f, 0.5f);
            bgPhotoRect.anchorMax = new Vector2(1f, 0.5f);
            bgPhotoRect.sizeDelta = new Vector2(0f, 580f); // Giữ tỷ lệ rộng 16:9 không bị méo hình

            RawImage bgRaw = bgPhotoObj.AddComponent<RawImage>();
            bgRaw.texture = areaTex;
            bgRaw.color = new Color(0.75f, 0.80f, 0.88f, 1f);
            bgRaw.raycastTarget = false;
        }
        else
        {
            GameObject fallbackBg = new GameObject("AreaColorBg");
            fallbackBg.transform.SetParent(inner.transform, false);
            RectTransform fbRect = fallbackBg.AddComponent<RectTransform>();
            fbRect.anchorMin = Vector2.zero;
            fbRect.anchorMax = Vector2.one;
            fbRect.offsetMin = Vector2.zero;
            fbRect.offsetMax = Vector2.zero;
            Image fbImg = fallbackBg.AddComponent<Image>();
            fbImg.color = Color.Lerp(new Color(0.08f, 0.11f, 0.18f, 1f), accent, 0.22f);
            fbImg.raycastTarget = false;
        }

        // Lớp phủ tối bán trong suốt giúp chữ cực sắc nét mà vẫn nhìn rõ ảnh nền khu vực phía sau
        GameObject scrimObj = new GameObject("DarkScrim");
        scrimObj.transform.SetParent(inner.transform, false);
        RectTransform scrimRect = scrimObj.AddComponent<RectTransform>();
        scrimRect.anchorMin = Vector2.zero;
        scrimRect.anchorMax = Vector2.one;
        scrimRect.offsetMin = Vector2.zero;
        scrimRect.offsetMax = Vector2.zero;
        Image scrimImg = scrimObj.AddComponent<Image>();
        scrimImg.color = new Color(0.03f, 0.05f, 0.10f, 0.64f);
        scrimImg.raycastTarget = false;

        // Dải màu nhấn bên mép trái thẻ theo vùng đất
        GameObject accentStrip = new GameObject("AccentStrip");
        accentStrip.transform.SetParent(inner.transform, false);
        RectTransform stripRect = accentStrip.AddComponent<RectTransform>();
        stripRect.anchorMin = new Vector2(0f, 0f);
        stripRect.anchorMax = new Vector2(0f, 1f);
        stripRect.pivot = new Vector2(0f, 0.5f);
        stripRect.sizeDelta = new Vector2(7f, 0f);
        Image stripImg = accentStrip.AddComponent<Image>();
        stripImg.color = accent;
        stripImg.raycastTarget = false;

        // 2. KHUNG ẢNH THUMBNAIL RÕ NÉT 100% BÊN TRÁI (184 x 102)
        GameObject thumbFrame = new GameObject("ThumbFrame");
        thumbFrame.transform.SetParent(inner.transform, false);
        RectTransform tfRect = thumbFrame.AddComponent<RectTransform>();
        tfRect.anchorMin = new Vector2(0f, 0.5f);
        tfRect.anchorMax = new Vector2(0f, 0.5f);
        tfRect.pivot = new Vector2(0f, 0.5f);
        tfRect.anchoredPosition = new Vector2(18f, 0f);
        tfRect.sizeDelta = new Vector2(184f, 102f);

        Image tfBg = thumbFrame.AddComponent<Image>();
        tfBg.color = accent;
        tfBg.raycastTarget = false;

        GameObject thumbInner = new GameObject("ThumbPhoto");
        thumbInner.transform.SetParent(thumbFrame.transform, false);
        RectTransform tiRect = thumbInner.AddComponent<RectTransform>();
        tiRect.anchorMin = Vector2.zero;
        tiRect.anchorMax = Vector2.one;
        tiRect.offsetMin = new Vector2(2f, 2f);
        tiRect.offsetMax = new Vector2(-2f, -2f);

        if (areaTex != null)
        {
            RawImage thumbRaw = thumbInner.AddComponent<RawImage>();
            thumbRaw.texture = areaTex;
            thumbRaw.color = Color.white;
            thumbRaw.raycastTarget = false;
        }
        else
        {
            Image noPhotoImg = thumbInner.AddComponent<Image>();
            noPhotoImg.color = new Color(0.10f, 0.14f, 0.22f, 1f);
            noPhotoImg.raycastTarget = false;
            CreateAnchoredText(thumbInner.transform, areaTitle, 14, FontStyle.Bold, accent, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-6f, -4f));
        }

        // Nhãn số thứ tự (#1 MỚI NHẤT, #2, #3...) ở góc trên trái ảnh
        GameObject badgeObj = new GameObject("SlotBadge");
        badgeObj.transform.SetParent(thumbInner.transform, false);
        RectTransform badgeRect = badgeObj.AddComponent<RectTransform>();
        badgeRect.anchorMin = new Vector2(0f, 1f);
        badgeRect.anchorMax = new Vector2(0f, 1f);
        badgeRect.pivot = new Vector2(0f, 1f);
        badgeRect.anchoredPosition = new Vector2(4f, -4f);
        badgeRect.sizeDelta = new Vector2(index == 0 ? 112f : 48f, 24f);

        Image badgeBg = badgeObj.AddComponent<Image>();
        badgeBg.color = index == 0 ? new Color(0.92f, 0.65f, 0.12f, 0.95f) : new Color(0.08f, 0.12f, 0.20f, 0.88f);
        badgeBg.raycastTarget = false;

        CreateAnchoredText(
            badgeObj.transform,
            index == 0 ? "#1 MỚI NHẤT" : $"#{index + 1}",
            14, FontStyle.Bold,
            index == 0 ? new Color(0.08f, 0.06f, 0.02f) : Color.white,
            TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 3. CỘT THÔNG TIN CHI TIẾT Ở GIỮA (Khu vực, Level, Thời gian chơi, HP, Thời điểm lưu)
        GameObject infoBox = new GameObject("InfoBox");
        infoBox.transform.SetParent(inner.transform, false);
        RectTransform infoRect = infoBox.AddComponent<RectTransform>();
        infoRect.anchorMin = new Vector2(0f, 0f);
        infoRect.anchorMax = new Vector2(1f, 1f);
        infoRect.offsetMin = new Vector2(218f, 8f);
        infoRect.offsetMax = new Vector2(-248f, -8f);

        // Dòng 1: Tên khu vực + nguồn lưu
        CreateAnchoredText(
            infoBox.transform,
            $"{areaTitle}   <color=#C6D4E8><size=18>• {sourceLabel}</size></color>",
            24, FontStyle.Bold, accent, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.66f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, true);

        // Dòng 2: Level + Thời gian chơi + Máu
        int hpCur = Mathf.Max(0, data.currentHealth);
        int hpMax = Mathf.Max(1, data.maxHealth);
        CreateAnchoredText(
            infoBox.transform,
            $"<color=#FFD95E><b>Level {data.level}</b></color>    •    <color=#7CE8FF><b>Thời gian chơi: {playTimeStr}</b></color>    •    <color=#7CFF9B>HP: {hpCur}/{hpMax}</color>",
            20, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft,
            new Vector2(0f, 0.30f), new Vector2(1f, 0.66f), Vector2.zero, Vector2.zero, true);

        // Dòng 3: Thời điểm lưu thực tế & số Boss đã hạ
        int bossCount = data.defeatedBosses != null ? data.defeatedBosses.Count : 0;
        CreateAnchoredText(
            infoBox.transform,
            $"Lưu lúc: {data.savedTime}   •   Boss đã hạ: {bossCount}   •   Vàng: {data.gold}",
            16, FontStyle.Italic, new Color(0.84f, 0.89f, 0.96f, 0.92f), TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(1f, 0.32f), Vector2.zero, Vector2.zero, false);

        // 4. CỤM NÚT HÀNH ĐỘNG BÊN PHẢI (TẢI NGAY + XÓA)
        Button loadNowBtn = CreateCardActionButton(
            inner.transform, "TẢI NGAY", new Color(0.14f, 0.62f, 0.45f, 0.96f),
            new Vector2(-132f, 0f), new Vector2(132f, 52f), 19,
            () => LoadSaveByIndex(capturedIndex));

        CreateCardActionButton(
            inner.transform, "XÓA", new Color(0.62f, 0.20f, 0.24f, 0.92f),
            new Vector2(-20f, 0f), new Vector2(74f, 52f), 17,
            () => DeleteSaveByIndex(capturedIndex));
    }

    private void CreateEmptySaveNoticeCard(Transform parent)
    {
        GameObject card = new GameObject("EmptyNotice");
        card.transform.SetParent(parent, false);
        RectTransform rect = card.AddComponent<RectTransform>();
        rect.sizeDelta = new Vector2(0f, 180f);
        LayoutElement le = card.AddComponent<LayoutElement>();
        le.preferredHeight = 180f;

        Image bg = card.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.11f, 0.18f, 0.90f);

        CreateAnchoredText(
            card.transform,
            "Chưa có bản ghi nào được lưu.\nHãy bắt đầu chơi rồi nhấn F5 hoặc tương tác Bia Checkpoint [E] để lưu tiến trình!",
            22, FontStyle.Italic, new Color(0.78f, 0.84f, 0.92f),
            TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(24f, 16f), new Vector2(-24f, -16f));
    }

    private Button CreateCardActionButton(Transform parent, string label, Color bgColor, Vector2 rightAnchoredPos, Vector2 size, int fontSize, Action onClick)
    {
        GameObject btnObj = new GameObject("Btn_" + label);
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 0.5f);
        rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = rightAnchoredPos;
        rect.sizeDelta = size;

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());

        CreateAnchoredText(btnObj.transform, label, fontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    private Text CreateAnchoredText(
        Transform parent, string content, int fontSize, FontStyle style, Color color,
        TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, bool richText = false)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;

        Text txt = go.AddComponent<Text>();
        txt.font = uiFont;
        txt.text = content;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.alignment = alignment;
        txt.color = color;
        txt.supportRichText = richText;
        txt.raycastTarget = false;

        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);
        return txt;
    }

    private Text CreateLabel(Transform parent, Font font, string content, int size, FontStyle style, Color color, Vector2 pos, Vector2 sizeDelta)
    {
        GameObject go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        RectTransform rect = go.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;

        Text txt = go.AddComponent<Text>();
        txt.font = font;
        txt.text = content;
        txt.fontSize = size;
        txt.fontStyle = style;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = color;
        txt.raycastTarget = false;
        return txt;
    }

    private Button CreateMenuButton(Transform parent, Font font, string label, Color bgColor, Vector2 pos, Vector2 sizeDelta, Action onClick)
    {
        GameObject btnObj = new GameObject("Btn_" + label);
        btnObj.transform.SetParent(parent, false);
        RectTransform rect = btnObj.AddComponent<RectTransform>();
        rect.anchoredPosition = pos;
        rect.sizeDelta = sizeDelta;

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick?.Invoke());

        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform tRect = txtObj.AddComponent<RectTransform>();
        tRect.anchorMin = Vector2.zero;
        tRect.anchorMax = Vector2.one;
        tRect.offsetMin = Vector2.zero;
        tRect.offsetMax = Vector2.zero;

        Text txt = txtObj.AddComponent<Text>();
        txt.font = font;
        txt.text = label;
        txt.fontSize = 23;
        txt.fontStyle = FontStyle.Bold;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = Color.white;
        txt.raycastTarget = false;

        return btn;
    }
}

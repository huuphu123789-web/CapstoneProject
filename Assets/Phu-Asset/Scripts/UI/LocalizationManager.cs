using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hệ thống Đa Ngôn Ngữ (ENG / VIE) tự động toàn game:
/// - Tự khởi tạo (GetOrCreate) và sống xuyên suốt mọi Scene (DontDestroyOnLoad).
/// - Khi đổi ENG <-> VIE trong SettingPanel -> tự động dịch ngay lập tức toàn bộ UI (Main Menu, Settings, Controls, Save Slots, Pause Menu, Prompt tương tác...).
/// - Tự gắn font fallback Roboto-Bold SDF (Dynamic) để hiển thị dấu tiếng Việt sắc nét, không bị ô vuông lỗi font.
/// </summary>
public class LocalizationManager : MonoBehaviour
{
    private static LocalizationManager instance;
    public static LocalizationManager Instance
    {
        get => GetOrCreate();
        private set => instance = value;
    }

    public static event Action<string> OnLanguageChanged;

    public string CurrentLanguage { get; private set; } = "English";
    public bool IsVietnamese => CurrentLanguage == "Vietnamese";

    private static readonly (string en, string vi)[] Entries = new (string, string)[]
    {
        // Main Menu & Navigation
        ("Play", "Chơi"),
        ("New Game", "Chơi Mới"),
        ("Start Game", "Bắt Đầu"),
        ("Continue", "Tiếp Tục"),
        ("Continues", "Tiếp Tục"),
        ("Settings", "Cài Đặt"),
        ("Setting", "Cài Đặt"),
        ("Quit", "Thoát"),
        ("Exit", "Thoát"),
        ("Back", "Quay Lại"),
        ("Resume", "Tiếp Tục"),
        ("Main Menu", "Menu Chính"),
        ("MainMenu", "Menu Chính"),
        ("Save & Quit", "Lưu & Thoát"),
        ("Save & Exit", "Lưu & Thoát"),
        ("Save And Exit", "Lưu & Thoát"),
        ("Save and Exit", "Lưu & Thoát"),

        // Setting Tabs
        ("GamePlay", "Lối Chơi"),
        ("Gameplay", "Lối Chơi"),
        ("Controls", "Điều Khiển"),
        ("Audio", "Âm Thanh"),
        ("Visuals", "Hình Ảnh"),

        // Audio
        ("Master Volume", "Âm Lượng Tổng"),
        ("Master", "Âm Lượng Tổng"),
        ("SFX", "Hiệu Ứng"),
        ("SFX Volume", "Âm Lượng Hiệu Ứng"),
        ("Music", "Nhạc Nền"),
        ("Music Volume", "Âm Lượng Nhạc Nền"),

        // Visuals
        ("Resolution", "Độ Phân Giải"),
        ("Quality", "Chất Lượng"),
        ("Very Low", "Rất Thấp"),
        ("Low", "Thấp"),
        ("Medium", "Trung Bình"),
        ("High", "Cao"),
        ("Very High", "Rất Cao"),
        ("Ultra", "Siêu Cao"),
        ("Window Mode", "Chế Độ Màn Hình"),
        ("WindowMode", "Chế Độ Màn Hình"),
        ("Fullscreen", "Toàn Màn Hình"),
        ("Borderless", "Không Viền"),
        ("Windowed", "Cửa Sổ"),
        ("V-Sync", "Đồng Bộ Dọc"),
        ("VSync", "Đồng Bộ Dọc"),
        ("Brightness", "Độ Sáng"),
        ("FOV", "Góc Nhìn (FOV)"),
        ("Field of View", "Góc Nhìn (FOV)"),
        ("FPS Limit", "Giới Hạn FPS"),
        ("Unlimited", "Không Giới Hạn"),

        // Gameplay
        ("JumpScares", "Hù Dọa"),
        ("Jumpscares", "Hù Dọa"),
        ("HeadBobbing", "Rung Lắc Đầu"),
        ("Head Bobbing", "Rung Lắc Đầu"),
        ("Interaction Hints", "Gợi Ý Tương Tác"),
        ("SprintMode", "Chế Độ Chạy"),
        ("Sprint Mode", "Chế Độ Chạy"),
        ("CrossHair", "Tâm Ngắm"),
        ("Crosshair", "Tâm Ngắm"),
        ("Hold", "Giữ"),
        ("Toggle", "Bật/Tắt"),
        ("On", "Bật"),
        ("Off", "Tắt"),

        // System
        ("UI Scale", "Kích Thước UI"),
        ("Language", "Ngôn Ngữ"),

        // Controls Rebind
        ("Move Forward", "Đi Thẳng"),
        ("Move Backward", "Đi Lùi"),
        ("Move Left", "Sang Trái"),
        ("Move Right", "Sang Phải"),
        ("Sprint", "Chạy Nhanh"),
        ("Jump", "Nhảy"),
        ("Interact", "Tương Tác"),
        ("Flashlight", "Đèn Pin"),
        ("Reset Defaults", "Mặc Định"),
        ("Click a key to rebind  •  Press ESC to cancel", "Bấm vào phím để đổi  •  Nhấn ESC để hủy"),

        // Save Slot UI
        ("SELECT SAVE FILE", "CHỌN FILE LƯU"),
        ("LOAD", "TẢI"),
        ("DELETE", "XÓA"),
        ("NEW SAVE", "LƯU MỚI"),
        ("CANCEL", "HỦY"),

        // In-Game Interaction Prompts
        ("Inspect Documents", "Kiểm Tra Hồ Sơ"),
        ("Approve Pass", "Cho Qua Cổng"),
        ("Deny Entry", "Từ Chối Vào"),
        ("Check Camera", "Xem Camera"),
        ("Answer Phone", "Nghe Điện Thoại"),
        ("Take Gun", "Lấy Súng"),
        ("Take Flashlight", "Lấy Đèn Pin"),
        ("Take Ammo", "Lấy Đạn"),
        ("Open Drawer", "Mở Ngăn Kéo"),
        ("Close Drawer", "Đóng Ngăn Kéo"),
        ("Receive Shift Report", "Nhận Báo Cáo Ca Trực"),
        ("Read Shift Report", "Đọc Báo Cáo Ca Trực"),
        ("Read Inspection Manual", "Đọc Sổ Hướng Dẫn"),
        ("Execute", "Xử Bắn"),
        ("Go to sleep", "Đi Ngủ"),
        ("Finish your shift first", "Hoàn Thành Ca Trực Trước"),
        ("Open Door", "Mở Cửa"),
        ("Close Door", "Đóng Cửa"),
        ("Open", "Mở"),
        ("Close", "Đóng"),
        ("Pick Up", "Nhặt"),
        ("Sleep", "Đi Ngủ"),
        ("Inspect", "Kiểm Tra")
    };

    private readonly Dictionary<string, (string en, string vi)> lookup = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);

    public static LocalizationManager GetOrCreate()
    {
        if (instance != null) return instance;
        instance = FindAnyObjectByType<LocalizationManager>();
        if (instance == null)
        {
            GameObject go = new GameObject("LocalizationManager");
            instance = go.AddComponent<LocalizationManager>();
        }
        return instance;
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        BuildLookup();
        EnsureVietnameseFallbackFont();

        CurrentLanguage = PlayerPrefs.GetString("Language", "English");
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        ApplyLanguageToAllSceneTexts();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplyLanguageToAllSceneTexts();
    }

    private void BuildLookup()
    {
        lookup.Clear();
        for (int i = 0; i < Entries.Length; i++)
        {
            var e = Entries[i];
            if (!lookup.ContainsKey(e.en)) lookup[e.en] = e;
            if (!lookup.ContainsKey(e.vi)) lookup[e.vi] = e;
        }
    }

    private void EnsureVietnameseFallbackFont()
    {
        TMP_FontAsset viFont = null;
#if UNITY_EDITOR
        viFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Phu-Asset/Fonts/Roboto-Bold SDF.asset");
#endif
        if (viFont == null)
        {
            viFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Roboto-Bold SDF");
        }

        if (viFont != null && TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(viFont))
        {
            TMP_Settings.fallbackFontAssets.Add(viFont);
        }
    }

    public void ChangeLanguage(string newLanguage)
    {
        CurrentLanguage = newLanguage;
        PlayerPrefs.SetString("Language", newLanguage);
        PlayerPrefs.SetInt("LanguageIndex", newLanguage == "Vietnamese" ? 1 : 0);
        PlayerPrefs.Save();

        EnsureVietnameseFallbackFont();
        ApplyLanguageToAllSceneTexts();
        OnLanguageChanged?.Invoke(newLanguage);
    }

    public string GetText(string key, string fallback = null)
    {
        if (string.IsNullOrEmpty(key)) return fallback ?? "";
        string trimmed = key.Trim();
        if (lookup.TryGetValue(trimmed, out var translation))
        {
            return IsVietnamese ? translation.vi : translation.en;
        }
        return fallback ?? key;
    }

    public static string Translate(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return GetOrCreate().GetText(text, text);
    }

    /// <summary>
    /// Quét và cập nhật ngôn ngữ cho toàn bộ TextMeshProUGUI và các Dropdown (TMP + Legacy) trong Scene (kể cả các tab/panel đang ẩn)
    /// </summary>
    public void ApplyLanguageToAllSceneTexts()
    {
        // 1. Dịch toàn bộ danh sách lựa chọn bên trong TMP_Dropdown (Quality, WindowMode, SprintMode, FPS Limit...)
        TMP_Dropdown[] allTmpDropdowns = FindObjectsByType<TMP_Dropdown>(FindObjectsInactive.Include);
        for (int i = 0; i < allTmpDropdowns.Length; i++)
        {
            TMP_Dropdown dd = allTmpDropdowns[i];
            if (dd == null || dd.options == null) continue;

            bool changed = false;
            for (int j = 0; j < dd.options.Count; j++)
            {
                string optRaw = dd.options[j].text != null ? dd.options[j].text.Trim() : "";
                if (lookup.TryGetValue(optRaw, out var pair))
                {
                    string target = IsVietnamese ? pair.vi : pair.en;
                    if (dd.options[j].text != target)
                    {
                        dd.options[j].text = target;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                dd.RefreshShownValue();
            }

            if (dd.captionText != null)
            {
                dd.captionText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            }
            if (dd.itemText != null)
            {
                dd.itemText.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            }
        }

        // 2. Dịch toàn bộ danh sách lựa chọn bên trong Dropdown cũ (nếu có dùng)
        Dropdown[] allLegacyDropdowns = FindObjectsByType<Dropdown>(FindObjectsInactive.Include);
        for (int i = 0; i < allLegacyDropdowns.Length; i++)
        {
            Dropdown dd = allLegacyDropdowns[i];
            if (dd == null || dd.options == null) continue;

            bool changed = false;
            for (int j = 0; j < dd.options.Count; j++)
            {
                string optRaw = dd.options[j].text != null ? dd.options[j].text.Trim() : "";
                if (lookup.TryGetValue(optRaw, out var pair))
                {
                    string target = IsVietnamese ? pair.vi : pair.en;
                    if (dd.options[j].text != target)
                    {
                        dd.options[j].text = target;
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                dd.RefreshShownValue();
            }
        }

        // 3. Dịch toàn bộ nhãn TextMeshProUGUI trong Scene
        TextMeshProUGUI[] allTexts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        for (int i = 0; i < allTexts.Length; i++)
        {
            TextMeshProUGUI tmp = allTexts[i];
            if (tmp == null || string.IsNullOrEmpty(tmp.text)) continue;

            string raw = tmp.text.Trim();
            if (lookup.TryGetValue(raw, out var pair))
            {
                string target = IsVietnamese ? pair.vi : pair.en;
                if (tmp.text != target)
                {
                    tmp.text = target;
                }

                // Giữ chữ nhãn luôn nằm gọn trên 1 dòng duy nhất, không bị xuống dòng hay cắt chữ
                if (tmp.name.IndexOf("Message", StringComparison.OrdinalIgnoreCase) < 0 &&
                    tmp.name.IndexOf("Content", StringComparison.OrdinalIgnoreCase) < 0 &&
                    tmp.name.IndexOf("Info", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                }
            }
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[Serializable]
public class LevelEntry
{
    [Tooltip("Tên Scene chính xác trong Build Settings (ví dụ: Night-1 (new), Night-2...)")]
    public string sceneName;

    [Tooltip("Tiêu đề hiển thị trên màn hình Loading")]
    public string displayTitle;

    [Tooltip("Dòng mô tả nhỏ dưới tiêu đề (tùy chọn)")]
    public string subtitle;

    [Tooltip("Ảnh nền riêng cho màn này lúc Loading (nếu để trống sẽ dùng Default Loading Background)")]
    public Sprite backgroundImage;
}

/// <summary>
/// Quản lý chuyển màn (Level Manager) + Màn hình Loading (Cách 1: Canvas DontDestroyOnLoad).
/// - Sống xuyên suốt mọi Scene, tự động khởi tạo nếu test lẻ 1 Scene bất kỳ.
/// - Load Scene bất đồng bộ bằng LoadSceneAsync + thanh Progress Bar mượt + Fade In/Out + tự dọn RAM cũ.
/// - Lưu tiến độ màn hiện tại vào PlayerPrefs để hỗ trợ nút Continue.
/// </summary>
public class LevelManager : MonoBehaviour
{
    private const string PREF_LAST_LEVEL = "Saved_LastLevelScene";

    private static LevelManager instance;
    public static LevelManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<LevelManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("LevelManager");
                    instance = go.AddComponent<LevelManager>();
                }
            }
            return instance;
        }
    }

    [Header("=== DANH SÁCH MÀN CHƠI (THEO THỨ TỰ) ===")]
    public string mainMenuSceneName = "NewMainMenu";
    public List<LevelEntry> levels = new List<LevelEntry>();

    [Header("=== THỜI GIAN FADE & LOADING ===")]
    [Tooltip("Thời gian mờ tối vào màn hình Loading (giây)")]
    public float fadeOutDuration = 0.45f;

    [Tooltip("Thời gian tối thiểu hiển thị màn hình Loading để tránh nháy quá nhanh (giây)")]
    public float minLoadingDisplayTime = 1.2f;

    [Tooltip("Thời gian mở sáng từ màn hình Loading vào màn chơi mới (giây)")]
    public float fadeInDuration = 0.85f;

    [Header("=== MẸO HIỂN THỊ LÚC LOADING ===")]
    [TextArea(1, 2)]
    public string[] loadingTips = new string[]
    {
        "TIP: Inspect both the ID Card and Surrender Confirm on the Secure Control Panel before deciding.",
        "TIP: Listen closely to the guard dog — more than 3 barks means an anomaly is at the gate.",
        "TIP: Watch for unnatural posture, floating bodies, or strange voices outside the booth.",
        "TIP: Press ESC anytime to adjust graphics, audio, or rebind your controls."
    };

    [Header("=== ẢNH NỀN LOADING SCREEN ===")]
    [Tooltip("Kéo ảnh nền (Sprite) mặc định cho màn hình Loading vào đây")]
    public Sprite defaultLoadingBackground;

    [Tooltip("Độ tối của lớp phủ trên ảnh nền (0 = giữ nguyên ảnh sáng, 0.5 = tối nhẹ để nổi chữ)")]
    [Range(0f, 0.9f)] public float backgroundDarkenAlpha = 0.45f;

    [Header("=== GIAO DIỆN LOADING TÙY CHỈNH (ĐỂ TRỐNG SẼ TỰ TẠO) ===")]
    public Canvas loadingCanvas;
    public CanvasGroup loadingCanvasGroup;
    public Image backgroundImageUI;
    public Image darkenOverlayUI;
    public TextMeshProUGUI titleText;
    public TextMeshProUGUI subtitleText;
    public TextMeshProUGUI tipText;
    public TextMeshProUGUI percentText;
    public Image progressBarFill;

    public bool IsLoading { get; private set; } = false;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        EnsureDefaultLevels();
        EnsureLoadingUI();
    }

    private void EnsureDefaultLevels()
    {
        if (levels != null && levels.Count > 0) return;

        levels = new List<LevelEntry>
        {
            new LevelEntry
            {
                sceneName = "Night-1 (new)",
                displayTitle = "NIGHT 1 — THE BORDER POST",
                subtitle = "Inspect every arrival. Trust nothing in the dark."
            },
            new LevelEntry
            {
                sceneName = "Night-2",
                displayTitle = "NIGHT 2 — DEEPER ANOMALY",
                subtitle = "They are learning how to imitate us."
            },
            new LevelEntry
            {
                sceneName = "Night-3",
                displayTitle = "NIGHT 3 — FINAL STAND",
                subtitle = "Hold out until the fog clears. Rescue is almost here."
            }
        };
    }

    public string GetLevelDisplayTitle(string sceneName)
    {
        EnsureDefaultLevels();
        LevelEntry info = FindLevelInfo(sceneName);
        if (info != null && !string.IsNullOrEmpty(info.displayTitle))
            return info.displayTitle;
        return sceneName;
    }

    private string ResolveLoadableSceneName(string requestedScene)
    {
        if (!string.IsNullOrEmpty(requestedScene) && Application.CanStreamedLevelBeLoaded(requestedScene))
        {
            return requestedScene;
        }

        // Tự động chuyển tên cũ 'Night-1' sang 'Night-1 (new)' nếu 'Night-1' không có trong Build Settings
        if (!string.IsNullOrEmpty(requestedScene) && requestedScene.Equals("Night-1", StringComparison.OrdinalIgnoreCase))
        {
            if (Application.CanStreamedLevelBeLoaded("Night-1 (new)"))
            {
                return "Night-1 (new)";
            }
        }

        if (Application.CanStreamedLevelBeLoaded("Night-1 (new)"))
        {
            return "Night-1 (new)";
        }

        if (SceneManager.sceneCountInBuildSettings > 1)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(1);
            string fallback = System.IO.Path.GetFileNameWithoutExtension(path);
            if (!string.IsNullOrEmpty(fallback)) return fallback;
        }

        return requestedScene;
    }

    /// <summary>
    /// Nạp 1 Scene bất kỳ theo tên (có Loading Screen + Fade + dọn RAM)
    /// </summary>
    public void LoadLevel(string sceneName)
    {
        if (IsLoading) return;
        string resolved = ResolveLoadableSceneName(sceneName);
        if (string.IsNullOrEmpty(resolved) || !Application.CanStreamedLevelBeLoaded(resolved))
        {
            Debug.LogError($"[LevelManager] Scene '{sceneName}' chưa được thêm vào Build Settings!");
            return;
        }

        StartCoroutine(LoadSceneAsyncRoutine(resolved));
    }

    /// <summary>
    /// Bắt đầu New Game ở ô save trống đầu tiên (hoặc Slot 1 nếu cả 3 ô đều đầy)
    /// </summary>
    public void StartNewGame(string firstLevelOverride = "")
    {
        int slot = SaveSlotManager.PickSlotForNewGame();
        StartNewGameInSlot(slot, firstLevelOverride);
    }

    /// <summary>
    /// Bắt đầu New Game vào đúng ô Save Slot chỉ định
    /// </summary>
    public void StartNewGameInSlot(int slotIndex, string firstLevelOverride = "")
    {
        EnsureDefaultLevels();
        string requested = !string.IsNullOrEmpty(firstLevelOverride)
            ? firstLevelOverride
            : (levels.Count > 0 ? levels[0].sceneName : "Night-1 (new)");
        string target = ResolveLoadableSceneName(requested);

        SaveSlotManager.ClearContinueState();
        NightNPCQueueGenerator.ResetInspectedHistory();
        GameOutcomeManager.ResetAllStatsForNewGame();
        SaveSlotManager.SaveSlot(slotIndex, target, GetLevelDisplayTitle(target), 0);
        PlayerPrefs.SetString(PREF_LAST_LEVEL, target);
        PlayerPrefs.Save();
        LoadLevel(target);
    }

    /// <summary>
    /// Tiếp tục từ màn chơi gần nhất đã lưu (dùng cho nút Continue ở Main Menu)
    /// </summary>
    public void LoadContinueLevel()
    {
        EnsureDefaultLevels();
        string saved = PlayerPrefs.GetString(PREF_LAST_LEVEL, "");
        if (!string.IsNullOrEmpty(saved) && Application.CanStreamedLevelBeLoaded(saved))
        {
            LoadLevel(saved);
        }
        else
        {
            StartNewGame();
        }
    }

    /// <summary>
    /// Chuyển sang Đêm tiếp theo trong danh sách levels (gọi ở cuối mỗi Đêm)
    /// </summary>
    public void LoadNextLevel()
    {
        EnsureDefaultLevels();
        string current = SceneManager.GetActiveScene().name;
        int idx = levels.FindIndex(l => l != null && l.sceneName.Equals(current, StringComparison.OrdinalIgnoreCase));

        if (idx >= 0 && idx + 1 < levels.Count)
        {
            LoadLevel(levels[idx + 1].sceneName);
        }
        else
        {
            Debug.Log("[LevelManager] Đã hoàn thành đêm cuối cùng -> quay về Main Menu.");
            ReturnToMainMenu();
        }
    }

    /// <summary>
    /// Chơi lại màn hiện tại
    /// </summary>
    public void RestartCurrentLevel()
    {
        LoadLevel(SceneManager.GetActiveScene().name);
    }

    /// <summary>
    /// Quay về Main Menu
    /// </summary>
    public void ReturnToMainMenu()
    {
        string target = mainMenuSceneName;
        if (!Application.CanStreamedLevelBeLoaded(target))
        {
            if (Application.CanStreamedLevelBeLoaded("NewMainMenu")) target = "NewMainMenu";
            else if (Application.CanStreamedLevelBeLoaded("MainMenu")) target = "MainMenu";
        }
        LoadLevel(target);
    }

    private LevelEntry FindLevelInfo(string sceneName)
    {
        if (levels != null)
        {
            for (int i = 0; i < levels.Count; i++)
            {
                if (levels[i] != null && levels[i].sceneName.Equals(sceneName, StringComparison.OrdinalIgnoreCase))
                {
                    return levels[i];
                }
            }
        }
        return null;
    }

    private IEnumerator LoadSceneAsyncRoutine(string targetScene)
    {
        IsLoading = true;
        EnsureLoadingUI();

        // Luôn trả Time.timeScale về 1 (tránh bị đứng khi gọi từ Pause Menu)
        Time.timeScale = 1f;
        KeybindManager.IsRebinding = false;

        // Cập nhật nội dung Loading Screen theo màn sắp nạp
        bool isMenu = targetScene.ToLowerInvariant().Contains("menu");
        LevelEntry info = FindLevelInfo(targetScene);

        // Cập nhật ảnh nền Loading Screen (ưu tiên ảnh riêng của màn -> ảnh mặc định -> nền tối)
        Sprite chosenBg = (info != null && info.backgroundImage != null) ? info.backgroundImage : defaultLoadingBackground;
        if (backgroundImageUI != null)
        {
            backgroundImageUI.sprite = chosenBg;
            backgroundImageUI.color = (chosenBg != null) ? Color.white : new Color(0.02f, 0.025f, 0.035f, 1f);
            backgroundImageUI.preserveAspect = false;
        }
        if (darkenOverlayUI != null)
        {
            darkenOverlayUI.color = new Color(0f, 0f, 0f, chosenBg != null ? backgroundDarkenAlpha : 0f);
        }

        if (titleText != null)
        {
            titleText.text = info != null && !string.IsNullOrEmpty(info.displayTitle)
                ? info.displayTitle
                : (isMenu ? "RETURNING TO MAIN MENU" : targetScene.ToUpperInvariant());
        }
        if (subtitleText != null)
        {
            subtitleText.text = info != null && !string.IsNullOrEmpty(info.subtitle)
                ? info.subtitle
                : (isMenu ? "Border Anomaly" : "Preparing sector...");
        }
        if (tipText != null)
        {
            tipText.text = "";
            tipText.gameObject.SetActive(false);
        }

        UpdateProgressUI(0f);

        // 1. Fade Out tối dần sang màn hình Loading
        if (loadingCanvas != null) loadingCanvas.gameObject.SetActive(true);
        if (loadingCanvasGroup != null)
        {
            loadingCanvasGroup.blocksRaycasts = true;
            loadingCanvasGroup.interactable = true;
            yield return StartCoroutine(FadeCanvasGroup(loadingCanvasGroup, 0f, 1f, fadeOutDuration));
        }

        // Lưu tiến độ màn chơi vào Save Slot hiện tại nếu không phải Main Menu
        if (!isMenu)
        {
            PlayerPrefs.SetString(PREF_LAST_LEVEL, targetScene);
            PlayerPrefs.Save();
            SaveSlotManager.SaveSlot(SaveSlotManager.ActiveSlotIndex, targetScene, GetLevelDisplayTitle(targetScene), 0);
        }

        // 2. Bắt đầu nạp Scene bất đồng bộ (không làm đứng hình)
        float startTime = Time.unscaledTime;
        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
        op.allowSceneActivation = false;

        float displayedProgress = 0f;

        while (!op.isDone)
        {
            // Unity chỉ chạy op.progress từ 0 -> 0.9 khi allowSceneActivation = false
            float targetProgress = Mathf.Clamp01(op.progress / 0.9f);
            displayedProgress = Mathf.MoveTowards(displayedProgress, targetProgress, Time.unscaledDeltaTime * 1.4f);
            UpdateProgressUI(displayedProgress);

            bool minTimeMet = (Time.unscaledTime - startTime) >= minLoadingDisplayTime;
            if (op.progress >= 0.9f && displayedProgress >= 0.99f && minTimeMet)
            {
                UpdateProgressUI(1f);
                op.allowSceneActivation = true;
            }

            yield return null;
        }

        // 3. Dọn tài nguyên thừa của Scene cũ khỏi RAM
        yield return Resources.UnloadUnusedAssets();

        // Chờ 2 frame để PlayerSpawnManager & ánh sáng Scene mới ổn định hoàn toàn
        yield return null;
        yield return null;

        // 4. Fade In mở sáng mượt vào màn chơi mới
        if (loadingCanvasGroup != null)
        {
            yield return StartCoroutine(FadeCanvasGroup(loadingCanvasGroup, 1f, 0f, fadeInDuration));
            loadingCanvasGroup.blocksRaycasts = false;
            loadingCanvasGroup.interactable = false;
        }
        if (loadingCanvas != null) loadingCanvas.gameObject.SetActive(false);

        IsLoading = false;
    }

    private void UpdateProgressUI(float normalized)
    {
        float clamped = Mathf.Clamp01(normalized);
        if (progressBarFill != null)
        {
            if (progressBarFill.sprite != null && progressBarFill.type == Image.Type.Filled)
            {
                progressBarFill.fillAmount = clamped;
            }
            else
            {
                RectTransform rt = progressBarFill.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(clamped, 1f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }
        if (percentText != null)
        {
            percentText.text = $"LOADING... {Mathf.RoundToInt(clamped * 100f)}%";
        }
    }

    private IEnumerator FadeCanvasGroup(CanvasGroup cg, float from, float to, float duration)
    {
        if (cg == null) yield break;
        float dur = Mathf.Max(0.05f, duration);
        float elapsed = 0f;
        cg.alpha = from;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / dur));
            yield return null;
        }
        cg.alpha = to;
    }

    /// <summary>
    /// Tự động dựng giao diện Loading Screen phong cách kinh dị tối giản nếu chưa gắn sẵn trong Inspector
    /// </summary>
    private void EnsureLoadingUI()
    {
        if (loadingCanvas != null && loadingCanvasGroup != null) return;

        GameObject canvasGO = new GameObject("LoadingScreenCanvas");
        canvasGO.transform.SetParent(transform, false);

        loadingCanvas = canvasGO.AddComponent<Canvas>();
        loadingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        loadingCanvas.sortingOrder = 9999;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        loadingCanvasGroup = canvasGO.AddComponent<CanvasGroup>();
        loadingCanvasGroup.alpha = 0f;
        loadingCanvasGroup.blocksRaycasts = false;

        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        if (font == null) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/Roboto-Bold SDF");

        // Ảnh nền toàn màn hình (hiển thị ảnh Background em gắn vào)
        GameObject bgGO = new GameObject("LoadingBackground");
        bgGO.transform.SetParent(canvasGO.transform, false);
        RectTransform bgRT = bgGO.AddComponent<RectTransform>();
        bgRT.anchorMin = Vector2.zero;
        bgRT.anchorMax = Vector2.one;
        bgRT.offsetMin = Vector2.zero;
        bgRT.offsetMax = Vector2.zero;
        backgroundImageUI = bgGO.AddComponent<Image>();
        backgroundImageUI.color = new Color(0.02f, 0.025f, 0.035f, 1f);

        // Lớp phủ tối nhẹ phía trên ảnh nền để chữ & thanh loading luôn dễ đọc
        GameObject overlayGO = new GameObject("DarkenOverlay");
        overlayGO.transform.SetParent(bgGO.transform, false);
        RectTransform overlayRT = overlayGO.AddComponent<RectTransform>();
        overlayRT.anchorMin = Vector2.zero;
        overlayRT.anchorMax = Vector2.one;
        overlayRT.offsetMin = Vector2.zero;
        overlayRT.offsetMax = Vector2.zero;
        darkenOverlayUI = overlayGO.AddComponent<Image>();
        darkenOverlayUI.color = new Color(0f, 0f, 0f, backgroundDarkenAlpha);
        darkenOverlayUI.raycastTarget = false;

        // Tiêu đề màn chơi (đặt gọn ngay phía trên thanh Loading Bar để lộ trọn ảnh nền ở giữa)
        GameObject titleGO = new GameObject("LevelTitleText");
        titleGO.transform.SetParent(bgGO.transform, false);
        RectTransform titleRT = titleGO.AddComponent<RectTransform>();
        titleRT.anchorMin = new Vector2(0.5f, 0f);
        titleRT.anchorMax = new Vector2(0.5f, 0f);
        titleRT.anchoredPosition = new Vector2(0f, 198f);
        titleRT.sizeDelta = new Vector2(1200f, 54f);
        titleText = titleGO.AddComponent<TextMeshProUGUI>();
        titleText.fontSize = 40f;
        titleText.fontStyle = FontStyles.Bold;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.color = Color.white;
        if (font != null) titleText.font = font;
        Shadow titleShadow = titleGO.AddComponent<Shadow>();
        titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        titleShadow.effectDistance = new Vector2(2f, -2f);

        // Dòng mô tả nhỏ nằm giữa Tiêu đề và Thanh Loading
        GameObject subGO = new GameObject("LevelSubtitleText");
        subGO.transform.SetParent(bgGO.transform, false);
        RectTransform subRT = subGO.AddComponent<RectTransform>();
        subRT.anchorMin = new Vector2(0.5f, 0f);
        subRT.anchorMax = new Vector2(0.5f, 0f);
        subRT.anchoredPosition = new Vector2(0f, 152f);
        subRT.sizeDelta = new Vector2(1100f, 34f);
        subtitleText = subGO.AddComponent<TextMeshProUGUI>();
        subtitleText.fontSize = 22f;
        subtitleText.alignment = TextAlignmentOptions.Center;
        subtitleText.color = new Color(0.86f, 0.88f, 0.92f, 0.95f);
        if (font != null) subtitleText.font = font;
        Shadow subShadow = subGO.AddComponent<Shadow>();
        subShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        subShadow.effectDistance = new Vector2(1.5f, -1.5f);

        // Phần trăm LOADING... 0% ngay sát trên thanh Loading Bar
        GameObject pctGO = new GameObject("PercentText");
        pctGO.transform.SetParent(bgGO.transform, false);
        RectTransform pctRT = pctGO.AddComponent<RectTransform>();
        pctRT.anchorMin = new Vector2(0.5f, 0f);
        pctRT.anchorMax = new Vector2(0.5f, 0f);
        pctRT.anchoredPosition = new Vector2(0f, 118f);
        pctRT.sizeDelta = new Vector2(400f, 28f);
        percentText = pctGO.AddComponent<TextMeshProUGUI>();
        percentText.fontSize = 19f;
        percentText.fontStyle = FontStyles.Bold;
        percentText.alignment = TextAlignmentOptions.Center;
        percentText.color = new Color(0.95f, 0.85f, 0.45f, 1f);
        if (font != null) percentText.font = font;

        // Thanh Progress Bar
        GameObject barBgGO = new GameObject("ProgressBarBg");
        barBgGO.transform.SetParent(bgGO.transform, false);
        RectTransform barBgRT = barBgGO.AddComponent<RectTransform>();
        barBgRT.anchorMin = new Vector2(0.5f, 0f);
        barBgRT.anchorMax = new Vector2(0.5f, 0f);
        barBgRT.anchoredPosition = new Vector2(0f, 90f);
        barBgRT.sizeDelta = new Vector2(960f, 10f);
        Image barBgImg = barBgGO.AddComponent<Image>();
        barBgImg.color = new Color(0.12f, 0.13f, 0.16f, 0.92f);

        GameObject barFillGO = new GameObject("ProgressBarFill");
        barFillGO.transform.SetParent(barBgGO.transform, false);
        RectTransform barFillRT = barFillGO.AddComponent<RectTransform>();
        barFillRT.anchorMin = Vector2.zero;
        barFillRT.anchorMax = new Vector2(0f, 1f);
        barFillRT.offsetMin = Vector2.zero;
        barFillRT.offsetMax = Vector2.zero;
        progressBarFill = barFillGO.AddComponent<Image>();
        progressBarFill.color = new Color(0.92f, 0.74f, 0.28f, 1f);

        // Không hiển thị dòng Tip để giữ trọn yếu tố bí ẩn cho game kinh dị
        tipText = null;

        canvasGO.SetActive(false);
    }
}

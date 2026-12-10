using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Quản lý điểm Đúng / Sai qua 3 Đêm, Bảng Báo Cáo Cuối Đêm (Shift Report),
/// và hệ thống GOOD ENDING / BAD ENDING (Kiểu A — Player bị nghi là đột biến và bị thủ tiêu ở Bad Ending).
/// Tự tồn tại xuyên suốt các Night (DontDestroyOnLoad) và tự lưu/khôi phục chỉ số qua PlayerPrefs.
/// </summary>
public class GameOutcomeManager : MonoBehaviour
{
    private static GameOutcomeManager instance;
    public static GameOutcomeManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<GameOutcomeManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("GameOutcomeManager");
                    instance = go.AddComponent<GameOutcomeManager>();
                }
            }
            return instance;
        }
    }

    [Header("=== NGƯỠNG CHIA GOOD / BAD ENDING (SAU 3 ĐÊM — KIỂU A) ===")]
    [Tooltip("Tổng số người thật tối thiểu cần cứu qua 3 đêm để đạt Good Ending")]
    public int minHumansSavedForGood = 12;

    [Tooltip("Số đột biến tối đa được phép lọt vào qua 3 đêm (vượt quá -> Bad Ending)")]
    public int maxBreachesForGood = 2;

    [Tooltip("Số người dân vô tội tối đa được phép bắn nhầm qua 3 đêm (vượt quá -> Bad Ending)")]
    public int maxInnocentsKilledForGood = 1;

    [Tooltip("Tick = Nếu số đột biến lọt vào vượt ngưỡng ngay giữa chừng (Night 1/2) thì kích hoạt Bad Ending luôn")]
    public bool triggerImmediateBadEndingOnCriticalBreach = false;

    [Header("=== ÂM THANH ENDING MẶC ĐỊNH (TỰ NẠP TỪ Assets/Phu-Asset/Audio/) ===")]
    public AudioClip goodEndingVoiceClip;
    public AudioClip badEndingVoiceClip;
    public AudioClip executionGunshotClip;

    [Header("=== THAY THẾ BẰNG CUTSCENE RIÊNG (TÙY CHỌN) ===")]
    [Tooltip("Cách 1 (Khuyên dùng): Điền tên Scene Cutscene Good Ending (nhớ thêm vào Build Settings). Để trống = dùng cutscene mặc định.")]
    public string goodEndingSceneName = "";

    [Tooltip("Cách 1 (Khuyên dùng): Điền tên Scene Cutscene Bad Ending (nhớ thêm vào Build Settings). Để trống = dùng cutscene mặc định.")]
    public string badEndingSceneName = "";

    [Tooltip("Cách 2: Hoặc kéo trực tiếp file Video (.mp4/.mov) Cutscene Good Ending vào đây để phát full-screen trước bảng tổng kết.")]
    public VideoClip goodEndingVideo;

    [Tooltip("Cách 2: Hoặc kéo trực tiếp file Video (.mp4/.mov) Cutscene Bad Ending vào đây để phát full-screen trước bảng tổng kết.")]
    public VideoClip badEndingVideo;

    [Tooltip("Cách 3: Sự kiện tùy chỉnh nếu muốn kích hoạt Unity Timeline (PlayableDirector) ngay trong Scene.")]
    public UnityEvent onGoodEndingTriggered;
    public UnityEvent onBadEndingTriggered;

    // Tổng chỉ số tích lũy qua cả 3 đêm
    public int TotalHumansSaved { get; private set; }
    public int TotalMutantsBlocked { get; private set; }
    public int TotalHumansDenied { get; private set; }
    public int TotalInnocentsKilled { get; private set; }
    public int TotalBreaches { get; private set; }

    // Chỉ số riêng của Đêm hiện tại
    public int NightHumansSaved { get; private set; }
    public int NightMutantsBlocked { get; private set; }
    public int NightHumansDenied { get; private set; }
    public int NightInnocentsKilled { get; private set; }
    public int NightBreaches { get; private set; }

    // Bản lưu báo cáo của Đêm vừa kết thúc (để Report Soldier đưa vào sáng hôm sau khi Player ngủ dậy ở Night 2 / Night 3)
    public string LastNightTitle { get; private set; }
    public int LastNightHumansSaved { get; private set; }
    public int LastNightMutantsBlocked { get; private set; }
    public int LastNightHumansDenied { get; private set; }
    public int LastNightInnocentsKilled { get; private set; }
    public int LastNightBreaches { get; private set; }

    private const string PREF_SAVED = "Outcome_HumansSaved";
    private const string PREF_BLOCKED = "Outcome_MutantsBlocked";
    private const string PREF_DENIED = "Outcome_HumansDenied";
    private const string PREF_KILLED = "Outcome_InnocentsKilled";
    private const string PREF_BREACHES = "Outcome_Breaches";

    private const string PREF_LAST_TITLE = "Outcome_LastNightTitle";
    private const string PREF_LAST_SAVED = "Outcome_LastNightSaved";
    private const string PREF_LAST_BLOCKED = "Outcome_LastNightBlocked";
    private const string PREF_LAST_DENIED = "Outcome_LastNightDenied";
    private const string PREF_LAST_KILLED = "Outcome_LastNightKilled";
    private const string PREF_LAST_BREACHES = "Outcome_LastNightBreaches";

    [Header("=== PHÍM TẮT TEST / DEMO (N / G / B) ===")]
    [Tooltip("Bật/Tắt 3 phím tắt nhanh: N = Xong kiểm tra Night để đi ngủ | G = Good Ending | B = Bad Ending")]
    public bool enableDemoHotkeys = true;

    private GameObject uiCanvasRoot;
    private bool isEndingPlaying = false;

    private void Update()
    {
        if (!enableDemoHotkeys || isEndingPlaying) return;
        if (KeybindManager.IsRebinding) return;

        bool isPaused = (PauseMenuController.instance != null && PauseMenuController.instance.isPaused)
                     || (PlayerHUDManager.instance != null && PlayerHUDManager.instance.isPaused);
        if (isPaused) return;

        string sceneLower = SceneManager.GetActiveScene().name.ToLowerInvariant();
        if (string.IsNullOrEmpty(sceneLower) || sceneLower.Contains("menu") || sceneLower.Contains("loading")) return;

        bool nPressed = false;
        bool gPressed = false;
        bool bPressed = false;

#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.nKey.wasPressedThisFrame) nPressed = true;
            if (kb.gKey.wasPressedThisFrame) gPressed = true;
            if (kb.bKey.wasPressedThisFrame) bPressed = true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!nPressed && Input.GetKeyDown(KeyCode.N)) nPressed = true;
        if (!gPressed && Input.GetKeyDown(KeyCode.G)) gPressed = true;
        if (!bPressed && Input.GetKeyDown(KeyCode.B)) bPressed = true;
#endif

        if (nPressed)
        {
            CompleteCurrentNightForBed();
        }
        else if (gPressed)
        {
            Debug.Log("[GameOutcomeManager] Phím tắt [G] -> Kích hoạt GOOD ENDING!");
            StartCoroutine(PlayEndingSequenceRoutine(true, ""));
        }
        else if (bPressed)
        {
            Debug.Log("[GameOutcomeManager] Phím tắt [B] -> Kích hoạt BAD ENDING!");
            StartCoroutine(PlayEndingSequenceRoutine(false, "breach_overrun"));
        }
    }

    /// <summary>
    /// Phím tắt [N]: Hoàn thành nhanh lượt kiểm tra của Night hiện tại để người chơi quay về giường đi ngủ!
    /// </summary>
    public void CompleteCurrentNightForBed()
    {
        Debug.Log("[GameOutcomeManager] Phím tắt [N] -> Hoàn thành kiểm tra Night hiện tại, mở khóa giường đi ngủ!");

        if (CCTVInteract.IsViewingCCTV) CCTVInteract.CloseActiveCCTV();

        if (NPCInspectionManager.instance != null)
        {
            NPCInspectionManager.instance.ForceCompleteCurrentNightForSleep();
        }
        else
        {
            ArchiveCurrentNightForMorningReport();
            if (TaskManager.instance != null) TaskManager.instance.CompleteGateInspection();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreateOnPlay()
    {
        // Tự khởi tạo ngay khi bấm Play để luôn hiện sẵn dưới DontDestroyOnLoad trong Hierarchy (tiện kiểm tra/test Ending)
        _ = Instance;
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        LoadTotals();
        AutoLoadEndingAudio();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Nếu load lại từ Continue -> khôi phục đúng điểm số của riêng Save Slot đó (kể cả số liệu đêm đang chơi dở!)
        if (SaveSlotManager.IsLoadingFromContinue && SaveSlotManager.ActiveLoadedData != null)
        {
            SaveSlotData d = SaveSlotManager.ActiveLoadedData;
            TotalHumansSaved = d.totalHumansSaved;
            TotalMutantsBlocked = d.totalMutantsBlocked;
            TotalHumansDenied = d.totalHumansDenied;
            TotalInnocentsKilled = d.totalInnocentsKilled;
            TotalBreaches = d.totalBreaches;
            NightHumansSaved = d.nightHumansSaved;
            NightMutantsBlocked = d.nightMutantsBlocked;
            NightHumansDenied = d.nightHumansDenied;
            NightInnocentsKilled = d.nightInnocentsKilled;
            NightBreaches = d.nightBreaches;
            SaveTotals();
        }
        else
        {
            // Sang Night mới -> reset thống kê riêng của đêm mới
            NightHumansSaved = 0;
            NightMutantsBlocked = 0;
            NightHumansDenied = 0;
            NightInnocentsKilled = 0;
            NightBreaches = 0;
        }

        isEndingPlaying = false;

        if (uiCanvasRoot != null)
        {
            Destroy(uiCanvasRoot);
            uiCanvasRoot = null;
        }
    }

    private void AutoLoadEndingAudio()
    {
#if UNITY_EDITOR
        if (goodEndingVoiceClip == null)
            goodEndingVoiceClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/CommanderPhone/Commander_GoodEnding.wav");
        if (badEndingVoiceClip == null)
            badEndingVoiceClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/CommanderPhone/Commander_BadEnding.wav");
#endif
        if (executionGunshotClip == null)
        {
            executionGunshotClip = Resources.Load<AudioClip>("tieng_sung_ban_1_phat");
            if (executionGunshotClip == null)
                executionGunshotClip = Resources.Load<AudioClip>("TaskSound/tieng_sung_ban_1_phat-www_tiengdong_com");
        }
    }

    // ================= GHI NHẬN QUYẾT ĐỊNH ĐÚNG / SAI =================

    public void RecordHumanSaved()
    {
        NightHumansSaved++;
        TotalHumansSaved++;
        SaveTotals();
        Debug.Log($"[GameOutcomeManager] ✅ Cứu thêm 1 người thật! (Đêm nay: {NightHumansSaved} | Tổng: {TotalHumansSaved})");
    }

    public void RecordMutantBlocked()
    {
        NightMutantsBlocked++;
        TotalMutantsBlocked++;
        SaveTotals();
        Debug.Log($"[GameOutcomeManager] ✅ Chặn thêm 1 đột biến! (Đêm nay: {NightMutantsBlocked} | Tổng: {TotalMutantsBlocked})");
    }

    public void RecordHumanDenied()
    {
        NightHumansDenied++;
        TotalHumansDenied++;
        SaveTotals();
        Debug.Log($"[GameOutcomeManager] ❌ Đuổi nhầm 1 người thường! (Đêm nay: {NightHumansDenied} | Tổng: {TotalHumansDenied})");
    }

    public void RecordInnocentKilled()
    {
        NightInnocentsKilled++;
        TotalInnocentsKilled++;
        SaveTotals();
        Debug.LogWarning($"[GameOutcomeManager] ❌ Bắn nhầm 1 người dân vô tội! (Tổng: {TotalInnocentsKilled})");
    }

    public void RecordMutantBreach()
    {
        NightBreaches++;
        TotalBreaches++;

        // Đột biến lọt vào khu trú ẩn gây thương vong bên trong (-1 người sống sót nếu đang có)
        if (TotalHumansSaved > 0) TotalHumansSaved--;
        if (NightHumansSaved > 0) NightHumansSaved--;

        SaveTotals();
        Debug.LogWarning($"[GameOutcomeManager] ☠️ ĐỘT BIẾN LỌT VÀO CĂN CỨ! (Tổng lọt: {TotalBreaches} | Người sống sót còn: {TotalHumansSaved})");

        if (triggerImmediateBadEndingOnCriticalBreach && TotalBreaches > maxBreachesForGood && !isEndingPlaying)
        {
            StartCoroutine(PlayEndingSequenceRoutine(isGoodEnding: false, failReasonCode: "breach_overrun"));
        }
    }

    public static void ResetAllStatsForNewGame()
    {
        PlayerPrefs.DeleteKey(PREF_SAVED);
        PlayerPrefs.DeleteKey(PREF_BLOCKED);
        PlayerPrefs.DeleteKey(PREF_DENIED);
        PlayerPrefs.DeleteKey(PREF_KILLED);
        PlayerPrefs.DeleteKey(PREF_BREACHES);
        PlayerPrefs.Save();

        if (instance != null)
        {
            instance.TotalHumansSaved = 0;
            instance.TotalMutantsBlocked = 0;
            instance.TotalHumansDenied = 0;
            instance.TotalInnocentsKilled = 0;
            instance.TotalBreaches = 0;
            instance.NightHumansSaved = 0;
            instance.NightMutantsBlocked = 0;
            instance.NightHumansDenied = 0;
            instance.NightInnocentsKilled = 0;
            instance.NightBreaches = 0;
        }
        Debug.Log("[GameOutcomeManager] Đã reset toàn bộ chỉ số Good/Bad Ending cho New Game.");
    }

    private void SaveTotals()
    {
        PlayerPrefs.SetInt(PREF_SAVED, TotalHumansSaved);
        PlayerPrefs.SetInt(PREF_BLOCKED, TotalMutantsBlocked);
        PlayerPrefs.SetInt(PREF_DENIED, TotalHumansDenied);
        PlayerPrefs.SetInt(PREF_KILLED, TotalInnocentsKilled);
        PlayerPrefs.SetInt(PREF_BREACHES, TotalBreaches);
        PlayerPrefs.Save();
    }

    private void LoadTotals()
    {
        TotalHumansSaved = PlayerPrefs.GetInt(PREF_SAVED, 0);
        TotalMutantsBlocked = PlayerPrefs.GetInt(PREF_BLOCKED, 0);
        TotalHumansDenied = PlayerPrefs.GetInt(PREF_DENIED, 0);
        TotalInnocentsKilled = PlayerPrefs.GetInt(PREF_KILLED, 0);
        TotalBreaches = PlayerPrefs.GetInt(PREF_BREACHES, 0);

        LastNightTitle = PlayerPrefs.GetString(PREF_LAST_TITLE, "NIGHT 1");
        LastNightHumansSaved = PlayerPrefs.GetInt(PREF_LAST_SAVED, 0);
        LastNightMutantsBlocked = PlayerPrefs.GetInt(PREF_LAST_BLOCKED, 0);
        LastNightHumansDenied = PlayerPrefs.GetInt(PREF_LAST_DENIED, 0);
        LastNightInnocentsKilled = PlayerPrefs.GetInt(PREF_LAST_KILLED, 0);
        LastNightBreaches = PlayerPrefs.GetInt(PREF_LAST_BREACHES, 0);
    }

    /// <summary>
    /// Lưu lại bản báo cáo của đêm vừa kết thúc để sáng hôm sau Report Soldier trao tận tay cho Player.
    /// </summary>
    public void ArchiveCurrentNightForMorningReport()
    {
        LastNightTitle = SceneManager.GetActiveScene().name.ToUpperInvariant();
        LastNightHumansSaved = NightHumansSaved;
        LastNightMutantsBlocked = NightMutantsBlocked;
        LastNightHumansDenied = NightHumansDenied;
        LastNightInnocentsKilled = NightInnocentsKilled;
        LastNightBreaches = NightBreaches;

        PlayerPrefs.SetString(PREF_LAST_TITLE, LastNightTitle);
        PlayerPrefs.SetInt(PREF_LAST_SAVED, LastNightHumansSaved);
        PlayerPrefs.SetInt(PREF_LAST_BLOCKED, LastNightMutantsBlocked);
        PlayerPrefs.SetInt(PREF_LAST_DENIED, LastNightHumansDenied);
        PlayerPrefs.SetInt(PREF_LAST_KILLED, LastNightInnocentsKilled);
        PlayerPrefs.SetInt(PREF_LAST_BREACHES, LastNightBreaches);
        PlayerPrefs.Save();
    }

    // ================= XỬ LÝ CUỐI ĐÊM (SHIFT REPORT / ENDING) =================

    public bool IsFinalNight()
    {
        string s = SceneManager.GetActiveScene().name.ToLowerInvariant();
        return s.Contains("night-3") || s.Contains("night 3") || s.Contains("night3");
    }

    public bool EvaluateGoodEnding(out string failReasonCode)
    {
        if (TotalBreaches > maxBreachesForGood)
        {
            failReasonCode = "breach_overrun";
            return false;
        }
        if (TotalInnocentsKilled > maxInnocentsKilledForGood)
        {
            failReasonCode = "innocent_killed";
            return false;
        }
        if (TotalHumansSaved < minHumansSavedForGood)
        {
            failReasonCode = "too_few_saved";
            return false;
        }
        failReasonCode = "";
        return true;
    }

    /// <summary>
    /// Được NPCInspectionManager gọi khi hoàn thành kiểm tra toàn bộ NPC trong Night.
    /// - Night 1 / Night 2: Hiện Bảng Báo Cáo Ca Trực (Shift Report).
    /// - Night 3 (đêm cuối): Đánh giá Good / Bad Ending và chạy chuỗi kết thúc!
    /// </summary>
    public void OnNightInspectionCompleted()
    {
        if (isEndingPlaying) return;

        if (IsFinalNight())
        {
            bool isGood = EvaluateGoodEnding(out string reasonCode);
            StartCoroutine(PlayEndingSequenceRoutine(isGood, reasonCode));
        }
        else
        {
            // Lưu lại báo cáo đêm nay để sáng hôm sau (khi Player ngủ dậy ở Night tiếp theo) Report Soldier sẽ đưa tận tay!
            ArchiveCurrentNightForMorningReport();

            // Nhắc Player quay về giường ngủ để sang đêm tiếp theo
            if (NPCInspectionManager.instance != null)
            {
                bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
                NPCInspectionManager.instance.ShowDialogue(
                    isVi ? "Sĩ Quan" : "Officer",
                    isVi ? "Hết ca trực đêm nay rồi... Về giường ngủ một giấc thôi."
                         : "Shift's over for tonight... Time to head back to bed and get some sleep.",
                    4.5f, null);
            }
        }
    }

    /// <summary>
    /// Được ReportSoldierInteractable gọi vào đầu Night 2 / Night 3 khi Player bấm [E] nhận báo cáo đêm hôm trước.
    /// </summary>
    public void ShowLastNightReportOverlay(Action onClosed = null)
    {
        LoadTotals();
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        PausePlayerForOverlay(true);

        GameObject panel = CreateFullScreenOverlay("MorningShiftReportCanvas", new Color(0.03f, 0.04f, 0.06f, 0.90f));
        GameObject card = CreateCenterCard(panel.transform, 780f, 490f, new Color(0.07f, 0.08f, 0.11f, 0.98f));

        string prevTitle = string.IsNullOrEmpty(LastNightTitle) ? "LAST NIGHT" : LastNightTitle;
        AddText(card.transform, isVi ? $"BÁO CÁO ĐÊM QUA — {prevTitle}" : $"LAST NIGHT'S REPORT — {prevTitle}", 34f, FontStyles.Bold, new Color(0.95f, 0.85f, 0.45f), 50f);

        string stats = isVi
            ? $"Người thật đã cứu đêm qua:  <b>{LastNightHumansSaved}</b>   (Tổng: {TotalHumansSaved})\n" +
              $"Đột biến đã chặn đêm qua:   <b>{LastNightMutantsBlocked}</b>   (Tổng: {TotalMutantsBlocked})\n" +
              $"Đuổi nhầm người thường:     <b>{LastNightHumansDenied}</b>\n" +
              $"Bắn nhầm người vô tội:      <b>{LastNightInnocentsKilled}</b>   (Tổng: {TotalInnocentsKilled})\n" +
              $"Đột biến lọt vào căn cứ:    <b>{LastNightBreaches}</b>   (Tổng: {TotalBreaches})"
            : $"Real Humans Saved Last Night:  <b>{LastNightHumansSaved}</b>   (Total: {TotalHumansSaved})\n" +
              $"Anomalies Stopped Last Night:  <b>{LastNightMutantsBlocked}</b>   (Total: {TotalMutantsBlocked})\n" +
              $"Citizens Wrongly Denied:       <b>{LastNightHumansDenied}</b>\n" +
              $"Innocents Shot:                <b>{LastNightInnocentsKilled}</b>   (Total: {TotalInnocentsKilled})\n" +
              $"Mutant Breaches:               <b>{LastNightBreaches}</b>   (Total: {TotalBreaches})";

        AddText(card.transform, stats, 22f, FontStyles.Normal, new Color(0.92f, 0.94f, 0.97f), 195f, TextAlignmentOptions.Left);

        string statusLine;
        Color statusColor;
        if (LastNightBreaches > 0 || LastNightInnocentsKilled > 0)
        {
            statusLine = isVi
                ? "CẢNH BÁO: Đêm qua ghi nhận đột biến xâm nhập / thương vong trong khu trú ẩn!"
                : "WARNING: Breaches or casualties were reported inside the shelter last night!";
            statusColor = new Color(0.95f, 0.35f, 0.32f);
        }
        else
        {
            statusLine = isVi
                ? "TÌNH TRẠNG KHU TRÚ ẨN: AN TOÀN — Mọi người sống sót đều bình an."
                : "SHELTER STATUS: SECURE — All survivors made it through the night safely.";
            statusColor = new Color(0.45f, 0.90f, 0.55f);
        }
        AddText(card.transform, statusLine, 20f, FontStyles.Bold, statusColor, 54f);

        GameObject btnRow = CreateButtonRow(card.transform);
        CreateActionButton(btnRow.transform, isVi ? "ĐÃ HIỂU — BẮT ĐẦU CA TRỰC" : "UNDERSTOOD — START SHIFT", 340f, 52f, new Color(0.18f, 0.48f, 0.30f), () =>
        {
            CloseOverlay();
            PausePlayerForOverlay(false);
            onClosed?.Invoke();
        });
    }

    /// <summary>
    /// Có thể gọi thử trực tiếp từ Inspector hoặc script để test nhanh Good / Bad Ending.
    /// </summary>
    [ContextMenu("Test GOOD ENDING")]
    public void DebugTestGoodEnding()
    {
        StartCoroutine(PlayEndingSequenceRoutine(true, ""));
    }

    [ContextMenu("Test BAD ENDING (Bi Nghi Dot Bien & Thu Tieu)")]
    public void DebugTestBadEnding()
    {
        StartCoroutine(PlayEndingSequenceRoutine(false, "breach_overrun"));
    }

    // ================= GIAO DIỆN BÁO CÁO CA TRỰC (CUỐI NIGHT 1 & 2) =================

    private void ShowShiftReportOverlay()
    {
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        PausePlayerForOverlay(true);

        GameObject panel = CreateFullScreenOverlay("ShiftReportCanvas", new Color(0.03f, 0.04f, 0.06f, 0.90f));
        GameObject card = CreateCenterCard(panel.transform, 760f, 480f, new Color(0.07f, 0.08f, 0.11f, 0.98f));

        string sceneTitle = SceneManager.GetActiveScene().name.ToUpperInvariant();
        AddText(card.transform, isVi ? $"BÁO CÁO CA TRỰC — {sceneTitle}" : $"SHIFT REPORT — {sceneTitle}", 34f, FontStyles.Bold, new Color(0.95f, 0.85f, 0.45f), 50f);

        string stats = isVi
            ? $"Người thật đã cứu đêm nay:  <b>{NightHumansSaved}</b>   (Tổng: {TotalHumansSaved})\n" +
              $"Đột biến đã chặn đêm nay:   <b>{NightMutantsBlocked}</b>   (Tổng: {TotalMutantsBlocked})\n" +
              $"Đuổi nhầm người thường:     <b>{NightHumansDenied}</b>\n" +
              $"Bắn nhầm người vô tội:      <b>{NightInnocentsKilled}</b>   (Tổng: {TotalInnocentsKilled})\n" +
              $"Đột biến lọt vào căn cứ:    <b>{NightBreaches}</b>   (Tổng: {TotalBreaches})"
            : $"Real Humans Saved Tonight:  <b>{NightHumansSaved}</b>   (Total: {TotalHumansSaved})\n" +
              $"Anomalies Stopped Tonight:  <b>{NightMutantsBlocked}</b>   (Total: {TotalMutantsBlocked})\n" +
              $"Citizens Wrongly Denied:    <b>{NightHumansDenied}</b>\n" +
              $"Innocents Shot:             <b>{NightInnocentsKilled}</b>   (Total: {TotalInnocentsKilled})\n" +
              $"Mutant Breaches:            <b>{NightBreaches}</b>   (Total: {TotalBreaches})";

        AddText(card.transform, stats, 22f, FontStyles.Normal, new Color(0.92f, 0.94f, 0.97f), 195f, TextAlignmentOptions.Left);

        string statusLine;
        Color statusColor;
        if (NightBreaches > 0 || NightInnocentsKilled > 0)
        {
            statusLine = isVi
                ? "CẢNH BÁO: Ghi nhận tiếng động lạ và thương vong bên trong khu trú ẩn..."
                : "WARNING: Strange noises and casualties reported inside the shelter...";
            statusColor = new Color(0.95f, 0.35f, 0.32f);
        }
        else
        {
            statusLine = isVi
                ? "TÌNH TRẠNG KHU TRÚ ẨN: AN TOÀN — Không phát hiện đột biến bên trong."
                : "SHELTER STATUS: SECURE — No anomalies detected inside.";
            statusColor = new Color(0.45f, 0.90f, 0.55f);
        }
        AddText(card.transform, statusLine, 20f, FontStyles.Bold, statusColor, 54f);

        GameObject btnRow = CreateButtonRow(card.transform);
        CreateActionButton(btnRow.transform, isVi ? "QUA ĐÊM TIẾP THEO" : "NEXT NIGHT", 250f, 52f, new Color(0.18f, 0.48f, 0.30f), () =>
        {
            CloseOverlay();
            Time.timeScale = 1f;
            if (PlayerHUDManager.instance != null) PlayerHUDManager.instance.isPaused = false;
            LevelManager.Instance.LoadNextLevel();
        });
        CreateActionButton(btnRow.transform, isVi ? "ĐÓNG BẢNG" : "CLOSE", 180f, 52f, new Color(0.25f, 0.28f, 0.34f), () =>
        {
            CloseOverlay();
            PausePlayerForOverlay(false);
        });
    }

    // ================= CHUỖI GOOD ENDING & BAD ENDING =================

    private IEnumerator PlayEndingSequenceRoutine(bool isGoodEnding, string failReasonCode)
    {
        isEndingPlaying = true;
        AutoLoadEndingAudio();

        // Kích hoạt UnityEvent nếu em có gắn Timeline / Animator tùy chỉnh
        if (isGoodEnding) onGoodEndingTriggered?.Invoke();
        else onBadEndingTriggered?.Invoke();

        // CÁCH 1: Nếu em đã tạo Scene Cutscene riêng và điền tên vào Inspector -> chuyển thẳng sang Scene Cutscene đó!
        string targetCutsceneScene = isGoodEnding ? goodEndingSceneName : badEndingSceneName;
        if (!string.IsNullOrEmpty(targetCutsceneScene) && Application.CanStreamedLevelBeLoaded(targetCutsceneScene))
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            LevelManager.Instance.LoadLevel(targetCutsceneScene);
            yield break;
        }

        PausePlayerForOverlay(true);
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;

        // 1. Fade đen toàn màn hình
        GameObject overlay = CreateFullScreenOverlay("EndingCanvas", new Color(0f, 0f, 0f, 0f));
        Image bgImg = overlay.GetComponent<Image>();

        float fadeDur = 1.2f;
        float t = 0f;
        while (t < fadeDur)
        {
            t += Time.unscaledDeltaTime;
            bgImg.color = new Color(0f, 0f, 0f, Mathf.Clamp01(t / fadeDur));
            yield return null;
        }
        bgImg.color = Color.black;

        // CÁCH 2: Nếu em kéo file VideoClip Cutscene (.mp4/.mov) vào Inspector -> phát full-screen video đó rồi mới hiện bảng tổng kết!
        VideoClip customVideo = isGoodEnding ? goodEndingVideo : badEndingVideo;
        if (customVideo != null)
        {
            yield return StartCoroutine(PlayFullScreenVideoRoutine(overlay.transform, customVideo));
            ShowFinalEndingCard(overlay.transform, isGoodEnding, failReasonCode, isVi);
            yield break;
        }

        // 2. Phát giọng Chỉ Huy + phụ đề điện ảnh ở giữa màn hình tối
        GameObject subGO = new GameObject("EndingSubtitle");
        subGO.transform.SetParent(overlay.transform, false);
        RectTransform subRT = subGO.AddComponent<RectTransform>();
        subRT.anchorMin = new Vector2(0.12f, 0.42f);
        subRT.anchorMax = new Vector2(0.88f, 0.62f);
        subRT.offsetMin = Vector2.zero;
        subRT.offsetMax = Vector2.zero;

        TextMeshProUGUI subTMP = subGO.AddComponent<TextMeshProUGUI>();
        subTMP.fontSize = 30f;
        subTMP.fontStyle = FontStyles.Italic;
        subTMP.alignment = TextAlignmentOptions.Center;
        subTMP.color = Color.white;
        subTMP.textWrappingMode = TMPro.TextWrappingModes.Normal;

        if (isGoodEnding)
        {
            subTMP.text = isVi
                ? "<b>[CHỈ HUY]</b>\n\"Sương đang tan rồi, sĩ quan. Đội giải cứu đã tiếp quản chốt và đón an toàn toàn bộ những người cậu cứu. Làm tốt lắm... Chào mừng về nhà.\""
                : "<b>[COMMANDER]</b>\n\"The fog is lifting, officer. The rescue team has secured the post and every survivor you saved. Outstanding work... Welcome home.\"";

            float waitSec = 6.5f;
            if (goodEndingVoiceClip != null)
            {
                PlayClip2D(goodEndingVoiceClip, 1.0f);
                waitSec = goodEndingVoiceClip.length + 1.0f;
            }
            yield return new WaitForSecondsRealtime(waitSec);
        }
        else
        {
            // BAD ENDING TWIST: Chỉ Huy nghi ngờ chính Player là đột biến và ra lệnh thủ tiêu ngay tại chỗ!
            subTMP.color = new Color(1f, 0.78f, 0.78f);
            subTMP.text = isVi
                ? "<b>[CHỈ HUY]</b>\n\"Bộ chỉ huy gọi đội giải cứu... Chốt gác đã bị xâm nhập. Tên sĩ quan bên trong bị nghi là sinh vật đột biến. Kích hoạt quy trình cách ly. Thủ tiêu ngay lập tức.\""
                : "<b>[COMMANDER]</b>\n\"Command to extraction squad... the post is compromised. The officer inside is suspected of being an anomaly. Execute containment protocol. Terminate on sight.\"";

            float waitSec = 7.5f;
            if (badEndingVoiceClip != null)
            {
                PlayClip2D(badEndingVoiceClip, 1.0f);
                waitSec = badEndingVoiceClip.length + 0.8f;
            }
            yield return new WaitForSecondsRealtime(waitSec);

            // Khoảng lặng rợn người trước phát súng thủ tiêu
            subTMP.text = "";
            yield return new WaitForSecondsRealtime(0.85f);

            // Chớp sáng đỏ/trắng + tiếng súng nổ thủ tiêu Player!
            if (executionGunshotClip != null)
            {
                PlayClip2D(executionGunshotClip, 1.0f);
            }
            bgImg.color = new Color(0.55f, 0.04f, 0.04f, 1f);
            yield return new WaitForSecondsRealtime(0.14f);

            float flashOut = 0.75f;
            float ft = 0f;
            while (ft < flashOut)
            {
                ft += Time.unscaledDeltaTime;
                bgImg.color = Color.Lerp(new Color(0.55f, 0.04f, 0.04f, 1f), Color.black, ft / flashOut);
                yield return null;
            }
            bgImg.color = Color.black;
            yield return new WaitForSecondsRealtime(1.0f);
        }

        Destroy(subGO);

        // 3. Hiện bảng tổng kết GOOD ENDING / BAD ENDING + nút Chơi Lại / Menu Chính
        ShowFinalEndingCard(overlay.transform, isGoodEnding, failReasonCode, isVi);
    }

    private IEnumerator PlayFullScreenVideoRoutine(Transform parent, VideoClip clip)
    {
        RenderTexture rt = new RenderTexture(1920, 1080, 0);
        GameObject videoGO = new GameObject("EndingVideoPlayer");
        videoGO.transform.SetParent(parent, false);
        RectTransform vrt = videoGO.AddComponent<RectTransform>();
        vrt.anchorMin = Vector2.zero;
        vrt.anchorMax = Vector2.one;
        vrt.offsetMin = Vector2.zero;
        vrt.offsetMax = Vector2.zero;

        RawImage raw = videoGO.AddComponent<RawImage>();
        raw.texture = rt;
        raw.color = Color.white;

        VideoPlayer vp = videoGO.AddComponent<VideoPlayer>();
        vp.clip = clip;
        vp.renderMode = VideoRenderMode.RenderTexture;
        vp.targetTexture = rt;
        vp.audioOutputMode = VideoAudioOutputMode.Direct;
        vp.isLooping = false;
        vp.Prepare();

        float prepTimeout = 5f;
        while (!vp.isPrepared && prepTimeout > 0f)
        {
            prepTimeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        // Cho Time.timeScale = 1 tạm trong lúc phát video để VideoPlayer chạy mượt
        float prevScale = Time.timeScale;
        Time.timeScale = 1f;
        vp.Play();

        yield return new WaitForSecondsRealtime(0.25f);
        while (vp.isPlaying)
        {
            yield return null;
        }

        Time.timeScale = prevScale;
        Destroy(videoGO);
        rt.Release();
        Destroy(rt);
    }

    private void ShowFinalEndingCard(Transform parent, bool isGoodEnding, string failReasonCode, bool isVi)
    {
        Color cardBg = isGoodEnding
            ? new Color(0.06f, 0.11f, 0.09f, 0.98f)
            : new Color(0.12f, 0.05f, 0.05f, 0.98f);
        GameObject card = CreateCenterCard(parent, 820f, 540f, cardBg);

        string title = isGoodEnding
            ? (isVi ? "GOOD ENDING — SƯƠNG TAN" : "GOOD ENDING — THE FOG CLEARS")
            : (isVi ? "BAD ENDING — BỊ THỦ TIÊU" : "BAD ENDING — TERMINATED");
        Color titleColor = isGoodEnding ? new Color(0.45f, 0.95f, 0.62f) : new Color(0.96f, 0.28f, 0.28f);
        AddText(card.transform, title, 40f, FontStyles.Bold, titleColor, 58f);

        string story;
        if (isGoodEnding)
        {
            story = isVi
                ? "Sau 3 đêm nghẹt thở, màn sương đã tan. Đội giải cứu của Chỉ Huy tới nơi an toàn, đưa bạn cùng toàn bộ người sống sót rời khỏi chốt biên giới."
                : "After three grueling nights, the fog finally lifts. Command's rescue team arrives safely, evacuating you and the survivors you protected.";
        }
        else
        {
            string reason = failReasonCode switch
            {
                "innocent_killed" => isVi
                    ? "Bạn đã bắn nhầm quá nhiều người dân vô tội. Đội giải cứu kết luận tâm trí bạn đã bị tha hóa — nghi ngờ bạn là Đột Biến và ra lệnh thủ tiêu ngay tại chỗ."
                    : "Too many innocent civilians were shot at your post. The extraction squad concluded you were compromised — suspected of being an Anomaly, and eliminated on sight.",
                "too_few_saved" => isVi
                    ? "Khu trú ẩn gần như trống không vì quá ít người được cứu. Đội giải cứu nghi ngờ bạn đã bị Đột Biến thay thế nên kích hoạt lệnh thủ tiêu ngay lập tức."
                    : "The shelter stood nearly empty. Suspecting you had been replaced by an Anomaly, the extraction team executed containment protocol and terminated you on sight.",
                _ => isVi
                    ? "Quá nhiều sinh vật đột biến đã lọt qua cổng khiến căn cứ thất thủ. Khi đội giải cứu tới, họ nghi ngờ chính bạn cũng đã bị biến đổi thành Đột Biến và lập tức thủ tiêu."
                    : "Too many anomalies breached the checkpoint and overran the shelter. Upon arrival, the rescue squad suspected you were an Anomaly too — and terminated you on sight."
            };
            story = reason;
        }
        AddText(card.transform, story, 21f, FontStyles.Normal, new Color(0.92f, 0.92f, 0.92f), 110f);

        string summary = isVi
            ? $"Tổng kết 3 Đêm:\n" +
              $"• Người thật đã cứu: <b>{TotalHumansSaved}</b> (Yêu cầu ≥ {minHumansSavedForGood})    • Đột biến đã chặn: <b>{TotalMutantsBlocked}</b>\n" +
              $"• Đột biến lọt vào: <b>{TotalBreaches}</b> (Tối đa {maxBreachesForGood})    • Bắn nhầm dân thường: <b>{TotalInnocentsKilled}</b> (Tối đa {maxInnocentsKilledForGood})"
            : $"3-Night Summary:\n" +
              $"• Humans Saved: <b>{TotalHumansSaved}</b> (Required ≥ {minHumansSavedForGood})    • Anomalies Stopped: <b>{TotalMutantsBlocked}</b>\n" +
              $"• Mutant Breaches: <b>{TotalBreaches}</b> (Max {maxBreachesForGood})    • Innocents Shot: <b>{TotalInnocentsKilled}</b> (Max {maxInnocentsKilledForGood})";
        AddText(card.transform, summary, 20f, FontStyles.Normal, new Color(0.82f, 0.86f, 0.90f), 115f);

        GameObject btnRow = CreateButtonRow(card.transform);
        CreateActionButton(btnRow.transform, isVi ? "CHƠI LẠI" : "PLAY AGAIN", 220f, 52f, new Color(0.20f, 0.45f, 0.30f), () =>
        {
            CloseOverlay();
            Time.timeScale = 1f;
            LevelManager.Instance.StartNewGame();
        });
        CreateActionButton(btnRow.transform, isVi ? "MENU CHÍNH" : "MAIN MENU", 220f, 52f, new Color(0.25f, 0.28f, 0.34f), () =>
        {
            CloseOverlay();
            Time.timeScale = 1f;
            LevelManager.Instance.ReturnToMainMenu();
        });
    }

    // ================= UI & AUDIO HELPERS =================

    private void PlayClip2D(AudioClip clip, float vol)
    {
        if (clip == null) return;
        if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(clip);
        }
        else if (Camera.main != null)
        {
            AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, vol);
        }
    }

    private void PausePlayerForOverlay(bool pause)
    {
        Cursor.lockState = pause ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = pause;
        Time.timeScale = pause ? 0f : 1f;

        if (PlayerHUDManager.instance != null)
        {
            PlayerHUDManager.instance.isPaused = pause;
        }
    }

    private void CloseOverlay()
    {
        if (uiCanvasRoot != null)
        {
            Destroy(uiCanvasRoot);
            uiCanvasRoot = null;
        }
        isEndingPlaying = false;
    }

    private GameObject CreateFullScreenOverlay(string name, Color bgColor)
    {
        CloseOverlay();
        PauseMenuController.EnsureEventSystem();

        uiCanvasRoot = new GameObject(name);
        Canvas canvas = uiCanvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = uiCanvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        uiCanvasRoot.AddComponent<GraphicRaycaster>();

        GameObject bgGO = new GameObject("Backdrop");
        bgGO.transform.SetParent(uiCanvasRoot.transform, false);
        RectTransform rt = bgGO.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image img = bgGO.AddComponent<Image>();
        img.color = bgColor;
        return bgGO;
    }

    private GameObject CreateCenterCard(Transform parent, float w, float h, Color color)
    {
        GameObject card = new GameObject("Card");
        card.transform.SetParent(parent, false);
        RectTransform rt = card.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        Image img = card.AddComponent<Image>();
        img.color = color;

        VerticalLayoutGroup vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(44, 44, 36, 32);
        vlg.spacing = 18f;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        return card;
    }

    private void AddText(Transform parent, string text, float fontSize, FontStyles style, Color color, float prefHeight, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        LayoutElement le = go.AddComponent<LayoutElement>();
        le.preferredHeight = prefHeight;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.textWrappingMode = TMPro.TextWrappingModes.Normal;
    }

    private GameObject CreateButtonRow(Transform parent)
    {
        GameObject row = new GameObject("ButtonsRow");
        row.transform.SetParent(parent, false);
        LayoutElement le = row.AddComponent<LayoutElement>();
        le.preferredHeight = 60f;
        HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 28f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        return row;
    }

    private void CreateActionButton(Transform parent, string label, float w, float h, Color bgColor, Action onClick)
    {
        GameObject btnGO = new GameObject("Btn_" + label);
        btnGO.transform.SetParent(parent, false);
        LayoutElement le = btnGO.AddComponent<LayoutElement>();
        le.preferredWidth = w;
        le.preferredHeight = h;

        Image img = btnGO.AddComponent<Image>();
        img.color = bgColor;
        Button btn = btnGO.AddComponent<Button>();
        btn.onClick.AddListener(() => onClick?.Invoke());

        GameObject txtGO = new GameObject("Label");
        txtGO.transform.SetParent(btnGO.transform, false);
        RectTransform rt = txtGO.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        TextMeshProUGUI tmp = txtGO.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 22f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
    }
}

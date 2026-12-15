using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Gắn trực tiếp lên GameObject "Clipboard" trong Scene (hoặc tự động gắn vào Night 2 / Night 3).
/// - In trực tiếp báo cáo ca trực đêm hôm trước lên mặt tờ giấy 3D của Clipboard.
/// - Sau khi tỉnh dậy ở Night 2 / Night 3, người chơi chỉ cần nhìn vào Clipboard và nhấn [E] để cầm lên xem báo cáo
///   (không cần Report Soldier nữa!).
/// - Nhấn [E], [Chuột phải] hoặc [ESC] để đặt Clipboard lại chỗ cũ.
/// </summary>
public class ShiftReportClipboardInteractable : Interactable
{
    public static ShiftReportClipboardInteractable Instance { get; private set; }
    public static bool IsReadingClipboard { get; private set; }

    [Header("=== CẤU HÌNH CẦM CLIPBOARD LÊN XEM ===")]
    [Tooltip("Khoảng cách từ Camera tới Clipboard khi người chơi cầm lên đọc")]
    public float inspectDistance = 0.34f;

    [Tooltip("Độ cao bù so với tâm Camera khi cầm lên đọc")]
    public float inspectHeightOffset = -0.02f;

    [Tooltip("Góc xoay bù của mặt Clipboard hướng thẳng vào Camera (chỉnh nếu mặt chữ bị úp/ngược)")]
    public Vector3 inspectRotationOffset = new Vector3(0f, 0f, 0f);

    [Tooltip("Thời gian hiệu ứng đưa Clipboard lên trước mặt và đặt lại xuống bàn")]
    public float moveDuration = 0.42f;

    [Header("=== CHỮ BÁO CÁO IN TRỰC TIẾP TRÊN MẶT GIẤY CLIPBOARD ===")]
    [Tooltip("Tự động tạo tờ giấy báo cáo (WorldSpace Canvas) áp sát lên mặt Clipboard")]
    public bool autoCreateReportText = true;

    [Tooltip("Vị trí Local của trang giấy báo cáo trên Clipboard (nằm trên mặt trước +Z của bảng)")]
    public Vector3 textLocalPosition = new Vector3(0f, -0.01f, 0.015f);

    [Tooltip("Góc xoay Local của trang giấy báo cáo (hướng mặt chữ ra phía trước +Z của Clipboard)")]
    public Vector3 textLocalEuler = new Vector3(0f, 180f, 0f);

    [Tooltip("Kích thước khung chữ (pixel Canvas WorldSpace)")]
    public Vector2 textCanvasSize = new Vector2(600f, 780f);

    [Tooltip("Tỉ lệ thu phóng Canvas trên mặt Clipboard (sẽ tự co giãn ôm sát mặt giấy của Clipboard)")]
    public float textWorldScale = 0.0012f;

    [Tooltip("Tự động đo kích thước thật của mesh Clipboard để phóng to tờ giấy báo cáo vừa khít ~88% mặt bảng")]
    public bool autoFitPaperToClipboardMesh = true;

    [Header("=== TÙY CHỌN ===")]
    [Tooltip("Chỉ cho phép xem báo cáo từ Night 2 trở đi (Night 1 chưa có báo cáo đêm trước)")]
    public bool hidePromptInNight1 = true;

    public bool HasReadReport { get; private set; }

    private bool isAnimating;
    private int lastToggleFrame = -1;
    private Transform savedParent;
    private Vector3 savedLocalPos;
    private Quaternion savedLocalRot;
    private Vector3 savedLocalScale;
    private Collider[] cachedColliders;
    private bool[] savedColliderStates;

    private TextMeshProUGUI reportTMP;
    private GameObject hintOverlayRoot;

    // Tự động gắn script này lên GameObject tên "Clipboard" ở Night 2 / Night 3 nếu người dùng chưa gắn tay
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterAutoAttach()
    {
        SceneManager.sceneLoaded -= OnAnySceneLoaded;
        SceneManager.sceneLoaded += OnAnySceneLoaded;
        TryAutoAttachToClipboard(SceneManager.GetActiveScene());
    }

    private static void OnAnySceneLoaded(Scene scene, LoadSceneMode mode)
    {
        IsReadingClipboard = false;
        TryAutoAttachToClipboard(scene);
    }

    private static void TryAutoAttachToClipboard(Scene scene)
    {
        string lower = scene.name.ToLowerInvariant();
        if (lower.Contains("menu") || lower.Contains("loading") || lower.Contains("goodend") || lower.Contains("badend"))
            return;

        if (FindAnyObjectByType<ShiftReportClipboardInteractable>(FindObjectsInactive.Include) != null)
            return;

        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name.Trim().Equals("Clipboard", System.StringComparison.OrdinalIgnoreCase))
            {
                if (all[i].GetComponent<ShiftReportClipboardInteractable>() == null)
                {
                    all[i].gameObject.AddComponent<ShiftReportClipboardInteractable>();
                    Debug.Log("[ShiftReportClipboard] Đã tự động gắn script xem báo cáo lên GameObject 'Clipboard'!");
                }
                break;
            }
        }
    }

    private void Awake()
    {
        Instance = this;
        IsReadingClipboard = false;
        EnsureCollider();
    }

    private void Start()
    {
        if (IsNight1Scene() && hidePromptInNight1)
        {
            promptMessage = "";
            return;
        }

        promptMessage = "Read Shift Report";

        if (autoCreateReportText)
        {
            EnsureReportSurface();
            RefreshReportContent();
        }

        // Sau khi tỉnh dậy ở Night 2 / Night 3 -> Player tự nhắc kiểm tra bảng báo cáo đêm qua
        if (!SaveSlotManager.IsContinueInspectionStarted())
        {
            StartCoroutine(SpeakCheckReportAfterWakeUpRoutine());
        }
    }

    private IEnumerator SpeakCheckReportAfterWakeUpRoutine()
    {
        // Chờ hiệu ứng chớp mắt tỉnh dậy kết thúc hoàn toàn
        while (WakeUpBlinkEffect.IsWakingUp)
        {
            yield return null;
        }

        yield return new WaitForSeconds(0.6f);

        if (HasReadReport || IsReadingClipboard) yield break;

        EquipmentPickup.PlayPlayerSelfLine(
            "Assets/Phu-Asset/Audio/PlayerVoice/Player_CheckReport.wav",
            "Morning already... Let me check last night's shift report on the clipboard.",
            "Sáng rồi à... Để xem bảng báo cáo ca trực đêm qua trên bàn nào."
        );
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (IsReadingClipboard)
        {
            IsReadingClipboard = false;
            SetCameraLookEnabled(true);
        }
        if (hintOverlayRoot != null) Destroy(hintOverlayRoot);
    }

    private bool IsNight1Scene()
    {
        string s = SceneManager.GetActiveScene().name.ToLowerInvariant();
        return s.Contains("night-1") || s.Contains("night 1") || s.Contains("night1");
    }

    private void EnsureCollider()
    {
        if (GetComponent<Collider>() != null || GetComponentInChildren<Collider>() != null)
            return;

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        if (rends != null && rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            box.center = transform.InverseTransformPoint(b.center);
            Vector3 lossy = transform.lossyScale;
            float sx = lossy.x != 0f ? Mathf.Abs(b.size.x / lossy.x) : 0.3f;
            float sy = lossy.y != 0f ? Mathf.Abs(b.size.y / lossy.y) : 0.05f;
            float sz = lossy.z != 0f ? Mathf.Abs(b.size.z / lossy.z) : 0.4f;
            box.size = new Vector3(Mathf.Max(sx * 1.25f, 0.25f), Mathf.Max(sy * 1.5f, 0.12f), Mathf.Max(sz * 1.25f, 0.25f));
        }
        else
        {
            box.center = Vector3.zero;
            box.size = new Vector3(0.35f, 0.15f, 0.45f);
        }
    }

    /// <summary>
    /// Tạo tờ giấy báo cáo (WorldSpace Canvas) áp trực tiếp lên mặt 3D của Clipboard.
    /// </summary>
    public void EnsureReportSurface()
    {
        Transform existing = transform.Find("ClipboardReportCanvas");
        if (existing != null)
        {
            reportTMP = existing.GetComponentInChildren<TextMeshProUGUI>(true);
            return;
        }

        GameObject canvasGO = new GameObject("ClipboardReportCanvas");
        canvasGO.transform.SetParent(transform, false);
        canvasGO.transform.localPosition = textLocalPosition;
        canvasGO.transform.localEulerAngles = textLocalEuler;

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        // Cố định độ phân giải trang giấy 300x400 để chữ cỡ 22-34 luôn to rõ, phủ đầy gần kín mặt Clipboard!
        Vector2 fixedPaperSize = new Vector2(300f, 400f);
        RectTransform canvasRT = canvasGO.GetComponent<RectTransform>();
        canvasRT.sizeDelta = fixedPaperSize;

        // Tự đo kích thước thật của Mesh Clipboard để trang giấy báo cáo luôn phủ đầy ~88% mặt bảng, chữ to rõ!
        float computedScale = textWorldScale;
        if (autoFitPaperToClipboardMesh)
        {
            MeshFilter[] mfs = GetComponentsInChildren<MeshFilter>(true);
            if (mfs != null && mfs.Length > 0)
            {
                Bounds localBounds = new Bounds(Vector3.zero, Vector3.zero);
                bool hasBounds = false;
                for (int i = 0; i < mfs.Length; i++)
                {
                    if (mfs[i] == null || mfs[i].sharedMesh == null) continue;
                    Bounds mb = mfs[i].sharedMesh.bounds;
                    Vector3 ext = mb.extents;
                    // Chuyển 8 góc để tính bounds cục bộ chính xác trên Clipboard
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 corner = transform.InverseTransformPoint(
                            mfs[i].transform.TransformPoint(mb.center + new Vector3(ext.x * sx, ext.y * sy, ext.z * sz)));
                        if (!hasBounds) { localBounds = new Bounds(corner, Vector3.zero); hasBounds = true; }
                        else localBounds.Encapsulate(corner);
                    }
                }

                if (hasBounds && localBounds.size.x > 0.01f && localBounds.size.y > 0.01f)
                {
                    float targetW = localBounds.size.x * 0.88f;
                    float targetH = localBounds.size.y * 0.82f;
                    float scaleX = targetW / fixedPaperSize.x;
                    float scaleY = targetH / fixedPaperSize.y;
                    computedScale = Mathf.Min(scaleX, scaleY);

                    // Đặt trang giấy nổi sát ngay mặt trước (+Z) của Clipboard
                    canvasGO.transform.localPosition = new Vector3(
                        localBounds.center.x,
                        localBounds.center.y - localBounds.size.y * 0.04f,
                        localBounds.max.z + Mathf.Max(0.004f, localBounds.size.z * 0.15f));
                }
            }
        }
        canvasGO.transform.localScale = Vector3.one * computedScale;

        // Nền giấy ngả vàng nhẹ giống giấy báo cáo quân sự
        Image paperBg = canvasGO.AddComponent<Image>();
        paperBg.color = new Color(0.96f, 0.93f, 0.85f, 0.98f);

        GameObject textGO = new GameObject("ReportText");
        textGO.transform.SetParent(canvasGO.transform, false);
        RectTransform textRT = textGO.AddComponent<RectTransform>();
        textRT.anchorMin = new Vector2(0.06f, 0.05f);
        textRT.anchorMax = new Vector2(0.94f, 0.93f);
        textRT.offsetMin = Vector2.zero;
        textRT.offsetMax = Vector2.zero;

        reportTMP = textGO.AddComponent<TextMeshProUGUI>();
        reportTMP.enableAutoSizing = false;
        reportTMP.fontSize = 23f;
        reportTMP.lineSpacing = 18f;
        reportTMP.color = new Color(0.05f, 0.05f, 0.07f, 1f);
        reportTMP.alignment = TextAlignmentOptions.TopLeft;
        reportTMP.textWrappingMode = TextWrappingModes.Normal;

        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null) reportTMP.font = font;
    }

    /// <summary>
    /// Cập nhật nội dung báo cáo ca trực đêm hôm trước lên mặt tờ giấy Clipboard.
    /// </summary>
    public void RefreshReportContent()
    {
        if (reportTMP == null) EnsureReportSurface();
        if (reportTMP == null) return;

        GameOutcomeManager gm = GameOutcomeManager.Instance;
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;

        string title = string.IsNullOrEmpty(gm.LastNightTitle) ? "NIGHT 1" : gm.LastNightTitle;
        int saved = gm.LastNightHumansSaved;
        int blocked = gm.LastNightMutantsBlocked;
        int denied = gm.LastNightHumansDenied;
        int killed = gm.LastNightInnocentsKilled;
        int breaches = gm.LastNightBreaches;

        string statusHex = (breaches == 0 && killed == 0) ? "#1A6B2F" : (breaches > 0 || killed > 0 ? "#A61C1C" : "#8A6200");

        if (isVi)
        {
            string status = (breaches == 0 && killed == 0)
                ? "AN TOÀN — HOÀN THÀNH TỐT"
                : (breaches > 0 ? "CẢNH BÁO — CÓ ĐỘT BIẾN LỌT VÀO" : "LƯU Ý — BẮN NHẦM DÂN THƯỜNG");

            reportTMP.text =
                $"<align=center><size=115%><b>BÁO CÁO CA TRỰC</b></size>\n<size=80%>{title}</size></align>\n" +
                $"<align=center>──────────────</align>\n" +
                $"• Người thật cứu: <b>{saved}</b>\n" +
                $"• Đột biến chặn:  <b>{blocked}</b>\n" +
                $"• Từ chối nhầm:   <b>{denied}</b>\n" +
                $"• Bắn nhầm dân:   <b>{killed}</b>\n" +
                $"• Đột biến lọt:   <b>{breaches}</b>\n" +
                $"<align=center>──────────────</align>\n" +
                $"<align=center><size=85%><color={statusHex}><b>{status}</b></color></size></align>";
        }
        else
        {
            string status = (breaches == 0 && killed == 0)
                ? "SECTOR SECURE — GOOD WORK"
                : (breaches > 0 ? "WARNING — ANOMALY BREACH" : "CAUTION — CIVILIAN CASUALTY");

            reportTMP.text =
                $"<align=center><size=115%><b>SHIFT REPORT</b></size>\n<size=80%>{title}</size></align>\n" +
                $"<align=center>──────────────</align>\n" +
                $"• Humans Saved:    <b>{saved}</b>\n" +
                $"• Mutants Stopped: <b>{blocked}</b>\n" +
                $"• Humans Denied:   <b>{denied}</b>\n" +
                $"• Innocents Shot:  <b>{killed}</b>\n" +
                $"• Mutant Breaches: <b>{breaches}</b>\n" +
                $"<align=center>──────────────</align>\n" +
                $"<align=center><size=85%><color={statusHex}><b>{status}</b></color></size></align>";
        }
    }

    public override void Interact()
    {
        if (isAnimating || IsReadingClipboard) return;
        if (IsNight1Scene() && hidePromptInNight1) return;

        lastToggleFrame = Time.frameCount;
        base.Interact();

        RefreshReportContent();
        StartCoroutine(PickUpClipboardRoutine());
    }

    private void Update()
    {
        if (!IsReadingClipboard || isAnimating || Time.frameCount == lastToggleFrame) return;

        bool closePressed = false;
        if (KeybindManager.GetKeyDown(GameAction.Interact)) closePressed = true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
            closePressed = true;
        Mouse m = Mouse.current;
        if (m != null && m.rightButton.wasPressedThisFrame)
            closePressed = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!closePressed && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)))
            closePressed = true;
#endif

        if (closePressed)
        {
            lastToggleFrame = Time.frameCount;
            StartCoroutine(PutDownClipboardRoutine());
        }
    }

    private IEnumerator PickUpClipboardRoutine()
    {
        isAnimating = true;
        IsReadingClipboard = true;
        HasReadReport = true;

        SetCameraLookEnabled(false);

        Camera cam = Camera.main;
        if (cam == null) cam = FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            isAnimating = false;
            IsReadingClipboard = false;
            SetCameraLookEnabled(true);
            yield break;
        }

        savedParent = transform.parent;
        savedLocalPos = transform.localPosition;
        savedLocalRot = transform.localRotation;
        savedLocalScale = transform.localScale;

        // Tắt toàn bộ Collider trên Clipboard lúc cầm lên để KHÔNG va chạm đẩy Player / gây giật Camera!
        SetClipboardCollidersEnabled(false);

        // Chuyển làm con trực tiếp của Camera và nội suy trong không gian cục bộ (local) để mượt 100%, tuyệt đối không giật
        transform.SetParent(cam.transform, true);
        Vector3 startLocalPos = transform.localPosition;
        Quaternion startLocalRot = transform.localRotation;

        Vector3 targetLocalPos = new Vector3(0f, inspectHeightOffset, inspectDistance);
        Quaternion targetLocalRot = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(inspectRotationOffset);

        float elapsed = 0f;
        float dur = Mathf.Max(0.1f, moveDuration);
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float s = u * u * (3f - 2f * u);

            transform.localPosition = Vector3.Lerp(startLocalPos, targetLocalPos, s);
            transform.localRotation = Quaternion.Slerp(startLocalRot, targetLocalRot, s);
            yield return null;
        }

        transform.localPosition = targetLocalPos;
        transform.localRotation = targetLocalRot;
        ShowHintOverlay(true);
        isAnimating = false;
    }

    private IEnumerator PutDownClipboardRoutine()
    {
        isAnimating = true;
        ShowHintOverlay(false);

        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;

        Vector3 targetPos = savedParent != null
            ? savedParent.TransformPoint(savedLocalPos)
            : savedLocalPos;
        Quaternion targetRot = savedParent != null
            ? savedParent.rotation * savedLocalRot
            : savedLocalRot;

        transform.SetParent(null, true);

        float elapsed = 0f;
        float dur = Mathf.Max(0.1f, moveDuration * 0.85f);
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float s = u * u * (3f - 2f * u);

            transform.position = Vector3.Lerp(startPos, targetPos, s);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, s);
            yield return null;
        }

        transform.SetParent(savedParent, false);
        transform.localPosition = savedLocalPos;
        transform.localRotation = savedLocalRot;
        transform.localScale = savedLocalScale;

        SetClipboardCollidersEnabled(true);

        IsReadingClipboard = false;
        isAnimating = false;
        SetCameraLookEnabled(true);
    }

    private void SetClipboardCollidersEnabled(bool enabled)
    {
        if (!enabled)
        {
            cachedColliders = GetComponentsInChildren<Collider>(true);
            savedColliderStates = new bool[cachedColliders.Length];
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] == null) continue;
                savedColliderStates[i] = cachedColliders[i].enabled;
                cachedColliders[i].enabled = false;
            }
        }
        else if (cachedColliders != null)
        {
            for (int i = 0; i < cachedColliders.Length; i++)
            {
                if (cachedColliders[i] != null && i < savedColliderStates.Length)
                    cachedColliders[i].enabled = savedColliderStates[i];
            }
        }
    }

    private static void SetCameraLookEnabled(bool enabled)
    {
        CinemachineInputAxisController[] ctrls = FindObjectsByType<CinemachineInputAxisController>(FindObjectsInactive.Include);
        for (int i = 0; i < ctrls.Length; i++)
        {
            if (ctrls[i] != null) ctrls[i].enabled = enabled;
        }
    }

    private void ShowHintOverlay(bool show)
    {
        if (show && hintOverlayRoot == null)
        {
            hintOverlayRoot = new GameObject("ClipboardHintCanvas");
            Canvas c = hintOverlayRoot.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 950;
            CanvasScaler cs = hintOverlayRoot.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080);

            GameObject bar = new GameObject("HintBar");
            bar.transform.SetParent(hintOverlayRoot.transform, false);
            RectTransform rt = bar.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.05f);
            rt.anchorMax = new Vector2(0.5f, 0.05f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(540f, 44f);
            Image bg = bar.AddComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.65f);

            GameObject txtGO = new GameObject("Text");
            txtGO.transform.SetParent(bar.transform, false);
            RectTransform trt = txtGO.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = txtGO.AddComponent<TextMeshProUGUI>();
            bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
            tmp.text = isVi
                ? "Nhấn [E] hoặc [Chuột phải] để đặt bảng báo cáo xuống"
                : "Press [E] or [Right Click] to put the clipboard down";
            tmp.fontSize = 20f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
        }

        if (hintOverlayRoot != null)
        {
            hintOverlayRoot.SetActive(show);
        }
    }
}

using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Người lính báo cáo (Report Soldier) cầm bảng kẹp giấy (Clipboard) 3D:
/// - In trực tiếp Báo Cáo Ca Trực đêm qua lên mặt giấy 3D của chiếc Clipboard.
/// - Khi người chơi bấm [E] vào Report Soldier: người lính đưa chiếc Clipboard 3D lại ngay trước mặt Camera cho người chơi đọc!
/// - Khi bấm [E] / Chuột Phải / [Q] để trả lại Clipboard: bảng trượt êm về lại tay người lính và tự động bắt đầu ca trực đêm mới!
/// </summary>
public class ReportSoldierInteractable : Interactable
{
    public static ReportSoldierInteractable Instance { get; private set; }
    public static bool IsInspectingClipboard { get; private set; }

    [Header("=== BẢNG CLIPBOARD 3D ===")]
    [Tooltip("Kéo GameObject chiếc Clipboard 3D vào đây (nếu là con của Report Soldier và tên chứa 'clip'/'board' sẽ tự tìm)")]
    public Transform clipboardObject;

    [Tooltip("Khoảng cách (mét) đưa Clipboard ra trước mắt Camera khi người chơi xem")]
    public float inspectDistance = 0.52f;

    [Tooltip("Độ lệch vị trí (X ngang, Y cao) so với tâm Camera khi cầm xem")]
    public Vector2 inspectScreenOffset = new Vector2(0f, -0.04f);

    [Tooltip("Góc xoay bổ sung cho Clipboard hướng mặt giấy thẳng về phía mắt Player (chỉnh nếu model Clipboard xoay ngược)")]
    public Vector3 inspectRotationOffset = new Vector3(0f, 180f, 0f);

    [Tooltip("Thời gian (giây) đưa Clipboard lên mắt / trả về tay lính")]
    public float handoverDuration = 0.45f;

    [Header("=== VỊ TRÍ CHỮ BÁO CÁO TRÊN MẶT GIẤY CLIPBOARD ===")]
    [Tooltip("Em có thể bấm dấu ⋮ -> 'Hiện Báo Cáo Mẫu Trên Clipboard Để Căn Chỉnh' rồi chỉnh trực tiếp object 'ClipboardReportCanvas' trong Scene!")]
    public Vector3 reportCanvasLocalPos = new Vector3(0f, 0f, -0.015f);
    public Vector3 reportCanvasLocalRot = Vector3.zero;
    public Vector3 reportCanvasLocalScale = new Vector3(0.00045f, 0.00045f, 0.00045f);

    [Header("=== CÀI ĐẶT BÁO CÁO ===")]
    [Tooltip("Chờ người chơi xem xong báo cáo rồi mới bắt đầu cho NPC #01 đi vào kiểm tra")]
    public bool startInspectionAfterReport = true;

    [Tooltip("Cho phép bấm [E] xem lại bảng báo cáo lần nữa sau khi đã trả lại")]
    public bool allowReopenReport = true;

    [Header("=== LỜI THOẠI NGƯỜI LÍNH ===")]
    public string soldierNameEN = "Report Soldier";
    public string soldierNameVI = "Lính Báo Cáo";
    [TextArea(1, 3)] public string greetingEN = "Morning, officer. Here's the shelter report from last night's shift.";
    [TextArea(1, 3)] public string greetingVI = "Chào sĩ quan. Đây là bảng báo cáo khu trú ẩn sau ca trực đêm qua.";

    public bool HasReceivedReport { get; private set; } = false;

    private TextMeshProUGUI clipboardReportText;
    private Transform savedClipboardParent;
    private Vector3 savedClipboardLocalPos;
    private Quaternion savedClipboardLocalRot;
    private Vector3 savedClipboardLocalScale;
    private bool hasSavedClipboardTransform = false;

    private bool isAnimating = false;
    private int lastToggleFrame = -1;
    private GameObject hintOverlayRoot;
    private TextMeshProUGUI hintOverlayText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetStaticState()
    {
        IsInspectingClipboard = false;
    }

    private void Awake()
    {
        Instance = this;
        IsInspectingClipboard = false;
        EnsureInteractCollider();
        AutoFindClipboard();

        if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact")
        {
            promptMessage = "Receive Shift Report";
        }
    }

    private void Start()
    {
        AutoFindClipboard();
        if (clipboardObject != null)
        {
            CacheClipboardOriginalTransform();
            EnsureReportTextOnClipboard();
            RefreshClipboardReportText();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            IsInspectingClipboard = false;
            SetCameraLookEnabled(true);
        }
        if (hintOverlayRoot != null) Destroy(hintOverlayRoot);
    }

    private void AutoFindClipboard()
    {
        if (clipboardObject != null) return;
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform t = children[i];
            if (t == null || t == transform) continue;
            string lower = t.name.ToLowerInvariant();
            if (lower.Contains("clip") || lower.Contains("board") || lower.Contains("report"))
            {
                clipboardObject = t;
                return;
            }
        }
    }

    private void CacheClipboardOriginalTransform()
    {
        if (hasSavedClipboardTransform || clipboardObject == null) return;
        savedClipboardParent = clipboardObject.parent;
        savedClipboardLocalPos = clipboardObject.localPosition;
        savedClipboardLocalRot = clipboardObject.localRotation;
        savedClipboardLocalScale = clipboardObject.localScale;
        hasSavedClipboardTransform = true;
    }

    private void EnsureInteractCollider()
    {
        if (GetComponent<Collider>() != null || GetComponentInChildren<Collider>() != null) return;

        CapsuleCollider cap = gameObject.AddComponent<CapsuleCollider>();
        cap.center = new Vector3(0f, 0.95f, 0f);
        cap.radius = 0.42f;
        cap.height = 1.9f;
    }

    [ContextMenu("Hiện Báo Cáo Mẫu Trên Clipboard Để Căn Chỉnh")]
    public void PreviewReportOnClipboardInEditor()
    {
        AutoFindClipboard();
        if (clipboardObject == null)
        {
            Debug.LogWarning("[ReportSoldierInteractable] Hãy kéo chiếc Clipboard 3D vào ô 'Clipboard Object' trước rồi thử lại!");
            return;
        }
        EnsureReportTextOnClipboard();
        RefreshClipboardReportText();
        Debug.Log("[ReportSoldierInteractable] Đã tạo 'ClipboardReportCanvas' trên mặt Clipboard! Em có thể chọn 'ClipboardReportCanvas' để chỉnh Move/Rotate/Scale cho nằm khít mặt giấy.");
    }

    private void EnsureReportTextOnClipboard()
    {
        if (clipboardObject == null) return;

        Transform existing = clipboardObject.Find("ClipboardReportCanvas");
        if (existing != null)
        {
            clipboardReportText = existing.GetComponentInChildren<TextMeshProUGUI>(true);
            if (clipboardReportText != null) return;
        }

        GameObject canvasGO = new GameObject("ClipboardReportCanvas");
        canvasGO.transform.SetParent(clipboardObject, false);
        canvasGO.transform.localPosition = reportCanvasLocalPos;
        canvasGO.transform.localRotation = Quaternion.Euler(reportCanvasLocalRot);
        canvasGO.transform.localScale = reportCanvasLocalScale;

        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;

        RectTransform crt = canvasGO.GetComponent<RectTransform>();
        crt.sizeDelta = new Vector2(520f, 680f);

        // Nền tờ giấy trắng ngà nhẹ (nếu model Clipboard chưa có nền giấy sáng)
        GameObject paperGO = new GameObject("PaperBackground");
        paperGO.transform.SetParent(canvasGO.transform, false);
        RectTransform prt = paperGO.AddComponent<RectTransform>();
        prt.anchorMin = Vector2.zero;
        prt.anchorMax = Vector2.one;
        prt.offsetMin = Vector2.zero;
        prt.offsetMax = Vector2.zero;
        Image paperImg = paperGO.AddComponent<Image>();
        paperImg.color = new Color(0.93f, 0.91f, 0.85f, 0.96f);

        GameObject txtGO = new GameObject("ReportText");
        txtGO.transform.SetParent(paperGO.transform, false);
        RectTransform trt = txtGO.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(34f, 34f);
        trt.offsetMax = new Vector2(-34f, -34f);

        clipboardReportText = txtGO.AddComponent<TextMeshProUGUI>();
        clipboardReportText.fontSize = 25f;
        clipboardReportText.lineSpacing = 12f;
        clipboardReportText.color = new Color(0.10f, 0.11f, 0.13f, 1f);
        clipboardReportText.alignment = TextAlignmentOptions.TopLeft;
        clipboardReportText.textWrappingMode = TMPro.TextWrappingModes.Normal;
    }

    public void RefreshClipboardReportText()
    {
        if (clipboardReportText == null) return;

        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        GameOutcomeManager om = Application.isPlaying ? GameOutcomeManager.Instance : null;

        string prevTitle = (om != null && !string.IsNullOrEmpty(om.LastNightTitle)) ? om.LastNightTitle : "NIGHT 1";
        int saved = om != null ? om.LastNightHumansSaved : 5;
        int totalSaved = om != null ? om.TotalHumansSaved : 5;
        int blocked = om != null ? om.LastNightMutantsBlocked : 6;
        int totalBlocked = om != null ? om.TotalMutantsBlocked : 6;
        int denied = om != null ? om.LastNightHumansDenied : 1;
        int killed = om != null ? om.LastNightInnocentsKilled : 0;
        int breaches = om != null ? om.LastNightBreaches : 0;

        bool hasDanger = (breaches > 0 || killed > 0);
        string statusHex = hasDanger ? "#B81D1D" : "#1B6B35";

        if (isVi)
        {
            string status = hasDanger
                ? "CẢNH BÁO: PHÁT HIỆN XÂM NHẬP / THƯƠNG VONG TRONG KHU TRÚ ẨN!"
                : "TRẠNG THÁI: KHU TRÚ ẨN AN TOÀN";
            clipboardReportText.text =
                $"<align=center><size=30><b>BÁO CÁO CA TRỰC</b></size>\n" +
                $"<size=22><color=#444444>CHỐT BIÊN GIỚI — {prevTitle}</color></size></align>\n" +
                $"──────────────────────────\n" +
                $"• Người thật đã cứu:   <b>{saved}</b>  (Tổng: {totalSaved})\n" +
                $"• Đột biến đã chặn:    <b>{blocked}</b>  (Tổng: {totalBlocked})\n" +
                $"• Đuổi nhầm người:     <b>{denied}</b>\n" +
                $"• Bắn nhầm dân thường: <b>{killed}</b>\n" +
                $"• Đột biến lọt vào:    <b>{breaches}</b>\n" +
                $"──────────────────────────\n" +
                $"<align=center><color={statusHex}><b>{status}</b></color></align>";
        }
        else
        {
            string status = hasDanger
                ? "WARNING: BREACHES / CASUALTIES REPORTED INSIDE SHELTER!"
                : "STATUS: SHELTER SECURE";
            clipboardReportText.text =
                $"<align=center><size=30><b>SHIFT REPORT</b></size>\n" +
                $"<size=22><color=#444444>BORDER POST — {prevTitle}</color></size></align>\n" +
                $"──────────────────────────\n" +
                $"• Humans Saved:        <b>{saved}</b>  (Total: {totalSaved})\n" +
                $"• Anomalies Stopped:   <b>{blocked}</b>  (Total: {totalBlocked})\n" +
                $"• Wrongly Denied:      <b>{denied}</b>\n" +
                $"• Innocents Shot:      <b>{killed}</b>\n" +
                $"• Mutant Breaches:     <b>{breaches}</b>\n" +
                $"──────────────────────────\n" +
                $"<align=center><color={statusHex}><b>{status}</b></color></align>";
        }
    }

    public override void Interact()
    {
        if (isAnimating || IsInspectingClipboard) return;
        if (HasReceivedReport && !allowReopenReport) return;

        lastToggleFrame = Time.frameCount;
        base.Interact();

        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
        if (NPCInspectionManager.instance != null)
        {
            NPCInspectionManager.instance.ShowDialogue(
                isVi ? soldierNameVI : soldierNameEN,
                isVi ? greetingVI : greetingEN,
                3.5f, null);
        }

        // Nếu chưa gán Clipboard 3D -> fallback mở bảng UI 2D để không bị lỗi
        if (clipboardObject == null)
        {
            GameOutcomeManager.Instance.ShowLastNightReportOverlay(CompleteReportRead);
            return;
        }

        StartCoroutine(HandClipboardToPlayerRoutine());
    }

    private void Update()
    {
        if (!IsInspectingClipboard || isAnimating || Time.frameCount == lastToggleFrame) return;

        bool closePressed = KeybindManager.GetKeyDown(GameAction.Interact);
#if ENABLE_INPUT_SYSTEM
        if (!closePressed && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            closePressed = true;
        if (!closePressed && Keyboard.current != null && (Keyboard.current.qKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
            closePressed = true;
#endif
        if (closePressed)
        {
            lastToggleFrame = Time.frameCount;
            StartCoroutine(ReturnClipboardToSoldierRoutine());
        }
    }

    private IEnumerator HandClipboardToPlayerRoutine()
    {
        isAnimating = true;
        IsInspectingClipboard = true;
        SetCameraLookEnabled(false);

        CacheClipboardOriginalTransform();
        EnsureReportTextOnClipboard();
        RefreshClipboardReportText();

        Camera cam = Camera.main;
        if (cam == null)
        {
            isAnimating = false;
            IsInspectingClipboard = false;
            SetCameraLookEnabled(true);
            yield break;
        }

        Vector3 startPos = clipboardObject.position;
        Quaternion startRot = clipboardObject.rotation;

        Vector3 targetPos = cam.transform.position
                          + cam.transform.forward * inspectDistance
                          + cam.transform.right * inspectScreenOffset.x
                          + cam.transform.up * inspectScreenOffset.y;
        Quaternion targetRot = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up) * Quaternion.Euler(inspectRotationOffset);

        clipboardObject.SetParent(null, true);

        float elapsed = 0f;
        float dur = Mathf.Max(0.1f, handoverDuration);
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float s = u * u * (3f - 2f * u);
            clipboardObject.position = Vector3.Lerp(startPos, targetPos, s);
            clipboardObject.rotation = Quaternion.Slerp(startRot, targetRot, s);
            yield return null;
        }

        clipboardObject.position = targetPos;
        clipboardObject.rotation = targetRot;
        clipboardObject.SetParent(cam.transform, true);

        ShowHintOverlay(true);
        isAnimating = false;
    }

    private IEnumerator ReturnClipboardToSoldierRoutine()
    {
        isAnimating = true;
        ShowHintOverlay(false);

        Vector3 startPos = clipboardObject.position;
        Quaternion startRot = clipboardObject.rotation;

        Vector3 targetPos = savedClipboardParent != null
            ? savedClipboardParent.TransformPoint(savedClipboardLocalPos)
            : savedClipboardLocalPos;
        Quaternion targetRot = savedClipboardParent != null
            ? savedClipboardParent.rotation * savedClipboardLocalRot
            : savedClipboardLocalRot;

        clipboardObject.SetParent(null, true);

        float elapsed = 0f;
        float dur = Mathf.Max(0.1f, handoverDuration * 0.85f);
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            float s = u * u * (3f - 2f * u);
            clipboardObject.position = Vector3.Lerp(startPos, targetPos, s);
            clipboardObject.rotation = Quaternion.Slerp(startRot, targetRot, s);
            yield return null;
        }

        clipboardObject.SetParent(savedClipboardParent, false);
        clipboardObject.localPosition = savedClipboardLocalPos;
        clipboardObject.localRotation = savedClipboardLocalRot;
        clipboardObject.localScale = savedClipboardLocalScale;

        IsInspectingClipboard = false;
        isAnimating = false;
        SetCameraLookEnabled(true);

        CompleteReportRead();
    }

    private void CompleteReportRead()
    {
        bool firstTime = !HasReceivedReport;
        HasReceivedReport = true;

        if (!allowReopenReport)
        {
            promptMessage = "";
        }

        if (firstTime && startInspectionAfterReport &&
            NPCInspectionManager.instance != null && !NPCInspectionManager.instance.isInspectionActive)
        {
            // Chỉ vào ca kiểm tra NPC ngay nếu người chơi ĐÃ lấy đủ Súng + Đèn pin + Đạn;
            // nếu chưa lấy đủ thì NPCInspectionManager sẽ tự chờ đến khi lấy đủ 3 món!
            if (NPCInspectionManager.instance.AreAllNightPrepRequirementsMet())
            {
                NPCInspectionManager.instance.StartGateInspection();
            }
            else
            {
                Debug.Log("[ReportSoldierInteractable] Đã xem báo cáo sáng -> Đang chờ người chơi lấy đủ Súng + Đèn pin + Đạn trước khi gọi NPC!");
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
            c.sortingOrder = 130;
            CanvasScaler s = hintOverlayRoot.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920f, 1080f);

            GameObject txtGO = new GameObject("HintText");
            txtGO.transform.SetParent(hintOverlayRoot.transform, false);
            RectTransform rt = txtGO.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 44f);
            rt.sizeDelta = new Vector2(760f, 52f);

            hintOverlayText = txtGO.AddComponent<TextMeshProUGUI>();
            hintOverlayText.fontSize = 24f;
            hintOverlayText.fontStyle = FontStyles.Bold;
            hintOverlayText.alignment = TextAlignmentOptions.Center;
            hintOverlayText.color = Color.white;
        }

        if (hintOverlayRoot != null)
        {
            if (show && hintOverlayText != null)
            {
                string key = KeybindManager.GetKeyDisplayName(GameAction.Interact);
                bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
                hintOverlayText.text = isVi
                    ? $"[{key}] hoặc [Chuột Phải] Trả Lại Bảng Báo Cáo"
                    : $"[{key}] or [Right Click] Hand Back Clipboard";
            }
            hintOverlayRoot.SetActive(show);
        }
    }
}

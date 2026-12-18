using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Cuốn Sổ Hướng Dẫn Kiểm Tra (Border Checkpoint Field Manual):
/// - Gắn lên bất kỳ model Cuốn Sổ 3D nào trên bàn bốt gác (hoặc gắn lên GameObject rỗng -> tự tạo cuốn sổ bìa cứng 3D mẫu).
/// - Khi người chơi nhìn vào và bấm [E]: Mở cuốn sổ 2 trang trình bày rõ các tiêu chuẩn BÌNH THƯỜNG vs BẤT THƯỜNG
///   (Nhiệt độ, Phóng xạ, Nhịp tim ECG, Giấy tờ, Camera CCTV, Dáng vẻ) — KHÔNG tiết lộ các trường hợp đột biến đặc biệt!
/// - Hỗ trợ song ngữ Tiếng Anh / Tiếng Việt tự động theo LocalizationManager.
/// </summary>
public class InspectionManualBookInteractable : Interactable
{
    public static bool IsReadingManual { get; private set; }
    public static int LastCloseFrame { get; private set; } = -1;

    [Header("=== CẤU HÌNH CUỐN SỔ ===")]
    [Tooltip("Nếu gắn lên GameObject rỗng chưa có mesh 3D -> tự tạo mô hình cuốn sổ quân sự 3D trên bàn")]
    public bool autoCreateBookVisualIfEmpty = true;

    [Tooltip("Âm thanh lật trang sách khi mở/đóng (tùy chọn)")]
    public AudioClip pageFlipSound;

    private GameObject manualCanvasRoot;
    private TextMeshProUGUI leftPageTitleTMP;
    private TextMeshProUGUI leftPageBodyTMP;
    private TextMeshProUGUI rightPageTitleTMP;
    private TextMeshProUGUI rightPageBodyTMP;
    private TextMeshProUGUI footerHintTMP;
    private TextMeshProUGUI closeBtnTMP;

    private int lastToggleFrame = -1;
    private AudioSource localAudio;

    private void Reset()
    {
        promptMessage = "Read Inspection Manual";
        if (autoCreateBookVisualIfEmpty && GetComponentInChildren<Renderer>(true) == null)
        {
            CreateSimple3DBookVisual();
        }
        EnsureCollider();
    }

    private void Awake()
    {
        IsReadingManual = false;

        if (autoCreateBookVisualIfEmpty && GetComponentInChildren<Renderer>(true) == null)
        {
            CreateSimple3DBookVisual();
        }

        EnsureCollider();

        localAudio = GetComponent<AudioSource>();
        if (localAudio == null)
        {
            localAudio = gameObject.AddComponent<AudioSource>();
            localAudio.playOnAwake = false;
            localAudio.spatialBlend = 0.5f;
        }
    }

    private void Start()
    {
        if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact")
        {
            promptMessage = "Read Inspection Manual";
        }
    }

    private void OnDestroy()
    {
        if (IsReadingManual)
        {
            IsReadingManual = false;
            SetCameraLookEnabled(true);
        }
        if (manualCanvasRoot != null)
        {
            Destroy(manualCanvasRoot);
        }
    }

    private void EnsureCollider()
    {
        if (GetComponent<Collider>() != null || GetComponentInChildren<Collider>() != null) return;

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        if (rends != null && rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            box.center = transform.InverseTransformPoint(b.center);
            Vector3 lossy = transform.lossyScale;
            float sx = lossy.x != 0f ? Mathf.Abs(b.size.x / lossy.x) : 0.25f;
            float sy = lossy.y != 0f ? Mathf.Abs(b.size.y / lossy.y) : 0.06f;
            float sz = lossy.z != 0f ? Mathf.Abs(b.size.z / lossy.z) : 0.32f;
            box.size = new Vector3(Mathf.Max(sx * 1.25f, 0.22f), Mathf.Max(sy * 1.5f, 0.08f), Mathf.Max(sz * 1.25f, 0.28f));
        }
        else
        {
            box.center = Vector3.zero;
            box.size = new Vector3(0.24f, 0.06f, 0.32f);
        }
    }

    [ContextMenu("Tạo Model Cuốn Sổ 3D Mẫu")]
    public void CreateSimple3DBookVisual()
    {
        if (transform.Find("BookCover") != null) return;

        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        // Bìa sách xanh rêu quân sự
        GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cover.name = "BookCover";
        cover.transform.SetParent(transform, false);
        cover.transform.localPosition = Vector3.zero;
        cover.transform.localScale = new Vector3(0.22f, 0.032f, 0.30f);
        Collider cCol = cover.GetComponent<Collider>();
        if (cCol != null)
        {
            if (Application.isPlaying) Destroy(cCol);
            else DestroyImmediate(cCol);
        }
        MeshRenderer coverMR = cover.GetComponent<MeshRenderer>();
        if (coverMR != null)
        {
            Material m = null;
#if UNITY_EDITOR
            m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Phu-Asset/Materials/ManualBook_Cover.mat");
#endif
            if (m == null && urpLit != null)
            {
                m = new Material(urpLit);
                m.SetColor("_BaseColor", new Color(0.14f, 0.21f, 0.14f, 1f));
                m.color = new Color(0.14f, 0.21f, 0.14f, 1f);
            }
            if (m != null) coverMR.sharedMaterial = m;
        }

        // Ruột giấy ngả vàng nhô nhẹ ở cạnh
        GameObject pages = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pages.name = "BookPages";
        pages.transform.SetParent(transform, false);
        pages.transform.localPosition = new Vector3(0.005f, 0f, 0f);
        pages.transform.localScale = new Vector3(0.212f, 0.024f, 0.286f);
        Collider pCol = pages.GetComponent<Collider>();
        if (pCol != null)
        {
            if (Application.isPlaying) Destroy(pCol);
            else DestroyImmediate(pCol);
        }
        MeshRenderer pagesMR = pages.GetComponent<MeshRenderer>();
        if (pagesMR != null)
        {
            Material m = null;
#if UNITY_EDITOR
            m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Phu-Asset/Materials/ManualBook_Pages.mat");
#endif
            if (m == null && urpLit != null)
            {
                m = new Material(urpLit);
                m.SetColor("_BaseColor", new Color(0.89f, 0.85f, 0.73f, 1f));
                m.color = new Color(0.89f, 0.85f, 0.73f, 1f);
            }
            if (m != null) pagesMR.sharedMaterial = m;
        }

        // Chữ tiêu đề trên bìa sách
        GameObject titleGO = new GameObject("BookCoverTitle");
        titleGO.transform.SetParent(transform, false);
        titleGO.transform.localPosition = new Vector3(0f, 0.017f, 0f);
        titleGO.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
        titleGO.transform.localScale = Vector3.one * 0.012f;
        TextMeshPro tmp = titleGO.AddComponent<TextMeshPro>();
        tmp.text = "BORDER\nMANUAL";
        tmp.fontSize = 18f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.86f, 0.76f, 0.42f, 1f);
    }

    public override void Interact()
    {
        if (IsReadingManual) return;

        lastToggleFrame = Time.frameCount;
        base.Interact();
        OpenManual();
    }

    private void Update()
    {
        if (!IsReadingManual || Time.frameCount == lastToggleFrame) return;

        bool closePressed = false;
        if (KeybindManager.GetKeyDown(GameAction.Interact)) closePressed = true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
            closePressed = true;
        Mouse m = Mouse.current;
        if (m != null && m.rightButton.wasPressedThisFrame)
            closePressed = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!closePressed && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetMouseButtonDown(1)))
            closePressed = true;
#endif

        if (closePressed)
        {
            lastToggleFrame = Time.frameCount;
            CloseManual();
        }
    }

    public void OpenManual()
    {
        PauseMenuController.EnsureEventSystem();

        if (manualCanvasRoot == null)
        {
            BuildManualUI();
        }

        RefreshManualText();
        manualCanvasRoot.SetActive(true);
        IsReadingManual = true;

        SetCameraLookEnabled(false);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pageFlipSound != null && localAudio != null)
        {
            localAudio.PlayOneShot(pageFlipSound, 0.85f);
        }
    }

    public void CloseManual()
    {
        if (manualCanvasRoot != null)
        {
            manualCanvasRoot.SetActive(false);
        }

        IsReadingManual = false;
        LastCloseFrame = Time.frameCount;
        SetCameraLookEnabled(true);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (pageFlipSound != null && localAudio != null)
        {
            localAudio.PlayOneShot(pageFlipSound, 0.7f);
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

    private void BuildManualUI()
    {
        manualCanvasRoot = new GameObject("InspectionManualCanvas");
        Canvas canvas = manualCanvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 960;

        CanvasScaler scaler = manualCanvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        manualCanvasRoot.AddComponent<GraphicRaycaster>();

        // Lớp nền tối mờ phía sau cuốn sổ
        GameObject backdrop = new GameObject("Backdrop");
        backdrop.transform.SetParent(manualCanvasRoot.transform, false);
        RectTransform bdRT = backdrop.AddComponent<RectTransform>();
        bdRT.anchorMin = Vector2.zero;
        bdRT.anchorMax = Vector2.one;
        bdRT.offsetMin = Vector2.zero;
        bdRT.offsetMax = Vector2.zero;
        Image bdImg = backdrop.AddComponent<Image>();
        bdImg.color = new Color(0f, 0f, 0f, 0.72f);

        // Bìa da cuốn sổ mở 2 trang ở giữa màn hình
        GameObject bookFrame = new GameObject("OpenBookCover");
        bookFrame.transform.SetParent(manualCanvasRoot.transform, false);
        RectTransform bookRT = bookFrame.AddComponent<RectTransform>();
        bookRT.anchorMin = new Vector2(0.5f, 0.5f);
        bookRT.anchorMax = new Vector2(0.5f, 0.5f);
        bookRT.pivot = new Vector2(0.5f, 0.5f);
        bookRT.sizeDelta = new Vector2(1380f, 840f);
        Image bookImg = bookFrame.AddComponent<Image>();
        bookImg.color = new Color(0.16f, 0.13f, 0.09f, 1f);

        // Gáy sách tối ở giữa
        GameObject spine = new GameObject("BookSpine");
        spine.transform.SetParent(bookFrame.transform, false);
        RectTransform spineRT = spine.AddComponent<RectTransform>();
        spineRT.anchorMin = new Vector2(0.492f, 0.02f);
        spineRT.anchorMax = new Vector2(0.508f, 0.98f);
        spineRT.offsetMin = Vector2.zero;
        spineRT.offsetMax = Vector2.zero;
        Image spineImg = spine.AddComponent<Image>();
        spineImg.color = new Color(0.08f, 0.06f, 0.04f, 0.95f);

        // Trang TRÁI (BÌNH THƯỜNG - SAFE)
        CreatePage(bookFrame.transform, "LeftPage",
            new Vector2(0.02f, 0.03f), new Vector2(0.492f, 0.97f),
            new Color(0.94f, 0.91f, 0.82f, 1f),
            new Color(0.10f, 0.45f, 0.22f, 1f),
            out leftPageTitleTMP, out leftPageBodyTMP);

        // Trang PHẢI (BẤT THƯỜNG - ABNORMAL)
        CreatePage(bookFrame.transform, "RightPage",
            new Vector2(0.508f, 0.03f), new Vector2(0.98f, 0.97f),
            new Color(0.94f, 0.90f, 0.81f, 1f),
            new Color(0.68f, 0.12f, 0.12f, 1f),
            out rightPageTitleTMP, out rightPageBodyTMP);

        // Nút X ĐÓNG ở góc trên phải bìa sách
        GameObject closeBtnGO = new GameObject("CloseButton");
        closeBtnGO.transform.SetParent(bookFrame.transform, false);
        RectTransform closeRT = closeBtnGO.AddComponent<RectTransform>();
        closeRT.anchorMin = new Vector2(1f, 1f);
        closeRT.anchorMax = new Vector2(1f, 1f);
        closeRT.pivot = new Vector2(1f, 1f);
        closeRT.anchoredPosition = new Vector2(-14f, -14f);
        closeRT.sizeDelta = new Vector2(52f, 52f);
        Image closeImg = closeBtnGO.AddComponent<Image>();
        closeImg.color = new Color(0.62f, 0.16f, 0.16f, 0.96f);
        Button closeBtn = closeBtnGO.AddComponent<Button>();
        closeBtn.targetGraphic = closeImg;
        closeBtn.onClick.AddListener(CloseManual);
        closeBtnGO.transform.SetAsLastSibling();

        GameObject closeTxtGO = new GameObject("Label");
        closeTxtGO.transform.SetParent(closeBtnGO.transform, false);
        RectTransform ctRT = closeTxtGO.AddComponent<RectTransform>();
        ctRT.anchorMin = Vector2.zero;
        ctRT.anchorMax = Vector2.one;
        ctRT.offsetMin = Vector2.zero;
        ctRT.offsetMax = Vector2.zero;
        closeBtnTMP = closeTxtGO.AddComponent<TextMeshProUGUI>();
        closeBtnTMP.text = "X";
        closeBtnTMP.fontSize = 28f;
        closeBtnTMP.fontStyle = FontStyles.Bold;
        closeBtnTMP.alignment = TextAlignmentOptions.Center;
        closeBtnTMP.color = Color.white;
        closeBtnTMP.raycastTarget = false;

        // Dòng hướng dẫn đóng sổ ở dưới cùng màn hình
        GameObject footerGO = new GameObject("FooterHint");
        footerGO.transform.SetParent(manualCanvasRoot.transform, false);
        RectTransform fRT = footerGO.AddComponent<RectTransform>();
        fRT.anchorMin = new Vector2(0.5f, 0.04f);
        fRT.anchorMax = new Vector2(0.5f, 0.04f);
        fRT.pivot = new Vector2(0.5f, 0.5f);
        fRT.sizeDelta = new Vector2(720f, 42f);
        footerHintTMP = footerGO.AddComponent<TextMeshProUGUI>();
        footerHintTMP.fontSize = 22f;
        footerHintTMP.alignment = TextAlignmentOptions.Center;
        footerHintTMP.color = new Color(0.92f, 0.92f, 0.92f, 0.92f);
    }

    private void CreatePage(
        Transform parent,
        string pageName,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Color paperColor,
        Color headerColor,
        out TextMeshProUGUI titleTMP,
        out TextMeshProUGUI bodyTMP)
    {
        GameObject page = new GameObject(pageName);
        page.transform.SetParent(parent, false);
        RectTransform pRT = page.AddComponent<RectTransform>();
        pRT.anchorMin = anchorMin;
        pRT.anchorMax = anchorMax;
        pRT.offsetMin = Vector2.zero;
        pRT.offsetMax = Vector2.zero;
        Image pImg = page.AddComponent<Image>();
        pImg.color = paperColor;

        // Tiêu đề đầu trang
        GameObject titleGO = new GameObject("Title");
        titleGO.transform.SetParent(page.transform, false);
        RectTransform tRT = titleGO.AddComponent<RectTransform>();
        tRT.anchorMin = new Vector2(0.06f, 0.86f);
        tRT.anchorMax = new Vector2(0.94f, 0.96f);
        tRT.offsetMin = Vector2.zero;
        tRT.offsetMax = Vector2.zero;
        titleTMP = titleGO.AddComponent<TextMeshProUGUI>();
        titleTMP.fontSize = 30f;
        titleTMP.fontStyle = FontStyles.Bold;
        titleTMP.alignment = TextAlignmentOptions.Center;
        titleTMP.color = headerColor;

        // Đường gạch chân tiêu đề
        GameObject divider = new GameObject("Divider");
        divider.transform.SetParent(page.transform, false);
        RectTransform dRT = divider.AddComponent<RectTransform>();
        dRT.anchorMin = new Vector2(0.08f, 0.845f);
        dRT.anchorMax = new Vector2(0.92f, 0.852f);
        dRT.offsetMin = Vector2.zero;
        dRT.offsetMax = Vector2.zero;
        Image dImg = divider.AddComponent<Image>();
        dImg.color = new Color(headerColor.r, headerColor.g, headerColor.b, 0.55f);

        // Nội dung chi tiết trang
        GameObject bodyGO = new GameObject("Body");
        bodyGO.transform.SetParent(page.transform, false);
        RectTransform bRT = bodyGO.AddComponent<RectTransform>();
        bRT.anchorMin = new Vector2(0.07f, 0.05f);
        bRT.anchorMax = new Vector2(0.93f, 0.82f);
        bRT.offsetMin = Vector2.zero;
        bRT.offsetMax = Vector2.zero;
        bodyTMP = bodyGO.AddComponent<TextMeshProUGUI>();
        bodyTMP.fontSize = 22f;
        bodyTMP.lineSpacing = 8f;
        bodyTMP.alignment = TextAlignmentOptions.TopLeft;
        bodyTMP.color = new Color(0.11f, 0.11f, 0.13f, 1f);
        bodyTMP.textWrappingMode = TextWrappingModes.Normal;
    }

    private void RefreshManualText()
    {
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;

        if (isVi)
        {
            leftPageTitleTMP.text = "TIÊU CHUẨN BÌNH THƯỜNG\n<size=20>(AN TOÀN — CHO QUA)</size>";
            leftPageBodyTMP.text =
                "<b>1. Thân Nhiệt (Temperature)</b>\n" +
                "• Ngưỡng an toàn: <color=#146B2E><b>35.5°C – 38.2°C</b></color>\n" +
                "• Người khỏe mạnh thường ở mức 36.3°C – 37.2°C, đèn xanh.\n\n" +
                "<b>2. Mức Phóng Xạ (Radiation)</b>\n" +
                "• Ngưỡng an toàn: <color=#146B2E><b>≤ 1.00 mSv</b></color>\n" +
                "• Người sạch phóng xạ thường chỉ 0.05 – 0.35 mSv, đèn xanh.\n\n" +
                "<b>3. Nhịp Tim (HeartBeat / ECG)</b>\n" +
                "• Ngưỡng an toàn: <color=#146B2E><b>50 – 115 BPM</b></color>\n" +
                "• Sóng ECG đều nhịp, người thường 64 – 90 BPM.\n\n" +
                "<b>4. Giấy Tờ & Ngoại Hình</b>\n" +
                "• Ảnh CCCD & giấy xác nhận khớp mặt, dáng đứng tự nhiên.\n" +
                "• Soi qua màn hình Camera CCTV không thấy dấu hiệu dị thường.";

            rightPageTitleTMP.text = "DẤU HIỆU BẤT THƯỜNG\n<size=20>(ĐỘT BIẾN — XỬ BẮN)</size>";
            rightPageBodyTMP.text =
                "<b>1. Thân Nhiệt Bất Thường</b>\n" +
                "• <color=#A61919><b>Dưới 35.5°C</b></color> (lạnh như xác chết) hoặc <color=#A61919><b>trên 38.2°C</b></color> (sốt cực cao), thanh đo báo ĐỎ.\n\n" +
                "<b>2. Nhiễm Phóng Xạ Nặng</b>\n" +
                "• <color=#A61919><b>Trên 1.00 mSv</b></color> — thanh Geiger giật mạnh và chuyển ĐỎ.\n\n" +
                "<b>3. Nhịp Tim Bất Thường</b>\n" +
                "• <color=#A61919><b>Dưới 50 BPM</b></color> (gần như ngừng đập) hoặc <color=#A61919><b>trên 115 BPM</b></color> (đập loạn xạ), sóng ECG báo ĐỎ.\n\n" +
                "<b>4. Camera CCTV & Hành Vi</b>\n" +
                "• Luôn kiểm tra qua Camera CCTV — nhiều dị thể chỉ lộ hình dạng thật trên màn hình camera.\n" +
                "• Quan sát kỹ tư thế, tay chân, cổ và lời nói bất thường.\n\n" +
                "<i><color=#553311>* Lưu ý: Không phải mọi dị thể đều báo lỗi trên cả 3 máy đo. Hãy luôn kết hợp mắt nhìn, tai nghe và camera!</color></i>";

            closeBtnTMP.text = "X";
            footerHintTMP.text = "Nhấn [ESC] hoặc bấm nút [X] để đóng sổ hướng dẫn";
        }
        else
        {
            leftPageTitleTMP.text = "NORMAL CRITERIA\n<size=20>(SAFE — APPROVE)</size>";
            leftPageBodyTMP.text =
                "<b>1. Body Temperature</b>\n" +
                "• Safe range: <color=#146B2E><b>35.5°C – 38.2°C</b></color>\n" +
                "• Healthy humans read 36.3°C – 37.2°C (Green bar).\n\n" +
                "<b>2. Radiation Level</b>\n" +
                "• Safe range: <color=#146B2E><b>≤ 1.00 mSv</b></color>\n" +
                "• Clean civilians read 0.05 – 0.35 mSv (Green bar).\n\n" +
                "<b>3. Heart Rate (ECG)</b>\n" +
                "• Safe range: <color=#146B2E><b>50 – 115 BPM</b></color>\n" +
                "• Steady green ECG rhythm (typically 64 – 90 BPM).\n\n" +
                "<b>4. Documents & Appearance</b>\n" +
                "• ID Card & Surrender Confirm match the person.\n" +
                "• Natural posture and clean view on the CCTV monitor.";

            rightPageTitleTMP.text = "ABNORMAL SIGNS\n<size=20>(ANOMALY — EXECUTE)</size>";
            rightPageBodyTMP.text =
                "<b>1. Abnormal Temperature</b>\n" +
                "• <color=#A61919><b>Below 35.5°C</b></color> (corpse-cold) or <color=#A61919><b>above 38.2°C</b></color> (extreme fever) — Red alert.\n\n" +
                "<b>2. High Radiation</b>\n" +
                "• <color=#A61919><b>Above 1.00 mSv</b></color> — Red Geiger spike on the screen.\n\n" +
                "<b>3. Abnormal Heart Rate</b>\n" +
                "• <color=#A61919><b>Below 50 BPM</b></color> (near flatline) or <color=#A61919><b>above 115 BPM</b></color> (erratic) — Red ECG.\n\n" +
                "<b>4. CCTV Monitor & Behavior</b>\n" +
                "• Always check the CCTV feed — some anomalies only reveal themselves through the security camera.\n" +
                "• Watch closely for unnatural posture, limbs, or erratic speech.\n\n" +
                "<i><color=#553311>* Field Note: Not every anomaly triggers all sensors. Always trust your eyes, ears, and CCTV!</color></i>";

            closeBtnTMP.text = "X";
            footerHintTMP.text = "Press [ESC] or click [X] to close the manual";
        }
    }
}

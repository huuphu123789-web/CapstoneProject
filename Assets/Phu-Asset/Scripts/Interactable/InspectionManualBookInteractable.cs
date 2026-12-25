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
    private RawImage leftPageRawImage;
    private RawImage rightPageRawImage;
    private Texture2D[] manualPageTexturesVi;
    private Texture2D[] manualPageTexturesEn;
    private TextMeshProUGUI leftPageTitleTMP;
    private TextMeshProUGUI leftPageBodyTMP;
    private TextMeshProUGUI rightPageTitleTMP;
    private TextMeshProUGUI rightPageBodyTMP;
    private TextMeshProUGUI footerHintTMP;
    private TextMeshProUGUI closeBtnTMP;
    private Button prevPageBtn;
    private Button nextPageBtn;
    private TextMeshProUGUI prevPageBtnTMP;
    private TextMeshProUGUI nextPageBtnTMP;
    private TextMeshProUGUI pageNumberTMP;

    private int currentSpread = 0;
    private const int TotalSpreads = 3; // 6 trang hình ảnh minh họa (1-2: Sinh trắc học, 3-4: Mẫu giấy thật, 5-6: Nhận diện giả 3 cấp độ)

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
        bool prevPagePressed = false;
        bool nextPagePressed = false;

        if (KeybindManager.GetKeyDown(GameAction.Interact)) closePressed = true;
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)
                closePressed = true;
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
                prevPagePressed = true;
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
                nextPagePressed = true;
        }
        Mouse m = Mouse.current;
        if (m != null && m.rightButton.wasPressedThisFrame)
            closePressed = true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (!closePressed && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetMouseButtonDown(1)))
            closePressed = true;
        if (!prevPagePressed && (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)))
            prevPagePressed = true;
        if (!nextPagePressed && (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)))
            nextPagePressed = true;
#endif

        if (prevPagePressed)
        {
            PreviousSpread();
            return;
        }
        if (nextPagePressed)
        {
            NextSpread();
            return;
        }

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

        currentSpread = 0;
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

    public void PreviousSpread()
    {
        if (currentSpread <= 0) return;
        currentSpread--;
        RefreshManualText();
        if (pageFlipSound != null && localAudio != null)
            localAudio.PlayOneShot(pageFlipSound, 0.75f);
    }

    public void NextSpread()
    {
        if (currentSpread >= TotalSpreads - 1) return;
        currentSpread++;
        RefreshManualText();
        if (pageFlipSound != null && localAudio != null)
            localAudio.PlayOneShot(pageFlipSound, 0.75f);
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

        // Bìa da cuốn sổ mở FULL MÀN HÌNH để chữ và ảnh mẫu to rõ tối đa
        GameObject bookFrame = new GameObject("OpenBookCover");
        bookFrame.transform.SetParent(manualCanvasRoot.transform, false);
        RectTransform bookRT = bookFrame.AddComponent<RectTransform>();
        bookRT.anchorMin = new Vector2(0.008f, 0.01f);
        bookRT.anchorMax = new Vector2(0.992f, 0.99f);
        bookRT.offsetMin = Vector2.zero;
        bookRT.offsetMax = Vector2.zero;
        Image bookImg = bookFrame.AddComponent<Image>();
        bookImg.color = new Color(0.14f, 0.11f, 0.08f, 1f);

        // Gáy sách tối mỏng ở giữa
        GameObject spine = new GameObject("BookSpine");
        spine.transform.SetParent(bookFrame.transform, false);
        RectTransform spineRT = spine.AddComponent<RectTransform>();
        spineRT.anchorMin = new Vector2(0.497f, 0.058f);
        spineRT.anchorMax = new Vector2(0.503f, 0.992f);
        spineRT.offsetMin = Vector2.zero;
        spineRT.offsetMax = Vector2.zero;
        Image spineImg = spine.AddComponent<Image>();
        spineImg.color = new Color(0.08f, 0.06f, 0.04f, 0.95f);

        // Nạp đủ 2 bộ 6 trang hình ảnh minh họa (Tiếng Việt: Page_1..6, Tiếng Anh: Page_EN_1..6)
        manualPageTexturesVi = new Texture2D[6];
        manualPageTexturesEn = new Texture2D[6];
        for (int i = 0; i < 6; i++)
        {
            manualPageTexturesVi[i] = Resources.Load<Texture2D>($"ManualBook/Page_{i + 1}");
            manualPageTexturesEn[i] = Resources.Load<Texture2D>($"ManualBook/Page_EN_{i + 1}");
        }

        // Trang TRÁI (tràn gần full nửa trái màn hình)
        leftPageRawImage = CreateImagePage(bookFrame.transform, "LeftPageImage",
            new Vector2(0.006f, 0.060f), new Vector2(0.497f, 0.992f));

        // Trang PHẢI (tràn gần full nửa phải màn hình)
        rightPageRawImage = CreateImagePage(bookFrame.transform, "RightPageImage",
            new Vector2(0.503f, 0.060f), new Vector2(0.994f, 0.992f));

        // Giữ dự phòng Text Page nếu vì lý do nào đó chưa có ảnh Resources
        if (manualPageTexturesVi[0] == null && manualPageTexturesEn[0] == null)
        {
            leftPageRawImage.gameObject.SetActive(false);
            rightPageRawImage.gameObject.SetActive(false);
            CreatePage(bookFrame.transform, "LeftPage",
                new Vector2(0.008f, 0.065f), new Vector2(0.495f, 0.985f),
                new Color(0.94f, 0.91f, 0.82f, 1f),
                new Color(0.10f, 0.45f, 0.22f, 1f),
                out leftPageTitleTMP, out leftPageBodyTMP);

            CreatePage(bookFrame.transform, "RightPage",
                new Vector2(0.505f, 0.065f), new Vector2(0.992f, 0.985f),
                new Color(0.94f, 0.90f, 0.81f, 1f),
                new Color(0.68f, 0.12f, 0.12f, 1f),
                out rightPageTitleTMP, out rightPageBodyTMP);
        }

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

        // Thanh lật trang ở cạnh dưới bìa sách (Trang trước | Số trang | Trang sau)
        prevPageBtn = CreateNavButton(bookFrame.transform, "PrevPageButton",
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 8f),
            out prevPageBtnTMP);
        prevPageBtn.onClick.AddListener(PreviousSpread);

        nextPageBtn = CreateNavButton(bookFrame.transform, "NextPageButton",
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 8f),
            out nextPageBtnTMP);
        nextPageBtn.onClick.AddListener(NextSpread);

        GameObject pageNumGO = new GameObject("PageNumber");
        pageNumGO.transform.SetParent(bookFrame.transform, false);
        RectTransform pnRT = pageNumGO.AddComponent<RectTransform>();
        pnRT.anchorMin = new Vector2(0.5f, 0f);
        pnRT.anchorMax = new Vector2(0.5f, 0f);
        pnRT.pivot = new Vector2(0.5f, 0f);
        pnRT.anchoredPosition = new Vector2(0f, 24f);
        pnRT.sizeDelta = new Vector2(280f, 30f);
        pageNumberTMP = pageNumGO.AddComponent<TextMeshProUGUI>();
        pageNumberTMP.fontSize = 22f;
        pageNumberTMP.fontStyle = FontStyles.Bold;
        pageNumberTMP.alignment = TextAlignmentOptions.Center;
        pageNumberTMP.color = new Color(0.96f, 0.90f, 0.72f, 1f);
        pageNumberTMP.raycastTarget = false;

        // Dòng hướng dẫn nhỏ gọn nằm ngay dưới số trang trong thanh đáy
        GameObject footerGO = new GameObject("FooterHint");
        footerGO.transform.SetParent(bookFrame.transform, false);
        RectTransform fRT = footerGO.AddComponent<RectTransform>();
        fRT.anchorMin = new Vector2(0.5f, 0f);
        fRT.anchorMax = new Vector2(0.5f, 0f);
        fRT.pivot = new Vector2(0.5f, 0f);
        fRT.anchoredPosition = new Vector2(0f, 2f);
        fRT.sizeDelta = new Vector2(900f, 24f);
        footerHintTMP = footerGO.AddComponent<TextMeshProUGUI>();
        footerHintTMP.fontSize = 16f;
        footerHintTMP.alignment = TextAlignmentOptions.Center;
        footerHintTMP.color = new Color(0.85f, 0.82f, 0.74f, 0.88f);
        footerHintTMP.raycastTarget = false;
    }

    private RawImage CreateImagePage(Transform parent, string pageName, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject page = new GameObject(pageName);
        page.transform.SetParent(parent, false);
        RectTransform rt = page.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        RawImage raw = page.AddComponent<RawImage>();
        raw.color = Color.white;
        raw.raycastTarget = false;
        return raw;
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
        bRT.anchorMin = new Vector2(0.07f, 0.11f);
        bRT.anchorMax = new Vector2(0.93f, 0.82f);
        bRT.offsetMin = Vector2.zero;
        bRT.offsetMax = Vector2.zero;
        bodyTMP = bodyGO.AddComponent<TextMeshProUGUI>();
        bodyTMP.fontSize = 20.5f;
        bodyTMP.lineSpacing = 6f;
        bodyTMP.alignment = TextAlignmentOptions.TopLeft;
        bodyTMP.color = new Color(0.11f, 0.11f, 0.13f, 1f);
        bodyTMP.textWrappingMode = TextWrappingModes.Normal;
    }

    private Button CreateNavButton(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, out TextMeshProUGUI labelTMP)
    {
        GameObject btnGO = new GameObject(name);
        btnGO.transform.SetParent(parent, false);
        RectTransform rt = btnGO.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(210f, 44f);

        Image img = btnGO.AddComponent<Image>();
        img.color = new Color(0.24f, 0.19f, 0.13f, 0.95f);
        Button btn = btnGO.AddComponent<Button>();
        btn.targetGraphic = img;

        GameObject txtGO = new GameObject("Label");
        txtGO.transform.SetParent(btnGO.transform, false);
        RectTransform trt = txtGO.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;
        labelTMP = txtGO.AddComponent<TextMeshProUGUI>();
        labelTMP.fontSize = 19f;
        labelTMP.fontStyle = FontStyles.Bold;
        labelTMP.alignment = TextAlignmentOptions.Center;
        labelTMP.color = new Color(0.96f, 0.90f, 0.72f, 1f);
        labelTMP.raycastTarget = false;
        return btn;
    }

    private void RefreshManualText()
    {
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;

        if (prevPageBtn != null)
        {
            prevPageBtn.interactable = (currentSpread > 0);
            prevPageBtn.gameObject.SetActive(currentSpread > 0);
        }
        if (nextPageBtn != null)
        {
            nextPageBtn.interactable = (currentSpread < TotalSpreads - 1);
            nextPageBtn.gameObject.SetActive(currentSpread < TotalSpreads - 1);
        }

        int leftIdx = currentSpread * 2;
        int rightIdx = leftIdx + 1;
        Texture2D[] activeSet = isVi ? manualPageTexturesVi : manualPageTexturesEn;
        if (activeSet == null || leftIdx >= activeSet.Length || activeSet[leftIdx] == null)
        {
            activeSet = manualPageTexturesVi;
        }
        bool hasImages = activeSet != null && leftIdx < activeSet.Length && activeSet[leftIdx] != null;

        if (hasImages)
        {
            if (leftPageRawImage != null)
            {
                leftPageRawImage.gameObject.SetActive(true);
                leftPageRawImage.texture = activeSet[leftIdx];
            }
            if (rightPageRawImage != null && rightIdx < activeSet.Length)
            {
                rightPageRawImage.gameObject.SetActive(true);
                rightPageRawImage.texture = activeSet[rightIdx];
            }
        }

        if (prevPageBtnTMP != null) prevPageBtnTMP.text = isVi ? "◀ TRANG TRƯỚC" : "◀ PREV PAGE";
        if (nextPageBtnTMP != null) nextPageBtnTMP.text = isVi ? "TRANG SAU ▶" : "NEXT PAGE ▶";
        if (pageNumberTMP != null)
        {
            int p1 = leftIdx + 1;
            int p2 = rightIdx + 1;
            pageNumberTMP.text = isVi ? $"Trang {p1}–{p2} / 6" : $"Pages {p1}–{p2} / 6";
        }
        if (closeBtnTMP != null) closeBtnTMP.text = "X";
        if (footerHintTMP != null)
        {
            footerHintTMP.text = isVi
                ? "Nhấn [A / D] hoặc [◀ / ▶] để lật trang  |  [ESC] hoặc [X] để đóng sổ"
                : "Press [A / D] or [◀ / ▶] to flip pages  |  [ESC] or [X] to close";
        }

        if (hasImages || leftPageTitleTMP == null || rightPageTitleTMP == null) return;

        if (isVi)
        {
            if (prevPageBtnTMP != null) prevPageBtnTMP.text = "◀ TRANG TRƯỚC";
            if (nextPageBtnTMP != null) nextPageBtnTMP.text = "TRANG SAU ▶";
            if (pageNumberTMP != null) pageNumberTMP.text = currentSpread == 0 ? "Trang 1–2 / 4" : "Trang 3–4 / 4";
            closeBtnTMP.text = "X";
            footerHintTMP.text = "Nhấn [A / D] hoặc [◀ / ▶] để lật trang  |  [ESC] hoặc [X] để đóng sổ";

            if (currentSpread == 0)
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
                    "• CCQN & Giấy Xác Nhận Đầu Hàng hợp lệ (xem <b>Trang 3–4</b>).\n" +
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
                    "<i><color=#553311>* Bấm [TRANG SAU ▶] để xem quy chuẩn soi giấy tờ thật / giả!</color></i>";
            }
            else
            {
                leftPageTitleTMP.text = "MẪU GIẤY TỜ CHUẨN\n<size=20>(CCQN & GIẤY ĐẦU HÀNG)</size>";
                leftPageBodyTMP.text =
                    "<b>1. Quốc Kỳ Liên Bang Vạn Thành</b>\n" +
                    "• Chuẩn: Nền <color=#1C3D6E><b>xanh đậm</b></color> – sọc ngang <color=#997510><b>vàng</b></color> – ngôi sao trắng <b>6 cánh</b> ở giữa.\n\n" +
                    "<b>2. Giấy Căn Cước Quân Nhân (CCQN)</b>\n" +
                    "• Ảnh 3×4 phải có <b>dấu giáp lai tròn xanh</b> đè góc dưới-phải.\n" +
                    "• Ô <b>Vân tay</b> góc dưới-trái phải có vân rõ ràng.\n" +
                    "• Đủ con dấu tròn xanh <i>ĐÃ XÁC NHẬN</i> & dấu vuông <i>SỔ QUÂN TỊCH</i>.\n\n" +
                    "<b>3. Giấy Xác Nhận Đầu Hàng</b>\n" +
                    "• Phải khớp 100% <b>Họ tên, Số hiệu, Cấp bậc, Đơn vị</b> với CCQN.\n" +
                    "• <b>Ngày cấp Đầu hàng</b> phải <b>SAU</b> ngày cấp CCQN.\n" +
                    "• Bên phải phải có <b>con dấu tròn ĐỎ</b> CH Nhân Dân Hồng Lĩnh, tên Đại tướng <color=#146B2E><b>Nguyễn Hồng Phúc</b></color> và dấu khung đỏ <b>ĐÃ ĐĂNG KÝ</b>.";

                rightPageTitleTMP.text = "DẤU HIỆU GIẤY TỜ GIẢ\n<size=20>(3 CẤP ĐỘ — XỬ BẮN)</size>";
                rightPageBodyTMP.text =
                    "<b>Cấp 1 — Lệch đối chiếu 2 tờ giấy:</b>\n" +
                    "• <color=#A61919><b>Lệch Số hiệu</b></color> (đảo số), sai <b>Cấp bậc / Đơn vị</b> giữa 2 tờ.\n" +
                    "• <b>Ngày cấp vô lý</b> (Đầu hàng cấp trước cả CCQN) hoặc sai chữ ký.\n\n" +
                    "<b>Cấp 2 — Giả con dấu & quốc kỳ:</b>\n" +
                    "• <color=#A61919><b>Thiếu dấu giáp lai</b></color> trên ảnh 3×4 hoặc <b>trống ô Vân tay</b>.\n" +
                    "• Thiếu dấu khung đỏ <b>ĐÃ ĐĂNG KÝ</b> hoặc sai tên Chỉ huy (vd: <i>Nguyễn Hoàng Phúc</i>).\n" +
                    "• <b>Sai Quốc kỳ</b> (đổi màu sọc / sao 5 cánh) hoặc dấu đỏ bị in màu đen.\n\n" +
                    "<b>Cấp 3 — Đột biến ngụy trang:</b>\n" +
                    "• Ảnh 3×4 rợn người (mắt đen đặc, cười méo), <b>vết ố máu</b>, dấu đỏ in ngược.\n" +
                    "• Dòng chữ cuối giấy bị đổi thành câu đe dọa hoặc <b>trùng Số hiệu / Sê-ri</b> với người đã đi qua trước đó!";
            }
        }
        else
        {
            if (prevPageBtnTMP != null) prevPageBtnTMP.text = "◀ PREV PAGE";
            if (nextPageBtnTMP != null) nextPageBtnTMP.text = "NEXT PAGE ▶";
            if (pageNumberTMP != null) pageNumberTMP.text = currentSpread == 0 ? "Pages 1–2 / 4" : "Pages 3–4 / 4";
            closeBtnTMP.text = "X";
            footerHintTMP.text = "Press [A / D] or [◀ / ▶] to flip pages  |  [ESC] or [X] to close";

            if (currentSpread == 0)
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
                    "• Military ID & Surrender Confirm match standards (see <b>Pages 3–4</b>).\n" +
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
                    "<i><color=#553311>* Click [NEXT PAGE ▶] for the Document Forgery Checklist!</color></i>";
            }
            else
            {
                leftPageTitleTMP.text = "OFFICIAL DOCUMENTS\n<size=20>(MILITARY ID & SURRENDER)</size>";
                leftPageBodyTMP.text =
                    "<b>1. Van Thanh Federation Flag</b>\n" +
                    "• Standard: <color=#1C3D6E><b>Navy blue</b></color> field, <color=#997510><b>gold</b></color> center stripe, white <b>6-pointed star</b>.\n\n" +
                    "<b>2. Military ID Card (CCQN)</b>\n" +
                    "• 3×4 Photo MUST have the <b>blue overlap seal</b> on its bottom-right corner.\n" +
                    "• <b>Fingerprint box</b> on bottom-left must show a clear print.\n" +
                    "• Includes blue round <i>VERIFIED</i> seal & rectangular registry stamp.\n\n" +
                    "<b>3. Surrender Confirmation</b>\n" +
                    "• <b>Name, ID Code, Rank, and Unit</b> must match the ID Card 100%.\n" +
                    "• <b>Surrender date</b> must be <b>AFTER</b> the ID Card issue date.\n" +
                    "• Right side must have the <b>RED round seal</b>, General <color=#146B2E><b>Nguyễn Hồng Phúc</b></color>, and red <b>ĐÃ ĐĂNG KÝ</b> stamp.";

                rightPageTitleTMP.text = "FORGERY SIGNS\n<size=20>(3 TIERS — EXECUTE)</size>";
                rightPageBodyTMP.text =
                    "<b>Tier 1 — Cross-Check Mismatches:</b>\n" +
                    "• <color=#A61919><b>Mismatched ID Code</b></color> (swapped digits) or mismatched <b>Rank / Unit</b>.\n" +
                    "• <b>Impossible dates</b> (Surrender dated before ID Card) or misspelled signature.\n\n" +
                    "<b>Tier 2 — Forged Seals & Flag:</b>\n" +
                    "• <color=#A61919><b>Missing photo overlap seal</b></color> or <b>blank Fingerprint box</b>.\n" +
                    "• Missing red <b>ĐÃ ĐĂNG KÝ</b> stamp or wrong General name (e.g. <i>Nguyễn Hoàng Phúc</i>).\n" +
                    "• <b>Altered Flag</b> (wrong stripe color / 5-pointed star) or black instead of red seal.\n\n" +
                    "<b>Tier 3 — Horror / Anomaly Disguise:</b>\n" +
                    "• Disturbing 3×4 photo (hollow black eyes, unnatural grin), <b>blood stains</b>, upside-down red seal.\n" +
                    "• Threatening hidden text at the bottom or <b>duplicate ID / Serial</b> stolen from an earlier soldier!";
            }
        }
    }
}

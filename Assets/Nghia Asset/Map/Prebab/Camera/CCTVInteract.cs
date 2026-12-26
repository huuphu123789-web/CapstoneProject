using System;
using System.Collections.Generic;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Tương tác với nút Camera trên Secure Control Panel (kế thừa Interactable để nhìn vào bấm [E]).
/// Hỗ trợ cả 2 chế độ:
/// - Chế độ chuyển góc nhìn trực tiếp sang CCTV Camera (khi cctvCamera không dùng RenderTexture hoặc cctvPanel trống/gắn nhầm MainCamera).
/// - Chế độ bật UI Panel có gắn RenderTexture (khi cctvPanel là UI Panel thực sự).
/// </summary>
public class CCTVInteract : Interactable
{
    [Header("CCTV UI (Tùy chọn - Để trống nếu chuyển thẳng sang CCTV Camera)")]
    public GameObject cctvPanel;

    [Header("CCTV Camera")]
    public Camera cctvCamera;

    [Header("Tùy chọn")]
    [Tooltip("Khóa di chuyển và xoay góc nhìn nhân vật trong lúc đang xem màn hình CCTV")]
    public bool lockMovementWhileViewing = true;
    [Tooltip("Tên Layer chỉ nhìn thấy khi soi qua CCTV Camera (mắt thường MainCamera sẽ không thấy)")]
    public string anomalyLayerName = "Anomaly";

    private bool playerInside = false;

    public static bool IsViewingCCTV => cctvActive;

    // Trạng thái static để luôn đồng bộ dù công tắc On/Off có bị SetActive(false)
    private static bool cctvActive = false;
    private static int lastToggleFrame = -1;
    private static CCTVInteract activeOwner;
    private static Camera activeCctvCamera;
    private static GameObject activeCctvPanel;
    private static float savedCameraDepth = 0f;

    // Runner luôn bật (active) để xử lý phím thoát [E] / [Q] / Chuột Phải ngay cả khi object nút "Off" bị ẩn
    private static CCTVSessionRunner sessionRunner;
    private static GameObject overlayRoot;
    private static TextMeshProUGUI overlayTimeText;
    private static TextMeshProUGUI overlayHintText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetStaticState()
    {
        cctvActive = false;
        lastToggleFrame = -1;
        activeOwner = null;
        activeCctvCamera = null;
        activeCctvPanel = null;
        sessionRunner = null;
        overlayRoot = null;
        overlayTimeText = null;
        overlayHintText = null;
    }

    private void Awake()
    {
        if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact")
        {
            promptMessage = "Check Camera";
        }
    }

    private void Start()
    {
        // Nếu CCTV đang được bật (ví dụ object "On" vừa được SetActive(true) lần đầu khi người chơi bấm nút) -> KHÔNG reset tắt đi!
        if (cctvActive) return;

        if (cctvCamera == null)
        {
            cctvCamera = FindCCTVCameraInScene();
        }

        // BẢO VỆ: Nếu cctvPanel bị kéo nhầm MainCamera (có component Camera) -> KHÔNG BAO GIỜ tắt MainCamera!
        if (IsValidUIPanel(cctvPanel))
        {
            cctvPanel.SetActive(false);
        }

        if (cctvCamera != null)
        {
            // Tự tắt AudioListener thừa trên CCTV Camera để tránh cảnh báo "There are 2 audio listeners in the scene"
            AudioListener extraListener = cctvCamera.GetComponent<AudioListener>();
            if (extraListener != null)
            {
                extraListener.enabled = false;
                Destroy(extraListener);
            }

            // Tối ưu GPU: KHÔNG để CCTV Camera render toàn cảnh 3D 60 FPS liên tục khi chưa bật CCTV
            cctvCamera.enabled = false;
        }

        // Ẩn Layer "Anomaly" khỏi MainCamera (mắt thường) và chỉ cho CCTV Camera nhìn thấy
        ConfigureAnomalyLayerVisibility(cctvCamera, anomalyLayerName);

        ApplySwitchVisuals(false);
    }

    private void OnDestroy()
    {
        if (cctvActive && activeOwner == this)
        {
            CloseActiveCCTV();
        }
    }

    /// <summary>
    /// Được PlayerInteract gọi khi người chơi nhìn vào nút Camera và bấm phím Tương Tác ([E]).
    /// </summary>
    public override void Interact()
    {
        if (Time.frameCount == lastToggleFrame) return;
        base.Interact();
        SetCCTVState(!cctvActive);
    }

    private float idlePreviewTimer = 0f;

    private void Update()
    {
        // Giữ tương thích ngược nếu có trigger zone riêng
        if (!cctvActive && playerInside && IsInteractKeyDown() && Time.frameCount != lastToggleFrame)
        {
            SetCCTVState(true);
        }

        // Nếu CCTV dùng RenderTexture và đang không bật toàn màn hình -> chỉ render preview 10 FPS khi Player đứng gần (<= 7m)
        if (!cctvActive && cctvCamera != null && cctvCamera.targetTexture != null)
        {
            idlePreviewTimer += Time.deltaTime;
            if (idlePreviewTimer >= 0.10f)
            {
                idlePreviewTimer = 0f;
                Camera mainCam = Camera.main;
                if (mainCam != null && (mainCam.transform.position - transform.position).sqrMagnitude <= 49f)
                {
                    cctvCamera.Render();
                }
            }
        }
    }

    public static void CloseActiveCCTV()
    {
        if (!cctvActive) return;

        if (activeOwner != null)
        {
            activeOwner.SetCCTVState(false);
            return;
        }

        // Fallback an toàn nếu activeOwner đã bị hủy
        lastToggleFrame = Time.frameCount;
        cctvActive = false;
        if (activeCctvPanel != null) activeCctvPanel.SetActive(false);
        if (activeCctvCamera != null)
        {
            activeCctvCamera.depth = savedCameraDepth;
            if (activeCctvCamera.targetTexture == null) activeCctvCamera.enabled = false;
        }
        ShowOverlayHUD(false);
        RestorePlayerControls();
    }

    private void SetCCTVState(bool active)
    {
        lastToggleFrame = Time.frameCount;

        if (cctvCamera == null)
        {
            cctvCamera = FindCCTVCameraInScene();
        }

        if (active)
        {
            activeOwner = this;
            activeCctvCamera = cctvCamera;
            activeCctvPanel = IsValidUIPanel(cctvPanel) ? cctvPanel : null;
        }

        Camera cam = activeCctvCamera != null ? activeCctvCamera : cctvCamera;
        GameObject uiPanel = activeCctvPanel != null ? activeCctvPanel : (IsValidUIPanel(cctvPanel) ? cctvPanel : null);

        if (cam == null && uiPanel == null)
        {
            Debug.LogWarning("[CCTVInteract] Không tìm thấy CCTV Camera hoặc CCTV UI Panel để bật!");
            return;
        }

        cctvActive = active;

        // Đảm bảo Layer "Anomaly" luôn ẩn ở mắt thường và luôn hiện rõ trên CCTV Camera
        ConfigureAnomalyLayerVisibility(cam, anomalyLayerName);

        if (uiPanel != null)
        {
            // Chế độ 1: Có UI Panel riêng (RenderTexture)
            uiPanel.SetActive(active);
            if (cam != null) cam.enabled = true;
        }
        else if (cam != null)
        {
            // Chế độ 2: Chuyển góc nhìn trực tiếp sang CCTV Camera (an toàn, không tắt MainCamera)
            if (active)
            {
                savedCameraDepth = cam.depth;
                cam.depth = 10f;
                cam.enabled = true;
                ShowOverlayHUD(true);
            }
            else
            {
                cam.depth = savedCameraDepth;
                cam.enabled = false;
                ShowOverlayHUD(false);
            }
        }

        // Khóa / mở khóa xoay camera (PlayerController, PlayerBodyRotator và PlayerInteract tự kiểm tra IsViewingCCTV nên không bao giờ bị kẹt tắt!)
        if (active)
        {
            EnsureSessionRunner();
            if (lockMovementWhileViewing)
            {
                SetCameraLookEnabled(false);
            }
        }
        else
        {
            SetCameraLookEnabled(true);
            activeOwner = null;
        }

        ApplySwitchVisuals(active);
    }

    private static void ConfigureAnomalyLayerVisibility(Camera cctvCam, string layerName)
    {
        if (string.IsNullOrEmpty(layerName)) layerName = "Anomaly";
        int anomalyLayer = LayerMask.NameToLayer(layerName);
        if (anomalyLayer < 0) return;

        int anomalyBit = 1 << anomalyLayer;

        Camera[] allCams = FindObjectsByType<Camera>(FindObjectsInactive.Include);
        for (int i = 0; i < allCams.Length; i++)
        {
            Camera c = allCams[i];
            if (c == null) continue;

            bool isCctv = (c == cctvCam) ||
                          c.CompareTag("CCTV Camera") ||
                          c.name.ToLowerInvariant().Contains("cctv");

            if (isCctv)
            {
                // CCTV Camera nhìn thấy rõ Layer Anomaly
                c.cullingMask |= anomalyBit;
            }
            else
            {
                // Mắt thường (MainCamera và các camera khác) KHÔNG nhìn thấy Layer Anomaly
                c.cullingMask &= ~anomalyBit;
            }
        }
    }

    private static void SetCameraLookEnabled(bool enabled)
    {
        CinemachineInputAxisController[] controllers = FindObjectsByType<CinemachineInputAxisController>(FindObjectsInactive.Include);
        for (int i = 0; i < controllers.Length; i++)
        {
            if (controllers[i] != null)
            {
                controllers[i].enabled = enabled;
            }
        }
    }

    private static void RestorePlayerControls()
    {
        SetCameraLookEnabled(true);
    }

    private static void EnsureSessionRunner()
    {
        if (sessionRunner != null) return;
        GameObject runnerGO = new GameObject("CCTV_SessionRunner");
        sessionRunner = runnerGO.AddComponent<CCTVSessionRunner>();
    }

    private bool IsValidUIPanel(GameObject obj)
    {
        if (obj == null) return false;
        if (obj.GetComponent<Camera>() != null) return false;
        if (obj.CompareTag("MainCamera")) return false;
        return true;
    }

    private Camera FindCCTVCameraInScene()
    {
        Camera[] cams = FindObjectsByType<Camera>(FindObjectsInactive.Include);
        for (int i = 0; i < cams.Length; i++)
        {
            Camera c = cams[i];
            if (c == null || c.CompareTag("MainCamera")) continue;
            string n = c.name.ToLowerInvariant();
            if (n.Contains("cctv") || n.Contains("security"))
            {
                return c;
            }
        }
        return null;
    }

    internal static bool IsInteractKeyDown()
    {
        if (KeybindManager.GetKeyDown(GameAction.Interact)) return true;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) return true;
#endif
        return false;
    }

    internal static bool IsExitCCTVKeyDown()
    {
        if (IsInteractKeyDown()) return true;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) return true;
        if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) return true;
#endif
        return false;
    }

    internal static void TickActiveOverlay()
    {
        if (overlayRoot != null && overlayRoot.activeSelf && overlayTimeText != null)
        {
            overlayTimeText.text = $"REC ● CAM 01  |  {DateTime.Now:HH:mm:ss}";
        }
    }

    public static bool CanToggleThisFrame()
    {
        return Time.frameCount != lastToggleFrame;
    }

    private void ApplySwitchVisuals(bool on)
    {
        Transform toggleRoot = transform.parent;
        if (toggleRoot == null) return;

        Transform onTf = toggleRoot.Find("On");
        Transform offTf = toggleRoot.Find("Off");
        if (onTf != null && offTf != null)
        {
            onTf.gameObject.SetActive(on);
            offTf.gameObject.SetActive(!on);
        }

        // Tìm đèn báo LightGreenOnOff anh em cùng nút CheckCamera
        Transform buttonGroup = toggleRoot.parent;
        if (buttonGroup != null)
        {
            for (int i = 0; i < buttonGroup.childCount; i++)
            {
                Transform sibling = buttonGroup.GetChild(i);
                if (sibling == toggleRoot) continue;
                if (!sibling.name.ToLowerInvariant().Contains("light")) continue;

                Transform lOn = sibling.Find("On");
                Transform lOff = sibling.Find("Off");
                if (lOn != null) lOn.gameObject.SetActive(on);
                if (lOff != null) lOff.gameObject.SetActive(!on);
                break;
            }
        }
    }

    private static void ShowOverlayHUD(bool show)
    {
        if (show && overlayRoot == null)
        {
            BuildOverlayHUD();
        }

        if (overlayRoot != null)
        {
            if (show && overlayHintText != null)
            {
                string key = KeybindManager.GetKeyDisplayName(GameAction.Interact);
                bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
                overlayHintText.text = isVi
                    ? $"[{key}] hoặc [Chuột Phải] Thoát Camera"
                    : $"[{key}] or [Right Click] Exit Camera";
            }
            overlayRoot.SetActive(show);
        }
    }

    private static void BuildOverlayHUD()
    {
        GameObject canvasGO = new GameObject("CCTV_OverlayCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;

        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject recGO = new GameObject("RecLabel");
        recGO.transform.SetParent(canvasGO.transform, false);
        RectTransform recRT = recGO.AddComponent<RectTransform>();
        recRT.anchorMin = new Vector2(0f, 1f);
        recRT.anchorMax = new Vector2(0f, 1f);
        recRT.pivot = new Vector2(0f, 1f);
        recRT.anchoredPosition = new Vector2(44f, -36f);
        recRT.sizeDelta = new Vector2(620f, 54f);

        overlayTimeText = recGO.AddComponent<TextMeshProUGUI>();
        overlayTimeText.text = "REC ● CAM 01";
        overlayTimeText.fontSize = 28f;
        overlayTimeText.fontStyle = FontStyles.Bold;
        overlayTimeText.color = new Color(0.95f, 0.25f, 0.25f, 0.95f);
        overlayTimeText.alignment = TextAlignmentOptions.Left;

        GameObject hintGO = new GameObject("ExitHint");
        hintGO.transform.SetParent(canvasGO.transform, false);
        RectTransform hintRT = hintGO.AddComponent<RectTransform>();
        hintRT.anchorMin = new Vector2(0.5f, 0f);
        hintRT.anchorMax = new Vector2(0.5f, 0f);
        hintRT.pivot = new Vector2(0.5f, 0f);
        hintRT.anchoredPosition = new Vector2(0f, 38f);
        hintRT.sizeDelta = new Vector2(680f, 48f);

        overlayHintText = hintGO.AddComponent<TextMeshProUGUI>();
        overlayHintText.fontSize = 24f;
        overlayHintText.fontStyle = FontStyles.Bold;
        overlayHintText.color = new Color(1f, 1f, 1f, 0.92f);
        overlayHintText.alignment = TextAlignmentOptions.Center;

        overlayRoot = canvasGO;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInside = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInside = false;
            if (cctvActive)
            {
                CloseActiveCCTV();
            }
        }
    }
}

/// <summary>
/// Object phụ luôn active trong scene khi đang xem CCTV để bắt phím thoát [E] / [Q] / Chuột Phải
/// (tránh bị mất Update khi công tắc vật lý "Off" chuyển sang ẩn).
/// </summary>
public class CCTVSessionRunner : MonoBehaviour
{
    private void Update()
    {
        if (!CCTVInteract.IsViewingCCTV) return;

        CCTVInteract.TickActiveOverlay();

        if (CCTVInteract.CanToggleThisFrame() && CCTVInteract.IsExitCCTVKeyDown())
        {
            CCTVInteract.CloseActiveCCTV();
        }
    }
}

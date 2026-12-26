using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hiệu ứng mở đầu màn chơi chân thực (Realistic Wake-Up Blink):
/// - Kết hợp URP DepthOfField (Gaussian Blur thật của camera) + Vignette + ColorAdjustments
///   để tầm nhìn ban đầu mờ nhòe như người mới tỉnh ngủ rồi từ từ lấy nét rõ dần.
/// - 2 mí mắt trên/dưới có viền chuyển sắc mềm (feathered gradient) giống mí mắt thật, không bị cắt cạnh cứng.
/// - Tự động chạy ở mọi Scene gameplay (bỏ qua Main Menu / Loading).
/// </summary>
public class WakeUpBlinkEffect : MonoBehaviour
{
    public static bool IsWakingUp { get; private set; }

    private static WakeUpBlinkEffect activeInstance;

    private RectTransform topEyelid;
    private RectTransform bottomEyelid;
    private Image dimVeil;
    private GameObject canvasRoot;

    // URP Post-Processing tạm thời để tạo hiệu ứng mờ mắt thật (optical blur + vignette)
    private GameObject volumeGO;
    private VolumeProfile tempProfile;
    private DepthOfField dof;
    private Vignette vignette;
    private ColorAdjustments colorAdj;

    private Texture2D topGradTex;
    private Texture2D botGradTex;
    private Sprite topGradSprite;
    private Sprite botGradSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        TryPlayForScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryPlayForScene(scene);
    }

    private static void TryPlayForScene(Scene scene)
    {
        string lower = scene.name.ToLowerInvariant();
        bool isExcludedScene = string.IsNullOrEmpty(lower)
                            || lower.Contains("menu")
                            || lower.Contains("loading")
                            || lower.Contains("goodend")
                            || lower.Contains("badend")
                            || lower.Contains("ending")
                            || lower.Contains("cutscene");

        if (isExcludedScene)
        {
            IsWakingUp = false;
            if (activeInstance != null)
            {
                Destroy(activeInstance.gameObject);
                activeInstance = null;
            }
            return;
        }

        if (activeInstance != null)
        {
            Destroy(activeInstance.gameObject);
            activeInstance = null;
        }

        GameObject go = new GameObject("WakeUpBlinkEffect_Runner");
        activeInstance = go.AddComponent<WakeUpBlinkEffect>();
    }

    private void Awake()
    {
        IsWakingUp = true;
        BuildEyelidsUI();
        BuildRealisticBlurVolume();
    }

    private void Start()
    {
        StartCoroutine(PlayWakeUpSequence());
    }

    private void OnDestroy()
    {
        if (activeInstance == this)
        {
            activeInstance = null;
            IsWakingUp = false;
        }
        if (canvasRoot != null) Destroy(canvasRoot);
        if (volumeGO != null) Destroy(volumeGO);
        if (tempProfile != null) Destroy(tempProfile);
        if (topGradSprite != null) Destroy(topGradSprite);
        if (botGradSprite != null) Destroy(botGradSprite);
        if (topGradTex != null) Destroy(topGradTex);
        if (botGradTex != null) Destroy(botGradTex);
    }

    private void BuildRealisticBlurVolume()
    {
        // Đảm bảo MainCamera bật Post Processing để URP DepthOfField hoạt động
        Camera cam = Camera.main;
        if (cam != null)
        {
            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null && !camData.renderPostProcessing)
            {
                camData.renderPostProcessing = true;
            }
        }

        volumeGO = new GameObject("WakeUpBlur_GlobalVolume");
        volumeGO.transform.SetParent(transform, false);

        Volume vol = volumeGO.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 999f;
        vol.weight = 1f;

        tempProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        vol.profile = tempProfile;

        // 1. Gaussian Depth Of Field -> làm mờ nhòe toàn bộ khung hình 3D như mắt chưa lấy nét
        dof = tempProfile.Add<DepthOfField>(true);
        dof.mode.overrideState = true;
        dof.mode.value = DepthOfFieldMode.Gaussian;
        dof.gaussianStart.overrideState = true;
        dof.gaussianStart.value = 0f;
        dof.gaussianEnd.overrideState = true;
        dof.gaussianEnd.value = 0.05f;
        dof.gaussianMaxRadius.overrideState = true;
        dof.gaussianMaxRadius.value = 1.5f;
        dof.highQualitySampling.overrideState = true;
        dof.highQualitySampling.value = true;

        // 2. Vignette mềm ở rìa hốc mắt
        vignette = tempProfile.Add<Vignette>(true);
        vignette.color.overrideState = true;
        vignette.color.value = Color.black;
        vignette.intensity.overrideState = true;
        vignette.intensity.value = 0.62f;
        vignette.smoothness.overrideState = true;
        vignette.smoothness.value = 0.85f;
        vignette.rounded.overrideState = true;
        vignette.rounded.value = false;

        // 3. Mắt mới tỉnh hơi tối và nhạt màu nhẹ rồi tỉnh táo dần
        colorAdj = tempProfile.Add<ColorAdjustments>(true);
        colorAdj.postExposure.overrideState = true;
        colorAdj.postExposure.value = -0.55f;
        colorAdj.saturation.overrideState = true;
        colorAdj.saturation.value = -32f;
    }

    /// <summary>
    /// Tạo texture gradient mềm cho mép mí mắt (feathered edge) để trông tự nhiên như lông mi/mí mắt mờ cận mắt
    /// </summary>
    private Sprite CreateSoftEyelidSprite(bool isTopEyelid, out Texture2D tex)
    {
        const int height = 128;
        tex = new Texture2D(1, height, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < height; y++)
        {
            // v = 0 ở đáy, v = 1 ở đỉnh
            float v = (float)y / (height - 1);
            // Phần cạnh hướng vào giữa màn hình mờ mềm ~35% chiều cao mí mắt
            float edge = isTopEyelid ? v : (1f - v);
            float alpha = Mathf.Clamp01(edge / 0.35f);
            // Smoothstep cho độ chuyển mềm mịn
            alpha = alpha * alpha * (3f - 2f * alpha);
            tex.SetPixel(0, y, new Color(0f, 0f, 0f, alpha));
        }
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, 1, height), new Vector2(0.5f, 0.5f));
    }

    private void BuildEyelidsUI()
    {
        canvasRoot = new GameObject("WakeUpBlinkCanvas");
        canvasRoot.transform.SetParent(transform, false);

        Canvas canvas = canvasRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 180;

        CanvasScaler scaler = canvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Lớp tối nhẹ phủ toàn màn hình lúc mới nhắm/mở
        GameObject veilGO = new GameObject("GroggyVeil");
        veilGO.transform.SetParent(canvasRoot.transform, false);
        RectTransform veilRT = veilGO.AddComponent<RectTransform>();
        veilRT.anchorMin = Vector2.zero;
        veilRT.anchorMax = Vector2.one;
        veilRT.offsetMin = Vector2.zero;
        veilRT.offsetMax = Vector2.zero;
        dimVeil = veilGO.AddComponent<Image>();
        dimVeil.color = new Color(0f, 0f, 0f, 0.85f);
        dimVeil.raycastTarget = false;

        topGradSprite = CreateSoftEyelidSprite(true, out topGradTex);
        botGradSprite = CreateSoftEyelidSprite(false, out botGradTex);

        // Mí mắt trên có viền mờ mềm (cao 0.72 để phủ kín phần mờ khi nhắm)
        GameObject topGO = new GameObject("TopEyelid");
        topGO.transform.SetParent(canvasRoot.transform, false);
        topEyelid = topGO.AddComponent<RectTransform>();
        topEyelid.offsetMin = Vector2.zero;
        topEyelid.offsetMax = Vector2.zero;
        Image topImg = topGO.AddComponent<Image>();
        topImg.sprite = topGradSprite;
        topImg.color = Color.white;
        topImg.raycastTarget = false;

        // Mí mắt dưới có viền mờ mềm
        GameObject botGO = new GameObject("BottomEyelid");
        botGO.transform.SetParent(canvasRoot.transform, false);
        bottomEyelid = botGO.AddComponent<RectTransform>();
        bottomEyelid.offsetMin = Vector2.zero;
        bottomEyelid.offsetMax = Vector2.zero;
        Image botImg = botGO.AddComponent<Image>();
        botImg.sprite = botGradSprite;
        botImg.color = Color.white;
        botImg.raycastTarget = false;

        SetWakeVisuals(open01: 0f, veilAlpha: 0.92f, blur01: 1f);
    }

    /// <summary>
    /// open01: 0 = nhắm kín, 1 = mở hẳn 100%
    /// blur01: 1 = mờ nhòe tối đa (mới ngủ dậy), 0 = nét căng 100%
    /// </summary>
    private void SetWakeVisuals(float open01, float veilAlpha, float blur01)
    {
        float o = Mathf.Clamp01(open01);
        float b = Mathf.Clamp01(blur01);

        // Khi open01 = 0 -> mí trên kéo xuống 0.28, mí dưới kéo lên 0.72 (chồng khít phần viền mờ để tối kín)
        // Khi open01 = 1 -> mí trên rút hẳn lên 1.05, mí dưới rút hẳn xuống -0.05 (biến mất hoàn toàn)
        if (topEyelid != null)
        {
            float minY = Mathf.Lerp(0.28f, 1.05f, o);
            topEyelid.anchorMin = new Vector2(0f, minY);
            topEyelid.anchorMax = new Vector2(1f, 1.25f);
        }

        if (bottomEyelid != null)
        {
            float maxY = Mathf.Lerp(0.72f, -0.05f, o);
            bottomEyelid.anchorMin = new Vector2(0f, -0.25f);
            bottomEyelid.anchorMax = new Vector2(1f, maxY);
        }

        if (dimVeil != null)
        {
            dimVeil.color = new Color(0f, 0f, 0f, Mathf.Clamp01(veilAlpha));
        }

        // Cập nhật độ mờ quang học URP DepthOfField + Vignette + Exposure
        if (dof != null)
        {
            // blur01 = 1 -> gaussianMaxRadius = 1.5, gaussianEnd = 0.05 (mờ nhòe rất thật)
            // blur01 = 0 -> gaussianMaxRadius = 0.5, gaussianEnd = 250 (nét hoàn toàn)
            dof.active = b > 0.01f;
            dof.gaussianMaxRadius.value = Mathf.Lerp(0.5f, 1.5f, b);
            dof.gaussianStart.value = Mathf.Lerp(80f, 0f, Mathf.Pow(b, 0.5f));
            dof.gaussianEnd.value = Mathf.Lerp(260f, 0.05f, Mathf.Pow(b, 0.35f));
        }

        if (vignette != null)
        {
            vignette.active = b > 0.01f;
            vignette.intensity.value = Mathf.Lerp(0f, 0.62f, b);
        }

        if (colorAdj != null)
        {
            colorAdj.active = b > 0.01f;
            colorAdj.postExposure.value = Mathf.Lerp(0f, -0.55f, b);
            colorAdj.saturation.value = Mathf.Lerp(0f, -32f, b);
        }
    }

    private static bool IsGamePaused()
    {
        if (Time.timeScale <= 0.001f) return true;
        if (PauseMenuController.instance != null && PauseMenuController.instance.isPaused) return true;
        if (PlayerHUDManager.instance != null && PlayerHUDManager.instance.isPaused) return true;
        return false;
    }

    private void UpdateOverlayVisibilityForPause()
    {
        bool paused = IsGamePaused();
        if (canvasRoot != null && canvasRoot.activeSelf == paused)
        {
            canvasRoot.SetActive(!paused);
        }
        if (volumeGO != null && volumeGO.activeSelf == paused)
        {
            volumeGO.SetActive(!paused);
        }
    }

    private IEnumerator WaitGameSeconds(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            UpdateOverlayVisibilityForPause();
            if (!IsGamePaused())
            {
                elapsed += Time.deltaTime;
            }
            yield return null;
        }
    }

    private IEnumerator AnimatePhase(
        float fromOpen, float toOpen,
        float fromVeil, float toVeil,
        float fromBlur, float toBlur,
        float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            UpdateOverlayVisibilityForPause();
            if (!IsGamePaused())
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                float s = u * u * (3f - 2f * u);
                SetWakeVisuals(
                    Mathf.Lerp(fromOpen, toOpen, s),
                    Mathf.Lerp(fromVeil, toVeil, s),
                    Mathf.Lerp(fromBlur, toBlur, s)
                );
            }
            yield return null;
        }
        SetWakeVisuals(toOpen, toVeil, toBlur);
    }

    private IEnumerator PlayWakeUpSequence()
    {
        // Đợi màn hình Loading của LevelManager tắt hẳn rồi mới bắt đầu mở mắt
        while (LevelManager.Instance != null && LevelManager.Instance.IsLoading)
        {
            SetWakeVisuals(0f, 0.95f, 1f);
            yield return null;
        }

        // Nhắm mắt 0.35s lúc mới tỉnh giấc (dừng hoàn toàn khi Pause game)
        yield return StartCoroutine(WaitGameSeconds(0.35f));

        // Chớp 1: Hé mở lờ mờ (tầm nhìn mờ nhòe rất thật) rồi khép lại chậm
        yield return StartCoroutine(AnimatePhase(0f, 0.45f, 0.92f, 0.38f, 1.0f, 0.92f, 0.85f));
        yield return StartCoroutine(WaitGameSeconds(0.28f));
        yield return StartCoroutine(AnimatePhase(0.45f, 0.05f, 0.38f, 0.72f, 0.92f, 0.96f, 0.30f));
        yield return StartCoroutine(WaitGameSeconds(0.15f));

        // Chớp 2: Mở rộng hơn, mắt bắt đầu lấy nét một nửa rồi chớp nhanh 1 cái
        yield return StartCoroutine(AnimatePhase(0.05f, 0.84f, 0.72f, 0.14f, 0.96f, 0.58f, 0.65f));
        yield return StartCoroutine(WaitGameSeconds(0.22f));
        yield return StartCoroutine(AnimatePhase(0.84f, 0.10f, 0.14f, 0.32f, 0.58f, 0.62f, 0.16f));

        // Mở mắt hoàn toàn (100%) — tầm nhìn vẫn còn hơi mờ 1 nhịp ngắn rồi lấy nét căng rõ dần!
        yield return StartCoroutine(AnimatePhase(0.10f, 1.0f, 0.32f, 0f, 0.62f, 0.32f, 0.55f));
        yield return StartCoroutine(AnimatePhase(1.0f, 1.0f, 0f, 0f, 0.32f, 0f, 0.95f));

        IsWakingUp = false;
        Destroy(gameObject);
    }
}

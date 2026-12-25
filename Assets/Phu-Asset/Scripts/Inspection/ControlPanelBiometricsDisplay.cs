using TMPro;
using UnityEngine;

/// <summary>
/// Điều khiển 3 thiết bị sinh trắc học trên Secure Control Panel:
/// 1. Temperature (Tempature / TempatureNeedle): Kim đồng hồ 3D + số đo °C
/// 2. Radiation   (Radiaction / RadiactionNeedle): Kim đồng hồ 3D + số đo mSv
/// 3. HeartBeat   (HeartBeat): Màn hình điện tâm đồ (ECG) chạy ngang kiểu máy bệnh viện theo thời gian thực + chỉ số BPM!
/// </summary>
public class ControlPanelBiometricsDisplay : MonoBehaviour
{
    public static ControlPanelBiometricsDisplay Instance { get; private set; }

    public static ControlPanelBiometricsDisplay GetOrFindInstance()
    {
        if (Instance == null)
        {
            Instance = FindAnyObjectByType<ControlPanelBiometricsDisplay>(FindObjectsInactive.Include);
            if (Instance != null && Application.isPlaying)
            {
                Instance.AutoFindNeedlesAndBuildReadouts();
            }
        }
        return Instance;
    }

    [Header("=== THAM CHIẾU 3 ĐỒNG HỒ / MÀN HÌNH (TỰ ĐỘNG TÌM) ===")]
    public Transform temperatureNeedle;
    public Transform radiationNeedle;
    public Transform heartbeatGaugeRoot;
    public Transform heartbeatNeedle;

    [Header("=== CẤU HÌNH GÓC QUAY KIM (TEMP & RADIATION) ===")]
    public Vector3 needleRotationAxis = Vector3.up;
    [Tooltip("Góc kim tại mức 0 (mặc định 0° vì mesh gốc của kim đã chỉ sẵn vào vạch số 0 bên trái)")]
    public float minNeedleAngle = 0f;
    [Tooltip("Góc kim tại mức tối đa (mặc định 84° để quét đúng từ vạch 0 -> 25 -> 50 trên mặt đồng hồ)")]
    public float maxNeedleAngle = 84f;
    public float needleSmoothSpeed = 5.5f;

    [Header("=== HIỂN THỊ SỐ ĐO & 3 MÀN HÌNH ĐIỆN TỬ (TEMP / RAD / ECG) ===")]
    public bool showDigitalReadouts = true;
    public bool useHospitalECGMonitor = true;
    [Tooltip("Tick = Tạo 2 màn hình điện tử 'Temperature_Screen' & 'Radiation_Screen' thay cho kim đồng hồ analog cũ")]
    public bool useDigitalTempRadScreens = true;

    [Header("=== CĂN CHỈNH KHUNG MÀN HÌNH ECG ===")]
    [Tooltip("Có thể kéo trực tiếp GameObject 'HeartBeat_ECG_Screen' trong Scene View hoặc chỉnh 3 thông số dưới đây")]
    public Vector3 ecgLocalPosition = new Vector3(0f, 0.0065f, 0f);
    public Vector3 ecgLocalRotation = new Vector3(90f, 0f, 0f);
    public Vector3 ecgLocalScale = new Vector3(0.056f, 0.028f, 1f);
    public Vector3 bpmTextLocalPosition = new Vector3(0.18f, 0.30f, -0.02f);
    public Vector3 bpmTextLocalScale = new Vector3(0.06f, 0.12f, 1f);
    public float bpmFontSize = 24f;

    private Quaternion tempBaseRot;
    private Quaternion radBaseRot;
    private Quaternion heartBaseRot;
    private bool hasCachedBaseRots = false;

    private TextMeshPro tempReadout;
    private TextMeshPro radReadout;
    private TextMeshPro heartReadout;

    // Màn hình ECG chạy ngang kiểu máy bệnh viện
    private const int ECG_W = 256;
    private const int ECG_H = 128;
    private Texture2D ecgTexture;
    private Color32[] ecgPixels;
    private Material ecgMaterial;
    private GameObject ecgScreenQuad;
    private float[] ecgBuffer;
    private int ecgHeadX = 0;
    private float ecgScanAccum = 0f;
    private float ecgBeatPhase = 0f;

    // 2 Màn hình điện tử đo Temperature & Radiation (cùng phong cách máy đo bệnh viện / quân sự)
    private Texture2D tempTexture;
    private Color32[] tempPixels;
    private Material tempMaterial;
    private GameObject tempScreenQuad;

    private Texture2D radTexture;
    private Color32[] radPixels;
    private Material radMaterial;
    private GameObject radScreenQuad;

    private bool isTempAbnormal = false;
    private bool isRadAbnormal = false;
    private float barRedrawTimer = 0f;
    private float ecgRedrawTimer = 0f;
    private bool idleBarsDrawn = false;

    private bool hasActiveNPC = false;
    private float targetTempNorm = 0f;
    private float targetRadNorm = 0f;
    private float targetHeartNorm = 0f;

    private float currentTempNorm = 0f;
    private float currentRadNorm = 0f;
    private float currentHeartNorm = 0f;
    private float activeBpm = 0f;
    private bool isHeartAbnormal = false;

    private void Awake()
    {
        if (Application.isPlaying)
        {
            Instance = this;
        }
        AutoFindNeedlesAndBuildReadouts();
    }

    private void OnEnable()
    {
        if (Application.isPlaying)
        {
            Instance = this;
            if (ecgTexture == null && tempTexture == null && radTexture == null)
            {
                AutoFindNeedlesAndBuildReadouts();
            }
        }
    }

    private void RestoreEditorPreviewMaterialsOnly()
    {
        Transform ecgTf = FindExistingScreen("HeartBeat_ECG_Screen");
        if (ecgTf != null)
        {
            EnsureTextureAndMaterial(ref ecgTexture, ref ecgPixels, ref ecgMaterial);
            if (ecgBuffer == null || ecgBuffer.Length != ECG_W) ecgBuffer = new float[ECG_W];
            for (int x = 0; x < ECG_W; x++) ecgBuffer[x] = EvaluateECGWaveform((x * 2.2f / ECG_W) % 1f);
            ecgHeadX = ECG_W - 10;
            hasActiveNPC = true;
            RedrawECGTexture();
            hasActiveNPC = false;
            ApplyMaterialToTransform(ecgTf, ecgMaterial);
        }

        Transform tempTf = FindExistingScreen("Temperature_Screen");
        if (tempTf != null)
        {
            EnsureTextureAndMaterial(ref tempTexture, ref tempPixels, ref tempMaterial);
            hasActiveNPC = true;
            RedrawBarScreenTexture(tempTexture, tempPixels, 0.52f, false, isRadiation: false);
            hasActiveNPC = false;
            ApplyMaterialToTransform(tempTf, tempMaterial);
        }

        Transform radTf = FindExistingScreen("Radiation_Screen");
        if (radTf != null)
        {
            EnsureTextureAndMaterial(ref radTexture, ref radPixels, ref radMaterial);
            hasActiveNPC = true;
            RedrawBarScreenTexture(radTexture, radPixels, 0.14f, false, isRadiation: true);
            hasActiveNPC = false;
            ApplyMaterialToTransform(radTf, radMaterial);
        }
    }

    private static void EnsureTextureAndMaterial(ref Texture2D tex, ref Color32[] pixels, ref Material mat)
    {
        if (tex == null)
        {
            tex = new Texture2D(ECG_W, ECG_H, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            pixels = new Color32[ECG_W * ECG_H];
        }
        if (mat == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Lit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) unlit = Shader.Find("Unlit/Texture");
            mat = new Material(unlit);
            mat.hideFlags = HideFlags.DontSave;
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
        }
    }

    private static void ApplyMaterialToTransform(Transform tf, Material mat)
    {
        if (tf == null || mat == null) return;
        MeshRenderer mr = tf.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }
    }

    private Transform FindExistingScreen(string screenName)
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] != null && all[i].name == screenName)
                return all[i];
        }
        return null;
    }

    private void OnDestroy()
    {
        DestroyRuntimeAsset(ecgTexture);
        DestroyRuntimeAsset(ecgMaterial);
        DestroyRuntimeAsset(tempTexture);
        DestroyRuntimeAsset(tempMaterial);
        DestroyRuntimeAsset(radTexture);
        DestroyRuntimeAsset(radMaterial);
    }

    private static void DestroyRuntimeAsset(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    public void AutoFindNeedlesAndBuildReadouts()
    {
        Transform tempGauge = null;
        Transform radGauge = null;

        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null) continue;
            string n = t.name.ToLowerInvariant();

            if (temperatureNeedle == null && (n == "tempatureneedle" || n == "temperatureneedle"))
                temperatureNeedle = t;
            else if (radiationNeedle == null && (n == "radiactionneedle" || n == "radiationneedle"))
                radiationNeedle = t;
            else if (tempGauge == null && (n == "tempature" || n == "temperature"))
                tempGauge = t;
            else if (radGauge == null && (n == "radiaction" || n == "radiation"))
                radGauge = t;
            else if (heartbeatGaugeRoot == null && n == "heartbeat" && t.childCount > 0)
                heartbeatGaugeRoot = t;
        }

        // Bảo vệ: KHÔNG BAO GIỜ để heartbeatNeedle trỏ nhầm vào HeartBeat_ECG_Screen!
        if (heartbeatNeedle != null && heartbeatNeedle.name.ToLowerInvariant().Contains("ecg"))
        {
            heartbeatNeedle = null;
        }

        if (heartbeatNeedle == null && heartbeatGaugeRoot != null)
        {
            for (int i = 0; i < heartbeatGaugeRoot.childCount; i++)
            {
                Transform c = heartbeatGaugeRoot.GetChild(i);
                if (c == null) continue;
                string cn = c.name.ToLowerInvariant();
                if (cn.Contains("ecg") || cn.Contains("screen") || cn.Contains("text") || cn.Contains("readout")) continue;
                if (cn.Contains("heartbeat"))
                {
                    heartbeatNeedle = c;
                    break;
                }
            }
        }

        if (!hasCachedBaseRots)
        {
            if (temperatureNeedle != null) tempBaseRot = temperatureNeedle.localRotation;
            if (radiationNeedle != null) radBaseRot = radiationNeedle.localRotation;
            if (heartbeatNeedle != null) heartBaseRot = heartbeatNeedle.localRotation;
            hasCachedBaseRots = true;
        }

        if (useDigitalTempRadScreens)
        {
            Transform existingTempScreen = FindExistingScreen("Temperature_Screen");
            Transform effectiveTempParent = tempGauge != null ? tempGauge : (existingTempScreen != null ? existingTempScreen.parent : null);
            if (effectiveTempParent != null)
            {
                Transform oldTempTxt = effectiveTempParent.Find("TempReadout");
                if (oldTempTxt != null) oldTempTxt.gameObject.SetActive(false);

                BuildBarMonitorScreen(effectiveTempParent, temperatureNeedle, "Temperature_Screen", "Temperature_Value_Text", "--- °C",
                    ref tempTexture, ref tempPixels, ref tempMaterial, ref tempScreenQuad, ref tempReadout);
            }

            Transform existingRadScreen = FindExistingScreen("Radiation_Screen");
            Transform effectiveRadParent = radGauge != null ? radGauge : (existingRadScreen != null ? existingRadScreen.parent : null);
            if (effectiveRadParent != null)
            {
                Transform oldRadTxt = effectiveRadParent.Find("RadReadout");
                if (oldRadTxt != null) oldRadTxt.gameObject.SetActive(false);

                BuildBarMonitorScreen(effectiveRadParent, radiationNeedle, "Radiation_Screen", "Radiation_Value_Text", "--- mSv",
                    ref radTexture, ref radPixels, ref radMaterial, ref radScreenQuad, ref radReadout);
            }
        }
        else if (showDigitalReadouts)
        {
            if (tempReadout == null && tempGauge != null) tempReadout = CreateGaugeReadout(tempGauge, "TempReadout", new Vector3(0f, 0.008f, -0.022f));
            if (radReadout == null && radGauge != null) radReadout = CreateGaugeReadout(radGauge, "RadReadout", new Vector3(0f, 0.008f, -0.022f));
        }

        if (useHospitalECGMonitor && heartbeatGaugeRoot != null)
        {
            BuildHospitalECGScreen(heartbeatGaugeRoot);
        }
        else if (showDigitalReadouts && heartReadout == null && heartbeatGaugeRoot != null)
        {
            heartReadout = CreateGaugeReadout(heartbeatGaugeRoot, "HeartReadout", new Vector3(0f, 0.008f, -0.022f));
        }

        ClearReadings();
    }

    /// <summary>
    /// Bấm chuột phải vào component ControlPanelBiometricsDisplay trong Inspector -> "Hiện Cả 3 Màn Hình (Temp / Rad / ECG) Để Căn Chỉnh"
    /// để tạo sẵn Temperature_Screen, Radiation_Screen và HeartBeat_ECG_Screen ngay trong Edit Mode cho em kéo Move/Scale/Rotate cho vừa khung!
    /// </summary>
    [ContextMenu("Hiện Cả 3 Màn Hình (Temp / Rad / ECG) Để Căn Chỉnh")]
    public void PreviewECGInEditor()
    {
        AutoFindNeedlesAndBuildReadouts();
        hasActiveNPC = true;
        Color safeColor = new Color(0.30f, 0.98f, 0.48f, 1f);

        if (tempTexture != null)
        {
            isTempAbnormal = false;
            if (tempReadout != null) { tempReadout.text = "36.8°C"; tempReadout.color = safeColor; }
            RedrawBarScreenTexture(tempTexture, tempPixels, 0.52f, false, isRadiation: false);
        }

        if (radTexture != null)
        {
            isRadAbnormal = false;
            if (radReadout != null) { radReadout.text = "0.20 mSv"; radReadout.color = safeColor; }
            RedrawBarScreenTexture(radTexture, radPixels, 0.14f, false, isRadiation: true);
        }

        if (ecgTexture != null)
        {
            activeBpm = 76f;
            isHeartAbnormal = false;
            if (heartReadout != null)
            {
                heartReadout.text = "76 BPM";
                heartReadout.color = safeColor;
            }
            // Vẽ sẵn 1 đường sóng mẫu để em nhìn rõ chiều ngang & hướng chữ khi căn chỉnh
            for (int x = 0; x < ECG_W; x++)
            {
                float p = (x * 2.2f / ECG_W) % 1f;
                ecgBuffer[x] = EvaluateECGWaveform(p);
            }
            ecgHeadX = ECG_W - 10;
            RedrawECGTexture();
        }
        hasActiveNPC = false;
        Debug.Log("[ControlPanelBiometricsDisplay] Đã hiện sẵn cả 3 màn hình: Temperature_Screen, Radiation_Screen và HeartBeat_ECG_Screen! Em có thể kéo Move/Scale/Rotate cho vừa khung rồi Ctrl+S lưu lại.");
    }

    private void BuildBarMonitorScreen(
        Transform gaugeParent,
        Transform oldNeedle,
        string screenName,
        string textName,
        string defaultText,
        ref Texture2D tex,
        ref Color32[] pixels,
        ref Material mat,
        ref GameObject quadObj,
        ref TextMeshPro readoutTMP)
    {
        // Ẩn kim analog cũ để hiển thị màn hình điện tử sạch đẹp
        if (oldNeedle != null && !oldNeedle.name.ToLowerInvariant().Contains("screen"))
        {
            oldNeedle.gameObject.SetActive(false);
        }

        if (tex == null)
        {
            tex = new Texture2D(ECG_W, ECG_H, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            pixels = new Color32[ECG_W * ECG_H];
        }

        if (mat == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Lit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) unlit = Shader.Find("Unlit/Texture");

            mat = new Material(unlit);
            mat.hideFlags = HideFlags.DontSave;
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
        }

        Transform existingScreen = gaugeParent.Find(screenName);
        if (existingScreen != null)
        {
            quadObj = existingScreen.gameObject;
            quadObj.SetActive(true);
        }
        else
        {
            quadObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadObj.name = screenName;
            Collider col = quadObj.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            quadObj.transform.SetParent(gaugeParent, false);
            quadObj.transform.localPosition = ecgLocalPosition;
            quadObj.transform.localRotation = Quaternion.Euler(ecgLocalRotation);
            quadObj.transform.localScale = ecgLocalScale;
        }

        MeshRenderer mr = quadObj.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        Transform existingTxt = quadObj.transform.Find(textName);
        if (existingTxt != null)
        {
            readoutTMP = existingTxt.GetComponent<TextMeshPro>();
        }
        else if (readoutTMP == null)
        {
            GameObject txtGO = new GameObject(textName);
            txtGO.transform.SetParent(quadObj.transform, false);
            txtGO.transform.localPosition = new Vector3(0f, 0.22f, -0.02f);
            txtGO.transform.localRotation = Quaternion.identity;
            txtGO.transform.localScale = bpmTextLocalScale;

            readoutTMP = txtGO.AddComponent<TextMeshPro>();
            readoutTMP.text = defaultText;
            readoutTMP.fontSize = bpmFontSize;
            readoutTMP.fontStyle = FontStyles.Bold;
            readoutTMP.alignment = TextAlignmentOptions.Center;
            readoutTMP.color = new Color(0.35f, 0.96f, 0.52f, 1f);
            readoutTMP.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        }

        RedrawBarScreenTexture(tex, pixels, 0f, false, screenName.Contains("Radiation"));
    }

    private void RedrawBarScreenTexture(Texture2D tex, Color32[] pixels, float normValue, bool isAbnormal, bool isRadiation)
    {
        if (tex == null || pixels == null) return;

        Color32 bg = new Color32(5, 16, 14, 255);
        Color32 grid = new Color32(12, 38, 30, 255);
        Color32 border = new Color32(34, 90, 72, 255);
        Color32 emptySeg = new Color32(16, 36, 30, 255);
        Color32 fillColor = !hasActiveNPC
            ? new Color32(40, 90, 70, 255)
            : (isAbnormal
                ? new Color32(255, 68, 52, 255)
                : (isRadiation ? new Color32(95, 245, 130, 255) : new Color32(65, 240, 155, 255)));

        // Nền tối + lưới + viền khung màn hình
        for (int y = 0; y < ECG_H; y++)
        {
            bool isHGrid = (y % 24 == 0);
            bool isBorderY = (y < 2 || y >= ECG_H - 2);
            int row = y * ECG_W;
            for (int x = 0; x < ECG_W; x++)
            {
                if (isBorderY || x < 2 || x >= ECG_W - 2)
                    pixels[row + x] = border;
                else
                    pixels[row + x] = (isHGrid || x % 32 == 0) ? grid : bg;
            }
        }

        // Vẽ thanh đo phân đoạn (16 vạch LED to rõ + hiệu ứng quét sống động khi đang đo NPC)
        const int segCount = 16;
        const int barLeft = 14;
        const int barRight = ECG_W - 14;
        const int barBottom = 16;
        const int barTop = 62;
        int totalW = barRight - barLeft;
        int segStride = totalW / segCount;
        int segW = segStride - 3;
        int litSegments = hasActiveNPC ? Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(normValue) * segCount), 2, segCount) : 0;

        // Vạch quét sáng chạy qua các thanh LED đang bật để nhìn thấy máy đang đo liên tục
        int scanSeg = hasActiveNPC ? (Mathf.FloorToInt(Time.time * (isRadiation ? 10f : 6f)) % Mathf.Max(1, litSegments)) : -1;

        for (int s = 0; s < segCount; s++)
        {
            Color32 c = (s < litSegments) ? fillColor : emptySeg;
            // Đổi màu cam/đỏ dần ở các vạch cao nếu gần ngưỡng nguy hiểm
            if (s < litSegments && !isAbnormal && s >= 12)
                c = new Color32(245, 195, 65, 255);

            // Làm sáng nhẹ vạch đang quét để thấy rõ màn hình đang hoạt động
            if (s == scanSeg && s < litSegments)
            {
                c = new Color32(
                    (byte)Mathf.Min(255, c.r + 55),
                    (byte)Mathf.Min(255, c.g + 55),
                    (byte)Mathf.Min(255, c.b + 55),
                    255);
            }

            int sx0 = barLeft + s * segStride;
            int sx1 = Mathf.Min(barRight, sx0 + segW);
            for (int y = barBottom; y <= barTop; y++)
            {
                int row = y * ECG_W;
                for (int x = sx0; x < sx1; x++)
                {
                    pixels[row + x] = c;
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false);
    }

    private void OnValidate()
    {
        // KHÔNG ghi đè localPosition / localRotation / localScale của HeartBeat_ECG_Screen và HeartBeat_BPM_Text
        // để giữ nguyên 100% vị trí & kích thước em đã tự căn chỉnh trong Prefab / Scene!
    }

    private void BuildHospitalECGScreen(Transform heartParent)
    {
        // Ẩn kim analog cũ của HeartBeat (KHÔNG ẩn HeartBeat_ECG_Screen!)
        if (heartbeatNeedle != null && !heartbeatNeedle.name.ToLowerInvariant().Contains("ecg"))
        {
            heartbeatNeedle.gameObject.SetActive(false);
        }

        if (ecgTexture == null)
        {
            ecgTexture = new Texture2D(ECG_W, ECG_H, TextureFormat.RGBA32, false);
            ecgTexture.hideFlags = HideFlags.DontSave;
            ecgTexture.filterMode = FilterMode.Bilinear;
            ecgTexture.wrapMode = TextureWrapMode.Clamp;
            ecgPixels = new Color32[ECG_W * ECG_H];
            ecgBuffer = new float[ECG_W];
        }

        if (ecgMaterial == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Universal Render Pipeline/Lit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            if (unlit == null) unlit = Shader.Find("Unlit/Texture");

            ecgMaterial = new Material(unlit);
            ecgMaterial.hideFlags = HideFlags.DontSave;
            ecgMaterial.SetTexture("_BaseMap", ecgTexture);
            ecgMaterial.SetTexture("_MainTex", ecgTexture);
            ecgMaterial.SetColor("_BaseColor", Color.white);
            ecgMaterial.color = Color.white;
        }

        // Nếu em đã tạo & căn chỉnh sẵn 'HeartBeat_ECG_Screen' trong Edit Mode -> GIỮ NGUYÊN vị trí/kích thước của em!
        Transform existingScreen = heartParent.Find("HeartBeat_ECG_Screen");
        if (existingScreen != null)
        {
            ecgScreenQuad = existingScreen.gameObject;
            ecgScreenQuad.SetActive(true);
        }
        else
        {
            ecgScreenQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ecgScreenQuad.name = "HeartBeat_ECG_Screen";
            Collider col = ecgScreenQuad.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            ecgScreenQuad.transform.SetParent(heartParent, false);
            ecgScreenQuad.transform.localPosition = ecgLocalPosition;
            ecgScreenQuad.transform.localRotation = Quaternion.Euler(ecgLocalRotation);
            ecgScreenQuad.transform.localScale = ecgLocalScale;
        }

        MeshRenderer mr = ecgScreenQuad.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            mr.sharedMaterial = ecgMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        // Tái sử dụng hoặc tạo mới chữ BPM trên màn hình ECG (giữ nguyên vị trí em đã căn chỉnh)
        Transform existingTxt = ecgScreenQuad.transform.Find("HeartBeat_BPM_Text");
        if (existingTxt != null)
        {
            heartReadout = existingTxt.GetComponent<TextMeshPro>();
        }
        else if (heartReadout == null)
        {
            GameObject txtGO = new GameObject("HeartBeat_BPM_Text");
            txtGO.transform.SetParent(ecgScreenQuad.transform, false);
            txtGO.transform.localPosition = bpmTextLocalPosition;
            txtGO.transform.localRotation = Quaternion.identity;
            txtGO.transform.localScale = bpmTextLocalScale;

            heartReadout = txtGO.AddComponent<TextMeshPro>();
            heartReadout.text = "--- BPM";
            heartReadout.fontSize = bpmFontSize;
            heartReadout.fontStyle = FontStyles.Bold;
            heartReadout.alignment = TextAlignmentOptions.Right;
            heartReadout.color = new Color(0.35f, 0.96f, 0.52f, 1f);
            heartReadout.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        }

        RedrawECGTexture();
    }

    private TextMeshPro CreateGaugeReadout(Transform gaugeParent, string objName, Vector3 localPos)
    {
        Transform existing = gaugeParent.Find(objName);
        if (existing != null) return existing.GetComponent<TextMeshPro>();

        GameObject go = new GameObject(objName);
        go.transform.SetParent(gaugeParent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one * 0.0045f;

        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = "---";
        tmp.fontSize = 18f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(0.55f, 0.75f, 0.65f, 0.9f);
        tmp.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        return tmp;
    }

    /// <summary>
    /// Hiển thị chỉ số Temperature, Radiation, HeartBeat (ECG chạy ngang + BPM) của NPC hiện tại.
    /// </summary>
    public void ShowNPCBiometrics(NPCInspectionProfile profile)
    {
        if (profile == null)
        {
            ClearReadings();
            return;
        }

        // Đảm bảo cả 3 màn hình đã được khởi tạo texture/material/TMP trước khi cập nhật số liệu
        if ((useDigitalTempRadScreens && (tempTexture == null || radTexture == null || tempReadout == null || radReadout == null)) ||
            (useHospitalECGMonitor && ecgTexture == null))
        {
            AutoFindNeedlesAndBuildReadouts();
        }

        hasActiveNPC = true;
        activeBpm = profile.heartRateBpm;

        targetTempNorm = Mathf.Clamp01(Mathf.InverseLerp(28f, 45f, profile.bodyTemperature));
        // Thang phi tuyến cho Phóng xạ: người thường (0.1 - 0.35 mSv) vẫn hiện 3-4 vạch LED xanh rõ ràng, còn > 1.0 mSv nhảy vọt đỏ rực!
        targetRadNorm = Mathf.Pow(Mathf.Clamp01(profile.radiationLevel / 5.0f), 0.55f);
        targetHeartNorm = Mathf.Clamp01(Mathf.InverseLerp(0f, 220f, profile.heartRateBpm));

        Color safeColor = new Color(0.30f, 0.98f, 0.48f, 1f);
        Color dangerColor = new Color(1.0f, 0.25f, 0.22f, 1f);

        isTempAbnormal = profile.bodyTemperature < 35.5f || profile.bodyTemperature > 38.2f;
        isRadAbnormal = profile.radiationLevel > 1.0f;
        isHeartAbnormal = profile.heartRateBpm < 50f || profile.heartRateBpm > 115f;

        if (tempReadout != null)
        {
            tempReadout.text = $"{profile.bodyTemperature:0.1}°C";
            tempReadout.color = isTempAbnormal ? dangerColor : safeColor;
        }
        if (radReadout != null)
        {
            radReadout.text = $"{profile.radiationLevel:0.2} mSv";
            radReadout.color = isRadAbnormal ? dangerColor : safeColor;
        }
        if (heartReadout != null)
        {
            heartReadout.text = $"{Mathf.RoundToInt(profile.heartRateBpm)} BPM";
            heartReadout.color = isHeartAbnormal ? dangerColor : safeColor;
        }

        if (useDigitalTempRadScreens)
        {
            RedrawBarScreenTexture(tempTexture, tempPixels, targetTempNorm, isTempAbnormal, isRadiation: false);
            RedrawBarScreenTexture(radTexture, radPixels, targetRadNorm, isRadAbnormal, isRadiation: true);
        }

        Debug.Log($"[Biometrics] {profile.npcName} -> Temp: {profile.bodyTemperature:0.1}°C | Rad: {profile.radiationLevel:0.2} mSv | Heart: {Mathf.RoundToInt(profile.heartRateBpm)} BPM");
    }

    public void ClearReadings()
    {
        hasActiveNPC = false;
        activeBpm = 0f;
        isTempAbnormal = false;
        isRadAbnormal = false;
        isHeartAbnormal = false;
        targetTempNorm = 0f;
        targetRadNorm = 0f;
        targetHeartNorm = 0f;

        Color idleColor = new Color(0.45f, 0.65f, 0.55f, 0.8f);
        if (tempReadout != null) { tempReadout.text = useDigitalTempRadScreens ? "--- °C" : "---"; tempReadout.color = idleColor; }
        if (radReadout != null) { radReadout.text = useDigitalTempRadScreens ? "--- mSv" : "---"; radReadout.color = idleColor; }
        if (heartReadout != null) { heartReadout.text = "--- BPM"; heartReadout.color = idleColor; }

        if (useDigitalTempRadScreens)
        {
            RedrawBarScreenTexture(tempTexture, tempPixels, 0f, false, isRadiation: false);
            RedrawBarScreenTexture(radTexture, radPixels, 0f, false, isRadiation: true);
        }
    }

    private void Update()
    {
        if (!Application.isPlaying) return;

        float dt = Time.deltaTime * needleSmoothSpeed;
        currentTempNorm = Mathf.Lerp(currentTempNorm, targetTempNorm, dt);
        currentRadNorm = Mathf.Lerp(currentRadNorm, targetRadNorm, dt);
        currentHeartNorm = Mathf.Lerp(currentHeartNorm, targetHeartNorm, dt);

        float tempJitter = hasActiveNPC ? Mathf.Sin(Time.time * 6.5f) * 0.045f : 0f;
        float radJitter = hasActiveNPC ? (Mathf.PerlinNoise(Time.time * 10f, 1.3f) - 0.5f) * (isRadAbnormal ? 0.16f : 0.08f) : 0f;

        if (useDigitalTempRadScreens)
        {
            if (hasActiveNPC) idleBarsDrawn = false;
            barRedrawTimer += Time.deltaTime;
            if (barRedrawTimer >= 0.12f && (hasActiveNPC || !idleBarsDrawn))
            {
                barRedrawTimer = 0f;
                if (!hasActiveNPC) idleBarsDrawn = true;
                if (tempTexture != null)
                    RedrawBarScreenTexture(tempTexture, tempPixels, Mathf.Clamp01(currentTempNorm + tempJitter), isTempAbnormal, isRadiation: false);
                if (radTexture != null)
                    RedrawBarScreenTexture(radTexture, radPixels, Mathf.Clamp01(currentRadNorm + radJitter), isRadAbnormal, isRadiation: true);
            }
        }
        else
        {
            ApplyNeedle(temperatureNeedle, tempBaseRot, Mathf.Clamp01(currentTempNorm + tempJitter));
            ApplyNeedle(radiationNeedle, radBaseRot, Mathf.Clamp01(currentRadNorm + radJitter));
        }

        if (useHospitalECGMonitor && ecgTexture != null)
        {
            UpdateHospitalECG(Time.deltaTime);
        }
        else if (heartbeatNeedle != null)
        {
            ApplyNeedle(heartbeatNeedle, heartBaseRot, Mathf.Clamp01(currentHeartNorm));
        }
    }

    /// <summary>
    /// Mô phỏng sóng điện tâm đồ P-QRS-T chạy ngang quét liên tục như máy theo dõi tim bệnh viện
    /// </summary>
    private void UpdateHospitalECG(float deltaTime)
    {
        // Tốc độ quét ngang: ~96 pixel/giây (2.6 giây chạy hết 1 vòng màn hình 256px)
        const float pixelsPerSecond = 96f;
        ecgScanAccum += deltaTime * pixelsPerSecond;
        int steps = Mathf.FloorToInt(ecgScanAccum);
        if (steps <= 0) return;

        ecgScanAccum -= steps;
        float stepDt = 1f / pixelsPerSecond;

        for (int s = 0; s < steps; s++)
        {
            float sample = 0f;
            if (hasActiveNPC && activeBpm > 5f)
            {
                float beatsPerSec = activeBpm / 60f;
                ecgBeatPhase = (ecgBeatPhase + stepDt * beatsPerSec) % 1f;
                sample = EvaluateECGWaveform(ecgBeatPhase);
            }
            else
            {
                // Đứng chờ (không có NPC) hoặc tim ngừng đập (0 BPM) -> đường thẳng flatline với nhiễu rất nhỏ
                sample = (Mathf.PerlinNoise(Time.time * 5f + s * 0.1f, 0.5f) - 0.5f) * 0.03f;
            }

            ecgHeadX = (ecgHeadX + 1) % ECG_W;
            ecgBuffer[ecgHeadX] = sample;
        }

        // Giới hạn upload Texture ECG lên GPU ở ~18 FPS (vẫn mượt như màn hình bệnh viện, giảm ~70% tải CPU/GPU)
        ecgRedrawTimer += deltaTime;
        if (ecgRedrawTimer >= 0.055f)
        {
            ecgRedrawTimer = 0f;
            RedrawECGTexture();
        }
    }

    /// <summary>
    /// Tạo hình dạng sóng P-QRS-T chuẩn máy đo tim bệnh viện trong 1 chu kỳ nhịp [0..1]
    /// </summary>
    private static float EvaluateECGWaveform(float phase)
    {
        // Sóng P nhỏ
        if (phase > 0.10f && phase < 0.18f)
            return 0.14f * Mathf.Sin(((phase - 0.10f) / 0.08f) * Mathf.PI);
        // Sóng Q hạ xuống nhẹ
        if (phase >= 0.20f && phase < 0.225f)
            return -0.18f * Mathf.Sin(((phase - 0.20f) / 0.025f) * Mathf.PI);
        // Đỉnh R vọt lên sắc nét
        if (phase >= 0.225f && phase < 0.265f)
            return 0.95f * Mathf.Sin(((phase - 0.225f) / 0.04f) * Mathf.PI);
        // Sóng S tụt sâu xuống dưới
        if (phase >= 0.265f && phase < 0.295f)
            return -0.34f * Mathf.Sin(((phase - 0.265f) / 0.03f) * Mathf.PI);
        // Sóng T hồi phục êm
        if (phase >= 0.36f && phase < 0.48f)
            return 0.24f * Mathf.Sin(((phase - 0.36f) / 0.12f) * Mathf.PI);

        return 0f;
    }

    private void RedrawECGTexture()
    {
        Color32 bg = new Color32(6, 14, 10, 255);
        Color32 grid = new Color32(14, 34, 24, 255);

        // Nền tối + lưới chia ô máy bệnh viện
        for (int y = 0; y < ECG_H; y++)
        {
            bool hLine = (y % 16 == 0);
            int rowOffset = y * ECG_W;
            for (int x = 0; x < ECG_W; x++)
            {
                ecgPixels[rowOffset + x] = (hLine || (x % 16 == 0)) ? grid : bg;
            }
        }

        // Màu đường sóng: Xanh lá sáng (bình thường), Đỏ rực (bất thường), Xanh mờ (chờ)
        Color lineBaseColor = !hasActiveNPC
            ? new Color(0.28f, 0.58f, 0.40f, 1f)
            : (isHeartAbnormal ? new Color(1.0f, 0.22f, 0.20f, 1f) : new Color(0.18f, 1.0f, 0.42f, 1f));

        int centerY = ECG_H / 2 - 8;
        float amplitude = ECG_H * 0.36f;

        for (int x = 1; x < ECG_W; x++)
        {
            // Khoảng cách ngược từ đầu quét ecgHeadX -> tạo hiệu ứng vệt sáng mờ dần như màn hình CRT bệnh viện
            int distFromHead = (ecgHeadX - x + ECG_W) % ECG_W;
            if (distFromHead > ECG_W - 14) continue; // Tạo khoảng trống quét ngay phía trước đầu bút

            float fade = Mathf.Clamp01(1f - (float)distFromHead / (ECG_W - 14));
            fade = Mathf.Pow(fade, 1.35f);
            float brightness = 0.18f + 0.82f * fade;

            Color c = lineBaseColor * brightness;
            if (distFromHead < 4) c = Color.Lerp(c, Color.white, 0.65f); // Điểm đầu bút phát sáng trắng
            Color32 col32 = (Color32)c;

            int y0 = Mathf.Clamp(centerY + Mathf.RoundToInt(ecgBuffer[x - 1] * amplitude), 2, ECG_H - 3);
            int y1 = Mathf.Clamp(centerY + Mathf.RoundToInt(ecgBuffer[x] * amplitude), 2, ECG_H - 3);

            int minY = Mathf.Min(y0, y1);
            int maxY = Mathf.Max(y0, y1);
            for (int y = minY; y <= maxY; y++)
            {
                // Vẽ nét dày 2px cho rõ nét từ góc nhìn Player
                ecgPixels[y * ECG_W + x] = col32;
                if (y + 1 < ECG_H) ecgPixels[(y + 1) * ECG_W + x] = col32;
            }
        }

        ecgTexture.SetPixels32(ecgPixels);
        ecgTexture.Apply(false);
    }

    private void ApplyNeedle(Transform needle, Quaternion baseRot, float norm01)
    {
        if (needle == null) return;
        float angle = Mathf.Lerp(minNeedleAngle, maxNeedleAngle, norm01);
        needle.localRotation = baseRot * Quaternion.AngleAxis(angle, needleRotationAxis);
    }
}

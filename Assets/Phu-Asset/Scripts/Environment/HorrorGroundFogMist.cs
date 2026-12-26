using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tạo hiệu ứng sương mù kinh dị bay 3 tầng (sát đất, tầm trung quanh tháp canh/cây, và mây sương trên cao).
/// Chuẩn URP Particles/Unlit, siêu nhẹ FPS, tự động kích hoạt trong các Scene Night (Night-1, Night-2, Night-3).
/// </summary>
public class HorrorGroundFogMist : MonoBehaviour
{
    [Header("=== TÙY CHỈNH NHANH ĐỘ DÀY SƯƠNG (CHỈNH LIVE KHI PLAY) ===")]
    [Tooltip("Độ dày tổng của cả 3 tầng sương (0 = tắt hết, 1 = mặc định, 2.5 = cực dày)")]
    [Range(0f, 2.5f)]
    public float overallDensity = 1.0f;

    [Tooltip("Độ dày riêng Tầng 1 (sát đất)")]
    [Range(0f, 2.5f)]
    public float groundDensity = 1.0f;

    [Tooltip("Độ dày riêng Tầng 2 (tầm trung ngang tháp canh & cây)")]
    [Range(0f, 2.5f)]
    public float midAirDensity = 1.0f;

    [Tooltip("Độ dày riêng Tầng 3 (mây sương trên cao phủ đỉnh núi & trời đêm)")]
    [Range(0f, 2.5f)]
    public float highSkyDensity = 1.0f;

    [Tooltip("Độ sáng của làn sương (giảm xuống 0.5-0.7 để tối u ám hơn, tăng lên để rõ hơn)")]
    [Range(0.2f, 2.0f)]
    public float overallBrightness = 1.0f;

    [Tooltip("Hệ số tốc độ gió thổi sương trôi ngang")]
    [Range(0f, 3.0f)]
    public float overallWindSpeed = 1.0f;

    [Header("=== TẦNG 1: SƯƠNG LÀ LÀ MẶT ĐẤT ===")]
    [Tooltip("Bán kính vùng tỏa sương quanh bốt gác / khu kiểm tra (mét)")]
    public float areaRadius = 26f;

    [Tooltip("Độ cao trung bình của lớp sương sát đất so với mặt đất (mét)")]
    public float mistHeightOffset = 1.2f;

    [Tooltip("Màu làn sương sát đất (xám xanh lạnh, Alpha 0.20 - 0.35 để thấy rõ nhưng không che tầm nhìn)")]
    public Color mistColor = new Color(0.65f, 0.76f, 0.86f, 0.26f);

    [Tooltip("Số hạt sương sát đất tối đa cùng lúc")]
    [Range(8, 80)]
    public int maxMistParticles = 26;

    [Tooltip("Kích thước mỗi cụm sương sát đất (mét)")]
    public float minMistSize = 8f;
    public float maxMistSize = 15f;

    [Tooltip("Tốc độ gió thổi sương trôi ngang (m/s)")]
    public Vector3 windVelocity = new Vector3(1.1f, 0.05f, 0.55f);

    [Header("=== TẦNG 2: SƯƠNG BAY TẦM TRUNG (NGANG THÁP CANH & NGỌN CÂY) ===")]
    public bool enableMidAirMist = true;
    public float midAirRadius = 44f;
    public float midAirHeightMin = 4.5f;
    public float midAirHeightMax = 12.0f;
    public Color midAirMistColor = new Color(0.62f, 0.74f, 0.86f, 0.28f);
    [Range(6, 60)]
    public int maxMidAirParticles = 20;
    public float minMidAirSize = 15f;
    public float maxMidAirSize = 26f;

    [Header("=== TẦNG 3: MÂY SƯƠNG TRÊN CAO (ĐỈNH NÚI & BẦU TRỜI ĐÊM) ===")]
    public bool enableHighSkyMist = true;
    public float highSkyRadius = 65f;
    public float highSkyHeightMin = 13.0f;
    public float highSkyHeightMax = 26.0f;
    public Color highSkyMistColor = new Color(0.58f, 0.70f, 0.84f, 0.34f);
    [Range(6, 50)]
    public int maxHighSkyParticles = 16;
    public float minHighSkySize = 28f;
    public float maxHighSkySize = 48f;

    [Header("=== ĐỒNG BỘ MÀU SƯƠNG VỚI SCENE ===")]
    [Tooltip("Pha trộn màu sương bay với màu Fog của Scene (0 = giữ nguyên màu sáng trên, 1 = theo hoàn toàn Fog Scene)")]
    [Range(0f, 1f)]
    public float blendWithSceneFog = 0.2f;

    private ParticleSystem mistPS;
    private ParticleSystem midAirPS;
    private ParticleSystem highSkyPS;
    private static Texture2D cachedCloudTex;
    private static Material cachedMistMaterial;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoEnsureMistInNightScenes()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TrySpawnInScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TrySpawnInScene(scene);
    }

    private static void TrySpawnInScene(Scene scene)
    {
        if (!scene.IsValid()) return;
        string lower = (scene.name ?? "").ToLowerInvariant();
        if (!lower.Contains("night")) return;

        // Nếu người dùng đã gắn sẵn HorrorGroundFogMist trong Scene thì không tạo trùng
        if (FindAnyObjectByType<HorrorGroundFogMist>() != null) return;

        Vector3 center = Vector3.zero;
        NPCInspectionManager mgr = FindAnyObjectByType<NPCInspectionManager>();
        if (mgr != null && mgr.inspectionPoint != null)
        {
            center = mgr.inspectionPoint.position;
        }
        else
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) center = player.transform.position;
        }

        // Bám sát cao độ mặt Terrain nếu có
        Terrain terrain = Terrain.activeTerrain;
        if (terrain != null)
        {
            center.y = terrain.SampleHeight(center) + terrain.GetPosition().y;
        }

        GameObject go = new GameObject("HorrorGroundFogMist_Auto");
        go.transform.position = center;
        go.AddComponent<HorrorGroundFogMist>();
    }

    void Start()
    {
        BuildAllMistLayers();
        ApplyLiveSettings();
        Debug.Log($"[HorrorGroundFogMist] Đã kích hoạt 3 tầng sương mù bay tại {transform.position}");
    }

    private void OnValidate()
    {
        if (Application.isPlaying && (mistPS != null || midAirPS != null || highSkyPS != null))
        {
            ApplyLiveSettings();
        }
    }

    /// <summary>
    /// Cập nhật ngay lập tức độ dày, màu sắc, kích thước, tốc độ gió khi em kéo thanh trượt trong Inspector lúc đang Play!
    /// </summary>
    public void ApplyLiveSettings()
    {
        UpdateLayerLive(
            mistPS,
            enabledLayer: true,
            layerDensity: overallDensity * groundDensity,
            baseColor: mistColor,
            maxParticles: maxMistParticles,
            minSize: minMistSize,
            maxSize: maxMistSize,
            avgLife: 13f,
            windMultiplier: 1.0f * overallWindSpeed
        );

        UpdateLayerLive(
            midAirPS,
            enabledLayer: enableMidAirMist,
            layerDensity: overallDensity * midAirDensity,
            baseColor: midAirMistColor,
            maxParticles: maxMidAirParticles,
            minSize: minMidAirSize,
            maxSize: maxMidAirSize,
            avgLife: 18f,
            windMultiplier: 1.35f * overallWindSpeed
        );

        UpdateLayerLive(
            highSkyPS,
            enabledLayer: enableHighSkyMist,
            layerDensity: overallDensity * highSkyDensity,
            baseColor: highSkyMistColor,
            maxParticles: maxHighSkyParticles,
            minSize: minHighSkySize,
            maxSize: maxHighSkySize,
            avgLife: 23f,
            windMultiplier: 1.85f * overallWindSpeed
        );
    }

    private void UpdateLayerLive(
        ParticleSystem ps,
        bool enabledLayer,
        float layerDensity,
        Color baseColor,
        int maxParticles,
        float minSize,
        float maxSize,
        float avgLife,
        float windMultiplier)
    {
        if (ps == null) return;

        bool active = enabledLayer && layerDensity > 0.01f;
        if (ps.gameObject.activeSelf != active)
        {
            ps.gameObject.SetActive(active);
        }
        if (!active) return;

        Color resolved = ResolveMistColor(baseColor);
        resolved.r = Mathf.Clamp01(resolved.r * overallBrightness);
        resolved.g = Mathf.Clamp01(resolved.g * overallBrightness);
        resolved.b = Mathf.Clamp01(resolved.b * overallBrightness);
        resolved.a = Mathf.Clamp01(resolved.a * layerDensity);

        int scaledMax = Mathf.Clamp(Mathf.RoundToInt(maxParticles * Mathf.Lerp(0.5f, 1.5f, Mathf.Clamp01(layerDensity * 0.5f))), 4, 150);

        var main = ps.main;
        main.startColor = resolved;
        main.maxParticles = scaledMax;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);

        var emission = ps.emission;
        emission.rateOverTime = (scaledMax / Mathf.Max(1f, avgLife)) * Mathf.Clamp(layerDensity, 0.25f, 2.5f);

        var vel = ps.velocityOverLifetime;
        vel.x = new ParticleSystem.MinMaxCurve(windVelocity.x * windMultiplier * 0.65f, windVelocity.x * windMultiplier * 1.35f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.08f, windVelocity.y * windMultiplier + 0.06f);
        vel.z = new ParticleSystem.MinMaxCurve(windVelocity.z * windMultiplier * 0.65f, windVelocity.z * windMultiplier * 1.35f);
    }

    private void BuildAllMistLayers()
    {
        // Tầng 1: Sương là là sát mặt đất
        if (mistPS == null)
        {
            mistPS = CreateMistLayer(
                "GroundMistParticles",
                localHeightY: mistHeightOffset,
                boxScale: new Vector3(areaRadius * 2f, 1.8f, areaRadius * 2f),
                color: ResolveMistColor(mistColor),
                maxParticles: maxMistParticles,
                minSize: minMistSize,
                maxSize: maxMistSize,
                lifetimeMin: 10f,
                lifetimeMax: 16f,
                windMultiplier: 1.0f,
                noiseStrength: 0.18f
            );
        }

        // Tầng 2: Sương bay lơ lửng ngang tháp canh & ngọn cây
        if (enableMidAirMist && midAirPS == null)
        {
            float midCenterY = (midAirHeightMin + midAirHeightMax) * 0.5f;
            float midHeightSpan = Mathf.Max(2f, midAirHeightMax - midAirHeightMin);
            midAirPS = CreateMistLayer(
                "MidAirMistParticles",
                localHeightY: midCenterY,
                boxScale: new Vector3(midAirRadius * 2f, midHeightSpan, midAirRadius * 2f),
                color: ResolveMistColor(midAirMistColor),
                maxParticles: maxMidAirParticles,
                minSize: minMidAirSize,
                maxSize: maxMidAirSize,
                lifetimeMin: 14f,
                lifetimeMax: 22f,
                windMultiplier: 1.35f,
                noiseStrength: 0.30f
            );
        }

        // Tầng 3: Mây sương mù bảng lảng trên cao (đỉnh núi & nền trời đêm)
        if (enableHighSkyMist && highSkyPS == null)
        {
            float highCenterY = (highSkyHeightMin + highSkyHeightMax) * 0.5f;
            float highHeightSpan = Mathf.Max(3f, highSkyHeightMax - highSkyHeightMin);
            highSkyPS = CreateMistLayer(
                "HighSkyMistParticles",
                localHeightY: highCenterY,
                boxScale: new Vector3(highSkyRadius * 2f, highHeightSpan, highSkyRadius * 2f),
                color: ResolveMistColor(highSkyMistColor),
                maxParticles: maxHighSkyParticles,
                minSize: minHighSkySize,
                maxSize: maxHighSkySize,
                lifetimeMin: 18f,
                lifetimeMax: 28f,
                windMultiplier: 1.85f,
                noiseStrength: 0.42f
            );
        }
    }

    private Color ResolveMistColor(Color baseCol)
    {
        if (!RenderSettings.fog || blendWithSceneFog <= 0.001f)
            return baseCol;

        // Nâng sáng nhẹ màu Fog để làn sương bay nổi bật nhẹ trên nền trời đêm
        Color fogTint = RenderSettings.fogColor * 1.45f;
        fogTint.r = Mathf.Clamp01(fogTint.r);
        fogTint.g = Mathf.Clamp01(fogTint.g);
        fogTint.b = Mathf.Clamp01(fogTint.b);

        Color blended = Color.Lerp(baseCol, fogTint, blendWithSceneFog);
        blended.a = baseCol.a;
        return blended;
    }

    private ParticleSystem CreateMistLayer(
        string childName,
        float localHeightY,
        Vector3 boxScale,
        Color color,
        int maxParticles,
        float minSize,
        float maxSize,
        float lifetimeMin,
        float lifetimeMax,
        float windMultiplier,
        float noiseStrength)
    {
        GameObject psObj = new GameObject(childName);
        psObj.transform.SetParent(transform, false);
        psObj.transform.localPosition = new Vector3(0f, localHeightY, 0f);

        ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        float avgLife = (lifetimeMin + lifetimeMax) * 0.5f;

        var main = ps.main;
        main.playOnAwake = false;
        main.duration = avgLife;
        main.loop = true;
        main.prewarm = true; // Có sẵn sương bay đầy đủ ngay từ giây đầu vào màn!
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = color;
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = maxParticles / avgLife;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = boxScale;

        // Gió thổi nhẹ cho làn sương trôi lờ mờ ngang qua chốt gác & sườn núi
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(windVelocity.x * windMultiplier * 0.65f, windVelocity.x * windMultiplier * 1.35f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.08f, windVelocity.y * windMultiplier + 0.06f);
        vel.z = new ParticleSystem.MinMaxCurve(windVelocity.z * windMultiplier * 0.65f, windVelocity.z * windMultiplier * 1.35f);

        // Nhiễu gió nhẹ giúp làn sương uốn lượn tự nhiên như sương núi thật
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = noiseStrength;
        noise.frequency = 0.14f;
        noise.scrollSpeed = 0.08f;
        noise.quality = ParticleSystemNoiseQuality.Low; // Cực nhẹ CPU

        // Xoay thật chậm tạo cảm giác cuộn sương tự nhiên
        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);

        // Hiện dần rồi tan dần cực mượt (không bao giờ bị giật bật/tắt đột ngột)
        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.25f),
                new GradientAlphaKey(1f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        // Dùng chung 1 Material URP Particles/Unlit để tối ưu Batching/FPS và không bị hồng/tím
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        if (r != null)
        {
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.maxParticleSize = 0.65f; // Chống lag overdraw GPU khi Player chạy xuyên qua cụm sương lớn!
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.material = GetSharedMistMaterial();
        }

        ps.Play();
        return ps;
    }

    private static Material GetSharedMistMaterial()
    {
        if (cachedMistMaterial != null) return cachedMistMaterial;

        // Dùng Sprites/Default để:
        // 1) Không bị Depth Texture OFF (Mobile URP) làm tàng hình như _SOFTPARTICLES_ON
        // 2) Không bị Scene Fog làm tối đen mất các tầng sương mây ở xa 30m-65m trên nền trời đêm
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return null;

        Material mat = new Material(shader);
        Texture2D tex = GetSoftMistCloudTexture();
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        mat.renderQueue = 3000;
        cachedMistMaterial = mat;
        return cachedMistMaterial;
    }

    /// <summary>
    /// Tạo texture đám mây sương mờ hữu cơ bằng 3 tầng Perlin Noise (fBM) + viền mềm (không lộ hình tròn/vuông)
    /// </summary>
    private static Texture2D GetSoftMistCloudTexture()
    {
        if (cachedCloudTex != null) return cachedCloudTex;

        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Hơi dẹt ngang để giống dải mây sương bay theo gió thay vì hình cầu tròn
                float nx = (x - half) / half;
                float ny = (y - half) / (half * 0.80f);
                float dist = Mathf.Sqrt(nx * nx + ny * ny);
                float radial = Mathf.Clamp01(1f - dist);
                radial = radial * radial * (3f - 2f * radial); // Smoothstep mềm viền

                float n1 = Mathf.PerlinNoise(x * 0.022f + 11.3f, y * 0.028f + 5.7f);
                float n2 = Mathf.PerlinNoise(x * 0.052f + 37.1f, y * 0.062f + 23.4f);
                float n3 = Mathf.PerlinNoise(x * 0.110f + 71.9f, y * 0.125f + 49.2f);
                float fbm = n1 * 0.55f + n2 * 0.30f + n3 * 0.15f;
                float cloud = Mathf.Clamp01(Mathf.InverseLerp(0.18f, 0.85f, fbm));

                float alpha = Mathf.Clamp01(radial * Mathf.Lerp(0.55f, 1.0f, cloud));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        cachedCloudTex = tex;
        return cachedCloudTex;
    }
}

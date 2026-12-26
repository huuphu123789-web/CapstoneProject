using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Điều khiển lính vác Bazooka (GuardLauncher):
/// Khi NPC Floating bị Execute và bay lên trời, GuardLauncher sẽ xoay người ngắm theo,
/// bắn tên lửa đuổi theo NPC Floating và phát nổ tung trên không!
/// </summary>
public class GuardLauncherController : MonoBehaviour
{
    public static GuardLauncherController Instance { get; private set; }

    [Header("=== THAM CHIẾU BAZOOKA (Tự động tìm nếu để trống) ===")]
    [Tooltip("Object chứa khẩu Bazooka (BazookaHolder)")]
    public Transform bazookaHolder;
    [Tooltip("Đầu đạn gắn trên nòng Bazooka (Bazooka_Rocket) — sẽ tạm ẩn khi bắn và clone làm đạn bay")]
    public GameObject loadedRocketVisual;
    [Tooltip("Điểm đầu nòng phóng tên lửa (để trống sẽ tự tính từ Bazooka_Rocket / BazookaHolder)")]
    public Transform muzzlePoint;

    [Header("=== THÔNG SỐ BẮN TÊN LỬA ===")]
    [Tooltip("Thời gian ngắm theo NPC Floating đang bay lên trước khi khai hỏa (giây)")]
    public float aimDelayBeforeFire = 1.25f;
    [Tooltip("Tốc độ bay của tên lửa đuổi theo mục tiêu (m/s)")]
    public float rocketSpeed = 24f;
    [Tooltip("Khoảng cách kích nổ khi tên lửa chạm mục tiêu (mét)")]
    public float detonationRadius = 1.15f;
    [Tooltip("Thời gian tối đa tên lửa bay trước khi tự kích nổ (chống kẹt)")]
    public float maxFlightTime = 4.0f;
    [Tooltip("Tốc độ xoay thân GuardLauncher hướng về mục tiêu")]
    public float turnSpeed = 6.5f;

    [Header("=== HIỆU ỨNG & ÂM THANH ===")]
    [Tooltip("Prefab hiệu ứng nổ tùy chọn (để trống sẽ tự tạo vụ nổ lửa + khói URP đẹp sẵn)")]
    public GameObject customExplosionPrefab;
    [Tooltip("Âm thanh bắn tên lửa Bazooka")]
    public AudioClip rocketLaunchSound;
    [Tooltip("Âm thanh vụ nổ khi tên lửa trúng NPC")]
    public AudioClip explosionSound;
    [Range(0f, 1.5f)] public float launchVolume = 1.0f;
    [Range(0f, 1.5f)] public float explosionVolume = 1.0f;
    [Tooltip("Độ rung camera khi tên lửa phát nổ")]
    public float explosionCameraShake = 0.35f;

    private Animator animator;
    private Transform spineBone;
    private Quaternion defaultRotation;
    private bool isEngaging = false;
    private Transform currentTarget;
    private float spineAimWeight = 0f;
    private AudioSource audioSource;

    void Awake()
    {
        Instance = this;
        defaultRotation = transform.rotation;
        animator = GetComponent<Animator>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 0.65f;
            audioSource.minDistance = 5f;
            audioSource.maxDistance = 60f;
        }

        AutoFindParts();
        LoadDefaultSounds();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void AutoFindParts()
    {
        Transform[] all = GetComponentsInChildren<Transform>(true);
        foreach (Transform t in all)
        {
            string n = t.name;
            if (bazookaHolder == null && n.Equals("BazookaHolder", StringComparison.OrdinalIgnoreCase))
                bazookaHolder = t;
            if (loadedRocketVisual == null && (n.Equals("Bazooka_Rocket", StringComparison.OrdinalIgnoreCase) || n.Equals("Bullet", StringComparison.OrdinalIgnoreCase)))
                loadedRocketVisual = t.gameObject;
            if (spineBone == null && n.Equals("Bip001 Spine1", StringComparison.OrdinalIgnoreCase))
                spineBone = t;
        }
    }

    private void LoadDefaultSounds()
    {
#if UNITY_EDITOR
        if (rocketLaunchSound == null)
            rocketLaunchSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/FreeWeaponSounds/GrenadeLauncher/GL_fire.wav");
        if (explosionSound == null)
            explosionSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/FreeWeaponSounds/GrenadeLauncher/GL_explosion.wav");
#endif
    }

    /// <summary>
    /// Tìm GuardLauncher trong Scene (tự động gắn script nếu Prefab trong Map chưa gắn sẵn).
    /// </summary>
    public static GuardLauncherController FindOrAttachLauncher()
    {
        if (Instance != null) return Instance;

        GuardLauncherController existing = FindAnyObjectByType<GuardLauncherController>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        // Tìm GameObject tên GuardLauncher trong Scene (ví dụ nằm trong Map.prefab)
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            Transform t = allTransforms[i];
            if (t != null && t.name.IndexOf("GuardLauncher", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                GuardLauncherController ctrl = t.gameObject.AddComponent<GuardLauncherController>();
                Instance = ctrl;
                return ctrl;
            }
        }

        return null;
    }

    /// <summary>
    /// Ra lệnh cho GuardLauncher ngắm và bắn tên lửa hạ gục NPC Floating đang bay lên trời!
    /// </summary>
    public static bool TryFireAtFloatingNPC(NPCFloatingBehavior floatingNPC, Action onDestroyedByRocket)
    {
        GuardLauncherController launcher = FindOrAttachLauncher();
        if (launcher == null || floatingNPC == null) return false;

        launcher.EngageFloatingTarget(floatingNPC, onDestroyedByRocket);
        return true;
    }

    public void EngageFloatingTarget(NPCFloatingBehavior floatingNPC, Action onDestroyedByRocket)
    {
        if (floatingNPC == null) return;
        StopAllCoroutines();
        StartCoroutine(EngageAndFireRoutine(floatingNPC, onDestroyedByRocket));
    }

    private IEnumerator EngageAndFireRoutine(NPCFloatingBehavior floatingNPC, Action onDestroyedByRocket)
    {
        isEngaging = true;
        Transform targetRoot = floatingNPC.transform.root != null ? floatingNPC.transform.root : floatingNPC.transform;
        currentTarget = targetRoot;

        // Chuyển sang tư thế ngắm bắn
        PlayAnimState("AimIdle");

        // Giai đoạn 1: Xoay người ngắm theo NPC Floating đang bay lên trời
        float aimTimer = 0f;
        while (aimTimer < aimDelayBeforeFire && currentTarget != null)
        {
            aimTimer += Time.deltaTime;
            spineAimWeight = Mathf.MoveTowards(spineAimWeight, 1f, Time.deltaTime * 3.5f);
            RotateBodyToward(currentTarget.position);
            yield return null;
        }

        if (currentTarget == null)
        {
            FinishEngagement();
            onDestroyedByRocket?.Invoke();
            yield break;
        }

        // Giai đoạn 2: KHAI HỎA BAZOOKA!
        PlayAnimState("Shoot");
        PlayOneShotSound(rocketLaunchSound, launchVolume);

        Vector3 spawnPos = GetMuzzleWorldPosition();
        Vector3 aimPos = GetTargetCenter(currentTarget);
        Vector3 initialDir = (aimPos - spawnPos).normalized;
        if (initialDir.sqrMagnitude < 0.001f) initialDir = transform.forward;

        // Tạm ẩn đầu đạn trên nòng súng (tạo cảm giác đạn vừa bay khỏi ống)
        if (loadedRocketVisual != null)
            loadedRocketVisual.SetActive(false);

        // Chớp lửa đầu nòng Bazooka
        SpawnMuzzleBlast(spawnPos, initialDir);

        // Tạo quả tên lửa 3D bay đuổi theo NPC Floating
        GameObject rocketObj = CreateFlyingRocket(spawnPos, initialDir);

        float flightElapsed = 0f;
        Vector3 lastKnownTargetPos = aimPos;
        bool hitTarget = false;

        while (flightElapsed < maxFlightTime)
        {
            flightElapsed += Time.deltaTime;

            if (currentTarget != null)
            {
                lastKnownTargetPos = GetTargetCenter(currentTarget);
                RotateBodyToward(lastKnownTargetPos);
            }

            Vector3 toTarget = lastKnownTargetPos - rocketObj.transform.position;
            float dist = toTarget.magnitude;

            if (dist <= detonationRadius)
            {
                hitTarget = true;
                break;
            }

            // Tên lửa tăng tốc mượt và bám đuổi mục tiêu đang bay vòng / bay lên
            float currentSpeed = Mathf.Lerp(rocketSpeed * 0.65f, rocketSpeed * 1.35f, Mathf.Clamp01(flightElapsed / 0.6f));
            Vector3 desiredDir = toTarget.normalized;
            rocketObj.transform.forward = Vector3.Slerp(rocketObj.transform.forward, desiredDir, Time.deltaTime * 10f);
            rocketObj.transform.position += rocketObj.transform.forward * (currentSpeed * Time.deltaTime);

            // Kiểm tra va chạm vượt quá trong frame
            if (Vector3.Distance(rocketObj.transform.position, lastKnownTargetPos) <= detonationRadius)
            {
                hitTarget = true;
                break;
            }

            yield return null;
        }

        // Giai đoạn 3: PHÁT NỔ TRÊN KHÔNG!
        Vector3 explosionPos = hitTarget ? lastKnownTargetPos : rocketObj.transform.position;
        if (rocketObj != null) Destroy(rocketObj);

        SpawnExplosion(explosionPos);
        PlayOneShotSound(explosionSound, explosionVolume);
        TriggerExplosionCameraShake();

        Debug.Log($"🚀💥 [GuardLauncherController] Tên lửa Bazooka đã bắn trúng và thổi bay NPC Floating tại {explosionPos}!");

        // Báo cho NPC Floating & NPCInspectionManager biết NPC đã bị bắn nổ tung
        if (floatingNPC != null)
        {
            floatingNPC.TriggerShotDownByRocket();
        }
        onDestroyedByRocket?.Invoke();

        // Giữ tư thế một nhịp rồi hạ súng, nạp lại đạn trên nòng và quay về hướng canh gác ban đầu
        yield return new WaitForSeconds(0.9f);
        if (loadedRocketVisual != null)
            loadedRocketVisual.SetActive(true);

        PlayAnimState("Idel");
        currentTarget = null;

        float returnTimer = 0f;
        while (returnTimer < 1.2f)
        {
            returnTimer += Time.deltaTime;
            spineAimWeight = Mathf.MoveTowards(spineAimWeight, 0f, Time.deltaTime * 3.0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, defaultRotation, Time.deltaTime * 4.5f);
            yield return null;
        }

        FinishEngagement();
    }

    void LateUpdate()
    {
        // Ngẩng phần thân trên / vai lên hướng về NPC Floating đang bay cao trên trời
        if (spineAimWeight > 0.01f && spineBone != null && currentTarget != null)
        {
            Vector3 toTarget = GetTargetCenter(currentTarget) - spineBone.position;
            float flatDist = new Vector2(toTarget.x, toTarget.z).magnitude;
            if (flatDist > 0.1f)
            {
                float pitchAngle = Mathf.Atan2(toTarget.y, flatDist) * Mathf.Rad2Deg;
                pitchAngle = Mathf.Clamp(pitchAngle, -15f, 55f);
                Quaternion pitchRot = Quaternion.AngleAxis(-pitchAngle * spineAimWeight, transform.right);
                spineBone.rotation = pitchRot * spineBone.rotation;
            }
        }
    }

    private void FinishEngagement()
    {
        isEngaging = false;
        currentTarget = null;
        spineAimWeight = 0f;
        transform.rotation = defaultRotation;
        if (loadedRocketVisual != null)
            loadedRocketVisual.SetActive(true);
    }

    private void RotateBodyToward(Vector3 worldPos)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * turnSpeed);
    }

    private Vector3 GetMuzzleWorldPosition()
    {
        if (muzzlePoint != null) return muzzlePoint.position;
        if (loadedRocketVisual != null) return loadedRocketVisual.transform.position + transform.forward * 0.35f;
        if (bazookaHolder != null) return bazookaHolder.position + transform.forward * 0.55f + Vector3.up * 0.1f;
        return transform.position + Vector3.up * 1.45f + transform.forward * 0.6f;
    }

    private Vector3 GetTargetCenter(Transform target)
    {
        if (target == null) return transform.position + transform.forward * 10f + Vector3.up * 5f;
        return target.position + Vector3.up * 1.15f;
    }

    private void PlayAnimState(string stateName)
    {
        if (animator == null) return;
        int hash = Animator.StringToHash(stateName);
        if (animator.HasState(0, hash))
        {
            animator.CrossFade(hash, 0.15f);
        }
    }

    private void PlayOneShotSound(AudioClip clip, float volume)
    {
        if (clip == null) return;
        if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(clip);
        }
        else if (audioSource != null)
        {
            audioSource.PlayOneShot(clip, volume);
        }
    }

    private void TriggerExplosionCameraShake()
    {
        if (explosionCameraShake <= 0f) return;
        CameraShake shaker = CameraShake.instance != null ? CameraShake.instance : FindAnyObjectByType<CameraShake>();
        if (shaker != null)
        {
            shaker.Shake(0.45f, explosionCameraShake);
        }
    }

    private GameObject CreateFlyingRocket(Vector3 spawnPos, Vector3 forwardDir)
    {
        GameObject rocketRoot = new GameObject("Bazooka_FlyingRocket");
        rocketRoot.transform.position = spawnPos;
        rocketRoot.transform.rotation = Quaternion.LookRotation(forwardDir);

        // Clone đầu đạn từ Bazooka_Rocket nếu có (giữ nguyên mesh & material URP)
        if (loadedRocketVisual != null)
        {
            GameObject visual = Instantiate(loadedRocketVisual, rocketRoot.transform);
            visual.name = "RocketMesh";
            visual.SetActive(true);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * 1.25f;
        }
        else
        {
            GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            fallback.transform.SetParent(rocketRoot.transform, false);
            fallback.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            fallback.transform.localScale = new Vector3(0.12f, 0.35f, 0.12f);
            Collider col = fallback.GetComponent<Collider>();
            if (col != null) Destroy(col);
        }

        // Ánh sáng cam rực ở đuôi tên lửa
        GameObject lightObj = new GameObject("RocketFlameLight");
        lightObj.transform.SetParent(rocketRoot.transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 0f, -0.35f);
        Light rocketLight = lightObj.AddComponent<Light>();
        rocketLight.type = LightType.Point;
        rocketLight.color = new Color(1f, 0.55f, 0.12f);
        rocketLight.intensity = 6f;
        rocketLight.range = 10f;

        // Vệt khói + lửa phản lực phía sau tên lửa (dùng shader URP Particles/Unlit không bao giờ tím)
        GameObject trailObj = new GameObject("RocketExhaustTrail");
        trailObj.transform.SetParent(rocketRoot.transform, false);
        trailObj.transform.localPosition = new Vector3(0f, 0f, -0.3f);

        ParticleSystem ps = trailObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 5f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.2f, 0.95f), new Color(0.85f, 0.85f, 0.85f, 0.7f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 85f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(0f, 180f, 0f);

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 0.75f, 0.2f), 0f),
                new GradientColorKey(new Color(0.9f, 0.35f, 0.08f), 0.3f),
                new GradientColorKey(new Color(0.35f, 0.35f, 0.35f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.6f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colLife.color = g;

        var sizeLife = ps.sizeOverLifetime;
        sizeLife.enabled = true;
        sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2.2f));

        ApplyURPParticleMaterial(ps, additive: false);
        ps.Play();

        return rocketRoot;
    }

    private void SpawnMuzzleBlast(Vector3 pos, Vector3 dir)
    {
        GameObject blast = new GameObject("Bazooka_MuzzleBlast");
        blast.transform.position = pos;
        blast.transform.rotation = Quaternion.LookRotation(dir);

        ParticleSystem ps = blast.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = false;
        main.duration = 0.3f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.38f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 10f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
        main.startColor = new Color(1f, 0.65f, 0.2f, 0.95f);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 22) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 32f;
        shape.radius = 0.12f;

        ApplyURPParticleMaterial(ps, additive: true);
        ps.Play();
        Destroy(blast, 1.2f);
    }

    private void SpawnExplosion(Vector3 pos)
    {
        if (customExplosionPrefab != null)
        {
            GameObject fx = Instantiate(customExplosionPrefab, pos, Quaternion.identity);
            Destroy(fx, 5f);
            return;
        }

        // Tạo vụ nổ URP hoàn chỉnh: cầu lửa + tia lửa + đám khói + chớp sáng điểm
        GameObject expRoot = new GameObject("Bazooka_ExplosionFX");
        expRoot.transform.position = pos;

        // 1. Cầu lửa chính (Fireball)
        GameObject fireObj = new GameObject("Fireball");
        fireObj.transform.SetParent(expRoot.transform, false);
        ParticleSystem firePs = fireObj.AddComponent<ParticleSystem>();
        firePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var fMain = firePs.main;
        fMain.playOnAwake = false;
        fMain.duration = 0.5f;
        fMain.loop = false;
        fMain.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.85f);
        fMain.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 9.5f);
        fMain.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.6f);
        fMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.35f, 1f), new Color(1f, 0.35f, 0.05f, 1f));
        var fEmit = firePs.emission;
        fEmit.rateOverTime = 0f;
        fEmit.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 45) });
        var fShape = firePs.shape;
        fShape.shapeType = ParticleSystemShapeType.Sphere;
        fShape.radius = 0.45f;
        var fCol = firePs.colorOverLifetime;
        fCol.enabled = true;
        Gradient fg = new Gradient();
        fg.SetKeys(
            new GradientColorKey[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.05f), 0.35f),
                new GradientColorKey(new Color(0.25f, 0.06f, 0.02f), 1f)
            },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        fCol.color = fg;
        var fSize = firePs.sizeOverLifetime;
        fSize.enabled = true;
        fSize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.4f, 1f, 1.8f));
        ApplyURPParticleMaterial(firePs, additive: true);
        firePs.Play();

        // 2. Tia lửa văng ra xung quanh (Sparks)
        GameObject sparkObj = new GameObject("Sparks");
        sparkObj.transform.SetParent(expRoot.transform, false);
        ParticleSystem sparkPs = sparkObj.AddComponent<ParticleSystem>();
        sparkPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sMain = sparkPs.main;
        sMain.playOnAwake = false;
        sMain.duration = 0.4f;
        sMain.loop = false;
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(9f, 20f);
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
        sMain.gravityModifier = 1.4f;
        sMain.startColor = new Color(1f, 0.8f, 0.3f, 1f);
        var sEmit = sparkPs.emission;
        sEmit.rateOverTime = 0f;
        sEmit.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 55) });
        var sShape = sparkPs.shape;
        sShape.shapeType = ParticleSystemShapeType.Sphere;
        sShape.radius = 0.3f;
        ApplyURPParticleMaterial(sparkPs, additive: true);
        sparkPs.Play();

        // 3. Đám khói đen bốc lên (Smoke)
        GameObject smokeObj = new GameObject("Smoke");
        smokeObj.transform.SetParent(expRoot.transform, false);
        ParticleSystem smokePs = smokeObj.AddComponent<ParticleSystem>();
        smokePs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var smMain = smokePs.main;
        smMain.playOnAwake = false;
        smMain.duration = 0.8f;
        smMain.loop = false;
        smMain.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
        smMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.5f);
        smMain.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
        smMain.gravityModifier = -0.18f;
        smMain.startColor = new Color(0.18f, 0.18f, 0.18f, 0.82f);
        var smEmit = smokePs.emission;
        smEmit.rateOverTime = 0f;
        smEmit.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0.05f, 30) });
        var smShape = smokePs.shape;
        smShape.shapeType = ParticleSystemShapeType.Sphere;
        smShape.radius = 0.8f;
        var smCol = smokePs.colorOverLifetime;
        smCol.enabled = true;
        Gradient smg = new Gradient();
        smg.SetKeys(
            new GradientColorKey[] { new GradientColorKey(new Color(0.25f, 0.22f, 0.2f), 0f), new GradientColorKey(new Color(0.08f, 0.08f, 0.08f), 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.85f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        smCol.color = smg;
        ApplyURPParticleMaterial(smokePs, additive: false);
        smokePs.Play();

        // 4. Chớp sáng vụ nổ (tự giảm dần)
        GameObject flashObj = new GameObject("ExplosionFlashLight");
        flashObj.transform.SetParent(expRoot.transform, false);
        Light flashLight = flashObj.AddComponent<Light>();
        flashLight.type = LightType.Point;
        flashLight.color = new Color(1f, 0.65f, 0.2f);
        flashLight.intensity = 22f;
        flashLight.range = 28f;
        StartCoroutine(FadeOutLightRoutine(flashLight, 0.55f));

        Destroy(expRoot, 3.5f);
    }

    private IEnumerator FadeOutLightRoutine(Light l, float duration)
    {
        if (l == null) yield break;
        float startIntensity = l.intensity;
        float t = 0f;
        while (t < duration && l != null)
        {
            t += Time.deltaTime;
            l.intensity = Mathf.Lerp(startIntensity, 0f, t / duration);
            yield return null;
        }
        if (l != null) l.intensity = 0f;
    }

    private static Texture2D cachedSoftCircleTex;

    private static void ApplyURPParticleMaterial(ParticleSystem ps, bool additive)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        if (r == null) return;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return;

        Material mat = new Material(shader);
        mat.SetTexture("_BaseMap", GetSoftCircleTexture());
        mat.SetFloat("_Surface", 1f); // Transparent
        if (additive)
        {
            mat.SetFloat("_Blend", 2f); // Additive
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        }
        else
        {
            mat.SetFloat("_Blend", 0f); // Alpha
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        r.material = mat;
    }

    private static Texture2D GetSoftCircleTexture()
    {
        if (cachedSoftCircleTex != null) return cachedSoftCircleTex;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        cachedSoftCircleTex = tex;
        return cachedSoftCircleTex;
    }
}

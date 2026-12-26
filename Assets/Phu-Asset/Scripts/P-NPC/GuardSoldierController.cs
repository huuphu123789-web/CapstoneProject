using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Điều khiển 2 lính gác (GuardSolider & GuardSolider (1)) tại chốt kiểm tra:
/// 1. Mặc định đứng gác tại vị trí ban đầu (GuardIdel).
/// 2. Khi NPC tới điểm kiểm tra -> 2 lính chạy tới 2 bên đầu NPC (GuardRun) rồi dí súng vào đầu NPC (AimIdel).
/// 3. Nếu Player bấm APPROVE -> hạ súng (AimToDown), chạy về vị trí canh gác (GuardRun) -> đứng gác (GuardIdel).
/// 4. Nếu Player bấm EXECUTE -> nổ súng bắn hạ NPC (GuardShoot + tiếng súng + tia lửa nòng), sau đó hạ súng và quay về vị trí canh gác!
/// </summary>
public class GuardSoldierController : MonoBehaviour
{
    public static readonly List<GuardSoldierController> AllGuards = new List<GuardSoldierController>();

    [Header("=== TỐC ĐỘ DI CHUYỂN & KHOẢNG CÁCH NGẮM ===")]
    [Tooltip("Tốc độ chạy của lính gác khi tiến lại NPC và quay về vị trí gác")]
    public float runSpeed = 3.2f;

    [Tooltip("Tốc độ xoay người hướng về mục tiêu")]
    public float rotateSpeed = 8.5f;

    [Tooltip("Khoảng cách lính gác dừng lại để dí súng vào đầu NPC (mét)")]
    public float aimDistanceFromNPC = 2.05f;

    [Tooltip("Độ lệch sang 2 bên trái/phải của NPC để 2 lính không đứng chồng lên nhau")]
    public float sideSpreadAngle = 42f;

    [Tooltip("Tắt (mặc định) để dùng trực tiếp Base Offset trên NavMeshAgent -> chạy cực mượt, không bao giờ giật")]
    public bool autoSnapBaseOffsetToGround = false;

    [Header("=== TÊN STATE TRONG ANIMATOR (GuardSoldierController.controller) ===")]
    public string idleStateName = "GuardIdel";
    public string runStateName = "GuardRun";
    public string aimIdleStateName = "AimIdel";
    public string shootStateName = "GuardShoot";
    public string aimToDownStateName = "AimToDown";

    [Header("=== CĂN CHỈNH NGẮM ĐÚNG ĐẦU NPC ===")]
    [Tooltip("Tự động đo hướng nòng súng từ tay phải -> tay trái để xoay nòng súng chĩa thẳng vào đầu NPC")]
    public bool autoAlignRifleToNPCHead = true;

    [Tooltip("Chiều cao bù nếu NPC không có bone Head (mặc định 1.62m ngang đầu người)")]
    public float fallbackHeadHeight = 1.62f;

    [Tooltip("Chỉnh thêm góc xoay ngang (Yaw) nếu muốn tinh chỉnh nhẹ góc chĩa súng (độ)")]
    public float extraAimYawOffset = 0f;

    [Tooltip("Chỉnh thêm góc ngẩng/cúi nòng súng (Pitch) nếu muốn chĩa cao/thấp hơn (độ)")]
    public float extraAimPitchOffset = 0f;

    [Header("=== ÂM THANH & HIỆU ỨNG BẮN ===")]
    public AudioClip gunshotClip;
    [Range(0f, 1f)] public float gunshotVolume = 0.9f;
    [Range(0f, 1f)] public float guardVoiceVolume = 1.0f;

    private static AudioClip[] aimVoiceClips;
    private static AudioClip[] execVoiceClips;
    private static AudioClip[] clearVoiceClips;
    private static bool voiceClipsLoaded = false;
    private static int lastAimIdx = -1;
    private static int lastExecIdx = -1;
    private static int lastClearIdx = -1;

    private Animator animator;
    private NavMeshAgent navAgent;
    private AudioSource audioSource;
    private Light muzzleFlashLight;
    private Transform muzzleAttachPoint;
    private Transform rightHandBone;
    private Transform leftHandBone;
    private Transform upperSpineBone;

    private Vector3 postPosition;
    private Quaternion postRotation;
    private float baseGroundY;
    private float footBottomLocalOffset = 0f;

    private Coroutine activeRoutine;
    private Transform currentAimTarget;
    private Transform cachedTargetHeadBone;
    private string currentAnimState = "";
    private bool isActivelyAiming = false;
    private float smoothedAimYawCorrection = 0f;
    private float smoothedAimPitchCorrection = 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureGuardsInitializedInScene(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AllGuards.RemoveAll(g => g == null);
        EnsureGuardsInitializedInScene(scene);
    }

    public static void EnsureGuardsInitializedInScene(Scene scene)
    {
        string lower = scene.name.ToLowerInvariant();
        if (string.IsNullOrEmpty(lower) || lower.Contains("menu") || lower.Contains("loading") ||
            lower.Contains("goodend") || lower.Contains("badend"))
            return;

        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
        int attachedCount = 0;
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null) continue;
            string n = t.name.ToLowerInvariant();
            if (n.StartsWith("guardsolider") || n.StartsWith("guardsoldier"))
            {
                if (t.GetComponent<GuardSoldierController>() == null)
                {
                    t.gameObject.AddComponent<GuardSoldierController>();
                    attachedCount++;
                }
            }
        }

        if (attachedCount > 0)
        {
            Debug.Log($"[GuardSoldierController] Đã tự động gắn điều khiển cho {attachedCount} lính gác (GuardSolider)!");
        }
    }

    public static bool HasActiveGuards()
    {
        AllGuards.RemoveAll(g => g == null);
        return AllGuards.Count > 0;
    }

    /// <summary>
    /// Ra lệnh cho toàn bộ lính gác tiến lại dí súng vào đầu NPC vừa tới điểm kiểm tra
    /// + 1 lính ngẫu nhiên quát uy hiếp ("Freeze!", "Don't move!", "Who are you?!", "Hold your ground!").
    /// </summary>
    public static void CommandAllAimAtNPC(Transform npcTransform)
    {
        AllGuards.RemoveAll(g => g == null);
        if (npcTransform == null || AllGuards.Count == 0) return;

        EnsureGuardVoicesLoaded();
        int speakerIdx = UnityEngine.Random.Range(0, AllGuards.Count);

        for (int i = 0; i < AllGuards.Count; i++)
        {
            AllGuards[i].AimAtNPC(npcTransform, i, AllGuards.Count, shouldShoutOnAim: (i == speakerIdx));
        }
    }

    /// <summary>
    /// Ra lệnh cho toàn bộ lính gác hạ súng và chạy về vị trí canh gác ban đầu (khi Approve hoặc NPC rời đi).
    /// </summary>
    public static void CommandAllReturnToPost(bool isApproved = false)
    {
        AllGuards.RemoveAll(g => g == null);
        if (AllGuards.Count == 0) return;

        if (isApproved)
        {
            EnsureGuardVoicesLoaded();
            int speakerIdx = UnityEngine.Random.Range(0, AllGuards.Count);
            AllGuards[speakerIdx].PlayRandomGuardVoice(clearVoiceClips, ref lastClearIdx);
        }

        for (int i = 0; i < AllGuards.Count; i++)
        {
            AllGuards[i].ReturnToPost();
        }
    }

    /// <summary>
    /// Ra lệnh cho toàn bộ lính gác nổ súng xử bắn NPC (khi Execute), gọi onShotImpact tại khoảnh khắc đạn trúng,
    /// rồi tự hạ súng và chạy về vị trí canh gác.
    /// </summary>
    public static void CommandAllExecuteNPC(GameObject npcObj, Action onShotImpact)
    {
        AllGuards.RemoveAll(g => g == null);
        if (AllGuards.Count == 0)
        {
            onShotImpact?.Invoke();
            return;
        }

        EnsureGuardVoicesLoaded();
        int speakerIdx = UnityEngine.Random.Range(0, AllGuards.Count);
        AllGuards[speakerIdx].PlayRandomGuardVoice(execVoiceClips, ref lastExecIdx);

        Transform target = npcObj != null ? npcObj.transform : null;
        bool impactFired = false;
        Action fireOnce = () =>
        {
            if (impactFired) return;
            impactFired = true;
            onShotImpact?.Invoke();
        };

        for (int i = 0; i < AllGuards.Count; i++)
        {
            float stagger = 0.28f + i * 0.09f; // Chờ tiếng hô "Open fire!" 0.28s rồi 2 phát súng nối tiếp nhau!
            AllGuards[i].ExecuteNPC(target, stagger, i == 0 ? fireOnce : null);
        }
    }

    private static void EnsureGuardVoicesLoaded()
    {
        if (voiceClipsLoaded) return;
        voiceClipsLoaded = true;

#if UNITY_EDITOR
        aimVoiceClips = LoadVoiceSeries("Assets/Phu-Asset/Audio/GuardVoice/Guard_Aim_", 8);
        execVoiceClips = LoadVoiceSeries("Assets/Phu-Asset/Audio/GuardVoice/Guard_Exec_", 4);
        clearVoiceClips = LoadVoiceSeries("Assets/Phu-Asset/Audio/GuardVoice/Guard_Clear_", 3);
#endif
    }

#if UNITY_EDITOR
    private static AudioClip[] LoadVoiceSeries(string prefix, int count)
    {
        List<AudioClip> list = new List<AudioClip>(count);
        for (int i = 1; i <= count; i++)
        {
            AudioClip clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>($"{prefix}{i:00}.wav");
            if (clip != null) list.Add(clip);
        }
        return list.ToArray();
    }
#endif

    private void PlayRandomGuardVoice(AudioClip[] pool, ref int lastIndex)
    {
        if (pool == null || pool.Length == 0) return;
        int idx = UnityEngine.Random.Range(0, pool.Length);
        if (pool.Length > 1 && idx == lastIndex)
        {
            idx = (idx + 1) % pool.Length;
        }
        lastIndex = idx;

        AudioClip clip = pool[idx];
        if (clip == null) return;

        if (audioSource != null)
        {
            // Âm thanh lính gác quát vang rền rõ ràng kiểu FBI / SWAT ngoài chốt gác
            audioSource.spatialBlend = 0.25f;
            audioSource.PlayOneShot(clip, guardVoiceVolume);
        }
        else if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(clip);
        }
    }

    private void Awake()
    {
        if (!AllGuards.Contains(this)) AllGuards.Add(this);

        postPosition = transform.position;
        postRotation = transform.rotation;
        baseGroundY = transform.position.y;

        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.applyRootMotion = false;
        }

        // Nếu lính gác có Rigidbody -> khóa Kinematic để trọng lực không giằng co với NavMeshAgent
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        // Đo chính xác khoảng cách từ pivot gốc tới lòng bàn chân thật của model (tránh lún hoặc lơ lửng)
        footBottomLocalOffset = ComputeFootBottomOffset();

        // Dùng NavMeshAgent để 2 lính gác tự né tường, bốt gác, hàng rào (không đi xuyên tường!)
        navAgent = GetComponent<NavMeshAgent>();
        if (navAgent == null)
        {
            navAgent = gameObject.AddComponent<NavMeshAgent>();
            navAgent.radius = 0.35f;
            navAgent.height = 1.8f;
            navAgent.baseOffset = 0f;
            navAgent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }
        navAgent.speed = runSpeed;
        navAgent.angularSpeed = 540f;
        navAgent.acceleration = 20f;
        navAgent.autoBraking = true;
        navAgent.stoppingDistance = 0.15f;

        if (!navAgent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit startHit, 3.0f, NavMesh.AllAreas))
        {
            navAgent.Warp(startHit.position);
        }
        if (autoSnapBaseOffsetToGround)
        {
            SnapBaseOffsetToVisualGround(immediate: true);
        }
        postPosition = transform.position;
        baseGroundY = transform.position.y;

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0.85f;
        audioSource.minDistance = 4f;
        audioSource.maxDistance = 35f;

        if (gunshotClip == null)
        {
            gunshotClip = Resources.Load<AudioClip>("tieng_sung_ban_1_phat");
            if (gunshotClip == null)
                gunshotClip = Resources.Load<AudioClip>("TaskSound/tieng_sung_ban_1_phat-www_tiengdong_com");
        }

        SetupMuzzleFlashLight();
    }

    private void Start()
    {
        PlayState(idleStateName, 0.05f);
    }

    private void OnDestroy()
    {
        AllGuards.Remove(this);
    }

    private void SetupMuzzleFlashLight()
    {
        // Tìm xương tay phải (cò súng), tay trái (đầu nòng) và xương ngực trên để căn súng chĩa chuẩn vào đầu NPC
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            string n = children[i].name.ToLowerInvariant();
            if (rightHandBone == null && (n == "bip001 r hand" || n.Contains("r hand") || n.Contains("righthand")))
                rightHandBone = children[i];
            else if (leftHandBone == null && (n == "bip001 l hand" || n.Contains("l hand") || n.Contains("lefthand")))
                leftHandBone = children[i];
            else if (n == "bip001 spine2" || n == "bip001 spine1" || n.Contains("upperchest") || n == "spine2")
                upperSpineBone = children[i];
        }

        if (upperSpineBone == null)
        {
            for (int i = 0; i < children.Length; i++)
            {
                string n = children[i].name.ToLowerInvariant();
                if (n.Contains("spine") || n.Contains("chest"))
                {
                    upperSpineBone = children[i];
                    break;
                }
            }
        }

        muzzleAttachPoint = leftHandBone != null ? leftHandBone : (rightHandBone != null ? rightHandBone : transform);

        GameObject lightGO = new GameObject("GuardMuzzleFlash");
        lightGO.transform.SetParent(muzzleAttachPoint, false);
        lightGO.transform.localPosition = muzzleAttachPoint == transform
            ? new Vector3(0.25f, 1.45f, 0.65f)
            : new Vector3(0f, 0.04f, 0.25f);

        muzzleFlashLight = lightGO.AddComponent<Light>();
        muzzleFlashLight.type = LightType.Point;
        muzzleFlashLight.color = new Color(1f, 0.72f, 0.25f);
        muzzleFlashLight.range = 7f;
        muzzleFlashLight.intensity = 6f;
        muzzleFlashLight.enabled = false;
    }

    private Transform FindHeadBone(Transform npcRoot)
    {
        if (npcRoot == null) return null;
        Transform[] all = npcRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            string n = all[i].name.ToLowerInvariant();
            if (n == "bip001 head" || n == "head" || n.EndsWith(":head") || n.EndsWith("_head"))
                return all[i];
        }
        return null;
    }

    private Vector3 GetTargetHeadPosition()
    {
        if (cachedTargetHeadBone != null)
            return cachedTargetHeadBone.position;
        if (currentAimTarget != null)
            return currentAimTarget.position + Vector3.up * fallbackHeadHeight;
        return transform.position + transform.forward * 2f + Vector3.up * fallbackHeadHeight;
    }

    private float ComputeFootBottomOffset()
    {
        Renderer[] rends = GetComponentsInChildren<Renderer>(true);
        if (rends == null || rends.Length == 0) return 0f;
        float minY = float.MaxValue;
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null || !rends[i].enabled) continue;
            if (rends[i].bounds.min.y < minY) minY = rends[i].bounds.min.y;
        }
        if (minY == float.MaxValue) return 0f;
        // Khoảng lệch từ pivot (transform.position.y) tới đáy giày (thường ~0 nếu pivot ở chân, hoặc âm nếu pivot ở giữa người)
        return Mathf.Clamp(minY - transform.position.y, -1.2f, 0.5f);
    }

    private void SnapBaseOffsetToVisualGround(bool immediate)
    {
        if (navAgent == null || !navAgent.enabled || !navAgent.isOnNavMesh) return;

        // Bắn raycast xuống mặt đất thật dưới chân (bỏ qua chính lính gác, NPC và Player)
        Vector3 rayOrigin = new Vector3(transform.position.x, transform.position.y + 1.3f, transform.position.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 4.0f, ~0, QueryTriggerInteraction.Ignore);
        float bestGroundY = float.MinValue;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<NPCBaseBehavior>() != null || c.GetComponentInParent<PlayerController>() != null) continue;
            if (c.GetComponentInParent<GuardSoldierController>() != null || c.GetComponentInParent<DogCompanionController>() != null) continue;

            if (hits[i].point.y <= transform.position.y + 0.9f && hits[i].point.y > bestGroundY)
            {
                bestGroundY = hits[i].point.y;
            }
        }

        if (bestGroundY == float.MinValue) return;

        float navMeshY = transform.position.y - navAgent.baseOffset;
        float desiredBaseOffset = Mathf.Clamp((bestGroundY - footBottomLocalOffset) - navMeshY, -1.0f, 1.0f);
        navAgent.baseOffset = immediate
            ? desiredBaseOffset
            : Mathf.Lerp(navAgent.baseOffset, desiredBaseOffset, Time.deltaTime * 14f);
        baseGroundY = bestGroundY - footBottomLocalOffset;
    }

    private void LateUpdate()
    {
        if (autoSnapBaseOffsetToGround)
        {
            SnapBaseOffsetToVisualGround(immediate: false);
        }

        if (!autoAlignRifleToNPCHead || !isActivelyAiming || currentAimTarget == null)
        {
            smoothedAimYawCorrection = Mathf.Lerp(smoothedAimYawCorrection, 0f, Time.deltaTime * 8f);
            smoothedAimPitchCorrection = Mathf.Lerp(smoothedAimPitchCorrection, 0f, Time.deltaTime * 8f);
            return;
        }

        Vector3 headPos = GetTargetHeadPosition();
        Vector3 rifleOrigin = rightHandBone != null ? rightHandBone.position : (transform.position + Vector3.up * 1.45f);

        // Tính hướng nòng súng thực tế từ tay phải (tay cầm cò) -> tay trái (đỡ nòng súng)
        Vector3 actualRifleDir = (rightHandBone != null && leftHandBone != null && (leftHandBone.position - rightHandBone.position).sqrMagnitude > 0.002f)
            ? (leftHandBone.position - rightHandBone.position).normalized
            : transform.forward;

        Vector3 desiredDir = (headPos - rifleOrigin).normalized;

        // 1. Khử lệch góc ngang (Yaw) của animation Mixamo để nòng súng chĩa THẲNG vào đầu NPC
        Vector3 flatActual = new Vector3(actualRifleDir.x, 0f, actualRifleDir.z);
        Vector3 flatDesired = new Vector3(desiredDir.x, 0f, desiredDir.z);
        if (flatActual.sqrMagnitude > 0.0001f && flatDesired.sqrMagnitude > 0.0001f)
        {
            float yawErr = Vector3.SignedAngle(flatActual.normalized, flatDesired.normalized, Vector3.up) + extraAimYawOffset;
            yawErr = Mathf.Clamp(yawErr, -55f, 55f);
            smoothedAimYawCorrection = Mathf.Lerp(smoothedAimYawCorrection, yawErr, Time.deltaTime * 10f);
            transform.Rotate(0f, smoothedAimYawCorrection * Time.deltaTime * 6f, 0f, Space.World);
        }

        // 2. Chỉnh góc ngẩng/cúi thân trên (Pitch) để nòng súng nhắm đúng tầm ĐẦU NPC (không bị thấp xuống ngực)
        if (upperSpineBone != null)
        {
            float actualPitch = Mathf.Asin(Mathf.Clamp(actualRifleDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float desiredPitch = Mathf.Asin(Mathf.Clamp(desiredDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float pitchDelta = Mathf.Clamp((desiredPitch - actualPitch) + extraAimPitchOffset, -28f, 28f);
            smoothedAimPitchCorrection = Mathf.Lerp(smoothedAimPitchCorrection, pitchDelta, Time.deltaTime * 10f);

            // Xoay nhẹ quanh trục ngang (right) tính theo hướng ngắm về đầu NPC
            Vector3 rightAxis = Vector3.Cross(Vector3.up, flatDesired.normalized);
            if (rightAxis.sqrMagnitude > 0.0001f)
            {
                upperSpineBone.Rotate(rightAxis.normalized, -smoothedAimPitchCorrection, Space.World);
            }
        }
    }

    public void AimAtNPC(Transform npcTransform, int guardIndex, int totalGuards, bool shouldShoutOnAim = false)
    {
        if (npcTransform == null) return;
        currentAimTarget = npcTransform;
        cachedTargetHeadBone = FindHeadBone(npcTransform);
        isActivelyAiming = false;
        StartNewRoutine(ApproachAndAimRoutine(npcTransform, guardIndex, totalGuards, shouldShoutOnAim));
    }

    public void ReturnToPost()
    {
        currentAimTarget = null;
        cachedTargetHeadBone = null;
        isActivelyAiming = false;
        StartNewRoutine(ReturnToPostRoutine());
    }

    public void ExecuteNPC(Transform npcTransform, float staggerDelay, Action onShotImpact)
    {
        if (npcTransform != null)
        {
            currentAimTarget = npcTransform;
            cachedTargetHeadBone = FindHeadBone(npcTransform);
        }
        StartNewRoutine(ExecuteAndReturnRoutine(currentAimTarget, staggerDelay, onShotImpact));
    }

    private void StartNewRoutine(IEnumerator routine)
    {
        if (activeRoutine != null) StopCoroutine(activeRoutine);
        if (navAgent != null && navAgent.enabled && navAgent.isOnNavMesh)
        {
            navAgent.isStopped = true;
            navAgent.ResetPath();
        }
        activeRoutine = StartCoroutine(routine);
    }

    private IEnumerator ApproachAndAimRoutine(Transform npcTransform, int guardIndex, int totalGuards, bool shouldShoutOnAim)
    {
        // Tính vị trí đứng áp sát phía của chính lính gác này để 2 lính không cắt ngang nhau
        Vector3 npcPos = npcTransform.position;
        Vector3 dirFromNPCToPost = postPosition - npcPos;
        dirFromNPCToPost.y = 0f;
        if (dirFromNPCToPost.sqrMagnitude < 0.01f)
        {
            dirFromNPCToPost = (guardIndex % 2 == 0) ? npcTransform.right : -npcTransform.right;
        }
        dirFromNPCToPost.Normalize();

        // Nếu 2 lính đứng gần cùng một hướng -> tách nhẹ sang 2 cánh trái/phải
        if (totalGuards >= 2)
        {
            float angleSign = (guardIndex % 2 == 0) ? -1f : 1f;
            dirFromNPCToPost = Quaternion.Euler(0f, angleSign * (sideSpreadAngle * 0.4f), 0f) * dirFromNPCToPost;
        }

        Vector3 aimStandPos = npcPos + dirFromNPCToPost * Mathf.Max(1.0f, aimDistanceFromNPC);
        aimStandPos.y = baseGroundY;

        // 1. Chạy tới vị trí ngắm (GuardRun)
        if (Vector3.Distance(new Vector3(transform.position.x, baseGroundY, transform.position.z), aimStandPos) > 0.25f)
        {
            PlayState(runStateName, 0.15f);
            yield return MoveToPositionRoutine(aimStandPos, 0.2f);
        }

        // 2. Xoay thẳng mặt vào NPC và giơ súng dí vào đầu (AimIdel) + quát uy hiếp ngẫu nhiên!
        PlayState(aimIdleStateName, 0.18f);
        isActivelyAiming = true;
        if (shouldShoutOnAim)
        {
            PlayRandomGuardVoice(aimVoiceClips, ref lastAimIdx);
        }

        // Giữ tư thế ngắm theo đầu NPC cho đến khi có lệnh Approve hoặc Execute
        while (currentAimTarget != null)
        {
            if (!autoAlignRifleToNPCHead)
            {
                RotateTowardPosition(currentAimTarget.position, rotateSpeed);
            }
            yield return null;
        }
        isActivelyAiming = false;
    }

    private IEnumerator ExecuteAndReturnRoutine(Transform npcTransform, float staggerDelay, Action onShotImpact)
    {
        isActivelyAiming = true;
        // Nếu lính vẫn đang chạy dở trên đường tới -> dừng lại và hướng thẳng vào đầu NPC để bắn luôn
        if (npcTransform != null)
        {
            float alignTime = 0f;
            while (alignTime < 0.22f && npcTransform != null)
            {
                alignTime += Time.deltaTime;
                if (!autoAlignRifleToNPCHead)
                {
                    RotateTowardPosition(npcTransform.position, rotateSpeed * 1.8f);
                }
                yield return null;
            }
        }

        if (staggerDelay > 0f)
        {
            yield return new WaitForSeconds(staggerDelay);
        }

        // 1. Bắn súng (GuardShoot) + tiếng súng + tia lửa đầu nòng
        PlayState(shootStateName, 0.06f, forceRestart: true);
        PlayGunshotFX();

        // Đợi đúng nhịp đạn chạm mục tiêu (0.18s)
        yield return new WaitForSeconds(0.18f);
        onShotImpact?.Invoke();

        // Giữ tư thế bắn thêm 1 nhịp cho đẹp
        yield return new WaitForSeconds(0.65f);

        // 2. Hạ súng xuống (AimToDown) rồi chạy về vị trí canh gác ban đầu
        isActivelyAiming = false;
        currentAimTarget = null;
        cachedTargetHeadBone = null;
        yield return ReturnToPostRoutine();
    }

    private IEnumerator ReturnToPostRoutine()
    {
        // 1. Hạ súng (AimToDown) nếu đang giơ súng hoặc vừa bắn
        if (currentAnimState == aimIdleStateName || currentAnimState == shootStateName)
        {
            PlayState(aimToDownStateName, 0.15f);
            yield return new WaitForSeconds(0.45f);
        }

        // 2. Chạy về điểm canh gác (GuardRun)
        Vector3 flatPos = new Vector3(transform.position.x, baseGroundY, transform.position.z);
        Vector3 targetPost = new Vector3(postPosition.x, baseGroundY, postPosition.z);
        if (Vector3.Distance(flatPos, targetPost) > 0.15f)
        {
            PlayState(runStateName, 0.15f);
            yield return MoveToPositionRoutine(targetPost, 0.12f);
        }

        if (navAgent == null || !navAgent.isOnNavMesh)
        {
            transform.position = postPosition;
        }

        // 3. Xoay lại đúng hướng gác ban đầu và đứng gác (GuardIdel)
        PlayState(idleStateName, 0.2f);
        float rotTimer = 0f;
        while (rotTimer < 0.7f && Quaternion.Angle(transform.rotation, postRotation) > 1.5f)
        {
            rotTimer += Time.deltaTime;
            transform.rotation = Quaternion.Slerp(transform.rotation, postRotation, Time.deltaTime * rotateSpeed);
            yield return null;
        }
        transform.rotation = postRotation;
    }

    private IEnumerator MoveToPositionRoutine(Vector3 targetPos, float stopDist)
    {
        // Ưu tiên 1: Di chuyển bằng NavMeshAgent để tự tìm đường vòng qua tường / bốt gác / hàng rào
        if (navAgent != null && navAgent.enabled)
        {
            if (!navAgent.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit warpHit, 2.5f, NavMesh.AllAreas))
            {
                navAgent.Warp(warpHit.position);
            }

            if (navAgent.isOnNavMesh)
            {
                Vector3 navTarget = targetPos;
                if (NavMesh.SamplePosition(targetPos, out NavMeshHit destHit, 2.5f, NavMesh.AllAreas))
                {
                    navTarget = destHit.position;
                }

                navAgent.speed = runSpeed;
                navAgent.stoppingDistance = Mathf.Max(0.1f, stopDist);
                navAgent.updateRotation = true;
                navAgent.isStopped = false;
                navAgent.SetDestination(navTarget);

                float safetyTimer = 0f;
                while (safetyTimer < 14f)
                {
                    safetyTimer += Time.deltaTime;
                    if (!navAgent.pathPending && navAgent.remainingDistance <= navAgent.stoppingDistance + 0.08f)
                    {
                        break;
                    }
                    yield return null;
                }

                if (navAgent.isOnNavMesh)
                {
                    navAgent.isStopped = true;
                    navAgent.updateRotation = false;
                    navAgent.ResetPath();
                }
                yield break;
            }
        }

        // Fallback nếu khu vực chưa bake NavMesh: di chuyển có kiểm tra va chạm Collider tường (SphereCast) để không đi xuyên tường
        float fallbackTimer = 0f;
        while (fallbackTimer < 12f)
        {
            fallbackTimer += Time.deltaTime;
            Vector3 cur = transform.position;
            Vector3 delta = targetPos - cur;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist <= stopDist) break;

            Vector3 dir = delta / dist;
            float step = Mathf.Min(dist, runSpeed * Time.deltaTime);

            // Kiểm tra tường phía trước ở ngang ngực
            Vector3 chestOrigin = new Vector3(cur.x, baseGroundY + 1.0f, cur.z);
            if (Physics.SphereCast(chestOrigin, 0.35f, dir, out RaycastHit wallHit, step + 0.25f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!wallHit.collider.transform.IsChildOf(transform) &&
                    (currentAimTarget == null || !wallHit.collider.transform.IsChildOf(currentAimTarget)))
                {
                    // Trượt dọc theo bề mặt tường thay vì đi xuyên qua
                    Vector3 slideDir = Vector3.ProjectOnPlane(dir, wallHit.normal);
                    slideDir.y = 0f;
                    if (slideDir.sqrMagnitude > 0.001f)
                        dir = slideDir.normalized;
                    else
                        break;
                }
            }

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotateSpeed);
            transform.position = new Vector3(cur.x + dir.x * step, baseGroundY, cur.z + dir.z * step);
            yield return null;
        }
    }

    private void RotateTowardPosition(Vector3 worldPos, float speed)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * speed);
    }

    private void PlayState(string stateName, float fadeDuration, bool forceRestart = false)
    {
        if (animator == null || string.IsNullOrEmpty(stateName)) return;
        if (!forceRestart && currentAnimState == stateName) return;

        int hash = Animator.StringToHash(stateName);
        if (animator.HasState(0, hash))
        {
            animator.CrossFadeInFixedTime(hash, fadeDuration, 0, 0f);
            currentAnimState = stateName;
        }
    }

    private void PlayGunshotFX()
    {
        if (audioSource != null && gunshotClip != null)
        {
            audioSource.PlayOneShot(gunshotClip, gunshotVolume);
        }
        else if (AudioManager.instance != null && gunshotClip != null)
        {
            AudioManager.instance.PlaySFX(gunshotClip);
        }

        if (muzzleFlashLight != null)
        {
            StartCoroutine(FlashMuzzleRoutine());
        }
    }

    private IEnumerator FlashMuzzleRoutine()
    {
        muzzleFlashLight.enabled = true;
        yield return new WaitForSeconds(0.07f);
        if (muzzleFlashLight != null) muzzleFlashLight.enabled = false;
    }
}

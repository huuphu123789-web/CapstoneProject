using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cutscene ngắn khi người chơi đã lấy đủ Súng + Đèn pin + Đạn và mở cửa kho đi ra ngoài:
/// - Chuyển góc nhìn mượt sang Camera quay cảnh chiếc xe đưa đón người tị nạn chạy tới gần NPC_SpawnPoint rồi phanh dừng lại.
/// - Hiện viền đen điện ảnh (letterbox) + lời tự nhủ của Player.
/// - Kết thúc cutscene -> trả lại điều khiển cho Player và tự động gọi NPCInspectionManager bắt đầu lượt kiểm tra NPC #01!
///
/// Cách setup nhanh trong Scene:
/// 1. Tạo 1 Empty GameObject đặt ngay ngoài cửa kho đạn, gắn BoxCollider (tick Is Trigger) + script này.
/// 2. Kéo chiếc xe tải (vd: old_truck) vào `truckTransform`.
/// 3. Tạo 2 Empty làm điểm xuất phát (`truckStartPoint`) và điểm dừng gần `NPC_SpawnPoint` (`truckStopPoint`).
/// 4. (Tùy chọn) Tạo 1 Camera riêng góc quay đẹp nhìn ra đường/xe rồi kéo vào `cutsceneCamera` (nếu để trống script tự tạo camera ngắm thẳng vào xe!).
/// </summary>
public class RefugeeTruckArrivalCutscene : MonoBehaviour
{
    [Header("=== ĐIỀU KIỆN KÍCH HOẠT ===")]
    [Tooltip("Yêu cầu đã lấy đủ Súng + Đèn pin + Đạn (nếu có đặt trong scene) mới kích hoạt cutscene khi đi ra khỏi kho")]
    public bool requireEquipmentPrepared = true;

    [Tooltip("Yêu cầu đã nghe xong điện thoại Chỉ Huy")]
    public bool requirePhoneCallDone = true;

    [Tooltip("(Tùy chọn) Kéo cửa kho đạn vào đây nếu muốn kích hoạt ngay khi mở cửa (hoặc đặt BoxCollider IsTrigger ngay ngoài cửa)")]
    public DoorInteractable storageDoor;

    [Header("=== XE ĐƯA ĐÓN NGƯỜI TỊ NẠN ===")]
    [Tooltip("GameObject chiếc xe đưa đón người tị nạn (ví dụ: old_truck)")]
    public Transform truckTransform;

    [Tooltip("Điểm xe bắt đầu chạy từ xa (nếu để trống sẽ tự lấy vị trí lùi lại 28m so với điểm dừng)")]
    public Transform truckStartPoint;

    [Tooltip("Điểm xe phanh dừng lại gần NPC_SpawnPoint (nếu để trống sẽ giữ vị trí hiện tại của xe)")]
    public Transform truckStopPoint;

    [Tooltip("Thời gian xe chạy tới và phanh dừng (giây)")]
    public float driveDuration = 4.2f;

    [Tooltip("Thời gian giữ góc quay sau khi xe dừng hẳn (giây)")]
    public float holdAfterStopDuration = 2.0f;

    [Tooltip("Ẩn chiếc xe trước khi cutscene bắt đầu, khi chạy cutscene mới cho xe xuất hiện lao tới")]
    public bool hideTruckUntilCutscene = true;

    [Header("=== GÓC QUAY CAMERA CUTSCENE ===")]
    [Tooltip("(Tùy chọn) Camera riêng đặt sẵn góc quay đẹp nhìn ra xe. Nếu để trống script sẽ tự đặt Camera ngắm vào xe từ hướng bốt gác.")]
    public Camera cutsceneCamera;

    [Tooltip("Camera cutscene có tự động lia mắt dõi theo chiếc xe đang chạy tới không")]
    public bool trackTruckWithCamera = true;

    [Tooltip("Độ cao tâm nhìn trên thân xe (mét)")]
    public float lookAtHeightOffset = 1.6f;

    [Header("=== ÂM THANH XE (TÙY CHỌN) ===")]
    public AudioClip truckEngineClip;
    public AudioClip truckBrakeClip;

    public static bool IsPlayingCutscene { get; private set; }
    public static bool HasCompletedCutscene { get; private set; }

    private bool hasTriggered = false;
    private bool doorWasOpenAtPrep = false;
    private Vector3 savedStopPos;
    private Quaternion savedStopRot;
    private AudioSource truckAudioSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetCutsceneState()
    {
        IsPlayingCutscene = false;
        HasCompletedCutscene = false;
    }

    private void Start()
    {
        HasCompletedCutscene = false;
        IsPlayingCutscene = false;

        if (cutsceneCamera != null)
        {
            cutsceneCamera.enabled = false;
            AudioListener al = cutsceneCamera.GetComponent<AudioListener>();
            if (al != null) al.enabled = false;
        }

        if (truckTransform != null)
        {
            savedStopPos = truckStopPoint != null ? truckStopPoint.position : truckTransform.position;
            // Luôn giữ đúng góc xoay thẳng đứng thực tế của model xe (tránh bị dựng đứng khi model FBX xoay trục -90°)
            savedStopRot = truckTransform.rotation;

            // Nếu load lại từ Continue và cutscene xe tị nạn đã chạy xong trước đó -> đặt xe đậu sẵn ở điểm dừng, KHÔNG chạy lại cutscene!
            if (SaveSlotManager.IsContinueTruckDone())
            {
                hasTriggered = true;
                HasCompletedCutscene = true;
                truckTransform.gameObject.SetActive(true);
                truckTransform.position = savedStopPos;
                truckTransform.rotation = savedStopRot;
                return;
            }

            if (hideTruckUntilCutscene)
            {
                truckTransform.gameObject.SetActive(false);
            }
        }
        else if (SaveSlotManager.IsContinueTruckDone())
        {
            hasTriggered = true;
            HasCompletedCutscene = true;
        }
    }

    private void Update()
    {
        if (hasTriggered) return;
        if (!IsPrepReady()) return;

        // Nếu người chơi gắn storageDoor -> phát hiện khoảnh khắc cửa kho vừa được mở sau khi lấy đủ đồ
        if (storageDoor != null)
        {
            // Kiểm tra cửa mở bằng góc xoay thay đổi hoặc collider trigger
            // (Ưu tiên Trigger Zone đặt ngay ngoài cửa kho để đi ra ngoài mới quay camera!)
            if (!doorWasOpenAtPrep && GetComponent<Collider>() == null)
            {
                // Nếu không có Trigger Zone, kiểm tra góc xoay cửa > 20 độ
                if (Quaternion.Angle(storageDoor.transform.localRotation, Quaternion.identity) > 20f)
                {
                    doorWasOpenAtPrep = true;
                    TriggerCutscene();
                }
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasTriggered) return;
        if (!other.CompareTag("Player") && other.GetComponentInParent<PlayerController>() == null) return;
        if (!IsPrepReady()) return;

        TriggerCutscene();
    }

    private bool IsPrepReady()
    {
        if (requirePhoneCallDone && Night1CommanderPhone.Instance != null && !Night1CommanderPhone.Instance.HasCompletedCall)
        {
            return false;
        }

        if (!requireEquipmentPrepared) return true;

        bool hasFlashlight = !HasPickupInScene(EquipmentPickupType.Flashlight)
                          || EquipmentPickup.HasPickedUpFlashlight
                          || (TaskManager.instance != null && TaskManager.instance.hasFlashlight);

        if (PlayerGun.DisableGunSystem)
        {
            return hasFlashlight;
        }

        bool hasGun = EquipmentPickup.HasPickedUpGun
                   || (TaskManager.instance != null && TaskManager.instance.hasGun)
                   || NPCWeirdBehaviors.IsAnyPlayerGunDrawn();

        bool hasAmmo = !HasPickupInScene(EquipmentPickupType.Ammo)
                    || EquipmentPickup.HasPickedUpAmmo
                    || PlayerGun.storedAmmo > 0;

        if (!hasAmmo)
        {
            PlayerGun g = PlayerGun.GetPlayerGun();
            if (g != null && g.CurrentAmmo > 0) hasAmmo = true;
        }

        return hasGun && hasFlashlight && hasAmmo;
    }

    private static bool HasPickupInScene(EquipmentPickupType type)
    {
        EquipmentPickup[] pickups = FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include);
        for (int i = 0; i < pickups.Length; i++)
        {
            if (pickups[i] != null && pickups[i].equipmentType == type)
                return true;
        }
        return false;
    }

    [ContextMenu("Test Chạy Cutscene Xe Tị Nạn Ngay")]
    public void TriggerCutscene()
    {
        if (hasTriggered) return;
        hasTriggered = true;
        StartCoroutine(PlayTruckArrivalRoutine());
    }

    private IEnumerator PlayTruckArrivalRoutine()
    {
        IsPlayingCutscene = true;
        Debug.Log("[RefugeeTruckArrivalCutscene] Bắt đầu cutscene xe đưa đón người tị nạn chạy tới gần NPC_SpawnPoint!");

        // 1. Khóa điều khiển nhân vật tạm thời & ẩn sạch chữ gợi ý tương tác [E]
        SetPlayerControlEnabled(false);

        // 2. Chuẩn bị chiếc xe ở vị trí xuất phát (giữ nguyên góc xoay nằm ngang chuẩn của model xe, KHÔNG ghi đè bằng LookRotation!)
        Vector3 stopPos = truckStopPoint != null ? truckStopPoint.position : savedStopPos;
        Quaternion stopRot = savedStopRot;
        Vector3 startPos = truckStartPoint != null
            ? truckStartPoint.position
            : stopPos - (stopRot * Vector3.forward) * 26f;

        if (truckTransform != null)
        {
            truckTransform.gameObject.SetActive(true);
            truckTransform.position = startPos;
            truckTransform.rotation = stopRot;

            // Bật đèn pha của xe nếu có
            Light[] lights = truckTransform.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) lights[i].enabled = true;
            }

            // Tự động nạp tiếng động cơ xe tải nếu Inspector chưa kéo tay
            if (truckEngineClip == null)
            {
                truckEngineClip = Resources.Load<AudioClip>("Audio/TruckEngine");
#if UNITY_EDITOR
                if (truckEngineClip == null)
                    truckEngineClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Nghia Asset/Scenes/sound/freesound_community-big-truck-engine-64992.mp3");
#endif
            }

            if (truckEngineClip != null)
            {
                truckAudioSource = truckTransform.GetComponent<AudioSource>();
                if (truckAudioSource == null) truckAudioSource = truckTransform.gameObject.AddComponent<AudioSource>();
                truckAudioSource.spatialBlend = 0.25f;
                truckAudioSource.minDistance = 8f;
                truckAudioSource.maxDistance = 65f;
                truckAudioSource.loop = true;
                truckAudioSource.clip = truckEngineClip;
                truckAudioSource.pitch = 1.06f;
                truckAudioSource.volume = 0.72f;
                truckAudioSource.Play();
            }
        }

        // 3. Tạo viền đen điện ảnh (Letterbox) + kích hoạt Camera Cutscene
        GameObject letterboxCanvas = CreateLetterboxUI(out RectTransform topBar, out RectTransform bottomBar);
        StartCoroutine(AnimateLetterbox(topBar, bottomBar, show: true, duration: 0.45f));

        Camera activeCutCam = cutsceneCamera;
        GameObject tempCamGO = null;
        if (activeCutCam == null)
        {
            // Tự tạo camera tạm đặt từ góc nhìn người chơi hướng thẳng về phía xe tị nạn
            tempCamGO = new GameObject("TempTruckCutsceneCamera");
            activeCutCam = tempCamGO.AddComponent<Camera>();
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                tempCamGO.transform.position = mainCam.transform.position;
                tempCamGO.transform.rotation = mainCam.transform.rotation;
                activeCutCam.fieldOfView = 52f;
                activeCutCam.nearClipPlane = mainCam.nearClipPlane;
                activeCutCam.farClipPlane = mainCam.farClipPlane;
            }
        }

        float prevDepth = activeCutCam.depth;
        activeCutCam.depth = 25f;
        activeCutCam.enabled = true;

        // 4. Cho xe chạy mượt từ startPos -> stopPos (giảm tốc dần như đạp phanh) và camera lia theo xe
        float elapsed = 0f;
        float dur = Mathf.Max(0.5f, driveDuration);
        bool brakePlayed = false;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / dur);
            // Ease-out cubic: lao tới nhanh rồi hãm phanh dừng êm
            float eased = 1f - Mathf.Pow(1f - u, 3f);

            if (truckTransform != null)
            {
                truckTransform.position = Vector3.Lerp(startPos, stopPos, eased);

                if (!brakePlayed && u >= 0.72f && truckBrakeClip != null)
                {
                    brakePlayed = true;
                    if (AudioManager.instance != null) AudioManager.instance.PlaySFX(truckBrakeClip);
                    else if (truckAudioSource != null) truckAudioSource.PlayOneShot(truckBrakeClip, 0.9f);
                }

                if (trackTruckWithCamera && activeCutCam != null)
                {
                    Vector3 targetLook = truckTransform.position + Vector3.up * lookAtHeightOffset;
                    Quaternion desiredRot = Quaternion.LookRotation((targetLook - activeCutCam.transform.position).normalized, Vector3.up);
                    activeCutCam.transform.rotation = Quaternion.Slerp(activeCutCam.transform.rotation, desiredRot, Time.deltaTime * 4.5f);
                }
            }

            yield return null;
        }

        if (truckTransform != null)
        {
            truckTransform.position = stopPos;
            truckTransform.rotation = stopRot;
        }

        if (truckAudioSource != null && truckAudioSource.isPlaying)
        {
            truckAudioSource.Stop();
        }

        // Hiện lời tự nhủ ngắn + phát giọng Player khi thấy xe tị nạn dừng lại
        EquipmentPickup.PlayPlayerSelfLine(
            "Assets/Phu-Asset/Audio/PlayerVoice/Player_TruckArrived.wav",
            "The refugee transport just pulled up... Time to get back to the booth.",
            "Xe chở người tị nạn tới rồi... Về bốt gác bắt đầu kiểm tra thôi."
        );

        // 5. Giữ khung hình 1 nhịp sau khi xe dừng hẳn
        float holdElapsed = 0f;
        while (holdElapsed < holdAfterStopDuration)
        {
            holdElapsed += Time.deltaTime;
            if (trackTruckWithCamera && truckTransform != null && activeCutCam != null)
            {
                Vector3 targetLook = truckTransform.position + Vector3.up * lookAtHeightOffset;
                Quaternion desiredRot = Quaternion.LookRotation((targetLook - activeCutCam.transform.position).normalized, Vector3.up);
                activeCutCam.transform.rotation = Quaternion.Slerp(activeCutCam.transform.rotation, desiredRot, Time.deltaTime * 3.0f);
            }
            yield return null;
        }

        // 6. Đóng viền đen & trả lại Camera chính + quyền điều khiển cho Player
        yield return StartCoroutine(AnimateLetterbox(topBar, bottomBar, show: false, duration: 0.4f));

        if (tempCamGO != null)
        {
            Destroy(tempCamGO);
        }
        else if (activeCutCam != null)
        {
            activeCutCam.depth = prevDepth;
            activeCutCam.enabled = false;
        }

        if (letterboxCanvas != null) Destroy(letterboxCanvas);

        IsPlayingCutscene = false;
        HasCompletedCutscene = true;
        SetPlayerControlEnabled(true);
        SaveSlotManager.SaveCurrentGame();

        // 7. Bắt đầu cho NPC #01 từ chỗ xe / NPC_SpawnPoint đi vào bốt gác!
        if (NPCInspectionManager.instance != null && !NPCInspectionManager.instance.isInspectionActive)
        {
            NPCInspectionManager.instance.StartGateInspection();
        }
    }

    private void OnDestroy()
    {
        IsPlayingCutscene = false;
    }

    private void SetPlayerControlEnabled(bool enabled)
    {
        PlayerController[] pcs = FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude);
        for (int i = 0; i < pcs.Length; i++) if (pcs[i] != null) pcs[i].enabled = enabled;

        PlayerBodyRotator[] rots = FindObjectsByType<PlayerBodyRotator>(FindObjectsInactive.Exclude);
        for (int i = 0; i < rots.Length; i++) if (rots[i] != null) rots[i].enabled = enabled;

        CinemachineInputAxisController[] cmCtrls = FindObjectsByType<CinemachineInputAxisController>(FindObjectsInactive.Include);
        for (int i = 0; i < cmCtrls.Length; i++) if (cmCtrls[i] != null) cmCtrls[i].enabled = enabled;
    }

    private GameObject CreateLetterboxUI(out RectTransform topBar, out RectTransform bottomBar)
    {
        GameObject root = new GameObject("CutsceneLetterboxCanvas");
        Canvas c = root.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 140;

        CanvasScaler s = root.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920f, 1080f);

        GameObject topGO = new GameObject("TopBar");
        topGO.transform.SetParent(root.transform, false);
        topBar = topGO.AddComponent<RectTransform>();
        topBar.anchorMin = new Vector2(0f, 1f);
        topBar.anchorMax = new Vector2(1f, 1f);
        topBar.pivot = new Vector2(0.5f, 1f);
        topBar.sizeDelta = new Vector2(0f, 0f);
        topGO.AddComponent<Image>().color = Color.black;

        GameObject botGO = new GameObject("BottomBar");
        botGO.transform.SetParent(root.transform, false);
        bottomBar = botGO.AddComponent<RectTransform>();
        bottomBar.anchorMin = new Vector2(0f, 0f);
        bottomBar.anchorMax = new Vector2(1f, 0f);
        bottomBar.pivot = new Vector2(0.5f, 0f);
        bottomBar.sizeDelta = new Vector2(0f, 0f);
        botGO.AddComponent<Image>().color = Color.black;

        return root;
    }

    private IEnumerator AnimateLetterbox(RectTransform topBar, RectTransform bottomBar, bool show, float duration)
    {
        float startH = show ? 0f : 115f;
        float endH = show ? 115f : 0f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float u = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float h = Mathf.Lerp(startH, endH, u * u * (3f - 2f * u));
            if (topBar != null) topBar.sizeDelta = new Vector2(0f, h);
            if (bottomBar != null) bottomBar.sizeDelta = new Vector2(0f, h);
            yield return null;
        }
        if (topBar != null) topBar.sizeDelta = new Vector2(0f, endH);
        if (bottomBar != null) bottomBar.sizeDelta = new Vector2(0f, endH);
    }
}

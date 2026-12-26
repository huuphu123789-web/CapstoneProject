using System.Collections;
using UnityEngine;

/// <summary>
/// Loại vật phẩm trang bị có thể nhặt trực tiếp bằng phím E.
/// </summary>
public enum EquipmentPickupType
{
    Flashlight,
    Gun,
    Ammo
}

/// <summary>
/// Script gắn trực tiếp lên Model 3D của Đèn Pin hoặc Súng (trong ngăn kéo / trên mặt bàn tủ).
/// Kế thừa Interactable (Phú-Asset).
/// - Khi người chơi nhìn thẳng vào Model: Hiện "[E] - Take Flashlight" hoặc "[E] - Take Gun".
/// - Khi nhấn E: Tự động mở khóa trang bị cho Player, phát âm thanh, biến mất khỏi tủ và cập nhật Task HUD.
/// </summary>
public class EquipmentPickup : Interactable
{
    [Header("=== LOẠI TRANG BỊ ===")]
    [Tooltip("Chọn loại trang bị: Flashlight (Đèn pin), Gun (Súng), hoặc Ammo (Hộp đạn)")]
    public EquipmentPickupType equipmentType = EquipmentPickupType.Flashlight;

    [Tooltip("(Dành cho Ammo) Số viên đạn nhận được khi nhặt")]
    public int ammoCount = 3;

    [Header("=== ÂM THANH & HIỆU ỨNG ===")]
    [Tooltip("Âm thanh khi nhặt món đồ")]
    public AudioClip pickupSound;
    public AudioSource localAudioSource;

    [Header("=== PREFAB SÚNG DỰ PHÒNG ===")]
    [Tooltip("(Dành cho Gun) Prefab súng gắn vào Camera nếu Scene chưa có sẵn")]
    public GameObject gunPrefab;

    [Header("=== CẤU HÌNH VÙNG TƯƠNG TÁC (BOX COLLIDER) ===")]
    [Tooltip("Tự động tính Center và Size để BoxCollider ôm trọn chính xác Mesh (kể cả khi mesh bị lệch pivot con)")]
    public bool autoFitBoxCollider = true;

    public static bool HasPickedUpFlashlight { get; private set; }
    public static bool HasPickedUpGun { get; private set; }
    public static bool HasPickedUpAmmo { get; private set; }
    private static bool hasSpokenReadyLine = false;

    public static void MarkFlashlightPickedUpByShortcut()
    {
        HasPickedUpFlashlight = true;
        hasSpokenReadyLine = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetPickupTracking()
    {
        HasPickedUpFlashlight = false;
        HasPickedUpGun = false;
        HasPickedUpAmmo = false;
        hasSpokenReadyLine = false;
    }

    private void OnEnable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoadedReset;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoadedReset;
    }

    private void OnDestroy()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoadedReset;
    }

    private static void OnSceneLoadedReset(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        ResetPickupTracking();
    }

    private bool RestoreFromContinueSaveIfNeeded()
    {
        // Nếu đang load lại từ Continue và người chơi đã nhặt vật phẩm này trước khi Save -> tự trang bị lại & ẩn model trong tủ/kho!
        if (!SaveSlotManager.IsLoadingFromContinue) return false;

        if (equipmentType == EquipmentPickupType.Flashlight && SaveSlotManager.IsContinueHasFlashlight())
        {
            HasPickedUpFlashlight = true;
            FlashlightController fController = FindAnyObjectByType<FlashlightController>(FindObjectsInactive.Include);
            if (fController != null) fController.EquipFlashlight(turnOnImmediately: false);
            if (TaskManager.instance != null) TaskManager.instance.hasFlashlight = true;
            gameObject.SetActive(false);
            return true;
        }
        else if (equipmentType == EquipmentPickupType.Gun && SaveSlotManager.IsContinueHasGun())
        {
            HasPickedUpGun = true;
            PlayerGun gun = PlayerGun.GetPlayerGun();
            if (gun != null)
            {
                gun.HasGun = true;
                gun.SetAmmo(SaveSlotManager.GetContinueAmmoCount());
            }
            if (TaskManager.instance != null) TaskManager.instance.hasGun = true;
            gameObject.SetActive(false);
            return true;
        }
        else if (equipmentType == EquipmentPickupType.Ammo && SaveSlotManager.GetContinueAmmoCount() > 0)
        {
            HasPickedUpAmmo = true;
            hasSpokenReadyLine = true;
            PlayerGun.storedAmmo = SaveSlotManager.GetContinueAmmoCount();
            PlayerGun gun = PlayerGun.GetPlayerGun();
            if (gun != null) gun.SetAmmo(SaveSlotManager.GetContinueAmmoCount());
            gameObject.SetActive(false);
            return true;
        }
        return false;
    }

    void Awake()
    {
        // Đã bỏ hệ thống Súng & Đạn -> tự ẩn toàn bộ vật phẩm Gun / Ammo trong Scene
        if (PlayerGun.DisableGunSystem && (equipmentType == EquipmentPickupType.Gun || equipmentType == EquipmentPickupType.Ammo))
        {
            gameObject.SetActive(false);
            return;
        }

        // 1. Tự động kiểm tra và gắn BoxCollider khớp chuẩn xác với Renderers (kể cả khi mesh bị lệch pivot con)
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null)
        {
            Collider col = GetComponent<Collider>();
            if (col == null && GetComponentInChildren<Collider>() == null)
            {
                box = gameObject.AddComponent<BoxCollider>();
            }
        }

        if (box != null)
        {
            if (autoFitBoxCollider)
            {
                FitBoxColliderToMesh(box);
            }
            box.isTrigger = false;
        }

        // 2. Thiết lập AudioSource
        if (localAudioSource == null)
        {
            localAudioSource = GetComponent<AudioSource>();
            if (localAudioSource == null)
            {
                localAudioSource = gameObject.AddComponent<AudioSource>();
                localAudioSource.spatialBlend = 1f; // Âm thanh 3D tại vị trí vật phẩm
                localAudioSource.playOnAwake = false;
            }
        }
    }

    [ContextMenu("Fit BoxCollider to Mesh")]
    public void ManualFitBoxCollider()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box == null) box = gameObject.AddComponent<BoxCollider>();
        FitBoxColliderToMesh(box);
    }

    void Reset()
    {
        promptMessage = (equipmentType == EquipmentPickupType.Flashlight) ? "Take Flashlight" : (equipmentType == EquipmentPickupType.Gun ? "Take Gun" : "Take Ammo");
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null) FitBoxColliderToMesh(box);
    }

    void OnValidate()
    {
        if (!autoFitBoxCollider) return;
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
        {
            FitBoxColliderToMesh(box);
        }
    }

    void Start()
    {
        if (RestoreFromContinueSaveIfNeeded()) return;

        // Đảm bảo BoxCollider luôn ôm trọn đúng vị trí mesh thực tế
        if (autoFitBoxCollider)
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                FitBoxColliderToMesh(box);
            }
        }

        // Thiết lập câu nhắc nhở tương tác theo loại đồ
        if (string.IsNullOrEmpty(promptMessage) || promptMessage == "Interact")
        {
            promptMessage = (equipmentType == EquipmentPickupType.Flashlight) ? "Take Flashlight" : (equipmentType == EquipmentPickupType.Gun ? "Take Gun" : "Take Ammo");
        }
    }

    /// <summary>
    /// Tự động căn chỉnh BoxCollider bao bọc chuẩn xác toàn bộ Mesh thực tế,
    /// tự tính toán Center và Size dựa trên Renderers để không bao giờ bị lệch pivot.
    /// </summary>
    public void FitBoxColliderToMesh(BoxCollider box = null)
    {
        if (box == null) box = GetComponent<BoxCollider>();
        if (box == null) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers != null && renderers.Length > 0)
        {
            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                worldBounds.Encapsulate(renderers[i].bounds);
            }

            // Chuyển tâm Bounds từ World Space sang Local Space của GameObject chứa BoxCollider
            box.center = transform.InverseTransformPoint(worldBounds.center);

            // Chuyển kích thước từ World Space sang Local Space theo lossyScale
            Vector3 worldSize = worldBounds.size;
            Vector3 lossy = transform.lossyScale;
            float sx = (lossy.x != 0) ? Mathf.Abs(worldSize.x / lossy.x) : 0.4f;
            float sy = (lossy.y != 0) ? Mathf.Abs(worldSize.y / lossy.y) : 0.3f;
            float sz = (lossy.z != 0) ? Mathf.Abs(worldSize.z / lossy.z) : 0.4f;

            // Đệm thêm 25% (padding) để người chơi dễ ngắm trúng trong bóng tối
            box.size = new Vector3(
                Mathf.Max(sx * 1.25f, 0.25f),
                Mathf.Max(sy * 1.25f, 0.2f),
                Mathf.Max(sz * 1.25f, 0.25f)
            );
        }
        else
        {
            box.size = new Vector3(0.5f, 0.4f, 0.5f);
            box.center = Vector3.zero;
        }
    }

    public override void Interact()
    {
        // Chưa nghe xong điện thoại Chỉ Huy ở Night 1 -> chưa cho lấy Súng / Đèn pin / Đạn
        if ((equipmentType == EquipmentPickupType.Gun || equipmentType == EquipmentPickupType.Flashlight) &&
            Night1CommanderPhone.Instance != null && !Night1CommanderPhone.Instance.HasCompletedCall)
        {
            PlayPlayerSelfLine(
                "Assets/Phu-Asset/Audio/PlayerVoice/Player_AnswerPhoneFirst.wav",
                "I should answer the Commander's call first...",
                "Mình nên nghe điện thoại của Chỉ Huy trước đã..."
            );
            return;
        }

        PlayPickupSound();

        if (equipmentType == EquipmentPickupType.Flashlight)
        {
            // 1. Mở khóa Đèn Pin cho người chơi
            FlashlightController fController = null;
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) fController = player.GetComponentInChildren<FlashlightController>(true);
            if (fController == null) fController = FindAnyObjectByType<FlashlightController>(FindObjectsInactive.Include);

            if (fController != null)
            {
                // Đảm bảo bật lại FlashlightController nếu bị tắt khi đi ngủ ở Night trước
                if (!fController.gameObject.activeSelf) fController.gameObject.SetActive(true);
                fController.enabled = true;
                // Nhặt đèn pin ở trạng thái TẮT; người chơi tự bấm phím F khi muốn bật
                fController.EquipFlashlight(turnOnImmediately: false);
                Debug.Log("[EquipmentPickup] Đã nhặt ĐÈN PIN (đang tắt). Nhấn phím F để bật/tắt.");
            }
            else
            {
                Debug.LogWarning("[EquipmentPickup] Không tìm thấy FlashlightController trên Player!");
            }

            // 2. Báo cáo tiến độ về TaskManager
            HasPickedUpFlashlight = true;
            if (TaskManager.instance != null)
            {
                TaskManager.instance.CollectFlashlight();
            }

            TrySpeakEquipmentProgressionLine();
        }
        else if (equipmentType == EquipmentPickupType.Gun)
        {
            // 1. Rút Súng trên Camera người chơi
            PlayerGun gun = PlayerGun.GetPlayerGun();
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null) cam = player.GetComponentInChildren<Camera>(true);
            }
            if (cam == null) cam = FindAnyObjectByType<Camera>();

            // Kiểm tra nếu khẩu súng hiện tại là súng cũ (không có mesh Cube.000 của Pistol 92) thì hủy ngay để thay mới
            if (gun != null && gun.transform.Find("Cube.000") == null)
            {
                DestroyImmediate(gun.gameObject);
                gun = null;
            }

            // Nếu trên Camera chưa có súng thì tạo ngay khẩu Pistol 92 gắn vào Camera
            if (gun == null && cam != null)
            {
                if (gunPrefab == null)
                {
                    gunPrefab = BedInteractable.LoadGunPrefab();
                }

                if (gunPrefab != null)
                {
                    GameObject gunObj = Instantiate(gunPrefab, cam.transform);
                    gunObj.name = "gun";
                    // Tọa độ & góc xoay chuẩn FPS cho Pistol 92
                    gunObj.transform.localPosition = new Vector3(0.16f, -0.12f, 0.32f);
                    gunObj.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    gunObj.transform.localScale = Vector3.one * 0.28f;

                    gun = gunObj.GetComponentInChildren<PlayerGun>(true);
                    if (gun == null)
                    {
                        gun = gunObj.AddComponent<PlayerGun>();
                    }
                    if (gun != null)
                    {
                        gun.DisableGunColliders();
                    }
                    Debug.Log("[EquipmentPickup] Đã tự động tạo Súng Pistol 92 gắn vào Camera!");
                }
            }

            if (gun != null)
            {
                gun.gameObject.SetActive(true);
                gun.HasGun = true;

                // Nếu người chơi đã nhặt đạn trước đó, bảo toàn số đạn đã nhặt!
                // Chỉ đặt về 0 nếu người chơi thực sự chưa nhặt viên đạn nào.
                int currentAvailableAmmo = Mathf.Max(gun.CurrentAmmo, PlayerGun.storedAmmo);
                gun.SetAmmo(currentAvailableAmmo);

                gun.DrawGun();
                Debug.Log($"[EquipmentPickup] Đã nhặt và trang bị SÚNG PISTOL 92 lên tay! (Số đạn hiện có: {gun.CurrentAmmo}/{gun.MaxAmmo})");
            }
            else
            {
                Debug.LogError("[EquipmentPickup] Không tìm thấy hoặc không tạo được PlayerGun trên Camera!");
            }

            // 2. Báo cáo tiến độ về TaskManager
            HasPickedUpGun = true;
            if (TaskManager.instance != null)
            {
                TaskManager.instance.CollectGun();
            }

            TrySpeakEquipmentProgressionLine();
        }
        else if (equipmentType == EquipmentPickupType.Ammo)
        {
            // Nhặt đạn cho đúng khẩu súng chính của Player
            PlayerGun gun = PlayerGun.GetPlayerGun();
            if (gun == null)
            {
                Camera cam = Camera.main;
                if (cam != null) gun = cam.GetComponentInChildren<PlayerGun>(true);
            }

            if (gun != null)
            {
                gun.AddAmmo(ammoCount);
            }
            else
            {
                PlayerGun.storedAmmo = Mathf.Clamp(PlayerGun.storedAmmo + ammoCount, 0, 6);
            }

            int total = (gun != null) ? gun.CurrentAmmo : PlayerGun.storedAmmo;
            HasPickedUpAmmo = true;
            Debug.Log($"[EquipmentPickup] Đã nhặt thêm {ammoCount} viên đạn! (Tổng đạn trong túi/súng: {total})");

            TrySpeakEquipmentProgressionLine();
        }

        // 3. Ẩn mô hình này đi (đã nhặt vào người) & tự động lưu tiến độ ngay
        gameObject.SetActive(false);
        SaveSlotManager.SaveCurrentGame();
    }

    private void TrySpeakEquipmentProgressionLine()
    {
        bool hasFlashNow = HasPickedUpFlashlight || (TaskManager.instance != null && TaskManager.instance.hasFlashlight);

        if (PlayerGun.DisableGunSystem)
        {
            // Chế độ không dùng súng/đạn: chỉ cần lấy xong Đèn pin là sẵn sàng vào ca trực
            if (hasFlashNow && !hasSpokenReadyLine)
            {
                hasSpokenReadyLine = true;
                PlayPlayerSelfLine(
                    "Assets/Phu-Asset/Audio/PlayerVoice/Player_ReadyForShift.wav",
                    "Got the flashlight. Alright... let's start the shift.",
                    "Có đèn pin rồi. Được rồi... bắt đầu ca trực thôi."
                );
            }
            return;
        }

        bool hasGunNow = HasPickedUpGun || (TaskManager.instance != null && TaskManager.instance.hasGun);
        PlayerGun gun = PlayerGun.GetPlayerGun();
        bool hasAmmoNow = HasPickedUpAmmo || PlayerGun.storedAmmo > 0 || (gun != null && gun.CurrentAmmo > 0);

        // Chỉ phát thoại khi đã lấy đủ cả 3 trang bị (Súng + Đèn pin + Đạn)
        if (hasGunNow && hasFlashNow && hasAmmoNow && !hasSpokenReadyLine)
        {
            hasSpokenReadyLine = true;
            PlayPlayerSelfLine(
                "Assets/Phu-Asset/Audio/PlayerVoice/Player_ReadyForShift.wav",
                "Got the flashlight. Alright... let's start the shift.",
                "Có đèn pin rồi. Được rồi... bắt đầu ca trực thôi."
            );
        }
    }

    public static void PlayPlayerSelfLine(string editorClipPath, string enText, string viText)
    {
        AudioClip clip = null;
#if UNITY_EDITOR
        clip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(editorClipPath);
#endif
        if (clip != null)
        {
            if (AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(clip);
            }
            else if (Camera.main != null)
            {
                AudioSource.PlayClipAtPoint(clip, Camera.main.transform.position, 1.0f);
            }
        }

        if (NPCInspectionManager.instance != null)
        {
            bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
            string speaker = isVi ? "Sĩ Quan" : "Officer";
            string sub = isVi ? viText : enText;
            float dur = (clip != null && clip.length > 0.1f) ? clip.length + 0.8f : 4.2f;
            NPCInspectionManager.instance.ShowDialogue(speaker, sub, dur, null);
        }
    }

    private void PlayPickupSound()
    {
        AudioClip clip = (pickupSound != null) ? pickupSound : interactSound;
        if (clip == null) return;

        if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(clip);
        }
        else if (localAudioSource != null)
        {
            localAudioSource.PlayOneShot(clip);
        }
    }
}

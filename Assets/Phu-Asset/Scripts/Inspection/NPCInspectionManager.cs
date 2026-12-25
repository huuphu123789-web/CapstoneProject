using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using TMPro;

[System.Serializable]
public class NPCInspectionProfile
{
    public string npcName = "Citizen";
    public bool isMutant = false;
    public GameObject npcPrefab;
    public Texture2D cccdTexture;
    public Texture2D surrenderConfirmTexture;

    [Header("=== CHỈ SỐ SINH TRẮC HỌC (BIOMETRICS) ===")]
    [Tooltip("Tự động sinh chỉ số Nhiệt độ / Phóng xạ / Nhịp tim theo Normal hay Mutant (bỏ tick nếu muốn tự nhập tay)")]
    public bool autoGenerateBiometrics = true;
    [Tooltip("Nhiệt độ cơ thể (°C) — Người bình thường: 36.3 - 37.2°C")]
    public float bodyTemperature = 36.7f;
    [Tooltip("Độ phóng xạ (mSv) — Người bình thường: 0.05 - 0.35 mSv")]
    public float radiationLevel = 0.15f;
    [Tooltip("Nhịp tim (BPM) — Người bình thường: 62 - 92 BPM")]
    public float heartRateBpm = 75f;

    public void EnsureBiometricsGenerated()
    {
        // Kể cả khi NPCRosterDatabase.asset cũ chưa lưu field autoGenerateBiometrics (nên bị mặc định false & chỉ số = 0),
        // vẫn tự sinh chỉ số sinh trắc học thật nếu bodyTemperature và heartRateBpm đều đang bằng 0!
        bool hasManualValues = bodyTemperature > 1f || heartRateBpm > 1f || radiationLevel > 0.01f;
        if (!autoGenerateBiometrics && hasManualValues) return;

        // NPC DogBark (Le Van Dat): 3 chỉ số sinh trắc học luôn bình thường như người thật để đánh lừa người chơi
        // -> chỉ có chú chó sủa dữ dội mới phát hiện ra nó là đột biến!
        bool isDogBarkNPC = (npcPrefab != null && npcPrefab.GetComponentInChildren<NPCDogBarkBehavior>(true) != null)
                         || (!string.IsNullOrEmpty(npcName) && (npcName.ToLowerInvariant().Contains("dogbark") || npcName.ToLowerInvariant().Contains("le van dat")));

        if (!isMutant || isDogBarkNPC)
        {
            // Người bình thường (hoặc DogBark ngụy trang): cả 3 chỉ số luôn nằm trong ngưỡng an toàn
            bodyTemperature = Mathf.Round(UnityEngine.Random.Range(36.3f, 37.2f) * 10f) / 10f;
            radiationLevel = Mathf.Round(UnityEngine.Random.Range(0.05f, 0.35f) * 100f) / 100f;
            heartRateBpm = Mathf.Round(UnityEngine.Random.Range(64f, 90f));
        }
        else
        {
            // Đột biến: luôn có ít nhất 2/3 chỉ số bất thường rõ rệt (lạnh như xác chết hoặc sốt cực cao, phóng xạ cao, tim ngừng đập hoặc đập điên cuồng)
            bool abnormalTemp = UnityEngine.Random.value > 0.25f;
            bool abnormalRad = UnityEngine.Random.value > 0.25f;
            bool abnormalHeart = UnityEngine.Random.value > 0.25f;
            int count = (abnormalTemp ? 1 : 0) + (abnormalRad ? 1 : 0) + (abnormalHeart ? 1 : 0);
            if (count < 2)
            {
                abnormalTemp = true;
                abnormalRad = true;
            }

            if (abnormalTemp)
            {
                bool coldDead = UnityEngine.Random.value > 0.5f;
                bodyTemperature = Mathf.Round((coldDead ? UnityEngine.Random.Range(28.5f, 33.4f) : UnityEngine.Random.Range(40.6f, 44.2f)) * 10f) / 10f;
            }
            else
            {
                bodyTemperature = Mathf.Round(UnityEngine.Random.Range(36.4f, 37.3f) * 10f) / 10f;
            }

            if (abnormalRad)
            {
                radiationLevel = Mathf.Round(UnityEngine.Random.Range(2.8f, 9.4f) * 100f) / 100f;
            }
            else
            {
                radiationLevel = Mathf.Round(UnityEngine.Random.Range(0.10f, 0.40f) * 100f) / 100f;
            }

            if (abnormalHeart)
            {
                bool flatline = UnityEngine.Random.value > 0.5f;
                heartRateBpm = Mathf.Round(flatline ? UnityEngine.Random.Range(0f, 24f) : UnityEngine.Random.Range(155f, 215f));
            }
            else
            {
                heartRateBpm = Mathf.Round(UnityEngine.Random.Range(68f, 95f));
            }
        }
    }

    [Header("=== DEFENSE DIALOGUE ===")]
    [Tooltip("First line spoken upon arriving at the guard booth window")]
    [TextArea(2, 4)] public string dialogueOnArrive = "Hello officer! I'm a normal human! Please let me in!";

    [Tooltip("List of continuous defense dialogues while waiting for documents to be inspected")]
    [TextArea(2, 4)] public string[] defenseDialogues;

    [Tooltip("Dialogue when approved to pass through")]
    [TextArea(2, 4)] public string dialogueOnApproved = "Thank you so much, officer! You saved my life!";

    [Tooltip("Dialogue when denied entry")]
    [TextArea(2, 4)] public string dialogueOnDenied = "No! Please don't leave me out here in the dark!!";

    [Header("=== VOICE ACTING AUDIO CLIPS ===")]
    [Tooltip("Voice audio clip when NPC first arrives at the window")]
    public AudioClip voiceArriveClip;

    [Tooltip("List of defense voice audio clips cycled continuously")]
    public AudioClip[] defenseVoiceClips;

    [Tooltip("Voice audio clip when approved")]
    public AudioClip voiceApproveClip;

    [Tooltip("Voice audio clip when denied")]
    public AudioClip voiceDenyClip;

    /// <summary>
    /// Returns the defense dialogues. Falls back to default English survivor/mutant lines if none provided.
    /// </summary>
    public string[] GetEffectiveDefenseDialogues()
    {
        if (defenseDialogues != null && defenseDialogues.Length > 0)
        {
            bool hasValid = false;
            for (int i = 0; i < defenseDialogues.Length; i++)
            {
                if (!string.IsNullOrEmpty(defenseDialogues[i])) { hasValid = true; break; }
            }
            if (hasValid) return defenseDialogues;
        }

        if (isMutant)
        {
            return new string[]
            {
                "I am... I am fine... See? I look completely normal... Just like you...",
                "Officer... why are you staring at me? My papers... they are real...",
                "Open the gate... quickly... It is so cold... I am starving... I mean, exhausted...",
                "Don't suspect me... I am human... I swear... Please..."
            };
        }
        else
        {
            return new string[]
            {
                "I am a normal human, officer! Look at me, I am not one of those mutants!",
                "I have my ID card and surrender confirm right here! Everything is legitimate, check it yourself!",
                "Please, it is freezing out here and monsters are prowling in the dark... don't leave me outside!",
                "I swear on my life, I am completely clean! No signs of infection at all!"
            };
        }
    }

    public AudioClip GetEffectiveArriveClip()
    {
        if (voiceArriveClip != null) return voiceArriveClip;
        return LoadVoiceWithFallback(
            isMutant ? "Assets/Phu-Asset/Audio/NPCVoice/Trinh Hoang Long/Mutant_Arrive.wav" : "Assets/Phu-Asset/Audio/NPCVoice/Victor Jean Mercier/Human_Arrive.wav",
            isMutant ? "Assets/Phu-Asset/Audio/NPCVoice/Mutant/Mutant_Arrive.wav" : "Assets/Phu-Asset/Audio/NPCVoice/Human/Human_Arrive.wav"
        );
    }

    public AudioClip GetEffectiveDefenseClip(int index)
    {
        if (defenseVoiceClips != null && defenseVoiceClips.Length > 0)
        {
            AudioClip c = defenseVoiceClips[index % defenseVoiceClips.Length];
            if (c != null) return c;
        }
        int clipNum = (index % 4) + 1;
        return LoadVoiceWithFallback(
            isMutant ? $"Assets/Phu-Asset/Audio/NPCVoice/Trinh Hoang Long/Mutant_Defense_{clipNum}.wav" : $"Assets/Phu-Asset/Audio/NPCVoice/Victor Jean Mercier/Human_Defense_{clipNum}.wav",
            isMutant ? $"Assets/Phu-Asset/Audio/NPCVoice/Mutant/Mutant_Defense_{clipNum}.wav" : $"Assets/Phu-Asset/Audio/NPCVoice/Human/Human_Defense_{clipNum}.wav"
        );
    }

    public AudioClip GetEffectiveApproveClip()
    {
        if (voiceApproveClip != null) return voiceApproveClip;
        return LoadVoiceWithFallback(
            isMutant ? "Assets/Phu-Asset/Audio/NPCVoice/Trinh Hoang Long/Mutant_Approve.wav" : "Assets/Phu-Asset/Audio/NPCVoice/Victor Jean Mercier/Human_Approve.wav",
            isMutant ? "Assets/Phu-Asset/Audio/NPCVoice/Mutant/Mutant_Approve.wav" : "Assets/Phu-Asset/Audio/NPCVoice/Human/Human_Approve.wav"
        );
    }

    public AudioClip GetEffectiveDenyClip()
    {
        if (voiceDenyClip != null) return voiceDenyClip;
        return LoadVoiceWithFallback(
            isMutant ? "Assets/Phu-Asset/Audio/NPCVoice/Trinh Hoang Long/Mutant_Deny.wav" : "Assets/Phu-Asset/Audio/NPCVoice/Victor Jean Mercier/Human_Deny.wav",
            isMutant ? "Assets/Phu-Asset/Audio/NPCVoice/Mutant/Mutant_Deny.wav" : "Assets/Phu-Asset/Audio/NPCVoice/Human/Human_Deny.wav"
        );
    }

    private static AudioClip LoadVoiceWithFallback(string primaryPath, string fallbackPath)
    {
        AudioClip clip = LoadAudioFromPath(primaryPath);
        if (clip == null) clip = LoadAudioFromPath(fallbackPath);
        return clip;
    }

    private static AudioClip LoadAudioFromPath(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
#else
        return null;
#endif
    }
}

/// <summary>
/// Quản lý toàn bộ quy trình kiểm tra NPC tại cổng gác:
/// 1. Tự động khởi động khi TaskManager hoàn thành 4 nhiệm vụ ban đầu.
/// 2. Điều phối NPC đi tới vạch InspectionZone trước bốt gác.
/// 3. Xuất trình CCCD và Giấy xác nhận đầu hàng (Surrender Confirm / Giấy thông hành).
/// 4. Xử lý quyết định của người chơi: Cho qua (Approve), Từ chối (Reject), hoặc Bắn súng tiêu diệt (Shoot).
/// 5. Báo cáo hoàn thành cho TaskManager để mở khóa giường ngủ.
/// </summary>
public class NPCInspectionManager : MonoBehaviour
{
    public static NPCInspectionManager instance;

    [Header("=== DANH SÁCH NPC KIỂM TRA (INSPECTION QUEUE) ===")]
    [Tooltip("Danh sách NPC sẽ đến cổng kiểm tra. Bạn có thể tự do thêm 4 mẫu tại đây.")]
    public List<NPCInspectionProfile> npcQueue = new List<NPCInspectionProfile>();

    [Tooltip("Tự động nạp mẫu khi danh sách trống. Tắt (false) để bạn tự thiết lập 4 mẫu trong Inspector.")]
    public bool autoPopulateDefaults = false;

    [Header("=== SINH 12 NPC NGẪU NHIÊN MỖI NIGHT ===")]
    [Tooltip("Tick = Tự động sinh danh sách NPC ngẫu nhiên theo tỉ lệ Normal/Mutant + NPC cố định hù dọa ở đầu mỗi Night.")]
    public bool useRandomNightGenerator = false;

    [Tooltip("Asset kho NPC dùng chung (Create -> Border Anomaly -> NPC Roster Database). Dùng chung cho mọi Night.")]
    public NPCRosterDatabase rosterDatabase;

    [Tooltip("Số lượng NPC Người thường mỗi Night (mặc định 6)")]
    [Min(0)] public int normalCountPerNight = 6;

    [Tooltip("Số lượng NPC Đột biến mỗi Night (mặc định 6 - ĐÃ bao gồm các NPC đột biến cố định bên dưới)")]
    [Min(0)] public int mutantCountPerNight = 6;

    [Tooltip("Danh sách NPC cố định chắc chắn xuất hiện trong Night này để hù dọa người chơi (ví dụ kéo 2 con Jumper + Screamer vào đây)")]
    public List<NPCInspectionProfile> guaranteedScareNPCs = new List<NPCInspectionProfile>();

    [Tooltip("Lượt đầu tiên (#01) luôn là NPC Người thường để người chơi làm quen nhịp đầu đêm")]
    public bool firstNPCAlwaysNormal = true;

    [Tooltip("Tự động tách 2 NPC cố định ra nửa đầu đêm (lượt 3–6) và nửa cuối đêm (lượt 8–12) để giữ căng thẳng")]
    public bool spreadGuaranteedScares = true;

    [Tooltip("Số lượng NPC Đột biến tối đa được phép xuất hiện liên tiếp")]
    [Range(1, 6)] public int maxConsecutiveMutants = 3;

    [Header("=== TỰ ĐỘNG BẮT ĐẦU KIỂM TRA ===")]
    [Tooltip("Bật (tick) nếu muốn bắt đầu cho NPC đi vào kiểm tra ngay khi bấm Play (bất kể có TaskManager hay không)")]
    public bool startInspectionOnStart = false;

    [Tooltip("Nếu trong Scene chưa gắn TaskManager, tự động bắt đầu kiểm tra NPC sau 1 giây để test ngay")]
    public bool autoStartIfNoTaskManager = true;

    [Tooltip("Night 1: Chờ người chơi nghe xong điện thoại Chỉ Huy VÀ đã lấy súng rồi mới bắt đầu cho NPC đầu tiên tới cổng")]
    public bool waitForPhoneAndGunBeforeStart = true;

    [Tooltip("Thời gian trễ (giây) sau khi đã nghe điện thoại + lấy súng xong thì NPC đầu tiên bắt đầu tiến tới")]
    public float delayAfterPrepComplete = 1.5f;

    [Header("=== CÁC ĐIỂM TỌA ĐỘ TRONG SCENE ===")]
    [Tooltip("Điểm đứng chờ kiểm tra trước bốt gác (inspectionZone / InspectionZone)")]
    public Transform inspectionPoint;

    [Tooltip("Điểm xuất phát của NPC bên ngoài cổng (NPC_SpawnPoint). Nếu để trống sẽ dùng tạm điểm dismiss")]
    public Transform spawnPoint;

    [Tooltip("Độ lệch chiều cao Y khi spawn (cộng thêm vào nếu NPC bị chìm chân hoặc lơ lửng)")]
    public float spawnHeightOffset = 0f;

    [Tooltip("Điểm NPC đi vào sau khi được Cho qua (pass / NPC_PassDestination)")]
    public Transform passDestination;

    [Tooltip("Điểm NPC quay đầu bỏ đi sau khi bị Từ chối (dismiss / NPC_DismissDestination)")]
    public Transform dismissDestination;

    [Header("=== ÂM THANH & HIỆU ỨNG ===")]
    public AudioClip documentOpenSound;
    public AudioClip gateBuzzerSound;
    public AudioClip alarmBreachSound;
    public AudioClip correctDecisionChime;

    [Header("=== GIAO DIỆN LỜI THOẠI (DIALOGUE SUBTITLE UI) ===")]
    [Tooltip("Panel chứa khung phụ đề lời thoại NPC (nếu để trống script tự động tạo ở đáy màn hình)")]
    public GameObject dialoguePanel;
    public TextMeshProUGUI dialogueNameText;
    public TextMeshProUGUI dialogueContentText;
    public CanvasGroup dialogueCanvasGroup;

    [Header("=== LỜI THOẠI PHẢN ỨNG CỦA PLAYER KHI GẶP ĐỘT BIẾN ===")]
    [Tooltip("Tên hiển thị của người chơi khi thốt lên câu cảm thán")]
    public string playerSpeakerName = "Officer";

    [Tooltip("10 câu cảm thán giật gân, hoảng sợ ngẫu nhiên của Player khi gặp NPC đột biến")]
    [TextArea(1, 2)]
    public string[] playerMutantReactions = new string[]
    {
        "What the hell is wrong with this guy?!",
        "Oh god, that thing is NOT human!",
        "Jesus Christ! Stay back from the glass!",
        "No, no, no... look at its body!",
        "What in god's name am I looking at?!",
        "Shit! Hit the deny switch, NOW!",
        "My hands are shaking... that's an anomaly!",
        "Back off! Do NOT come near this booth!",
        "Holy shit! How did that thing walk up here?!",
        "Keep the gate locked! Do NOT let it inside!"
    };

    [Tooltip("10 file voice tương ứng với 10 câu cảm thán của Player (tự nạp từ Assets/Phu-Asset/Audio/PlayerVoice/)")]
    public AudioClip[] playerReactionVoices;

    private List<int> unusedPlayerReactionIndices = new List<int>();

    [Header("=== TRẠNG THÁI HIỆN TẠI ===")]
    public int currentNPCIndex = -1;
    public int InspectedCountInCurrentNight { get; private set; } = 0;
    public bool isInspectionActive = false;
    public bool isNightInspectionCompleted = false;
    public bool isCurrentNPCAtDesk = false;

    private GameObject currentNPCObject;
    private NavMeshAgent currentAgent;
    private NPCInspectionProfile currentProfile;
    public bool hasDecisionBeenMade = false;

    private Coroutine typingCoroutine;
    private Coroutine defenseCycleCoroutine;

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        ValidateOrFormatNPCNames();
    }

    void Start()
    {
        EnsureSceneReferences();
        if (useRandomNightGenerator)
        {
            GenerateRandomNightQueue();
        }
        EnsureDefaultProfiles();
        TrimQueueForContinueResume();
        ValidateOrFormatNPCNames();
        EnsureDeskAndButtons();
        EnsureDialogueUI();
        EnsureNight1CommanderPhone();
        EnsureUniqueDialoguesAssigned();
        EnsureVoiceClipsAssigned();
        EnsurePlayerReactionVoicesAssigned();
        EnsureDocumentTexturesAssigned();

        bool noTaskManager = (TaskManager.instance == null && FindAnyObjectByType<TaskManager>() == null);
        bool hasNight1Phone = (Night1CommanderPhone.Instance != null) && IsNight1SceneName();
        bool hasEquipmentPickups = HasPickupTypeInScene(EquipmentPickupType.Flashlight)
                                || (!PlayerGun.DisableGunSystem && (HasPickupTypeInScene(EquipmentPickupType.Gun) || HasPickupTypeInScene(EquipmentPickupType.Ammo)));
        bool hasReportSoldier = (ReportSoldierInteractable.Instance != null && ReportSoldierInteractable.Instance.startInspectionAfterReport);

        // Nếu load lại từ Continue và trước đó đã xong đoạn mở đầu (nghe điện thoại + cutscene xe) -> vào thẳng ca trực kiểm tra NPC!
        if (SaveSlotManager.IsContinueInspectionStarted())
        {
            Invoke(nameof(StartGateInspection), 1.5f);
        }
        else if (waitForPhoneAndGunBeforeStart && (hasNight1Phone || hasEquipmentPickups || hasReportSoldier))
        {
            // Chờ đủ toàn bộ bước chuẩn bị của Night hiện tại (Night 1: Điện thoại + 3 trang bị; Night 2/3: Report Soldier + 3 trang bị)
            StartCoroutine(WaitForNight1PrepAndStartRoutine());
        }
        else if (startInspectionOnStart || (autoStartIfNoTaskManager && noTaskManager))
        {
            Invoke(nameof(StartGateInspection), 1.0f);
        }
    }

    /// <summary>
    /// Nếu load lại từ Continue giữa chừng một Night (ví dụ đã kiểm tra xong 5/12 NPC trước khi thoát/tắt máy),
    /// tự động cắt bớt số NPC đã làm xong để người chơi chỉ cần kiểm tra đúng phần còn lại!
    /// </summary>
    private void TrimQueueForContinueResume()
    {
        InspectedCountInCurrentNight = 0;
        if (!SaveSlotManager.IsLoadingFromContinue) return;

        int alreadyDone = SaveSlotManager.GetContinueInspectedCountInNight();
        InspectedCountInCurrentNight = alreadyDone;
        if (alreadyDone <= 0 || npcQueue == null || npcQueue.Count == 0) return;

        int toRemove = Mathf.Min(alreadyDone, npcQueue.Count);
        npcQueue.RemoveRange(0, toRemove);
        Debug.Log($"[NPCInspectionManager] Continue giữa Night: đã hoàn thành {alreadyDone} NPC trước đó -> chỉ còn {npcQueue.Count} NPC còn lại!");
    }

    private void RecordNPCDecisionCompleted()
    {
        InspectedCountInCurrentNight++;
        NightNPCQueueGenerator.MarkNPCInspected(currentProfile);
        SaveSlotManager.SaveCurrentGame();
    }

    private bool IsNight1SceneName()
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToLowerInvariant();
        return sceneName.Contains("night-1") || sceneName.Contains("night 1") || sceneName.Contains("night1");
    }

    private bool HasPlayerPickedUpGun()
    {
        if (TaskManager.instance != null && TaskManager.instance.hasGun) return true;

        PlayerGun[] allGuns = FindObjectsByType<PlayerGun>(FindObjectsInactive.Include);
        for (int i = 0; i < allGuns.Length; i++)
        {
            PlayerGun g = allGuns[i];
            if (g == null) continue;
            if (g.HasGun || (g.gameObject.activeInHierarchy && !g.IsHolstered))
            {
                return true;
            }
        }
        return false;
    }

    private bool HasPickupTypeInScene(EquipmentPickupType type)
    {
        EquipmentPickup[] pickups = FindObjectsByType<EquipmentPickup>(FindObjectsInactive.Include);
        for (int i = 0; i < pickups.Length; i++)
        {
            if (pickups[i] != null && pickups[i].equipmentType == type)
                return true;
        }
        return false;
    }

    private bool HasPlayerPickedUpFlashlight()
    {
        if (EquipmentPickup.HasPickedUpFlashlight) return true;
        if (TaskManager.instance != null && TaskManager.instance.hasFlashlight) return true;
        return false;
    }

    private bool HasPlayerPickedUpAmmo()
    {
        if (EquipmentPickup.HasPickedUpAmmo || PlayerGun.storedAmmo > 0) return true;
        PlayerGun[] allGuns = FindObjectsByType<PlayerGun>(FindObjectsInactive.Include);
        for (int i = 0; i < allGuns.Length; i++)
        {
            if (allGuns[i] != null && allGuns[i].CurrentAmmo > 0) return true;
        }
        return false;
    }

    public bool AreAllNightPrepRequirementsMet()
    {
        bool requirePhone = (Night1CommanderPhone.Instance != null) && IsNight1SceneName();
        bool requireReport = (ReportSoldierInteractable.Instance != null) && ReportSoldierInteractable.Instance.startInspectionAfterReport;
        bool requireGun = !PlayerGun.DisableGunSystem && HasPickupTypeInScene(EquipmentPickupType.Gun);
        bool requireFlashlight = HasPickupTypeInScene(EquipmentPickupType.Flashlight);
        bool requireAmmo = !PlayerGun.DisableGunSystem && HasPickupTypeInScene(EquipmentPickupType.Ammo);

        bool phoneDone = !requirePhone || Night1CommanderPhone.Instance.HasCompletedCall;
        bool reportDone = !requireReport || ReportSoldierInteractable.Instance.HasReceivedReport;
        bool gunDone = !requireGun || HasPlayerPickedUpGun();
        bool flashDone = !requireFlashlight || HasPlayerPickedUpFlashlight();
        bool ammoDone = !requireAmmo || HasPlayerPickedUpAmmo();

        return phoneDone && reportDone && gunDone && flashDone && ammoDone;
    }

    private IEnumerator WaitForNight1PrepAndStartRoutine()
    {
        bool requirePhone = (Night1CommanderPhone.Instance != null) && IsNight1SceneName();
        bool requireReport = (ReportSoldierInteractable.Instance != null) && ReportSoldierInteractable.Instance.startInspectionAfterReport;
        bool requireGun = !PlayerGun.DisableGunSystem && HasPickupTypeInScene(EquipmentPickupType.Gun);
        bool requireFlashlight = HasPickupTypeInScene(EquipmentPickupType.Flashlight);
        bool requireAmmo = !PlayerGun.DisableGunSystem && HasPickupTypeInScene(EquipmentPickupType.Ammo);

        Debug.Log($"[NPCInspectionManager] Đang chờ chuẩn bị đầu ca: " +
                  $"{(requirePhone ? "Điện thoại + " : "")}" +
                  $"{(requireReport ? "Báo cáo sáng + " : "")}" +
                  $"{(requireGun ? "Súng + " : "")}" +
                  $"{(requireFlashlight ? "Đèn pin + " : "")}" +
                  $"{(requireAmmo ? "Đạn" : "")}".TrimEnd(' ', '+') + "...");

        while (!isInspectionActive)
        {
            if (AreAllNightPrepRequirementsMet())
            {
                // Nếu trong Scene có gắn Cutscene xe tị nạn chạy tới khi mở cửa kho -> nhường cho Cutscene gọi StartGateInspection() sau khi xe dừng!
                if (FindAnyObjectByType<RefugeeTruckArrivalCutscene>() != null)
                {
                    Debug.Log("[NPCInspectionManager] Đã chuẩn bị đủ trang bị -> Chờ người chơi ra khỏi cửa kho để chạy Cutscene xe tị nạn rồi mới gọi NPC #01!");
                    yield break;
                }

                Debug.Log("[NPCInspectionManager] Đã chuẩn bị đầy đủ trang bị đầu ca -> Bắt đầu ca trực kiểm tra NPC!");
                yield return new WaitForSeconds(Mathf.Max(0.2f, delayAfterPrepComplete));
                if (!isInspectionActive)
                {
                    StartGateInspection();
                }
                yield break;
            }

            yield return new WaitForSeconds(0.25f);
        }
    }

    /// <summary>
    /// Sinh danh sách NPC ngẫu nhiên cho Night hiện tại theo tỉ lệ Normal/Mutant và danh sách NPC cố định hù dọa.
    /// Có thể bấm chuột phải vào component NPCInspectionManager -> "Test Sinh Danh Sách NPC Cho Night Ngay" để xem thử.
    /// </summary>
    [ContextMenu("Test Sinh Danh Sách NPC Cho Night Ngay")]
    public void GenerateRandomNightQueue()
    {
        // Nếu chưa gắn rosterDatabase, tận dụng tạm npcQueue hiện có chia làm 2 pool fallback
        List<NPCInspectionProfile> fallbackNormals = new List<NPCInspectionProfile>();
        List<NPCInspectionProfile> fallbackMutants = new List<NPCInspectionProfile>();
        if (rosterDatabase == null && npcQueue != null)
        {
            for (int i = 0; i < npcQueue.Count; i++)
            {
                NPCInspectionProfile p = npcQueue[i];
                if (p == null || p.npcPrefab == null) continue;
                if (p.isMutant) fallbackMutants.Add(p);
                else fallbackNormals.Add(p);
            }
        }

        NightNPCQueueGenerator.Config cfg = new NightNPCQueueGenerator.Config
        {
            database = rosterDatabase,
            fallbackNormalPool = fallbackNormals,
            fallbackMutantPool = fallbackMutants,
            guaranteedScareNPCs = guaranteedScareNPCs,
            normalCount = normalCountPerNight,
            mutantCount = mutantCountPerNight,
            firstNPCAlwaysNormal = firstNPCAlwaysNormal,
            spreadGuaranteedScares = spreadGuaranteedScares,
            maxConsecutiveMutants = maxConsecutiveMutants
        };

        List<NPCInspectionProfile> generated = NightNPCQueueGenerator.Generate(cfg);
        if (generated != null && generated.Count > 0)
        {
            npcQueue = generated;
        }
        else
        {
            Debug.LogWarning("[NPCInspectionManager] Không sinh được danh sách NPC ngẫu nhiên (kho đang trống). Giữ nguyên npcQueue hiện tại.");
        }
    }

    [ContextMenu("Reset Lịch Sử NPC Đã Kiểm Tra")]
    public void ResetInspectedNPCHistory()
    {
        NightNPCQueueGenerator.ResetInspectedHistory();
    }

    private Transform cachedPlayerLookTarget;
    private GameObject cachedJumperOwner;
    private NPCJumperBehavior cachedJumper;

    void Update()
    {
        // Khi NPC đã đứng ở vạch kiểm tra và chưa có quyết định -> luôn xoay mặt mượt về phía Player
        if (isCurrentNPCAtDesk && !hasDecisionBeenMade && currentNPCObject != null && currentNPCObject.activeInHierarchy)
        {
            if (cachedJumperOwner != currentNPCObject)
            {
                cachedJumperOwner = currentNPCObject;
                cachedJumper = currentNPCObject.GetComponentInChildren<NPCJumperBehavior>();
            }
            if (cachedJumper != null && cachedJumper.hasTriggeredScare) return;

            if (cachedPlayerLookTarget == null)
            {
                Camera mainCam = Camera.main;
                if (mainCam != null) cachedPlayerLookTarget = mainCam.transform;
                else
                {
                    GameObject p = GameObject.FindWithTag("Player");
                    if (p != null) cachedPlayerLookTarget = p.transform;
                }
            }

            if (cachedPlayerLookTarget != null)
            {
                Vector3 dir = cachedPlayerLookTarget.position - currentNPCObject.transform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
                    currentNPCObject.transform.rotation = Quaternion.Slerp(
                        currentNPCObject.transform.rotation,
                        targetRot,
                        Time.deltaTime * 6f
                    );
                }
            }
        }
    }

    /// <summary>
    /// Giữ nguyên tên NPC mà người dùng đã điền sẵn trong Inspector của NPCInspectionManager.
    /// Chỉ tự điền tên sạch (bỏ đuôi -Normal/-Floating để tránh lộ vai) nếu ô npcName đang để trống.
    /// </summary>
    public void ValidateOrFormatNPCNames()
    {
        if (npcQueue == null) return;
        string[] availableNames = new string[]
        {
            "Tran Quoc Hung", "Le Van Dat", "Pham Minh Tuan", "Nguyen Van An",
            "ETIENNE PIERRE GIRAR", "Bui Hoang Viet", "Vu Quang Huy", "Hoang Duc Anh",
            "Vo Van Nam", "Victor Jean Mercier"
        };
        int nameIdx = 0;

        foreach (var profile in npcQueue)
        {
            if (profile == null) continue;

            // Nếu người dùng đã ghi sẵn tên NPC trong Inspector -> giữ nguyên 100%
            if (!string.IsNullOrEmpty(profile.npcName) &&
                !profile.npcName.Equals("Citizen", StringComparison.OrdinalIgnoreCase) &&
                !profile.npcName.StartsWith("Subject", StringComparison.OrdinalIgnoreCase) &&
                !profile.npcName.StartsWith("NPC-", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Nếu để trống -> lấy phần tên người (trước dấu '-') từ tên Prefab để không lộ đuôi đột biến
            if (profile.npcPrefab != null)
            {
                string pName = profile.npcPrefab.name;
                int dash = pName.IndexOf('-');
                if (dash > 0 && !pName.StartsWith("NPC-", StringComparison.OrdinalIgnoreCase))
                {
                    profile.npcName = pName.Substring(0, dash).Trim();
                    continue;
                }
            }

            profile.npcName = availableNames[nameIdx % availableNames.Length];
            nameIdx++;
        }
    }

    /// <summary>
    /// Tự động gán 36 bộ lời thoại + voice (.wav) khớp từng chữ hoàn toàn riêng biệt, không trùng lặp cho từng NPC trong danh sách
    /// (nếu NPC chưa được viết thoại riêng trong Inspector).
    /// </summary>
    public void EnsureUniqueDialoguesAssigned()
    {
        if (npcQueue == null || npcQueue.Count == 0) return;

        NPCDialogueLibrary.DialoguePack[] packs = NPCDialogueLibrary.GetAllPacks();
        HashSet<int> usedIndices = new HashSet<int>();

        for (int i = 0; i < npcQueue.Count; i++)
        {
            NPCInspectionProfile npc = npcQueue[i];
            if (npc == null) continue;

            // Kiểm tra xem người dùng đã tự viết lời thoại riêng chưa
            bool hasCustomArrive = !string.IsNullOrEmpty(npc.dialogueOnArrive) &&
                                   !npc.dialogueOnArrive.StartsWith("Hello officer! I'm a normal human");
            bool hasCustomDefense = npc.defenseDialogues != null && npc.defenseDialogues.Length > 0 &&
                                    !string.IsNullOrEmpty(npc.defenseDialogues[0]);

            // Ưu tiên chọn đúng bộ thoại khớp tên NPC (chuẩn hóa Unicode NFC/NFD + bỏ dấu) mà chưa bị trùng
            string fullName = NPCDialogueLibrary.NormalizeForMatch(
                (npc.npcName ?? "") + " " + (npc.npcPrefab != null ? npc.npcPrefab.name : "")
            );
            int chosenIdx = -1;

            for (int p = 0; p < packs.Length; p++)
            {
                if (!usedIndices.Contains(p) && NPCDialogueLibrary.MatchesPack(fullName, packs[p]))
                {
                    chosenIdx = p;
                    break;
                }
            }

            if (chosenIdx < 0)
            {
                for (int p = 0; p < packs.Length; p++)
                {
                    int candidate = (i + p) % packs.Length;
                    if (!usedIndices.Contains(candidate))
                    {
                        chosenIdx = candidate;
                        break;
                    }
                }
            }

            if (chosenIdx < 0) chosenIdx = i % packs.Length;
            usedIndices.Add(chosenIdx);

            NPCDialogueLibrary.DialoguePack pack = packs[chosenIdx];
            if (!hasCustomArrive) npc.dialogueOnArrive = pack.arrive;
            if (!hasCustomDefense) npc.defenseDialogues = pack.defense;
            if (string.IsNullOrEmpty(npc.dialogueOnApproved) || npc.dialogueOnApproved.StartsWith("Thank you so much, officer!"))
                npc.dialogueOnApproved = pack.approved;
            if (string.IsNullOrEmpty(npc.dialogueOnDenied) || npc.dialogueOnDenied.StartsWith("No! Please don't leave me out here"))
                npc.dialogueOnDenied = pack.denied;

            // Gán luôn bộ voice .wav khớp từng chữ tương ứng với bộ thoại (bỏ qua nếu voiceFolder rỗng như Boomer chỉ có tiếng bíp)
            if (!string.IsNullOrEmpty(pack.voiceFolder))
            {
                string voiceBase = $"Assets/Phu-Asset/Audio/NPCVoice/{pack.voiceFolder}";
                if (npc.voiceArriveClip == null) npc.voiceArriveClip = LoadAudioFromPath($"{voiceBase}/Arrive.wav");
                if (npc.voiceApproveClip == null) npc.voiceApproveClip = LoadAudioFromPath($"{voiceBase}/Approve.wav");
                if (npc.voiceDenyClip == null) npc.voiceDenyClip = LoadAudioFromPath($"{voiceBase}/Deny.wav");
                if (npc.defenseVoiceClips == null || npc.defenseVoiceClips.Length == 0)
                {
                    npc.defenseVoiceClips = new AudioClip[4];
                    for (int d = 0; d < 4; d++)
                    {
                        npc.defenseVoiceClips[d] = LoadAudioFromPath($"{voiceBase}/Defense_{d + 1}.wav");
                    }
                }
            }
        }
    }

    private AudioClip LoadAudioFromPath(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
#else
        return null;
#endif
    }

    /// <summary>
    /// Tự động nạp ảnh CCCD và Surrender Confirm cho các NPC trong danh sách nếu người dùng chưa kéo thủ công
    /// </summary>
    public void EnsureDocumentTexturesAssigned()
    {
        if (npcQueue == null) return;

        string[] fallbackCccds = new string[]
        {
            "Assets/Loc asset/sprites/CCCD/CCQN/Victor Jean Mercier.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/Trinh Hoang Long.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/ETIENNE PIERRE GIRAR.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-1.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-2.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-3.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-6.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-8.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-9.png",
            "Assets/Loc asset/sprites/CCCD/CCQN/npc-12.png"
        };

        string[] fallbackSurrenders = new string[]
        {
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/Victor Jean Mercier.png",
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-6.png",
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-2.png",
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-3.png",
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-8.png",
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-9.png",
            "Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-12.png"
        };

        for (int i = 0; i < npcQueue.Count; i++)
        {
            var npc = npcQueue[i];
            if (npc == null) continue;

            string rawName = (npc.npcPrefab != null && !string.IsNullOrEmpty(npc.npcPrefab.name))
                ? npc.npcPrefab.name.Trim()
                : (npc.npcName ?? "").Trim();
            string cleanName = (npc.npcName ?? "").Trim();
            string lowerName = (npc.npcName ?? "").ToLowerInvariant();
            if (npc.npcPrefab != null) lowerName += " " + npc.npcPrefab.name.ToLowerInvariant();

            if (npc.cccdTexture == null)
            {
                // Ưu tiên nạp bộ CCCD riêng trong Assets/Phu-Asset/Textures/PaperCheck/CCCD/
                if (!string.IsNullOrEmpty(rawName))
                    npc.cccdTexture = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck/CCCD/{rawName}.png");
                if (npc.cccdTexture == null && !string.IsNullOrEmpty(cleanName) && cleanName != rawName)
                    npc.cccdTexture = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck/CCCD/{cleanName}.png");

                if (npc.cccdTexture == null)
                {
                    if (lowerName.Contains("victor"))
                        npc.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/Victor Jean Mercier.png");
                    else if (lowerName.Contains("trinh hoang long"))
                        npc.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/Trinh Hoang Long.png");
                    else if (lowerName.Contains("etienne"))
                        npc.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/ETIENNE PIERRE GIRAR.png");
                }

                if (npc.cccdTexture == null)
                    npc.cccdTexture = LoadTextureFromPath(fallbackCccds[i % fallbackCccds.Length]);
            }

            if (npc.surrenderConfirmTexture == null)
            {
                // Ưu tiên nạp bộ Surrender Confirm riêng trong Assets/Phu-Asset/Textures/PaperCheck/SurrenderConfirm/
                if (!string.IsNullOrEmpty(rawName))
                    npc.surrenderConfirmTexture = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck/SurrenderConfirm/{rawName}.png");
                if (npc.surrenderConfirmTexture == null && !string.IsNullOrEmpty(cleanName) && cleanName != rawName)
                    npc.surrenderConfirmTexture = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck/SurrenderConfirm/{cleanName}.png");

                if (npc.surrenderConfirmTexture == null)
                {
                    if (lowerName.Contains("victor"))
                        npc.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/Surrender Confirm/Victor Jean Mercier.png");
                    else if (lowerName.Contains("tran quoc hung"))
                        npc.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/pass key/giay_thong_hanh_trần_quốc_hùng.png");
                }

                if (npc.surrenderConfirmTexture == null)
                    npc.surrenderConfirmTexture = LoadTextureFromPath(fallbackSurrenders[i % fallbackSurrenders.Length]);
            }
        }
    }

    /// <summary>
    /// Tự động nạp file lồng tiếng tiếng Việt cho các NPC trong danh sách nếu chưa kéo thủ công
    /// </summary>
    public void EnsureVoiceClipsAssigned()
    {
        if (npcQueue == null) return;
        foreach (var npc in npcQueue)
        {
            // Boomer chỉ phát tiếng bíp bom hẹn giờ, không nạp giọng nói đè lên
            if (IsBoomerProfile(npc)) continue;

            if (npc.voiceArriveClip == null) npc.voiceArriveClip = npc.GetEffectiveArriveClip();
            if (npc.voiceApproveClip == null) npc.voiceApproveClip = npc.GetEffectiveApproveClip();
            if (npc.voiceDenyClip == null) npc.voiceDenyClip = npc.GetEffectiveDenyClip();
            if (npc.defenseVoiceClips == null || npc.defenseVoiceClips.Length == 0)
            {
                npc.defenseVoiceClips = new AudioClip[4];
                for (int i = 0; i < 4; i++)
                {
                    npc.defenseVoiceClips[i] = npc.GetEffectiveDefenseClip(i);
                }
            }
        }
    }

    /// <summary>
    /// Tự động nạp 10 file voice cảm thán của Player khi gặp NPC đột biến
    /// </summary>
    public void EnsurePlayerReactionVoicesAssigned()
    {
        if (playerMutantReactions == null || playerMutantReactions.Length == 0) return;
        if (playerReactionVoices == null || playerReactionVoices.Length < playerMutantReactions.Length)
        {
            playerReactionVoices = new AudioClip[playerMutantReactions.Length];
        }

        for (int i = 0; i < playerMutantReactions.Length; i++)
        {
            if (playerReactionVoices[i] == null)
            {
                string fileNum = (i + 1).ToString("D2");
                playerReactionVoices[i] = LoadAudioFromPath($"Assets/Phu-Asset/Audio/PlayerVoice/Reaction_{fileNum}.wav");
            }
        }
    }

    /// <summary>
    /// Lấy ngẫu nhiên 1 câu cảm thán hoảng sợ của Player (không lặp lại cho tới khi dùng hết cả 10 câu)
    /// </summary>
    public void TriggerPlayerMutantReaction(out float displayDuration)
    {
        displayDuration = 3.2f;
        if (playerMutantReactions == null || playerMutantReactions.Length == 0) return;

        if (unusedPlayerReactionIndices.Count == 0)
        {
            for (int i = 0; i < playerMutantReactions.Length; i++)
            {
                unusedPlayerReactionIndices.Add(i);
            }
        }

        int pick = UnityEngine.Random.Range(0, unusedPlayerReactionIndices.Count);
        int idx = unusedPlayerReactionIndices[pick];
        unusedPlayerReactionIndices.RemoveAt(pick);

        string reactionText = playerMutantReactions[idx];
        AudioClip reactionClip = (playerReactionVoices != null && idx < playerReactionVoices.Length)
            ? playerReactionVoices[idx]
            : null;

        displayDuration = (reactionClip != null && reactionClip.length > 0f)
            ? Mathf.Max(2.8f, reactionClip.length + 0.8f)
            : 3.2f;

        // Phát giọng Player ở dạng 2D (nghe ngay trong đầu/bốt gác) khác biệt hẳn giọng 3D của NPC ngoài cửa kính
        if (reactionClip != null)
        {
            if (AudioManager.instance != null) AudioManager.instance.PlaySFX(reactionClip);
            else AudioSource.PlayClipAtPoint(reactionClip, Camera.main != null ? Camera.main.transform.position : transform.position, 1.0f);
        }

        ShowDialogue(string.IsNullOrEmpty(playerSpeakerName) ? "Officer" : playerSpeakerName, reactionText, displayDuration, null);
    }

    private static bool IsBoomerProfile(NPCInspectionProfile npc)
    {
        if (npc == null) return false;
        if (npc.npcPrefab != null && npc.npcPrefab.GetComponentInChildren<NPCExploderBehavior>(true) != null)
            return true;
        string combined = ((npc.npcName ?? "") + " " + (npc.npcPrefab != null ? npc.npcPrefab.name : "")).ToLowerInvariant();
        return combined.Contains("boomer") || combined.Contains("exploder");
    }

    private static string NormalizeObjectName(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        return raw.Trim().Replace(" ", "").Replace("_", "").Replace("-", "").ToLowerInvariant();
    }

    private static Transform FindPointByNames(params string[] candidateNames)
    {
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        for (int c = 0; c < candidateNames.Length; c++)
        {
            string targetNorm = NormalizeObjectName(candidateNames[c]);
            if (string.IsNullOrEmpty(targetNorm)) continue;

            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t != null && NormalizeObjectName(t.name) == targetNorm)
                {
                    return t;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Tự động tìm kiếm các điểm tọa độ có sẵn trong Scene (nhận diện không phân biệt hoa thường:
    /// inspectionZone, pass, dismiss, NPC_SpawnPoint...) nếu chưa kéo vào Inspector.
    /// </summary>
    public void EnsureSceneReferences()
    {
        // 1. Inspection Point (inspectionZone / InspectionZone)
        if (inspectionPoint == null)
        {
            inspectionPoint = FindPointByNames("inspectionZone", "InspectionPoint", "NPC_InspectionPoint");
            if (inspectionPoint == null)
            {
                Debug.LogWarning("[NPCInspectionManager] Chưa gán InspectionPoint và không tìm thấy 'inspectionZone' trong Scene.");
            }
        }

        // 2. Pass Destination (pass / PassDestination / NPC_PassDestination)
        if (passDestination == null)
        {
            passDestination = FindPointByNames("pass", "PassPoint", "PassDestination", "NPC_PassDestination");
        }

        // 3. Dismiss Destination (dismiss / DismissDestination / NPC_DismissDestination)
        if (dismissDestination == null)
        {
            dismissDestination = FindPointByNames("dismiss", "DismissPoint", "DismissDestination", "NPC_DismissDestination");
        }

        // 4. Spawn Point (NPC_SpawnPoint / npc spawn point; nếu chưa đặt riêng thì dùng tạm dismiss)
        if (spawnPoint == null)
        {
            spawnPoint = FindPointByNames("NPC_SpawnPoint", "NPCSpawnPoint", "NPCSpawn");
            if (spawnPoint == null && dismissDestination != null)
            {
                spawnPoint = dismissDestination;
                Debug.Log("[NPCInspectionManager] Chưa đặt 'NPC_SpawnPoint' riêng -> dùng tạm điểm 'dismiss' làm nơi xuất phát cho NPC.");
            }
            else if (spawnPoint == null)
            {
                Debug.LogWarning("[NPCInspectionManager] Chưa gán SpawnPoint ('NPC_SpawnPoint').");
            }
        }

        if (dismissDestination == null)
        {
            dismissDestination = spawnPoint;
        }
    }

    public static Vector3 GetSampledNavMeshPosition(Vector3 sourcePos, float maxDistance = 3.0f)
    {
        if (NavMesh.SamplePosition(sourcePos, out NavMeshHit hit, maxDistance, NavMesh.AllAreas))
        {
            return hit.position;
        }
        return sourcePos;
    }

    /// <summary>
    /// Tự động nạp mẫu 2 NPC (1 Người thường và 1 Đột biến) với đầy đủ ảnh CCCD và Surrender Confirm
    /// </summary>
    public void EnsureDefaultProfiles()
    {
        if (!autoPopulateDefaults) return;
        if (npcQueue != null && npcQueue.Count > 0) return;

        npcQueue = new List<NPCInspectionProfile>();

        // --- NPC 1: Human Survivor ---
        NPCInspectionProfile p1 = new NPCInspectionProfile();
        p1.npcName = "Nguyen Van An (ID: 079201004521)";
        p1.isMutant = false;
        p1.dialogueOnArrive = "Hello officer! I just escaped from the forest. Here are my ID and pass papers, please let me in!";
        p1.defenseDialogues = new string[]
        {
            "I am a normal human, officer! Look at me, I am not one of those mutants!",
            "I have my ID card and surrender confirm right here! Everything is legitimate, check it yourself!",
            "Please, it is freezing out here and monsters are prowling in the dark... don't leave me outside!",
            "I swear on my life, I am completely clean! No signs of infection at all!"
        };
        p1.dialogueOnApproved = "Thank you so much, officer! You saved my life!";
        p1.dialogueOnDenied = "No! Please don't leave me out here in the dark!!";

        // Load hình ảnh
        p1.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/Victor Jean Mercier.png");
        if (p1.cccdTexture == null) p1.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/npc-3.png");
        if (p1.cccdTexture == null) p1.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/npc-1.png");

        p1.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/Surrender Confirm/Victor Jean Mercier.png");
        if (p1.surrenderConfirmTexture == null) p1.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/pass key/npc-1.png");
        if (p1.surrenderConfirmTexture == null) p1.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-3.png");

        // Tìm prefab
        p1.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Victor Jean Mercier-Normal.prefab");
        if (p1.npcPrefab == null) p1.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Npc-Normal.prefab");
        if (p1.npcPrefab == null) p1.npcPrefab = LoadPrefabFromPath("Assets/Loc asset/Prefabs/NPC/npc_1 Variant.prefab");

        npcQueue.Add(p1);

        // --- NPC 2: Mutant Anomaly ---
        NPCInspectionProfile p2 = new NPCInspectionProfile();
        p2.npcName = "Trinh Hoang Long (ID: 031198007214)";
        p2.isMutant = true;
        p2.dialogueOnArrive = "Officer... I am... normal... Please let me in...";
        p2.defenseDialogues = new string[]
        {
            "I am... I am fine... See? I look completely normal... Just like you...",
            "Officer... why are you staring at me? My papers... they are real...",
            "Open the gate... quickly... It is so cold... I am starving... I mean, exhausted...",
            "Don't suspect me... I am human... I swear... Please..."
        };
        p2.dialogueOnApproved = "Heheheh... Thank... you... officer...";
        p2.dialogueOnDenied = "Grrrraaaagh! You will pay for this!";

        p2.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/Trinh Hoang Long.png");
        if (p2.cccdTexture == null) p2.cccdTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/CCQN/npc-6.png");

        p2.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/Surrender Confirm/npc-6.png");
        if (p2.surrenderConfirmTexture == null) p2.surrenderConfirmTexture = LoadTextureFromPath("Assets/Loc asset/sprites/CCCD/pass key/giay_thong_hanh_trần_quốc_hùng.png");

        p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Trinh Hoang Long-SpinningLegs.prefab");
        if (p2.npcPrefab == null) p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Pham Minh Tuan-Glitch.prefab");
        if (p2.npcPrefab == null) p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/NPC-Glitch.prefab");
        if (p2.npcPrefab == null) p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Vo Van Nam-HeadSpin.prefab");
        if (p2.npcPrefab == null) p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Npc-HeadSpin.prefab");
        if (p2.npcPrefab == null) p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Bui Hoang Viet-Boomer.prefab");
        if (p2.npcPrefab == null) p2.npcPrefab = LoadPrefabFromPath("Assets/Phu-Asset/Prefabs/NPC/Npc-Boomer.prefab");

        npcQueue.Add(p2);

        Debug.Log($"[NPCInspectionManager] Đã cấu hình mặc định {npcQueue.Count} lượt kiểm tra NPC cho Night 1!");
    }

    private Texture2D LoadTextureFromPath(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
#else
        return null;
#endif
    }

    private GameObject LoadPrefabFromPath(string path)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
        return null;
#endif
    }

    /// <summary>
    /// Đảm bảo có DocumentInspectionUI. Không tự động tạo bàn/nút ở tọa độ map Night-1 cũ.
    /// </summary>
    public void EnsureDeskAndButtons()
    {
        // 1. Đảm bảo có DocumentInspectionUI
        if (DocumentInspectionUI.instance == null)
        {
            GameObject uiGO = new GameObject("DocumentInspectionUI_Manager");
            uiGO.AddComponent<DocumentInspectionUI>();
        }

        // 2. Tự động gắn ControlPanelBiometricsDisplay lên Secure Control Panel để chạy 3 đồng hồ Temperature / Radiation / HeartBeat
        if (ControlPanelBiometricsDisplay.Instance == null)
        {
            Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.ToLowerInvariant().Contains("secure control panel"))
                {
                    if (all[i].GetComponent<ControlPanelBiometricsDisplay>() == null)
                    {
                        all[i].gameObject.AddComponent<ControlPanelBiometricsDisplay>();
                    }
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Tự động gắn Night1CommanderPhone lên GameObject "defaultmaterial_0" nằm trong "table commander" ở Night-1
    /// (thay thế cho GameObject "Phone" cũ).
    /// </summary>
    private void EnsureNight1CommanderPhone()
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.ToLowerInvariant();
        if (!sceneName.Contains("night-1") && !sceneName.Contains("night 1") && !sceneName.Contains("night1")) return;

        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        GameObject targetPhoneObj = null;

        // Ưu tiên 1: Tìm đúng "defaultMaterial_0" nằm bên trong "TableCommand" / "old_style_military_radio"
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null) continue;
            if (!t.name.Equals("defaultmaterial_0", StringComparison.OrdinalIgnoreCase)) continue;

            if (HasAncestorMatching(t, "tablecommand") ||
                HasAncestorMatching(t, "table command") ||
                HasAncestorMatching(t, "old_style_military_radio"))
            {
                targetPhoneObj = t.gameObject;
                break;
            }
        }

        // Fallback 2: Nếu chỉ có 1 object tên defaultMaterial_0 -> dùng luôn
        if (targetPhoneObj == null)
        {
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.Equals("defaultmaterial_0", StringComparison.OrdinalIgnoreCase))
                {
                    targetPhoneObj = all[i].gameObject;
                    break;
                }
            }
        }

        // Fallback nếu người dùng đổi tên cha: tìm "Phone" cũ
        if (targetPhoneObj == null)
        {
            if (FindAnyObjectByType<Night1CommanderPhone>(FindObjectsInactive.Include) != null) return;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name.Equals("Phone", StringComparison.OrdinalIgnoreCase))
                {
                    targetPhoneObj = all[i].gameObject;
                    break;
                }
            }
        }

        if (targetPhoneObj == null) return;

        // Gỡ Night1CommanderPhone trên object cũ (nếu còn sót "Phone") để chuông chỉ reo đúng trên defaultmaterial_0
        Night1CommanderPhone[] existingPhones = FindObjectsByType<Night1CommanderPhone>(FindObjectsInactive.Include);
        for (int i = 0; i < existingPhones.Length; i++)
        {
            if (existingPhones[i] != null && existingPhones[i].gameObject != targetPhoneObj)
            {
                Destroy(existingPhones[i]);
            }
        }

        if (targetPhoneObj.GetComponent<Night1CommanderPhone>() == null)
        {
            targetPhoneObj.AddComponent<Night1CommanderPhone>();
            Debug.Log($"[NPCInspectionManager] Đã tự động gắn Night1CommanderPhone lên '{targetPhoneObj.name}' (trong table commander)!");
        }
    }

    private static bool HasAncestorMatching(Transform t, string keyword)
    {
        Transform cur = t != null ? t.parent : null;
        string kw = keyword.ToLowerInvariant();
        while (cur != null)
        {
            string n = cur.name.ToLowerInvariant();
            if (n.Contains(kw)) return true;
            cur = cur.parent;
        }
        return false;
    }

    /// <summary>
    /// Kích hoạt bắt đầu nhiệm vụ kiểm tra cổng gác (được TaskManager gọi khi xong 4 việc dọn dẹp)
    /// </summary>
    public void StartGateInspection()
    {
        if (isInspectionActive) return;
        if (waitForPhoneAndGunBeforeStart && IsNight1SceneName() &&
            Night1CommanderPhone.Instance != null && !Night1CommanderPhone.Instance.HasCompletedCall)
        {
            Debug.Log("[NPCInspectionManager] Đang chờ nghe xong điện thoại Chỉ Huy trước khi gọi NPC đầu tiên.");
            return;
        }
        isInspectionActive = true;
        currentNPCIndex = -1;

        Debug.Log("[NPCInspectionManager] BẮT ĐẦU NHIỆM VỤ KIỂM TRA CỔNG GÁC!");

        // Thông báo bằng âm thanh chuông hoặc điện thoại nếu có
        if (correctDecisionChime != null && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(correctDecisionChime);
        }

        SpawnNextNPC();
    }

    /// <summary>
    /// Triệu hồi NPC tiếp theo trong hàng chờ tiến tới bốt gác
    /// </summary>
    public void SpawnNextNPC()
    {
        currentNPCIndex++;

        if (currentNPCIndex >= npcQueue.Count)
        {
            // Đã kiểm tra xong toàn bộ NPC trong đêm!
            CompleteInspectionTask();
            return;
        }

        currentProfile = npcQueue[currentNPCIndex];
        hasDecisionBeenMade = false;
        isCurrentNPCAtDesk = false;

        // Dừng hội thoại của NPC trước
        StopDefenseDialogueLoop();
        HideDialogue();
        GuardSoldierController.CommandAllReturnToPost();

        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
        }
        if (ControlPanelBiometricsDisplay.Instance != null)
        {
            ControlPanelBiometricsDisplay.Instance.ClearReadings();
        }

        if (currentNPCObject != null)
        {
            NPCBaseBehavior behavior = currentNPCObject.GetComponentInChildren<NPCBaseBehavior>();
            if (behavior != null) behavior.isInspecting = false;
        }

        // Hủy NPC cũ nếu còn
        if (currentNPCObject != null)
        {
            Destroy(currentNPCObject);
        }

        Vector3 spawnPos = (spawnPoint != null) ? spawnPoint.position : transform.position;
        spawnPos.y += spawnHeightOffset;
        Quaternion spawnRot = (spawnPoint != null) ? spawnPoint.rotation : transform.rotation;

        if (currentProfile.npcPrefab != null)
        {
            currentNPCObject = Instantiate(currentProfile.npcPrefab, spawnPos, spawnRot);
        }
        else
        {
            // Tạo NPC tạm thời nếu thiếu Prefab
            currentNPCObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            currentNPCObject.name = currentProfile.npcName;
            currentNPCObject.transform.position = spawnPos;
        }

        // BẢO VỆ CẤU TRÚC PREFAB:
        // Nếu Prefab có 1 GameObject rỗng bọc ngoài Model duy nhất (như Trinh Hoang Long-SpinningLegs):
        // Ta "mở bao bì", lấy Model thực sự làm root để không bị tách rời (split) giữa root và thân NPC!
        if (currentNPCObject.transform.childCount == 1 &&
            currentNPCObject.GetComponent<Animator>() == null &&
            currentNPCObject.GetComponent<LODGroup>() == null &&
            currentNPCObject.GetComponent<SkinnedMeshRenderer>() == null &&
            currentNPCObject.GetComponent<MeshRenderer>() == null)
        {
            Transform actualModel = currentNPCObject.transform.GetChild(0);
            actualModel.SetParent(null, true);
            Destroy(currentNPCObject);
            currentNPCObject = actualModel.gameObject;
        }

        currentNPCObject.name = currentProfile.npcName;
        currentNPCObject.tag = "NPC";

        // Đảm bảo MỌI NPC (kể cả Normal & Cameracheck không gắn NPCBaseBehavior) đều có tiếng bước chân 3D khi di chuyển
        if (currentNPCObject.GetComponentInChildren<NPCBaseBehavior>(true) == null &&
            currentNPCObject.GetComponent<NPCFootstepAudio>() == null)
        {
            currentNPCObject.AddComponent<NPCFootstepAudio>();
        }

        // Nếu có container "Model" con bên trong, đảm bảo localPosition chuẩn (0,0,0)
        Transform modelChild = currentNPCObject.transform.Find("Model");
        if (modelChild != null)
        {
            modelChild.localPosition = Vector3.zero;
        }

        // Vô hiệu hóa và dọn dẹp các NavMeshAgent ở object con (nếu có) để tránh xung đột
        NavMeshAgent[] allAgents = currentNPCObject.GetComponentsInChildren<NavMeshAgent>(true);
        foreach (var a in allAgents)
        {
            if (a.gameObject != currentNPCObject)
            {
                a.enabled = false;
                Destroy(a);
            }
        }

        // Vô hiệu hóa trọng lực physics để không bị kéo lọt xuống sàn
        Rigidbody[] rbs = currentNPCObject.GetComponentsInChildren<Rigidbody>();
        foreach (var rb in rbs)
        {
            rb.isKinematic = true;
        }

        // Đảm bảo có CapsuleCollider để đạn của súng có thể bắn trúng
        CapsuleCollider col = currentNPCObject.GetComponent<CapsuleCollider>();
        if (col == null) col = currentNPCObject.GetComponentInChildren<CapsuleCollider>();
        if (col == null)
        {
            col = currentNPCObject.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.center = new Vector3(0f, 0.9f, 0f);
            col.radius = 0.35f;
        }

        // Thiết lập NavMeshAgent duy nhất trên ROOT NPC
        currentAgent = currentNPCObject.GetComponent<NavMeshAgent>();
        if (currentAgent == null) currentAgent = currentNPCObject.AddComponent<NavMeshAgent>();
        currentAgent.enabled = true;
        currentAgent.stoppingDistance = 0.5f;

        NPCBaseBehavior npcBehavior = currentNPCObject.GetComponentInChildren<NPCBaseBehavior>();
        if (npcBehavior != null)
        {
            currentAgent.baseOffset = 0f;
            currentAgent.speed = npcBehavior.walkSpeed;
        }
        else
        {
            currentAgent.speed = 2.4f;
            currentAgent.baseOffset = 0f;
        }

        // Reset vị trí Agent chuẩn xác trên NavMesh (nếu đã Bake NavMesh) hoặc chuyển sang chế độ đi bộ trực tiếp
        currentNPCObject.transform.position = spawnPos;
        currentNPCObject.transform.rotation = spawnRot;

        bool hasNavMesh = NavMesh.SamplePosition(spawnPos, out NavMeshHit hit, 8.0f, NavMesh.AllAreas);
        if (hasNavMesh)
        {
            currentAgent.Warp(hit.position);
        }
        else
        {
            currentAgent.enabled = false;
            currentNPCObject.transform.position = SnapPositionToGround(spawnPos) + Vector3.up * spawnHeightOffset;
        }

        // Đảm bảo có NPCHealth để có thể bắn bằng súng
        NPCHealth health = currentNPCObject.GetComponent<NPCHealth>();
        if (health == null) health = currentNPCObject.AddComponent<NPCHealth>();
        if (health.onDisappear == null) health.onDisappear = new UnityEngine.Events.UnityEvent();
        health.onDisappear.RemoveListener(OnNPCShot);
        health.onDisappear.AddListener(OnNPCShot);

        Vector3 targetPos = (inspectionPoint != null) ? inspectionPoint.position : transform.position;
        if (hasNavMesh && currentAgent.enabled && currentAgent.isOnNavMesh)
        {
            targetPos = GetSampledNavMeshPosition(targetPos, 8.0f);
            currentAgent.isStopped = false;
            currentAgent.SetDestination(targetPos);
        }

        Animator anim = currentNPCObject.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.applyRootMotion = false;
            anim.SetBool("isWalk", true);
        }

        StartCoroutine(WaitForNPCArrivalRoutine(targetPos, currentAgent.speed));

        Debug.Log($"[NPCInspectionManager] NPC [{currentProfile.npcName}] đang tiến về bốt gác...");
    }

    private Vector3 SnapPositionToGround(Vector3 pos)
    {
        Ray ray = new Ray(pos + Vector3.up * 3.0f, Vector3.down);
        RaycastHit[] hits = Physics.RaycastAll(ray, 10.0f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        float bestY = pos.y;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i].collider;
            if (c == null) continue;
            if (currentNPCObject != null && c.transform.IsChildOf(currentNPCObject.transform)) continue;
            if (c.CompareTag("Player") || c.CompareTag("NPC")) continue;
            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                bestY = hits[i].point.y;
            }
        }
        return new Vector3(pos.x, bestY, pos.z);
    }

    private IEnumerator MoveNPCDirectlyRoutine(Vector3 targetPos, float moveSpeed, float maxDuration)
    {
        float elapsed = 0f;
        while (currentNPCObject != null && elapsed < maxDuration)
        {
            Vector3 curr = currentNPCObject.transform.position;
            Vector3 flatCurr = new Vector3(curr.x, 0f, curr.z);
            Vector3 flatTarget = new Vector3(targetPos.x, 0f, targetPos.z);
            float dist = Vector3.Distance(flatCurr, flatTarget);
            if (dist <= 0.45f) break;

            Vector3 dir = (flatTarget - flatCurr).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                currentNPCObject.transform.rotation = Quaternion.Slerp(currentNPCObject.transform.rotation, targetRot, Time.deltaTime * 8f);
            }

            Vector3 nextXZ = Vector3.MoveTowards(flatCurr, flatTarget, moveSpeed * Time.deltaTime);
            Vector3 snapped = SnapPositionToGround(new Vector3(nextXZ.x, curr.y, nextXZ.z));
            currentNPCObject.transform.position = snapped + Vector3.up * spawnHeightOffset;

            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator WaitForNPCArrivalRoutine(Vector3 fallbackTargetPos, float walkSpeed)
    {
        // Nếu Scene đã Bake NavMesh -> dùng NavMeshAgent
        if (currentAgent != null && currentAgent.enabled && currentAgent.isOnNavMesh)
        {
            yield return new WaitForSeconds(0.3f);
            while (currentAgent != null && currentNPCObject != null)
            {
                if (currentAgent.enabled && currentAgent.isOnNavMesh && !currentAgent.pathPending)
                {
                    if (!currentAgent.hasPath || currentAgent.remainingDistance <= currentAgent.stoppingDistance + 0.35f)
                    {
                        OnNPCArrivedAtDesk();
                        yield break;
                    }
                }
                yield return new WaitForSeconds(0.2f);
            }
            yield break;
        }

        // Dự phòng: Nếu chưa kịp Bake NavMeshSurface, cho NPC đi bộ mượt thẳng tới điểm inspectionZone
        yield return StartCoroutine(MoveNPCDirectlyRoutine(fallbackTargetPos, Mathf.Max(1.8f, walkSpeed), 45f));
        if (currentNPCObject != null)
        {
            OnNPCArrivedAtDesk();
        }
    }

    /// <summary>
    /// Khi NPC đã tới trước cửa sổ bốt gác
    /// </summary>
    private void OnNPCArrivedAtDesk()
    {
        isCurrentNPCAtDesk = true;

        if (currentAgent != null && currentAgent.enabled && currentAgent.isOnNavMesh)
        {
            currentAgent.isStopped = true;
            currentAgent.updateRotation = false;
        }

        Animator anim = currentNPCObject.GetComponentInChildren<Animator>();
        if (anim != null) anim.SetBool("isWalk", false);

        // Ra lệnh 2 lính gác (GuardSolider) chạy tới dí súng vào đầu NPC vừa tới điểm kiểm tra
        if (currentNPCObject != null)
        {
            GuardSoldierController.CommandAllAimAtNPC(currentNPCObject.transform);
        }

        // Quay mặt về phía người chơi hoặc bốt gác
        if (currentNPCObject != null)
        {
            Vector3 lookTarget = currentNPCObject.transform.position + currentNPCObject.transform.forward;
            if (Camera.main != null)
            {
                lookTarget = Camera.main.transform.position;
            }
            else
            {
                GameObject playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null) lookTarget = playerObj.transform.position;
            }

            Vector3 lookDir = (new Vector3(lookTarget.x, currentNPCObject.transform.position.y, lookTarget.z) - currentNPCObject.transform.position).normalized;
            if (lookDir != Vector3.zero)
            {
                currentNPCObject.transform.rotation = Quaternion.LookRotation(lookDir);
            }
        }

        // Kích hoạt tập giấy tờ trên bàn để người chơi bấm E soi
        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(true);
        }

        // Cập nhật 3 đồng hồ sinh trắc học (Temperature / Radiation / HeartBeat) trên Secure Control Panel
        if (currentProfile != null)
        {
            currentProfile.EnsureBiometricsGenerated();
            ControlPanelBiometricsDisplay bio = ControlPanelBiometricsDisplay.GetOrFindInstance();
            if (bio != null)
            {
                bio.ShowNPCBiometrics(currentProfile);
            }
        }

        // Kích hoạt các hành vi tương ứng của NPC (Người thường & Đột biến) thông qua script cha NPCBaseBehavior
        NPCBaseBehavior npcBehavior = currentNPCObject.GetComponentInChildren<NPCBaseBehavior>();
        if (npcBehavior != null)
        {
            npcBehavior.StartInspection();
        }

        Debug.Log($"[NPCInspectionManager] NPC [{currentProfile.npcName}] ĐÃ ĐẾN VẠCH KIỂM TRA. Giấy tờ đã sẵn sàng!");

        // Bắt đầu chuỗi hội thoại biện hộ / thanh minh liên tục của NPC
        StartDefenseDialogueLoop();
    }

    private Texture2D ResolveLocalizedDocumentTexture(NPCInspectionProfile profile, bool isSurrender)
    {
        if (profile == null) return null;
        bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;

        string rawName = (profile.npcPrefab != null && !string.IsNullOrEmpty(profile.npcPrefab.name))
            ? profile.npcPrefab.name.Trim()
            : (profile.npcName ?? "").Trim();
        string cleanName = (profile.npcName ?? "").Trim();
        string subFolder = isSurrender ? "SurrenderConfirm" : "CCCD";

        if (!isVi)
        {
            // Ưu tiên nạp bộ ảnh Tiếng Anh từ Resources/PaperCheck_EN/ hoặc Assets/Phu-Asset/Textures/PaperCheck_EN/
            Texture2D enTex = !string.IsNullOrEmpty(rawName) ? Resources.Load<Texture2D>($"PaperCheck_EN/{subFolder}/{rawName}") : null;
            if (enTex == null && !string.IsNullOrEmpty(cleanName) && cleanName != rawName)
                enTex = Resources.Load<Texture2D>($"PaperCheck_EN/{subFolder}/{cleanName}");
            if (enTex == null && !string.IsNullOrEmpty(rawName))
                enTex = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck_EN/{subFolder}/{rawName}.png");
            if (enTex == null && !string.IsNullOrEmpty(cleanName) && cleanName != rawName)
                enTex = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck_EN/{subFolder}/{cleanName}.png");
            if (enTex != null) return enTex;
        }
        else
        {
            Texture2D viTex = !string.IsNullOrEmpty(rawName) ? LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck/{subFolder}/{rawName}.png") : null;
            if (viTex == null && !string.IsNullOrEmpty(cleanName) && cleanName != rawName)
                viTex = LoadTextureFromPath($"Assets/Phu-Asset/Textures/PaperCheck/{subFolder}/{cleanName}.png");
            if (viTex != null) return viTex;
        }

        return isSurrender ? profile.surrenderConfirmTexture : profile.cccdTexture;
    }

    /// <summary>
    /// Mở/hiển thị giấy tờ của NPC hiện tại (lên 2 màn hình Secure Control Panel và/hoặc UI toàn màn hình)
    /// </summary>
    public void OpenCurrentNPCDocuments()
    {
        if (!isCurrentNPCAtDesk || currentProfile == null) return;

        if (documentOpenSound != null && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(documentOpenSound);
        }

        bool displayedOnControlPanel = false;
        bool shouldOpenFullscreen = true;

        // Tự động chọn bản giấy tờ Tiếng Việt hoặc Tiếng Anh theo ngôn ngữ hiện tại trong LocalizationManager
        Texture2D cccdToDisplay = ResolveLocalizedDocumentTexture(currentProfile, isSurrender: false);
        Texture2D surrenderToDisplay = ResolveLocalizedDocumentTexture(currentProfile, isSurrender: true);

        if (InspectionDeskInteractable.instance != null && InspectionDeskInteractable.instance.HasControlPanelScreens)
        {
            InspectionDeskInteractable.instance.DisplayDocumentsOnScreens(
                cccdToDisplay,
                surrenderToDisplay
            );
            displayedOnControlPanel = true;
            shouldOpenFullscreen = InspectionDeskInteractable.instance.alsoOpenFullscreenUI;
        }

        if (shouldOpenFullscreen && DocumentInspectionUI.instance != null)
        {
            DocumentInspectionUI.instance.OpenInspection(
                cccdToDisplay,
                surrenderToDisplay,
                currentProfile.npcName
            );
        }
        else if (displayedOnControlPanel)
        {
            Debug.Log($"[NPCInspectionManager] Đã hiển thị CCCD & Surrender Confirm của [{currentProfile.npcName}] lên 2 màn hình Secure Control Panel!");
        }
    }

    /// <summary>
    /// Người chơi bấm CHO QUA (APPROVE PASS)
    /// </summary>
    public void ApproveCurrentNPC()
    {
        if (hasDecisionBeenMade || !isCurrentNPCAtDesk) return;

        // Nếu NPC Glitch đang lì lợm không chịu đi sau khi bị Deny -> không cho bấm Approve nhầm
        NPCWeirdBehaviors refusingGlitch = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCWeirdBehaviors>() : null;
        if (refusingGlitch != null && refusingGlitch.IsRefusingToLeave) return;

        hasDecisionBeenMade = true;
        RecordNPCDecisionCompleted();

        // Approve -> 2 lính gác hạ súng, quát cho đi qua và chạy về vị trí canh gác
        GuardSoldierController.CommandAllReturnToPost(isApproved: true);

        StopDefenseDialogueLoop();
        AudioClip voice = (currentProfile != null && !IsBoomerProfile(currentProfile)) ? currentProfile.GetEffectiveApproveClip() : null;
        string approveText = (currentProfile != null && !string.IsNullOrEmpty(currentProfile.dialogueOnApproved))
            ? currentProfile.dialogueOnApproved
            : (currentProfile != null && currentProfile.isMutant
                ? "Heheheh... Thank... you... officer..."
                : "Thank you so much, officer! You saved my life!");

        float dur = (voice != null && voice.length > 0) ? Mathf.Max(3.5f, voice.length + 1.0f) : 4.0f;
        ShowDialogue(currentProfile != null ? currentProfile.npcName : "Citizen", approveText, dur, voice);

        if (gateBuzzerSound != null && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(gateBuzzerSound);
        }

        if (currentProfile.isMutant)
        {
            // Nếu là NPC Jumper và chưa kịp jumpscare, kích hoạt vồ ngay lập tức!
            NPCJumperBehavior jumper = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCJumperBehavior>() : null;
            if (jumper != null && !jumper.hasTriggeredScare)
            {
                jumper.TriggerImmediateJumpscare();
                return;
            }

            // NGUY HIỂM: Cho nhầm đột biến vào căn cứ!
            Debug.LogWarning("[NPCInspectionManager] CẢNH BÁO: Người chơi đã cho ĐỘT BIẾN qua cổng!");
            GameOutcomeManager.Instance.RecordMutantBreach();
            TriggerBreachAlarm();
            StartCoroutine(MutantAttackRoutine());
        }
        else
        {
            // ĐÚNG ĐẮN: Người thường được vào an toàn
            Debug.Log("[NPCInspectionManager] CHUẨN XÁC: Cho công dân bình thường qua cổng an toàn.");
            GameOutcomeManager.Instance.RecordHumanSaved();
            if (correctDecisionChime != null && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(correctDecisionChime);
            }

            StartCoroutine(NPCWalkThroughGateRoutine());
        }
    }

    /// <summary>
    /// Người chơi bấm TỪ CHỐI (REJECT DENY)
    /// </summary>
    public void RejectCurrentNPC()
    {
        if (hasDecisionBeenMade || !isCurrentNPCAtDesk) return;

        // KIỂM TRA NPC GLITCH: Chỉ yêu cầu rút súng nếu hệ thống súng còn bật (khi đã bỏ súng -> bấm Deny sẽ đuổi đi bình thường!)
        NPCWeirdBehaviors glitch = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCWeirdBehaviors>() : null;
        if (!PlayerGun.DisableGunSystem && glitch != null && glitch.isAnomaly && glitch.requireGunToFlee)
        {
            bool isGunDrawn = NPCWeirdBehaviors.IsAnyPlayerGunDrawn();

            if (!isGunDrawn)
            {
                StopDefenseDialogueLoop();
                glitch.StartRefusingToLeave();

                string refuseText = (LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese)
                    ? "Không... Tao KHÔNG đi đâu... Thử rút súng ra mà đuổi tao xem!"
                    : "No... I'm NOT leaving... Pull your gun if you dare!";
                ShowDialogue(currentProfile != null ? currentProfile.npcName : "Glitch Mutant", refuseText, 4.5f, null);

                if (gateBuzzerSound != null && AudioManager.instance != null)
                {
                    AudioManager.instance.PlaySFX(gateBuzzerSound);
                }

                Debug.Log("[NPCInspectionManager] NPC Glitch lì lợm không chịu đi khi bấm Deny! Cần rút súng ra để dọa nó bỏ chạy.");
                return;
            }
            else
            {
                glitch.StopRefusingAndFlee();
            }
        }

        hasDecisionBeenMade = true;
        RecordNPCDecisionCompleted();

        StopDefenseDialogueLoop();
        AudioClip voice = (currentProfile != null && !IsBoomerProfile(currentProfile)) ? currentProfile.GetEffectiveDenyClip() : null;
        string denyText = (currentProfile != null && !string.IsNullOrEmpty(currentProfile.dialogueOnDenied))
            ? currentProfile.dialogueOnDenied
            : (currentProfile != null && currentProfile.isMutant
                ? "Grrrraaaagh! You will pay for this!"
                : "No! Please don't leave me out here in the dark!!");

        float dur = (voice != null && voice.length > 0) ? Mathf.Max(3.5f, voice.length + 1.0f) : 4.0f;
        // KIỂM TRA JUMPSCARE TẤM HÌNH KINH DỊ CỦA NPC CHÓ SỦA (> 3 TIẾNG SỦA):
        NPCDogBarkBehavior dogBark = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCDogBarkBehavior>() : null;
        if (dogBark != null && dogBark.ShouldJumpscareOnDeny())
        {
            Debug.Log("[NPCInspectionManager] Người chơi bấm DENY và bị JUMPSCARE bằng tấm hình kinh dị!");
            GameOutcomeManager.Instance.RecordMutantBlocked();
            if (correctDecisionChime != null && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(correctDecisionChime);
            }

            dogBark.TriggerImageJumpscare(() =>
            {
                GuardSoldierController.CommandAllReturnToPost();
                StartCoroutine(MutantFleesRoutine());
            });
            return;
        }

        // KIỂM TRA JUMPSCARE CỦA NPC JUMPER KHI BẤM TỪ CHỐI:
        NPCJumperBehavior jumper = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCJumperBehavior>() : null;
        if (jumper != null && !jumper.hasTriggeredScare)
        {
            Debug.Log("[NPCInspectionManager] Người chơi bấm DENY và bị NPC Jumper vồ thẳng vào mặt!");
            GameOutcomeManager.Instance.RecordMutantBlocked();
            if (correctDecisionChime != null && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(correctDecisionChime);
            }
            jumper.TriggerImmediateJumpscare();
            return;
        }

        // KIỂM TRA NPC LƠ LỬNG (FLOATING): KHI BẤM EXECUTE -> BAY LÊN TRỜI -> GUARDLAUNCHER BẮN TÊN LỬA PHÁT NỔ!
        NPCFloatingBehavior floating = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCFloatingBehavior>() : null;
        if (floating != null)
        {
            Debug.Log("[NPCInspectionManager] CHUẨN XÁC: Đã Execute NPC Floating -> Bay lên trời và GuardLauncher khai hỏa Bazooka!");
            GameOutcomeManager.Instance.RecordMutantBlocked();
            ShowDialogue(currentProfile != null ? currentProfile.npcName : "Floating Mutant", denyText, dur, voice);
            if (correctDecisionChime != null && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(correctDecisionChime);
            }
            if (InspectionDeskInteractable.instance != null)
            {
                InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
            }
            if (ControlPanelBiometricsDisplay.Instance != null)
            {
                ControlPanelBiometricsDisplay.Instance.ClearReadings();
            }

            GameObject floatingRootObj = currentNPCObject;
            bool floatingHandled = false;
            System.Action finishFloating = () =>
            {
                if (floatingHandled) return;
                floatingHandled = true;
                GuardSoldierController.CommandAllReturnToPost();
                if (floatingRootObj != null)
                {
                    Destroy(floatingRootObj);
                }
                SpawnNextNPC();
            };

            // Cho NPC Floating bay lơ lửng lên không trung
            floating.TriggerDenyFlyAway(finishFloating);

            // Ra lệnh cho GuardLauncher ngắm theo, bắn tên lửa đuổi và nổ tung NPC Floating trên không!
            GuardLauncherController.TryFireAtFloatingNPC(floating, finishFloating);
            return;
        }

        if (GuardSoldierController.HasActiveGuards())
        {
            bool executedMutant = (currentProfile != null && currentProfile.isMutant) || (dogBark != null && dogBark.isMutant);
            GameObject targetNPC = currentNPCObject;

            if (InspectionDeskInteractable.instance != null)
            {
                InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
            }
            if (ControlPanelBiometricsDisplay.Instance != null)
            {
                ControlPanelBiometricsDisplay.Instance.ClearReadings();
            }

            if (executedMutant)
            {
                Debug.Log("[NPCInspectionManager] EXECUTE: 2 lính gác xử bắn thành công sinh vật đột biến!");
                GameOutcomeManager.Instance.RecordMutantBlocked();
                ShowDialogue(currentProfile != null ? currentProfile.npcName : "Mutant", denyText, Mathf.Min(dur, 2.2f), voice);
                if (correctDecisionChime != null && AudioManager.instance != null)
                {
                    AudioManager.instance.PlaySFX(correctDecisionChime);
                }
            }
            else
            {
                Debug.LogWarning("[NPCInspectionManager] EXECUTE NHẦM: 2 lính gác vừa xử bắn một người dân vô tội!");
                GameOutcomeManager.Instance.RecordInnocentKilled();
                ShowDialogue(currentProfile != null ? currentProfile.npcName : "Citizen", denyText, Mathf.Min(dur, 2.0f), voice);
            }

            GuardSoldierController.CommandAllExecuteNPC(targetNPC, () =>
            {
                if (this != null && gameObject != null)
                {
                    StartCoroutine(NPCExecutedByGuardsRoutine(targetNPC, executedMutant));
                }
            });
            return;
        }

        if (currentProfile.isMutant || (dogBark != null && dogBark.isMutant))
        {
            // ĐÚNG ĐẮN: Phát hiện và đuổi đột biến
            Debug.Log("[NPCInspectionManager] CHUẨN XÁC: Đã phát hiện và từ chối sinh vật đột biến!");
            GameOutcomeManager.Instance.RecordMutantBlocked();
            ShowDialogue(currentProfile != null ? currentProfile.npcName : "Mutant", denyText, dur, voice);
            if (correctDecisionChime != null && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(correctDecisionChime);
            }

            StartCoroutine(MutantFleesRoutine());
        }
        else
        {
            // Nhầm lẫn: Đuổi người thường
            Debug.LogWarning("[NPCInspectionManager] Bạn đã từ chối một người bình thường.");
            GameOutcomeManager.Instance.RecordHumanDenied();
            ShowDialogue(currentProfile != null ? currentProfile.npcName : "Citizen", denyText, dur, voice);
            StartCoroutine(NPCDismissedRoutine());
        }
    }

    private IEnumerator NPCExecutedByGuardsRoutine(GameObject targetNPC, bool wasMutant)
    {
        if (targetNPC != null)
        {
            // Dừng mọi hành vi / chuyển động / NavMesh của NPC vừa trúng đạn
            UnityEngine.AI.NavMeshAgent agent = targetNPC.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null) agent.enabled = false;

            Animator anim = targetNPC.GetComponentInChildren<Animator>();
            if (anim != null) anim.enabled = false;

            NPCBaseBehavior baseBeh = targetNPC.GetComponentInChildren<NPCBaseBehavior>();
            if (baseBeh != null)
            {
                baseBeh.isInspecting = false;
                baseBeh.enabled = false;
            }

            // Kích hoạt Ragdoll vật lý tự nhiên khi trúng đạn (tự dựng khớp xương Humanoid + đẩy ngã theo hướng đạn bắn)
            Vector3 shotDir = -targetNPC.transform.forward;
            if (Camera.main != null)
            {
                shotDir = (targetNPC.transform.position - Camera.main.transform.position);
                shotDir.y = 0.1f;
            }

            bool ragdollActivated = NPCRagdollHelper.ActivateRagdoll(targetNPC, shotDir, impactForce: 22f);

            if (!ragdollActivated)
            {
                // Dự phòng nếu NPC không có bộ xương Humanoid: hiệu ứng ngã gục mượt như cũ
                Quaternion startRot = targetNPC.transform.rotation;
                Quaternion fallRot = startRot * Quaternion.Euler(-85f, 0f, 0f);
                Vector3 startPos = targetNPC.transform.position;
                Vector3 fallPos = startPos + Vector3.up * 0.12f;

                float t = 0f;
                float fallDur = 0.42f;
                while (t < fallDur && targetNPC != null)
                {
                    t += Time.deltaTime;
                    float u = Mathf.Clamp01(t / fallDur);
                    float ease = u * u;
                    targetNPC.transform.rotation = Quaternion.Slerp(startRot, fallRot, ease);
                    targetNPC.transform.position = Vector3.Lerp(startPos, fallPos, ease);
                    yield return null;
                }
            }
            else
            {
                // Chờ một nhịp ngắn cho xác Ragdoll đổ gục tự nhiên xuống đất
                yield return new WaitForSeconds(0.85f);
            }
        }

        if (!wasMutant)
        {
            EquipmentPickup.PlayPlayerSelfLine(
                "Assets/Phu-Asset/Audio/PlayerVoice/Player_ShotInnocent.wav",
                "God... no... that was a real human!!",
                "Trời ơi... đó là người thật mà!!"
            );
        }

        yield return new WaitForSeconds(1.8f);

        if (targetNPC != null)
        {
            Destroy(targetNPC);
        }
        if (currentNPCObject == targetNPC)
        {
            currentNPCObject = null;
        }

        HideDialogue();
        SpawnNextNPC();
    }

    /// <summary>
    /// Khi người chơi rút súng ra để dọa NPC Glitch đang lì lợm sau khi bị bấm Deny -> NPC hoảng sợ bỏ chạy!
    /// </summary>
    public void OnGlitchScaredByGun()
    {
        if (hasDecisionBeenMade || !isCurrentNPCAtDesk) return;
        hasDecisionBeenMade = true;
        RecordNPCDecisionCompleted();
        GameOutcomeManager.Instance.RecordMutantBlocked();

        StopDefenseDialogueLoop();

        NPCWeirdBehaviors glitch = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCWeirdBehaviors>() : null;
        if (glitch != null)
        {
            glitch.StopRefusingAndFlee();
        }

        AudioClip voice = (currentProfile != null && !IsBoomerProfile(currentProfile)) ? currentProfile.GetEffectiveDenyClip() : null;
        string scaredText = (LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese)
            ? "Áaaa!! Đừng bắn!! Tôi đi ngay đây!!"
            : "Aaargh!! Don't shoot!! I'm leaving!!";
        float dur = (voice != null && voice.length > 0) ? Mathf.Max(3.5f, voice.length + 1.0f) : 3.5f;
        ShowDialogue(currentProfile != null ? currentProfile.npcName : "Glitch Mutant", scaredText, dur, voice);

        if (correctDecisionChime != null && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(correctDecisionChime);
        }

        Debug.Log("[NPCInspectionManager] Người chơi đã rút súng -> NPC Glitch hoảng sợ bỏ chạy!");
        StartCoroutine(MutantFleesRoutine());
    }

    /// <summary>
    /// Khi NPC bị người chơi bắn hạ bằng súng
    /// </summary>
    public void OnNPCShot()
    {
        if (hasDecisionBeenMade) return;
        hasDecisionBeenMade = true;
        RecordNPCDecisionCompleted();

        NPCWeirdBehaviors glitch = currentNPCObject != null ? currentNPCObject.GetComponentInChildren<NPCWeirdBehaviors>() : null;
        if (glitch != null)
        {
            glitch.StopRefusingAndFlee();
        }

        StopDefenseDialogueLoop();
        HideDialogue();
        GuardSoldierController.CommandAllReturnToPost();

        if (currentProfile != null && currentProfile.isMutant)
        {
            Debug.Log("[NPCInspectionManager] TUYỆT VỜI! Bạn đã dùng súng tiêu diệt sinh vật đột biến tại chỗ!");
            GameOutcomeManager.Instance.RecordMutantBlocked();
            if (correctDecisionChime != null && AudioManager.instance != null)
            {
                AudioManager.instance.PlaySFX(correctDecisionChime);
            }
        }
        else
        {
            Debug.LogWarning("[NPCInspectionManager] Bạn đã bắn nhầm một người dân vô tội!");
            GameOutcomeManager.Instance.RecordInnocentKilled();
            EquipmentPickup.PlayPlayerSelfLine(
                "Assets/Phu-Asset/Audio/PlayerVoice/Player_ShotInnocent.wav",
                "God... no... that was a real human!!",
                "Trời ơi... đó là người thật mà!!"
            );
        }

        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
        }
        if (ControlPanelBiometricsDisplay.Instance != null)
        {
            ControlPanelBiometricsDisplay.Instance.ClearReadings();
        }

        if (currentNPCObject != null)
        {
            NPCBaseBehavior behavior = currentNPCObject.GetComponentInChildren<NPCBaseBehavior>();
            if (behavior != null) behavior.isInspecting = false;
        }

        // Chờ 2.5s rồi gọi NPC tiếp theo
        Invoke(nameof(SpawnNextNPC), 2.5f);
    }

    /// <summary>
    /// Khi NPC Boomer (Exploder) tự nổ tung tại bốt gác:
    /// Tự động tính là đã Từ chối (Deny), tắt toàn bộ log thoại/voice và gọi NPC tiếp theo.
    /// </summary>
    public void OnNPCExploded()
    {
        if (hasDecisionBeenMade) return;
        hasDecisionBeenMade = true;
        RecordNPCDecisionCompleted();
        GameOutcomeManager.Instance.RecordMutantBlocked();
        isCurrentNPCAtDesk = false;

        StopDefenseDialogueLoop();
        HideDialogue();
        GuardSoldierController.CommandAllReturnToPost();

        if (currentNPCObject != null)
        {
            AudioSource[] srcs = currentNPCObject.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < srcs.Length; i++)
            {
                if (srcs[i] != null) srcs[i].Stop();
            }
        }

        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
        }
        if (ControlPanelBiometricsDisplay.Instance != null)
        {
            ControlPanelBiometricsDisplay.Instance.ClearReadings();
        }

        Debug.Log("💥 [NPCInspectionManager] NPC Boomer đã nổ tung -> Tự động tính là Deny, tắt thoại và chuyển sang NPC tiếp theo!");

        if (currentNPCObject != null)
        {
            Destroy(currentNPCObject, 0.2f);
            currentNPCObject = null;
        }

        Invoke(nameof(SpawnNextNPC), 2.0f);
    }

    private IEnumerator MoveNPCOutAndDestroyRoutine(Transform destinationTransform, float speed, float maxSafetyTimeout = 45f)
    {
        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
        }
        if (ControlPanelBiometricsDisplay.Instance != null)
        {
            ControlPanelBiometricsDisplay.Instance.ClearReadings();
        }

        if (currentNPCObject != null)
        {
            NPCBaseBehavior behavior = currentNPCObject.GetComponentInChildren<NPCBaseBehavior>();
            if (behavior != null) behavior.isInspecting = false;
        }

        if (currentNPCObject != null && destinationTransform != null)
        {
            Animator anim = currentNPCObject.GetComponentInChildren<Animator>();
            if (anim != null) anim.SetBool("isWalk", true);

            if (currentAgent != null && currentAgent.enabled && currentAgent.isOnNavMesh)
            {
                Vector3 target = GetSampledNavMeshPosition(destinationTransform.position, 8.0f);
                currentAgent.updateRotation = true;
                currentAgent.isStopped = false;
                currentAgent.speed = speed;
                currentAgent.SetDestination(target);

                // Chờ 0.25s để NavMeshAgent tính lộ trình
                yield return new WaitForSeconds(0.25f);

                float elapsed = 0f;
                while (currentNPCObject != null && currentAgent != null && elapsed < maxSafetyTimeout)
                {
                    if (!currentAgent.enabled || !currentAgent.isOnNavMesh) break;

                    Vector3 curr = currentNPCObject.transform.position;
                    float flatDist = Vector2.Distance(new Vector2(curr.x, curr.z), new Vector2(target.x, target.z));
                    if (flatDist <= Mathf.Max(0.75f, currentAgent.stoppingDistance + 0.35f))
                    {
                        break;
                    }

                    if (!currentAgent.pathPending && currentAgent.hasPath &&
                        currentAgent.remainingDistance <= currentAgent.stoppingDistance + 0.45f)
                    {
                        break;
                    }

                    elapsed += 0.15f;
                    yield return new WaitForSeconds(0.15f);
                }
            }
            else
            {
                // Chế độ đi bộ trực tiếp (chưa bake NavMesh): đi tới sát điểm đích mới biến mất
                yield return StartCoroutine(MoveNPCDirectlyRoutine(destinationTransform.position, speed, maxSafetyTimeout));
            }
        }
        else
        {
            yield return new WaitForSeconds(2.0f);
        }

        if (currentNPCObject != null)
        {
            Destroy(currentNPCObject);
        }

        SpawnNextNPC();
    }

    private IEnumerator NPCWalkThroughGateRoutine()
    {
        yield return StartCoroutine(MoveNPCOutAndDestroyRoutine(passDestination, 2.2f, 45f));
    }

    private IEnumerator NPCDismissedRoutine()
    {
        yield return StartCoroutine(MoveNPCOutAndDestroyRoutine(dismissDestination, 2.0f, 45f));
    }

    private IEnumerator MutantFleesRoutine()
    {
        yield return StartCoroutine(MoveNPCOutAndDestroyRoutine(dismissDestination, 4.5f, 45f));
    }

    private IEnumerator MutantAttackRoutine()
    {
        // Đèn chớp tắt báo động
        if (TaskManager.instance != null)
        {
            TaskManager.instance.FlickerFlashlight(5, 0.08f, 0.8f);
        }

        yield return StartCoroutine(MoveNPCOutAndDestroyRoutine(passDestination, 5.0f, 45f));
    }

    private void TriggerBreachAlarm()
    {
        if (alarmBreachSound != null && AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(alarmBreachSound);
        }
        else if (AudioManager.instance != null && gateBuzzerSound != null)
        {
            AudioManager.instance.PlaySFX(gateBuzzerSound);
        }
    }

    /// <summary>
    /// Phím tắt [N]: Kết thúc nhanh ca trực kiểm tra NPC của Night hiện tại (dọn NPC hiện tại, lưu báo cáo, mở giường để đi ngủ).
    /// </summary>
    public void ForceCompleteCurrentNightForSleep()
    {
        StopAllCoroutines();
        StopDefenseDialogueLoop();
        isInspectionActive = false;
        isNightInspectionCompleted = true;
        isCurrentNPCAtDesk = false;
        hasDecisionBeenMade = true;

        if (currentNPCObject != null)
        {
            Destroy(currentNPCObject);
            currentNPCObject = null;
        }

        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
        }
        if (ControlPanelBiometricsDisplay.Instance != null)
        {
            ControlPanelBiometricsDisplay.Instance.ClearReadings();
        }

        if (TaskManager.instance != null)
        {
            TaskManager.instance.CompleteGateInspection();
        }

        GameOutcomeManager.Instance.ArchiveCurrentNightForMorningReport();

        EquipmentPickup.PlayPlayerSelfLine(
            "Assets/Phu-Asset/Audio/PlayerVoice/Player_ShiftOverSleep.wav",
            "Shift's over for tonight... Time to head back to bed and get some sleep.",
            "Hết ca trực đêm nay rồi... Về giường ngủ một giấc thôi."
        );
    }

    /// <summary>
    /// Khi đã hoàn thành kiểm tra toàn bộ danh sách NPC
    /// </summary>
    public void CompleteInspectionTask()
    {
        isInspectionActive = false;
        isNightInspectionCompleted = true;
        Debug.Log("[NPCInspectionManager] ĐÃ HOÀN THÀNH TOÀN BỘ KIỂM TRA CỔNG GÁC!");

        if (InspectionDeskInteractable.instance != null)
        {
            InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
        }
        if (ControlPanelBiometricsDisplay.Instance != null)
        {
            ControlPanelBiometricsDisplay.Instance.ClearReadings();
        }

        if (currentNPCObject != null)
        {
            NPCBaseBehavior behavior = currentNPCObject.GetComponentInChildren<NPCBaseBehavior>();
            if (behavior != null) behavior.isInspecting = false;
        }

        if (TaskManager.instance != null)
        {
            TaskManager.instance.CompleteGateInspection();
        }

        // Hiển thị Báo Cáo Ca Trực (Night 1/2) hoặc kích hoạt Good / Bad Ending (Night 3)
        GameOutcomeManager.Instance.OnNightInspectionCompleted();
    }

    // ================= HỆ THỐNG PHỤ ĐỀ & LỜI THOẠI BIỆN HỘ CỦA NPC =================

    /// <summary>
    /// Đảm bảo giao diện phụ đề đối thoại tồn tại trên màn hình
    /// </summary>
    public void EnsureDialogueUI()
    {
        if (dialoguePanel != null && dialogueContentText != null) return;

        Canvas targetCanvas = null;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        foreach (var c in canvases)
        {
            if (c.gameObject.name == "NPCDialogue_Canvas")
            {
                targetCanvas = c;
                break;
            }
        }

        if (targetCanvas == null)
        {
            GameObject canvasGO = new GameObject("NPCDialogue_Canvas");
            targetCanvas = canvasGO.AddComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            targetCanvas.sortingOrder = 160; // Nằm trên cả DocumentInspectionUI (150) để người chơi vừa xem hồ sơ vừa đọc lời thanh minh

            CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGO.AddComponent<GraphicRaycaster>();
        }
        else
        {
            targetCanvas.gameObject.SetActive(true);
        }

        // Tạo khung Panel phụ đề nằm sát đáy màn hình
        GameObject panelGO = new GameObject("NPCDialogue_Panel");
        panelGO.transform.SetParent(targetCanvas.transform, false);

        RectTransform panelRT = panelGO.AddComponent<RectTransform>();
        panelRT.anchorMin = new Vector2(0.5f, 0f);
        panelRT.anchorMax = new Vector2(0.5f, 0f);
        panelRT.pivot = new Vector2(0.5f, 0f);
        panelRT.anchoredPosition = new Vector2(0f, 65f);
        panelRT.sizeDelta = new Vector2(1200f, 100f);

        dialogueCanvasGroup = panelGO.AddComponent<CanvasGroup>();
        dialogueCanvasGroup.alpha = 1f;
        dialogueCanvasGroup.blocksRaycasts = false;
        dialogueCanvasGroup.interactable = false;

        // Tên người nói (Chữ trắng căn giữa)
        GameObject nameGO = new GameObject("SpeakerNameText");
        nameGO.transform.SetParent(panelGO.transform, false);
        RectTransform nameRT = nameGO.AddComponent<RectTransform>();
        nameRT.anchorMin = new Vector2(0f, 1f);
        nameRT.anchorMax = new Vector2(1f, 1f);
        nameRT.pivot = new Vector2(0.5f, 1f);
        nameRT.anchoredPosition = new Vector2(0f, 0f);
        nameRT.sizeDelta = new Vector2(0f, 32f);

        dialogueNameText = nameGO.AddComponent<TextMeshProUGUI>();
        dialogueNameText.fontSize = 22f;
        dialogueNameText.fontStyle = FontStyles.Bold;
        dialogueNameText.color = Color.white;
        dialogueNameText.alignment = TextAlignmentOptions.Center;
        dialogueNameText.raycastTarget = false;

        // Nội dung lời thoại (Dòng chữ trắng chạy căn giữa màn hình, không khung hộp)
        GameObject contentGO = new GameObject("DialogueContentText");
        contentGO.transform.SetParent(panelGO.transform, false);
        RectTransform contentRT = contentGO.AddComponent<RectTransform>();
        contentRT.anchorMin = new Vector2(0f, 0f);
        contentRT.anchorMax = new Vector2(1f, 1f);
        contentRT.pivot = new Vector2(0.5f, 1f);
        contentRT.anchoredPosition = new Vector2(0f, -34f);
        contentRT.sizeDelta = new Vector2(0f, -34f);

        dialogueContentText = contentGO.AddComponent<TextMeshProUGUI>();
        dialogueContentText.fontSize = 23f;
        dialogueContentText.fontStyle = FontStyles.Normal;
        dialogueContentText.color = Color.white;
        dialogueContentText.alignment = TextAlignmentOptions.Top;
        dialogueContentText.textWrappingMode = TMPro.TextWrappingModes.Normal;
        dialogueContentText.raycastTarget = false;

        TMP_FontAsset subtitleFont = TMP_Settings.defaultFontAsset;
        if (subtitleFont == null) subtitleFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/Roboto-Bold SDF");
        if (subtitleFont != null)
        {
            dialogueNameText.font = subtitleFont;
            dialogueContentText.font = subtitleFont;
        }

        // Thêm bóng nhẹ để chữ trắng nổi rõ trên mọi nền sáng/tối
        Shadow nameShadow = nameGO.AddComponent<Shadow>();
        nameShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        nameShadow.effectDistance = new Vector2(1.5f, -1.5f);

        Shadow contentShadow = contentGO.AddComponent<Shadow>();
        contentShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        contentShadow.effectDistance = new Vector2(1.5f, -1.5f);

        dialoguePanel = panelGO;
        dialoguePanel.SetActive(false);
    }

    /// <summary>
    /// Hiển thị lời thoại kèm hiệu ứng gõ chữ và phát âm thanh
    /// </summary>
    public void ShowDialogue(string speakerName, string message, float duration = 5f, AudioClip voiceClip = null)
    {
        // 1. Luôn luôn phát giọng nói lồng tiếng 3D nếu có audio clip (không phụ thuộc vào text)
        if (voiceClip != null)
        {
            PlayVoiceClip(voiceClip);
        }

        // 2. Nếu không có nội dung chữ thì không cần mở khung phụ đề
        if (string.IsNullOrEmpty(message)) return;

        EnsureDialogueUI();
        if (dialoguePanel == null || dialogueContentText == null) return;

        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        typingCoroutine = StartCoroutine(TypeDialogueRoutine(speakerName, message, duration));
    }

    private IEnumerator TypeDialogueRoutine(string speakerName, string fullMessage, float duration)
    {
        dialoguePanel.SetActive(true);
        if (dialogueCanvasGroup != null) dialogueCanvasGroup.alpha = 1f;

        if (dialogueNameText != null)
        {
            dialogueNameText.text = speakerName;
        }

        dialogueContentText.text = "";

        // Tốc độ gõ chữ mượt mà
        float charDelay = 0.02f;
        for (int i = 0; i < fullMessage.Length; i++)
        {
            dialogueContentText.text = fullMessage.Substring(0, i + 1);

            char c = fullMessage[i];
            if (c == '.' || c == '!' || c == '?' || c == ',')
            {
                yield return new WaitForSeconds(0.08f);
            }
            else
            {
                yield return new WaitForSeconds(charDelay);
            }
        }

        dialogueContentText.text = fullMessage;

        yield return new WaitForSeconds(duration);

        if (dialogueCanvasGroup != null)
        {
            float elapsed = 0f;
            float fadeDuration = 0.4f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                dialogueCanvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                yield return null;
            }
        }

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        typingCoroutine = null;
    }

    /// <summary>
    /// Phát âm thanh giọng nói 3D chân thực phát ra từ chính NPC đang đứng ngoài cửa kính bốt gác
    /// </summary>
    public void PlayVoiceClip(AudioClip clip)
    {
        if (clip == null) return;

        if (currentNPCObject != null)
        {
            AudioSource src = currentNPCObject.GetComponent<AudioSource>();
            if (src == null)
            {
                src = currentNPCObject.AddComponent<AudioSource>();
            }

            src.spatialBlend = 0.65f; // Âm thanh định hướng 3D vừa phải để nghe rõ giọng nói qua cửa kính bốt gác
            src.minDistance = 2.5f;
            src.maxDistance = 25f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.pitch = 1.0f;
            src.clip = clip;
            src.volume = 1.0f;
            src.Play();
            return;
        }

        if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(clip);
        }
        else
        {
            AudioSource.PlayClipAtPoint(clip, Camera.main != null ? Camera.main.transform.position : transform.position);
        }
    }

    /// <summary>
    /// Ẩn ngay lập tức khung thoại
    /// </summary>
    public void HideDialogue()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        if (dialoguePanel != null)
        {
            dialoguePanel.SetActive(false);
        }
    }

    /// <summary>
    /// Bắt đầu chuỗi hội thoại biện hộ / thanh minh liên tục khi NPC đứng chờ tại bốt gác
    /// </summary>
    public void StartDefenseDialogueLoop()
    {
        StopDefenseDialogueLoop();
        defenseCycleCoroutine = StartCoroutine(DefenseDialogueLoopRoutine());
    }

    /// <summary>
    /// Dừng chuỗi hội thoại biện hộ khi người chơi đã đưa ra quyết định
    /// </summary>
    public void StopDefenseDialogueLoop()
    {
        if (defenseCycleCoroutine != null)
        {
            StopCoroutine(defenseCycleCoroutine);
            defenseCycleCoroutine = null;
        }
    }

    private IEnumerator DefenseDialogueLoopRoutine()
    {
        if (currentProfile == null) yield break;

        // 1. Câu thoại đầu tiên khi vừa tới trước cửa kính
        string firstLine = !string.IsNullOrEmpty(currentProfile.dialogueOnArrive)
            ? currentProfile.dialogueOnArrive
            : (currentProfile.isMutant
                ? "Officer... I am... normal... Please let me in..."
                : "Hello officer! Here are my papers, please check them!");

        AudioClip arriveVoice = IsBoomerProfile(currentProfile) ? null : currentProfile.GetEffectiveArriveClip();
        float arriveShowTime = (arriveVoice != null && arriveVoice.length > 0) ? Mathf.Max(4.5f, arriveVoice.length + 1.2f) : 5.0f;
        ShowDialogue(currentProfile.npcName, firstLine, arriveShowTime, arriveVoice);

        // Chờ hết câu thoại đầu tiên + nghỉ ngắn
        yield return new WaitForSeconds(arriveShowTime + 1.2f);

        // Nếu NPC này là ĐỘT BIẾN -> Player thốt lên 1 câu cảm thán giật gân/hoảng sợ ngẫu nhiên!
        bool isCurrentMutant = currentProfile.isMutant;
        if (!isCurrentMutant && currentNPCObject != null)
        {
            NPCDogBarkBehavior dogBark = currentNPCObject.GetComponentInChildren<NPCDogBarkBehavior>();
            if (dogBark != null && dogBark.isMutant) isCurrentMutant = true;
        }

        if (isCurrentMutant && isCurrentNPCAtDesk && !hasDecisionBeenMade && currentNPCObject != null && currentNPCObject.activeInHierarchy)
        {
            TriggerPlayerMutantReaction(out float reactionDur);
            yield return new WaitForSeconds(reactionDur + 1.5f);
        }
        else
        {
            yield return new WaitForSeconds(1.8f);
        }

        string[] defenseLines = currentProfile.GetEffectiveDefenseDialogues();
        int lineIdx = 0;

        // Vòng lặp liên tục thanh minh / biện hộ khi đang đứng chờ quyết định
        while (isCurrentNPCAtDesk && !hasDecisionBeenMade && currentNPCObject != null && currentNPCObject.activeInHierarchy)
        {
            string line = (defenseLines != null && defenseLines.Length > 0)
                ? defenseLines[lineIdx % defenseLines.Length]
                : "";

            AudioClip voice = IsBoomerProfile(currentProfile) ? null : currentProfile.GetEffectiveDefenseClip(lineIdx);
            lineIdx++;

            float showTime = (voice != null && voice.length > 0) ? Mathf.Max(4.5f, voice.length + 1.2f) : 5.0f;
            ShowDialogue(currentProfile.npcName, line, showTime, voice);

            // Giữ thoại xong nghỉ 3.5s trước câu tiếp theo
            yield return new WaitForSeconds(showTime + 3.5f);
        }
    }

    private void OnDrawGizmos()
    {
        // 1. Spawn Point (Màu Xanh Biển)
        if (spawnPoint != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(spawnPoint.position, 0.6f);
            Gizmos.DrawRay(spawnPoint.position, spawnPoint.forward * 2.5f);
#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.cyan;
            UnityEditor.Handles.Label(spawnPoint.position + Vector3.up * 1.2f, "🔵 [NPC Spawn Point]");
#endif
        }

        // 2. Inspection Point (Màu Vàng)
        if (inspectionPoint != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(inspectionPoint.position, 0.6f);
#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.yellow;
            UnityEditor.Handles.Label(inspectionPoint.position + Vector3.up * 1.2f, "🟡 [Inspection Zone]");
#endif
            // Đường đi từ Spawn tới Inspection Point
            if (spawnPoint != null)
            {
                Gizmos.color = new Color(0f, 1f, 1f, 0.5f);
                Gizmos.DrawLine(spawnPoint.position, inspectionPoint.position);
            }
        }

        // 3. Pass Destination (Màu Xanh Lá)
        if (passDestination != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(passDestination.position, 0.6f);
#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.green;
            UnityEditor.Handles.Label(passDestination.position + Vector3.up * 1.2f, "🟢 [Pass Destination]");
#endif
            // Tuyến đường cho qua từ Inspection tới Pass
            if (inspectionPoint != null)
            {
                Gizmos.color = new Color(0f, 1f, 0f, 0.5f);
                Gizmos.DrawLine(inspectionPoint.position, passDestination.position);
            }
        }

        // 4. Dismiss Destination (Màu Đỏ)
        if (dismissDestination != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(dismissDestination.position, 0.6f);
#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.red;
            UnityEditor.Handles.Label(dismissDestination.position + Vector3.up * 1.2f, "🔴 [Dismiss Destination]");
#endif
            // Tuyến đường đuổi đi từ Inspection tới Dismiss
            if (inspectionPoint != null)
            {
                Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
                Gizmos.DrawLine(inspectionPoint.position, dismissDestination.position);
            }
        }
    }
}

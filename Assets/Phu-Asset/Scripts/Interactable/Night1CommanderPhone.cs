using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Điện thoại bàn trong bốt gác mở đầu Night 1:
/// - Tự đổ chuông sau khi bắt đầu Night 1 (kèm rung nhẹ để thu hút sự chú ý).
/// - Người chơi nhìn vào bấm [E] để nghe Chỉ Huy gọi điện hỏi thăm, động viên sau 6 năm bị xâm lược,
///   báo chỉ còn 3 đêm nữa khi sương tan sẽ cử đội giải cứu tới, dặn cứu càng nhiều người thật càng tốt và chúc may mắn.
/// - Giọng Chỉ Huy trầm ấm, mượt mà, đồng bộ phụ đề Anh / Việt theo LocalizationManager.
/// </summary>
public class Night1CommanderPhone : Interactable
{
    public static Night1CommanderPhone Instance { get; private set; }

    [Serializable]
    public class CommanderLine
    {
        [TextArea(2, 4)] public string englishSubtitle;
        [TextArea(2, 4)] public string vietnameseSubtitle;
        public AudioClip voiceClip;
        public float pauseAfterLine = 0.45f;
    }

    [Header("=== CÀI ĐẶT CUỘC GỌI ===")]
    [Tooltip("Chỉ tự đổ chuông ở màn Night 1 (tránh lặp lại cuộc gọi mở đầu ở Night 2/3)")]
    public bool onlyInNight1 = true;

    [Tooltip("Thời gian trễ (giây) sau khi nhân vật mở mắt tỉnh dậy xong thì điện thoại mới bắt đầu reo")]
    public float ringDelayAfterStart = 5.0f;

    [Tooltip("Cho phép nghe lại cuộc gọi sau khi đã nghe xong hay không")]
    public bool allowReplayAfterFinished = false;

    [Header("=== HIỆU ỨNG RUNG & ÂM THANH CHUÔNG ===")]
    public bool vibrateWhileRinging = true;
    public float vibrationAmount = 0.004f;
    [Range(0f, 1f)] public float ringVolume = 0.85f;
    [Range(0f, 1f)] public float voiceVolume = 1.0f;

    public AudioClip phoneRingClip;
    public AudioClip phonePickupClip;
    public AudioClip phoneHangupClip;

    [Header("=== LỜI THOẠI & GIỌNG NÓI CHỈ HUY ===")]
    public string speakerNameEN = "Commander";
    public string speakerNameVI = "Chỉ Huy";
    public CommanderLine[] commanderLines;

    [Header("=== CÂU TỰ NHỦ CỦA PLAYER SAU KHI CÚP MÁY (NHẮC LẤY ĐÈN PIN) ===")]
    public bool playPlayerAfterCallLine = true;
    public string playerSpeakerNameEN = "Officer";
    public string playerSpeakerNameVI = "Sĩ Quan";
    [TextArea(1, 3)] public string playerAfterCallEN = "Alright... I'd better go grab my flashlight before the shift starts.";
    [TextArea(1, 3)] public string playerAfterCallVI = "Được rồi... Mình nên đi lấy đèn pin trước khi ca trực bắt đầu.";
    public AudioClip playerAfterCallClip;
    public float playerLineDelayAfterHangup = 0.55f;

    private AudioSource ringAudioSource;
    private AudioSource voiceAudioSource;
    private Vector3 originalLocalPos;
    private Quaternion originalLocalRot;

    private bool isRinging = false;
    private bool isCallInProgress = false;
    private bool hasCompletedCall = false;

    public bool HasCompletedCall => hasCompletedCall;
    public bool IsCallInProgress => isCallInProgress;

    /// <summary>
    /// Bỏ qua ngay lập tức cuộc gọi Chỉ Huy (dùng cho phím tắt test K / F1).
    /// </summary>
    public void SkipCallImmediately()
    {
        StopAllCoroutines();
        isRinging = false;
        isCallInProgress = false;
        hasCompletedCall = true;
        promptMessage = "";

        if (ringAudioSource != null && ringAudioSource.isPlaying) ringAudioSource.Stop();
        if (voiceAudioSource != null && voiceAudioSource.isPlaying) voiceAudioSource.Stop();

        transform.localPosition = originalLocalPos;
        transform.localRotation = originalLocalRot;

        if (NPCInspectionManager.instance != null)
        {
            NPCInspectionManager.instance.HideDialogue();
        }
        Debug.Log("[Night1CommanderPhone] Đã bỏ qua nhanh cuộc gọi Chỉ Huy!");
    }

    private const string AUDIO_FOLDER = "Assets/Phu-Asset/Audio/CommanderPhone/";

    private void Awake()
    {
        Instance = this;
        EnsureDefaultLines();
        AutoLoadAudioClipsIfMissing();
        EnsureInteractCollider();

        originalLocalPos = transform.localPosition;
        originalLocalRot = transform.localRotation;

        // AudioSource 3D cho tiếng chuông reo phát ra từ chiếc điện thoại trên bàn
        ringAudioSource = gameObject.AddComponent<AudioSource>();
        ringAudioSource.playOnAwake = false;
        ringAudioSource.loop = true;
        ringAudioSource.spatialBlend = 1.0f;
        ringAudioSource.rolloffMode = AudioRolloffMode.Linear;
        ringAudioSource.minDistance = 2.0f;
        ringAudioSource.maxDistance = 18.0f;
        ringAudioSource.volume = ringVolume;

        // AudioSource cho giọng nói Chỉ Huy (rõ ràng, trầm ấm ngay sát tai)
        voiceAudioSource = gameObject.AddComponent<AudioSource>();
        voiceAudioSource.playOnAwake = false;
        voiceAudioSource.loop = false;
        voiceAudioSource.spatialBlend = 0.2f;
        voiceAudioSource.volume = voiceVolume;

        promptMessage = "";
    }

    private void Start()
    {
        if (onlyInNight1 && !IsNight1Scene())
        {
            hasCompletedCall = true;
            promptMessage = "";
            return;
        }

        // Nếu load lại từ Continue và người chơi đã nghe điện thoại trước đó -> bỏ qua, KHÔNG đổ chuông lại!
        if (SaveSlotManager.IsContinuePhoneDone())
        {
            hasCompletedCall = true;
            isRinging = false;
            promptMessage = "";
            return;
        }

        StartCoroutine(StartRingingRoutine());
    }

    private bool IsNight1Scene()
    {
        string sceneName = SceneManager.GetActiveScene().name.ToLowerInvariant();
        return sceneName.Contains("night-1") || sceneName.Contains("night 1") || sceneName.Contains("night1");
    }

    private void EnsureInteractCollider()
    {
        if (GetComponent<Collider>() != null || GetComponentInChildren<Collider>() != null) return;

        BoxCollider box = gameObject.AddComponent<BoxCollider>();
        Renderer rend = GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            Bounds b = rend.bounds;
            box.center = transform.InverseTransformPoint(b.center);
            Vector3 localSize = transform.InverseTransformVector(b.size);
            box.size = new Vector3(
                Mathf.Max(0.25f, Mathf.Abs(localSize.x)),
                Mathf.Max(0.25f, Mathf.Abs(localSize.y)),
                Mathf.Max(0.25f, Mathf.Abs(localSize.z))
            );
        }
        else
        {
            box.size = new Vector3(0.35f, 0.25f, 0.35f);
        }
    }

    private IEnumerator StartRingingRoutine()
    {
        // Chờ hiệu ứng chớp mắt mới ngủ dậy chạy xong hoàn toàn
        while (WakeUpBlinkEffect.IsWakingUp)
        {
            yield return null;
        }

        // Sau khi tỉnh dậy hoàn toàn, chờ 5 giây yên lặng rồi điện thoại mới đổ chuông
        yield return new WaitForSeconds(Mathf.Max(0f, ringDelayAfterStart));
        if (isCallInProgress || hasCompletedCall) yield break;

        isRinging = true;
        promptMessage = "Answer Phone";

        if (phoneRingClip != null && ringAudioSource != null)
        {
            ringAudioSource.clip = phoneRingClip;
            ringAudioSource.volume = ringVolume;
            ringAudioSource.Play();
        }
    }

    private void Update()
    {
        if (!isRinging || !vibrateWhileRinging) return;

        // Đồng bộ 100% nhịp rung theo đúng thời điểm phát của ringAudioSource (0s..1.6s reo = rung, 1.6s..3.8s nghỉ = đứng yên)
        if (ringAudioSource == null || !ringAudioSource.isPlaying)
        {
            transform.localPosition = originalLocalPos;
            transform.localRotation = originalLocalRot;
            return;
        }

        float cycle = ringAudioSource.time;
        if (cycle >= 0f && cycle < 1.6f)
        {
            float shakeX = Mathf.Sin(Time.time * 95f) * vibrationAmount;
            float shakeZ = Mathf.Cos(Time.time * 85f) * vibrationAmount;
            float tilt = Mathf.Sin(Time.time * 75f) * 2.2f;
            transform.localPosition = originalLocalPos + new Vector3(shakeX, 0f, shakeZ);
            transform.localRotation = originalLocalRot * Quaternion.Euler(0f, 0f, tilt);
        }
        else
        {
            transform.localPosition = originalLocalPos;
            transform.localRotation = originalLocalRot;
        }
    }

    public override void Interact()
    {
        if (isCallInProgress) return;
        if (hasCompletedCall && !allowReplayAfterFinished) return;

        base.Interact();
        StartCoroutine(PlayCommanderCallRoutine());
    }

    private IEnumerator PlayCommanderCallRoutine()
    {
        isRinging = false;
        isCallInProgress = true;
        promptMessage = "";

        // Dừng chuông và trả điện thoại về vị trí đứng yên
        if (ringAudioSource != null && ringAudioSource.isPlaying)
        {
            ringAudioSource.Stop();
        }
        transform.localPosition = originalLocalPos;
        transform.localRotation = originalLocalRot;

        // Tiếng nhấc máy
        if (phonePickupClip != null && voiceAudioSource != null)
        {
            voiceAudioSource.PlayOneShot(phonePickupClip, 0.9f);
        }
        yield return new WaitForSeconds(0.45f);

        // Phát lần lượt 5 câu thoại của Chỉ Huy kèm phụ đề
        for (int i = 0; i < commanderLines.Length; i++)
        {
            CommanderLine line = commanderLines[i];
            if (line == null) continue;

            bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
            string speaker = isVi ? speakerNameVI : speakerNameEN;
            string subtitle = isVi && !string.IsNullOrEmpty(line.vietnameseSubtitle)
                ? line.vietnameseSubtitle
                : line.englishSubtitle;

            float clipLen = (line.voiceClip != null && line.voiceClip.length > 0.1f)
                ? line.voiceClip.length
                : Mathf.Clamp(subtitle.Length * 0.055f, 3.0f, 7.0f);

            if (line.voiceClip != null && voiceAudioSource != null)
            {
                voiceAudioSource.clip = line.voiceClip;
                voiceAudioSource.volume = voiceVolume;
                voiceAudioSource.Play();
            }

            if (NPCInspectionManager.instance != null)
            {
                NPCInspectionManager.instance.ShowDialogue(speaker, subtitle, clipLen + 0.35f, null);
            }

            yield return new WaitForSeconds(clipLen + Mathf.Max(0.15f, line.pauseAfterLine));
        }

        // Tiếng gác máy
        if (phoneHangupClip != null && voiceAudioSource != null)
        {
            voiceAudioSource.PlayOneShot(phoneHangupClip, 0.9f);
        }

        // Sau khi cúp máy -> Player tự nói nhắc lấy súng
        if (playPlayerAfterCallLine)
        {
            yield return new WaitForSeconds(Mathf.Max(0.2f, playerLineDelayAfterHangup));

            bool isVi = LocalizationManager.Instance != null && LocalizationManager.Instance.IsVietnamese;
            string pSpeaker = isVi ? playerSpeakerNameVI : playerSpeakerNameEN;
            string pSubtitle = isVi && !string.IsNullOrEmpty(playerAfterCallVI) ? playerAfterCallVI : playerAfterCallEN;

            float pLen = (playerAfterCallClip != null && playerAfterCallClip.length > 0.1f)
                ? playerAfterCallClip.length
                : 3.2f;

            if (playerAfterCallClip != null)
            {
                if (AudioManager.instance != null)
                    AudioManager.instance.PlaySFX(playerAfterCallClip);
                else if (voiceAudioSource != null)
                    voiceAudioSource.PlayOneShot(playerAfterCallClip, 1.0f);
            }

            if (NPCInspectionManager.instance != null)
            {
                NPCInspectionManager.instance.ShowDialogue(pSpeaker, pSubtitle, pLen + 0.8f, null);
            }
        }

        isCallInProgress = false;
        hasCompletedCall = true;
        promptMessage = allowReplayAfterFinished ? "Answer Phone" : "";
        SaveSlotManager.SaveCurrentGame();
    }

    private void EnsureDefaultLines()
    {
        if (commanderLines != null && commanderLines.Length > 0) return;

        commanderLines = new CommanderLine[]
        {
            new CommanderLine
            {
                englishSubtitle = "Officer... do you copy? This is Command. How are you holding up out there?",
                vietnameseSubtitle = "Sĩ quan... nghe rõ không? Chỉ huy đây. Ngoài đó cậu vẫn ổn chứ?",
                pauseAfterLine = 0.45f
            },
            new CommanderLine
            {
                englishSubtitle = "Six long years since the invasion began... and you're still holding that border post together. You've done damn good work.",
                vietnameseSubtitle = "Đã sáu năm dài kể từ ngày cuộc xâm lược nổ ra... vậy mà cậu vẫn giữ vững chốt biên giới đó. Cậu đã làm rất tốt.",
                pauseAfterLine = 0.5f
            },
            new CommanderLine
            {
                englishSubtitle = "Listen closely. Just three more nights. Once the fog clears in three nights, we're sending a rescue team straight to your post to pull you out.",
                vietnameseSubtitle = "Nghe kỹ đây. Chỉ còn ba đêm nữa thôi. Khi sương tan sau ba đêm, chúng tôi sẽ điều đội giải cứu thẳng tới chốt để đón cậu về.",
                pauseAfterLine = 0.5f
            },
            new CommanderLine
            {
                englishSubtitle = "Until then, stay sharp at that window. Check every face, every document... and save as many real people as you can.",
                vietnameseSubtitle = "Từ giờ đến lúc đó, hãy thật tỉnh táo ở ô cửa kiểm tra. Soát kỹ từng người, từng giấy tờ... và cứu được càng nhiều người thật càng tốt.",
                pauseAfterLine = 0.5f
            },
            new CommanderLine
            {
                englishSubtitle = "Hold the line just a little longer. Good luck out there, officer... Command out.",
                vietnameseSubtitle = "Cố trụ thêm một chút nữa thôi. Chúc may mắn nhé, sĩ quan... Hết.",
                pauseAfterLine = 0.35f
            }
        };
    }

    [ContextMenu("Tự Nạp Toàn Bộ Audio Chỉ Huy")]
    public void AutoLoadAudioClipsIfMissing()
    {
#if UNITY_EDITOR
        if (phoneRingClip == null)
            phoneRingClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(AUDIO_FOLDER + "Phone_Ringtone.wav");
        if (phonePickupClip == null)
            phonePickupClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(AUDIO_FOLDER + "Phone_Pickup.wav");
        if (phoneHangupClip == null)
            phoneHangupClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(AUDIO_FOLDER + "Phone_Hangup.wav");

        string[] clipNames = new string[]
        {
            "Commander_01_Greeting.wav",
            "Commander_02_SixYears.wav",
            "Commander_03_ThreeNights.wav",
            "Commander_04_SaveHumans.wav",
            "Commander_05_GoodLuck.wav"
        };

        EnsureDefaultLines();
        for (int i = 0; i < commanderLines.Length && i < clipNames.Length; i++)
        {
            if (commanderLines[i].voiceClip == null)
            {
                commanderLines[i].voiceClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(AUDIO_FOLDER + clipNames[i]);
            }
        }

        if (playerAfterCallClip == null)
        {
            playerAfterCallClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/PlayerVoice/Player_GetGun.wav");
        }
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureDefaultLines();
        AutoLoadAudioClipsIfMissing();
    }
#endif
}

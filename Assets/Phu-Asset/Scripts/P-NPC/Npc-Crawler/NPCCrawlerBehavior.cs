using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// The Crawler Mutant:
/// 1. Walks normally to the window desk outside the guard booth.
/// 2. Speaks dialogue and converses with the player outside for a few seconds.
/// 3. Suddenly vanishes into thin air from outside the window!
/// 4. Waits patiently inside the booth behind the player until the player ACTUALLY turns around
///    (facing into the room, angle > 100 degrees from window).
/// 5. The instant the player turns around, a horrifying jumpscare model (auto-detected 'jumpscarebehind')
///    launches airborne and flies directly into the camera screen with zero chance to dodge!
/// 6. Plays deafening jumpscare screech, shakes the screen violently, thrashes on camera,
///    and then vanishes completely, advancing the inspection queue.
/// </summary>
public class NPCCrawlerBehavior : NPCBaseBehavior
{
    [Header("=== DIALOGUE & VANISH TIMING ===")]
    [UnityEngine.Serialization.FormerlySerializedAs("deskWaitBeforeVanish")]
    [Tooltip("How long Crawler talks outside the window before vanishing (seconds)")]
    public float talkDurationBeforeVanish = 5.0f;
    public float deskWaitBeforeVanish { get => talkDurationBeforeVanish; set => talkDurationBeforeVanish = value; }

    [Header("=== JUMPSCARE MODEL & BEHIND SETTINGS ===")]
    [Tooltip("Drag the jumpscare model (e.g. jumpscarebehind) here. Auto-detects in scene if null.")]
    public GameObject jumpscareModel;

    [Tooltip("Point where the jumpscare model begins its flight. Auto-detects in scene if null.")]
    public Transform customBehindPoint;

    [Tooltip("Fallback distance behind the player inside the booth (meters) if no point is set")]
    public float behindDistance = 1.4f;
    public float preferredBehindDistance { get => behindDistance; set => behindDistance = value; }

    [Header("=== TURN-AROUND DETECTION ===")]
    [Tooltip("Angle from the window desk required to count as turning around (default 100 degrees)")]
    public float turnAroundAngleThreshold = 100f;

    [Tooltip("Chỉ phát tiếng thì thầm 1 lần duy nhất khi vừa biến ra sau lưng, không lặp lại")]
    public bool whisperOnlyOnce = true;

    [Tooltip("Khoảng thời gian lặp lại tiếng thì thầm nếu không bật whisperOnlyOnce (giây)")]
    public float audioReminderInterval = 4.0f;

    [Header("=== AIRBORNE FACE LUNGE SETTINGS ===")]
    [Tooltip("Duration of the flight straight into player camera (seconds)")]
    public float flyDuration = 0.20f;

    [Tooltip("Upward arc height during the leap (meters)")]
    public float leapHeightArc = 0.25f;

    [Tooltip("Distance from camera lens when latched on (meters)")]
    public float faceLatchDistance = 0.25f;

    [Tooltip("Duration thrashing on player screen before vanishing (seconds)")]
    public float faceScareDuration = 0.95f;

    [Header("=== CAMERA SHAKE & IMPACT ===")]
    public float cameraShakeDuration = 0.7f;
    public float cameraShakeMagnitude = 0.55f;

    [Header("=== AUDIO EFFECTS ===")]
    public AudioClip vanishSound;
    public AudioClip behindWhisperSound;
    public AudioClip jumpscareRoarSound;

    [Header("=== INSPECTION PROGRESSION ===")]
    [Tooltip("Automatically advance inspection queue after Crawler scares and vanishes")]
    public bool advanceInspectionQueue = true;

    [Header("=== STATE ===")]
    public bool hasVanishedFromWindow = false;
    public bool isWaitingBehindPlayer = false;
    public bool hasAttackedPlayer = false;

    private Renderer[] allRenderers;
    private Collider rootCollider;
    private Coroutine ambushCoroutine;

    protected override void Awake()
    {
        base.Awake();

        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.minDistance = 2f;
            audioSource.maxDistance = 35f;
        }

        allRenderers = GetComponentsInChildren<Renderer>(true);
        rootCollider = GetComponent<Collider>();
        if (rootCollider == null) rootCollider = GetComponentInChildren<Collider>();

#if UNITY_EDITOR
        if (vanishSound == null)
            vanishSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/Horror Sound FX/Dark/Squishing_Short_01.wav");

        if (behindWhisperSound == null)
            behindWhisperSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/Horror Sound FX/Dark/Drn_Chrom_01.wav");

        if (jumpscareRoarSound == null)
        {
            jumpscareRoarSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/Horror Sound FX/Impacts & Hits/JumpScare.wav");
            if (jumpscareRoarSound == null)
            {
                jumpscareRoarSound = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Phu-Asset/Audio/Horror Sound FX/Dark/Breaking_Bones_01.wav");
            }
        }
#endif
    }

    protected override void Start()
    {
        base.Start();

        // Auto-detect user created jumpscarebehind (whether active or inactive)
        if (jumpscareModel == null)
        {
            jumpscareModel = FindSceneObject("jumpscarebehind", "JumpScareBehind", "BehindJumpScare", "JumpscareBehind");
        }

        if (customBehindPoint == null)
        {
            if (jumpscareModel != null)
            {
                customBehindPoint = jumpscareModel.transform;
            }
            else
            {
                GameObject behindObj = FindSceneObject("jumpscarebehind", "JumpScareBehind", "BehindJumpScare", "JumpscareBehind");
                if (behindObj != null) customBehindPoint = behindObj.transform;
            }
        }

        // Initially deactivate jumpscare model in scene if assigned
        if (jumpscareModel != null && jumpscareModel.scene.IsValid() && jumpscareModel != gameObject)
        {
            jumpscareModel.SetActive(false);
        }
    }

    private GameObject FindSceneObject(params string[] possibleNames)
    {
        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        foreach (var targetName in possibleNames)
        {
            string cleanTarget = targetName.Replace(" ", "").Replace("_", "").ToLower();
            foreach (var t in all)
            {
                if (t != null && t.gameObject.scene.IsValid())
                {
                    string cleanObjName = t.name.Replace(" ", "").Replace("_", "").ToLower();
                    if (cleanObjName.Equals(cleanTarget) || cleanObjName.Contains(cleanTarget))
                    {
                        return t.gameObject;
                    }
                }
            }
        }
        return null;
    }

    public override void MoveToInspectionPoint()
    {
        hasVanishedFromWindow = false;
        isWaitingBehindPlayer = false;
        hasAttackedPlayer = false;
        SetModelVisibility(true);

        base.MoveToInspectionPoint();
    }

    public override void StartInspection()
    {
        if (isInspecting) return;
        base.StartInspection();

        if (ambushCoroutine != null) StopCoroutine(ambushCoroutine);
        ambushCoroutine = StartCoroutine(CrawlerBehindAmbushSequence());
    }


    private new void GetPlayerCameraOrHead(out Vector3 eyePos, out Vector3 forwardDir)
    {
        // 1. Locate the active Player GameObject in the scene
        GameObject playerObj = null;
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        if (pc != null) playerObj = pc.gameObject;

        if (playerObj == null)
        {
            GameObject[] taggedPlayers = GameObject.FindGameObjectsWithTag("Player");
            foreach (var p in taggedPlayers)
            {
                if (p.GetComponent<CharacterController>() != null || p.GetComponent<PlayerController>() != null)
                {
                    playerObj = p;
                    break;
                }
            }
            if (playerObj == null && taggedPlayers.Length > 0) playerObj = taggedPlayers[0];
        }

        // 2. Camera reference in scene
        Camera mainCam = Camera.main;
        if (mainCam == null) mainCam = FindAnyObjectByType<Camera>();

        // 3. If Player is found in booth:
        if (playerObj != null)
        {
            Vector3 playerPos = playerObj.transform.position;

            // If mainCam is within 3.5 meters of Player, it is correctly following the player!
            if (mainCam != null && Vector3.Distance(mainCam.transform.position, playerPos) < 3.5f)
            {
                eyePos = mainCam.transform.position;
                forwardDir = mainCam.transform.forward;
                return;
            }

            // Otherwise, mainCam was NOT updated by Cinemachine yet (still at old spawn house)!
            // Retrieve actual head/eye position directly from Player's HeadTarget, CM_FirstPreson, or camera
            Transform head = playerObj.transform.Find("HeadTarget");
            if (head == null) head = playerObj.transform.Find("CM_FirstPreson");
            if (head == null)
            {
                Camera childCam = playerObj.GetComponentInChildren<Camera>();
                if (childCam != null) head = childCam.transform;
            }

            if (head != null)
            {
                eyePos = head.position;
                forwardDir = head.forward;
                return;
            }

            eyePos = playerPos + Vector3.up * 1.6f;
            forwardDir = playerObj.transform.forward;
            return;
        }

        // 4. Fallback to mainCam if no Player object
        if (mainCam != null)
        {
            eyePos = mainCam.transform.position;
            forwardDir = mainCam.transform.forward;
            return;
        }

        // 5. Fallback relative to NPC position
        eyePos = transform.position + transform.forward * 2f + Vector3.up * 1.6f;
        forwardDir = -transform.forward;
    }

    private Vector3 GetBehindJumpScarePosition(out Quaternion rotation)
    {
        // 1. If assigned in inspector and is a valid scene object
        if (customBehindPoint != null && customBehindPoint.gameObject.scene.IsValid())
        {
            rotation = customBehindPoint.rotation;
            return customBehindPoint.position;
        }

        // 2. Search scene for JumpscareBehiand
        GameObject sceneBehind = FindSceneObject("JumpscareBehiand", "jumpscarebehind", "BehindJumpScare", "JumpscareBehind");
        if (sceneBehind != null)
        {
            customBehindPoint = sceneBehind.transform;
            rotation = sceneBehind.transform.rotation;
            return sceneBehind.transform.position;
        }

        // 3. Fallback dynamically behind the player
        GetPlayerCameraOrHead(out Vector3 eyePos, out Vector3 forwardDir);
        Vector3 flatForward = new Vector3(forwardDir.x, 0f, forwardDir.z).normalized;
        if (flatForward == Vector3.zero) flatForward = Vector3.forward;
        Vector3 behindPos = eyePos - flatForward * behindDistance;
        behindPos.y = transform.position.y;
        rotation = Quaternion.LookRotation(flatForward);
        return behindPos;
    }

    private IEnumerator CrawlerBehindAmbushSequence()
    {
        Debug.Log($"[NPCCrawlerBehavior] Arrived at window desk. Talking with officer for {talkDurationBeforeVanish}s...");

        // 1. TALK AT WINDOW: Give player time to hear dialogue and inspect papers
        yield return new WaitForSeconds(talkDurationBeforeVanish);

        // 2. DISAPPEAR from outside window
        hasVanishedFromWindow = true;
        PlaySound(vanishSound, 0.9f);
        SetModelVisibility(false);

        if (agent != null) agent.enabled = false;
        if (rootCollider != null) rootCollider.enabled = false;

        yield return new WaitForSeconds(0.2f);

        // 3. PREPARE JUMPSCARE MODEL
        Vector3 deskPos = (inspectionPoint != null) ? inspectionPoint.position : transform.position;

        // Resolve Jumpscare Model (Support Scene Objects AND Project Prefabs)
        GameObject scarePrefabOrSceneObj = jumpscareModel;
        if (scarePrefabOrSceneObj == null)
        {
            scarePrefabOrSceneObj = FindSceneObject("JumpScare", "jumpscarebehind", "JumpscareBehiand", "BehindJumpScare");
#if UNITY_EDITOR
            if (scarePrefabOrSceneObj == null)
            {
                scarePrefabOrSceneObj = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Phu-Asset/Prefabs/JumpScare/JumpScare.prefab");
            }
#endif
        }

        // Get exact position of user's behind jumpscare point inside booth
        Vector3 behindPos = GetBehindJumpScarePosition(out Quaternion behindRot);

        GetPlayerCameraOrHead(out Vector3 playerEyePos, out Vector3 playerFwd);

        // Face the player inside the booth
        Vector3 toPlayer = (playerEyePos - behindPos);
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > 0.01f)
        {
            behindRot = Quaternion.LookRotation(toPlayer.normalized);
        }

        // Instantiate or activate Jumpscare Model STRICTLY at behind jumpscare point
        GameObject activeScareObject = null;
        if (scarePrefabOrSceneObj != null)
        {
            if (scarePrefabOrSceneObj.scene.IsValid())
            {
                scarePrefabOrSceneObj.transform.position = behindPos;
                scarePrefabOrSceneObj.transform.rotation = behindRot;
                scarePrefabOrSceneObj.SetActive(true);
                activeScareObject = scarePrefabOrSceneObj;
            }
            else
            {
                activeScareObject = Instantiate(scarePrefabOrSceneObj, behindPos, behindRot);
                activeScareObject.SetActive(true);
            }
        }

        // Keep normal NPC mutant body completely invisible
        SetModelVisibility(false);
        transform.position = behindPos; // Move AudioSource to behind point for whisper sound

        isWaitingBehindPlayer = true;
        PlaySound(behindWhisperSound, 0.85f);
        Debug.Log($"[NPCCrawlerBehavior] Vanished from window! Jumpscare model is waiting at behind point {behindPos}. WAITING FOR TURN-AROUND...");

        // 4. WAIT UNTIL PLAYER ACTUALLY TURNS AROUND TOWARDS THE BEHIND JUMPSCARE POINT
        bool playerTurnedAround = false;
        float reminderTimer = 0f;

        while (!playerTurnedAround)
        {
            GetPlayerCameraOrHead(out Vector3 currentEyePos, out Vector3 currentFwd);

            Vector3 toMonster = (behindPos - currentEyePos);
            toMonster.y = 0f;
            toMonster.Normalize();

            Vector3 currentToDesk = (deskPos - currentEyePos);
            currentToDesk.y = 0f;
            currentToDesk.Normalize();

            Vector3 fwdFlat = currentFwd;
            fwdFlat.y = 0f;
            fwdFlat.Normalize();

            float angleToMonster = Vector3.Angle(fwdFlat, toMonster);
            float angleFromDesk = Vector3.Angle(fwdFlat, currentToDesk);

            // Player turns around when looking towards behind point or away from window
            if (angleToMonster <= 75f || angleFromDesk >= 90f)
            {
                playerTurnedAround = true;
                Debug.Log($"[NPCCrawlerBehavior] Player turned around towards jumpscare! (AngleToMonster: {angleToMonster:F1} deg). LAUNCHING DIRECTLY AT CAMERA!");
                break;
            }

            // Periodic audio whispers behind the player (chỉ lặp lại nếu không bật whisperOnlyOnce)
            if (!whisperOnlyOnce)
            {
                reminderTimer += Time.deltaTime;
                if (reminderTimer >= audioReminderInterval)
                {
                    reminderTimer = 0f;
                    PlaySound(behindWhisperSound, 0.9f);
                }
            }

            yield return null;
        }

        // 5. FLY FROM 'JumpscareBehiand' DIRECTLY AT PLAYER'S EYES / CAMERA
        yield return StartCoroutine(FlyAndLatchOnPlayerFace(activeScareObject, behindPos));

        // 6. VANISH COMPLETELY
        if (activeScareObject != null)
        {
            if (activeScareObject.scene.IsValid() && activeScareObject != scarePrefabOrSceneObj)
            {
                Destroy(activeScareObject);
            }
            else
            {
                activeScareObject.SetActive(false);
            }
        }
        SetModelVisibility(false);
        Debug.Log("[NPCCrawlerBehavior] Jumpscare completed. Vanished completely!");

        if (advanceInspectionQueue && NPCInspectionManager.instance != null)
        {
            if (InspectionDeskInteractable.instance != null)
            {
                InspectionDeskInteractable.instance.SetDocumentsAvailable(false);
            }

            if (!NPCInspectionManager.instance.hasDecisionBeenMade)
            {
                NPCInspectionManager.instance.RejectCurrentNPC();
            }
        }

        Destroy(gameObject, 0.2f);
    }

    private static new Transform FindDeepChild(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                return child;
            Transform result = FindDeepChild(child, name);
            if (result != null)
                return result;
        }
        return null;
    }

    private IEnumerator FlyAndLatchOnPlayerFace(GameObject scareObject, Vector3 startFlyPos)
    {
        hasAttackedPlayer = true;
        isWaitingBehindPlayer = false;

        if (scareObject == null) yield break;

        scareObject.SetActive(true);
        Transform scareTransform = scareObject.transform;
        scareTransform.SetParent(null, true);
        scareTransform.position = startFlyPos;

        // Tắt Collider & NavMeshAgent để bay thẳng vào ống kính không bị cản bởi tường/bàn
        foreach (var col in scareObject.GetComponentsInChildren<Collider>(true)) col.enabled = false;
        foreach (var nav in scareObject.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) nav.enabled = false;

        // Trigger jumpscare animation (tắt RootMotion để không kéo lệch vị trí)
        Animator anim = scareObject.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.applyRootMotion = false;
            anim.enabled = true;
            anim.Play(0, 0, 0f);
        }

        // Disable player movement temporarily during jumpscare so player cannot dodge
        PlayerController pc = FindAnyObjectByType<PlayerController>();
        bool wasPcEnabled = (pc != null && pc.enabled);
        if (pc != null) pc.enabled = false;

        Camera cam = Camera.main ?? FindAnyObjectByType<Camera>();
        Unity.Cinemachine.CinemachinePanTilt panTilt = FindAnyObjectByType<Unity.Cinemachine.CinemachinePanTilt>();

        // Find face/head transform on the monster (HeadTarget, frontface, head)
        Transform monsterFace = FindDeepChild(scareTransform, "HeadTarget");
        if (monsterFace == null) monsterFace = FindDeepChild(scareTransform, "frontface");
        if (monsterFace == null) monsterFace = FindDeepChild(scareTransform, "head");
        if (monsterFace == null) monsterFace = FindDeepChild(scareTransform, "Head");

        // Play loud jumpscare screech
        PlaySound(jumpscareRoarSound, 1.0f);

        // Khoảng cách bám sát mặt camera + dịch phải & xuống nhẹ để mặt quái nằm chính giữa khung hình
        float effectiveLatchDist = Mathf.Clamp(faceLatchDistance, 0.38f, 0.55f);
        Vector2 screenCenterFix = new Vector2(0.09f, -0.10f);

        Vector3 initialHeadOffset = (monsterFace != null)
            ? (monsterFace.position - scareTransform.position)
            : (scareTransform.up * 1.45f);
        Vector3 startHeadPos = startFlyPos + initialHeadOffset;

        float elapsed = 0f;
        float duration = Mathf.Max(0.15f, flyDuration);

        // HIGH-SPEED AIRBORNE FLIGHT STRAIGHT INTO PLAYER'S CAMERA LENS
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float easeIn = t * t;

            Vector3 eyePos = cam != null ? cam.transform.position : PlayerCameraJumpscarePoint.GetJumpscarePosition(0f);
            Vector3 camFwd = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 camUp = cam != null ? cam.transform.up : Vector3.up;
            Vector3 camRight = cam != null ? cam.transform.right : Vector3.right;
            Vector3 targetFacePos = eyePos + camFwd * effectiveLatchDist + camRight * screenCenterFix.x + camUp * screenCenterFix.y;

            Vector3 currentFacePos = Vector3.Lerp(startHeadPos, targetFacePos, easeIn);
            scareTransform.rotation = Quaternion.LookRotation(-camFwd, camUp);

            Vector3 headOffset = (monsterFace != null)
                ? (monsterFace.position - scareTransform.position)
                : (scareTransform.up * 1.45f);
            scareTransform.position = currentFacePos - headOffset;

            yield return null;
        }

        // IMPACT: Trigger violent screen shake
        TriggerCameraShake();

        // LATCH ON SCREEN: Gắn thẳng làm con của Camera.main để bám chặt giữa khung hình không bị lệch!
        if (cam != null)
        {
            scareTransform.SetParent(cam.transform, true);
        }

        float scareElapsed = 0f;
        while (scareElapsed < faceScareDuration)
        {
            scareElapsed += Time.deltaTime;

            if (panTilt != null)
            {
                panTilt.PanAxis.Value += Random.Range(-3.5f, 3.5f);
                panTilt.TiltAxis.Value = Mathf.Clamp(panTilt.TiltAxis.Value + Random.Range(-2.5f, 2.5f), -70f, 70f);
            }

            if (cam != null)
            {
                Vector3 jitter = Random.insideUnitSphere * 0.02f;
                Vector3 targetFacePos = cam.transform.position
                    + cam.transform.forward * effectiveLatchDist
                    + cam.transform.right * screenCenterFix.x
                    + cam.transform.up * screenCenterFix.y
                    + jitter;
                scareTransform.rotation = Quaternion.LookRotation(-cam.transform.forward, cam.transform.up);

                Vector3 headOffset = (monsterFace != null)
                    ? (monsterFace.position - scareTransform.position)
                    : (scareTransform.up * 1.45f);
                scareTransform.position = targetFacePos - headOffset;
            }

            yield return null;
        }

        scareTransform.SetParent(null, true);

        if (pc != null && wasPcEnabled) pc.enabled = true;
    }


    private void SetModelVisibility(bool visible)
    {
        if (allRenderers == null || allRenderers.Length == 0)
        {
            allRenderers = GetComponentsInChildren<Renderer>(true);
        }

        foreach (var r in allRenderers)
        {
            if (r != null) r.enabled = visible;
        }
    }

    private void TriggerCameraShake()
    {
        if (CameraShake.instance != null)
        {
            CameraShake.instance.Shake(cameraShakeDuration, cameraShakeMagnitude);
            return;
        }

        CameraShake shaker = FindAnyObjectByType<CameraShake>();
        if (shaker == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) shaker = player.AddComponent<CameraShake>();
            else if (Camera.main != null) shaker = Camera.main.gameObject.AddComponent<CameraShake>();
        }

        if (shaker != null)
        {
            shaker.Shake(cameraShakeDuration, cameraShakeMagnitude);
        }
    }

    private void PlaySound(AudioClip clip, float volume = 1f)
    {
        if (clip == null) return;
        if (AudioManager.instance != null) AudioManager.instance.PlaySFX(clip);
        else if (audioSource != null) audioSource.PlayOneShot(clip, volume);
    }

    void OnDisable()
    {
        if (ambushCoroutine != null)
        {
            StopCoroutine(ambushCoroutine);
            ambushCoroutine = null;
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        if (customBehindPoint != null)
        {
            Gizmos.DrawWireSphere(customBehindPoint.position, 0.4f);
        }
    }
}

using UnityEngine;

public class PlayerController : MonoBehaviour
{
    private CharacterController characterController;
    [Header("Animator")]
    [SerializeField] private Animator animator;

    [Header("Thong So Di Chuyen")]
    public float moveSpeed;
    public float sprintSpeed;
    [Header("Trong luc va Nhay")]
    public float gravity = -19.62f; //* Trong luc  (Thuong gap doi thuc te de game cam giac nhah hon)
    public float jumpHeight = 3f; //*Do cao cu nhay
    [Tooltip("Vận tốc rơi tối đa (Terminal Velocity) - Ngăn nhân vật bị hút/rơi siêu tốc như tên lửa")]
    public float maxFallSpeed = -20f;
    [Header("Cài đặt Check Chạm Đất")]
    [Tooltip("Kéo đối tượng GroundCheck vào đây")]
    public Transform groundCheck;
    [Tooltip("Bán kính hình cầu quét chạm đất")]
    public float groundDistance = 0.4f;
    [Tooltip("Chọn Layer Ground ở đây")]
    public LayerMask groundMask;


    [Header("Cấu hình âm thanh bước chân")]
  
   
    [Tooltip("Danh sách tiếng bước chân (càng nhiều càng real)")]
    [SerializeField] private AudioClip[] footStepSounds;
    [SerializeField] private AudioSource audioSource;

    [Tooltip("Tốc độ bước đi (0.5 phát 1 lần)")]
    [SerializeField] private float stepRate = 0.5f;


    private Vector3 velocity;
    private Vector3 lastSafeGroundedPos;
    private bool hasSafeGroundedPos = false;
    [HideInInspector] public bool isGrounded;

    /// <summary>
    /// Xóa vận tốc rơi tích lũy (dùng khi NPC Girar vừa quăng Player tiếp đất để không bị đập xuyên Terrain).
    /// </summary>
    public void ResetVerticalVelocity()
    {
        velocity = Vector3.zero;
    }
    public bool IsGrounded => isGrounded;
    [HideInInspector] public bool isMoving;
    public bool IsMoving => isMoving;
    [HideInInspector] public bool isSprinting;
    public bool IsSprinting => isSprinting;
    private bool isSprintToggled = false;
    private float footStepTimer;//* Bộ đếm thời gian bước chân
    private int nonPlayerMask;

    [Header("Leo Thang")]
    [HideInInspector] public bool isClimbing = false;
    public void SetClimbing(bool climbing)
    {
        isClimbing = climbing;
        if (climbing)
        {
            velocity = Vector3.zero;
        }
    }

    /// <summary>
    /// Di chuyển nhân vật tức thời đến vị trí mới an toàn (tắt tạm CharacterController để không bị chặn vật lý)
    /// </summary>
    public void TeleportTo(Vector3 targetPosition, Quaternion targetRotation)
    {
        if (characterController == null)
            characterController = GetComponent<CharacterController>();

        if (characterController != null)
            characterController.enabled = false;

        velocity = Vector3.zero;

        // Nếu PlayerController nằm trên PlayerModel con của Player root:
        if (transform.parent != null)
        {
            transform.parent.position = targetPosition;
            transform.parent.rotation = targetRotation;

            // Reset local của con về 0
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }
        else
        {
            transform.position = targetPosition;
            transform.rotation = targetRotation;
        }

        // Cập nhật Cinemachine Camera nếu có
        var vcam = GetComponentInChildren<Unity.Cinemachine.CinemachineCamera>();
        if (vcam == null && transform.parent != null)
            vcam = transform.parent.GetComponentInChildren<Unity.Cinemachine.CinemachineCamera>();

        if (vcam != null)
        {
            vcam.PreviousStateIsValid = false;
        }

        var panTilt = GetComponentInChildren<Unity.Cinemachine.CinemachinePanTilt>();
        if (panTilt == null && transform.parent != null)
            panTilt = transform.parent.GetComponentInChildren<Unity.Cinemachine.CinemachinePanTilt>();

        if (panTilt != null)
        {
            panTilt.PanAxis.Value = targetRotation.eulerAngles.y;
            panTilt.TiltAxis.Value = 0f;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.transform.position = targetPosition + Vector3.up * 1.6f;
            cam.transform.rotation = targetRotation;
        }

        if (characterController != null)
            characterController.enabled = true;

        Debug.Log($"[PlayerController] Đã dịch chuyển Player tới: {targetPosition}");
    }
    void Awake()
{
    Application.targetFrameRate = 60; // Khóa cứng game ở 60 FPS mượt mà
}

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        //* Tu dong tim kiem thanh phan CharacterController
        characterController = GetComponent<CharacterController>();

        //*Nếu quên kéo AudioSource thì sẽ tự tìm và gắn vào 
        if(audioSource==null) audioSource = GetComponent<AudioSource>();
        if (animator == null) animator = GetComponent<Animator>();

        nonPlayerMask = ~LayerMask.GetMask("Player", "Ignore Raycast");

        // Tự động đảm bảo có PlayerHUDManager trên Player để quản lý Thể lực & HUD
        if (PlayerHUDManager.instance == null)
        {
            PlayerHUDManager hud = GetComponent<PlayerHUDManager>();
            if (hud == null)
            {
                hud = gameObject.AddComponent<PlayerHUDManager>();
            }
        }

        // Tự động gắn HeadBobbing vào Camera nếu chưa có
        Camera cam = Camera.main;
        if (cam != null && cam.GetComponent<HeadBobbing>() == null)
        {
            cam.gameObject.AddComponent<HeadBobbing>();
        }
    }

    // Update is called once per frame
    void Update()
    {
        // Dừng di chuyển khi game đang Pause, đang xem CCTV, hoặc đang nghe điện thoại Chỉ Huy
        bool isListeningPhone = Night1CommanderPhone.Instance != null && Night1CommanderPhone.Instance.IsCallInProgress;
        if ((PlayerHUDManager.instance != null && PlayerHUDManager.instance.isPaused) || CCTVInteract.IsViewingCCTV || isListeningPhone || ReportSoldierInteractable.IsInspectingClipboard || ShiftReportClipboardInteractable.IsReadingClipboard || InspectionManualBookInteractable.IsReadingManual)
        {
            isMoving = false;
            isSprinting = false;
            return;
        }

        UpdateGroundedState();

        if (isClimbing)
        {
            velocity = Vector3.zero;
            return;
        }

        PlayerMove();
        PlayerJump();
    }

    /// <summary>
    /// Kiểm tra chạm đất đa tầng:
    /// Kết hợp CharacterController.isGrounded, Physics.CheckSphere và Raycast phụ.
    /// Giúp nhân vật luôn nhận diện sàn (kể cả gác xép/tầng cao Hideout không thuộc Layer Ground),
    /// triệt tiêu hoàn toàn lỗi tích lũy gia tốc trọng trường làm rơi siêu tốc!
    /// </summary>
    private void UpdateGroundedState()
    {
        bool ccGrounded = (characterController != null && characterController.isGrounded);
        bool sphereCheck = (groundCheck != null) && Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);
        bool raycastGround = Physics.Raycast(transform.position + Vector3.up * 0.15f, Vector3.down, 0.35f, nonPlayerMask);

        isGrounded = ccGrounded || sphereCheck || raycastGround;
    }

    public void PlayerMove()
    {
        //*Lay du lieu nhap vao tu ban phim theo KeybindManager (ho tro doi phim trong Setting -> Controls)
        Vector2 moveInput = KeybindManager.GetMoveVector();
        float x = moveInput.x;
        float z = moveInput.y;

        //*Tinh toan huong di chuyen dua tren huog quay cua Player
        Vector3 move = transform.right * x + transform.forward * z;
        //*Ra lenh cho Character Controller  di chuyen nhan vat
        
        isMoving = (move.magnitude > 0.1f);

        // Check stamina from HUD
        bool canSprint = true;
        if (PlayerHUDManager.instance != null)
        {
            canSprint = PlayerHUDManager.instance.CanSprint();
        }

        // Sprint Mode: 0 = Hold, 1 = Toggle
        int sprintMode = PlayerPrefs.GetInt("SprintMode", 0);
        if (sprintMode == 1)
        {
            if (KeybindManager.GetKeyDown(GameAction.Sprint))
            {
                isSprintToggled = !isSprintToggled;
            }
            if (!isMoving || !canSprint)
            {
                isSprintToggled = false;
            }
        }
        else
        {
            isSprintToggled = false;
        }

        bool sprintInput = (sprintMode == 1) ? isSprintToggled : KeybindManager.GetKeyHeld(GameAction.Sprint);
        isSprinting = isMoving && sprintInput && canSprint;

        // Xử lý Di chuyển & Animation chuẩn xác (chỉ gọi Move đúng 1 lần duy nhất)
        if (isSprinting)
        {
            characterController.Move(move * sprintSpeed * Time.deltaTime);
            if (animator != null)
            {
                animator.SetBool("isWalk", false);
                animator.SetBool("isRun", true);
            }
        }
        else if (isMoving)
        {
            characterController.Move(move * moveSpeed * Time.deltaTime);
            if (animator != null)
            {
                animator.SetBool("isWalk", true);
                animator.SetBool("isRun", false);
            }
        }
        else
        {
            if (animator != null)
            {
                animator.SetBool("isWalk", false);
                animator.SetBool("isRun", false);
            }
        }

        //*Điều kiện player đang trên mặt đất và dang di chuyển (move.magnitude > 0.1f)
        if (isGrounded && isMoving)
        {
            footStepTimer -= Time.deltaTime; //*Đếm ngược thời gian
            if (footStepTimer <= 0)
            {
                PlayRandomFootStep();
                footStepTimer = isSprinting ? (stepRate * 0.65f) : stepRate; //*Chạy nhanh thì bước chân nhanh hơn
            }
        }
        else
        {
            footStepTimer = 0; //*Đứng yên thì reset  bộ đếm về 0
        }
    }

    public void PlayerJump()
    {
        if (isGrounded && velocity.y < 0)
        {
            //*Reset van toc truc y khi cham dat
            velocity.y = -2f;
        }

        //*Xu li nhay theo phim da gan trong KeybindManager
        if (KeybindManager.GetKeyDown(GameAction.Jump) && isGrounded)
        {
            velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        //*Ap dung trong luc roi tu do theo thoi gian
        velocity.y += gravity * Time.deltaTime;

        // Giới hạn vận tốc rơi tối đa (Terminal Velocity)
        if (velocity.y < maxFallSpeed)
        {
            velocity.y = maxFallSpeed;
        }

        characterController.Move(velocity * Time.deltaTime);

        // Chống rơi xuyên mặt đất / xuyên Terrain (tạo lớp sàn bảo vệ vô hạn dưới Terrain, không bao giờ lọt ra khỏi Map!)
        PreventFallThroughTerrain();

        // Tự động kiểm tra bề mặt dưới chân (hỗ trợ cả MeshCollider cầu thang)
        CheckFootstepSurface();
    }

    private void PreventFallThroughTerrain()
    {
        if (characterController == null || !characterController.enabled) return;

        if (isGrounded && transform.position.y > -5f)
        {
            lastSafeGroundedPos = transform.position;
            hasSafeGroundedPos = true;
        }

        Terrain activeTerrain = Terrain.activeTerrain;
        if (activeTerrain != null && activeTerrain.terrainData != null)
        {
            Vector3 tPos = activeTerrain.transform.position;
            Vector3 tSize = activeTerrain.terrainData.size;
            Vector3 p = transform.position;

            // Chỉ kiểm tra khi Player nằm trong phạm vi X/Z của Terrain
            if (p.x >= tPos.x && p.x <= tPos.x + tSize.x &&
                p.z >= tPos.z && p.z <= tPos.z + tSize.z)
            {
                float terrainY = activeTerrain.SampleHeight(p) + tPos.y;
                // Nếu chân Player tụt sâu dưới mặt Terrain -> đẩy ngay lên lại trên mặt đất (như Terrain dày vô hạn!)
                if (p.y < terrainY - 0.15f)
                {
                    characterController.enabled = false;
                    transform.position = new Vector3(p.x, terrainY + 0.08f, p.z);
                    characterController.enabled = true;
                    velocity.y = 0f;
                    isGrounded = true;
                    return;
                }
            }
        }

        // Lưới cứu hộ cuối cùng: nếu rơi lọt vực ngoài rìa map (y < -25m) -> đưa về vị trí đứng an toàn gần nhất
        if (transform.position.y < -25f && hasSafeGroundedPos)
        {
            characterController.enabled = false;
            transform.position = lastSafeGroundedPos + Vector3.up * 0.5f;
            characterController.enabled = true;
            velocity = Vector3.zero;
        }
    }

    private void CheckFootstepSurface()
    {
        if (groundCheck != null)
        {
            if (Physics.Raycast(groundCheck.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, groundDistance + 0.5f))
            {
                StairFootstepZone stairZone = hit.collider.GetComponent<StairFootstepZone>();
                if (stairZone == null) stairZone = hit.collider.GetComponentInParent<StairFootstepZone>();

                if (stairZone != null && stairZone.stairFootstepSounds != null && stairZone.stairFootstepSounds.Length > 0)
                {
                    currentFootstepOverride = stairZone.stairFootstepSounds;
                    return;
                }
            }
        }
    }

    // Tự động nhận diện khi chân bước dẫm lên MeshCollider của cầu thang
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.3f) // Đang dẫm lên bề mặt phía dưới
        {
            StairFootstepZone stairZone = hit.collider.GetComponent<StairFootstepZone>();
            if (stairZone == null) stairZone = hit.collider.GetComponentInParent<StairFootstepZone>();

            if (stairZone != null && stairZone.stairFootstepSounds != null && stairZone.stairFootstepSounds.Length > 0)
            {
                currentFootstepOverride = stairZone.stairFootstepSounds;
            }
            else
            {
                currentFootstepOverride = null;
            }
        }
    }

    private AudioClip[] currentFootstepOverride;
    private float defaultStepRate;

    public void SetCustomFootsteps(AudioClip[] newSounds, float customStepRate = -1f)
    {
        currentFootstepOverride = newSounds;
        if (customStepRate > 0f)
        {
            if (defaultStepRate <= 0f) defaultStepRate = stepRate;
            stepRate = customStepRate;
        }
    }

    public void ResetFootsteps()
    {
        currentFootstepOverride = null;
        if (defaultStepRate > 0f)
        {
            stepRate = defaultStepRate;
        }
    }

    public void PlayRandomFootStep()
    {
        AudioClip[] activeClips = (currentFootstepOverride != null && currentFootstepOverride.Length > 0) ? currentFootstepOverride : footStepSounds;

        if (activeClips == null || activeClips.Length == 0) return;

        //*Lấy ngẫu nhiên 1 index trong mảng
        int randomIndex = Random.Range(0, activeClips.Length);
        AudioClip clip = activeClips[randomIndex];

        if (AudioManager.instance != null)
        {
            AudioManager.instance.PlaySFX(clip);
        }
        else if (audioSource != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }
    private void OnDrawGizmosSelected()
    {
        if (groundCheck != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
        }
    }
}

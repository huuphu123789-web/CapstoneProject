using UnityEngine;

/// <summary>
/// Tự động phát tiếng bước chân 3D theo khoảng cách cho mọi NPC (kể cả Normal & Cameracheck không gắn script hành vi đột biến).
/// Tự nạp sẵn 4 tiếng bước chân từ Assets/Phu-Asset/Audio/Small Sound Kit/Footsteps/.
/// </summary>
public class NPCFootstepAudio : MonoBehaviour
{
    public AudioClip[] footstepSounds;
    public float stepInterval = 0.44f;
    public float minDistance = 2.0f;
    public float maxDistance = 16.0f;
    [Range(0f, 1f)] public float maxVolume = 0.85f;

    private AudioSource audioSource;
    private Vector3 lastPos;
    private float stepTimer = 0.2f;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 1f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        audioSource.minDistance = minDistance;
        audioSource.maxDistance = maxDistance;
        audioSource.dopplerLevel = 0f;

        EnsureDefaultClips();
        lastPos = transform.position;
    }

    private void EnsureDefaultClips()
    {
        if (footstepSounds != null && footstepSounds.Length > 0)
        {
            for (int i = 0; i < footstepSounds.Length; i++)
            {
                if (footstepSounds[i] != null) return;
            }
        }

#if UNITY_EDITOR
        AudioClip[] defaults = new AudioClip[4];
        int count = 0;
        for (int i = 0; i < 4; i++)
        {
            defaults[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(
                $"Assets/Phu-Asset/Audio/Small Sound Kit/Footsteps/S_Concrete_Mono_{i + 1}.wav");
            if (defaults[i] != null) count++;
        }
        if (count > 0) footstepSounds = defaults;
#endif
    }

    private void Update()
    {
        if (footstepSounds == null || footstepSounds.Length == 0 || audioSource == null) return;

        Vector3 curr = transform.position;
        Vector3 flatDelta = new Vector3(curr.x - lastPos.x, 0f, curr.z - lastPos.z);
        float speed = Time.deltaTime > 0.0001f ? flatDelta.magnitude / Time.deltaTime : 0f;
        lastPos = curr;

        if (speed < 0.20f)
        {
            stepTimer = 0.12f;
            return;
        }

        // Bước nhanh hơn khi NPC chạy trốn
        float interval = speed > 3.2f ? stepInterval * 0.65f : stepInterval;
        stepTimer -= Time.deltaTime;
        if (stepTimer <= 0f)
        {
            stepTimer = interval;
            PlayStep();
        }
    }

    private void PlayStep()
    {
        AudioClip clip = footstepSounds[Random.Range(0, footstepSounds.Length)];
        if (clip == null) return;

        float distScale = 1f;
        Camera cam = Camera.main;
        if (cam != null)
        {
            float dist = Vector3.Distance(cam.transform.position, transform.position);
            if (dist >= maxDistance) return;
            distScale = 1f - Mathf.Clamp01((dist - minDistance) / Mathf.Max(0.1f, maxDistance - minDistance));
        }

        float sfxVol = PlayerPrefs.GetFloat("SFXVolume", 1f) * PlayerPrefs.GetFloat("MasterVolume", 1f);
        audioSource.pitch = Random.Range(0.90f, 1.12f);
        audioSource.PlayOneShot(clip, maxVolume * distScale * Mathf.Clamp01(sfxVol));
    }
}

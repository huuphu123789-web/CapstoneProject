using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class AudioManager : MonoBehaviour
{
    private static AudioManager _instance;
    public static AudioManager instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindAnyObjectByType<AudioManager>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("AudioManager_AutoCreated");
                    _instance = go.AddComponent<AudioManager>();
                    DontDestroyOnLoad(go);
                }
            }
            return _instance;
        }
        private set
        {
            _instance = value;
        }
    }

    [Header("AudioMixer")]
    [SerializeField] private AudioMixer mainMixer;

    [Header("AudioSource")] 
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioSource sfxSource;  
    [SerializeField] private AudioSource windSource;

    [Header("Audio Clips")]
    public AudioClip backgroundMusic;
    public AudioClip buttonHoverSFX;
    public AudioClip buttonclickSFX;

    [Header("Per-Scene BGM (Tự động đổi nhạc theo Scene khi dùng DontDestroyOnLoad)")]
    [Tooltip("Nhạc nền cho Night-1 và Night-2 (kéo BGM_MountainForest_Mist vào đây)")]
    public AudioClip nightShiftMusic;
    [Tooltip("Nhạc nền cho Night-3 (để trống sẽ dùng chung Night Shift Music)")]
    public AudioClip night3Music;
    [Tooltip("Nhạc nền cho Scene Good Ending (goodend)")]
    public AudioClip goodEndingMusic;
    [Tooltip("Thời gian chuyển mượt (fade) khi đổi nhạc nền giữa các Scene (giây)")]
    public float musicFadeDuration = 1.2f;

    private Coroutine musicFadeCoroutine;

    [Header("Ambient Wind")]
    public AudioClip windSound;
    [Range(0f, 1f)] public float windVolume = 0.45f;
    public bool playWindOnStart = true;

    void Awake()
    {
        //*Kiem tra SingleTon
        if(_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject); //*Giu Audio ton tai khi chuyen scene

        EnsureAudioSources();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (_instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AudioClip targetClip = GetMusicForScene(scene.name);
        if (targetClip != null && (musicSource == null || musicSource.clip != targetClip || !musicSource.isPlaying))
        {
            PlayMusicWithFade(targetClip, musicFadeDuration);
        }
    }

    private AudioClip GetMusicForScene(string sceneName)
    {
        string lower = (sceneName ?? "").ToLowerInvariant();
        if (lower.Contains("goodend") || lower.Contains("ending"))
        {
            return goodEndingMusic != null ? goodEndingMusic : backgroundMusic;
        }
        if (lower.Contains("night-3") || lower.Contains("night 3") || lower.Contains("night3"))
        {
            if (night3Music != null) return night3Music;
            if (nightShiftMusic != null) return nightShiftMusic;
            return backgroundMusic;
        }
        if (lower.Contains("night"))
        {
            return nightShiftMusic != null ? nightShiftMusic : backgroundMusic;
        }
        return backgroundMusic;
    }

    private void EnsureAudioSources()
    {
        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
        }
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
        }
        if (windSource == null)
        {
            windSource = gameObject.AddComponent<AudioSource>();
        }

        sfxSource.mute = false;
        musicSource.mute = false;
        windSource.mute = false;
        windSource.loop = true;
        windSource.playOnAwake = false;
        windSource.spatialBlend = 0f; // 2D Sound

        // Nếu có mainMixer nhưng AudioSource chưa gán OutputAudioMixerGroup, tự động gán
        if (mainMixer != null)
        {
            if (sfxSource.outputAudioMixerGroup == null)
            {
                var sfxGroups = mainMixer.FindMatchingGroups("SFX");
                if (sfxGroups != null && sfxGroups.Length > 0)
                    sfxSource.outputAudioMixerGroup = sfxGroups[0];
            }
            if (musicSource.outputAudioMixerGroup == null)
            {
                var musicGroups = mainMixer.FindMatchingGroups("Music");
                if (musicGroups != null && musicGroups.Length > 0)
                    musicSource.outputAudioMixerGroup = musicGroups[0];
            }
            if (windSource.outputAudioMixerGroup == null)
            {
                var ambGroups = mainMixer.FindMatchingGroups("Ambient");
                if (ambGroups != null && ambGroups.Length > 0)
                    windSource.outputAudioMixerGroup = ambGroups[0];
                else
                {
                    var sfxGroups = mainMixer.FindMatchingGroups("SFX");
                    if (sfxGroups != null && sfxGroups.Length > 0)
                        windSource.outputAudioMixerGroup = sfxGroups[0];
                }
            }
        }
    }

    void Start()
    {
        EnsureAudioSources();
        EnsureAudioListener();

        // 1. Đảm bảo AudioListener toàn cầu luôn hoạt động và không bị pause
        AudioListener.pause = false;
        AudioListener.volume = 1f;

        // 2. Tải các giá trị âm lượng đã lưu từ PlayerPrefs
        float savedMaster = PlayerPrefs.GetFloat("MasterVolume", 1f);
        float savedMusic = PlayerPrefs.GetFloat("MusicVolume", 1f);
        float savedSFX = PlayerPrefs.GetFloat("SFXVolume", 1f);
        bool isMasterMuted = PlayerPrefs.GetInt("MasterMuted", 0) == 1;
        bool isSFXMuted = PlayerPrefs.GetInt("SFXMuted", 0) == 1;

        // Tự động khôi phục nếu âm lượng bị 0 hoặc Mute nhầm
        if (savedMaster <= 0.02f || isMasterMuted)
        {
            Debug.LogWarning("[AudioManager] Phát hiện MasterVolume bị 0 hoặc Muted! Tự động khôi phục về 100% (1.0).");
            savedMaster = 1f;
            isMasterMuted = false;
            PlayerPrefs.SetFloat("MasterVolume", 1f);
            PlayerPrefs.SetInt("MasterMuted", 0);
            PlayerPrefs.Save();
        }

        if (savedSFX <= 0.02f || isSFXMuted)
        {
            savedSFX = 1f;
            isSFXMuted = false;
            PlayerPrefs.SetFloat("SFXVolume", 1f);
            PlayerPrefs.SetInt("SFXMuted", 0);
            PlayerPrefs.Save();
        }

        if (savedMusic <= 0.02f)
        {
            savedMusic = 1f;
            PlayerPrefs.SetFloat("MusicVolume", 1f);
            PlayerPrefs.Save();
        }

        // 3. Áp dụng âm lượng ngay lập tức
        SetMasterVolume(savedMaster);
        SetSFXVolume(savedSFX);
        SetMusicVolume(savedMusic);

        // 4. Phát nhạc nền nếu có
        if (backgroundMusic != null) PlayMusic(backgroundMusic);

        // 5. Phát tiếng gió nền nếu có
        float savedWind = PlayerPrefs.GetFloat("WindVolume", windVolume);
        SetWindVolume(savedWind);
        if (playWindOnStart && windSound != null)
        {
            PlayWind(windSound, savedWind);
        }
    }

    void Update()
    {
        // Luôn đảm bảo AudioListener không bị pause ngoài ý muốn
        if (AudioListener.pause)
        {
            AudioListener.pause = false;
        }

        // Phím tắt khẩn cấp: Nhấn F8 để khôi phục 100% toàn bộ âm thanh trong game
        if (Input.GetKeyDown(KeyCode.F8))
        {
            RestoreAllAudio();
        }
    }

    private void EnsureAudioListener()
    {
        AudioListener listener = FindAnyObjectByType<AudioListener>();
        if (listener == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.gameObject.AddComponent<AudioListener>();
                Debug.Log("[AudioManager] Đã tự động gắn AudioListener vào Main Camera!");
            }
        }
        else
        {
            listener.enabled = true;
        }
    }

    /// <summary>
    /// Khôi phục toàn bộ âm thanh và âm lượng về 100% (dùng khi bị mất tiếng)
    /// </summary>
    public void RestoreAllAudio()
    {
        EnsureAudioSources();
        EnsureAudioListener();

        AudioListener.pause = false;
        AudioListener.volume = 1f;

        PlayerPrefs.SetFloat("MasterVolume", 1f);
        PlayerPrefs.SetFloat("SFXVolume", 1f);
        PlayerPrefs.SetFloat("MusicVolume", 1f);
        PlayerPrefs.SetInt("MasterMuted", 0);
        PlayerPrefs.SetInt("SFXMuted", 0);
        PlayerPrefs.Save();

        SetMasterVolume(1f);
        SetSFXVolume(1f);
        SetMusicVolume(1f);
        SetWindVolume(windVolume);

        if (backgroundMusic != null && (musicSource == null || !musicSource.isPlaying))
        {
            PlayMusic(backgroundMusic);
        }

        if (windSound != null && (windSource == null || !windSource.isPlaying))
        {
            PlayWind(windSound, windVolume);
        }

        Debug.Log("[AudioManager] Đã khôi phục toàn bộ âm thanh về 100%!");
    }

    public void PlayMusic(AudioClip clip)
    {
        if(clip == null) return;
        EnsureAudioSources();
        if (musicFadeCoroutine != null)
        {
            StopCoroutine(musicFadeCoroutine);
            musicFadeCoroutine = null;
        }
        musicSource.volume = 1f;
        musicSource.clip = clip;
        musicSource.loop = true;
        musicSource.Play();
    }

    public void PlayMusicWithFade(AudioClip clip, float fadeDuration = 1.2f)
    {
        if (clip == null) return;
        EnsureAudioSources();
        if (musicFadeCoroutine != null) StopCoroutine(musicFadeCoroutine);
        musicFadeCoroutine = StartCoroutine(CrossfadeMusicRoutine(clip, Mathf.Max(0.1f, fadeDuration)));
    }

    private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip, float duration)
    {
        float half = duration * 0.5f;
        if (musicSource.isPlaying && musicSource.clip != null)
        {
            float startVol = musicSource.volume;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                musicSource.volume = Mathf.Lerp(startVol, 0f, t / half);
                yield return null;
            }
        }

        musicSource.clip = nextClip;
        musicSource.loop = true;
        musicSource.volume = 0f;
        musicSource.Play();

        float tIn = 0f;
        while (tIn < half)
        {
            tIn += Time.unscaledDeltaTime;
            musicSource.volume = Mathf.Lerp(0f, 1f, tIn / half);
            yield return null;
        }
        musicSource.volume = 1f;
        musicFadeCoroutine = null;
    }

    public void PlaySFX(AudioClip clip)
    {
        if(clip == null) return;
        EnsureAudioSources();
        sfxSource.PlayOneShot(clip);
    }

    public void PlayWind(AudioClip clip = null, float volume = -1f)
    {
        EnsureAudioSources();
        if (clip != null) windSound = clip;
        if (windSound == null) return;

        if (volume >= 0f) windVolume = Mathf.Clamp01(volume);
        windSource.clip = windSound;
        windSource.volume = windVolume;
        windSource.loop = true;
        if (!windSource.isPlaying)
        {
            windSource.Play();
        }
    }

    public void StopWind()
    {
        if (windSource != null && windSource.isPlaying)
        {
            windSource.Stop();
        }
    }

    public void SetWindVolume(float sliderValue)
    {
        windVolume = Mathf.Clamp01(sliderValue);
        PlayerPrefs.SetFloat("WindVolume", windVolume);
        if (windSource != null)
        {
            windSource.volume = windVolume;
        }
    }

    public void SetMasterVolume(float sliderValue)
    {
        float dbValue = sliderValue > 0.0001f ? Mathf.Log10(sliderValue) * 20 : -80f;
        if (mainMixer != null)
        {
            mainMixer.SetFloat("MasterVol", dbValue);
            mainMixer.SetFloat("MasterVolume", dbValue);
        }
        AudioListener.volume = Mathf.Clamp01(sliderValue);
    }

    public void SetMusicVolume(float sliderValue)
    {
        float dbValue = sliderValue > 0.0001f ? Mathf.Log10(sliderValue) * 20 : -80f;
        if (mainMixer != null)
        {
            mainMixer.SetFloat("MusicVol", dbValue);
            mainMixer.SetFloat("MusicVolume", dbValue);
        }
    }

    public void SetSFXVolume(float sliderValue)
    {
        float dbValue = sliderValue > 0.0001f ? Mathf.Log10(sliderValue) * 20 : -80f;
        if (mainMixer != null)
        {
            mainMixer.SetFloat("SFXVol", dbValue);
            mainMixer.SetFloat("SFXVolume", dbValue);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum MusicId
{
    None,
    Menu,
    Gameplay
}

public enum SfxId
{
    Button,
    TrainMove,
    Pickup,
    Unload,
    TrayFull,
    BoostUse,
    CoinGain,
    Win,
    Lose,
    PopupOpen
}

public class AudioManager : MonoBehaviour
{
    private const float DefaultMusicVolume = 0.35f;
    private const float DefaultSfxVolume = 0.85f;
    private const float CrossfadeSeconds = 0.5f;

    private static AudioManager _instance;

    private AudioSource _musicSource;
    private AudioSource _sfxSource;
    private readonly Dictionary<MusicId, AudioClip> _musicClips = new Dictionary<MusicId, AudioClip>();
    private readonly Dictionary<SfxId, AudioClip> _sfxClips = new Dictionary<SfxId, AudioClip>();
    private MusicId _currentMusic = MusicId.None;
    private Coroutine _musicFadeCoroutine;

    public static AudioManager Instance
    {
        get
        {
            if (_instance == null && Application.isPlaying)
                EnsureInstance();
            return _instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Application.isPlaying)
            EnsureInstance();
    }

    public static void EnsureInstance()
    {
        if (_instance != null) return;

        AudioManager existing = FindAnyObjectByType<AudioManager>();
        if (existing != null)
        {
            _instance = existing;
            DontDestroyOnLoad(_instance.gameObject);
            _instance.InitializeAudio();
            return;
        }

        GameObject go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<AudioManager>();
        _instance.InitializeAudio();
    }

    public static void PlayMusic(MusicId id)
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        _instance?.PlayMusicInternal(id);
    }

    public static void PlaySfx(SfxId id, float volumeScale = 1f)
    {
        if (!Application.isPlaying) return;
        EnsureInstance();
        _instance?.PlaySfxInternal(id, volumeScale);
    }

    public static void RefreshSettings()
    {
        if (_instance == null) return;
        _instance.ApplySettingsInternal();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeAudio();
    }

    private void InitializeAudio()
    {
        if (_musicSource == null)
        {
            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.volume = GameSettingsService.MusicEnabled ? DefaultMusicVolume : 0f;
        }

        if (_sfxSource == null)
        {
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.loop = false;
            _sfxSource.playOnAwake = false;
            _sfxSource.volume = DefaultSfxVolume;
        }

        LoadClips();
        ApplySettingsInternal();
    }

    private void LoadClips()
    {
        if (_musicClips.Count == 0)
        {
            _musicClips[MusicId.Menu] = Resources.Load<AudioClip>("Audio/music_menu");
            _musicClips[MusicId.Gameplay] = Resources.Load<AudioClip>("Audio/music_gameplay");
        }

        if (_sfxClips.Count == 0)
        {
            _sfxClips[SfxId.Button] = Resources.Load<AudioClip>("Audio/sfx_button");
            _sfxClips[SfxId.TrainMove] = Resources.Load<AudioClip>("Audio/sfx_train_move");
            _sfxClips[SfxId.Pickup] = Resources.Load<AudioClip>("Audio/sfx_pickup");
            _sfxClips[SfxId.Unload] = Resources.Load<AudioClip>("Audio/sfx_unload");
            _sfxClips[SfxId.TrayFull] = Resources.Load<AudioClip>("Audio/sfx_tray_full");
            _sfxClips[SfxId.BoostUse] = Resources.Load<AudioClip>("Audio/sfx_boost_use");
            _sfxClips[SfxId.CoinGain] = Resources.Load<AudioClip>("Audio/sfx_coin_gain");
            _sfxClips[SfxId.Win] = Resources.Load<AudioClip>("Audio/sfx_win");
            _sfxClips[SfxId.Lose] = Resources.Load<AudioClip>("Audio/sfx_lose");
            _sfxClips[SfxId.PopupOpen] = Resources.Load<AudioClip>("Audio/sfx_popup_open");
        }
    }

    private void ApplySettingsInternal()
    {
        if (_musicSource != null)
        {
            bool musicOn = GameSettingsService.MusicEnabled;
            _musicSource.mute = !musicOn;
            if (_musicFadeCoroutine == null)
                _musicSource.volume = musicOn ? DefaultMusicVolume : 0f;
        }

        if (_sfxSource != null)
            _sfxSource.mute = !GameSettingsService.SoundEnabled;
    }

    private void PlayMusicInternal(MusicId id)
    {
        if (_musicSource == null) return;
        if (id == _currentMusic && _musicSource.isPlaying) return;
        _currentMusic = id;

        if (id == MusicId.None)
        {
            if (_musicFadeCoroutine != null) StopCoroutine(_musicFadeCoroutine);
            _musicFadeCoroutine = StartCoroutine(FadeToClip(null));
            return;
        }

        _musicClips.TryGetValue(id, out AudioClip nextClip);
        if (nextClip == null) return;

        if (_musicFadeCoroutine != null) StopCoroutine(_musicFadeCoroutine);
        _musicFadeCoroutine = StartCoroutine(FadeToClip(nextClip));
    }

    private IEnumerator FadeToClip(AudioClip nextClip)
    {
        float half = CrossfadeSeconds * 0.5f;
        if (_musicSource.isPlaying && _musicSource.volume > 0.001f)
        {
            float startVol = _musicSource.volume;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                _musicSource.volume = Mathf.Lerp(startVol, 0f, t / half);
                yield return null;
            }
        }

        _musicSource.volume = 0f;
        if (nextClip == null)
        {
            _musicSource.Stop();
            _musicSource.clip = null;
            _musicFadeCoroutine = null;
            yield break;
        }

        _musicSource.clip = nextClip;
        _musicSource.Play();

        float targetVol = GameSettingsService.MusicEnabled ? DefaultMusicVolume : 0f;
        float elapsed = 0f;
        while (elapsed < half)
        {
            elapsed += Time.unscaledDeltaTime;
            float liveTarget = GameSettingsService.MusicEnabled ? DefaultMusicVolume : 0f;
            _musicSource.volume = Mathf.Lerp(0f, liveTarget, elapsed / half);
            yield return null;
        }

        _musicSource.volume = GameSettingsService.MusicEnabled ? DefaultMusicVolume : 0f;
        _musicFadeCoroutine = null;
    }

    private void PlaySfxInternal(SfxId id, float volumeScale)
    {
        if (_sfxSource == null || !GameSettingsService.SoundEnabled) return;
        if (_sfxClips.TryGetValue(id, out AudioClip clip) && clip != null)
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
    }
}


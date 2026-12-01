using System.Runtime.InteropServices;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class SoundManager : MonoBehaviour
{
    public const string SoundEnabledPreference = "Bomberman.SoundEnabled";
    public const float MasterOutputVolume = 0.9f;
    public const float DropBombVolumeScale = 0.95f;
    public const float BlockPlaceVolumeScale = 0.74f;
    public const float GetItemVolumeScale = 0.9f;
    public const float ExplosionVolumeScale = 1f;
    public const float ExplosionImpactVolumeScale = 0.94f;
    public const float AudioReadyVolumeScale = 1f;
    public const float DropBombCooldownSeconds = 0.06f;
    public const float BlockPlaceCooldownSeconds = 0.055f;
    public const float GetItemCooldownSeconds = 0.08f;
    public const float ExplosionCooldownSeconds = 0.10f;

    private const string DropBombResourcePath = "Audio/bomb_place_soft";
    private const string GetItemResourcePath = "Audio/item_collect_soft";
    private const string ExplosionResourcePath = "Audio/explosion_soft";

    public AudioClip sDropBomb;
    public AudioClip sGetItem;
    public AudioClip sExploison;

    private static SoundManager instance = null;
    private AudioSource audioSource;
    private AudioSource explosionSource;
    private AudioSource impactSource;
    private AudioClip audioReadyClip;
    private bool audioReadyFeedbackPlayed;
    private float nextDropBombTime;
    private float nextBlockPlaceTime;
    private float nextGetItemTime;
    private float nextExplosionTime;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern int BombermanExposeWebAudio();

    [DllImport("__Internal")]
    private static extern int BombermanResumeWebAudio();

    [DllImport("__Internal")]
    private static extern int BombermanPlayWebEffect(int effectId, float volumeScale);
#endif

    public static SoundManager Instance => instance;
    public int PlayedEffectCount { get; private set; }
    public bool IsSoundEnabled { get; private set; }
    public AudioClip ExplosionImpactClip { get; private set; }
    public AudioClip BlockPlaceClip { get; private set; }
    public float LastExplosionPitch { get; private set; } = 1f;
    public int ExplosionLayerCount => ExplosionImpactClip == null ? 1 : 2;
    public bool AudioUnlocked { get; private set; }
    public int AudioUnlockCount { get; private set; }
    public int BrowserAudioGestureCount { get; private set; }
    public bool WebAudioContextRunning { get; private set; }
    public bool AudioReadyFeedbackPlayed => audioReadyFeedbackPlayed;
    public bool IsAudioReady => audioSource != null &&
        explosionSource != null && impactSource != null &&
        sDropBomb != null && sGetItem != null && sExploison != null &&
        ExplosionImpactClip != null && BlockPlaceClip != null && audioReadyClip != null;

    private void Awake()
    {
        // シングルトンパターンで、既存のインスタンスがある場合は自分自身を破棄
        if (instance == null)
        {
            // このインスタンスを保存し、DontDestroyOnLoadで破棄されないようにする
            instance = this;
            DontDestroyOnLoad(gameObject);
            LoadComfortableSoundEffects();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            ConfigureSource(audioSource);
            explosionSource = CreateLayerSource("ExplosionBodyAudio");
            impactSource = CreateLayerSource("ExplosionImpactAudio");
            ExplosionImpactClip = CreateExplosionImpactClip();
            BlockPlaceClip = CreateBlockPlaceClip();
            // Imported clips are decoded by Unity's WebGL audio backend. Prefer one for
            // the unlock chime because runtime-created clips are not reliable in every
            // browser/Unity 2021 combination.
            audioReadyClip = sGetItem != null ? sGetItem : CreateAudioReadyClip();
            ApplySoundEnabled(PlayerPrefs.GetInt(SoundEnabledPreference, 1) != 0);
#if UNITY_WEBGL && !UNITY_EDITOR
            // Publish Unity 2021's internal AudioContext while the game boots so
            // the first browser tap can resume it without an asynchronous round-trip.
            BombermanExposeWebAudio();
#endif
        }
        else
        {
            // 既に存在するインスタンスがある場合、このGameObjectを破棄
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        if (AudioUnlocked || !IsSoundEnabled) return;
        if (Input.anyKeyDown || Input.GetMouseButtonDown(0) || Input.touchCount > 0)
            UnlockAudioFromUserGesture();
    }

    // 効果音を再生するメソッド
    public bool PlaySoundEffect(string effectName)
    {
        AudioClip clipToPlay = null;
        float volumeScale = 1f;

        // 引数に応じて適切な効果音を選択
        switch (effectName)
        {
            case "DROPBOMB":
                clipToPlay = sDropBomb;
                volumeScale = DropBombVolumeScale;
                break;
            case "BLOCKPLACE":
                clipToPlay = BlockPlaceClip;
                volumeScale = BlockPlaceVolumeScale;
                break;
            case "GETITEM":
                clipToPlay = sGetItem;
                volumeScale = GetItemVolumeScale;
                break;
            case "EXPLOISON":
                clipToPlay = sExploison;
                volumeScale = ExplosionVolumeScale;
                break;
            default:
                Debug.LogWarning("指定された効果音がありません: " + effectName);
                return false;
        }

        if (clipToPlay == null || audioSource == null || !IsSoundEnabled) return false;
        if (!AudioUnlocked) UnlockAudioFromUserGesture();

        float now = Time.unscaledTime;
        switch (effectName)
        {
            case "DROPBOMB":
                if (now < nextDropBombTime) return false;
                nextDropBombTime = now + DropBombCooldownSeconds;
                break;
            case "BLOCKPLACE":
                // Stage creation can instantiate several crates in one frame.
                // Keep the tactile wooden knock without creating a harsh stack.
                if (now < nextBlockPlaceTime) return false;
                nextBlockPlaceTime = now + BlockPlaceCooldownSeconds;
                break;
            case "GETITEM":
                if (now < nextGetItemTime) return false;
                nextGetItemTime = now + GetItemCooldownSeconds;
                break;
            case "EXPLOISON":
                // A single bomb creates several explosion tiles at once.
                // Treat that burst as one SFX so its volume cannot stack.
                if (now < nextExplosionTime) return false;
                nextExplosionTime = now + ExplosionCooldownSeconds;
                break;
        }

        bool browserPlayed = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        browserPlayed = BombermanPlayWebEffect(GetBrowserEffectId(effectName),
            volumeScale) != 0;
#endif
        if (browserPlayed)
        {
            // The browser-side decoded WAV path avoids Unity 2021 WebGL audio
            // backends that report running while producing silence.
        }
        else if (effectName == "EXPLOISON")
        {
            PlayExplosionLayers(clipToPlay);
        }
        else
        {
            audioSource.PlayOneShot(clipToPlay, volumeScale);
        }
        PlayedEffectCount++;
        return true;
    }

    private static int GetBrowserEffectId(string effectName)
    {
        switch (effectName)
        {
            case "DROPBOMB": return 0;
            case "BLOCKPLACE": return 1;
            case "GETITEM": return 2;
            case "EXPLOISON": return 3;
            default: return -1;
        }
    }

    private void PlayExplosionLayers(AudioClip bodyClip)
    {
        LastExplosionPitch = Random.Range(0.93f, 1.07f);
        explosionSource.pitch = LastExplosionPitch;
        impactSource.pitch = Random.Range(0.97f, 1.03f);
        explosionSource.PlayOneShot(bodyClip, ExplosionVolumeScale);
        impactSource.PlayOneShot(ExplosionImpactClip, ExplosionImpactVolumeScale);
    }

    private AudioSource CreateLayerSource(string sourceName)
    {
        GameObject layer = new GameObject(sourceName);
        layer.transform.SetParent(transform, false);
        AudioSource source = layer.AddComponent<AudioSource>();
        ConfigureSource(source);
        return source;
    }

    private static void ConfigureSource(AudioSource source)
    {
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.volume = MasterOutputVolume;
        source.ignoreListenerPause = true;
    }

    public bool UnlockAudioFromUserGesture()
    {
        if (!IsSoundEnabled || audioSource == null || audioReadyClip == null) return false;
        AudioListener.pause = false;
        AudioListener.volume = 1f;
        audioSource.enabled = true;
        audioSource.mute = false;
        explosionSource.mute = false;
        impactSource.mute = false;
        if (!AudioUnlocked)
        {
            AudioUnlocked = true;
            AudioUnlockCount++;
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        // On mobile WebGL, wait until the page confirms that the browser promise
        // from AudioContext.resume() has completed. Playing earlier is silently lost.
        if (WebAudioContextRunning) PlayAudioReadyFeedback();
#else
        PlayAudioReadyFeedback();
#endif
        return true;
    }

    // Called synchronously from the generated WebGL page's pointer/key handler.
    // This keeps AudioContext.resume() inside the browser's trusted user gesture.
    public void UnlockAudioFromBrowserGesture()
    {
        BrowserAudioGestureCount++;
#if UNITY_WEBGL && !UNITY_EDITOR
        WebAudioContextRunning = BombermanResumeWebAudio() != 0;
#else
        WebAudioContextRunning = true;
#endif
        if (!AudioUnlocked) UnlockAudioFromUserGesture();
        if (WebAudioContextRunning) PlayAudioReadyFeedback();
        Debug.Log("[BombermanAudio] Browser gesture received; running=" +
            WebAudioContextRunning + ", unlocked=" + AudioUnlocked);
    }

    // The page-level "start audio" button is an explicit request to hear sound.
    // Restore a previously persisted mute as well as resuming the browser context;
    // otherwise the page can say audio is ON while every Unity AudioSource is muted.
    public void EnableAudioFromBrowserGesture()
    {
        ApplySoundEnabled(true);
        PlayerPrefs.SetInt(SoundEnabledPreference, 1);
        PlayerPrefs.Save();
#if UNITY_WEBGL && !UNITY_EDITOR
        WebAudioContextRunning = BombermanResumeWebAudio() != 0;
#else
        WebAudioContextRunning = true;
#endif
        UnlockAudioFromUserGesture();
        if (WebAudioContextRunning) PlayAudioReadyFeedback();
        Debug.Log("[BombermanAudio] Browser audio enabled; enabled=" +
            IsSoundEnabled + ", running=" + WebAudioContextRunning);
    }

    // Kept for compatibility with existing scenes/tests from older builds.
    public void EnableAudioFromBrowserButton()
    {
        EnableAudioFromBrowserGesture();
    }

    // Called by the generated page after AudioContext.resume() resolves. Keeping
    // this separate from the initial pointer notification prevents the first
    // audible clip from being discarded on Safari/iOS.
    public void ConfirmBrowserAudioRunning()
    {
        WebAudioContextRunning = true;
        if (!AudioUnlocked) UnlockAudioFromUserGesture();
        PlayAudioReadyFeedback();
        Debug.Log("[BombermanAudio] Browser confirmed AudioContext=running; feedback=" +
            audioReadyFeedbackPlayed);
    }

    private void PlayAudioReadyFeedback()
    {
        if (audioReadyFeedbackPlayed || !IsSoundEnabled || audioSource == null ||
            audioReadyClip == null) return;
        audioSource.PlayOneShot(audioReadyClip, AudioReadyVolumeScale);
        audioReadyFeedbackPlayed = true;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus || !IsSoundEnabled) return;
        AudioListener.pause = false;
        AudioListener.volume = 1f;
    }

    private static AudioClip CreateAudioReadyClip()
    {
        const int sampleRate = 44100;
        const float duration = 0.14f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float frequency = time < 0.07f ? 660f : 880f;
            float attack = Mathf.Clamp01(time / 0.008f);
            float release = Mathf.Clamp01((duration - time) / 0.045f);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * time) *
                attack * release * 0.32f;
        }
        AudioClip clip = AudioClip.Create("audio_ready", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateExplosionImpactClip()
    {
        const int sampleRate = 44100;
        const float duration = 0.68f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        System.Random random = new System.Random(19771101);
        float filteredNoise = 0f;
        float peak = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float attack = Mathf.Clamp01(time / 0.006f);
            float randomSample = (float)(random.NextDouble() * 2d - 1d);
            filteredNoise = Mathf.Lerp(filteredNoise, randomSample, 0.075f);

            float fallingFrequency = Mathf.Lerp(68f, 34f, time / duration);
            float subBass = Mathf.Sin(2f * Mathf.PI * fallingFrequency * time) *
                Mathf.Exp(-4.8f * time);
            float body = filteredNoise * Mathf.Exp(-5.5f * time);
            float crack = randomSample * Mathf.Exp(-38f * time);
            float endFade = Mathf.Clamp01((duration - time) / 0.055f);
            float sample = (subBass * 0.62f + body * 0.44f + crack * 0.24f) *
                attack * endFade;
            samples[i] = sample;
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        }

        // Leave headroom because the impact layer is mixed with the explosion body.
        float normalization = peak > 0f ? 0.74f / peak : 1f;
        for (int i = 0; i < samples.Length; i++) samples[i] *= normalization;

        AudioClip clip = AudioClip.Create("explosion_impact_layer", sampleCount,
            1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateBlockPlaceClip()
    {
        const int sampleRate = 44100;
        const float duration = 0.18f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        System.Random random = new System.Random(20261129);
        float filteredNoise = 0f;
        float peak = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float progress = time / duration;
            float attack = Mathf.Clamp01(time / 0.004f);
            float release = Mathf.Clamp01((duration - time) / 0.025f);
            float randomSample = (float)(random.NextDouble() * 2d - 1d);
            filteredNoise = Mathf.Lerp(filteredNoise, randomSample, 0.12f);
            float woodBody = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(135f, 78f, progress) * time) *
                Mathf.Exp(-17f * time);
            float woodenTap = filteredNoise * Mathf.Exp(-27f * time);
            float sample = (woodBody * 0.72f + woodenTap * 0.34f) * attack * release;
            samples[i] = sample;
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        }

        float normalization = peak > 0f ? 0.56f / peak : 1f;
        for (int i = 0; i < samples.Length; i++) samples[i] *= normalization;

        AudioClip clip = AudioClip.Create("block_place_wood", sampleCount, 1,
            sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void LoadComfortableSoundEffects()
    {
        AudioClip dropBomb = Resources.Load<AudioClip>(DropBombResourcePath);
        AudioClip getItem = Resources.Load<AudioClip>(GetItemResourcePath);
        AudioClip explosion = Resources.Load<AudioClip>(ExplosionResourcePath);

        if (dropBomb != null) sDropBomb = dropBomb;
        if (getItem != null) sGetItem = getItem;
        if (explosion != null) sExploison = explosion;
    }

    public void SetSoundEnabled(bool enabled)
    {
        ApplySoundEnabled(enabled);
        if (enabled) UnlockAudioFromUserGesture();
        PlayerPrefs.SetInt(SoundEnabledPreference, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void ApplySoundEnabled(bool enabled)
    {
        IsSoundEnabled = enabled;
        if (enabled)
        {
            AudioListener.pause = false;
            AudioListener.volume = 1f;
        }
        if (audioSource != null) audioSource.mute = !enabled;
        if (explosionSource != null) explosionSource.mute = !enabled;
        if (impactSource != null) impactSource.mute = !enabled;
    }
}

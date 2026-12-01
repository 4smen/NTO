using System;
using System.Collections.Generic;
using UnityEngine;

public enum Sfx
{
    //интерфейс
    UiHover, UiClick, UiBack, MenuSlide,
    AccessoryPreview, AccessoryEquip, AccessoryUnequip, AccessoryPickup, UpgradePickup,
    //игрок
    PlayerClick, PlayerClickInvalid, PlayerStep, PlayerSpawn, PlayerDeath, PlayerTeleport,
    //плитки
    PillarMoveStart, PillarMoveEnd, ButtonDown, ButtonUp, LeverOn, LeverOff,
    ElevatorBoard, TargetReached, LevelComplete, LaserOn, LaserOff, LinkShow,
    //откат времени
    RewindModeOn, RewindModeOff, RewindHover, RewindExecute, RewindCooldownReady, RewindSliderStep,
    //сюжет и подсказки
    NarratorOpen, NarratorBlip, NarratorClose, HintShow, HintHide, FinaleStart, CreditsIn
}

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Serializable]
    public class Entry
    {
        public Sfx id;
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        public Vector2 pitch = new Vector2(0.96f, 1.04f);
    }

    [SerializeField] private List<Entry> sfx = new List<Entry>();
    [Range(0f, 1f)][SerializeField] private float sfxVolume = 1f;
    [SerializeField] private int poolSize = 12;
    [SerializeField] private float minRepeatInterval = 0.04f;

    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private List<AudioClip> gameTracks = new List<AudioClip>();
    [SerializeField] private float trackInterval = 180f;
    [Range(0f, 1f)][SerializeField] private float musicVolume = 0.6f;
    [SerializeField] private float fadeTime = 1.5f;

    readonly Dictionary<Sfx, Entry> map = new Dictionary<Sfx, Entry>();
    readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
    AudioSource[] pool;
    int poolIndex;
    AudioSource menuSrc, trackSrc;
    bool trackPaused;
    float timer;
    int trackIndex;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        foreach (var e in sfx) if (e != null) map[e.id] = e;

        pool = new AudioSource[Mathf.Max(4, poolSize)];
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i] = gameObject.AddComponent<AudioSource>();
            pool[i].playOnAwake = false;
            pool[i].spatialBlend = 0f;
        }

        menuSrc = gameObject.AddComponent<AudioSource>();
        menuSrc.loop = true; menuSrc.playOnAwake = false; menuSrc.volume = 0f;

        trackSrc = gameObject.AddComponent<AudioSource>();
        trackSrc.loop = false; trackSrc.playOnAwake = false; trackSrc.volume = 0f;

        if (menuMusic != null)
        {
            menuSrc.clip = menuMusic;
            menuSrc.Play();
        }
    }


    void OnDestroy() { if (Instance == this) Instance = null; }


    public static void Play(Sfx id, float volumeScale = 1f)
    {
        if (Instance != null) Instance.PlayInternal(id, volumeScale);
    }

    void PlayInternal(Sfx id, float volumeScale)
    {
        if (!map.TryGetValue(id, out Entry e) || e.clips == null || e.clips.Length == 0) return;

        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(id, out float last) && now - last < minRepeatInterval) return;
        lastPlayed[id] = now;

        AudioClip clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
        if (clip == null) return;

        AudioSource src = pool[poolIndex];
        poolIndex = (poolIndex + 1) % pool.Length;
        src.pitch = UnityEngine.Random.Range(e.pitch.x, e.pitch.y);
        src.PlayOneShot(clip, e.volume * sfxVolume * volumeScale);
    }


    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        bool inGame = GameSession.IsPlaying;
        float fadeSpeed = musicVolume / Mathf.Max(0.05f, fadeTime);

        if (menuMusic != null)
        {
            menuSrc.volume = Mathf.MoveTowards(menuSrc.volume, inGame ? 0f : musicVolume, fadeSpeed * dt);
            if (!inGame && !menuSrc.isPlaying) menuSrc.Play();
        }

        if (inGame)
        {
            if (trackPaused)
            {
                trackSrc.UnPause();
                trackPaused = false;
            }

            if (!trackSrc.isPlaying && trackIndex == 0 && gameTracks.Count > 0)
            {
                timer = 0f;
                PlayNextTrack();
            }

            else if (!trackSrc.isPlaying && gameTracks.Count > 0)
            {
                timer += dt;
                if (timer >= trackInterval)
                {
                    timer = 0f;
                    PlayNextTrack();
                }
            }

            trackSrc.volume = Mathf.MoveTowards(trackSrc.volume, musicVolume, fadeSpeed * dt);
        }
        else
        {
            trackSrc.volume = Mathf.MoveTowards(trackSrc.volume, 0f, fadeSpeed * dt);
            if (trackSrc.isPlaying && trackSrc.volume <= 0.001f)
            {
                trackSrc.Pause();
                trackPaused = true;
            }
        }
    }

    void PlayNextTrack()
    {
        AudioClip clip = gameTracks[trackIndex % gameTracks.Count];
        trackIndex++;
        if (clip == null) return;

        trackPaused = false;
        trackSrc.clip = clip;
        trackSrc.volume = 0f;
        trackSrc.Play();
    }
}
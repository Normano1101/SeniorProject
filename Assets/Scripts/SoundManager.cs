using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Plays the game's sound effects.
//
// No scene setup needed: the first time a sound is played, a "SoundManager"
// object is created automatically and clips are loaded by file name from
//   Assets/Resources/Audio/<name>.wav  (or .mp3 / .ogg / .aiff)
//
// To change a sound, replace the file with one of the same name.
// A missing file is simply silent, so the game never breaks over audio.
//
// Usage from any script:
//   SoundManager.Play(Sfx.EnemyDeath);
//   SoundManager.PlayTowerShot(towerType);
//
// Background music (Assets/Resources/Audio/music_gameplay.wav) starts
// automatically in any scene that has a WaveManager (the gameplay map),
// stops in other scenes (the main menu) and fades out on game over.
public enum Sfx
{
    ShootDart,
    ShootRapid,
    ShootCannon,
    EnemyDeath,
    BaseHit,
    TowerPlace,
    TowerDestroyed,
    Error,
    WaveStart,
    WaveComplete,
    Coin,
    GameOver
}

public class SoundManager : MonoBehaviour
{
    // File names inside Assets/Resources/Audio (without extension).
    private static readonly Dictionary<Sfx, string> FileNames = new Dictionary<Sfx, string>
    {
        { Sfx.ShootDart, "shoot_dart" },
        { Sfx.ShootRapid, "shoot_rapid" },
        { Sfx.ShootCannon, "shoot_cannon" },
        { Sfx.EnemyDeath, "enemy_death" },
        { Sfx.BaseHit, "base_hit" },
        { Sfx.TowerPlace, "tower_place" },
        { Sfx.TowerDestroyed, "tower_destroyed" },
        { Sfx.Error, "error" },
        { Sfx.WaveStart, "wave_start" },
        { Sfx.WaveComplete, "wave_complete" },
        { Sfx.Coin, "coin" },
        { Sfx.GameOver, "game_over" },
    };

    // Per-sound volume (0..1). Sounds that repeat a lot are quieter.
    private static readonly Dictionary<Sfx, float> Volumes = new Dictionary<Sfx, float>
    {
        { Sfx.ShootDart, 0.45f },
        { Sfx.ShootRapid, 0.35f },
        { Sfx.ShootCannon, 0.6f },
        { Sfx.EnemyDeath, 0.5f },
    };

    // Shortest time between two plays of the same sound, so many towers
    // firing in the same frame don't stack into one very loud sound.
    private static readonly Dictionary<Sfx, float> MinInterval = new Dictionary<Sfx, float>
    {
        { Sfx.ShootDart, 0.08f },
        { Sfx.ShootRapid, 0.08f },
        { Sfx.ShootCannon, 0.12f },
        { Sfx.EnemyDeath, 0.04f },
    };

    // Sounds that get a small random pitch change so repeats sound less robotic.
    private static readonly HashSet<Sfx> VariedPitch = new HashSet<Sfx>
    {
        Sfx.ShootDart, Sfx.ShootRapid, Sfx.ShootCannon, Sfx.EnemyDeath, Sfx.BaseHit
    };

    // When a Dart or Rapid tower uses the cannon recording, it is played
    // higher (smaller "gun") so each tower still sounds different.
    private static readonly Dictionary<Sfx, float> CannonPitch = new Dictionary<Sfx, float>
    {
        { Sfx.ShootDart, 1.2f },
        { Sfx.ShootRapid, 1.4f },
        { Sfx.ShootCannon, 1.0f },
    };

    [Range(0f, 1f)] public float masterVolume = 0.8f;
    public bool muted = false;

    // On: every tower fires with the cannon recording (pitched per tower).
    // Off: Dart uses shoot_dart (crossbow) and Rapid uses shoot_rapid (bow).
    public bool allTowersUseCannonSound = true;

    [Header("Music")]
    [Range(0f, 1f)] public float musicVolume = 0.35f;
    public bool musicMuted = false;

    private const string GameplayMusicFile = "music_gameplay";
    private const float MusicFadeOutSeconds = 1.5f;

    private const int SourceCount = 10;

    private static SoundManager instance;
    private static bool applicationQuitting;

    private readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
    private readonly Dictionary<Sfx, float> lastPlayed = new Dictionary<Sfx, float>();
    private readonly HashSet<Sfx> warnedMissing = new HashSet<Sfx>();
    private AudioSource[] sources;
    private int nextSource;

    private AudioSource musicSource;
    private AudioClip gameplayMusic;
    private bool musicFadingOut;

    public static SoundManager Instance
    {
        get
        {
            if (instance == null && !applicationQuitting)
            {
                instance = FindAnyObjectByType<SoundManager>();

                if (instance == null)
                {
                    GameObject go = new GameObject("SoundManager");
                    instance = go.AddComponent<SoundManager>();
                }
            }

            return instance;
        }
    }

    public static void Play(Sfx sound)
    {
        SoundManager manager = Instance;
        if (manager != null)
        {
            manager.PlaySound(sound);
        }
    }

    // Picks the shooting sound from the tower's type name.
    public static void PlayTowerShot(string towerType)
    {
        switch (towerType)
        {
            case "RapidTower":
                Play(Sfx.ShootRapid);
                break;
            case "CannonTower":
                Play(Sfx.ShootCannon);
                break;
            default:
                Play(Sfx.ShootDart);
                break;
        }
    }

    // Runs before the first scene loads, so music also starts when you
    // press Play directly in the Map1 scene.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        applicationQuitting = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Gameplay scenes have a WaveManager; the main menu does not.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindAnyObjectByType<WaveManager>() != null)
        {
            SoundManager manager = Instance;
            if (manager != null)
            {
                manager.PlayGameplayMusic();
            }
        }
        else if (instance != null)
        {
            instance.StopMusic();
        }
    }

    private void PlayGameplayMusic()
    {
        if (gameplayMusic == null)
        {
            return;
        }

        musicFadingOut = false;
        musicSource.volume = musicMuted ? 0f : musicVolume * masterVolume;

        // Keep playing (don't restart) if it's already on.
        if (musicSource.isPlaying && musicSource.clip == gameplayMusic)
        {
            return;
        }

        musicSource.clip = gameplayMusic;
        musicSource.Play();
    }

    private void StopMusic()
    {
        musicFadingOut = false;
        musicSource.Stop();
    }

    private void Update()
    {
        if (musicSource == null || !musicSource.isPlaying)
        {
            return;
        }

        if (musicFadingOut)
        {
            // Unscaled: game over sets timeScale to 0.
            float step = musicVolume * masterVolume * Time.unscaledDeltaTime / MusicFadeOutSeconds;
            musicSource.volume = Mathf.Max(0f, musicSource.volume - step);
            if (musicSource.volume <= 0f)
            {
                StopMusic();
            }
        }
        else
        {
            // Follow Inspector changes to volume / mute while playing.
            musicSource.volume = (musicMuted || muted) ? 0f : musicVolume * masterVolume;
        }
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        DontDestroyOnLoad(gameObject);

        // A small pool of sources lets sounds overlap and each have its own pitch.
        sources = new AudioSource[SourceCount];
        for (int i = 0; i < SourceCount; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D sound
            sources[i] = source;
        }

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.ignoreListenerPause = true;

        LoadClips();
    }

    private void OnApplicationQuit()
    {
        applicationQuitting = true;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void LoadClips()
    {
        int loaded = 0;
        foreach (KeyValuePair<Sfx, string> entry in FileNames)
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/" + entry.Value);
            if (clip != null)
            {
                clips[entry.Key] = clip;
                loaded++;
            }
        }

        Debug.Log("[Sound] Loaded " + loaded + "/" + FileNames.Count + " sound effects");

        gameplayMusic = Resources.Load<AudioClip>("Audio/" + GameplayMusicFile);
        if (gameplayMusic == null)
        {
            Debug.LogWarning("[Sound] Missing Assets/Resources/Audio/" + GameplayMusicFile + " - no background music");
        }
    }

    private void PlaySound(Sfx sound)
    {
        // Fade the music out so the game over drums are heard clearly.
        if (sound == Sfx.GameOver && musicSource.isPlaying)
        {
            musicFadingOut = true;
        }

        if (muted || masterVolume <= 0f)
        {
            return;
        }

        // Tower shots can all use the cannon recording (see allTowersUseCannonSound).
        bool useCannon = allTowersUseCannonSound && CannonPitch.ContainsKey(sound);
        Sfx clipKey = useCannon ? Sfx.ShootCannon : sound;

        if (!clips.TryGetValue(clipKey, out AudioClip clip) || clip == null)
        {
            if (warnedMissing.Add(clipKey))
            {
                Debug.LogWarning(
                    "[Sound] Missing Assets/Resources/Audio/" + FileNames[clipKey] +
                    " - this sound is silent"
                );
            }
            return;
        }

        // Unscaled time so sounds still work while the game is paused
        // (e.g. the game over sound plays after timeScale is set to 0).
        float now = Time.unscaledTime;
        if (MinInterval.TryGetValue(sound, out float interval) &&
            lastPlayed.TryGetValue(sound, out float last) &&
            now - last < interval)
        {
            return;
        }
        lastPlayed[sound] = now;

        AudioSource source = sources[nextSource];
        nextSource = (nextSource + 1) % sources.Length;

        float basePitch = useCannon ? CannonPitch[sound] : 1f;
        source.pitch = basePitch * (VariedPitch.Contains(sound) ? Random.Range(0.92f, 1.08f) : 1f);

        float volume = Volumes.TryGetValue(sound, out float v) ? v : 0.8f;
        source.PlayOneShot(clip, volume * masterVolume);
    }
}

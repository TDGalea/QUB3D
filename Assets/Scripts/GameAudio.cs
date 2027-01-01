using UnityEngine;

// One persistent audio player for the whole game (survives scene changes).
//
// Music: the menu and gameplay tracks always play together, locked to the same position;
// switching between them is a crossfade, so the gameplay layers fade in on top of the menu mix.
// Sound effects: a small pool of sources so overlapping sounds (e.g. per-cube destroys) don't cut each other off.
public class GameAudio : MonoBehaviour
{
    public const float CrossfadeTime = 2.5f;   // seconds, menu <-> gameplay
    // Landing is Cube Move Down at 0.9x speed, as its own file (Cube Land.wav): browsers don't apply
    // AudioSource.pitch reliably, so the web version barely slowed it.

    // Per-sound volume trims, measured (peak momentary loudness) against Cube Move Down:
    // Horis is +3.6 dB louder, Cube Destroy +5.1 dB, 2x2 Destroy +8.6 dB; these bring them level with it.
    public const float MoveDownVolume = 1f;
    public const float MoveHorizVolume = 0.65f;
    public const float CubeDestroyVolume = 0.55f;
    public const float Destroy2x2Volume = 0.4f;
    public const float GameEndVolume = 1f;
    public const float GainPowerupVolume = 0.45f;   // +6.7 dB
    public const float UsePowerupVolume = 0.55f;    // +5.1 dB
    const int SfxVoices = 10;
    // Sideways moves: each move keeps its own sound, but when a new one starts, any still ringing
    // fade out quickly instead of piling up (a long swipe fires several within one sound's length).
    const int HorizVoices = 4;
    const float HorizTailFade = 0.06f;      // seconds for an overlapped move sound to fade away

    enum Track { None, Menu, Gameplay }

    static GameAudio instance;
    GameAudioBank bank;
    AudioSource menuSrc, gameSrc;
    AudioSource[] sfx;
    int nextVoice;
    AudioSource[] horiz;
    float[] horizFade;      // volume per second while a move sound fades out; 0 = not fading
    int nextHoriz;
    Track current = Track.None;
    float musicVolume = 1f;
    bool volumeAdopted, fading;

    static GameAudio I {
        get {
            if (instance == null) {
                var go = new GameObject ("Game Audio");
                DontDestroyOnLoad (go);
                instance = go.AddComponent<GameAudio> ();
                instance.Init ();
            }
            return instance;
        }
    }

    public static GameAudioBank Bank { get { return I.bank; } }

    void Init () {
        bank = Resources.Load<GameAudioBank> ("GameAudioBank");
        if (bank == null) {
            Debug.LogError ("[GameAudio] Resources/GameAudioBank.asset missing: build with QubBuild so it gets generated.");
            bank = ScriptableObject.CreateInstance<GameAudioBank> ();
        }
        menuSrc = NewSource (bank.menuMusic, true);
        gameSrc = NewSource (bank.gameplayMusic, true);
        sfx = new AudioSource[SfxVoices];
        for (int i = 0; i < SfxVoices; i++) sfx [i] = NewSource (null, false);
        horiz = new AudioSource[HorizVoices];
        horizFade = new float[HorizVoices];
        for (int i = 0; i < HorizVoices; i++) horiz [i] = NewSource (null, false);
    }

    AudioSource NewSource (AudioClip clip, bool loop) {
        var s = gameObject.AddComponent<AudioSource> ();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    static bool MusicEnabled { get { return PlayerPrefs.GetInt ("BkMusicEnabled") == 1; } }

    // Volume sliders in settings (0..1), on top of the on/off toggles and the per-sound trims.
    public static float MusicLevel { get { return PlayerPrefs.GetFloat ("MusicLevel", 1f); } }
    public static float SoundLevel { get { return PlayerPrefs.GetFloat ("SoundLevel", 1f); } }

    public static void SetMusicLevel (float v) {
        PlayerPrefs.SetFloat ("MusicLevel", Mathf.Clamp01 (v));
        var g = I;
        if (g.fading) return;                                      // the crossfade heads for the new level anyway
        if (g.current == Track.Menu && g.menuSrc.volume > 0f) g.menuSrc.volume = g.MusicTarget;
        if (g.current == Track.Gameplay && g.gameSrc.volume > 0f) g.gameSrc.volume = g.MusicTarget;
    }

    public static void SetSoundLevel (float v) { PlayerPrefs.SetFloat ("SoundLevel", Mathf.Clamp01 (v)); }

    float MusicTarget { get { return musicVolume * MusicLevel; } }
    static bool SoundEnabled { get { return PlayerPrefs.GetInt ("SoundEnabled") == 1; } }

    // ------------------------------------------------------------------ music

    // Silences the old per-scene music source (its clip plays on awake) and adopts its volume.
    public static void TakeOverSceneMusic (AudioSource sceneSource) {
        if (sceneSource == null) return;
        if (!I.volumeAdopted) { I.musicVolume = sceneSource.volume; I.volumeAdopted = true; }
        sceneSource.Stop ();
        sceneSource.enabled = false;
    }

    public static void PlayMenuMusic () { I.SwitchTo (Track.Menu); }
    public static void PlayGameplayMusic () { I.SwitchTo (Track.Gameplay); }

    // Fades the music out over `seconds` (used by the exit sequence).
    public static void FadeOutMusic (float seconds) { I.StartCoroutine (I.FadeOut (seconds)); }

    System.Collections.IEnumerator FadeOut (float seconds) {
        fading = false;
        float m0 = menuSrc.volume, g0 = gameSrc.volume;
        for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) {
            float k = 1f - t / seconds;
            menuSrc.volume = m0 * k;
            gameSrc.volume = g0 * k;
            yield return null;
        }
        StopMusic ();
    }

    public static void StopMusic () {
        I.menuSrc.Stop ();
        I.gameSrc.Stop ();
        I.fading = false;
    }

    // Settings toggle: stop, or restart the track for the current scene.
    public static void SetMusicEnabled (bool on) {
        if (!on) { StopMusic (); return; }
        Track t = I.current == Track.None ? Track.Menu : I.current;
        I.current = Track.None;
        I.SwitchTo (t);
    }

    void SwitchTo (Track t) {
        bool playing = menuSrc.isPlaying || gameSrc.isPlaying;
        if (t == current && playing) return;
        current = t;
        if (!MusicEnabled) { StopMusic (); return; }

        if (!playing) {
            // Fresh start: both tracks begin on the same audio sample; only the wanted one is audible.
            menuSrc.volume = t == Track.Menu ? MusicTarget : 0f;
            gameSrc.volume = t == Track.Gameplay ? MusicTarget : 0f;
            double start = AudioSettings.dspTime + 0.3;
            if (menuSrc.clip != null) menuSrc.PlayScheduled (start);
            if (gameSrc.clip != null) gameSrc.PlayScheduled (start);
            fading = false;
        } else {
            AlignSilentTrack ();
            fading = true;
        }
    }

    void Update () {
        if (menuSrc == null) return;
        for (int i = 0; i < HorizVoices; i++) {
            if (horizFade [i] <= 0f) continue;
            AudioSource s = horiz [i];
            s.volume = Mathf.MoveTowards (s.volume, 0f, horizFade [i] * Time.unscaledDeltaTime);
            if (s.volume <= 0f || !s.isPlaying) { s.Stop (); horizFade [i] = 0f; }
        }
        if (fading) {
            float step = Time.unscaledDeltaTime * Mathf.Max (MusicTarget, 0.05f) / CrossfadeTime;
            float menuTarget = current == Track.Menu ? MusicTarget : 0f;
            float gameTarget = current == Track.Gameplay ? MusicTarget : 0f;
            menuSrc.volume = Mathf.MoveTowards (menuSrc.volume, menuTarget, step);
            gameSrc.volume = Mathf.MoveTowards (gameSrc.volume, gameTarget, step);
            if (Mathf.Approximately (menuSrc.volume, menuTarget) && Mathf.Approximately (gameSrc.volume, gameTarget))
                fading = false;
        } else {
            AlignSilentTrack ();
        }
    }

    // The two tracks aren't exactly the same length, so they drift apart a little on every loop.
    // Nudge whichever one is currently silent back onto the audible one (inaudible, it's at volume 0).
    void AlignSilentTrack () {
        if (!menuSrc.isPlaying || !gameSrc.isPlaying || menuSrc.clip == null || gameSrc.clip == null) return;
        AudioSource lead = current == Track.Gameplay ? gameSrc : menuSrc;
        AudioSource follow = lead == gameSrc ? menuSrc : gameSrc;
        if (follow.volume > 0f) return;
        double leadTime = (double)lead.timeSamples / lead.clip.frequency;
        int target = (int)(leadTime * follow.clip.frequency);
        if (target >= follow.clip.samples) return;      // lead is in the tail the follower doesn't have; wait for its loop
        if (Mathf.Abs (follow.timeSamples - target) > follow.clip.frequency / 500)   // > 2 ms off
            follow.timeSamples = target;
    }

    // ------------------------------------------------------------------ sound effects

    public static void PlaySfx (AudioClip clip, float pitch = 1f, float volume = 1f) {
        if (clip == null || !SoundEnabled) return;
        var g = I;
        AudioSource s = g.sfx [g.nextVoice];
        g.nextVoice = (g.nextVoice + 1) % SfxVoices;
        s.Stop ();
        s.clip = clip;
        s.pitch = pitch;
        s.volume = volume * SoundLevel;
        s.Play ();
    }

    public static void Click () { PlaySfx (Bank.cubeMoveDown, 1f, MoveDownVolume); }       // menu buttons
    public static void MoveDown () { PlaySfx (Bank.cubeMoveDown, 1f, MoveDownVolume); }
    public static void MoveHoriz () {
        if (Bank.cubeMoveHoriz == null || !SoundEnabled) return;
        var g = I;
        for (int i = 0; i < HorizVoices; i++)
            if (g.horiz [i].isPlaying && g.horizFade [i] <= 0f) g.horizFade [i] = g.horiz [i].volume / HorizTailFade;
        AudioSource s = g.horiz [g.nextHoriz];
        g.horizFade [g.nextHoriz] = 0f;
        g.nextHoriz = (g.nextHoriz + 1) % HorizVoices;
        s.Stop ();
        s.clip = Bank.cubeMoveHoriz;
        s.pitch = 1f;
        s.volume = MoveHorizVolume * SoundLevel;
        s.Play ();
    }
    public static void Land () { PlaySfx (Bank.cubeLand != null ? Bank.cubeLand : Bank.cubeMoveDown, 1f, MoveDownVolume); }
    public static void CubeDestroyed () { PlaySfx (Bank.cubeDestroy, 1f, CubeDestroyVolume); }
    public static void Destroy2x2 () { PlaySfx (Bank.destroy2x2, 1f, Destroy2x2Volume); }
    public static void GameEnd () { PlaySfx (Bank.gameEnd, 1f, GameEndVolume); }
    public static void GainPowerup () { PlaySfx (Bank.gainPowerup, 1f, GainPowerupVolume); }
    public static void UsePowerup () { PlaySfx (Bank.usePowerup, 1f, UsePowerupVolume); }
}

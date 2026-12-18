using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Musique, ambiance et effets sonores. Les fichiers sont dans Resources/Audio (Music et Sfx), générés par Tools/generate-audio.js :
/// pour changer un son, remplacer le fichier en gardant son nom.
/// Reste en vie d'une manche à l'autre (la scène est rechargée), la musique ne se coupe donc pas.
/// </summary>
public class GameAudio : MonoBehaviour
{
    /// <summary>Durée musicale d'une boucle ; chaque fichier dure 4 s de plus (résonance) et la boucle suivante démarre pendant cette résonance.</summary>
    const double Loop = 40.0;
    const int Voices = 14;

    static GameAudio inst;
    static readonly Dictionary<string, AudioClip> clips = new();
    static readonly Dictionary<string, float> lastPlayed = new();

    class Track
    {
        public AudioSource a, b;
        public double next;
        public float vol, target;
        public bool playing;
    }

    readonly Dictionary<string, Track> tracks = new();
    AudioSource[] voices;
    int voice;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        clips.Clear();
        lastPlayed.Clear();
        var go = new GameObject("GameAudio");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<GameAudio>();
    }

    void Awake()
    {
        voices = new AudioSource[Voices];
        for (int i = 0; i < Voices; i++) voices[i] = NewSource();
    }

    AudioSource NewSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        return s;
    }

    static AudioClip Clip(string path)
    {
        if (!clips.TryGetValue(path, out var c)) clips[path] = c = Resources.Load<AudioClip>("Audio/" + path);
        return c;
    }

    /// <summary>Joue un effet (fichier de Audio/Sfx). Le même effet ne se répète pas à moins de 50 ms ; la hauteur varie un peu à chaque fois.</summary>
    public static void Play(string name, float volume = 1f, float pitchVar = 0.05f, float pitch = 1f)
    {
        if (inst == null || GameManager.I == null) return;
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(name, out float t) && now - t < 0.05f) return;
        lastPlayed[name] = now;
        var clip = Clip("Sfx/" + name);
        if (clip == null) return;
        var s = inst.voices[inst.voice];
        inst.voice = (inst.voice + 1) % Voices;
        s.pitch = pitch * (1f + Random.Range(-pitchVar, pitchVar));
        s.clip = clip;
        s.volume = volume * GameManager.I.settings.sfxVolume;
        s.Play();
    }

    void Update()
    {
        var gm = GameManager.I;
        if (gm == null) return;
        var S = gm.settings;
        bool match = gm.phase == GameManager.Phase.Countdown || gm.phase == GameManager.Phase.Playing
                  || gm.phase == GameManager.Phase.RoundOver || gm.phase == GameManager.Phase.GameOver;
        bool maze = gm.mapKind == MapKind.Maze;
        // Fin de manche : la musique s'efface derrière le jingle
        float duck = gm.phase == GameManager.Phase.RoundOver || gm.phase == GameManager.Phase.GameOver ? 0.35f : 1f;
        float m = S.musicVolume * duck, amb = S.ambienceVolume * duck;
        Set("menu", match ? 0f : m);
        Set("labyrinthe", match && maze ? m : 0f);
        Set("foret", match && !maze ? m : 0f);
        Set("ambiance_labyrinthe", match && maze ? amb : 0f);
        Set("ambiance_foret", match && !maze ? amb : 0f);
        // Percussions : la tension monte dès que la zone est ouverte
        Set("zone", match && gm.Playing && gm.HillOpen ? m * 0.9f : 0f);
        foreach (var kv in tracks) UpdateTrack(kv.Key, kv.Value);
    }

    void Set(string name, float volume)
    {
        if (!tracks.TryGetValue(name, out var t))
        {
            if (volume <= 0f) return;
            tracks[name] = t = new Track { a = NewSource(), b = NewSource() };
        }
        t.target = volume;
    }

    void UpdateTrack(string name, Track t)
    {
        t.vol = Mathf.MoveTowards(t.vol, t.target, Time.unscaledDeltaTime * 0.45f);
        if (t.vol <= 0f)
        {
            if (t.playing) { t.a.Stop(); t.b.Stop(); t.playing = false; }
            return;
        }
        var clip = Clip("Music/" + name);
        if (clip == null) return;
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        if (clip.loadState != AudioDataLoadState.Loaded) return;
        double now = AudioSettings.dspTime;
        if (!t.playing || now > t.next + 0.5)
        {
            t.playing = true;
            double at = now + 0.1;
            // les percussions se calent sur la mesure de la musique déjà lancée
            if (name == "zone")
                foreach (var kv in tracks)
                    if (kv.Value.playing && kv.Value.target > 0f && (kv.Key == "labyrinthe" || kv.Key == "foret"))
                    {
                        const double Bar = Loop / 12.0;
                        double start = kv.Value.next - Loop;
                        at = start + System.Math.Ceiling((now + 0.1 - start) / Bar) * Bar;
                    }
            Schedule(t, clip, at);
        }
        else if (now > t.next - 1.0) Schedule(t, clip, t.next);
        t.a.volume = t.b.volume = t.vol;
    }

    /// <summary>Lance la boucle sur la source libre : la précédente finit de résonner sur l'autre.</summary>
    static void Schedule(Track t, AudioClip clip, double at)
    {
        (t.a, t.b) = (t.b, t.a);
        t.a.Stop();
        t.a.clip = clip;
        t.a.PlayScheduled(at);
        t.next = at + Loop;
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// All hunt audio is synthesized at boot — no clip assets, no
    /// imports. A small bank of one-shot SFX (click, reveal, collect,
    /// claim tick, navigation) plus a looping ambient pad for the hunt
    /// mood. Two pooled AudioSources on a hidden host keep overlapping
    /// one-shots free; the pad loops on its own source.
    /// Safe on every platform — AudioSource is engine-level, works in
    /// Editor and on the itel A300+.
    /// </summary>
    public static class OMKSound
    {
        public enum Sfx { Click, NavForward, NavBack, Reveal, Collect, ClaimTick, RadarBlip, Error }

        const int SampleRate = 44100;

        static readonly Dictionary<Sfx, AudioClip> _clips = new Dictionary<Sfx, AudioClip>();
        static AudioSource _oneShot;
        static AudioSource _music;
        static bool _ready;
        static float _lastTick;
        static bool _musicOn = PlayerPrefs.GetInt("omk.audio.music", 1) == 1;
        static bool _sfxOn = PlayerPrefs.GetInt("omk.audio.sfx", 1) == 1;

        /// <summary>Ambient pad on/off — persisted per device.</summary>
        public static bool MusicEnabled
        {
            get => _musicOn;
            set
            {
                _musicOn = value;
                PlayerPrefs.SetInt("omk.audio.music", value ? 1 : 0);
                if (_music != null)
                    _music.mute = !value;
            }
        }

        /// <summary>One-shot effects on/off — persisted per device.</summary>
        public static bool SfxEnabled
        {
            get => _sfxOn;
            set
            {
                _sfxOn = value;
                PlayerPrefs.SetInt("omk.audio.sfx", value ? 1 : 0);
                if (_oneShot != null)
                    _oneShot.mute = !value;
            }
        }

        /// <summary>Create the host + clip bank. Idempotent.</summary>
        public static void Initialize()
        {
            if (_ready)
                return;
            _ready = true;

            var host = new GameObject("OMKSound");
            host.hideFlags = HideFlags.HideAndDontSave;
            Object.DontDestroyOnLoad(host);
            _oneShot = host.AddComponent<AudioSource>();
            _oneShot.playOnAwake = false;
            _oneShot.spatialBlend = 0f;
            _oneShot.mute = !_sfxOn;
            _music = host.AddComponent<AudioSource>();
            _music.playOnAwake = false;
            _music.spatialBlend = 0f;
            _music.loop = true;
            _music.volume = 0.34f;
            _music.mute = !_musicOn;

            _clips[Sfx.Click] = Make("click", 0.06f, t => Blip(t, 880f, 0.10f));
            _clips[Sfx.NavForward] = Make("nav", 0.12f, t => Blip(t, 620f, 0.18f) + Blip(t, 930f, 0.10f) * (t > 0.5f ? 1f : 0f));
            _clips[Sfx.NavBack] = Make("navback", 0.12f, t => Blip(t, 930f, 0.18f) + Blip(t, 620f, 0.10f) * (t > 0.5f ? 1f : 0f));
            _clips[Sfx.Reveal] = Make("reveal", 0.7f, t =>
                Blip(t, 523f, 0.30f) + Blip(t, 784f, 0.22f) * Step(t, 0.25f) + Blip(t, 1047f, 0.30f) * Step(t, 0.5f));
            _clips[Sfx.Collect] = Make("collect", 1.0f, t =>
                Blip(t, 659f, 0.25f) + Blip(t, 831f, 0.22f) * Step(t, 0.2f) + Blip(t, 988f, 0.28f) * Step(t, 0.4f)
                + Blip(t, 1319f, 0.34f) * Step(t, 0.6f));
            _clips[Sfx.ClaimTick] = Make("tick", 0.05f, t => Blip(t, 1200f, 0.10f));
            _clips[Sfx.RadarBlip] = Make("blip", 0.25f, t => Blip(t, 1050f, 0.25f) * (1f - t));
            _clips[Sfx.Error] = Make("error", 0.2f, t => Blip(t, 220f, 0.35f));

            _music.clip = MakeAmbient("ambient", 16f);
        }

        /// <summary>Ambient pad — starts the hunt mood. Fades in via volume.</summary>
        public static void StartAmbient()
        {
            Initialize();
            if (!_music.isPlaying)
                _music.Play();
        }

        public static void Play(Sfx id, float volume = 1f)
        {
            Initialize();
            AudioClip clip;
            if (_clips.TryGetValue(id, out clip))
                _oneShot.PlayOneShot(clip, volume);
        }

        /// <summary>Rate-limited tick for claim progress (max ~7/s).</summary>
        public static void ClaimTick()
        {
            if (Time.unscaledTime - _lastTick < 0.14f)
                return;
            _lastTick = Time.unscaledTime;
            Play(Sfx.ClaimTick, 0.5f);
        }

        /// <summary>Device haptic pulse — no-op in Editor/desktop.</summary>
        public static void Buzz()
        {
#if UNITY_ANDROID || UNITY_IOS
            Handheld.Vibrate();
#endif
        }

        // ── Synthesis ───────────────────────────────────────────────

        delegate float Wave(float t);

        static AudioClip Make(string name, float seconds, Wave wave)
        {
            int n = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[n];
            float inv = 1f / SampleRate;
            for (int i = 0; i < n; i++)
            {
                float t = i * inv;              // absolute seconds → wave()
                float tn = t / seconds;         // normalized → envelope
                // Soft attack/decay envelope keeps clicks from popping.
                float env = Mathf.Min(1f, tn * 40f) * (1f - Mathf.Pow(tn, 3f));
                data[i] = Mathf.Clamp(wave(t) * env * 0.5f, -0.9f, 0.9f);
            }
            var clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Blip(float t, float freq, float bright)
        {
            // t = absolute seconds. Sine + soft overtones; 'bright' adds harmonics.
            return Mathf.Sin(2f * Mathf.PI * freq * t)
                + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * bright
                + Mathf.Sin(2f * Mathf.PI * freq * 3f * t) * bright * 0.4f;
        }

        static float Step(float t, float at) => t >= at ? 1f : 0f;

        /// <summary>
        /// 16-second ambient loop at 75 BPM (0.8 s/beat, 5 bars of 4):
        /// the warm 220–880 Hz pad plus a soft adventure beat — low kick on
        /// 1 &amp; 3, shaker noise on the offbeats, a faint rim on 4 and a
        /// sub-bass swell following the bar. Deterministic, no assets.
        /// Loops seamlessly via edge fade.
        /// </summary>
        static AudioClip MakeAmbient(string name, float seconds)
        {
            const float beat = 0.8f;        // 75 BPM
            const float bar = beat * 4f;    // 3.2 s
            int n = Mathf.CeilToInt(seconds * SampleRate);
            var data = new float[n];
            float inv = 1f / SampleRate;
            for (int i = 0; i < n; i++)
            {
                float t = i * inv;
                // One slow LFO cycle per loop — the pad breathes, never pulses.
                float lfo = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * t / seconds);

                // Pad — upper harmonics carry it on phone speakers.
                float s =
                    Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.20f +
                    Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.16f +
                    Mathf.Sin(2f * Mathf.PI * 440f * t) * 0.12f * lfo +
                    Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.09f * (1f - lfo) +
                    Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.05f * lfo;

                // Sub-bass swell — rises into each bar, gives the trek body.
                float barPhase = t % bar;
                float swell = Mathf.Pow(1f - barPhase / bar, 2.4f);
                s += Mathf.Sin(2f * Mathf.PI * 110f * t) * 0.14f * swell;

                // Beat phase within the bar (0..2.5 s).
                float beatPhase = barPhase % beat;
                int beatIdx = Mathf.FloorToInt(barPhase / beat);  // 0..3
                int eighth = Mathf.FloorToInt(barPhase / (beat * 0.5f)); // 0..7

                // Kick — 120→48 Hz sine drop over ~0.16 s, on beats 1 &amp; 3.
                if ((beatIdx == 0 || beatIdx == 2) && beatPhase < 0.18f)
                {
                    float k = beatPhase / 0.18f;
                    float freq = Mathf.Lerp(120f, 48f, Mathf.Pow(k, 0.6f));
                    s += Mathf.Sin(2f * Mathf.PI * freq * beatPhase) * 0.42f * (1f - k);
                }

                // Shaker — filtered noise ticks on the offbeat eighths.
                if ((eighth & 1) == 1 && (barPhase % (beat * 0.5f)) < 0.05f)
                    s += Noise(i) * 0.055f * (1f - (barPhase % (beat * 0.5f)) / 0.05f);

                // Rim — soft 1.4 kHz tap on beat 4.
                if (beatIdx == 3 && beatPhase < 0.04f)
                    s += Mathf.Sin(2f * Mathf.PI * 1400f * beatPhase) * 0.07f * (1f - beatPhase / 0.04f);

                // Edge fade for a seamless loop.
                float edge = Mathf.Min(1f, Mathf.Min(t, seconds - t) * 8f);
                data[i] = Mathf.Clamp(s * edge, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Deterministic per-sample white noise — no allocations.</summary>
        static float Noise(int i)
        {
            float x = Mathf.Sin(i * 127.1f) * 43758.5453f;
            return (x - Mathf.Floor(x)) * 2f - 1f;
        }
    }
}

using System;
using OMK.Core;
using OMK.Hunt;
using OMK.Spatial;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace OMK.App
{
    /// <summary>
    /// Reusable treasure-creature behaviour controller. Lives on a
    /// World3DLayer proxy slot; hosts an imported model (GLB → Animator
    /// + Playables, no controller asset needed) or the procedural
    /// crystal when no model is loaded.
    ///
    /// States, driven by the treasure's real DiscoveryState:
    ///   Idle      — breathing bob + idle clip.
    ///   Reveal    — scale-pop from 0 with overshoot + reveal clip
    ///               (fires on → Discoverable).
    ///   Interact  — subtle attention hop while DISCOVERABLE +
    ///               face-player yaw (AR pet look).
    ///   Collect   — spin-up + shrink + magical vanish on → Collected;
    ///               reports <see cref="Done"/> when finished.
    ///
    /// The character is presentation only — it never owns the treasure
    /// entity, rewards or claim logic.
    /// </summary>
    public sealed class RelicCharacter : MonoBehaviour
    {
        enum Mood { Idle, Reveal, Interact, Collect }

        CharacterProfile _profile;
        GameObject _model;
        Animator _animator;
        PlayableGraph _graph;
        AnimationClip[] _clips;
        float _fitScale = 1f;
        string _playingClip = "";
        Mood _mood = Mood.Idle;
        float _moodT;
        float _breath;
        bool _hasClips;
        // Per-treasure reveal latch — survives proxy on/off (visibility is
        // not gameplay state); cleared only by MarkNewDiscovery.
        bool _revealed;

        /// <summary>True once the collect animation has finished.</summary>
        public bool Done { get; private set; }
        /// <summary>The profile this slot is currently bound to ("" = crystal).</summary>
        public string CharacterId => _model != null ? _profile.CharacterId : "";

        // ── Diagnostics (SpatialDiagnosticOverlay) ──────────────
        public string DiagMood => _mood.ToString();
        public string DiagClip => _playingClip;
        public bool DiagHasModel => _model != null;
        public bool DiagModelActive => _model != null && _model.activeSelf;
        public Vector3 DiagModelPos => _model != null ? _model.transform.position : transform.position;
        Bounds _diagBounds;
        public Bounds DiagBounds => _diagBounds;
        public bool DiagRendererVisible()
        {
            if (_model == null) return false;
            var rs = _model.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < rs.Length; i++)
                if (rs[i].isVisible) return true;
            return false;
        }

        void OnDestroy() { if (_graph.IsValid()) _graph.Destroy(); }

        // Visibility lifecycle is deliberately NOT gameplay lifecycle:
        // World3DLayer deactivates proxies when their marker leaves the
        // frustum, and that must not reset mood/reveal state (or every
        // re-entry would replay the reveal pop + SFX). On re-enable we
        // just re-issue the clip for the mood we were already in — the
        // PlayableGraph held its state while disabled.
        void OnEnable()
        {
            _playingClip = "";
            if (_model != null && _hasClips)
                PlayClip(ClipFor(_mood));
        }

        /// <summary>
        /// Binds a profile and, when a model prefab is supplied, swaps the
        /// crystal fallback for the real creature. Passing null keeps the
        /// crystal — the fallback path that must always work.
        /// </summary>
        public void Bind(CharacterProfile profile, GameObject prefab, AnimationClip[] clips)
        {
            _profile = profile;
            if (_model != null) Destroy(_model);
            _model = null;
            _hasClips = false;
            _playingClip = "";
            if (_graph.IsValid()) _graph.Destroy();
            _animator = null;
            // A model swap restarts the mood cycle (the next SetState
            // re-promotes via _revealed) but never touches _revealed —
            // attaching the real creature to an already-revealed treasure
            // must not pop it again.
            _mood = Mood.Idle;
            _moodT = 0f;
            Done = false;

            if (prefab == null) return;

            _model = Instantiate(prefab, transform);
            _model.name = profile.CharacterId;
            // The world camera culls to this proxy's layer — imported
            // models arrive on Default and would be invisible.
            foreach (var t in _model.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = gameObject.layer;
            _model.transform.localRotation = Quaternion.identity;
            // Normalize: GLB sources ship in arbitrary units — measure the
            // real renderer bounds and scale to the profile's height, then
            // drop the feet onto the virtual floor. No guessed constants.
            _model.transform.localScale = Vector3.one;
            _model.transform.localPosition = Vector3.zero;
            Bounds b = MeasureBounds(_model);
            float height = Mathf.Max(profile.HeightMeters, 0.2f);
            _fitScale = height / Mathf.Max(b.size.y, 0.001f);
            _model.transform.localScale = Vector3.one * _fitScale;
            _model.transform.localPosition = new Vector3(
                0f, profile.GroundOffset - b.min.y * _fitScale, 0f);
            _diagBounds = new Bounds(
                _model.transform.position + b.center * _fitScale,
                b.size * _fitScale);

            _clips = clips;
            _animator = _model.GetComponentInChildren<Animator>();
            _hasClips = clips != null && clips.Length > 0 && _animator != null;
            if (_hasClips)
            {
                _graph = PlayableGraph.Create("relic-" + profile.CharacterId);
                _graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                AnimationPlayableOutput.Create(_graph, "anim", _animator);
                _graph.Play();
                PlayClip(profile.IdleClip);
            }
        }

        /// <summary>Marks the bound treasure as a fresh discovery — the
        /// only path that re-arms the reveal. Called by World3DLayer when a
        /// proxy slot changes hands to a new treasure, so the latch is
        /// per-treasure-instance, not global.</summary>
        public void MarkNewDiscovery()
        {
            _revealed = false;
            _mood = Mood.Idle;
            _moodT = 0f;
        }

        /// <summary>Feed the treasure's live discovery state each frame.</summary>
        public void SetState(DiscoveryState s)
        {
            switch (s)
            {
                case DiscoveryState.Discoverable:
                case DiscoveryState.ClaimPending:
                    if (!_revealed)
                    {
                        _revealed = true;
                        Enter(Mood.Reveal);
                    }
                    else if (_mood == Mood.Idle)
                    {
                        Enter(Mood.Interact);
                    }
                    break;
                case DiscoveryState.Collected:
                    if (_mood != Mood.Collect) Enter(Mood.Collect);
                    break;
            }
        }

        void Enter(Mood m)
        {
            _mood = m;
            _moodT = 0f;
            switch (m)
            {
                case Mood.Reveal:
                    PlayClip(_profile.RevealClip);
                    OMKSound.Play(OMKSound.Sfx.Reveal, 0.7f);
                    break;
                case Mood.Interact:
                    // B2: the interact clip must actually play — falls back
                    // to idle inside PlayClip when the profile has none.
                    PlayClip(ClipFor(Mood.Interact));
                    break;
                case Mood.Collect:
                    PlayClip(_profile.CollectClip);
                    OMKSound.Play(OMKSound.Sfx.Collect, 0.8f);
                    break;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _moodT += dt;
            _breath += dt;

            if (_model == null) return;

            // Face-player yaw (looking-towards-player behaviour).
            if (_profile.FacePlayer)
            {
                Vector3 toCam = -transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                    _model.transform.rotation = Quaternion.LookRotation(toCam.normalized);
            }

            float pop = 1f;
            switch (_mood)
            {
                case Mood.Idle:
                    // Breathing — a soft 4% scale pulse (idle clip handles
                    // the rest when real clips exist).
                    pop = 1f + Mathf.Sin(_breath * 2.2f) * 0.04f;
                    break;
                case Mood.Reveal:
                    // Awakening pop: 0 → 1.15 → settle 1 over ~0.5s.
                    float t = Mathf.Clamp01(_moodT / 0.5f);
                    pop = Mathf.SmoothStep(0f, 1.15f, t)
                        - Mathf.Clamp01((_moodT - 0.5f) / 0.4f) * 0.15f;
                    if (_moodT > 0.9f) Enter(Mood.Interact);
                    break;
                case Mood.Interact:
                    // Attention — small hops while revealed.
                    pop = 1f + Mathf.Max(0f, Mathf.Sin(_moodT * 5f)) * 0.06f;
                    break;
                case Mood.Collect:
                    // Celebration → magical disappearance: spin fast,
                    // shrink to nothing over 0.9s.
                    float k = Mathf.Clamp01(_moodT / 0.9f);
                    pop = 1f - Mathf.SmoothStep(0f, 1f, k);
                    _model.transform.Rotate(0f, dt * (180f + k * 720f), 0f, Space.World);
                    if (k >= 1f) Done = true;
                    break;
            }
            _model.transform.localScale = Vector3.one * (_fitScale * pop);
        }

        // ── Playables (no AnimatorController asset required) ──────

        void PlayClip(string want)
        {
            if (!_hasClips) return;
            if (string.IsNullOrEmpty(want))
                want = _profile.IdleClip;
            AnimationClip clip = FindClip(want);
            if (clip == null)
            {
                // Configured clip missing — warn once per call site and use
                // a verified fallback instead of a silent substring guess.
                OMKLog.Warning("Relic",
                    "'" + _profile.CharacterId + "' clip '" + want
                    + "' not found — falling back to idle");
                clip = FindClip(_profile.IdleClip);
                if (clip == null && _clips.Length > 0)
                    clip = _clips[0];
            }
            if (clip == null || clip.name == _playingClip) return;
            _playingClip = clip.name;
            var playable = AnimationClipPlayable.Create(_graph, clip);
            var output = (AnimationPlayableOutput)_graph.GetOutput(0);
            output.SetSourcePlayable(playable);
        }

        /// <summary>Exact-name lookup — first the full imported name
        /// ("AnimalArmature|Idle"), then the bare action name ("Idle")
        /// for configs written without the armature prefix. No substring
        /// matching: "jump" can no longer steal Gallop_Jump.</summary>
        AnimationClip FindClip(string want)
        {
            if (string.IsNullOrEmpty(want)) return null;
            for (int i = 0; i < _clips.Length; i++)
                if (string.Equals(_clips[i].name, want, StringComparison.OrdinalIgnoreCase))
                    return _clips[i];
            for (int i = 0; i < _clips.Length; i++)
            {
                string n = _clips[i].name;
                int pipe = n.LastIndexOf('|');
                if (pipe >= 0 && string.Equals(n.Substring(pipe + 1), want,
                        StringComparison.OrdinalIgnoreCase))
                    return _clips[i];
            }
            return null;
        }

        string ClipFor(Mood m)
        {
            switch (m)
            {
                case Mood.Reveal: return _profile.RevealClip;
                case Mood.Interact: return _profile.InteractClip;
                case Mood.Collect: return _profile.CollectClip;
                default: return _profile.IdleClip;
            }
        }

        /// <summary>World-space renderer bounds of the model — proxies sit
        /// at the origin so world == proxy-local here.</summary>
        static Bounds MeasureBounds(GameObject model)
        {
            var rs = model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }
    }
}

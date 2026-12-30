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

        /// <summary>True once the collect animation has finished.</summary>
        public bool Done { get; private set; }
        /// <summary>The profile this slot is currently bound to ("" = crystal).</summary>
        public string CharacterId => _model != null ? _profile.CharacterId : "";

        void OnDestroy() { if (_graph.IsValid()) _graph.Destroy(); }
        void OnDisable() { Done = false; _mood = Mood.Idle; _moodT = 0f; _breath = 0f; }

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

        /// <summary>Feed the treasure's live discovery state each frame.</summary>
        public void SetState(DiscoveryState s)
        {
            switch (s)
            {
                case DiscoveryState.Discoverable:
                case DiscoveryState.ClaimPending:
                    if (_mood == Mood.Idle) Enter(Mood.Reveal);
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

        void PlayClip(string matcher)
        {
            if (!_hasClips || string.IsNullOrEmpty(matcher)) return;
            AnimationClip clip = FindClip(matcher);
            if (clip == null || clip.name == _playingClip) return;
            _playingClip = clip.name;
            var playable = AnimationClipPlayable.Create(_graph, clip);
            var output = (AnimationPlayableOutput)_graph.GetOutput(0);
            output.SetSourcePlayable(playable);
        }

        AnimationClip FindClip(string matcher)
        {
            string m = matcher.ToLowerInvariant();
            for (int i = 0; i < _clips.Length; i++)
                if (_clips[i].name.ToLowerInvariant().Contains(m))
                    return _clips[i];
            return null;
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

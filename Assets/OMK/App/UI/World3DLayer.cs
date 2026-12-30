using System.Collections.Generic;
using OMK.Hunt;
using OMK.Spatial;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Controlled 3D layer composited over the live camera feed — the
    /// spatial foundation for treasure characters.
    ///
    /// Architecture: one extra Unity Camera renders a handful of proxy
    /// sockets (own layer, "OMK3D" = layer 6) into a small transparent
    /// RenderTexture (ARGB32, ~half screen res). The RT is shown through
    /// a RawImage slotted into the screen hierarchy ABOVE the feed
    /// RawImage and BELOW the HUD — ScreenSpaceOverlay always draws over
    /// world cameras, so the RT bridge is the lightweight way to keep
    /// the existing WebCamTexture UI pipeline untouched.
    ///
    /// Each socket is a RelicCharacter host: when a model prefab has
    /// loaded (async, per profile) the real creature shows; until then
    /// the procedural crystal is the always-working fallback — per the
    /// "keep a procedural marker fallback" rule.
    ///
    /// ALIGNMENT: objects are placed by the SAME angular math as the 2D
    /// markers — relYaw/relPitch from WorldProjection are turned into a
    /// direction in front of the layer camera, so a 3D relic lands on
    /// exactly the pixels its marker claims, regardless of how the
    /// device reports webcam rotation/mirroring. Placement is
    /// camera-relative and ESTIMATED (SpatialCapability.Basic) — a
    /// virtual floor plane, not real anchoring.
    /// </summary>
    public sealed class World3DLayer : MonoBehaviour
    {
        const int WorldLayer = 6; // "OMK3D" in TagManager
        const int MaxObjects = 8;

        RawImage _view;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        float _fovV = 70f;
        float _renderScale = 0.5f;
        float _time;

        sealed class Proxy
        {
            public Transform T;
            public MeshRenderer Crystal;
            public RelicCharacter Char;
            public Vector3 BasePos;
            public string OwnerId = "";
            public CharacterProfile Profile;
            public bool HasModel;
            public bool On;
        }
        readonly List<Proxy> _pool = new List<Proxy>(MaxObjects);
        Mesh _crystal;
        Material _mat;
        MaterialPropertyBlock _mpb;

        /// <summary>
        /// Creates the full-stretch RawImage view under
        /// <paramref name="parent"/> (call SetSiblingIndex after this to
        /// slot it above the feed). Returns the view so the screen can
        /// toggle it.
        /// </summary>
        public RawImage AttachView(RectTransform parent)
        {
            var go = new GameObject("World3D", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _view = go.AddComponent<RawImage>();
            _view.raycastTarget = false;
            _view.enabled = false;
            return _view;
        }

        /// <summary>The vertical FOV the render camera ended up with —
        /// derived from the marker projection's HORIZONTAL FOV and the
        /// view aspect. Marker projection should adopt this so both
        /// layers cover the identical cone (a creature at the screen rim
        /// is exactly where its marker claims).</summary>
        public float EffectiveFovV => _fovV;

        /// <summary>
        /// (Re)creates the render camera + RT for the given view size and
        /// render scale. <paramref name="fovH"/> is the marker
        /// projection's horizontal FOV — the vertical camera FOV is
        /// derived from the view aspect so both layers see the same cone.
        /// Portrait views are far taller than wide: feeding the marker's
        /// vertical FOV directly gave the world camera only ~35°
        /// horizontal, and creatures sat offscreen while their markers
        /// claimed they were in view.
        /// </summary>
        public void Configure(Vector2 viewSize, float renderScale, float fovH)
        {
            _renderScale = Mathf.Clamp(renderScale, 0.25f, 1f);
            float aspect = viewSize.x / Mathf.Max(1f, viewSize.y);
            float hHalfRad = Mathf.Clamp(fovH, 20f, 140f) * 0.5f * Mathf.Deg2Rad;
            _fovV = Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(hHalfRad) / aspect) * Mathf.Rad2Deg, 30f, 120f);
            int w = Mathf.Max(64, Mathf.RoundToInt(viewSize.x * _renderScale));
            int h = Mathf.Max(64, Mathf.RoundToInt(viewSize.y * _renderScale));
            EnsureCamera(w, h);
        }

        void EnsureCamera(int w, int h)
        {
            if (_cam == null)
            {
                var go = new GameObject("OMK World3D Camera");
                go.transform.SetParent(transform, false);
                _cam = go.AddComponent<UnityEngine.Camera>();
                _cam.clearFlags = CameraClearFlags.SolidColor;
                _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                _cam.cullingMask = 1 << WorldLayer;
                _cam.nearClipPlane = 0.3f;
                _cam.farClipPlane = 120f;
                _cam.allowHDR = false;
                _cam.allowMSAA = false;
                _cam.enabled = false; // driven by targetTexture
                // Key light — glTFast lit materials render black without
                // one; scoped to the OMK3D layer so nothing else lights.
                var key = new GameObject("KeyLight");
                key.transform.SetParent(go.transform, false);
                key.transform.rotation = Quaternion.Euler(35f, 25f, 0f);
                var lt = key.AddComponent<Light>();
                lt.type = LightType.Directional;
                lt.intensity = 1.1f;
                lt.shadows = LightShadows.None;
                lt.cullingMask = 1 << WorldLayer;
                // Fill from the camera's side — without it every face
                // turned toward the player renders silhouette-black.
                var fill = new GameObject("FillLight");
                fill.transform.SetParent(go.transform, false);
                fill.transform.rotation = Quaternion.Euler(-10f, 195f, 0f);
                var fl = fill.AddComponent<Light>();
                fl.type = LightType.Directional;
                fl.intensity = 0.7f;
                fl.shadows = LightShadows.None;
                fl.cullingMask = 1 << WorldLayer;
            }
            _cam.fieldOfView = _fovV;

            if (_rt == null || _rt.width != w || _rt.height != h)
            {
                if (_rt != null) _rt.Release();
                _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
                {
                    antiAliasing = 1,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _rt.Create();
                _cam.targetTexture = _rt;
                if (_view != null)
                {
                    _view.texture = _rt;
                    _view.enabled = true;
                }
            }
        }

        /// <summary>
        /// Places pool slot <paramref name="slot"/> at the direction the
        /// marker projection already computed. Direction convention:
        /// yaw right / pitch up, degrees, same as WorldProjection.Result.
        /// <paramref name="ownerId"/> is the HuntObject id — when a slot
        /// changes hands its character is reset to the crystal fallback.
        /// </summary>
        public void Set(int slot, bool on, string ownerId, CharacterProfile profile,
            float relYawDeg, float relPitchDeg, float displayDistMeters,
            float worldScale, Color color, DiscoveryState state)
        {
            if (!on && slot >= _pool.Count) return; // never built — nothing to hide
            Proxy p = Get(slot);
            if (p == null) return;
            if (!on)
            {
                if (p.On) { p.On = false; p.T.gameObject.SetActive(false); }
                return;
            }

            // Slot changed hands → rebuild the presentation.
            if (p.OwnerId != ownerId)
            {
                p.OwnerId = ownerId;
                p.Profile = profile;
                p.Char.Bind(profile, null, null); // crystal until model loads
                p.HasModel = false;
                if (p.Crystal != null)
                {
                    p.Crystal.enabled = true;
                    _mpb.SetColor("_Color", profile.CrystalTint);
                    p.Crystal.SetPropertyBlock(_mpb);
                }
            }

            Vector3 dir = Quaternion.Euler(-relPitchDeg, relYawDeg, 0f) * Vector3.forward;
            p.BasePos = dir * displayDistMeters;
            if (!p.On) { p.On = true; p.T.gameObject.SetActive(true); }
            p.T.localScale = Vector3.one * worldScale;
            p.Char.SetState(state);
        }

        /// <summary>True while the slot owning this object still shows a crystal.</summary>
        public bool NeedsModel(string ownerId)
        {
            for (int i = 0; i < _pool.Count; i++)
                if (_pool[i].On && _pool[i].OwnerId == ownerId)
                    return !_pool[i].HasModel;
            return false;
        }

        /// <summary>
        /// Binds a loaded model prefab + clips to the slot owning
        /// <paramref name="ownerId"/> (if it's still alive and still
        /// owned by that object — async loads can resolve late).
        /// </summary>
        public void AssignModel(string ownerId, CharacterProfile profile,
            GameObject prefab, AnimationClip[] clips)
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                if (!p.On || p.OwnerId != ownerId) continue;
                p.Char.Bind(profile, prefab, clips);
                p.HasModel = prefab != null;
                if (p.Crystal != null) p.Crystal.enabled = prefab == null;
            }
        }

        /// <summary>
        /// A treasure was collected — find its slot and run the
        /// celebration; the proxy stays alive until the character says
        /// it's done, then it vanishes.
        /// </summary>
        public void NotifyCollected(string ownerId)
        {
            if (ownerId == null) return;
            for (int i = 0; i < _pool.Count; i++)
                if (_pool[i].On && _pool[i].OwnerId == ownerId)
                    _pool[i].Char.SetState(DiscoveryState.Collected);
        }

        /// <summary>Hides every proxy; the camera stops drawing.</summary>
        public void Clear()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                p.OwnerId = "";
                if (p.On) { p.On = false; p.T.gameObject.SetActive(false); }
            }
            if (_cam != null) _cam.enabled = false;
            if (_view != null) _view.enabled = false;
        }

        Proxy Get(int slot)
        {
            if (slot < 0 || slot >= MaxObjects) return null;
            while (_pool.Count <= slot)
                _pool.Add(BuildProxy(_pool.Count));
            return _pool[slot];
        }

        Proxy BuildProxy(int index)
        {
            if (_crystal == null) _crystal = BuildCrystal();
            if (_mat == null)
            {
                _mat = new Material(Shader.Find("Unlit/Color"));
                _mpb = new MaterialPropertyBlock();
            }
            var go = new GameObject("Relic" + index);
            go.layer = WorldLayer;
            go.transform.SetParent(transform, false);
            var holder = new GameObject("Crystal");
            holder.layer = WorldLayer;
            holder.transform.SetParent(go.transform, false);
            holder.AddComponent<MeshFilter>().sharedMesh = _crystal;
            var mr = holder.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var chr = go.AddComponent<RelicCharacter>();
            go.SetActive(false);
            return new Proxy { T = go.transform, Crystal = mr, Char = chr };
        }

        /// <summary>
        /// Octahedron "relic shard" — 6 verts, 8 tris, one draw call per
        /// fallback (shared mesh/material; colors via property blocks).
        /// </summary>
        static Mesh BuildCrystal()
        {
            var m = new Mesh { name = "RelicCrystal" };
            Vector3 top = new Vector3(0f, 1.15f, 0f);
            Vector3 bot = new Vector3(0f, -1.15f, 0f);
            Vector3 px = new Vector3(0.55f, 0f, 0f);
            Vector3 nx = new Vector3(-0.55f, 0f, 0f);
            Vector3 pz = new Vector3(0f, 0f, 0.55f);
            Vector3 nz = new Vector3(0f, 0f, -0.55f);
            m.vertices = new[] { top, bot, px, nx, pz, nz };
            m.triangles = new[]
            {
                0, 2, 4, 0, 4, 3, 0, 3, 5, 0, 5, 2, // top half
                1, 4, 2, 1, 3, 4, 1, 5, 3, 1, 2, 5  // bottom half
            };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        void Update()
        {
            _time += Time.deltaTime;
            int live = 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                Proxy p = _pool[i];
                if (!p.On) continue;
                // Collect anim finished → retire the slot.
                if (p.Char.Done)
                {
                    p.On = false;
                    p.OwnerId = "";
                    p.T.gameObject.SetActive(false);
                    continue;
                }
                live++;
                // Motion: crystals spin always; characters get a hover
                // bob only when their profile floats — grounded creatures
                // must never float unintentionally.
                float phase = i * 1.7f;
                Vector3 pos = p.BasePos;
                if (!p.HasModel)
                {
                    p.T.rotation = Quaternion.Euler(0f, _time * 38f + phase * 60f, 0f);
                    pos.y += Mathf.Sin(_time * 1.6f + phase) * 0.35f * p.T.localScale.x;
                }
                else if (p.Profile.Placement == PlacementProfile.Floating
                    || p.Profile.Placement == PlacementProfile.Airborne)
                {
                    pos.y += Mathf.Sin(_time * 1.4f + phase) * 0.25f * p.T.localScale.x;
                }
                p.T.position = pos;
            }
            // Camera only renders while there's something to see; the
            // view hides too so no stale frame lingers on the feed.
            bool want = live > 0;
            if (_cam != null && _cam.enabled != want)
                _cam.enabled = want;
            if (_view != null && _view.enabled != want)
                _view.enabled = want;
        }

        void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
            if (_mat != null) Destroy(_mat);
            if (_crystal != null) Destroy(_crystal);
        }
    }
}

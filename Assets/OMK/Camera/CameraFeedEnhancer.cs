using OMK.Core;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.Camera
{
    /// <summary>
    /// Auto enhancement for the camera feed RawImage. Applies the
    /// OMK/CameraFeedEnhance material and samples average luminance once
    /// per ~0.8 s by blitting the feed into a 16x16 render texture —
    /// dark scenes smoothly drive _Exposure/_Lift up (low-light rescue),
    /// bright scenes relax it. Cheap enough for the itel A300+: one
    /// tiny blit + one 256-pixel readback per second.
    /// </summary>
    internal sealed class CameraFeedEnhancer
    {
        const float ProbeSeconds = 0.8f;
        const float TargetLum = 0.42f;       // aim for mid-bright frames
        const float MinExposure = 1.0f;
        const float MaxExposure = 2.4f;

        RawImage _image;
        Material _material;
        RenderTexture _probe;
        Texture2D _readback;
        float _probeClock;
        float _exposure = 1f;
        float _lift;

        /// <summary>0..1 — how hard the auto-boost is working (UI chip).</summary>
        public float BoostAmount => Mathf.InverseLerp(MinExposure, MaxExposure, _exposure);
        public bool BoostActive => _exposure > MinExposure + 0.15f;

        /// <summary>User dimmer: 0 disables enhancement, 1 = full auto-boost.</summary>
        public float Intensity { get; set; } = 1f;

        public void Attach(RawImage image)
        {
            _image = image;
            Shader shader = Shader.Find("OMK/CameraFeedEnhance");
            if (shader == null)
            {
                OMKLog.Warning("Camera", "CameraFeedEnhance shader not found — feed unfiltered");
                return;
            }
            _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            _image.material = _material;
            _probe = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32);
            _readback = new Texture2D(16, 16, TextureFormat.RGB24, false);
        }

        /// <summary>Sample luminance on a slow clock and ease the uniforms toward it.</summary>
        public void Tick(float deltaTime, Texture feed)
        {
            if (_material == null || feed == null)
                return;

            _probeClock += deltaTime;
            if (_probeClock >= ProbeSeconds)
            {
                _probeClock = 0f;
                float lum = SampleLuminance(feed);
                if (lum > 0f)
                {
                    // Under target luminance → boost; over → relax.
                    float want = Mathf.Clamp(TargetLum / Mathf.Max(lum, 0.05f), MinExposure, MaxExposure);
                    _exposure = Mathf.Lerp(_exposure, want, 0.35f);
                    _lift = Mathf.Lerp(_lift, Mathf.Clamp01((want - 1f) * 0.5f), 0.35f);
                }
            }

            float k = Mathf.Clamp01(Intensity);
            _material.SetFloat("_Exposure", Mathf.Lerp(1f, _exposure, k));
            _material.SetFloat("_Lift", _lift * k);
        }

        float SampleLuminance(Texture feed)
        {
            if (_probe == null || _readback == null)
                return 0f;
            RenderTexture prev = RenderTexture.active;
            Graphics.Blit(feed, _probe);
            RenderTexture.active = _probe;
            _readback.ReadPixels(new Rect(0f, 0f, 16f, 16f), 0, 0);
            _readback.Apply(false);
            RenderTexture.active = prev;

            Color32[] px = _readback.GetPixels32();
            long sum = 0;
            for (int i = 0; i < px.Length; i++)
                sum += px[i].r * 299 + px[i].g * 587 + px[i].b * 114;
            return sum / (px.Length * 1000f * 255f);
        }

        public void Release()
        {
            if (_image != null)
                _image.material = null;
            if (_material != null)
                Object.Destroy(_material);
            if (_probe != null)
                _probe.Release();
            if (_readback != null)
                Object.Destroy(_readback);
            _image = null;
            _material = null;
            _probe = null;
            _readback = null;
        }
    }
}

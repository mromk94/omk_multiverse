using UnityEngine;
using UnityEngine.UI;

namespace OMK.Camera
{
    /// <summary>
    /// Renders the live WebCamTexture as a RawImage on the UI overlay
    /// canvas, inserted as the first sibling so every registered screen
    /// draws above the feed. Corrects videoRotationAngle (portrait),
    /// videoVerticallyMirrored, and applies cover-fit scaling so the feed
    /// always fills the display without distortion. Attaching the feed to
    /// the canvas avoids depth/occlusion problems a world-space quad would
    /// have with hunt markers.
    /// </summary>
    internal sealed class CameraBackgroundRenderer
    {
        RawImage _image;
        Canvas _canvas;
        readonly CameraFeedEnhancer _enhancer = new CameraFeedEnhancer();

        int _appliedRotation = int.MinValue;
        bool _appliedMirror;
        Vector2 _appliedScreen;
        Vector2 _appliedTexSize;

        /// <summary>Binds the feed texture to the canvas; creates the image on first use.</summary>
        public void Attach(Canvas canvas, WebCamTexture texture)
        {
            if (canvas == null || texture == null)
                return;

            if (_image == null)
                Create(canvas);
            _canvas = canvas;
            _enhancer.Attach(_image);

            _image.texture = texture;
            _image.gameObject.SetActive(true);
            Apply(texture);
        }

        /// <summary>Re-applies orientation/mirroring/fit when inputs change.</summary>
        public void Refresh(WebCamTexture texture, float deltaTime = 0.016f)
        {
            if (_image == null || _canvas == null || texture == null)
                return;

            Vector2 screen = CanvasSize();
            bool texSizeChanged = texture.width != _appliedTexSize.x || texture.height != _appliedTexSize.y;
            if (texSizeChanged
                || texture.videoRotationAngle != _appliedRotation
                || texture.videoVerticallyMirrored != _appliedMirror
                || screen != _appliedScreen)
            {
                Apply(texture);
            }
            _enhancer.Tick(deltaTime, texture);
        }

        /// <summary>0..1 low-light auto-boost strength, for UI indicators.</summary>
        public float EnhancementBoost => _enhancer.BoostAmount;
        public bool EnhancementActive => _enhancer.BoostActive;

        /// <summary>User dimmer on the enhancement pass (0 = raw feed).</summary>
        public float EnhancementIntensity
        {
            get => _enhancer.Intensity;
            set => _enhancer.Intensity = value;
        }

        /// <summary>Detaches the texture and hides the image; keeps the node for reuse.</summary>
        public void Detach()
        {
            if (_image != null)
            {
                _image.texture = null;
                _image.gameObject.SetActive(false);
            }
        }

        /// <summary>Destroys the image node entirely.</summary>
        public void Release()
        {
            _enhancer.Release();
            if (_image != null)
            {
                Object.Destroy(_image.gameObject);
                _image = null;
            }
            _canvas = null;
        }

        void Create(Canvas canvas)
        {
            var go = new GameObject("CameraFeed", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;

            _image = go.AddComponent<RawImage>();
            _image.color = Color.white;
            _image.raycastTarget = false;
            rect.SetAsFirstSibling();
        }

        Vector2 CanvasSize()
        {
            // Canvas-space units, not device pixels: ScaleWithScreenSize
            // rescales the root rect.
            var root = (RectTransform)_canvas.transform;
            return root.rect.size;
        }

        void Apply(WebCamTexture texture)
        {
            Vector2 screen = CanvasSize();
            int rotation = texture.videoRotationAngle;
            bool swapped = rotation == 90 || rotation == 270;

            // Display-space dimensions after rotation, then cover-fit.
            float displayW = swapped ? texture.height : texture.width;
            float displayH = swapped ? texture.width : texture.height;
            float scale = Mathf.Max(screen.x / displayW, screen.y / displayH);

            var rect = _image.rectTransform;
            rect.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
            rect.localEulerAngles = new Vector3(0f, 0f, -rotation);
            _image.uvRect = texture.videoVerticallyMirrored
                ? new Rect(0f, 1f, 1f, -1f)
                : new Rect(0f, 0f, 1f, 1f);

            _appliedTexSize = new Vector2(texture.width, texture.height);
            _appliedRotation = rotation;
            _appliedMirror = texture.videoVerticallyMirrored;
            _appliedScreen = screen;
        }
    }
}

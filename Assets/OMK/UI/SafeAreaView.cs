using UnityEngine;

namespace OMK.UI
{
    /// <summary>
    /// Anchors its RectTransform to <see cref="Screen.safeArea"/> so content
    /// stays clear of display cutouts (punch-hole cameras, notches) and the
    /// gesture bar while the app still renders full-bleed behind it
    /// (androidRenderOutsideSafeArea). Attached to every registered screen
    /// root; camera feed layers attached directly to the canvas remain
    /// full-screen by design. Re-evaluates every frame — safe area can
    /// change on rotation or multi-window.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaView : MonoBehaviour
    {
        RectTransform _rect;
        Rect _last = new Rect(-1f, -1f, 0f, 0f);
        Vector2 _lastScreen;

        void Awake() => _rect = (RectTransform)transform;

        void Update()
        {
            Rect safe = Screen.safeArea;
            var size = new Vector2(Screen.width, Screen.height);
            if (safe == _last && size == _lastScreen)
                return;
            _last = safe;
            _lastScreen = size;
            Apply(safe);
        }

        void Apply(Rect safe)
        {
            if (Screen.width <= 0 || Screen.height <= 0)
                return;
            _rect.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
            _rect.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}

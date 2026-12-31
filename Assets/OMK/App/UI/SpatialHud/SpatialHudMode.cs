using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Progressive-disclosure modes for the camera hunt HUD — exactly one
    /// is active at a time, and each introduces only its own elements:
    ///   Exploration    — status bar, reticle, edge guidance only.
    ///   TargetAcquired — + identity, distance, proximity, acquire brackets.
    ///   Discovered     — + discovery flourish, prominent identity.
    ///   Claimable      — + primary collect action / claim progress.
    /// </summary>
    public enum SpatialHudMode
    {
        Exploration = 0,
        TargetAcquired = 1,
        Discovered = 2,
        Claimable = 3
    }

    /// <summary>
    /// Shared glass palette for the spatial HUD: translucent charcoal
    /// surfaces, hairline strokes, cyan for spatial/nav information,
    /// OMK orange reserved for actionable elements only.
    /// </summary>
    public static class SpatialHud
    {
        public static readonly Color Glass = new Color(0.045f, 0.060f, 0.082f, 0.55f);
        public static readonly Color Hairline = new Color(1f, 1f, 1f, 0.12f);
        public static readonly Color Cyan = new Color(0.45f, 0.80f, 1.00f, 1f);
        public static readonly Color CyanDim = new Color(0.45f, 0.80f, 1.00f, 0.45f);
        public static readonly Color White = OMKTheme.TextPrimary;
        public static readonly Color Faint = new Color(0.60f, 0.66f, 0.72f, 1f);
        public static readonly Color Orange = OMKTheme.Accent;

        /// <summary>Translucent charcoal panel + hairline luminous frame.</summary>
        public static RectTransform GlassPanel(Transform parent, string name,
            Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, float alpha = 0.55f)
        {
            var r = OMKTheme.Rect(parent, name, aMin, aMax, offMin, offMax);
            var fill = r.gameObject.AddComponent<Image>();
            fill.sprite = OMKTheme.Box;
            fill.type = Image.Type.Sliced;
            fill.color = new Color(Glass.r, Glass.g, Glass.b, alpha);
            fill.raycastTarget = false;
            var frame = OMKTheme.SpriteImage(r, "Frame", OMKTheme.Frame,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Hairline);
            frame.type = Image.Type.Sliced;
            return r;
        }

        /// <summary>Exponential approach — framerate-independent smooth lerp.</summary>
        public static float Ease(float from, float to, float rate, float dt)
        {
            return Mathf.Lerp(from, to, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>Exponential approach for vectors.</summary>
        public static Vector2 Ease(Vector2 from, Vector2 to, float rate, float dt)
        {
            return Vector2.Lerp(from, to, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>CanvasGroup alpha eased toward a target — visibility
        /// without popping; disables raycasts when nearly invisible.</summary>
        public static void FadeTo(CanvasGroup g, float target, float rate, float dt)
        {
            g.alpha = Ease(g.alpha, target, rate, dt);
            if (g.alpha < 0.02f && target < 0.5f)
            {
                g.alpha = 0f;
                if (g.gameObject.activeSelf) g.gameObject.SetActive(false);
            }
            else if (!g.gameObject.activeSelf)
            {
                g.gameObject.SetActive(true);
            }
        }
    }
}

using TMPro;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// One-line sensor-error readout just under the reticle — "NO GPS FIX",
    /// "CALIBRATING…". It can ONLY appear when markers are absent (markers
    /// need heading + fix), so a fixed position can never collide with a
    /// projected marker. Blocked-claim reasons ride the marker's own chip.
    /// Text only; no card.
    /// </summary>
    public sealed class ProximityIndicator
    {
        readonly TMP_Text _label;
        readonly CanvasGroup _group;
        readonly string _none = "";

        public ProximityIndicator(Transform parent)
        {
            var root = OMKTheme.Center(parent, "ProximityIndicator", 0f, -6f, 380f, 30f);
            _group = root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _label = OMKTheme.TextAt(root, "Label", "",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OMKTheme.Caption - 4, TextAlignmentOptions.Midline,
                SpatialHud.Faint, FontStyles.Bold, 3f);
        }

        public void Set(bool show, string label, Color color, float dt)
        {
            SpatialHud.FadeTo(_group, show ? 1f : 0f, 8f, dt);
            if (!show) return;
            _label.text = label;
            _label.color = color;
        }
    }
}

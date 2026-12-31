using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Compact treasure identity label — eyebrow (proximity state),
    /// treasure name, distance + proximity bar — floating just above the
    /// reticle on a translucent glass pill. Fades in from TargetAcquired.
    /// </summary>
    public sealed class TreasureIdentityIndicator
    {
        readonly RectTransform _root;
        readonly CanvasGroup _group;
        readonly TMP_Text _eyebrow, _name;
        readonly DistanceIndicator _dist;
        float _weight; // 1 = full layout height (pills squeeze, never pop)

        const float W = 300f, H = 118f;

        public TreasureIdentityIndicator(Transform parent)
        {
            _root = OMKTheme.Center(parent, "TreasureIdentity", 0f, 292f, W, H);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            SpatialHud.GlassPanel(_root, "Glass",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 0.5f);

            _eyebrow = OMKTheme.TextAt(_root, "Eyebrow", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -44f), new Vector2(0f, -14f),
                OMKTheme.Caption - 6, TextAlignmentOptions.Midline,
                SpatialHud.Cyan, FontStyles.Bold, 4f);
            _name = OMKTheme.TextAt(_root, "Name", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(8f, -78f), new Vector2(-8f, -44f),
                OMKTheme.Body, TextAlignmentOptions.Midline,
                SpatialHud.White, FontStyles.Bold, 2f);
            _dist = new DistanceIndicator(_root);
            var dr = _dist.Root;
            dr.SetSiblingIndex(_root.childCount - 1);
            dr.anchorMin = new Vector2(0f, 0f);
            dr.anchorMax = new Vector2(1f, 0f);
            dr.offsetMin = new Vector2(0f, 6f);
            dr.offsetMax = new Vector2(0f, 40f);
        }

        /// <summary>Fades + eases toward visible. Call every frame.</summary>
        public void Set(bool show, string eyebrow, Color eyebrowColor, string name,
            float meters, float prox01, bool showDist, float dt)
        {
            SpatialHud.FadeTo(_group, show ? 1f : 0f, 8f, dt);
            if (!show && _group.alpha <= 0.01f) return;
            _eyebrow.text = eyebrow;
            _eyebrow.color = eyebrowColor;
            _name.text = name;
            _dist.Set(meters, prox01, showDist);
        }
    }
}

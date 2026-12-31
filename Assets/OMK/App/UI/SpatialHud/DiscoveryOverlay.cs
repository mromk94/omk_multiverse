using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// One-shot discovery flourish — a thin expanding ring at the reticle
    /// plus a name banner. Plays ~1.4 s once per reveal transition, then
    /// rests invisible. Two images + one text; no continuous animation.
    /// </summary>
    public sealed class DiscoveryOverlay
    {
        readonly RectTransform _ring;
        readonly Image _ringImg;
        readonly TMP_Text _label;
        readonly CanvasGroup _group;
        float _t = -1f; // <0 idle

        const float Duration = 1.4f;
        const float StartD = 60f, EndD = 340f;

        public DiscoveryOverlay(Transform parent)
        {
            var root = OMKTheme.Center(parent, "DiscoveryOverlay", 0f, 120f, 1f, 1f);
            _group = root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var ringRoot = OMKTheme.Ring(root, "Ring", 0f, 0f,
                StartD, 2f, SpatialHud.Orange, new Color(0f, 0f, 0f, 0f));
            _ring = ringRoot;
            _ringImg = ringRoot.GetComponent<Image>();

            _label = OMKTheme.TextAt(root, "Label", "",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-220f, -180f), new Vector2(220f, -146f),
                OMKTheme.Caption, TextAlignmentOptions.Midline,
                SpatialHud.White, FontStyles.Bold, 4f);
            root.gameObject.SetActive(false);
        }

        /// <summary>Kick the reveal flourish (once per discovery).</summary>
        public void Trigger(string label)
        {
            _label.text = label;
            _t = 0f;
            _group.gameObject.SetActive(true);
        }

        public void Tick(float dt)
        {
            if (_t < 0f) return;
            _t += dt;
            float p = _t / Duration;
            if (p >= 1f)
            {
                _t = -1f;
                _group.alpha = 0f;
                _group.gameObject.SetActive(false);
                return;
            }
            // Expand fast then settle; fade out in the last 40%.
            float d = Mathf.Lerp(StartD, EndD, 1f - Mathf.Pow(1f - p, 2f));
            _ring.sizeDelta = new Vector2(d, d);
            float fade = p < 0.6f ? 1f : 1f - (p - 0.6f) / 0.4f;
            _group.alpha = fade;
            _ringImg.color = new Color(SpatialHud.Orange.r, SpatialHud.Orange.g,
                SpatialHud.Orange.b, 0.9f * fade);
        }
    }
}

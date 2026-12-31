using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// The one primary action of the screen — a slim bottom-center pill
    /// shown only in Claimable mode. OMK orange when armed; a hairline
    /// progress bar inside the pill tracks claim completion.
    /// </summary>
    public sealed class ClaimInteraction
    {
        readonly RectTransform _root;
        readonly CanvasGroup _group;
        readonly Button _button;
        readonly Image _bg, _fill;
        readonly TMP_Text _label;

        public System.Action OnClaim;

        public ClaimInteraction(Transform parent)
        {
            _root = OMKTheme.Center(parent, "ClaimInteraction",
                0f, 0f, 360f, 88f);
            var rr = _root;
            rr.anchorMin = new Vector2(0.5f, 0f);
            rr.anchorMax = new Vector2(0.5f, 0f);
            rr.anchoredPosition = new Vector2(0f, 120f);

            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;

            _bg = _root.gameObject.AddComponent<Image>();
            _bg.sprite = OMKTheme.Box;
            _bg.type = Image.Type.Sliced;
            _bg.color = SpatialHud.Orange;

            _button = _root.gameObject.AddComponent<Button>();
            _button.targetGraphic = _bg;
            var colors = _button.colors;
            colors.fadeDuration = 0.12f;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.9f, 0.8f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            _button.colors = colors;
            _button.onClick.AddListener(() => OnClaim?.Invoke());

            // Hairline claim-progress bar inside the pill's top edge.
            var track = OMKTheme.Rect(_root, "ClaimTrack",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(10f, -6f), new Vector2(-10f, -3f));
            var ti = track.gameObject.AddComponent<Image>();
            ti.color = new Color(0f, 0f, 0f, 0.25f);
            ti.raycastTarget = false;
            var fr = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            _fill = fr.gameObject.AddComponent<Image>();
            _fill.sprite = OMKTheme.Box;
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.color = SpatialHud.White;
            _fill.raycastTarget = false;

            _label = OMKTheme.Text(_root, "Label", "COLLECT",
                OMKTheme.Body, TextAlignmentOptions.Center,
                new Color(0.10f, 0.07f, 0.04f, 1f), FontStyles.Bold, 4f);
            OMKTheme.StretchFill(_label.rectTransform);
        }

        /// <summary>
        /// <paramref name="armed"/> = interactable + full accent;
        /// otherwise the pill stays ghosted as a "not yet" hint.
        /// </summary>
        public void Set(bool show, bool armed, string label, float claim01, float dt)
        {
            SpatialHud.FadeTo(_group, show ? 1f : 0f, 8f, dt);
            if (!show && _group.alpha <= 0.01f) return;
            _button.interactable = armed;
            _bg.color = armed ? SpatialHud.Orange
                : new Color(SpatialHud.Glass.r, SpatialHud.Glass.g, SpatialHud.Glass.b, 0.8f);
            _label.color = armed
                ? new Color(0.10f, 0.07f, 0.04f, 1f)
                : SpatialHud.Faint;
            _label.text = label;
            _fill.fillAmount = Mathf.Clamp01(claim01);
        }
    }
}

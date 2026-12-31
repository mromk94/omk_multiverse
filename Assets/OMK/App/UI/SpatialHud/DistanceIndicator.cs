using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Distance readout + hairline proximity bar. Used inside the
    /// identity label — kept separate so it can also live alone.
    /// </summary>
    public sealed class DistanceIndicator
    {
        readonly RectTransform _root;
        readonly TMP_Text _dist;
        readonly Image _fill;

        public RectTransform Root => _root;

        public DistanceIndicator(Transform parent, string name = "DistanceIndicator")
        {
            _root = OMKTheme.Rect(parent, name,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-90f, 0f), new Vector2(90f, 34f));
            _dist = OMKTheme.Text(_root, "Dist", "",
                OMKTheme.Caption, TextAlignmentOptions.Midline, SpatialHud.White, FontStyles.Bold, 2f);
            OMKTheme.StretchFill(_dist.rectTransform);
            _dist.rectTransform.offsetMax = new Vector2(0f, -12f);

            var track = OMKTheme.Rect(_root, "Track",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-70f, 2f), new Vector2(70f, 4f));
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.color = new Color(1f, 1f, 1f, 0.10f);
            trackImg.raycastTarget = false;
            var fr = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            _fill = fr.gameObject.AddComponent<Image>();
            _fill.sprite = OMKTheme.Box;
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.color = SpatialHud.Cyan;
            _fill.raycastTarget = false;
        }

        public void Set(float meters, float prox01, bool showDist)
        {
            _dist.text = showDist ? meters.ToString("F0") + " M" : "";
            _fill.fillAmount = Mathf.Clamp01(prox01);
        }
    }
}

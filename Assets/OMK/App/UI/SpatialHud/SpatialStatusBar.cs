using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Top spatial status line — a single compact strip: back affordance,
    /// OMK identity, GPS confidence, heading and tiny sensor dots.
    /// Translucent charcoal + hairline; the feed stays dominant.
    /// </summary>
    public sealed class SpatialStatusBar
    {
        readonly TMP_Text _gps;
        readonly TMP_Text _hdg;
        readonly TMP_Text _vision;
        readonly Image _dotCam, _dotGyro, _dotCompass;
        readonly RectTransform _root;

        public SpatialStatusBar(Transform parent, ScreenNavigator nav)
        {
            _root = OMKTheme.Rect(parent, "SpatialStatusBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -96f), new Vector2(-OMKTheme.Margin, -40f));

            // Hairline under the strip — separates HUD from feed optically.
            var rule = OMKTheme.SpriteImage(_root, "Rule", OMKTheme.Fade,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, -1f), new Vector2(0f, 2f),
                SpatialHud.Hairline);

            // Back — small ghost control, leftmost.
            var backRect = OMKTheme.Rect(_root, "Back",
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(56f, 0f));
            var backImg = backRect.gameObject.AddComponent<Image>();
            backImg.sprite = OMKTheme.Box;
            backImg.type = Image.Type.Sliced;
            backImg.color = new Color(1f, 1f, 1f, 0.06f);
            var back = backRect.gameObject.AddComponent<Button>();
            back.targetGraphic = backImg;
            back.onClick.AddListener(() => nav?.HandleBack());
            var bl = OMKTheme.Text(backRect, "L", "<", OMKTheme.Body,
                TextAlignmentOptions.Center, SpatialHud.White, FontStyles.Bold);
            OMKTheme.StretchFill(bl.rectTransform);

            // OMK identity mark — small wordmark + accent dot.
            OMKTheme.TextAt(_root, "Mark", "OMK",
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(66f, 0f), new Vector2(140f, 0f),
                OMKTheme.Body, TextAlignmentOptions.MidlineLeft,
                SpatialHud.White, FontStyles.Bold, 6f);
            OMKTheme.Circle(_root, "MarkDot", 140f, 0f, 7f, SpatialHud.Orange);

            // GPS confidence — center-left, small.
            _gps = OMKTheme.TextAt(_root, "Gps", "GPS",
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(168f, 0f), new Vector2(320f, 0f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft,
                SpatialHud.Faint, FontStyles.Bold, 2f);

            // Heading — center, small numerals + cardinal.
            _hdg = OMKTheme.TextAt(_root, "Hdg", "---°",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f),
                new Vector2(-70f, 0f), new Vector2(70f, 0f),
                OMKTheme.Caption, TextAlignmentOptions.Midline,
                SpatialHud.White, FontStyles.Bold, 2f);

            // Sensor dots + vision boost — right edge.
            const float dotY = 0f, dotD = 7f, gap = 16f;
            _dotCompass = OMKTheme.Circle(_root, "DotCompass", -0f, dotY, dotD, SpatialHud.Faint);
            _dotCompass.rectTransform.anchoredPosition = Vector2.zero;
            AnchorRight(_dotCompass.rectTransform, 20f);
            _dotGyro = OMKTheme.Circle(_root, "DotGyro", 0f, dotY, dotD, SpatialHud.Faint);
            AnchorRight(_dotGyro.rectTransform, 20f + gap);
            _dotCam = OMKTheme.Circle(_root, "DotCam", 0f, dotY, dotD, SpatialHud.Faint);
            AnchorRight(_dotCam.rectTransform, 20f + gap * 2f);
            _vision = OMKTheme.TextAt(_root, "Vision", "",
                new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-160f, 0f), new Vector2(-64f, 0f),
                OMKTheme.Caption - 4, TextAlignmentOptions.MidlineRight,
                SpatialHud.Cyan, FontStyles.Bold, 1f);
        }

        static void AnchorRight(RectTransform r, float inset)
        {
            r.anchorMin = new Vector2(1f, 0.5f);
            r.anchorMax = new Vector2(1f, 0.5f);
            r.anchoredPosition = new Vector2(-inset, 0f);
        }

        /// <summary>4Hz-ish updates — reads precomputed snapshot values.</summary>
        public void Set(bool hasFix, bool isVirtual, float accuracyMeters,
            bool headingOk, float headingDeg,
            bool camLive, bool gyroLive, bool compassLive, float visionBoost)
        {
            if (isVirtual)
            {
                _gps.text = "TRAINING";
                _gps.color = SpatialHud.Cyan;
            }
            else if (!hasFix)
            {
                _gps.text = "NO FIX";
                _gps.color = OMKTheme.Danger;
            }
            else
            {
                _gps.text = "GPS ±" + accuracyMeters.ToString("F0") + "m";
                _gps.color = accuracyMeters <= 20f ? SpatialHud.Cyan : OMKTheme.Accent;
            }

            if (headingOk)
            {
                float h = headingDeg % 360f;
                if (h < 0f) h += 360f;
                _hdg.text = h.ToString("000") + "°";
                _hdg.color = SpatialHud.White;
            }
            else
            {
                _hdg.text = "---°";
                _hdg.color = SpatialHud.Faint;
            }

            _dotCam.color = camLive ? SpatialHud.Cyan : new Color(1f, 1f, 1f, 0.12f);
            _dotGyro.color = gyroLive ? SpatialHud.Cyan : new Color(1f, 1f, 1f, 0.12f);
            _dotCompass.color = compassLive ? SpatialHud.Cyan : new Color(1f, 1f, 1f, 0.12f);
            _vision.text = visionBoost > 0.1f
                ? "VISION +" + Mathf.RoundToInt(visionBoost * 100f) + "%"
                : "";
        }
    }
}

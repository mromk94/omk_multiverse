using System.Collections.Generic;
using System.Text;
using OMK.App.Story;
using OMK.Hunt;
using OMK.Spatial;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Hunt radar: a heading-up polar disc. The player sits at center,
    /// concentric rings mark thirds of the search radius, and pooled
    /// blips track each object's bearing/distance. A thin radial sweep
    /// rotates continuously — the only per-frame animation.
    /// </summary>
    public sealed class HuntRadarScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Radar";
        const float DiscDiameter = 560f;
        const float DiscRadius = DiscDiameter * 0.5f;
        const float SweepSpeed = 72f; // deg/s — one revolution per 5 s

        readonly IHuntService _hunt;
        readonly ISpatialProvider _spatial;
        readonly UIObjectPool _blips;
        readonly Dictionary<RectTransform, Image> _blipImages = new Dictionary<RectTransform, Image>();
        readonly RectTransform _sweep;
        readonly TMP_Text _count;
        readonly TMP_Text _heading;
        readonly SignalTicker _oracle;
        readonly StringBuilder _sb = new StringBuilder(96);
        float _sweepAngle;
        float _anim;

        public string Id => ScreenId;
        public bool Stackable => true;

        public HuntRadarScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt, ISpatialProvider spatial)
        {
            _hunt = hunt;
            _spatial = spatial;
            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, Terminology.T(StorylineRegistry.Current, "huntRadar"), out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.Margin, 150f), new Vector2(-OMKTheme.Margin, 196f)));

            _heading = OMKTheme.TextAt(screen, "HeadingChip", "",
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-OMKTheme.Margin - 180f, -104f), new Vector2(-OMKTheme.Margin, -32f),
                OMKTheme.Body, TextAlignmentOptions.MidlineRight, OMKTheme.Info, FontStyles.Bold, 1f);

            BuildDisc(screen);

            _sweep = BuildSweep(screen);
            _blips = new UIObjectPool(screen, 6, BuildBlip);

            OMKTheme.TextAt(screen, "Legend", "RINGS — 1/3 · 2/3 · FULL SEARCH RADIUS",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 300f), new Vector2(0f, 340f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextDisabled, FontStyles.Normal, 2f);

            _count = OMKTheme.TextAt(screen, "Count", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 220f), new Vector2(0f, 290f),
                OMKTheme.Body, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 2f);
        }

        public void OnShown() { _sweepAngle = 0f; Refresh(true); }
        public void OnHidden() { _blips.ReleaseAll(); }

        public void Tick(float deltaTime)
        {
            _anim += deltaTime;
            _sweepAngle = (_sweepAngle + SweepSpeed * deltaTime) % 360f;
            _sweep.localEulerAngles = new Vector3(0f, 0f, -_sweepAngle);
            Refresh(false);
        }

        void Refresh(bool force)
        {
            _blips.ReleaseAll();

            float heading = 0f;
            bool headingKnown = false;
            SpatialSnapshot snap = _spatial != null ? _spatial.Snapshot : default;
            if (snap.HeadingValid)
            {
                heading = snap.HeadingTrueDegrees % 360f;
                if (heading < 0f) heading += 360f;
                headingKnown = true;
            }
            _heading.text = headingKnown ? heading.ToString("000") + "°" : "---°";

            HuntSettings settings = _hunt?.Settings;
            float search = settings != null ? settings.searchRadiusMeters : 100f;
            IReadOnlyList<HuntObjectView> views = _hunt?.Views;
            int inRange = 0;

            if (views != null)
            {
                for (int i = 0; i < views.Count; i++)
                {
                    HuntObjectView view = views[i];
                    if (double.IsNaN(view.DistanceMeters) || view.State == DiscoveryState.Hidden)
                        continue;
                    inRange++;

                    RectTransform blip = _blips.Get();
                    Image img = _blipImages[blip];
                    img.color = OMKTheme.StateColor(view.State);
                    float size = view.State == DiscoveryState.Collected ? 14f
                        : view.State == DiscoveryState.Discoverable
                            ? 22f + Mathf.Sin(_anim * 5f) * 4f  // discoverable blips breathe
                            : 16f;
                    blip.sizeDelta = new Vector2(size, size);

                    // Heading-up polar projection: relative bearing → screen angle.
                    float rel = (float)view.BearingDegrees - heading;
                    float rad = (90f - rel) * Mathf.Deg2Rad; // 0° rel → up
                    float frac = Mathf.Clamp01((float)(view.DistanceMeters / search));
                    float r = frac * (DiscRadius - 18f);
                    blip.anchoredPosition = new Vector2(Mathf.Cos(rad) * r, 120f + Mathf.Sin(rad) * r);
                }
            }

            _sb.Length = 0;
            _sb.Append(inRange).Append(" TRACE").Append(inRange == 1 ? "" : "S").Append(" IN RANGE");
            _count.text = _sb.ToString();
            _oracle.SetContent(OMKVoice.Say(OracleScript.Radar(inRange, StorylineRegistry.Current)));
        }

        void BuildDisc(RectTransform screen)
        {
            const float cy = 120f;

            // Base disc.
            OMKTheme.Circle(screen, "Disc", 0f, cy, DiscDiameter, new Color(0.05f, 0.07f, 0.10f, 0.95f));
            OMKTheme.Ring(screen, "Rim", 0f, cy, DiscDiameter, 4f, OMKTheme.Accent, new Color(0.05f, 0.07f, 0.10f, 0.95f));

            // Inner rings at 1/3 and 2/3 radius.
            Color hole = new Color(0.05f, 0.07f, 0.10f, 0.95f);
            OMKTheme.Ring(screen, "Ring1", 0f, cy, DiscDiameter * (2f / 3f), 2f, OMKTheme.Stroke, hole);
            OMKTheme.Ring(screen, "Ring2", 0f, cy, DiscDiameter * (1f / 3f), 2f, OMKTheme.Stroke, hole);

            // Crosshair ticks.
            OMKTheme.HBar(screen, "H", 0f, cy, 34f, 2f, OMKTheme.Stroke);
            var vRect = OMKTheme.Center(screen, "V", 0f, cy, 2f, 34f);
            var vImg = vRect.gameObject.AddComponent<Image>();
            vImg.color = OMKTheme.Stroke;
            vImg.raycastTarget = false;

            // Player at center.
            OMKTheme.Circle(screen, "Player", 0f, cy, 18f, OMKTheme.TextPrimary);
            OMKTheme.Circle(screen, "PlayerDot", 0f, cy, 8f, OMKTheme.Accent);

            // Forward tick at top of rim.
            RectTransform fwd = OMKTheme.Center(screen, "Fwd", 0f, cy + DiscRadius - 2f, 10f, 22f);
            var fwdImg = fwd.gameObject.AddComponent<Image>();
            fwdImg.color = OMKTheme.Accent;
            fwdImg.raycastTarget = false;
        }

        RectTransform BuildSweep(RectTransform screen)
        {
            RectTransform rect = OMKTheme.Center(screen, "Sweep", 0f, 120f, DiscDiameter, DiscDiameter);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Knob;
            img.color = new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.14f);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = 0.10f;
            img.raycastTarget = false;
            return rect;
        }

        RectTransform BuildBlip()
        {
            var go = new GameObject("Blip", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(16f, 16f);
            var img = go.AddComponent<Image>();
            img.sprite = OMKTheme.Knob;
            img.color = OMKTheme.Info;
            img.raycastTarget = false;
            _blipImages[rect] = img;
            return rect;
        }
    }
}

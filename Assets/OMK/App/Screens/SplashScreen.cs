using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Boot splash: OMK diamond mark, wordmark, a thin loading bar and a
    /// status line. Auto-advances to the main menu after a short dwell;
    /// never lands on the back stack.
    /// </summary>
    public sealed class SplashScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Splash";
        const float MinSeconds = 2.0f;

        readonly ScreenNavigator _nav;
        readonly Image _barFill;
        readonly TMP_Text _status;
        readonly RectTransform _logo;
        readonly RectTransform _tickRing;
        float _elapsed;
        bool _advanced;

        public string Id => ScreenId;
        public bool Stackable => false;

        public SplashScreen(IUIService ui, ScreenNavigator nav)
        {
            _nav = nav;
            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);

            _logo = BuildMark(screen);
            _tickRing = OMKTheme.TickRing(screen, "Ticks", 0f, 150f, 210f, 24, 3f, 14f,
                new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.35f));
            BuildWordmark(screen);
            _barFill = BuildProgress(screen);
            _status = OMKTheme.TextAt(screen, "Status", "ESTABLISHING UPLINK…",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 250f), new Vector2(0f, 286f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Normal, 3f);
        }

        public void OnShown()
        {
            _elapsed = 0f;
            _advanced = false;
        }

        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _elapsed += deltaTime;
            float t = Mathf.Clamp01(_elapsed / MinSeconds);

            // Ease-out fill + a slow logo pulse + rotating tick ring.
            _barFill.fillAmount = 1f - (1f - t) * (1f - t);
            float pulse = 1f + Mathf.Sin(_elapsed * 2.4f) * 0.035f;
            _logo.localScale = new Vector3(pulse, pulse, 1f);
            _tickRing.localEulerAngles = new Vector3(0f, 0f, _elapsed * 26f);

            _status.text = t < 0.6f ? "ESTABLISHING UPLINK…" : t < 0.95f ? "CALIBRATING SENSORS…" : "READY";

            if (!_advanced && _elapsed >= MinSeconds)
            {
                _advanced = true;
                _nav.GoTo(MainMenuScreen.ScreenId);
            }
        }

        static RectTransform BuildMark(RectTransform screen)
        {
            // Centered diamond mark ~y=+140.
            RectTransform root = OMKTheme.Center(screen, "Mark", 0f, 150f, 160f, 160f);
            OMKTheme.DiamondFrame(root, "Frame", 0f, 0f, 150f, 4f, OMKTheme.Accent);
            OMKTheme.Diamond(root, "Core", 0f, 0f, 56f, OMKTheme.AccentBright);
            OMKTheme.Circle(root, "Dot", 0f, 0f, 14f, OMKTheme.Bg);
            return root;
        }

        static void BuildWordmark(RectTransform screen)
        {
            OMKTheme.TextAt(screen, "Title", "OMK",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, -70f), new Vector2(0f, 30f),
                OMKTheme.Display, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 18f);
            OMKTheme.TextAt(screen, "Sub", "M U L T I V E R S E",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, -114f), new Vector2(0f, -76f),
                OMKTheme.Label, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold, 10f);
            OMKTheme.TextAt(screen, "Tag", "WORLD EXPLORER — ALPHA 0.1",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, -160f), new Vector2(0f, -130f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Normal, 4f);
        }

        static Image BuildProgress(RectTransform screen)
        {
            RectTransform track = OMKTheme.Center(screen, "Track", 0f, -200f, 320f, 6f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.color = OMKTheme.Stroke;
            trackImg.raycastTarget = false;
            RectTransform fillRect = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = OMKTheme.Accent;
            fill.raycastTarget = false;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            return fill;
        }
    }
}

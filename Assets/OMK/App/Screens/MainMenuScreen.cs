using OMK.App.Story;
using OMK.Hunt;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Hub screen: rotating mark, wordmark, ORACLE voice line, points,
    /// a live "nearest signal" card that jumps straight into the camera
    /// hunt, and the scroll-wheel destination carousel (glass cards on a
    /// rotating cylinder — drag to spin, tap the focused card to go).
    /// </summary>
    public sealed class MainMenuScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "MainMenu";

        readonly IHuntService _hunt;
        readonly ScreenNavigator _nav;
        readonly TMP_Text _points;
        readonly TMP_Text _level;
        readonly TMP_Text _sector;
        readonly Image _xpFill;
        readonly Image[] _pips;
        readonly SignalTicker _oracle;
        readonly SignalTicker _ticker;
        readonly RectTransform _mark;
        readonly RectTransform _markTicks;
        readonly RectTransform _title;
        OracleWisp _wisp;
        float _anim;
        float _barkAt = 8f;
        float _pointsShown;
        float _pointsPop = -9f;
        int _lastPoints = -1;
        int _lastCollected = -1;
        int _lastLevel = -1;

        // Explorer rank ladder — points → level name.
        static readonly (int pts, string name)[] Levels =
        {
            (0, "SCOUT"), (25, "PATHFINDER"), (60, "TRACKER"),
            (120, "RANGER"), (250, "EXPLORER"), (500, "ORACLE'S CHOSEN"),
        };

        public string Id => ScreenId;
        public bool Stackable => true;

        public MainMenuScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt)
        {
            _hunt = hunt;
            _nav = nav;
            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 44f, duration: 0.3f);

            _mark = OMKTheme.Center(screen, "Mark", 0f, 580f, 96f, 96f);
            OMKTheme.DiamondFrame(_mark, "Frame", 0f, 0f, 90f, 3f, OMKTheme.Accent);
            OMKTheme.Diamond(_mark, "Core", 0f, 0f, 30f, OMKTheme.Accent);
            _markTicks = OMKTheme.TickRing(screen, "MarkTicks", 0f, 580f, 150f, 16, 2f, 10f,
                new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.30f));

            _title = OMKTheme.Rect(screen, "TitleBox", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -330f), new Vector2(0f, -262f));
            OMKTheme.TextAt(_title, "Title", "<color=#FF7A1A>OMK</color> MULTIVERSE",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OMKTheme.Heading + 10, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 12f);
            OMKTheme.Diamond(screen, "TD1", -310f, 492f, 16f, OMKTheme.AccentDim);
            OMKTheme.Diamond(screen, "TD2", 310f, 492f, 16f, OMKTheme.AccentDim);
            OMKTheme.TextAt(screen, "Sub", "WORLD EXPLORER",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -368f), new Vector2(0f, -332f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold, 6f);

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin + 20f, -418f), new Vector2(-OMKTheme.Margin - 20f, -372f)));

            _points = OMKTheme.TextAt(screen, "Points", "0 PTS",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-220f, -484f), new Vector2(220f, -426f),
                OMKTheme.Heading, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold, 2f);

            _level = OMKTheme.TextAt(screen, "Level", "LVL 1 · SCOUT",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-220f, -518f), new Vector2(220f, -490f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Info, FontStyles.Bold, 3f);

            // XP bar under the level tag.
            RectTransform track = OMKTheme.Center(screen, "XpTrack", 0f, 256f, 300f, 8f);
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.sprite = OMKTheme.Box;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = OMKTheme.Stroke;
            trackImg.raycastTarget = false;
            RectTransform fill = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _xpFill = fill.gameObject.AddComponent<Image>();
            _xpFill.sprite = OMKTheme.Box;
            _xpFill.type = Image.Type.Filled;
            _xpFill.fillMethod = Image.FillMethod.Horizontal;
            _xpFill.fillOrigin = 0;
            _xpFill.fillAmount = 0f;
            _xpFill.color = OMKTheme.Accent;
            _xpFill.raycastTarget = false;

            // Sector progress — one diamond pip per treasure.
            _sector = OMKTheme.TextAt(screen, "Sector", "SECTOR",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-220f, -556f), new Vector2(220f, -532f),
                OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 3f);
            _pips = new Image[10];
            for (int i = 0; i < _pips.Length; i++)
                _pips[i] = OMKTheme.Diamond(screen, "Pip" + i, (i - 4.5f) * 44f, 206f, 22f, OMKTheme.Stroke);

            _ticker = BuildSignalTicker(screen, nav);
            BuildMenuCarousel(screen, nav);

            BuildAudioChips(screen);

            OMKTheme.TextAt(screen, "LoopHint", "FIND   ·   APPROACH   ·   REVEAL   ·   CLAIM",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 150f), new Vector2(0f, 182f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.AccentDim, FontStyles.Bold, 4f);

            OMKTheme.TextAt(screen, "Footer", "LOCAL SIMULATION — NAIROBI ANCHOR",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 36f), new Vector2(0f, 72f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextDisabled, FontStyles.Normal, 3f);
        }

        public void OnShown() { _lastPoints = -1; _anim = 0f; Tick(0f); }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _anim += deltaTime;
            _markTicks.localEulerAngles = new Vector3(0f, 0f, _anim * -18f);
            float pulse = 1f + Mathf.Sin(_anim * 2.0f) * 0.03f;
            _mark.localScale = new Vector3(pulse, pulse, 1f);

            // Idle wisp barks.
            if (_wisp != null && _anim >= _barkAt)
            {
                _barkAt = _anim + 14f + (_anim * 997f % 8f);
                string[] barks =
                {
                    "the sector hums.",
                    "spin the wheel, hunter.",
                    "five traces wait out there.",
                    "your callsign: " + PlayerProfile.Callsign,
                    "the wisp remembers every relic.",
                };
                _wisp.Say(barks[(int)(_anim / 14f) % barks.Length]);
            }
            // Wordmark breathes; points pop eases out after a collect.
            float tPulse = 1f + Mathf.Sin(_anim * 1.4f) * 0.012f;
            _title.localScale = new Vector3(tPulse, tPulse, 1f);

            int points = _hunt != null ? _hunt.TotalRewardPoints : 0;
            if (points != _lastPoints)
            {
                if (_lastPoints >= 0 && points > _lastPoints)
                {
                    _pointsPop = _anim;
                    OMKSound.Play(OMKSound.Sfx.Collect, 0.5f);
                }
                _lastPoints = points;
            }
            // Animated count-up toward the real total.
            if (Mathf.RoundToInt(_pointsShown) != points)
            {
                _pointsShown += (points - _pointsShown) * Mathf.Min(1f, deltaTime * 6f);
                if (Mathf.Abs(points - _pointsShown) < 0.5f)
                    _pointsShown = points;
                _points.text = Mathf.RoundToInt(_pointsShown).ToString() + " PTS";
            }
            float pop = 1f + Mathf.Exp(-(_anim - _pointsPop) * 5f) * 0.25f;
            _points.rectTransform.localScale = new Vector3(pop, pop, 1f);

            // Level + XP bar.
            int lvl = 0;
            for (int i = 0; i < Levels.Length; i++)
                if (points >= Levels[i].pts)
                    lvl = i;
            if (lvl != _lastLevel)
            {
                _lastLevel = lvl;
                _level.text = "LVL " + (lvl + 1) + "  ·  " + Levels[lvl].name;
            }
            {
                int floor = Levels[lvl].pts;
                int ceil = lvl + 1 < Levels.Length ? Levels[lvl + 1].pts : floor + 250;
                _xpFill.fillAmount = Mathf.Clamp01((points - floor) / (float)(ceil - floor));
            }

            HuntSession s = _hunt?.Session;
            int collected = s != null ? s.CollectedCount : -1;
            if (collected != _lastCollected)
            {
                _lastCollected = collected;
                int total = s != null ? s.TotalCount : 0;
                _sector.text = total > 0
                    ? "SECTOR " + collected + "/" + total
                    : "SECTOR OFFLINE";
                for (int i = 0; i < _pips.Length; i++)
                {
                    bool shown = i < Mathf.Min(total, _pips.Length);
                    _pips[i].enabled = shown;
                    if (shown)
                        _pips[i].color = i < collected ? OMKTheme.Ok : OMKTheme.Stroke;
                }
                _oracle.SetContent(OMKVoice.Say(OracleScript.Menu(Mathf.Max(0, collected), total, StorylineRegistry.Current)));
            }

            // Nearest uncollected signal — pushed through the ticker.
            HuntObjectView? nearest = Nearest();
            if (nearest.HasValue)
            {
                var sb = new System.Text.StringBuilder(120);
                sb.Append(StorylineRegistry.DisplayName(nearest.Value.Object, StorylineRegistry.Current).ToUpperInvariant());
                if (nearest.Value.Object.Tier != null)
                    sb.Append("<color=#FF7A1A> · </color>").Append(nearest.Value.Object.Tier);
                sb.Append("<color=#FF7A1A> · </color>").Append(nearest.Value.DistanceMeters.ToString("F0"))
                  .Append(" M<color=#FF7A1A> · </color>BRG ")
                  .Append(nearest.Value.BearingDegrees.ToString("000"))
                  .Append("°<color=#FF7A1A> · </color><color=#FF7A1A>TAP TO TRACK</color>");
                _ticker.SetContent(sb.ToString());
            }
            else
            {
                _ticker.SetContent("NO TRACES IN SECTOR<color=#FF7A1A> · </color>MOVE TO ACQUIRE");
            }
        }

        HuntObjectView? Nearest()
        {
            var views = _hunt?.Views;
            if (views == null)
                return null;
            HuntObjectView? best = null;
            double bestDist = double.MaxValue;
            for (int i = 0; i < views.Count; i++)
            {
                HuntObjectView v = views[i];
                if (v.State == DiscoveryState.Collected || v.State == DiscoveryState.Hidden
                    || double.IsNaN(v.DistanceMeters))
                    continue;
                if (v.DistanceMeters < bestDist) { bestDist = v.DistanceMeters; best = v; }
            }
            return best;
        }

        /// <summary>
        /// The nearest-signal readout as a scrolling telemetry ticker —
        /// accent SIGNAL chip on the left, marquee crawl on the right.
        /// Tapping it tracks the nearest object and dives into the hunt.
        /// </summary>
        SignalTicker BuildSignalTicker(RectTransform screen, ScreenNavigator nav)
        {
            RectTransform strip = OMKTheme.Rect(screen, "Ticker", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin + 20f, -676f), new Vector2(-OMKTheme.Margin - 20f, -600f));
            SignalTicker ticker = SignalTicker.Attach(strip, Terminology.T(StorylineRegistry.Current, "signalTicker"));

            var button = strip.gameObject.AddComponent<Button>();
            button.targetGraphic = strip.GetComponent<Image>();
            button.onClick.AddListener(() =>
            {
                HuntObjectView? n = Nearest();
                if (n.HasValue)
                {
                    nav.TrackedObjectId = n.Value.Object.Id;
                    nav.GoTo(CameraHuntScreen.ScreenId);
                }
            });
            UIEntrance.Attach(strip, delay: 0.05f, slide: 40f, direction: new Vector2(0f, -1f));
            return ticker;
        }

        /// <summary>
        /// MUSIC / SFX toggles, bottom corners — the only settings the
        /// Alpha needs. State persists via OMKSound's PlayerPrefs flags.
        /// </summary>
        static void BuildAudioChips(RectTransform screen)
        {
            RectTransform music = OMKTheme.Chip(screen, "MusicChip",
                new Vector2(-120f, -676f), 200f, 52f, OMKTheme.Panel,
                "", OMKTheme.TextPrimary, out TMP_Text musicLabel);
            RectTransform sfx = OMKTheme.Chip(screen, "SfxChip",
                new Vector2(120f, -676f), 200f, 52f, OMKTheme.Panel,
                "", OMKTheme.TextPrimary, out TMP_Text sfxLabel);

            void Refresh()
            {
                musicLabel.text = "MUSIC " + (OMKSound.MusicEnabled ? "ON" : "OFF");
                sfxLabel.text = "SFX " + (OMKSound.SfxEnabled ? "ON" : "OFF");
                musicLabel.color = OMKSound.MusicEnabled ? OMKTheme.Accent : OMKTheme.TextDisabled;
                sfxLabel.color = OMKSound.SfxEnabled ? OMKTheme.Accent : OMKTheme.TextDisabled;
            }

            Image musicImg = music.GetComponent<Image>();
            musicImg.raycastTarget = true;
            var musicBtn = music.gameObject.AddComponent<Button>();
            musicBtn.targetGraphic = musicImg;
            musicBtn.onClick.AddListener(() =>
            {
                OMKSound.MusicEnabled = !OMKSound.MusicEnabled;
                Refresh();
                OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
            });
            Image sfxImg = sfx.GetComponent<Image>();
            sfxImg.raycastTarget = true;
            var sfxBtn = sfx.gameObject.AddComponent<Button>();
            sfxBtn.targetGraphic = sfxImg;
            sfxBtn.onClick.AddListener(() =>
            {
                OMKSound.SfxEnabled = !OMKSound.SfxEnabled;
                Refresh();
                OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
            });
            Refresh();
        }

        /// <summary>
        /// The scroll wheel: six glass cards on a rotating cylinder.
        /// Drag to spin, tap a side card to bring it to focus, tap the
        /// focused card to open its screen.
        /// </summary>
        void BuildMenuCarousel(RectTransform screen, ScreenNavigator nav)
        {
            RectTransform viewport = OMKTheme.Center(screen, "Carousel", 0f, -190f, 720f, 520f);
            var entries = new[]
            {
                new MenuCarousel.Entry { Label = "ENTER HUNT",       Sub = "LIVE CAMERA — CLAIM THE TRACE",   Target = CameraHuntScreen.ScreenId },
                new MenuCarousel.Entry { Label = "CHOOSE YOUR LEGACY", Sub = "EIGHT WORLDS — PICK YOUR STORY",  Target = LegacyScreen.ScreenId },
                new MenuCarousel.Entry { Label = "WORLD DISCOVERY",  Sub = "EVERY TRACE IN YOUR SECTOR",      Target = WorldDiscoveryScreen.ScreenId },
                new MenuCarousel.Entry { Label = "SPIRIT RADAR",       Sub = "ORBIT VIEW — BLIPS LIVE",          Target = HuntRadarScreen.ScreenId },
                new MenuCarousel.Entry { Label = "SQUAD HUNT",       Sub = "PARTY CHANNEL — GROUP RELAY",      Target = PartyScreen.ScreenId },
                new MenuCarousel.Entry { Label = "FIELD GUIDE",      Sub = "PRACTICE RELICS — LEARN THE HUNT", Target = FieldGuideScreen.ScreenId },
                new MenuCarousel.Entry { Label = "INVENTORY",        Sub = "RELICS YOU HAVE TAKEN",            Target = InventoryScreen.ScreenId },
                new MenuCarousel.Entry { Label = "SETTINGS",         Sub = "CALLSIGN · PRIVACY · RIG TUNING",  Target = SettingsScreen.ScreenId },
                new MenuCarousel.Entry { Label = "DIAGNOSTICS",      Sub = "SYSTEM STATUS — FEEDS & FIELDS",   Target = DeviceDiagnosticsScreen.ScreenId },
            };
            MenuCarousel.Attach(viewport, entries, target => nav.GoTo(target), focusOffset: -60f);

            // ORACLE-1 drifts at the bottom of the hub — pure companion.
            // Attached last so it floats above the wheel and fades.
            _wisp = OracleWisp.Attach(screen, new Vector2(-270f, -540f));
        }
    }
}

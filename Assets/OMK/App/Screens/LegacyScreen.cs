using OMK.App.Story;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// CHOOSE YOUR LEGACY — the eight storyline worlds on the shared
    /// glass wheel: country, narrative title, quest count, per-world
    /// accent and motif art, progress chip. Tapping a focused card opens
    /// the expedition brief; the oracle strip speaks in the focused
    /// world's voice.
    /// </summary>
    public sealed class LegacyScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Legacy";

        readonly ScreenNavigator _nav;
        readonly IQuestService _quests;
        readonly MenuCarousel _wheel;
        readonly SignalTicker _oracle;
        static readonly char[] _traditionCut = { '—', ',', ';' };
        int _lastFocus = -1;
        float _refresh;

        public string Id => ScreenId;
        public bool Stackable => true;

        public LegacyScreen(IUIService ui, ScreenNavigator nav, IQuestService quests)
        {
            _nav = nav;
            _quests = quests;

            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "CHOOSE YOUR LEGACY", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            OMKTheme.TextAt(screen, "Sub", "Eight worlds. Countless stories. Your journey begins here.",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -146f), new Vector2(-OMKTheme.Margin, -118f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -208f), new Vector2(-OMKTheme.Margin, -162f)));

            RectTransform viewport = OMKTheme.Rect(screen, "Wheel", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 60f), new Vector2(-OMKTheme.Margin, -228f));
            _wheel = MenuCarousel.Attach(viewport, BuildEntries(), OnPick, focusOffset: -60f);
        }

        public void OnShown() { _lastFocus = -1; Refresh(); }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            // Progress chips refresh slowly; the oracle follows the focus.
            if (_wheel.Focused != _lastFocus)
            {
                _lastFocus = _wheel.Focused;
                Storyline s = StorylineRegistry.All[_lastFocus];
                _oracle.SetContent(OMKVoice.Say(s.Oracle.Intro));
            }
            _refresh += deltaTime;
            if (_refresh >= 1f)
            {
                _refresh = 0f;
                Refresh();
            }
        }

        void OnPick(string storylineId)
        {
            _nav.SelectedStorylineId = storylineId;
            _nav.GoTo(LegacyDetailScreen.ScreenId);
        }

        MenuCarousel.Entry[] BuildEntries()
        {
            var all = StorylineRegistry.All;
            var entries = new MenuCarousel.Entry[all.Length];
            for (int i = 0; i < all.Length; i++)
                entries[i] = MakeEntry(all[i]);
            return entries;
        }

        MenuCarousel.Entry MakeEntry(Storyline s)
        {
            int xp = 0;
            if (s.Quests != null)
                for (int i = 0; i < s.Quests.Length; i++) xp += s.Quests[i].Xp;

            float done = _quests != null ? _quests.Engine.Completion01(s) : 0f;
            bool active = StorylineRegistry.Current.Id == s.Id;

            string chip;
            Color chipBg;
            if (active) { chip = "ACTIVE"; chipBg = OMKTheme.Accent; }
            else if (done >= 1f) { chip = "DONE"; chipBg = OMKTheme.Ok; }
            else { chip = Mathf.RoundToInt(done * 100f) + "%"; chipBg = OMKTheme.PanelSoft; }

            string tradition = s.Tradition;
            int cut = tradition.IndexOfAny(_traditionCut);
            if (cut > 0) tradition = tradition.Substring(0, cut).TrimEnd();

            return new MenuCarousel.Entry
            {
                Label = s.DisplayName,
                Sub = s.Country.ToUpperInvariant() + " — " + s.NarrativeTitle
                    + "\n" + (s.Quests != null ? s.Quests.Length : 0) + " QUESTS · " + xp + " XP · "
                    + tradition.ToUpperInvariant(),
                Chip = chip,
                ChipBg = chipBg,
                Art = StorylineArt.For(s),
                BarTint = s.Accent,
                Target = s.Id,
            };
        }

        void Refresh()
        {
            var all = StorylineRegistry.All;
            for (int i = 0; i < all.Length && i < _wheel.Count; i++)
            {
                var e = MakeEntry(all[i]);
                _wheel.SetEntry(i, e.Label, e.Sub, e.Chip, e.ChipBg, e.Dim);
            }
        }
    }
}

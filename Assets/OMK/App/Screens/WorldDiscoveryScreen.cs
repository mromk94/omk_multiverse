using System.Collections.Generic;
using System.Text;
using OMK.App.Story;
using OMK.Hunt;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// World discovery: every hunt object sorted by distance, rendered
    /// on the shared scroll-wheel — state chip, bearing and relative
    /// heading on each card. Refreshes at 4 Hz; the wheel only rebuilds
    /// when the roster itself changes, live text rides SetEntry.
    /// </summary>
    public sealed class WorldDiscoveryScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Discovery";
        const float RefreshSeconds = 0.25f;
        const int MaxRows = 10;

        readonly IHuntService _hunt;
        readonly ScreenNavigator _nav;
        readonly MenuCarousel _wheel;
        readonly List<HuntObjectView> _sorted = new List<HuntObjectView>(8);
        readonly List<string> _order = new List<string>(8);
        readonly TMP_Text _summary;
        readonly TMP_Text _empty;
        readonly SignalTicker _oracle;
        readonly StringBuilder _sb = new StringBuilder(192);
        float _refresh;

        public string Id => ScreenId;
        public bool Stackable => true;

        public WorldDiscoveryScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt)
        {
            _hunt = hunt;
            _nav = nav;
            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "WORLD DISCOVERY", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _summary = OMKTheme.TextAt(screen, "Summary", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -150f), new Vector2(-OMKTheme.Margin, -118f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Bold, 2f);

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -208f), new Vector2(-OMKTheme.Margin, -162f)));

            _empty = OMKTheme.TextAt(screen, "Empty", "No fix yet — move to acquire traces.",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, -80f),
                OMKTheme.Body, TextAlignmentOptions.Center, OMKTheme.TextSecondary);

            OMKTheme.TextAt(screen, "Hint", "TAP A TRACE TO TRACK IT IN HUNT VIEW",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 8f), new Vector2(0f, 34f),
                OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.TextDisabled, FontStyles.Bold, 3f);

            RectTransform viewport = OMKTheme.Rect(screen, "Wheel", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 48f), new Vector2(-OMKTheme.Margin, -224f));
            _wheel = MenuCarousel.Attach(viewport, new MenuCarousel.Entry[0], OnPick, focusOffset: -60f);
        }

        void OnPick(string objectId)
        {
            if (string.IsNullOrEmpty(objectId))
                return;
            _nav.TrackedObjectId = objectId;
            _nav.GoTo(CameraHuntScreen.ScreenId);
        }

        public void OnShown() { _refresh = 0f; Tick(RefreshSeconds); }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _refresh -= deltaTime;
            if (_refresh > 0f)
                return;
            _refresh = RefreshSeconds;
            Rebuild();
        }

        void Rebuild()
        {
            _sorted.Clear();

            IReadOnlyList<HuntObjectView> views = _hunt?.Views;
            if (views != null)
            {
                for (int i = 0; i < views.Count; i++)
                    _sorted.Add(views[i]);
                _sorted.Sort(CompareDistance);
            }

            int count = Mathf.Min(_sorted.Count, MaxRows);
            int nearby = 0, revealed = 0, collected = 0;
            for (int i = 0; i < _sorted.Count; i++)
                switch (_sorted[i].State)
                {
                    case DiscoveryState.Nearby: nearby++; break;
                    case DiscoveryState.Discoverable: revealed++; break;
                    case DiscoveryState.Collected: collected++; break;
                }

            // Rebuild the wheel only when the roster order changes —
            // otherwise live-update the cards in place.
            bool orderChanged = count != _order.Count;
            for (int i = 0; !orderChanged && i < count; i++)
                if (_sorted[i].Object.Id != _order[i])
                    orderChanged = true;

            if (orderChanged)
            {
                _order.Clear();
                var entries = new MenuCarousel.Entry[count];
                for (int i = 0; i < count; i++)
                {
                    _order.Add(_sorted[i].Object.Id);
                    entries[i] = MakeEntry(_sorted[i]);
                }
                _wheel.SetEntries(entries);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    MenuCarousel.Entry e = MakeEntry(_sorted[i]);
                    _wheel.SetEntry(i, e.Label, e.Sub, e.Chip, e.ChipBg, e.Dim);
                }
            }

            _empty.gameObject.SetActive(count == 0);

            _sb.Length = 0;
            HuntSession s = _hunt?.Session;
            if (s == null)
            {
                _sb.Append("NO ACTIVE SESSION");
            }
            else
            {
                _sb.Append(revealed).Append(" REVEALED   ·   ").Append(nearby).Append(" NEARBY   ·   ")
                    .Append(collected).Append('/').Append(s.TotalCount).Append("   ·   +")
                    .Append(_hunt.TotalRewardPoints).Append(" PTS");
            }
            _summary.text = _sb.ToString();
            _oracle.SetContent(OMKVoice.Say(OracleScript.Discovery(nearby + revealed, StorylineRegistry.Current)));
        }

        MenuCarousel.Entry MakeEntry(HuntObjectView view)
        {
            _sb.Length = 0;
            if (double.IsNaN(view.DistanceMeters))
            {
                _sb.Append("NO FIX — KEEP MOVING");
            }
            else
            {
                _sb.Append(view.DistanceMeters.ToString("F0")).Append(" M   ·   BRG ")
                   .Append(view.BearingDegrees.ToString("000")).Append('°');
                if (view.HeadingKnown)
                {
                    _sb.Append("   ").Append(HeadingArrow(view.RelativeHeadingDegrees)).Append(' ')
                       .Append(Mathf.Abs(view.RelativeHeadingDegrees).ToString("F0")).Append('°');
                }
            }
            if (view.State == DiscoveryState.ClaimPending)
                _sb.Append("   ·   CLAIMING ").Append((view.ClaimProgress01 * 100f).ToString("F0")).Append('%');
            if (view.State == DiscoveryState.Collected)
                _sb.Append("   ·   +").Append(view.Object.RewardPoints).Append(" PTS");

            return new MenuCarousel.Entry
            {
                Label = StorylineRegistry.DisplayName(view.Object, StorylineRegistry.Current).ToUpperInvariant(),
                Sub = _sb.ToString(),
                Chip = OMKTheme.StateLabel(view.State),
                ChipBg = OMKTheme.StateColor(view.State) * 0.9f,
                Dim = view.State == DiscoveryState.Collected,
                Target = view.Object.Id,
            };
        }

        static int CompareDistance(HuntObjectView a, HuntObjectView b)
        {
            // Nearest first; collected sinks; unknowns last.
            int rankA = a.State == DiscoveryState.Collected ? 1 : 0;
            int rankB = b.State == DiscoveryState.Collected ? 1 : 0;
            if (rankA != rankB)
                return rankA - rankB;
            double da = double.IsNaN(a.DistanceMeters) ? double.MaxValue : a.DistanceMeters;
            double db = double.IsNaN(b.DistanceMeters) ? double.MaxValue : b.DistanceMeters;
            return da.CompareTo(db);
        }

        static string HeadingArrow(float rel)
        {
            if (Mathf.Abs(rel) < 10f) return "^";
            return rel > 0f ? ">" : "<";
        }
    }
}

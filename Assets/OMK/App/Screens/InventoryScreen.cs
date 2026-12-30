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
    /// Player inventory: totals card (points + collection progress bar)
    /// up top, and the claimed treasures riding the shared scroll-wheel
    /// below — each card shows name, tier and the points it banked.
    /// Refreshes at 4 Hz; the wheel rebuilds only on roster changes.
    /// </summary>
    public sealed class InventoryScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Inventory";
        const float RefreshSeconds = 0.25f;
        const int MaxRows = 12;

        readonly IHuntService _hunt;
        readonly MenuCarousel _wheel;
        readonly List<string> _order = new List<string>(8);
        readonly TMP_Text _total;
        readonly TMP_Text _summary;
        readonly TMP_Text _empty;
        readonly SignalTicker _oracle;
        readonly Image _progress;
        readonly StringBuilder _sb = new StringBuilder(128);
        float _refresh;

        public string Id => ScreenId;
        public bool Stackable => true;

        public InventoryScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt)
        {
            _hunt = hunt;
            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "INVENTORY", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            // Totals card.
            RectTransform card = OMKTheme.Rect(screen, "Totals", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -336f), new Vector2(-OMKTheme.Margin, -128f));
            var cardImg = card.gameObject.AddComponent<Image>();
            cardImg.sprite = OMKTheme.Box;
            cardImg.type = Image.Type.Sliced;
            cardImg.color = OMKTheme.Panel;
            cardImg.raycastTarget = false;

            OMKTheme.TextAt(card, "PointsCap", "TOTAL POINTS",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -64f), new Vector2(-OMKTheme.S3, -24f),
                OMKTheme.Caption, TextAlignmentOptions.TopLeft, OMKTheme.TextSecondary, FontStyles.Bold, 4f);
            _total = OMKTheme.TextAt(card, "Points", "0",
                new Vector2(0f, 0f), new Vector2(0.62f, 1f),
                new Vector2(OMKTheme.S3, 8f), new Vector2(0f, -56f),
                OMKTheme.Display, TextAlignmentOptions.BottomLeft, OMKTheme.Accent, FontStyles.Bold);
            _summary = OMKTheme.TextAt(card, "Summary", "",
                new Vector2(0.62f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 20f), new Vector2(-OMKTheme.S3, -20f),
                OMKTheme.Body, TextAlignmentOptions.MidlineRight, OMKTheme.TextSecondary);

            // Collection progress bar along the bottom of the totals card.
            RectTransform track = OMKTheme.Rect(card, "Track", new Vector2(0.62f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 24f), new Vector2(-OMKTheme.S3, 34f));
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.color = OMKTheme.Stroke;
            trackImg.raycastTarget = false;
            RectTransform fill = OMKTheme.Rect(track, "Fill", new Vector2(0f, 0f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero);
            _progress = fill.gameObject.AddComponent<Image>();
            _progress.sprite = OMKTheme.Box;
            _progress.type = Image.Type.Filled;
            _progress.fillMethod = Image.FillMethod.Horizontal;
            _progress.fillOrigin = 0;
            _progress.fillAmount = 0f;
            _progress.color = OMKTheme.Ok;
            _progress.raycastTarget = false;

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -392f), new Vector2(-OMKTheme.Margin, -346f)));

            _empty = OMKTheme.TextAt(screen, "Empty", "No treasures yet — get hunting.",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(0f, -60f),
                OMKTheme.Body, TextAlignmentOptions.Center, OMKTheme.TextSecondary);

            RectTransform viewport = OMKTheme.Rect(screen, "Wheel", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 48f), new Vector2(-OMKTheme.Margin, -408f));
            _wheel = MenuCarousel.Attach(viewport, new MenuCarousel.Entry[0], _ => { }, focusOffset: -60f);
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
            // Collected treasures only — roster order is stable, so the
            // wheel rebuilds just when membership changes.
            var collected = new List<HuntObjectView>(MaxRows);
            IReadOnlyList<HuntObjectView> views = _hunt?.Views;
            if (views != null)
            {
                for (int i = 0; i < views.Count && collected.Count < MaxRows; i++)
                    if (views[i].State == DiscoveryState.Collected)
                        collected.Add(views[i]);
            }

            bool orderChanged = collected.Count != _order.Count;
            for (int i = 0; !orderChanged && i < collected.Count; i++)
                if (collected[i].Object.Id != _order[i])
                    orderChanged = true;

            if (orderChanged)
            {
                _order.Clear();
                var entries = new MenuCarousel.Entry[collected.Count];
                for (int i = 0; i < collected.Count; i++)
                {
                    HuntObjectView view = collected[i];
                    _order.Add(view.Object.Id);
                    _sb.Length = 0;
                    if (!string.IsNullOrEmpty(view.Object.Tier))
                        _sb.Append(view.Object.Tier).Append("   ·   ");
                    _sb.Append(view.Object.Lore ?? "Banked in the vault.");
                    entries[i] = new MenuCarousel.Entry
                    {
                        Label = StorylineRegistry.DisplayName(view.Object, StorylineRegistry.Current).ToUpperInvariant(),
                        Sub = _sb.ToString(),
                        Chip = "+" + view.Object.RewardPoints + " PTS",
                        ChipBg = OMKTheme.Ok,
                        Target = view.Object.Id,
                    };
                }
                _wheel.SetEntries(entries);
            }

            int row = collected.Count;
            _empty.gameObject.SetActive(row == 0);
            _total.text = (_hunt != null ? _hunt.TotalRewardPoints : 0).ToString();

            HuntSession s = _hunt?.Session;
            _sb.Length = 0;
            _sb.Append(row).Append(" OF ").Append(s != null ? s.TotalCount : 0).Append("\nCLAIMED");
            _summary.text = _sb.ToString();
            _progress.fillAmount = s != null && s.TotalCount > 0 ? (float)row / s.TotalCount : 0f;
            _oracle.SetContent(OMKVoice.Say(OracleScript.Inventory(row, s != null ? s.TotalCount : 0, StorylineRegistry.Current)));
        }
    }
}

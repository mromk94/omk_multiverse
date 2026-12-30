using System.Text;
using OMK.App.Story;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Expedition brief for one storyline: motif cover, narrative intro,
    /// cultural tradition, the quest wheel (unlock state + live progress),
    /// relic and creature roster, XP rewards, a LORE &amp; SOURCES
    /// learn-more panel, and BEGIN EXPEDITION — which makes this the
    /// active world (persisted via PlayerProfile.StorylineId) without
    /// touching global points, inventory or collected treasures.
    /// </summary>
    public sealed class LegacyDetailScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "LegacyDetail";

        readonly ScreenNavigator _nav;
        readonly IQuestService _quests;
        readonly SignalTicker _oracle;
        readonly MenuCarousel _wheel;
        readonly TMP_Text _title;
        readonly TMP_Text _intro;
        readonly TMP_Text _objective;
        readonly TMP_Text _brief;
        readonly TMP_Text _roster;
        readonly TMP_Text _lore;
        readonly TMP_Text _questsLabel;
        readonly TMP_Text _loreLabel;
        readonly Image _heroArt;
        readonly RectTransform _questPane;
        readonly RectTransform _lorePane;
        readonly StringBuilder _sb = new StringBuilder(512);
        Storyline _story;
        float _refresh;

        public string Id => ScreenId;
        public bool Stackable => true;

        public LegacyDetailScreen(IUIService ui, ScreenNavigator nav, IQuestService quests)
        {
            _nav = nav;
            _quests = quests;

            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "EXPEDITION BRIEF", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -166f), new Vector2(-OMKTheme.Margin, -120f)));

            // ── Hero card: motif cover + title + intro ──────────────
            RectTransform hero = Card(screen, "Hero", -180f, -472f);
            _heroArt = OMKTheme.SpriteImage(hero, "Art", null,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -96f), new Vector2(0f, -16f), Color.white);
            var artFrame = OMKTheme.SpriteImage(hero, "ArtFrame", OMKTheme.Frame,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -96f), new Vector2(0f, -16f), OMKTheme.Stroke);
            artFrame.type = Image.Type.Sliced;

            _title = OMKTheme.TextAt(hero, "Title", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -140f), new Vector2(-OMKTheme.S3, -106f),
                OMKTheme.Heading, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            _intro = OMKTheme.TextAt(hero, "Intro", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -216f), new Vector2(-OMKTheme.S3, -148f),
                OMKTheme.Caption + 1, TextAlignmentOptions.TopLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            _intro.textWrappingMode = TextWrappingModes.Normal;
            _intro.lineSpacing = 6f;
            _objective = OMKTheme.TextAt(hero, "ObjLabel", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3, 16f), new Vector2(-OMKTheme.S3, 44f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 3f);

            // ── Brief card: country · tradition · roster stats ──────
            RectTransform brief = Card(screen, "Brief", -486f, -592f);
            _brief = OMKTheme.TextAt(brief, "Body", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -52f), new Vector2(-OMKTheme.S3, -16f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            _roster = OMKTheme.TextAt(brief, "Roster", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3, 12f), new Vector2(-OMKTheme.S3, 44f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            // ── QUESTS / LORE tabs ──────────────────────────────────
            _questsLabel = BuildTab(screen, "TabQuests", "QUESTS", -614f, -648f, false, () => SetLore(false));
            _loreLabel = BuildTab(screen, "TabLore", "LORE & SOURCES", -614f, -648f, true, () => SetLore(true));

            // Quest wheel.
            _questPane = OMKTheme.Rect(screen, "QuestPane", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 188f), new Vector2(-OMKTheme.Margin, -664f));
            _wheel = MenuCarousel.Attach(_questPane, new MenuCarousel.Entry[0], OnQuestPick, focusOffset: -60f);

            // Lore pane — hidden until toggled.
            _lorePane = OMKTheme.Rect(screen, "LorePane", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 188f), new Vector2(-OMKTheme.Margin, -664f));
            var loreImg = _lorePane.gameObject.AddComponent<Image>();
            loreImg.sprite = OMKTheme.Glass;
            loreImg.type = Image.Type.Sliced;
            loreImg.color = Color.white;
            loreImg.raycastTarget = false;
            _lore = OMKTheme.TextAt(_lorePane, "Text", "",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, OMKTheme.S3), new Vector2(-OMKTheme.S3, -OMKTheme.S3),
                OMKTheme.Caption, TextAlignmentOptions.TopLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            _lore.textWrappingMode = TextWrappingModes.Normal;
            _lore.lineSpacing = 6f;

            // ── BEGIN EXPEDITION ────────────────────────────────────
            var begin = OMKTheme.Button(screen, "Begin", "BEGIN EXPEDITION",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.Margin, 100f), new Vector2(-OMKTheme.Margin, 168f),
                true, out _);
            begin.onClick.AddListener(BeginExpedition);

            SetLore(false);
        }

        public void OnShown()
        {
            _story = StorylineRegistry.Get(_nav.SelectedStorylineId) ?? StorylineRegistry.Current;
            Present();
            _refresh = 0f;
        }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _refresh += deltaTime;
            if (_refresh >= 1f)
            {
                _refresh = 0f;
                RefreshQuests();
            }
        }

        // ── Content ─────────────────────────────────────────────────

        void Present()
        {
            var s = _story;
            _heroArt.sprite = StorylineArt.For(s);
            _title.text = s.DisplayName + "  <color=#8B8B92><size=70%>" + s.Country.ToUpperInvariant() + "</size></color>";
            _intro.text = s.Intro;

            _objective.text = "OBJECTIVE — " + s.NarrativeTitle.ToUpperInvariant();

            int xp = 0;
            if (s.Quests != null) for (int i = 0; i < s.Quests.Length; i++) xp += s.Quests[i].Xp;
            _brief.text = s.Country.ToUpperInvariant() + "   ·   " + (s.Quests != null ? s.Quests.Length : 0)
                + " QUESTS   ·   " + xp + " XP   ·   " + Mathf.RoundToInt(
                    (_quests != null ? _quests.Engine.Completion01(s) : 0f) * 100f) + "% COMPLETE";

            _sb.Length = 0;
            _sb.Append("TRADITION — ").Append(s.Tradition)
               .Append("\nRELICS — ").Append(Join(s.RelicNames, 3))
               .Append("…   CREATURES — ").Append(Join(s.CharacterNames, 3));
            _roster.text = _sb.ToString();

            _sb.Length = 0;
            _sb.Append("<color=#FF7A1A>THE TRADITION</color>\n").Append(s.Tradition)
               .Append("\n\n<color=#FF7A1A>THE FICTION</color>\n").Append(s.Description)
               .Append("\nRelics, creatures and quests are original OMK fiction inspired by — never replicas of — the traditions above.")
               .Append("\n\n<color=#FF7A1a>SOURCES</color>\n").Append(Join(s.Sources, 99))
               .Append("\n\n<color=#FF7A1A>MOTIF</color>\n").Append(s.Motif);
            _lore.text = _sb.ToString();

            _oracle.SetContent(OMKVoice.Say(s.Oracle.QuestHint));
            RefreshQuests();
        }

        void RefreshQuests()
        {
            if (_story == null) return;
            var qs = _story.Quests;
            if (qs == null) return;
            if (_wheel.Count != qs.Length)
            {
                var entries = new MenuCarousel.Entry[qs.Length];
                for (int i = 0; i < qs.Length; i++)
                    entries[i] = QuestEntry(qs[i]);
                _wheel.SetEntries(entries);
                return;
            }
            for (int i = 0; i < qs.Length; i++)
            {
                var e = QuestEntry(qs[i]);
                _wheel.SetEntry(i, e.Label, e.Sub, e.Chip, e.ChipBg, e.Dim);
            }
        }

        MenuCarousel.Entry QuestEntry(StorylineQuest q)
        {
            bool unlocked = _quests == null || _quests.Engine.IsQuestUnlocked(q);
            QuestProgress qp = _quests != null ? _quests.Engine.QuestProgressFor(q) : null;
            bool done = qp != null && qp.Complete;

            _sb.Length = 0;
            _sb.Append(q.Description);
            if (q.Objectives != null && qp != null)
            {
                _sb.Append('\n');
                for (int i = 0; i < q.Objectives.Length && i < qp.Objectives.Length; i++)
                {
                    var o = q.Objectives[i];
                    var op = qp.Objectives[i];
                    _sb.Append(o.Label).Append(" — ").Append((int)op.Count)
                       .Append('/').Append((int)o.Required).Append("   ");
                }
            }

            string chip;
            Color chipBg;
            if (done) { chip = "DONE +" + q.Xp + " XP"; chipBg = OMKTheme.Ok; }
            else if (!unlocked) { chip = "LOCKED"; chipBg = OMKTheme.TextDisabled; }
            else { chip = "+" + q.Xp + " XP"; chipBg = OMKTheme.Info; }

            return new MenuCarousel.Entry
            {
                Label = q.Title.ToUpperInvariant() + "  <color=#8B8B92><size=60%>" + q.Type.ToString().ToUpperInvariant() + "</size></color>",
                Sub = _sb.ToString(),
                Chip = chip,
                ChipBg = chipBg,
                Dim = !unlocked,
                Target = q.Id,
            };
        }

        void OnQuestPick(string questId)
        {
            if (_story == null || _story.Quests == null) return;
            for (int i = 0; i < _story.Quests.Length; i++)
                if (_story.Quests[i].Id == questId)
                {
                    _oracle.SetContent(OMKVoice.Say(_story.Quests[i].Description));
                    return;
                }
        }

        void BeginExpedition()
        {
            if (_story == null) return;
            PlayerProfile.StorylineId = _story.Id;
            OMKSound.Play(OMKSound.Sfx.Collect, 0.7f);
            _nav.GoHome();
        }

        // ── Tabs + cards ────────────────────────────────────────────

        TMP_Text BuildTab(Transform parent, string name, string label, float top, float bottom, bool right, System.Action onTap)
        {
            float minX = right ? 0.52f : 0f, maxX = right ? 1f : 0.48f;
            RectTransform r = OMKTheme.Rect(parent, name, new Vector2(minX, 1f), new Vector2(maxX, 1f),
                new Vector2(minX == 0f ? OMKTheme.Margin : 8f, bottom), new Vector2(minX == 0f ? -8f : -OMKTheme.Margin, top));
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Box;
            img.type = Image.Type.Sliced;
            img.color = OMKTheme.PanelSoft;
            img.raycastTarget = true;
            var txt = OMKTheme.TextAt(r, "Text", label, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextDisabled, FontStyles.Bold, 3f);
            var btn = r.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                onTap();
                OMKSound.Play(OMKSound.Sfx.Click, 0.5f);
            });
            img.name = name + "Img";
            return txt;
        }

        void SetLore(bool lore)
        {
            _lorePane.gameObject.SetActive(lore);
            _questPane.gameObject.SetActive(!lore);
            if (_questsLabel != null)
            {
                _questsLabel.color = lore ? OMKTheme.TextDisabled : OMKTheme.Accent;
                _loreLabel.color = lore ? OMKTheme.Accent : OMKTheme.TextDisabled;
            }
        }

        static RectTransform Card(Transform screen, string name, float top, float bottom)
        {
            RectTransform r = OMKTheme.Rect(screen, name, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, bottom), new Vector2(-OMKTheme.Margin, top));
            var img = r.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Glass;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            var frame = OMKTheme.SpriteImage(r, "Frame", OMKTheme.Frame,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OMKTheme.Stroke);
            frame.type = Image.Type.Sliced;
            return r;
        }

        static string Join(string[] items, int max)
        {
            if (items == null || items.Length == 0) return "";
            var sb = new StringBuilder(96);
            int n = Mathf.Min(items.Length, max);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(items[i]);
            }
            return sb.ToString();
        }

    }
}

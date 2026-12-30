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
    /// Field guide — the local treasure directory and training ground.
    /// A "how to hunt" card teaches the loop in four steps, and the
    /// practice catalogue rides the shared scroll-wheel: focus a relic
    /// and tap to deploy it into the live session ahead of your heading;
    /// once it's out the same tap tracks it straight into the camera
    /// hunt. Refreshes at 4 Hz; card content rides SetEntry.
    /// </summary>
    public sealed class FieldGuideScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "FieldGuide";
        const float RefreshSeconds = 0.25f;

        sealed class Relic
        {
            public string Name;
            public string Tier;
            public string Lore;
            public int Points;
            public float Distance;
            public HuntObject Deployed;   // non-null once dropped this session
        }

        static readonly Relic[] Catalog =
        {
            new Relic { Name = Terminology.T(StorylineRegistry.Current, "trainingSigil"), Tier = "CLASS I",   Points = 5,  Distance = 15f,
                Lore = "A spark the Oracle left for new hunters." },
            new Relic { Name = Terminology.T(StorylineRegistry.Current, "echoCache"),     Tier = "CLASS II",  Points = 10, Distance = 40f,
                Lore = "It answers only footsteps that keep moving." },
            new Relic { Name = Terminology.T(StorylineRegistry.Current, "wispHoard"),     Tier = "CLASS III", Points = 20, Distance = 80f,
                Lore = "Larger than it looks. Claim it slowly." },
            new Relic { Name = Terminology.T(StorylineRegistry.Current, "signalDecoy"),   Tier = "CLASS II",  Points = 10, Distance = 150f,
                Lore = "A far trace to stretch your legs." },
        };

        readonly IHuntService _hunt;
        readonly ISpatialProvider _spatial;
        readonly ScreenNavigator _nav;
        readonly List<Relic> _relics = new List<Relic>(Catalog);
        readonly MenuCarousel _wheel;
        readonly SignalTicker _oracle;
        readonly StringBuilder _sb = new StringBuilder(96);
        float _refresh;

        public string Id => ScreenId;
        public bool Stackable => true;

        public FieldGuideScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt, ISpatialProvider spatial)
        {
            _hunt = hunt;
            _spatial = spatial;
            _nav = nav;

            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "FIELD GUIDE", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -166f), new Vector2(-OMKTheme.Margin, -120f)));

            // ── HOW TO HUNT card ────────────────────────────────────
            RectTransform how = OMKTheme.Rect(screen, "How", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -392f), new Vector2(-OMKTheme.Margin, -180f));
            var howImg = how.gameObject.AddComponent<Image>();
            howImg.sprite = OMKTheme.Box;
            howImg.type = Image.Type.Sliced;
            howImg.color = OMKTheme.Panel;
            howImg.raycastTarget = false;
            OMKTheme.TextAt(how, "Title", "HOW TO HUNT",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            var steps = OMKTheme.TextAt(how, "Steps",
                "1   FOCUS a relic below, tap to RELEASE it ahead of you\n"
                + "2   OPEN CAMERA HUNT and face the bearing\n"
                + "3   CLOSE THE DISTANCE until it turns DISCOVERABLE\n"
                + "4   HOLD CLAIM — the bind counts down, then it's yours",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -196f), new Vector2(-OMKTheme.S3, -50f),
                OMKTheme.Caption + 1, TextAlignmentOptions.TopLeft, OMKTheme.TextPrimary, FontStyles.Normal, 1f);
            steps.textWrappingMode = TextWrappingModes.Normal;

            OMKTheme.TextAt(screen, "Section", "PRACTICE RELICS — FOCUS, THEN TAP TO RELEASE",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -436f), new Vector2(-OMKTheme.Margin, -406f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 3f);

            RectTransform viewport = OMKTheme.Rect(screen, "Wheel", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 172f), new Vector2(-OMKTheme.Margin, -452f));
            _wheel = MenuCarousel.Attach(viewport, BuildEntries(), OnPick, focusOffset: -60f);

            OMKTheme.TextAt(screen, "Note",
                "Released relics live in this session only — a fresh app\nstart clears them, so you can always release again.",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.Margin, 60f), new Vector2(-OMKTheme.Margin, 140f),
                OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.TextDisabled, FontStyles.Normal, 1f)
                .textWrappingMode = TextWrappingModes.Normal;
        }

        MenuCarousel.Entry[] BuildEntries()
        {
            var entries = new MenuCarousel.Entry[_relics.Count];
            for (int i = 0; i < _relics.Count; i++)
                entries[i] = MakeEntry(i);
            return entries;
        }

        MenuCarousel.Entry MakeEntry(int i)
        {
            Relic e = _relics[i];
            HuntObjectView? view = FindView(e.Deployed);
            // Session restarted / object gone → reset to deployable. Views
            // lag one engine tick after deploy, so verify against the roster.
            if (e.Deployed != null && !view.HasValue && !ObjectLive(e.Deployed))
                e.Deployed = null;
            DiscoveryState state = view.HasValue ? view.Value.State : DiscoveryState.Hidden;

            var entry = new MenuCarousel.Entry { Target = i.ToString() };
            entry.Label = e.Name.ToUpperInvariant();

            if (e.Deployed == null)
            {
                entry.Sub = e.Tier + "   ·   DROPS " + e.Distance.ToString("F0")
                    + " M AHEAD   ·   +" + e.Points + " PTS\n" + e.Lore;
                entry.Chip = Terminology.T(StorylineRegistry.Current, "deploy");
                entry.ChipBg = OMKTheme.Accent;
            }
            else if (state == DiscoveryState.Collected)
            {
                entry.Sub = e.Tier + "   ·   TAKEN   ·   +" + e.Points + " PTS BANKED";
                entry.Chip = Terminology.T(StorylineRegistry.Current, "collected");
                entry.ChipBg = OMKTheme.Ok;
                entry.Dim = true;
            }
            else
            {
                _sb.Length = 0;
                _sb.Append(e.Tier).Append("   ·   ")
                   .Append(e.Distance.ToString("F0")).Append(" M OUT   ·   LIVE   ·   TAP TO TRACK");
                if (view.HasValue && !double.IsNaN(view.Value.DistanceMeters))
                {
                    _sb.Length = 0;
                    _sb.Append(view.Value.DistanceMeters.ToString("F0")).Append(" M   ·   BRG ")
                       .Append(view.Value.BearingDegrees.ToString("000")).Append("°   ·   TAP TO TRACK");
                }
                entry.Sub = _sb.ToString();
                entry.Chip = Terminology.T(StorylineRegistry.Current, "deployed");
                entry.ChipBg = OMKTheme.Info;
            }
            return entry;
        }

        void OnPick(string target)
        {
            int i;
            if (!int.TryParse(target, out i) || i < 0 || i >= _relics.Count)
                return;
            Relic e = _relics[i];
            if (e.Deployed != null)
            {
                _nav.TrackedObjectId = e.Deployed.Id;
                _nav.GoTo(CameraHuntScreen.ScreenId);
            }
            else
            {
                Deploy(e);
            }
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
            int deployed = 0;
            for (int i = 0; i < _relics.Count; i++)
            {
                if (_relics[i].Deployed != null)
                    deployed++;
                MenuCarousel.Entry e = MakeEntry(i);
                _wheel.SetEntry(i, e.Label, e.Sub, e.Chip, e.ChipBg, e.Dim);
            }

            _oracle.SetContent(OMKVoice.Say(deployed > 0
                ? "Your relic is out there. The compass knows the way."
                : "Every hunter starts with one drop. Deploy yours."));
        }

        HuntObjectView? FindView(HuntObject obj)
        {
            if (obj == null)
                return null;
            IReadOnlyList<HuntObjectView> views = _hunt?.Views;
            if (views == null)
                return null;
            for (int i = 0; i < views.Count; i++)
                if (views[i].Object.Id == obj.Id)
                    return views[i];
            return null;
        }

        bool ObjectLive(HuntObject obj)
        {
            IReadOnlyList<HuntObject> objects = _hunt?.Objects;
            if (objects == null)
                return false;
            for (int i = 0; i < objects.Count; i++)
                if (objects[i].Id == obj.Id)
                    return true;
            return false;
        }

        void Deploy(Relic e)
        {
            if (e.Deployed != null || _hunt == null)
                return;
            SpatialSnapshot snap = _spatial != null ? _spatial.Snapshot : default;
            double bearing = snap.HeadingValid ? snap.HeadingTrueDegrees : 0.0;
            e.Deployed = _hunt.DeployObject(e.Name, e.Points, e.Tier, e.Lore, bearing, e.Distance);
            if (e.Deployed != null)
            {
                _nav.TrackedObjectId = e.Deployed.Id;
                OMKSound.Play(OMKSound.Sfx.Reveal, 0.7f);
                _oracle.SetContent(OMKVoice.Say(e.Name + " is live — " +
                    e.Distance.ToString("F0") + " m out. Track it in Camera Hunt."));
            }
            else
            {
                OMKSound.Play(OMKSound.Sfx.Error, 0.8f);
                _oracle.SetContent(OMKVoice.Say("The drop failed — the hunt session isn't live."));
            }
            Rebuild();
        }
    }
}

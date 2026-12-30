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
    /// Squad hunt: a simulated nearby-hunters panel for Alpha 0.1,
    /// presented as two channels —
    ///   LOCAL MESH: hunters discovered on the same WiFi network; a SCAN
    ///   sweep "finds" the deterministic squadmates drifting around the
    ///   sector with live ping jitter and a rotating activity feed.
    ///   CLOUD RELAY: cross-region squads — greyed, COMING SOON; the
    ///   shape the real backend fills later.
    /// No real networking yet — this is the UI + data shape the future
    /// presence service will fill. Refreshes at 4 Hz; rows from the pool.
    /// </summary>
    public sealed class PartyScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Party";
        const float RefreshSeconds = 0.25f;
        const float ScanSeconds = 1.6f;

        sealed class Member
        {
            public string Name;
            public string Call;
            public bool Online;
            public float Bearing;
            public float Distance;      // meters, drifts slowly
            public float PingBase;      // ms
            public string Status;
            public string Action;
            public float ActionAt;      // session-time of last action
            public bool Friend;         // added to friends
            public bool Invited;        // squad invite sent
        }

        sealed class Row
        {
            public RectTransform Rect;
            public Member Member;
            public TMP_Text Name;
            public TMP_Text Meta;
            public TMP_Text Ping;
            public TMP_Text Status;
            public Image StatusImg;
            public Image FriendImg;
            public TMP_Text FriendLabel;
            public Image InviteImg;
            public TMP_Text InviteLabel;
        }

        readonly IHuntService _hunt;
        readonly ISpatialProvider _spatial;
        readonly List<Member> _members = new List<Member>();
        readonly Dictionary<RectTransform, Row> _rows = new Dictionary<RectTransform, Row>();
        readonly UIObjectPool _pool;
        readonly TMP_Text _summary;
        readonly SignalTicker _oracle;
        readonly TMP_Text _localStatus;
        readonly TMP_Text _scanLabel;
        readonly TMP_Text _hint;
        readonly StringBuilder _sb = new StringBuilder(160);
        float _refresh;
        float _clock;
        float _scanning;
        bool _scanned;

        public string Id => ScreenId;
        public bool Stackable => true;

        public PartyScreen(IUIService ui, ScreenNavigator nav, IHuntService hunt, ISpatialProvider spatial)
        {
            _hunt = hunt;
            _spatial = spatial;
            SeedSquad();

            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "SQUAD HUNT", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _summary = OMKTheme.TextAt(screen, "Summary", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -158f), new Vector2(-OMKTheme.Margin, -118f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Bold, 2f);

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -208f), new Vector2(-OMKTheme.Margin, -162f)));

            // ── LOCAL MESH card — same-WiFi discovery ──────────────
            RectTransform local = OMKTheme.Rect(screen, "Local", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -340f), new Vector2(-OMKTheme.Margin, -222f));
            var localImg = local.gameObject.AddComponent<Image>();
            localImg.sprite = OMKTheme.Glass;
            localImg.type = Image.Type.Sliced;
            localImg.color = Color.white;
            localImg.raycastTarget = false;
            var localFrame = OMKTheme.SpriteImage(local, "Frame", OMKTheme.Frame,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OMKTheme.Stroke);
            localFrame.type = Image.Type.Sliced;

            OMKTheme.HBar(local, "Bar", -326f, 0f, 6f, 80f, OMKTheme.Ok);
            OMKTheme.TextAt(local, "Title", "LOCAL MESH",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -46f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Label, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 3f);
            _localStatus = OMKTheme.TextAt(local, "Status", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -80f), new Vector2(-OMKTheme.S3, -50f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Ok, FontStyles.Normal, 1f);
            OMKTheme.TextAt(local, "Sub", "hunters sharing this WiFi   ·   you: " + PlayerProfile.Callsign,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -110f), new Vector2(-OMKTheme.S3, -84f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            // SCAN chip — triggers the sweep.
            RectTransform scanChip = OMKTheme.Rect(local, "Scan", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-158f, -24f), new Vector2(-OMKTheme.S2, 24f));
            var scanImg = scanChip.gameObject.AddComponent<Image>();
            scanImg.sprite = OMKTheme.Box;
            scanImg.type = Image.Type.Sliced;
            scanImg.color = OMKTheme.Ok;
            scanImg.raycastTarget = true;
            _scanLabel = OMKTheme.TextAt(scanChip, "Text", "SCAN", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Bg, FontStyles.Bold, 3f);
            var scanBtn = scanChip.gameObject.AddComponent<Button>();
            scanBtn.targetGraphic = scanImg;
            scanBtn.onClick.AddListener(() =>
            {
                _scanning = ScanSeconds;
                OMKSound.Play(OMKSound.Sfx.NavForward, 0.7f);
            });

            // ── Member list ─────────────────────────────────────────
            RectTransform listRoot = OMKTheme.Rect(screen, "List", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 300f), new Vector2(-OMKTheme.Margin, -352f));
            _pool = new UIObjectPool(listRoot, 3, () =>
            {
                Row r = BuildRow();
                _rows[r.Rect] = r;
                return r.Rect;
            });
            _hint = OMKTheme.TextAt(screen, "Hint", "",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 860f), new Vector2(-OMKTheme.Margin, -352f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            // ── CLOUD RELAY card — coming soon (sits right under the
            // 3-row member list, not pinned to the screen bottom) ────
            RectTransform cloud = OMKTheme.Rect(screen, "Cloud", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -916f), new Vector2(-OMKTheme.Margin, -716f));
            var cloudImg = cloud.gameObject.AddComponent<Image>();
            cloudImg.sprite = OMKTheme.Box;
            cloudImg.type = Image.Type.Sliced;
            cloudImg.color = OMKTheme.Panel;
            cloudImg.raycastTarget = false;
            OMKTheme.HBar(cloud, "Bar", -326f, 0f, 6f, 150f, OMKTheme.Info);

            OMKTheme.TextAt(cloud, "Title", "CLOUD RELAY",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -50f), new Vector2(-OMKTheme.S3, -16f),
                OMKTheme.Label, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 3f);
            var body = OMKTheme.TextAt(cloud, "Body",
                "Cross-region squads, friends lists and group hunts.\n"
                + "Cloud presence arrives with the OMK backend — the\n"
                + "local mesh above is the same UI, same data shape.",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -160f), new Vector2(-OMKTheme.S3, -56f),
                OMKTheme.Caption, TextAlignmentOptions.TopLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            body.textWrappingMode = TextWrappingModes.Normal;

            RectTransform soon = OMKTheme.Rect(cloud, "Soon", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-196f, -50f), new Vector2(-OMKTheme.S2, -16f));
            var soonImg = soon.gameObject.AddComponent<Image>();
            soonImg.sprite = OMKTheme.Box;
            soonImg.type = Image.Type.Sliced;
            soonImg.color = OMKTheme.Info * 0.6f;
            soonImg.raycastTarget = false;
            OMKTheme.TextAt(soon, "Text", "COMING SOON", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Bg, FontStyles.Bold, 2f);
        }

        public void OnShown() { _refresh = 0f; Tick(RefreshSeconds); }
        public void OnHidden() { _pool.ReleaseAll(); }

        public void Tick(float deltaTime)
        {
            _clock += deltaTime;
            if (_scanning > 0f)
            {
                _scanning -= deltaTime;
                if (_scanning <= 0f)
                {
                    _scanned = true;
                    OMKSound.Play(OMKSound.Sfx.RadarBlip, 0.9f);
                }
            }
            _refresh -= deltaTime;
            if (_refresh > 0f)
                return;
            _refresh = RefreshSeconds;
            Rebuild();
        }

        void Rebuild()
        {
            _pool.ReleaseAll();
            _hint.enabled = !_scanned;

            if (_scanning > 0f)
            {
                _localStatus.text = "SCANNING LOCAL MESH…";
                _scanLabel.text = "…";
                _summary.text = "LOCAL MESH — SWEEPING WIFI";
                _oracle.SetContent(OMKVoice.Say("Listening for hunters on your network…"));
                _hint.text = "";
                return;
            }

            if (!_scanned)
            {
                _localStatus.text = PlayerProfile.MeshHidden
                    ? "SCAN THIS WIFI   ·   YOU'RE HIDDEN"
                    : "SCAN THIS WIFI";
                _scanLabel.text = "SCAN";
                _summary.text = "LOCAL MESH — NO SWEEP YET";
                _oracle.SetContent(OMKVoice.Say(PlayerProfile.MeshHidden
                    ? "You're a ghost — others can't see you, but you can still scan."
                    : "Hunters on your WiFi are invisible until you scan."));
                _hint.text = "Press SCAN — nearby hunters on this\nWiFi appear here.";
                return;
            }

            int online = 0;
            float pingSum = 0f;
            for (int i = 0; i < _members.Count; i++)
            {
                Member m = _members[i];
                Simulate(m);
                if (m.Online)
                {
                    online++;
                    pingSum += CurrentPing(m);
                }

                RectTransform r = _pool.Get();
                r.anchoredPosition = new Vector2(0f, -(i * 116f));
                FillRow(_rows[r], m);
            }

            int avg = online > 0 ? Mathf.RoundToInt(pingSum / online) : 0;
            _sb.Length = 0;
            _sb.Append(online).Append(" ONLINE   ·   AVG PING ").Append(avg).Append(" ms");
            _summary.text = _sb.ToString();
            _localStatus.text = _members.Count + " HUNTERS FOUND   ·   192.168.1.x"
                + (PlayerProfile.MeshHidden ? "   ·   YOU'RE HIDDEN" : "");
            _scanLabel.text = "RESCAN";
            _oracle.SetContent(OMKVoice.Say(online > 0
                ? "Squad channel live. Shared pings make the sector smaller."
                : "No hunters in range — the squad channel sleeps."));
            _hint.text = "";
        }

        // ── Simulation ──────────────────────────────────────────────

        void SeedSquad()
        {
            _members.Add(new Member { Name = "AMARA",  Call = "AMR-04", Online = true,  Bearing = 40f,  Distance = 34f, PingBase = 62f,  Status = "HUNTING" });
            _members.Add(new Member { Name = "JABALI", Call = "JBL-11", Online = true,  Bearing = 205f, Distance = 87f, PingBase = 118f, Status = "TRACKING" });
            _members.Add(new Member { Name = "KOFI",   Call = "KFI-02", Online = false, Bearing = 310f, Distance = 142f, PingBase = 0f,   Status = "OFFLINE" });
        }

        void Simulate(Member m)
        {
            if (!m.Online)
            {
                // Occasionally a member comes back online — feels alive.
                if (Mathf.PerlinNoise(_clock * 0.01f, m.Bearing) > 0.82f)
                {
                    m.Online = true;
                    m.Status = "ONLINE";
                    m.PingBase = 90f;
                    m.Action = "rejoined the hunt";
                    m.ActionAt = _clock;
                }
                return;
            }

            // Distance drifts ±4 m around base; ping jitters around base.
            m.Distance += Mathf.Sin(_clock * 0.11f + m.Bearing) * 0.4f;
            m.Distance = Mathf.Clamp(m.Distance, 18f, 160f);

            // Status rotates lazily.
            if (Mathf.PerlinNoise(_clock * 0.05f, m.Bearing * 3f) > 0.72f)
                m.Status = Mathf.PerlinNoise(_clock * 0.2f, m.Bearing) > 0.5f ? "HUNTING" : "TRACKING";

            // Every ~25-40 s a member "pings" a real treasure name.
            if (_clock - m.ActionAt > 30f && Mathf.PerlinNoise(_clock * 0.3f, m.Bearing * 7f) > 0.985f)
            {
                IReadOnlyList<HuntObjectView> views = _hunt?.Views;
                if (views != null && views.Count > 0)
                {
                    int pick = (int)(_clock + m.Bearing) % views.Count;
                    m.Action = "pinged " + StorylineRegistry.DisplayName(views[pick].Object, StorylineRegistry.Current);
                    m.ActionAt = _clock;
                    m.Status = "PINGED";
                }
            }
        }

        float CurrentPing(Member m)
        {
            return m.PingBase + Mathf.PerlinNoise(_clock * 0.8f, m.Bearing) * 60f;
        }

        // ── Rows ────────────────────────────────────────────────────

        void FillRow(Row row, Member m)
        {
            row.Member = m;
            row.Name.text = m.Name + "   " + m.Call;
            row.Name.color = m.Online ? OMKTheme.TextPrimary : OMKTheme.TextDisabled;

            _sb.Length = 0;
            if (m.Online)
            {
                _sb.Append(m.Distance.ToString("F0")).Append(" m   ·   ")
                   .Append(m.Bearing.ToString("000")).Append('°');
                if (m.ActionAt > 0f && _clock - m.ActionAt < 12f)
                    _sb.Append('\n').Append(">> ").Append(m.Action);
                row.Meta.text = _sb.ToString();
                row.Ping.text = CurrentPing(m).ToString("F0") + " ms";
                row.Ping.color = CurrentPing(m) < 100f ? OMKTheme.Ok : OMKTheme.Accent;
            }
            else
            {
                row.Meta.text = "last seen " + m.Distance.ToString("F0") + " m";
                row.Ping.text = "";
            }

            row.Status.text = m.Status;
            row.StatusImg.color = m.Online
                ? (m.Status == "PINGED" ? OMKTheme.Info : OMKTheme.Ok) * 0.8f
                : OMKTheme.TextDisabled;
            row.Status.color = OMKTheme.TextPrimary;

            // Action chips — friend + squad invite (simulated locally).
            row.FriendLabel.text = m.Friend ? "FRIEND ✓" : "+ FRIEND";
            row.FriendImg.color = m.Friend ? OMKTheme.Ok * 0.85f : OMKTheme.PanelSoft;
            row.FriendLabel.color = m.Friend ? OMKTheme.Bg : OMKTheme.TextSecondary;
            row.InviteLabel.text = m.Invited ? "INVITED" : "INVITE";
            row.InviteImg.color = m.Invited ? OMKTheme.Info * 0.85f : OMKTheme.PanelSoft;
            row.InviteLabel.color = m.Invited ? OMKTheme.Bg : OMKTheme.TextSecondary;
            float dim = m.Online ? 1f : 0.35f;
            row.FriendLabel.color *= dim;
            row.InviteLabel.color *= dim;
        }

        void OnFriend(Row row)
        {
            Member m = row.Member;
            if (m == null || !m.Online)
                return;
            m.Friend = !m.Friend;
            m.Action = m.Friend ? "added you as a friend" : "friend removed";
            m.ActionAt = _clock;
            OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
            _oracle.SetContent(OMKVoice.Say(m.Friend
                ? m.Name + " rides with you now — friends list keeps them close."
                : m.Name + " dropped from your friends."));
            Rebuild();
        }

        void OnInvite(Row row)
        {
            Member m = row.Member;
            if (m == null || !m.Online)
                return;
            m.Invited = !m.Invited;
            if (m.Invited)
            {
                m.Action = "squad invite sent";
                m.ActionAt = _clock;
                _oracle.SetContent(OMKVoice.Say("Invite out — " + m.Name + " can hunt alongside you."));
            }
            OMKSound.Play(m.Invited ? OMKSound.Sfx.NavForward : OMKSound.Sfx.Click, 0.7f);
            Rebuild();
        }

        Row BuildRow()
        {
            var go = new GameObject("SquadRow", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(0f, 104f);
            rect.anchoredPosition = Vector2.zero;

            var bg = go.AddComponent<Image>();
            bg.sprite = OMKTheme.Box;
            bg.type = Image.Type.Sliced;
            bg.color = OMKTheme.PanelSoft;
            bg.raycastTarget = false;

            var row = new Row { Rect = rect };
            row.Name = OMKTheme.TextAt(rect, "Name", "",
                new Vector2(0f, 0.6f), new Vector2(0.6f, 1f),
                new Vector2(OMKTheme.S3, 4f), new Vector2(-8f, -6f),
                OMKTheme.Body, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 1f);
            row.Ping = OMKTheme.TextAt(rect, "Ping", "",
                new Vector2(0.6f, 0.6f), new Vector2(0.85f, 1f),
                new Vector2(0f, 4f), new Vector2(-8f, -6f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineRight, OMKTheme.Ok, FontStyles.Bold, 1f);
            row.Meta = OMKTheme.TextAt(rect, "Meta", "",
                new Vector2(0f, 0f), new Vector2(0.58f, 0.6f),
                new Vector2(OMKTheme.S3, 4f), new Vector2(-8f, -2f),
                OMKTheme.Caption, TextAlignmentOptions.TopLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            row.Meta.textWrappingMode = TextWrappingModes.Normal;

            RectTransform chip = OMKTheme.Rect(rect, "Chip", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-150f, 2f), new Vector2(-OMKTheme.S3, 32f));
            var chipImg = chip.gameObject.AddComponent<Image>();
            chipImg.sprite = OMKTheme.Box;
            chipImg.type = Image.Type.Sliced;
            chipImg.color = OMKTheme.TextDisabled;
            chipImg.raycastTarget = false;
            row.StatusImg = chipImg;
            row.Status = OMKTheme.TextAt(chip, "Text", "", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 2f);

            // FRIEND + INVITE chips, bottom-right.
            RectTransform fr = OMKTheme.Rect(rect, "Friend", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-226f, -46f), new Vector2(-118f, -16f));
            row.FriendImg = fr.gameObject.AddComponent<Image>();
            row.FriendImg.sprite = OMKTheme.Box;
            row.FriendImg.type = Image.Type.Sliced;
            row.FriendImg.color = OMKTheme.PanelSoft;
            row.FriendImg.raycastTarget = true;
            row.FriendLabel = OMKTheme.TextAt(fr, "Text", "", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 1f);
            var frBtn = fr.gameObject.AddComponent<Button>();
            frBtn.targetGraphic = row.FriendImg;
            frBtn.onClick.AddListener(() => OnFriend(row));

            RectTransform iv = OMKTheme.Rect(rect, "Invite", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-108f, -46f), new Vector2(-OMKTheme.S3, -16f));
            row.InviteImg = iv.gameObject.AddComponent<Image>();
            row.InviteImg.sprite = OMKTheme.Box;
            row.InviteImg.type = Image.Type.Sliced;
            row.InviteImg.color = OMKTheme.PanelSoft;
            row.InviteImg.raycastTarget = true;
            row.InviteLabel = OMKTheme.TextAt(iv, "Text", "", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Bold, 1f);
            var ivBtn = iv.gameObject.AddComponent<Button>();
            ivBtn.targetGraphic = row.InviteImg;
            ivBtn.onClick.AddListener(() => OnInvite(row));
            return row;
        }
    }
}

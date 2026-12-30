using System.Collections.Generic;
using OMK.App.Story;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Settings: callsign, local-mesh privacy, display brightness and
    /// audio toggles. Everything persists through <see cref="PlayerProfile"/>
    /// and OMKSound's own flags. Future backend settings plug in under
    /// the SOON card — the layout already makes room.
    /// </summary>
    public sealed class SettingsScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Settings";

        readonly SignalTicker _oracle;
        readonly TMP_InputField _callsign;
        readonly TMP_Text _privacyLabel;
        readonly Image _privacyImg;
        readonly TMP_Text _brightLabel;
        readonly Image _brightFill;
        readonly TMP_Text _musicLabel;
        readonly TMP_Text _sfxLabel;
        readonly List<(TMP_Text label, Image img, System.Func<bool> get)> _hudChips
            = new List<(TMP_Text, Image, System.Func<bool>)>();
        TMP_Text _opacityLabel;
        TMP_Text _fxLabel;
        TMP_Text _worldLabel;

        public string Id => ScreenId;
        public bool Stackable => true;

        public SettingsScreen(IUIService ui, ScreenNavigator nav)
        {
            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "SETTINGS", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _oracle = OMKTheme.OracleStrip(OMKTheme.Rect(screen, "OracleR",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, -166f), new Vector2(-OMKTheme.Margin, -120f)));
            _oracle.SetContent(OMKVoice.Say("Tune the rig. The sector waits for no one."));

            // ── CALLSIGN ────────────────────────────────────────────
            RectTransform idCard = Card(screen, "IdCard", -180f, -296f);
            OMKTheme.TextAt(idCard, "Cap", "CALLSIGN",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            OMKTheme.TextAt(idCard, "Hint", "how other hunters see you on the mesh",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -104f), new Vector2(-OMKTheme.S3, -78f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            _callsign = BuildInput(idCard, PlayerProfile.Callsign);
            _callsign.onEndEdit.AddListener(v => PlayerProfile.Callsign = v);

            // ── PRIVACY ─────────────────────────────────────────────
            RectTransform prCard = Card(screen, "PrCard", -310f, -426f);
            OMKTheme.TextAt(prCard, "Cap", "LOCAL MESH VISIBILITY",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            OMKTheme.TextAt(prCard, "Hint", "hidden hunters don't appear in other scans",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -104f), new Vector2(-OMKTheme.S3, -78f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            RectTransform prChip = OMKTheme.Rect(prCard, "Toggle", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-176f, -24f), new Vector2(-OMKTheme.S2, 24f));
            _privacyImg = prChip.gameObject.AddComponent<Image>();
            _privacyImg.sprite = OMKTheme.Box;
            _privacyImg.type = Image.Type.Sliced;
            _privacyImg.raycastTarget = true;
            _privacyLabel = OMKTheme.TextAt(prChip, "Text", "", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Bg, FontStyles.Bold, 3f);
            var prBtn = prChip.gameObject.AddComponent<Button>();
            prBtn.targetGraphic = _privacyImg;
            prBtn.onClick.AddListener(() =>
            {
                PlayerProfile.MeshHidden = !PlayerProfile.MeshHidden;
                RefreshPrivacy();
                OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
                _oracle.SetContent(OMKVoice.Say(PlayerProfile.MeshHidden
                    ? "Ghost mode — the mesh can't see you now."
                    : "Back on the grid. Hunters will find you."));
            });
            RefreshPrivacy();

            // ── DISPLAY ─────────────────────────────────────────────
            RectTransform dCard = Card(screen, "DCard", -440f, -556f);
            OMKTheme.TextAt(dCard, "Cap", "BRIGHTNESS",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            RectTransform track = OMKTheme.Rect(dCard, "Track", new Vector2(0f, 0f), new Vector2(0.62f, 0f),
                new Vector2(OMKTheme.S3 + 10f, 28f), new Vector2(-8f, 40f));
            var trackImg = track.gameObject.AddComponent<Image>();
            trackImg.color = OMKTheme.Stroke;
            trackImg.raycastTarget = false;
            RectTransform fill = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            _brightFill = fill.gameObject.AddComponent<Image>();
            _brightFill.sprite = OMKTheme.Box;
            _brightFill.type = Image.Type.Filled;
            _brightFill.fillMethod = Image.FillMethod.Horizontal;
            _brightFill.fillAmount = PlayerProfile.Brightness;
            _brightFill.color = OMKTheme.Accent;
            _brightFill.raycastTarget = false;
            _brightLabel = OMKTheme.TextAt(dCard, "Val", "",
                new Vector2(0f, 0.5f), new Vector2(0.6f, 0.5f),
                new Vector2(OMKTheme.S3 + 10f, -18f), new Vector2(-8f, -2f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            BuildStepper(dCard, -1f, () => StepBrightness(-0.1f));
            BuildStepper(dCard, +1f, () => StepBrightness(+0.1f));
            RefreshBrightness();

            // ── AUDIO ───────────────────────────────────────────────
            RectTransform aCard = Card(screen, "ACard", -570f, -686f);
            OMKTheme.TextAt(aCard, "Cap", "AUDIO",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            _musicLabel = BuildToggle(aCard, "MUSIC", -244f, -134f, () =>
            {
                OMKSound.MusicEnabled = !OMKSound.MusicEnabled;
                RefreshAudio();
            });
            _sfxLabel = BuildToggle(aCard, "SFX", -122f, -OMKTheme.S2, () =>
            {
                OMKSound.SfxEnabled = !OMKSound.SfxEnabled;
                RefreshAudio();
            });
            RefreshAudio();

            // ── HUNT HUD ────────────────────────────────────────────
            RectTransform hCard = Card(screen, "HCard", -700f, -924f);
            OMKTheme.TextAt(hCard, "Cap", "HUNT HUD",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            OMKTheme.TextAt(hCard, "Hint", "personalise the camera overlay",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -104f), new Vector2(-OMKTheme.S3, -78f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            HudChip(hCard, "ARROWS",   0, 0, () => PlayerProfile.HudArrows,   v => PlayerProfile.HudArrows = v);
            HudChip(hCard, "DISTANCE", 1, 0, () => PlayerProfile.HudDistance, v => PlayerProfile.HudDistance = v);
            HudChip(hCard, "SCANNER",  2, 0, () => PlayerProfile.HudScanner,  v => PlayerProfile.HudScanner = v);
            HudChip(hCard, "GRID",     0, 1, () => PlayerProfile.HudGrid,     v => PlayerProfile.HudGrid = v);
            HudChip(hCard, "TICKER",   1, 1, () => PlayerProfile.HudOracle,   v => PlayerProfile.HudOracle = v);
            HudSteppers(hCard);
            RefreshHud();

            // ── SOON ────────────────────────────────────────────────
            RectTransform soon = Card(screen, "Soon", -938f, -1078f);
            var body = OMKTheme.TextAt(soon, "Body",
                "MORE ON THE WAY\n"
                + "Cloud account & sync · push alerts · language\n"
                + "haptics strength · offline sector packs",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -120f), new Vector2(-OMKTheme.S3, -16f),
                OMKTheme.Caption, TextAlignmentOptions.TopLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            body.textWrappingMode = TextWrappingModes.Normal;
            OMKTheme.TextAt(soon, "Chip", "COMING SOON",
                new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-196f, -52f), new Vector2(-OMKTheme.S2, -18f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Info, FontStyles.Bold, 2f);

            // ── STORYLINE WORLD ───────────────────────────────────
            RectTransform wCard = Card(screen, "WCard", -1094f, -1210f);
            OMKTheme.TextAt(wCard, "Cap", "STORYLINE WORLD",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -44f), new Vector2(-OMKTheme.S3, -14f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.Accent, FontStyles.Bold, 4f);
            OMKTheme.TextAt(wCard, "Hint", "the narrator's voice and relic names",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 10f, -104f), new Vector2(-OMKTheme.S3, -78f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
            _worldLabel = OMKTheme.TextAt(wCard, "World", "",
                new Vector2(0f, 0f), new Vector2(0.68f, 0f),
                new Vector2(OMKTheme.S3 + 10f, 14f), new Vector2(-8f, 44f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 1f);
            WorldStepper(wCard, -1);
            WorldStepper(wCard, +1);
            RefreshWorld();
        }

        public void OnShown()
        {
            _callsign.SetTextWithoutNotify(PlayerProfile.Callsign);
            RefreshPrivacy();
            RefreshBrightness();
            RefreshAudio();
            RefreshHud();
            RefreshWorld();
        }
        public void OnHidden() { }
        public void Tick(float deltaTime) { }

        // ── Builders ────────────────────────────────────────────────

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

        TMP_InputField BuildInput(Transform parent, string value)
        {
            RectTransform r = OMKTheme.Rect(parent, "Field", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3 + 10f, 12f), new Vector2(-OMKTheme.S2, 56f));
            var bg = r.gameObject.AddComponent<Image>();
            bg.sprite = OMKTheme.Box;
            bg.type = Image.Type.Sliced;
            bg.color = OMKTheme.PanelSoft;

            TMP_Text text = OMKTheme.TextAt(r, "Text", "",
                Vector2.zero, Vector2.one,
                new Vector2(16f, 4f), new Vector2(-16f, -4f),
                OMKTheme.Body, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 1f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            TMP_Text ph = OMKTheme.TextAt(r, "Ph", "HUNTER-0000",
                Vector2.zero, Vector2.one,
                new Vector2(16f, 4f), new Vector2(-16f, -4f),
                OMKTheme.Body, TextAlignmentOptions.MidlineLeft, OMKTheme.TextDisabled, FontStyles.Normal, 1f);
            ph.textWrappingMode = TextWrappingModes.NoWrap;

            var input = r.gameObject.AddComponent<TMP_InputField>();
            input.textComponent = text;
            input.placeholder = ph;
            input.text = value;
            input.characterLimit = 14;
            input.contentType = TMP_InputField.ContentType.Alphanumeric;
            return input;
        }

        TMP_Text BuildToggle(Transform parent, string name, float offMinX, float offMaxX, System.Action onTap)
        {
            RectTransform chip = OMKTheme.Rect(parent, name, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(offMinX, -24f), new Vector2(offMaxX, 24f));
            var img = chip.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Box;
            img.type = Image.Type.Sliced;
            img.color = OMKTheme.PanelSoft;
            img.raycastTarget = true;
            img.name = name + "Img";
            TMP_Text label = OMKTheme.TextAt(chip, "Text", "", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            var btn = chip.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                onTap();
                OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
            });
            return label;
        }

        void BuildStepper(Transform parent, float x, System.Action onTap)
        {
            RectTransform chip = OMKTheme.Rect(parent, x < 0f ? "Minus" : "Plus",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(x < 0f ? -142f : -82f, -24f), new Vector2(x < 0f ? -94f : -34f, 24f));
            var img = chip.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Box;
            img.type = Image.Type.Sliced;
            img.color = OMKTheme.PanelSoft;
            img.raycastTarget = true;
            OMKTheme.TextAt(chip, "Text", x < 0f ? "−" : "+", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Body, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold);
            var btn = chip.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                onTap();
                OMKSound.Play(OMKSound.Sfx.Click, 0.6f);
            });
        }

        void StepBrightness(float d)
        {
            PlayerProfile.Brightness += d;
            PlayerProfile.ApplyBrightness();
            RefreshBrightness();
        }

        void RefreshPrivacy()
        {
            _privacyLabel.text = PlayerProfile.MeshHidden ? "HIDDEN" : "VISIBLE";
            _privacyImg.color = PlayerProfile.MeshHidden ? OMKTheme.Stroke : OMKTheme.Ok;
            _privacyLabel.color = PlayerProfile.MeshHidden ? OMKTheme.TextPrimary : OMKTheme.Bg;
        }

        void RefreshBrightness()
        {
            _brightFill.fillAmount = PlayerProfile.Brightness;
            _brightLabel.text = Mathf.RoundToInt(PlayerProfile.Brightness * 100f) + "%";
        }

        void RefreshAudio()
        {
            _musicLabel.text = "MUSIC " + (OMKSound.MusicEnabled ? "ON" : "OFF");
            _sfxLabel.text = "SFX " + (OMKSound.SfxEnabled ? "ON" : "OFF");
            _musicLabel.color = OMKSound.MusicEnabled ? OMKTheme.Ok : OMKTheme.TextDisabled;
            _sfxLabel.color = OMKSound.SfxEnabled ? OMKTheme.Ok : OMKTheme.TextDisabled;
        }

        // ── Storyline world picker ──────────────────────────────────

        void WorldStepper(Transform parent, int dir)
        {
            bool plus = dir > 0;
            RectTransform chip = OMKTheme.Rect(parent, plus ? "Next" : "Prev",
                new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(plus ? -98f : -154f, 12f), new Vector2(plus ? -62f : -118f, 44f));
            var img = chip.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Box;
            img.type = Image.Type.Sliced;
            img.color = OMKTheme.PanelSoft;
            img.raycastTarget = true;
            OMKTheme.TextAt(chip, "Text", plus ? ">" : "<", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold);
            var btn = chip.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                StepWorld(dir);
                OMKSound.Play(OMKSound.Sfx.Click, 0.6f);
            });
        }

        void StepWorld(int dir)
        {
            var all = StorylineRegistry.All;
            int idx = 0;
            for (int i = 0; i < all.Length; i++)
                if (all[i].Id == PlayerProfile.StorylineId) { idx = i; break; }
            idx = (idx + dir + all.Length) % all.Length;
            PlayerProfile.StorylineId = all[idx].Id;
            RefreshWorld();
            _oracle.SetContent(OMKVoice.Say(all[idx].Oracle.Intro));
        }

        void RefreshWorld()
        {
            Storyline s = StorylineRegistry.Current;
            _worldLabel.text = "<color=#" + ColorUtility.ToHtmlStringRGB(s.Accent) + ">"
                + s.DisplayName + "</color>   <color=#8B8B92>"
                + s.Country.ToUpperInvariant() + "</color>";
        }

        // ── HUNT HUD card helpers ───────────────────────────────────

        /// <summary>Three-column grid of ON/OFF chips inside the HUD card.</summary>
        void HudChip(Transform parent, string name, int col, int row,
            System.Func<bool> get, System.Action<bool> set)
        {
            float x = 20f + col * 206f;
            float y = -112f - row * 32f;   // rows inside card, top-anchored
            RectTransform chip = OMKTheme.Rect(parent, name,
                new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y - 28f), new Vector2(x + 196f, y));
            var img = chip.gameObject.AddComponent<Image>();
            img.sprite = OMKTheme.Box;
            img.type = Image.Type.Sliced;
            img.color = OMKTheme.PanelSoft;
            img.raycastTarget = true;
            TMP_Text label = OMKTheme.TextAt(chip, "Text", "", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            var btn = chip.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                set(!get());
                RefreshHud();
                OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
            });
            _hudChips.Add((label, img, get));
            label.text = name + " " + (get() ? "ON" : "OFF");
        }

        /// <summary>Bottom row: HUD ALPHA and CAM FX −/+ steppers.</summary>
        void HudSteppers(Transform parent)
        {
            _opacityLabel = HudStepper(parent, "HUD ALPHA", 0f,
                () => PlayerProfile.HudOpacity, v => PlayerProfile.HudOpacity = v);
            _fxLabel = HudStepper(parent, "CAM FX", 300f,
                () => PlayerProfile.CameraFx, v => PlayerProfile.CameraFx = v);
        }

        TMP_Text HudStepper(Transform parent, string name, float x,
            System.Func<float> get, System.Action<float> set)
        {
            var label = OMKTheme.TextAt(parent, name + "Val", "",
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(x + 20f, 14f), new Vector2(x + 200f, 42f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Bold, 1f);
            for (int i = 0; i < 2; i++)
            {
                bool plus = i == 1;
                RectTransform chip = OMKTheme.Rect(parent, name + (plus ? "P" : "M"),
                    new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(x + 204f + i * 44f, 12f), new Vector2(x + 240f + i * 44f, 44f));
                var img = chip.gameObject.AddComponent<Image>();
                img.sprite = OMKTheme.Box;
                img.type = Image.Type.Sliced;
                img.color = OMKTheme.PanelSoft;
                img.raycastTarget = true;
                OMKTheme.TextAt(chip, "Text", plus ? "+" : "−", Vector2.zero, Vector2.one,
                    Vector2.zero, Vector2.zero,
                    OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold);
                var btn = chip.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() =>
                {
                    set(get() + (plus ? 0.1f : -0.1f));
                    RefreshHud();
                    OMKSound.Play(OMKSound.Sfx.Click, 0.6f);
                });
            }
            return label;
        }

        void RefreshHud()
        {
            foreach (var c in _hudChips)
            {
                bool on = c.get();
                // label keeps its "<NAME> ON/OFF" form — name = text before last space
                string baseName = c.label.text;
                int sp = baseName.LastIndexOf(' ');
                if (sp > 0) baseName = baseName.Substring(0, sp);
                c.label.text = baseName + " " + (on ? "ON" : "OFF");
                c.img.color = on ? OMKTheme.AccentDim : OMKTheme.PanelSoft;
                c.label.color = on ? OMKTheme.TextPrimary : OMKTheme.TextDisabled;
            }
            if (_opacityLabel != null)
                _opacityLabel.text = "HUD ALPHA " + Mathf.RoundToInt(PlayerProfile.HudOpacity * 100f) + "%";
            if (_fxLabel != null)
                _fxLabel.text = "CAM FX " + Mathf.RoundToInt(PlayerProfile.CameraFx * 100f) + "%";
        }
    }
}

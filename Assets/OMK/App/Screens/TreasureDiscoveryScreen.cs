using OMK.App.Story;
using OMK.Hunt;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Reveal modal: shown when a hunt object first becomes DISCOVERABLE.
    /// A dim scrim plus a centered card naming the treasure with a CTA to
    /// the camera hunt view. Present() fills the card; ShowModal/HideModal
    /// on the navigator own visibility.
    /// </summary>
    public sealed class TreasureDiscoveryScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Reveal";

        readonly ScreenNavigator _nav;
        readonly TMP_Text _name;
        readonly TMP_Text _detail;
        readonly TMP_Text _tier;
        readonly TMP_Text _lore;
        readonly RectTransform _card;
        readonly RectTransform _ticks;
        float _anim;

        public string Id => ScreenId;
        public bool Stackable => false;

        public TreasureDiscoveryScreen(IUIService ui, ScreenNavigator nav)
        {
            _nav = nav;
            RectTransform screen = ui.RegisterScreen(ScreenId);

            // Scrim blocks taps through to the base screen.
            var scrim = OMKTheme.Backdrop(screen, "Scrim", OMKTheme.Scrim);
            scrim.raycastTarget = true;

            _card = OMKTheme.ModalCard(screen, 600f, 700f);

            OMKTheme.DiamondFrame(_card, "Mark", 0f, 250f, 90f, 3f, OMKTheme.Accent);
            OMKTheme.Diamond(_card, "Core", 0f, 250f, 30f, OMKTheme.AccentBright);
            _ticks = OMKTheme.TickRing(_card, "Ticks", 0f, 250f, 140f, 16, 2f, 9f,
                new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.4f));

            OMKTheme.TextAt(_card, "Eyebrow", "TRACE ACQUIRED",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -190f), new Vector2(0f, -158f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold, 5f);

            _name = OMKTheme.TextAt(_card, "Name", "TREASURE",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -258f), new Vector2(-OMKTheme.S3, -202f),
                OMKTheme.Heading, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 2f);

            _tier = OMKTheme.TextAt(_card, "Tier", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -296f), new Vector2(-OMKTheme.S3, -266f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.AccentDim, FontStyles.Bold, 4f);

            _detail = OMKTheme.TextAt(_card, "Detail", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3, -360f), new Vector2(-OMKTheme.S3, -304f),
                OMKTheme.Body, TextAlignmentOptions.Center, OMKTheme.TextSecondary);

            _lore = OMKTheme.TextAt(_card, "Lore", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.S3 + 8f, -452f), new Vector2(-OMKTheme.S3 - 8f, -372f),
                OMKTheme.Caption + 2, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Italic, 1f);

            var open = OMKTheme.Button(_card, "Open", "OPEN HUNT VIEW",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3, 116f), new Vector2(-OMKTheme.S3, 200f),
                true, out _);
            open.onClick.AddListener(() =>
            {
                _nav.HideModal(ScreenId);
                _nav.GoTo(CameraHuntScreen.ScreenId);
            });

            var dismiss = OMKTheme.Button(_card, "Dismiss", "DISMISS",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3, OMKTheme.S3), new Vector2(-OMKTheme.S3, 100f),
                false, out _);
            dismiss.onClick.AddListener(() => _nav.HideModal(ScreenId));
        }

        public void OnShown() { _anim = 0f; _card.localScale = new Vector3(0.92f, 0.92f, 1f); }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _anim += deltaTime;
            // Pop-in: scale 0.92 → 1 over ~150 ms.
            if (_card.localScale.x < 1f)
            {
                float t = Mathf.Clamp01(_anim / 0.15f);
                float s = 0.92f + 0.08f * (1f - (1f - t) * (1f - t));
                _card.localScale = new Vector3(s, s, 1f);
            }
            _ticks.localEulerAngles = new Vector3(0f, 0f, _anim * -24f);
        }

        /// <summary>Fills the card for the revealed object before the modal opens.</summary>
        public void Present(HuntObjectView view)
        {
            _name.text = StorylineRegistry.RelicName(view.Object, StorylineRegistry.Current)
                ?? view.Object.DisplayName;
            _tier.text = string.IsNullOrEmpty(view.Object.Tier) ? "" : view.Object.Tier;
            string dist = double.IsNaN(view.DistanceMeters) ? "nearby" : ((int)view.DistanceMeters).ToString() + " m away";
            _detail.text = "A relic signature resolved within your discovery radius — " + dist
                + ".  +" + view.Object.RewardPoints + " PTS.";
            _lore.text = view.Object.Lore ?? "";
        }
    }
}

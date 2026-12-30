using OMK.App.Story;
using OMK.Hunt;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Collection success modal: big "+N PTS", the item name and a
    /// continue button. Driven by the RewardGranted payload; the count
    /// animates upward for a little juice (cheap, code-only).
    /// </summary>
    public sealed class CollectionSuccessScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Success";
        const float CountUpSeconds = 0.45f;

        readonly ScreenNavigator _nav;
        readonly TMP_Text _points;
        readonly TMP_Text _name;
        readonly TMP_Text _tier;
        readonly TMP_Text _lore;
        readonly RectTransform _card;
        readonly RectTransform _ticks;
        int _targetPoints;
        float _anim;

        public string Id => ScreenId;
        public bool Stackable => false;

        public CollectionSuccessScreen(IUIService ui, ScreenNavigator nav)
        {
            _nav = nav;
            RectTransform screen = ui.RegisterScreen(ScreenId);

            var scrim = OMKTheme.Backdrop(screen, "Scrim", OMKTheme.Scrim);
            scrim.raycastTarget = true;

            _card = OMKTheme.ModalCard(screen, 600f, 700f);

            OMKTheme.Circle(_card, "Halo", 0f, 226f, 110f, OMKTheme.AccentSoft);
            OMKTheme.Diamond(_card, "Mark", 0f, 226f, 52f, OMKTheme.Ok);
            _ticks = OMKTheme.TickRing(_card, "Ticks", 0f, 226f, 130f, 20, 2f, 8f,
                new Color(OMKTheme.Ok.r, OMKTheme.Ok.g, OMKTheme.Ok.b, 0.35f));

            OMKTheme.TextAt(_card, "Eyebrow", "RELIC CLAIMED",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -228f), new Vector2(0f, -196f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Ok, FontStyles.Bold, 5f);

            _points = OMKTheme.TextAt(_card, "Points", "+0",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -346f), new Vector2(0f, -236f),
                OMKTheme.Display, TextAlignmentOptions.Center, OMKTheme.Accent, FontStyles.Bold);

            _name = OMKTheme.TextAt(_card, "Name", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3, 226f), new Vector2(-OMKTheme.S3, 276f),
                OMKTheme.Label, TextAlignmentOptions.Center, OMKTheme.TextPrimary, FontStyles.Bold, 1f);

            _tier = OMKTheme.TextAt(_card, "Tier", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 192f), new Vector2(0f, 222f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.AccentDim, FontStyles.Bold, 4f);

            _lore = OMKTheme.TextAt(_card, "Lore", "",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3 + 8f, 104f), new Vector2(-OMKTheme.S3 - 8f, 184f),
                OMKTheme.Caption + 2, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Italic, 1f);

            OMKTheme.TextAt(_card, "Added", "added to inventory — sync pending",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 72f), new Vector2(0f, 100f),
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            var cont = OMKTheme.Button(_card, "Continue", "CONTINUE",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(OMKTheme.S3, OMKTheme.S3), new Vector2(-OMKTheme.S3, 108f),
                true, out _);
            cont.onClick.AddListener(() => _nav.HideModal(ScreenId));
        }

        public void OnShown() { _anim = 0f; UIConfettiBurst.Spawn(_card.parent as RectTransform ?? _card); }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _anim += deltaTime;
            if (_anim <= CountUpSeconds)
            {
                float t = Mathf.Clamp01(_anim / CountUpSeconds);
                _points.text = "+" + Mathf.RoundToInt(_targetPoints * t).ToString();
            }
            _ticks.localEulerAngles = new Vector3(0f, 0f, _anim * 30f);
        }

        /// <summary>Fills the card from the granted reward before the modal opens.</summary>
        public void Present(RewardGrant grant, HuntObject obj)
        {
            _targetPoints = grant != null ? grant.points : 0;
            _points.text = "+0";
            _name.text = StorylineRegistry.RelicName(obj, StorylineRegistry.Current)
                ?? (grant != null ? grant.displayName : "");
            _tier.text = obj != null && !string.IsNullOrEmpty(obj.Tier) ? obj.Tier : "";
            _lore.text = obj != null && obj.Lore != null ? obj.Lore : "";
        }
    }
}

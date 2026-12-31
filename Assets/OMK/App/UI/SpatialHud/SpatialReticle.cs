using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Delicate central targeting reticle — thin ring, four fine ticks,
    /// a center pip and four corner brackets that fade in once a target
    /// is acquired. Restrained orange focus state; breathing is the only
    /// continuous motion, and it's nearly imperceptible.
    /// </summary>
    public sealed class SpatialReticle
    {
        readonly RectTransform _root;
        readonly Image _ring;
        readonly Image _dot;
        readonly Image[] _ticks = new Image[4];
        readonly Image[] _brackets = new Image[8]; // 4 corners × 2 bars
        readonly CanvasGroup _bracketGroup;
        float _breath;
        float _lockLerp;
        bool _scannerOn = true;

        public bool ScannerOn { set => _scannerOn = value; }

        const float RingD = 150f;
        const float TickDist = 92f;
        const float BracketDist = 104f;
        const float BracketArm = 26f;

        public SpatialReticle(Transform parent)
        {
            _root = OMKTheme.Center(parent, "SpatialReticle", 0f, 120f, 1f, 1f);

            // Thin ring — outer circle + transparent hole.
            var ringRoot = OMKTheme.Ring(_root, "Ring", 0f, 0f,
                RingD, 1.6f, new Color(1f, 1f, 1f, 0.55f),
                new Color(0f, 0f, 0f, 0f));
            _ring = ringRoot.GetComponent<Image>();

            // Fine ticks at the four cardinals, just outside the ring.
            _ticks[0] = OMKTheme.HBar(_root, "T", 0f, TickDist, 3f, 22f, SpatialHud.CyanDim);
            _ticks[1] = OMKTheme.HBar(_root, "B", 0f, -TickDist, 3f, 22f, SpatialHud.CyanDim);
            _ticks[2] = OMKTheme.HBar(_root, "L", -TickDist, 0f, 22f, 3f, SpatialHud.CyanDim);
            _ticks[3] = OMKTheme.HBar(_root, "R", TickDist, 0f, 22f, 3f, SpatialHud.CyanDim);

            _dot = OMKTheme.Circle(_root, "Pip", 0f, 0f, 6f, SpatialHud.White);

            // Acquisition brackets — four L-corners converging on the
            // reticle; appear in TargetAcquired mode and beyond.
            var bg = OMKTheme.Center(_root, "Brackets", 0f, 0f, 1f, 1f);
            _bracketGroup = bg.gameObject.AddComponent<CanvasGroup>();
            _bracketGroup.alpha = 0f;
            int i = 0;
            for (int c = 0; c < 4; c++)
            {
                float sx = (c == 1 || c == 2) ? 1f : -1f;
                float sy = c < 2 ? 1f : -1f;
                // L-corner at (sx·D, sy·D) — both arms extend INWARD.
                _brackets[i++] = OMKTheme.HBar(bg, "B" + i,
                    sx * (BracketDist - BracketArm * 0.5f), sy * BracketDist,
                    BracketArm, 2.5f, SpatialHud.Cyan);
                _brackets[i++] = OMKTheme.HBar(bg, "B" + i,
                    sx * BracketDist, sy * (BracketDist - BracketArm * 0.5f),
                    2.5f, BracketArm, SpatialHud.Cyan);
            }
        }

        /// <summary>
        /// <paramref name="locked"/> — the projected target is inside the
        /// alignment cone (reticle "focus" state, restrained orange).
        /// <paramref name="acquired"/> — any mode ≥ TargetAcquired → brackets.
        /// </summary>
        public void Set(bool acquired, bool locked, float dt)
        {
            SpatialHud.FadeTo(_bracketGroup, acquired ? 1f : 0f, 8f, dt);
            _lockLerp = SpatialHud.Ease(_lockLerp, locked ? 1f : 0f, 10f, dt);

            // Quiet breathing only when the scanner pref allows it.
            _breath += dt * (_scannerOn ? 1.1f : 0f);
            float pulse = _scannerOn ? Mathf.Sin(_breath) * 0.02f : 0f;
            float s = 1f + pulse + _lockLerp * 0.04f;
            _root.localScale = new Vector3(s, s, 1f);

            // Lock state is restrained: ring + pip go orange, ticks warm
            // only slightly, brackets lean orange without saturating.
            _ring.color = Color.Lerp(
                new Color(1f, 1f, 1f, 0.55f), SpatialHud.Orange, _lockLerp);
            _dot.color = Color.Lerp(SpatialHud.White, SpatialHud.Orange, _lockLerp);
            for (int i = 0; i < _ticks.Length; i++)
                _ticks[i].color = Color.Lerp(SpatialHud.CyanDim, SpatialHud.Orange, _lockLerp * 0.35f);
            for (int i = 0; i < _brackets.Length; i++)
                _brackets[i].color = Color.Lerp(SpatialHud.Cyan, SpatialHud.Orange, _lockLerp * 0.7f);
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Edge-aware directional guidance. Driven entirely by the
    /// authoritative WorldProjection results (no independent bearing math):
    ///
    ///  • Off-screen / behind — a luminous chevron parked at the target's
    ///    projected edge point, apex pointing outward, riding a hairline
    ///    guide rail that runs from screen centre toward the edge — the
    ///    eye gets the direction AND the connection to the reticle.
    ///  • On-screen — a compact acquisition bracket eases onto the marker
    ///    position and tightens as relYaw approaches alignment.
    ///
    /// Positions are exp-smoothed so GPS/compass jitter never jitters the
    /// UI; alpha and scale carry the proximity emphasis.
    /// </summary>
    public sealed class DirectionalGuide
    {
        readonly RectTransform _chevron;
        readonly Image _chevronImg;
        readonly Image _halo;
        readonly RectTransform _line;
        readonly Image _lineImg;
        readonly RectTransform _acq;
        readonly Image[] _acqBars = new Image[8];
        readonly CanvasGroup _edgeGroup, _acqGroup;
        Vector2 _pos;
        float _z;
        float _scale = 1f;
        float _pulse;

        public bool Visible = true; // HudArrows pref

        const float ChevronW = 58f, ChevronH = 44f;
        const float HaloD = 64f;
        const float AcqDist = 52f;
        const float AcqArm = 26f;

        public DirectionalGuide(Transform parent)
        {
            // Edge group — rail line + chevron + halo.
            var eg = OMKTheme.Center(parent, "GuideEdge", 0f, 0f, 1f, 1f);
            _edgeGroup = eg.gameObject.AddComponent<CanvasGroup>();
            _edgeGroup.alpha = 0f;

            _line = OMKTheme.Center(eg, "Rail", 0f, 0f, 10f, 3f);
            _lineImg = _line.gameObject.AddComponent<Image>();
            _lineImg.sprite = OMKTheme.Box;
            _lineImg.type = Image.Type.Sliced;
            _lineImg.color = new Color(SpatialHud.Cyan.r, SpatialHud.Cyan.g, SpatialHud.Cyan.b, 0.4f);
            _lineImg.raycastTarget = false;

            _halo = OMKTheme.Circle(eg, "Halo", 0f, 0f, HaloD,
                new Color(SpatialHud.Cyan.r, SpatialHud.Cyan.g, SpatialHud.Cyan.b, 0.2f));

            _chevron = OMKTheme.Center(eg, "Chev", 0f, 0f, ChevronW, ChevronH);
            _chevronImg = _chevron.gameObject.AddComponent<Image>();
            _chevronImg.sprite = OMKTheme.NavChevron;
            _chevronImg.color = SpatialHud.Cyan;
            _chevronImg.raycastTarget = false;

            // On-screen acquisition bracket.
            var ag = OMKTheme.Center(parent, "GuideAcq", 0f, 0f, 1f, 1f);
            _acqGroup = ag.gameObject.AddComponent<CanvasGroup>();
            _acqGroup.alpha = 0f;
            _acq = OMKTheme.Center(ag, "Bracket", 0f, 0f, 1f, 1f);
            int i = 0;
            for (int c = 0; c < 4; c++)
            {
                float sx = (c == 1 || c == 2) ? 1f : -1f;
                float sy = c < 2 ? 1f : -1f;
                _acqBars[i++] = OMKTheme.HBar(_acq, "B" + i,
                    sx * (AcqDist - AcqArm * 0.5f), sy * AcqDist,
                    AcqArm, 2.5f, SpatialHud.Cyan);
                _acqBars[i++] = OMKTheme.HBar(_acq, "B" + i,
                    sx * AcqDist, sy * (AcqDist - AcqArm * 0.5f),
                    2.5f, AcqArm, SpatialHud.Cyan);
            }
        }

        /// <summary>
        /// <paramref name="screenPos"/>/<paramref name="edgePos"/> come from
        /// the same projection the markers consume. <paramref name="prox01"/>
        /// is 0..1 closeness for distance-aware emphasis.
        /// </summary>
        public void Set(bool active, bool onScreen, Vector2 screenPos, Vector2 edgePos,
            bool aligned, float prox01, float dt)
        {
            bool show = active && Visible;
            SpatialHud.FadeTo(_edgeGroup, show && !onScreen ? 1f : 0f, 10f, dt);
            SpatialHud.FadeTo(_acqGroup, show && onScreen ? 1f : 0f, 10f, dt);
            if (!show) return;

            Vector2 dst = onScreen ? screenPos : edgePos;
            _pos = SpatialHud.Ease(_pos, dst, 20f, dt);
            _scale = SpatialHud.Ease(_scale, 0.9f + prox01 * 0.5f, 10f, dt);
            _pulse += dt * 3.2f;
            Color c = aligned ? OMKTheme.Ok : SpatialHud.Cyan;

            if (!onScreen)
            {
                Vector2 dir = _pos.sqrMagnitude > 1f ? _pos.normalized : Vector2.right;
                _chevron.anchoredPosition = _pos;
                // NavChevron apex points DOWN at z=0 (apex dir = (sin z, −cos z));
                // rotate so the apex leads along the outward direction.
                float wantZ = Mathf.Atan2(dir.x, -dir.y) * Mathf.Rad2Deg;
                _z = Mathf.LerpAngle(_z, wantZ, 1f - Mathf.Exp(-18f * dt));
                _chevron.localEulerAngles = new Vector3(0f, 0f, _z);
                _chevron.localScale = Vector3.one * _scale;
                _chevronImg.color = c;

                // Halo — soft presence behind the apex, breathing gently.
                _halo.rectTransform.anchoredPosition = _pos;
                float ha = (0.14f + Mathf.Sin(_pulse) * 0.05f + prox01 * 0.10f);
                _halo.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(ha));
                _halo.rectTransform.localScale = Vector3.one * _scale;

                // Guide rail — hairline from a short stand-off at centre
                // to just behind the chevron, rotated along the direction.
                float standOff = 72f;
                float len = Mathf.Max(0f, _pos.magnitude - standOff - ChevronW * 0.5f * _scale);
                _line.gameObject.SetActive(len > 8f);
                if (len > 8f)
                {
                    _line.sizeDelta = new Vector2(len, 2f);
                    _line.anchoredPosition = dir * (standOff + len * 0.5f);
                    _line.localEulerAngles = new Vector3(0f, 0f,
                        Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                    _lineImg.color = new Color(c.r, c.g, c.b, 0.28f + prox01 * 0.18f);
                }
            }
            else
            {
                _acq.anchoredPosition = _pos;
                // Bracket tightens toward the point as alignment closes in.
                float tighten = aligned ? 0.86f : 1f;
                _acq.localScale = Vector3.one * _scale * tighten;
                for (int i = 0; i < _acqBars.Length; i++)
                    _acqBars[i].color = c;
            }
        }
    }
}

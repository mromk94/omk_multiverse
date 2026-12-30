using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// ORACLE-1 — the floating hunt companion. A small glowing wisp
    /// (diamond core, orbit ring, two satellites) that drifts around the
    /// lower-left of the hunt view with layered sine motion and mutters
    /// guidance in a speech bubble. Spins faster while a claim binds and
    /// does a celebratory spin when a treasure lands.
    /// Built from primitives — no art, no sprites beyond procedural.
    /// </summary>
    public sealed class OracleWisp : MonoBehaviour
    {
        RectTransform _root;
        RectTransform _satA;
        RectTransform _satB;
        RectTransform _ring;
        RectTransform _bubble;
        TMP_Text _bubbleText;
        CanvasGroup _bubbleGroup;

        Vector2 _anchor = new Vector2(-260f, -400f);
        float _t;
        float _excitement;           // claim pending pushes this to 1
        float _celebrate;            // brief spin burst after collect
        float _bubbleClock = 6f;     // first line appears quickly

        /// <summary>Attach the wisp under <paramref name="parent"/>; returns the driver.</summary>
        public static OracleWisp Attach(RectTransform parent, Vector2 anchor)
        {
            var go = new GameObject("Wisp", typeof(RectTransform));
            var root = (RectTransform)go.transform;
            root.SetParent(parent, false);
            var wisp = go.AddComponent<OracleWisp>();
            wisp._anchor = anchor;
            wisp.Build(root);
            return wisp;
        }

        /// <summary>0..1 — pass claim progress to make the wisp tense up.</summary>
        public void SetExcitement(float v) => _excitement = v;
        /// <summary>Call on collection — does a happy spin.</summary>
        public void Celebrate() => _celebrate = 1.2f;

        /// <summary>Say a line in the bubble for a few seconds.</summary>
        public void Say(string line)
        {
            if (_bubbleText == null)
                return;
            _bubbleText.text = line;
            _bubbleClock = 0f;
        }

        void Build(RectTransform root)
        {
            _root = root;
            _root.sizeDelta = new Vector2(80f, 80f);
            _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(0.5f, 0.5f);
            _root.anchoredPosition = _anchor;

            // Body: soft glow + ring + diamond core. Nothing on the wisp
            // may eat touches — it floats over interactive content.
            var glow = OMKTheme.Circle(_root, "Glow", 0f, 0f, 74f, OMKTheme.AccentSoft);
            glow.color = new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0.16f);
            glow.raycastTarget = false;
            _ring = OMKTheme.Ring(_root, "Ring", 0f, 0f, 56f, 2f, OMKTheme.Accent,
                new Color(0f, 0f, 0f, 0f));
            _ring.GetComponent<Image>().raycastTarget = false;
            OMKTheme.Diamond(_root, "Core", 0f, 0f, 26f, OMKTheme.AccentBright).raycastTarget = false;
            OMKTheme.Circle(_root, "Eye", 0f, 0f, 8f, OMKTheme.Bg).raycastTarget = false;

            // Two orbiting satellites.
            _satA = OMKTheme.Circle(_root, "SatA", 30f, 0f, 7f, OMKTheme.Accent).rectTransform;
            _satA.GetComponent<Image>().raycastTarget = false;
            _satB = OMKTheme.Circle(_root, "SatB", -30f, 0f, 5f, OMKTheme.Info).rectTransform;
            _satB.GetComponent<Image>().raycastTarget = false;

            // Speech bubble (hidden until Say is called).
            _bubble = OMKTheme.Center(_root, "Bubble", 90f, 50f, 250f, 70f);
            var bImg = _bubble.gameObject.AddComponent<Image>();
            bImg.sprite = OMKTheme.Box;
            bImg.type = Image.Type.Sliced;
            bImg.color = OMKTheme.Scrim;
            bImg.raycastTarget = false;
            _bubbleGroup = _bubble.gameObject.AddComponent<CanvasGroup>();
            _bubbleGroup.alpha = 0f;
            _bubbleText = OMKTheme.TextAt(_bubble, "Text", "",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(10f, 4f), new Vector2(-10f, -4f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Normal, 0.5f);
            _bubbleText.textWrappingMode = TextWrappingModes.Normal;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _t += dt;
            _celebrate = Mathf.Max(0f, _celebrate - dt);

            // Layered drift — small, organic, never crosses the reticle.
            float x = _anchor.x + Mathf.Sin(_t * 0.7f) * 22f + Mathf.Sin(_t * 1.9f) * 6f;
            float y = _anchor.y + Mathf.Sin(_t * 0.9f + 1.3f) * 26f;
            _root.anchoredPosition = new Vector2(x, y);

            // Orbit speed rises with excitement; celebrate does a fast spin.
            float spin = (40f + _excitement * 220f + _celebrate * 500f) * dt;
            _ring.localEulerAngles += new Vector3(0f, 0f, spin);
            Orbit(_satA, _t * (0.9f + _excitement * 2.5f + _celebrate * 4f), 30f);
            Orbit(_satB, -_t * (1.2f + _excitement * 3f), 24f);

            // Bubble fades in after Say, out after ~4.5 s.
            _bubbleClock += dt;
            float target = _bubbleClock < 4.5f ? 1f : 0f;
            _bubbleGroup.alpha = Mathf.MoveTowards(_bubbleGroup.alpha, target, dt * 3f);

            // Gentle body pulse.
            float pulse = 1f + Mathf.Sin(_t * 3.1f) * (0.05f + _excitement * 0.08f);
            _root.localScale = new Vector3(pulse, pulse, 1f);
        }

        void Orbit(RectTransform sat, float angle, float radius)
        {
            if (sat == null)
                return;
            sat.anchoredPosition = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
        }
    }
}

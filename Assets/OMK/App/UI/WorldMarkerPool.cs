using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OMK.App
{
    /// <summary>
    /// Pooled world-locked treasure markers for the camera hunt view.
    /// Glass panels in the OMK design language — accent bar + sigil diamond
    /// + name/distance readout + rarity chip — positioned by
    /// <see cref="WorldProjection"/> each frame with exponential smoothing.
    ///
    /// Markers are keyed by object id so a given treasure keeps its slot
    /// (no cross-fading between objects); off-screen/behind targets clamp
    /// to the rim with a directional chevron. Fixed pool — zero per-frame
    /// allocation.
    /// </summary>
    public sealed class WorldMarkerPool
    {
        const float CardW = 232f;
        const float CardH = 96f;

        /// <summary>
        /// One frame's presentation for a single marker slot. Text fields
        /// hold stable string references (object names, state labels) —
        /// only distance/bearing churn per frame, and the marker composes
        /// those into its own StringBuilder (no GC allocs).
        /// </summary>
        public struct Data
        {
            public string Id;
            public string Name;        // revealed ? display name : "UNKNOWN SIGNAL"
            public string Chip;        // tier / state label (null/empty hides chip)
            public Color ChipBg;
            public Color Accent;       // state accent (StateColor)
            public Color Rarity;       // reward-points rarity tint for the sigil diamond
            public double DistMeters;
            public float BearingDeg;
            public Vector2 Pos;        // on-screen position (canvas units)
            public Vector2 EdgePos;    // rim-clamped edge-indicator position
            public bool OnScreen;
            public int EdgeDir;        // -1 left, +1 right, 0 none
            public float Scale;
            public float Alpha;
            public bool Focused;       // tracked/nearest — brighter styling
        }

        sealed class Marker
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Frame;
            public Image Bar;
            public Image Icon;
            public Image EdgeChevron;
            public TMP_Text Name;
            public TMP_Text Meta;
            public TMP_Text ChipText;
            public Image ChipImg;

            public string Id;
            public string Chip;
            public string NameStr;
            public readonly System.Text.StringBuilder MetaSb = new System.Text.StringBuilder(32);
            public int MetaKey = -1;
            public Vector2 Cur;
            public float CurScale;
            public float CurAlpha;
            public float AnimT;
            public float Proximity;    // 0 far .. 1 near — drives pulse speed
            public bool Active;
        }

        readonly Marker[] _markers;
        readonly bool[] _used;
        readonly float _smoothing;

        /// <summary>HUD preference: hide the distance/bearing meta line.</summary>
        public bool ShowDistances = true;

        /// <summary>Builds <paramref name="capacity"/> marker slots under <paramref name="parent"/>.</summary>
        public WorldMarkerPool(RectTransform parent, int capacity, float smoothing)
        {
            _smoothing = Mathf.Max(1f, smoothing);
            _markers = new Marker[Mathf.Max(1, capacity)];
            _used = new bool[_markers.Length];
            for (int i = 0; i < _markers.Length; i++)
                _markers[i] = Build(parent, i);
        }

        /// <summary>
        /// Applies one frame of marker data — slots are assigned by id
        /// (continuity) then by vacancy. Unused slots fade out.
        /// </summary>
        public void Apply(Data[] data, int count, float dt)
        {
            bool[] used = _used;
            for (int i = 0; i < used.Length; i++)
                used[i] = false;

            for (int i = 0; i < count; i++)
            {
                Marker m = SlotFor(data[i].Id, used);
                if (m == null)
                    continue; // pool exhausted — extra targets dropped
                ApplyOne(m, data[i], dt);
            }

            for (int i = 0; i < _markers.Length; i++)
                if (!used[i] && _markers[i].Active)
                    FadeOut(_markers[i], dt);
        }

        /// <summary>Hides every marker immediately (leaving world mode).</summary>
        public void Clear()
        {
            for (int i = 0; i < _markers.Length; i++)
            {
                _markers[i].Active = false;
                _markers[i].Id = null;
                _markers[i].CurAlpha = 0f;
                _markers[i].Group.alpha = 0f;
                _markers[i].Root.gameObject.SetActive(false);
            }
        }

        // ── Slot assignment ─────────────────────────────────────────

        Marker SlotFor(string id, bool[] used)
        {
            int freeIdx = -1;
            for (int i = 0; i < _markers.Length; i++)
            {
                if (used[i])
                    continue;
                if (_markers[i].Id == id)
                {
                    used[i] = true;
                    return _markers[i];
                }
                if (freeIdx < 0)
                    freeIdx = i;
            }
            // A slot holding a stale object snaps to the new id in ApplyOne.
            if (freeIdx >= 0)
            {
                used[freeIdx] = true;
                return _markers[freeIdx];
            }
            return null;
        }

        // ── Per-marker presentation ─────────────────────────────────

        void ApplyOne(Marker m, in Data d, float dt)
        {
            Vector2 want = d.OnScreen ? d.Pos : d.EdgePos;
            float wantScale = d.OnScreen ? d.Scale : d.Scale * 0.8f;
            float wantAlpha = d.Alpha * (d.OnScreen ? 1f : 0.75f);
            if (d.Focused)
                wantAlpha = Mathf.Min(1f, wantAlpha * 1.15f + 0.1f);

            if (m.Id != d.Id || !m.Active)
            {
                // New object in this slot — snap in, no travel across screen.
                bool idChanged = m.Id != d.Id;
                m.Id = d.Id;
                if (idChanged)
                {
                    m.Name.text = d.Name;
                    m.MetaKey = -1; // force meta rebuild
                }
                m.Cur = want;
                m.CurScale = wantScale;
                m.CurAlpha = 0f;
                m.Root.gameObject.SetActive(true);
            }

            float k = 1f - Mathf.Exp(-_smoothing * dt);
            m.Cur = Vector2.Lerp(m.Cur, want, k);
            m.CurScale = Mathf.Lerp(m.CurScale, wantScale, k);
            m.CurAlpha = Mathf.Lerp(m.CurAlpha, wantAlpha, k);

            m.Root.anchoredPosition = m.Cur;
            m.Root.localScale = new Vector3(m.CurScale, m.CurScale, 1f);
            m.Group.alpha = m.CurAlpha;
            m.Active = true;

            m.Meta.enabled = ShowDistances;

            // Meta line — rebuilt only when the rounded values change.
            int metaKey = (int)(d.DistMeters + 0.5) * 1024 + ((int)(d.BearingDeg + 360.5f) % 360);
            if (metaKey != m.MetaKey)
            {
                m.MetaKey = metaKey;
                m.MetaSb.Length = 0;
                m.MetaSb.Append((int)(d.DistMeters + 0.5))
                    .Append(" M · BRG ")
                    .Append(((int)(d.BearingDeg + 0.5f)) % 360)
                    .Append('°');
                m.Meta.SetText(m.MetaSb);
            }

            // Name re-binds on reveal state too — a Nearby→Discoverable
            // flip swaps "UNKNOWN TRACE" for the real name on the same id.
            if (!ReferenceEquals(m.NameStr, d.Name))
            {
                m.NameStr = d.Name;
                m.Name.text = d.Name;
            }

            if (!ReferenceEquals(m.Chip, d.Chip))
            {
                m.Chip = d.Chip;
                m.ChipText.text = d.Chip;
                bool show = !string.IsNullOrEmpty(d.Chip);
                m.ChipImg.enabled = show;
                m.ChipText.enabled = show;
            }

            m.Name.color = d.Focused ? OMKTheme.TextPrimary : OMKTheme.TextSecondary;
            m.Bar.color = d.Accent;
            m.Frame.color = d.Focused ? OMKTheme.Accent : OMKTheme.Stroke;
            m.ChipImg.color = d.ChipBg;

            // Animated sigil: rarity-tinted diamond pulsing — the nearer the
            // target, the faster the beat (proximity feedback).
            m.Icon.color = d.Rarity;
            m.Proximity = Mathf.Clamp01((float)(40.0 / System.Math.Max(d.DistMeters, 1.0)));
            m.AnimT += dt * Mathf.Lerp(1.5f, 6f, m.Proximity);
            float pulse = 1f + Mathf.Sin(m.AnimT) * 0.18f;
            m.Icon.rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            Color cb = d.ChipBg;
            m.ChipText.color = (cb.r * 0.3f + cb.g * 0.6f + cb.b * 0.1f) > 0.45f
                ? OMKTheme.Bg
                : OMKTheme.TextPrimary;

            bool edge = !d.OnScreen && d.EdgeDir != 0;
            m.EdgeChevron.enabled = edge;
            if (edge)
                m.EdgeChevron.rectTransform.localEulerAngles =
                    new Vector3(0f, 0f, d.EdgeDir > 0 ? 90f : -90f);
        }

        void FadeOut(Marker m, float dt)
        {
            float k = 1f - Mathf.Exp(-_smoothing * dt);
            m.CurAlpha = Mathf.Lerp(m.CurAlpha, 0f, k);
            m.Group.alpha = m.CurAlpha;
            if (m.CurAlpha < 0.02f)
            {
                m.Active = false;
                m.Id = null;
                m.Root.gameObject.SetActive(false);
            }
        }

        // ── Construction (procedural, follows OMKTheme conventions) ──

        Marker Build(RectTransform parent, int index)
        {
            var m = new Marker();
            m.Root = OMKTheme.Center(parent, "WMarker" + index, 0f, 0f, CardW, CardH);

            // Glass panel + frame + left accent bar.
            var glass = OMKTheme.SpriteImage(m.Root, "Glass", OMKTheme.Glass,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(1f, 1f, 1f, 0.85f), raycast: false);
            glass.type = Image.Type.Sliced;
            var under = OMKTheme.SpriteImage(m.Root, "Base", OMKTheme.Box,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OMKTheme.Scrim, raycast: false);
            under.type = Image.Type.Sliced;
            m.Frame = OMKTheme.SpriteImage(m.Root, "Frame", OMKTheme.Frame,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OMKTheme.Stroke);
            m.Frame.type = Image.Type.Sliced;
            m.Bar = OMKTheme.HBar(m.Root, "Bar", -(CardW * 0.5f) + 4f, 0f, 5f, CardH - 28f, OMKTheme.Accent);

            // Sigil diamond.
            m.Icon = OMKTheme.Diamond(m.Root, "Icon", -(CardW * 0.5f) + 34f, 0f, 26f, OMKTheme.Accent);

            // Text: name over meta.
            m.Name = OMKTheme.TextAt(m.Root, "Name", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(64f, -46f), new Vector2(-8f, -12f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 2f);
            m.Meta = OMKTheme.TextAt(m.Root, "Meta", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(64f, -80f), new Vector2(-8f, -48f),
                OMKTheme.Caption - 2, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);

            // Tier/state chip, bottom-right.
            RectTransform chipRect = OMKTheme.Rect(m.Root, "Chip",
                new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-104f, 8f), new Vector2(-10f, 32f));
            m.ChipImg = chipRect.gameObject.AddComponent<Image>();
            m.ChipImg.sprite = OMKTheme.Box;
            m.ChipImg.type = Image.Type.Sliced;
            m.ChipImg.color = OMKTheme.AccentDim;
            m.ChipImg.raycastTarget = false;
            m.ChipText = OMKTheme.TextAt(chipRect, "Text", "",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OMKTheme.Caption - 4, TextAlignmentOptions.Center, OMKTheme.Bg, FontStyles.Bold, 1f);

            // Off-screen direction chevron (right edge, rotated per side).
            var chevGo = new GameObject("EdgeChevron", typeof(RectTransform));
            var chevRect = (RectTransform)chevGo.transform;
            chevRect.SetParent(m.Root, false);
            chevRect.anchorMin = chevRect.anchorMax = new Vector2(1f, 0.5f);
            chevRect.sizeDelta = new Vector2(30f, 22f);
            chevRect.anchoredPosition = new Vector2(-12f, 0f);
            m.EdgeChevron = chevGo.AddComponent<Image>();
            m.EdgeChevron.sprite = OMKTheme.Arrow;
            m.EdgeChevron.color = OMKTheme.Accent;
            m.EdgeChevron.raycastTarget = false;
            m.EdgeChevron.enabled = false;

            m.Group = m.Root.gameObject.AddComponent<CanvasGroup>();
            m.Group.alpha = 0f;
            m.Group.blocksRaycasts = false;
            m.Root.gameObject.SetActive(false);
            return m;
        }
    }
}

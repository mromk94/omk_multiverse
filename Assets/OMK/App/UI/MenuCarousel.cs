using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace OMK.App
{
    /// <summary>
    /// Scroll-wheel menu: glass cards arranged on a vertical cylinder.
    /// Drag to spin; the focused card pulses with an accent frame and glow,
    /// neighbours recede — scaled down, tilted around X (fake perspective),
    /// and faded. Tapping a side card snaps it to focus; tapping the
    /// focused card fires its action.
    ///
    /// Everything is cheap 2D transform work — no 3D objects, no extra
    /// cameras, no allocations per frame.
    /// </summary>
    public sealed class MenuCarousel : MonoBehaviour,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        const float Pitch = 168f;          // px between card centres at scroll = 1
        const float SpreadDeg = 26f;       // wheel tilt per item
        const float Curve = 0.82f;         // <1 squashes distant items together (wheel curvature)
        const float VisibleRange = 3.4f;   // items beyond this are fully faded
        const float CardW = 644f;
        const float CardH = 132f;
        const float DefaultFocusOffset = 120f;  // focused card sits this far above viewport centre

        public struct Entry
        {
            public string Label;
            public string Sub;
            public string Target;
            public string Chip;          // right-side status text ("" = hidden)
            public Color ChipBg;         // chip background color
            public bool Dim;             // de-emphasize (e.g. collected items)
            public Sprite Art;           // optional right-edge motif band
            public Color BarTint;        // optional left-bar accent override (a=0 → theme accent)
        }

        sealed class Item
        {
            public RectTransform Root;
            public Image Frame;
            public Image Glow;
            public Image Bar;
            public Image Chevron;
            public CanvasGroup Group;
            public TMP_Text Label;
            public TMP_Text Sub;
            public TMP_Text Chip;
            public Image ChipImg;
            public Image Art;
        }

        Item[] _items;
        Entry[] _entries;
        RectTransform _viewport;
        Action<string> _onPick;
        float _focusOffset = DefaultFocusOffset;
        float _scroll;          // continuous position, in item units
        float _target;          // snap target
        float _vel;             // smoothed drag velocity (items/frame)
        bool _dragging;
        float _anim;

        public int Focused { get; private set; }

        /// <summary>Builds the wheel inside an already-created RectTransform viewport.</summary>
        /// <param name="focusOffset">How far above the viewport centre the
        /// focused card sits. Large values pin the focus near the top —
        /// right for list screens where items spill downward.</param>
        public static MenuCarousel Attach(RectTransform viewport, Entry[] entries, Action<string> onPick,
            float focusOffset = DefaultFocusOffset)
        {
            // RectMask2D clips the wheel to the viewport.
            var maskImg = viewport.gameObject.AddComponent<Image>();
            maskImg.color = new Color(0f, 0f, 0f, 0f);
            maskImg.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var carousel = viewport.gameObject.AddComponent<MenuCarousel>();
            carousel._viewport = viewport;
            carousel._focusOffset = focusOffset;
            carousel._entries = entries;
            carousel._onPick = onPick;
            carousel.BuildItems(viewport, entries);

            // Edge fades — bg-tinted gradients draw above the cards so the
            // wheel dissolves into the backdrop at the viewport's rim.
            var fadeTop = OMKTheme.SpriteImage(viewport, "FadeTop", OMKTheme.Fade,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -120f), new Vector2(0f, 0f), OMKTheme.Bg);
            var fadeBottom = OMKTheme.SpriteImage(viewport, "FadeBottom", OMKTheme.Fade,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 120f), OMKTheme.Bg);
            fadeBottom.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            // Focus rails — short accent ticks marking the centred card.
            OMKTheme.HBar(viewport, "RailL", -(CardW * 0.5f + 26f), carousel._focusOffset, 28f, 3f, OMKTheme.AccentDim);
            OMKTheme.HBar(viewport, "RailR", CardW * 0.5f + 26f, carousel._focusOffset, 28f, 3f, OMKTheme.AccentDim);

            return carousel;
        }

        void BuildItems(RectTransform viewport, Entry[] entries)
        {
            _items = new Item[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                var it = new Item();
                it.Root = OMKTheme.Center(viewport, "Item" + i, 0f, 0f, CardW, CardH);

                // Soft accent glow behind the card — alpha driven by focus.
                var glowGo = new GameObject("Glow", typeof(RectTransform));
                var glowRect = (RectTransform)glowGo.transform;
                glowRect.SetParent(it.Root, false);
                glowRect.anchorMin = Vector2.zero;
                glowRect.anchorMax = Vector2.one;
                glowRect.offsetMin = new Vector2(-30f, -30f);
                glowRect.offsetMax = new Vector2(30f, 30f);
                it.Glow = glowGo.AddComponent<Image>();
                it.Glow.sprite = OMKTheme.Knob;
                it.Glow.color = new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0f);
                it.Glow.raycastTarget = false;

                // Glass fill (raycast target for taps) + border frame.
                var glass = OMKTheme.SpriteImage(it.Root, "Glass", OMKTheme.Glass,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    new Color(1f, 1f, 1f, 1f), raycast: true);
                glass.type = Image.Type.Sliced;
                it.Frame = OMKTheme.SpriteImage(it.Root, "Frame", OMKTheme.Frame,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OMKTheme.Stroke);
                it.Frame.type = Image.Type.Sliced;

                // Left accent bar.
                it.Bar = OMKTheme.HBar(it.Root, "Bar", -(CardW * 0.5f) + 4f, 0f, 6f, CardH - 40f,
                    entries[i].BarTint.a > 0f ? entries[i].BarTint : OMKTheme.Accent);

                // Optional right-edge motif band — draws under the text.
                if (entries[i].Art != null)
                {
                    it.Art = OMKTheme.SpriteImage(it.Root, "Art", entries[i].Art,
                        new Vector2(1f, 0f), new Vector2(1f, 1f),
                        new Vector2(-108f, 6f), new Vector2(-6f, -6f), Color.white, raycast: false);
                    it.Art.color = new Color(1f, 1f, 1f, 0.5f);
                }

                it.Label = OMKTheme.TextAt(it.Root, "Label", entries[i].Label,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(56f, -84f), new Vector2(-24f, -28f),
                    OMKTheme.Label, TextAlignmentOptions.MidlineLeft, OMKTheme.TextPrimary, FontStyles.Bold, 4f);
                // Long storyline titles shrink instead of wrapping into the sub line.
                it.Label.enableAutoSizing = true;
                it.Label.fontSizeMin = 18f;
                it.Label.fontSizeMax = OMKTheme.Label;
                it.Label.textWrappingMode = TextWrappingModes.NoWrap;

                it.Sub = OMKTheme.TextAt(it.Root, "Sub", entries[i].Sub,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(56f, -122f), new Vector2(-24f, -82f),
                    OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextSecondary, FontStyles.Normal, 1f);
                it.Sub.enableAutoSizing = true;
                it.Sub.fontSizeMin = 13f;
                it.Sub.fontSizeMax = OMKTheme.Caption;

                // Optional status chip, top-right.
                RectTransform chipRect = OMKTheme.Rect(it.Root, "Chip",
                    new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-164f, -46f), new Vector2(-18f, -14f));
                it.ChipImg = chipRect.gameObject.AddComponent<Image>();
                it.ChipImg.sprite = OMKTheme.Box;
                it.ChipImg.type = Image.Type.Sliced;
                it.ChipImg.color = OMKTheme.TextDisabled;
                it.ChipImg.raycastTarget = false;
                it.Chip = OMKTheme.TextAt(chipRect, "Text", entries[i].Chip ?? "",
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    OMKTheme.Caption - 2, TextAlignmentOptions.Center, OMKTheme.Bg, FontStyles.Bold, 2f);

                var chevGo = new GameObject("Chev", typeof(RectTransform));
                var chevRect = (RectTransform)chevGo.transform;
                chevRect.SetParent(it.Root, false);
                chevRect.anchorMin = chevRect.anchorMax = new Vector2(1f, 0.5f);
                chevRect.sizeDelta = new Vector2(44f, 33f);
                chevRect.anchoredPosition = new Vector2(-34f, 0f);
                it.Chevron = chevGo.AddComponent<Image>();
                it.Chevron.sprite = OMKTheme.Arrow;
                it.Chevron.color = OMKTheme.Accent;
                it.Chevron.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                it.Chevron.raycastTarget = false;

                it.Group = it.Root.gameObject.AddComponent<CanvasGroup>();
                var click = it.Root.gameObject.AddComponent<ItemClick>();
                click.Owner = this;
                click.Index = i;
                _items[i] = it;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _anim += dt;
            if (!_dragging)
            {
                float k = 1f - Mathf.Exp(-11f * dt);
                _scroll += (_target - _scroll) * k;
                if (Mathf.Abs(_target - _scroll) < 0.001f)
                    _scroll = _target;
            }
            Focused = _items.Length > 0
                ? Mathf.Clamp(Mathf.RoundToInt(_scroll), 0, _items.Length - 1)
                : 0;
            Layout();
        }

        void Layout()
        {
            for (int i = 0; i < _items.Length; i++)
            {
                float off = i - _scroll;
                float a = Mathf.Abs(off);
                float vis = Mathf.Clamp01(1f - a / VisibleRange);

                // Wheel curvature: compress spacing as |off| grows; the
                // wheel's focus point sits above the viewport's middle.
                float y = _focusOffset - Mathf.Sign(off) * Pitch * Mathf.Pow(a, Curve);
                float scale = Mathf.Lerp(0.70f, 1f, Mathf.Pow(vis, 0.6f));
                float tilt = Mathf.Clamp(off * SpreadDeg, -70f, 70f);
                bool focused = i == Focused;

                float pulse = focused ? 1f + Mathf.Sin(_anim * 3.2f) * 0.022f : 1f;
                _items[i].Root.anchoredPosition = new Vector2(0f, y);
                _items[i].Root.localScale = new Vector3(scale * pulse, scale * pulse, 1f);
                _items[i].Root.localRotation = Quaternion.Euler(tilt, 0f, 0f);
                _items[i].Group.alpha = Mathf.Clamp01(vis * 1.25f);
                _items[i].Group.blocksRaycasts = vis > 0.25f;

                float dim = _entries[i].Dim ? 0.45f : 1f;
                float glowA = focused ? 0.20f + Mathf.Sin(_anim * 3.2f) * 0.08f : 0f;
                var gc = _items[i].Glow.color; gc.a = glowA; _items[i].Glow.color = gc;
                _items[i].Frame.color = focused
                    ? OMKTheme.Accent
                    : OMKTheme.Stroke;
                Color barBase = _entries[i].BarTint.a > 0f ? _entries[i].BarTint : OMKTheme.Accent;
                _items[i].Bar.color = focused ? barBase : barBase * 0.6f;
                _items[i].Chevron.color = focused ? OMKTheme.Accent : OMKTheme.TextDisabled;
                _items[i].Label.color = OMKTheme.TextPrimary * dim;
                _items[i].Sub.color = OMKTheme.TextSecondary * dim;
                _items[i].ChipImg.color = _entries[i].ChipBg;
                bool hasChip = !string.IsNullOrEmpty(_items[i].Chip.text);
                _items[i].ChipImg.enabled = hasChip;
                _items[i].Chip.enabled = hasChip;
                // Dark text on light chips, light text on dark ones.
                Color cb = _entries[i].ChipBg;
                _items[i].Chip.color = (cb.r * 0.3f + cb.g * 0.6f + cb.b * 0.1f) > 0.45f
                    ? OMKTheme.Bg
                    : OMKTheme.TextPrimary;
            }

            // Draw order: furthest first so the focused card sits on top.
            // Rank = how many items are further away — O(n²), n ≤ 8.
            for (int i = 0; i < _items.Length; i++)
            {
                float ai = Mathf.Abs(i - _scroll);
                int rank = 0;
                for (int j = 0; j < _items.Length; j++)
                    if (j != i && Mathf.Abs(j - _scroll) > ai)
                        rank++;
                _items[i].Root.SetSiblingIndex(rank);
            }
        }

        // ── Drag → spin ─────────────────────────────────────────────

        public void OnBeginDrag(PointerEventData e) { _dragging = true; _vel = 0f; }

        public void OnDrag(PointerEventData e)
        {
            float scale = 1f;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.scaleFactor > 0f)
                scale = canvas.scaleFactor;
            float dItems = e.delta.y / (Pitch * scale);
            _scroll = Mathf.Clamp(_scroll + dItems, -0.6f, _items.Length - 1 + 0.6f);
            _vel = Mathf.Lerp(_vel, dItems, 0.4f);
            _target = Mathf.Round(_scroll);
        }

        public void OnEndDrag(PointerEventData e)
        {
            _dragging = false;
            float fling = _vel * 6f; // carry a little momentum
            _target = Mathf.Clamp(Mathf.Round(_scroll + fling), 0, _items.Length - 1);
        }

        /// <summary>Live-update an entry's mutable fields (list screens refresh data at Hz rates).</summary>
        public void SetEntry(int i, string label, string sub, string chip, Color chipBg, bool dim)
        {
            _entries[i].Label = label;
            _entries[i].Sub = sub;
            _entries[i].Chip = chip;
            _entries[i].ChipBg = chipBg;
            _entries[i].Dim = dim;
            _items[i].Label.text = label;
            _items[i].Sub.text = sub;
            _items[i].Chip.text = chip;
        }

        /// <summary>How many cards the wheel holds.</summary>
        public int Count => _items.Length;

        /// <summary>
        /// Rebuilds the wheel with a new entry set — for dynamic lists
        /// whose membership changes (deploy/collect/session reset).
        /// Live text churn should use SetEntry instead (no rebuild).
        /// </summary>
        public void SetEntries(Entry[] entries)
        {
            if (_items != null)
                for (int i = 0; i < _items.Length; i++)
                    if (_items[i].Root != null)
                        Destroy(_items[i].Root.gameObject);
            _entries = entries;
            BuildItems(_viewport, entries);
            _scroll = _target = Mathf.Clamp(Mathf.RoundToInt(_scroll), 0, Mathf.Max(0, entries.Length - 1));
        }

        /// <summary>Target string of the currently focused card ("" when none).</summary>
        public string FocusedTarget => _entries.Length > 0 ? _entries[Focused].Target : null;

        void ItemClicked(int index)
        {
            if (index == Focused)
            {
                OMKSound.Play(OMKSound.Sfx.Click, 0.8f);
                _onPick?.Invoke(_entries[index].Target);
            }
            else
            {
                _target = index;
                OMKSound.Play(OMKSound.Sfx.NavForward, 0.35f);
            }
        }

        sealed class ItemClick : MonoBehaviour, IPointerClickHandler
        {
            public MenuCarousel Owner;
            public int Index;
            public void OnPointerClick(PointerEventData e) => Owner.ItemClicked(Index);
        }
    }
}

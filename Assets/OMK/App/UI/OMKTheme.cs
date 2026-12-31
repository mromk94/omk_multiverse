using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Shared visual system for all OMK screens: palette, type scale,
    /// spacing and the shape builders every screen composes from. Central
    /// so a restyle edits one file. uGUI, all code-built — no prefabs.
    ///
    /// Direction: premium futuristic spatial HUD — deep blue-black panels,
    /// one restrained orange accent, white typography, thin strokes and
    /// geometric (diamond/ring) motifs.
    /// </summary>
    public static class OMKTheme
    {
        // ── Palette ─────────────────────────────────────────────────
        public static readonly Color Bg = new Color(0.035f, 0.047f, 0.066f, 1f);
        public static readonly Color Scrim = new Color(0.012f, 0.018f, 0.028f, 0.80f);
        public static readonly Color Panel = new Color(0.070f, 0.094f, 0.130f, 0.96f);
        public static readonly Color PanelSoft = new Color(0.095f, 0.125f, 0.170f, 0.94f);
        public static readonly Color Stroke = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color Accent = new Color(1.00f, 0.478f, 0.102f, 1f);   // #FF7A1A
        public static readonly Color AccentSoft = new Color(1.00f, 0.478f, 0.102f, 0.16f);
        public static readonly Color AccentBright = new Color(1.00f, 0.630f, 0.270f, 1f);
        public static readonly Color AccentDim = new Color(0.55f, 0.30f, 0.13f, 1f);
        public static readonly Color TextPrimary = new Color(0.96f, 0.97f, 0.98f, 1f);
        public static readonly Color TextSecondary = new Color(0.58f, 0.65f, 0.71f, 1f);
        public static readonly Color TextDisabled = new Color(0.34f, 0.38f, 0.43f, 1f);
        public static readonly Color Ok = new Color(0.30f, 0.85f, 0.52f, 1f);
        public static readonly Color Danger = new Color(1.00f, 0.36f, 0.36f, 1f);
        public static readonly Color Info = new Color(0.40f, 0.72f, 0.95f, 1f);

        // ── Type scale (720×1576 reference) ─────────────────────────
        public const int Caption = 20;
        public const int Body = 26;
        public const int Label = 30;
        public const int Heading = 42;
        public const int Display = 86;

        // ── Spacing scale ───────────────────────────────────────────
        public const float S1 = 8f;
        public const float S2 = 16f;
        public const float S3 = 24f;
        public const float S4 = 32f;
        public const float Margin = 28f;

        // ── Resources ───────────────────────────────────────────────
        static Sprite _knob;
        static Sprite _box;
        static Sprite _arrow;
        static Sprite _navChevron;
        static Sprite _trailStrip;
        static Sprite _glass;
        static Sprite _frame;
        static Sprite _fade;
        static Sprite _grid;
        static TMP_FontAsset _font;
        static bool _fontResolved;

        /// <summary>Filled circle — dots, radar blips, ring bases. Procedural (Unity 6 dropped the legacy UI/Skin PSDs).</summary>
        public static Sprite Knob => _knob != null ? _knob : _knob = MakeCircleSprite();

        /// <summary>Rounded-rect — panels, chips, buttons.</summary>
        public static Sprite Box => _box != null ? _box : _box = MakeBoxSprite();

        /// <summary>Down chevron — direction indicators (rotate for other directions).</summary>
        public static Sprite Arrow => _arrow != null ? _arrow : _arrow = MakeArrowSprite();

        /// <summary>Refined thin-stroke chevron with a soft halo — apex at bottom-centre
        /// (same convention as <see cref="Arrow"/>). Tint for nav guidance.</summary>
        public static Sprite NavChevron => _navChevron != null ? _navChevron : _navChevron = MakeNavChevronSprite();

        /// <summary>Directional line strip — bright at texture-bottom, fading up,
        /// soft side edges. Stretched into a luminous guide rail.</summary>
        public static Sprite TrailStrip => _trailStrip != null ? _trailStrip : _trailStrip = MakeTrailStripSprite();

        /// <summary>Frosted-glass fill — vertical light gradient inside a rounded rect (tint white).</summary>
        public static Sprite Glass => _glass != null ? _glass : _glass = MakeGlassSprite();

        /// <summary>Rounded-rect border only — transparent fill; tint for card outlines.</summary>
        public static Sprite Frame => _frame != null ? _frame : _frame = MakeFrameSprite();

        /// <summary>Linear alpha gradient — opaque at top, clear at bottom (tint for fades).</summary>
        public static Sprite Fade => _fade != null ? _fade : _fade = MakeFadeSprite();

        /// <summary>Spatial lattice — thin grid lines baked for a 720×1584 canvas (tint for HUD overlay).</summary>
        public static Sprite Grid => _grid != null ? _grid : _grid = MakeGridSprite();

        static Sprite Bake(Texture2D tex, int w, int h, Vector4 border)
        {
            tex.hideFlags = HideFlags.HideAndDontSave;
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        static Sprite MakeCircleSprite()
        {
            const int n = 64;
            float c = (n - 1) * 0.5f, r = n * 0.5f - 1f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, n, n, Vector4.zero);
        }

        static Sprite MakeBoxSprite()
        {
            const int n = 48; const float r = 12f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // signed distance to rounded-rect (sharp corners clamp to radius box)
                float dx = Mathf.Max(Mathf.Abs(x - (n - 1) * 0.5f) - (n * 0.5f - r - 1f), 0f);
                float dy = Mathf.Max(Mathf.Abs(y - (n - 1) * 0.5f) - (n * 0.5f - r - 1f), 0f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, n, n, new Vector4(16f, 16f, 16f, 16f));
        }

        static Sprite MakeArrowSprite()
        {
            const int w = 64, h = 48; const float stroke = 9f;
            var px = new Color32[w * h];
            // chevron: apex at bottom-centre, arms to top corners
            var a = new Vector2(w * 0.5f, 6f);
            var b = new Vector2(4f, h - 6f);
            var c2 = new Vector2(w - 4f, h - 6f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x, y);
                float d = Mathf.Min(DistToSeg(p, b, a), DistToSeg(p, a, c2));
                byte al = (byte)(Mathf.Clamp01(stroke * 0.5f + 0.75f - d) * 255f);
                px[y * w + x] = new Color32(255, 255, 255, al);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, w, h, Vector4.zero);
        }

        /// <summary>
        /// Thin luminous chevron: a crisp 3px core wrapped in a ~10px soft
        /// halo, apex at bottom-centre. Drawn finer than <see cref="Arrow"/>
        /// so it reads as a light trace rather than a solid arrowhead.
        /// </summary>
        static Sprite MakeNavChevronSprite()
        {
            const int w = 96, h = 72;
            const float core = 1.5f, halo = 9f;
            var px = new Color32[w * h];
            var apex = new Vector2(w * 0.5f, 10f);
            var left = new Vector2(14f, h - 10f);
            var right = new Vector2(w - 14f, h - 10f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector2(x, y);
                float d = Mathf.Min(DistToSeg(p, left, apex), DistToSeg(p, apex, right));
                float coreA = Mathf.Clamp01(core + 0.75f - d);
                float haloA = Mathf.Clamp01(halo - d) * 0.30f;
                byte a = (byte)(Mathf.Clamp01(coreA + haloA * (1f - coreA)) * 255f);
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, w, h, Vector4.zero);
        }

        /// <summary>
        /// Guide-rail strip: opaque at texture-bottom (near end when mapped
        /// by the trail's 90° tilt), fading to clear at the top, with a
        /// smooth side falloff so the line edges never aliased-step.
        /// </summary>
        static Sprite MakeTrailStripSprite()
        {
            const int w = 16, h = 64;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = y / (float)(h - 1);            // 0 near → 1 far
                float u = Mathf.Abs(x - (w - 1) * 0.5f) / ((w - 1) * 0.5f);
                float side = Mathf.Pow(Mathf.Clamp01(1f - u), 1.6f);
                float len = v * v;                       // bright near → clear far
                byte a = (byte)(side * len * 255f);
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, w, h, Vector4.zero);
        }

        static float RoundedRectDist(int x, int y, int n, float r)
        {
            float dx = Mathf.Max(Mathf.Abs(x - (n - 1) * 0.5f) - (n * 0.5f - r - 1f), 0f);
            float dy = Mathf.Max(Mathf.Abs(y - (n - 1) * 0.5f) - (n * 0.5f - r - 1f), 0f);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// Frosted-glass tile: brighter sheen at the top fading down, plus a
        /// faint interior glow — alpha baked so a white Image reads as glass.
        /// </summary>
        static Sprite MakeGlassSprite()
        {
            const int n = 48; const float r = 12f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = RoundedRectDist(x, y, n, r);
                float inside = Mathf.Clamp01(r - d);
                float v = y / (float)(n - 1);                     // 0 bottom → 1 top
                float grad = 0.16f * v + 0.045f;                  // sheen falls toward bottom
                px[y * n + x] = new Color32(255, 255, 255, (byte)(inside * grad * 255f));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, n, n, new Vector4(16f, 16f, 16f, 16f));
        }

        /// <summary>Border-only rounded rect — transparent interior, 2px stroke.</summary>
        static Sprite MakeFrameSprite()
        {
            const int n = 48; const float r = 12f; const float stroke = 2.2f;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = RoundedRectDist(x, y, n, r);
                float ring = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - stroke) + 1f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(ring * 255f));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, n, n, new Vector4(18f, 18f, 18f, 18f));
        }

        static Sprite MakeFadeSprite()
        {
            const int n = 16;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                byte a = (byte)(Mathf.Clamp01(y / (float)(n - 1)) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, n, n, Vector4.zero);
        }

        /// <summary>
        /// Faint perspective-aid lattice for the camera HUD: ~88px cells,
        /// 2px strokes, slightly stronger lines through the centre so the
        /// middle of the view reads as the "boresight" cell.
        /// </summary>
        static Sprite MakeGridSprite()
        {
            const int w = 720, h = 1584, cell = 88, stroke = 2;
            var px = new Color32[w * h];
            int cx = w / 2, cy = h / 2;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool v = (x % cell) < stroke || ((x + 1) % cell) == 0;
                bool hz = (y % cell) < stroke || ((y + 1) % cell) == 0;
                bool major = Mathf.Abs(x - cx) < stroke || Mathf.Abs(y - cy) < stroke;
                byte a = major ? (byte)70 : (v || hz) ? (byte)34 : (byte)0;
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, w, h, Vector4.zero);
        }

        static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        public static TMP_FontAsset Font
        {
            get
            {
                if (_fontResolved)
                    return _font;
                _font = TMPro.TMP_Settings.defaultFontAsset;
                if (_font == null)
                    _font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                _fontResolved = true;
                return _font;
            }
        }

        // ── Geometry helpers ────────────────────────────────────────

        /// <summary>Anchored rect child of <paramref name="parent"/>.</summary>
        public static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = aMin;
            rect.anchorMax = aMax;
            rect.offsetMin = offMin;
            rect.offsetMax = offMax;
            return rect;
        }

        /// <summary>Anchored rect inset by margins on all four sides.</summary>
        public static RectTransform Inset(Transform parent, string name, float left, float top, float right, float bottom)
        {
            return Rect(parent, name, Vector2.zero, Vector2.one,
                new Vector2(left, bottom), new Vector2(-right, -top));
        }

        /// <summary>Anchored rect pinned to the top edge: full width, fixed height.</summary>
        public static RectTransform TopBar(Transform parent, string name, float top, float height)
        {
            return Rect(parent, name, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -top - height), new Vector2(0f, -top));
        }

        /// <summary>Centered fixed-size rect.</summary>
        public static RectTransform Center(Transform parent, string name, float x, float y, float w, float h)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x - w * 0.5f, y - h * 0.5f), new Vector2(x + w * 0.5f, y + h * 0.5f));
            return rect;
        }

        // ── Widget builders ─────────────────────────────────────────

        /// <summary>Full-stretch Image (panel backdrop). Set raycastTarget=false for decor.</summary>
        public static Image Backdrop(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            return img;
        }

        /// <summary>Anchored Image of any sprite/color.</summary>
        public static Image SpriteImage(Transform parent, string name, Sprite sprite,
            Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color color, bool raycast = false)
        {
            RectTransform rect = Rect(parent, name, aMin, aMax, offMin, offMax);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>Filled circle of fixed pixel size centered at (x, y).</summary>
        public static Image Circle(Transform parent, string name, float x, float y, float diameter, Color color)
        {
            RectTransform rect = Center(parent, name, x, y, diameter, diameter);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = Knob;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Ring outline: an outer colored circle with a smaller hole circle
        /// stacked on top (the hole shows whatever is behind the ring's
        /// parent — keep both children under one container).
        /// </summary>
        public static RectTransform Ring(Transform parent, string name, float x, float y,
            float diameter, float thickness, Color color, Color holeColor)
        {
            RectTransform root = Center(parent, name, x, y, diameter, diameter);
            // Opaque interior — painted first so the band stays on top.
            // A transparent hole asks for a TRUE ring (no disc fill).
            if (holeColor.a > 0.5f)
            {
                RectTransform hole = Center(root, "Hole", 0f, 0f, diameter - thickness * 2f, diameter - thickness * 2f);
                var holeImg = hole.gameObject.AddComponent<Image>();
                holeImg.sprite = Knob;
                holeImg.color = holeColor;
                holeImg.raycastTarget = false;
            }

            var band = root.gameObject.AddComponent<Image>();
            band.sprite = RingSpriteFor(diameter, thickness);
            band.color = color;
            band.raycastTarget = false;
            return root;
        }

        static readonly Dictionary<int, Sprite> _ringSprites = new Dictionary<int, Sprite>();

        /// <summary>
        /// True ring band baked near display size — the interior is real
        /// transparency, so thin rings over live video stay hollow (the
        /// two-circle composite could only occlude with an opaque hole).
        /// Cached per (diameter bucket × band px).
        /// </summary>
        static Sprite RingSpriteFor(float diameter, float thickness)
        {
            int n = Mathf.Clamp((Mathf.RoundToInt(diameter) + 15) / 32 * 32, 64, 512);
            int bandPx = Mathf.Clamp(Mathf.RoundToInt(thickness), 1, 64);
            int key = n * 1024 + bandPx;
            if (_ringSprites.TryGetValue(key, out Sprite s)) return s;
            s = MakeRingSprite(n, bandPx);
            _ringSprites[key] = s;
            return s;
        }

        static Sprite MakeRingSprite(int n, int bandPx)
        {
            float c = (n - 1) * 0.5f, r = n * 0.5f - 1f;
            float inner = r - bandPx;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(Mathf.Clamp01(d - inner) * Mathf.Clamp01(r - d) * 255f);
                px[y * n + x] = new Color32(255, 255, 255, a);
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            return Bake(tex, n, n, Vector4.zero);
        }

        /// <summary>Radial-360 fill ring used for progress; set fillAmount 0..1.</summary>
        public static Image ProgressRing(Transform parent, string name, float x, float y, float diameter, Color color)
        {
            RectTransform rect = Center(parent, name, x, y, diameter, diameter);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = Knob;
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = 0f;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Thin horizontal rule.</summary>
        public static Image HRule(Transform parent, string name, float left, float top, float right, float thickness = 2f)
        {
            RectTransform rect = Rect(parent, name, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(left, -top - thickness), new Vector2(-right, -top));
            var img = rect.gameObject.AddComponent<Image>();
            img.color = Stroke;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Diamond outline built from four thin bars under a 45°-rotated parent.</summary>
        public static RectTransform DiamondFrame(Transform parent, string name, float x, float y,
            float size, float thickness, Color color)
        {
            RectTransform root = Center(parent, name, x, y, size, size);
            root.localEulerAngles = new Vector3(0f, 0f, 45f);
            float half = size * 0.5f;
            Bar(root, "T", 0f, half - thickness * 0.5f, size, thickness, color);            // top edge
            Bar(root, "B", 0f, -half + thickness * 0.5f, size, thickness, color);           // bottom edge
            VBar(root, "L", -half + thickness * 0.5f, 0f, thickness, size, color);          // left edge
            VBar(root, "R", half - thickness * 0.5f, 0f, thickness, size, color);           // right edge
            return root;
        }

        /// <summary>Solid diamond (rotated square).</summary>
        public static Image Diamond(Transform parent, string name, float x, float y, float size, Color color)
        {
            RectTransform rect = Center(parent, name, x, y, size, size);
            rect.localEulerAngles = new Vector3(0f, 0f, 45f);
            var img = rect.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Image Bar(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            RectTransform rect = Center(parent, name, x, y, w, h);
            var img = rect.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static Image VBar(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            return Bar(parent, name, x, y, w, h, color);
        }

        /// <summary>Horizontal bar image — progress tracks and dividers.</summary>
        public static Image HBar(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            return Bar(parent, name, x, y, w, h, color);
        }

        /// <summary>TextMeshPro label.</summary>
        public static TMP_Text Text(Transform parent, string name, string content, int size,
            TextAlignmentOptions align, Color color, FontStyles style = FontStyles.Normal, float charSpacing = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            var text = go.AddComponent<TextMeshProUGUI>();
            if (Font != null)
                text.font = Font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.fontStyle = style;
            if (charSpacing != 0f)
                text.characterSpacing = charSpacing;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Anchored TMP label.</summary>
        public static TMP_Text TextAt(Transform parent, string name, string content, Vector2 aMin, Vector2 aMax,
            Vector2 offMin, Vector2 offMax, int size, TextAlignmentOptions align, Color color,
            FontStyles style = FontStyles.Normal, float charSpacing = 0f)
        {
            TMP_Text text = Text(parent, name, content, size, align, color, style, charSpacing);
            var rect = (RectTransform)text.transform;
            rect.anchorMin = aMin;
            rect.anchorMax = aMax;
            rect.offsetMin = offMin;
            rect.offsetMax = offMax;
            return text;
        }

        /// <summary>
        /// Standard button: rounded panel + centered label, tinted
        /// transitions. Returns the Button; label exposed via out param.
        /// </summary>
        public static Button Button(Transform parent, string name, string labelText,
            Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, bool primary, out TMP_Text label)
        {
            RectTransform rect = Rect(parent, name, aMin, aMax, offMin, offMax);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = Box;
            img.type = Image.Type.Sliced;
            img.color = primary ? Accent : PanelSoft;
            img.raycastTarget = true;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.fadeDuration = 0.12f;
            colors.normalColor = Color.white;
            colors.highlightedColor = primary ? new Color(1f, 0.9f, 0.8f, 1f) : new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = primary ? new Color(0.8f, 0.8f, 0.8f, 1f) : new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.55f);
            button.colors = colors;

            label = Text(rect, "Label", labelText, Body,
                TextAlignmentOptions.Center,
                primary ? new Color(0.10f, 0.07f, 0.04f, 1f) : TextPrimary,
                FontStyles.Bold, 2f);
            StretchFill(label.rectTransform);
            return button;
        }

        /// <summary>Small pill: rounded chip bg + centered caption label.</summary>
        public static RectTransform Chip(Transform parent, string name, Vector2 anchorPos,
            float width, float height, Color bg, string text, Color fg, out TMP_Text label)
        {
            RectTransform rect = Center(parent, name, anchorPos.x, anchorPos.y, width, height);
            var img = rect.gameObject.AddComponent<Image>();
            img.sprite = Box;
            img.type = Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = false;

            label = Text(rect, "Text", text, Caption, TextAlignmentOptions.Center, fg, FontStyles.Bold, 1.5f);
            StretchFill(label.rectTransform);
            return rect;
        }

        /// <summary>
        /// Standard screen header: ghost back button ("‹" arrow glyph) top
        /// left + screen title. Returns header root; right slot for chips.
        /// </summary>
        public static RectTransform Header(Transform screen, string title, out Button back, out TMP_Text titleText)
        {
            RectTransform header = TopBar(screen, "Header", 0f, 104f);

            RectTransform backRect = Rect(header, "Back", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(Margin, 18f), new Vector2(Margin + 148f, -18f));
            var backImg = backRect.gameObject.AddComponent<Image>();
            backImg.sprite = Box;
            backImg.type = Image.Type.Sliced;
            backImg.color = PanelSoft;
            backImg.raycastTarget = true;
            back = backRect.gameObject.AddComponent<Button>();
            back.targetGraphic = backImg;
            var bc = back.colors;
            bc.fadeDuration = 0.12f;
            bc.normalColor = Color.white;
            bc.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            bc.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            bc.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            back.colors = bc;
            TMP_Text backLabel = Text(backRect, "Label", "< BACK", Body, TextAlignmentOptions.Center, TextPrimary, FontStyles.Bold, 1f);
            StretchFill(backLabel.rectTransform);

            titleText = TextAt(header, "Title", title,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(Margin + 160f, 0f), new Vector2(-Margin, 0f),
                Label, TextAlignmentOptions.MidlineLeft, TextPrimary, FontStyles.Bold, 4f);
            return header;
        }

        /// <summary>
        /// Uniform ORACLE voice strip — slim SignalTicker (chip + slow
        /// marquee) so the narrator reads identically on every screen.
        /// Caller provides the positioned rect.
        /// </summary>
        public static SignalTicker OracleStrip(RectTransform rect)
            => SignalTicker.Attach(rect, "ORACLE", chipW: 116f, fontSize: Caption, speed: 38f);

        /// <summary>Modal card: centered fixed panel + accent top rule.</summary>
        public static RectTransform ModalCard(Transform screen, float width, float height)
        {
            RectTransform card = Center(screen, "Card", 0f, 0f, width, height);
            var img = card.gameObject.AddComponent<Image>();
            img.sprite = Box;
            img.type = Image.Type.Sliced;
            img.color = Panel;
            img.raycastTarget = true;

            // accent top rule
            RectTransform rule = Rect(card, "AccentRule", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -6f), Vector2.zero);
            var ruleImg = rule.gameObject.AddComponent<Image>();
            ruleImg.color = Accent;
            ruleImg.raycastTarget = false;
            return card;
        }

        public static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // ── HUD dressing ────────────────────────────────────────────

        /// <summary>
        /// HUD framing for full-bleed camera screens: four L-corner
        /// brackets + a thin edge frame just inside the safe margin.
        /// </summary>
        public static void HudFrame(Transform screen, float inset = 20f, float arm = 34f, float thickness = 3f)
        {
            Color c = new Color(Accent.r, Accent.g, Accent.b, 0.55f);
            // corners: (x sign, y sign)
            CornerBracket(screen, "CTL", -1f, 1f, inset, arm, thickness, c);
            CornerBracket(screen, "CTR", 1f, 1f, inset, arm, thickness, c);
            CornerBracket(screen, "CBL", -1f, -1f, inset, arm, thickness, c);
            CornerBracket(screen, "CBR", 1f, -1f, inset, arm, thickness, c);
        }

        static void CornerBracket(Transform parent, string name, float sx, float sy, float inset, float arm, float thickness, Color color)
        {
            Vector2 anchor = new Vector2(sx < 0f ? 0f : 1f, sy < 0f ? 0f : 1f);
            RectTransform root = Rect(parent, name, anchor, anchor,
                new Vector2(sx * inset, sy * inset), new Vector2(sx * (inset + arm), sy * (inset + arm)));
            // normalize negative sizes — use offset ordering
            root.offsetMin = new Vector2(Mathf.Min(sx * inset, sx * (inset + arm)), Mathf.Min(sy * inset, sy * (inset + arm)));
            root.offsetMax = new Vector2(Mathf.Max(sx * inset, sx * (inset + arm)), Mathf.Max(sy * inset, sy * (inset + arm)));

            RectTransform h = Rect(root, "H", new Vector2(0f, sy < 0f ? 0f : 1f), new Vector2(1f, sy < 0f ? 0f : 1f),
                new Vector2(0f, sy < 0f ? 0f : -thickness), new Vector2(0f, sy < 0f ? thickness : 0f));
            var hImg = h.gameObject.AddComponent<Image>();
            hImg.color = color; hImg.raycastTarget = false;

            RectTransform v = Rect(root, "V", new Vector2(sx < 0f ? 0f : 1f, 0f), new Vector2(sx < 0f ? 0f : 1f, 1f),
                new Vector2(sx < 0f ? 0f : -thickness, 0f), new Vector2(sx < 0f ? thickness : 0f, 0f));
            var vImg = v.gameObject.AddComponent<Image>();
            vImg.color = color; vImg.raycastTarget = false;
        }

        /// <summary>Thin accent hairline centered — scanner sweep bars etc.</summary>
        public static RectTransform Scanline(Transform parent, string name, Color color)
        {
            RectTransform rect = Center(parent, name, 0f, 0f, 9999f, 2f);
            var img = rect.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return rect;
        }

        /// <summary>Ring of small tick marks — rotating decoration (parent spins, ticks stay put).</summary>
        public static RectTransform TickRing(Transform parent, string name, float x, float y,
            float diameter, int ticks, float tickW, float tickH, Color color)
        {
            RectTransform root = Center(parent, name, x, y, diameter, diameter);
            for (int i = 0; i < ticks; i++)
            {
                float a = i * (360f / ticks) * Mathf.Deg2Rad;
                RectTransform t = Center(root, "T" + i,
                    Mathf.Cos(a) * (diameter * 0.5f - tickH * 0.5f), Mathf.Sin(a) * (diameter * 0.5f - tickH * 0.5f),
                    tickW, tickH);
                t.localEulerAngles = new Vector3(0f, 0f, a * Mathf.Rad2Deg - 90f);
                var img = t.gameObject.AddComponent<Image>();
                img.color = color;
                img.raycastTarget = false;
            }
            return root;
        }

        // ── State colors ────────────────────────────────────────────

        /// <summary>Accent color family for a discovery state.</summary>
        public static Color StateColor(OMK.Hunt.DiscoveryState state)
        {
            switch (state)
            {
                case OMK.Hunt.DiscoveryState.Nearby: return Info;
                case OMK.Hunt.DiscoveryState.Discoverable: return Accent;
                case OMK.Hunt.DiscoveryState.ClaimPending: return AccentBright;
                case OMK.Hunt.DiscoveryState.Collected: return Ok;
                default: return TextDisabled;
            }
        }

        public static string StateLabel(OMK.Hunt.DiscoveryState state)
        {
            switch (state)
            {
                case OMK.Hunt.DiscoveryState.Hidden: return "HIDDEN";
                case OMK.Hunt.DiscoveryState.Nearby: return "NEARBY";
                case OMK.Hunt.DiscoveryState.Discoverable: return "REVEALED";
                case OMK.Hunt.DiscoveryState.ClaimPending: return "CLAIMING";
                case OMK.Hunt.DiscoveryState.Collected: return "CLAIMED";
                default: return state.ToString().ToUpperInvariant();
            }
        }
    }
}

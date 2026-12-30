using System.Collections.Generic;
using UnityEngine;

namespace OMK.App.Story
{
    /// <summary>
    /// Original code-drawn cover motifs — one per storyline, baked once into
    /// small sprites in the world's accent colour. No stock imagery: each
    /// pattern references the world's visual idiom (Ananse web, Kemet sun
    /// disc, Zimbabwe chevron masonry, Tifinagh zigzag…) without copying
    /// any real artefact.
    /// </summary>
    public static class StorylineArt
    {
        const int W = 288, H = 160;
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

        public static Sprite For(Storyline s)
        {
            if (s == null) return null;
            Sprite spr;
            if (_cache.TryGetValue(s.Id, out spr)) return spr;

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color[W * H];
            var clear = new Color(0f, 0f, 0f, 0f);
            for (int i = 0; i < px.Length; i++) px[i] = clear;

            Color a = s.Accent;
            Color dim = new Color(a.r, a.g, a.b, 0.55f);
            switch (s.Id)
            {
                case "ife":       Ife(px, a, dim); break;
                case "ananse":    Web(px, a, dim); break;
                case "kemet":     Sun(px, a, dim); break;
                case "atlas":     Zigzag(px, a, dim); break;
                case "makeda":    Stars(px, a, dim); break;
                case "kirinyaga": Peak(px, a, dim); break;
                case "trickster": Tracks(px, a, dim); break;
                case "zimbabwe":  Chevron(px, a, dim); break;
                default:          Chevron(px, a, dim); break;
            }

            tex.SetPixels(px);
            tex.Apply(false, true);
            spr = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
            _cache[s.Id] = spr;
            return spr;
        }

        // ── Primitives ──────────────────────────────────────────────

        static void Dot(Color[] px, int x, int y, int r, Color c)
        {
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r * r) continue;
                    int xx = x + dx, yy = y + dy;
                    if (xx >= 0 && xx < W && yy >= 0 && yy < H) px[yy * W + xx] = c;
                }
        }

        static void Line(Color[] px, float x0, float y0, float x1, float y1, Color c, int th = 2)
        {
            int steps = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0)));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : (float)i / steps;
                Dot(px, Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), Mathf.RoundToInt(Mathf.Lerp(y0, y1, t)), th, c);
            }
        }

        static void Circle(Color[] px, int cx, int cy, int r, Color c, int th = 2)
        {
            for (int i = 0; i < 360; i += 2)
            {
                float rad = i * Mathf.Deg2Rad;
                Dot(px, cx + Mathf.RoundToInt(Mathf.Cos(rad) * r), cy + Mathf.RoundToInt(Mathf.Sin(rad) * r), th, c);
            }
        }

        // ── Motifs ──────────────────────────────────────────────────

        /// <summary>Ilé-Ifẹ̀ — cast-bronze concentric terraces rising from the base.</summary>
        static void Ife(Color[] px, Color a, Color d)
        {
            for (int r = 130; r > 30; r -= 22)
            {
                Color c = (r / 22) % 2 == 0 ? a : d;
                for (int i = 200; i <= 340; i += 2) // upper-half arcs only
                {
                    float rad = i * Mathf.Deg2Rad;
                    Dot(px, W / 2 + Mathf.RoundToInt(Mathf.Cos(rad) * r), -10 + Mathf.RoundToInt(Mathf.Sin(rad) * r), 2, c);
                }
            }
            Line(px, 24, 12, W - 24, 12, a, 2);
        }

        /// <summary>Ananse — the web: radial spokes + two sagging chords.</summary>
        static void Web(Color[] px, Color a, Color d)
        {
            int cx = W / 2, cy = H / 2;
            for (int i = 0; i < 12; i++)
            {
                float rad = i * 30f * Mathf.Deg2Rad;
                Line(px, cx, cy, cx + Mathf.Cos(rad) * 190, cy + Mathf.Sin(rad) * 190, d, 1);
            }
            Circle(px, cx, cy, 26, a, 2);
            Circle(px, cx, cy, 52, d, 2);
            Circle(px, cx, cy, 78, a, 2);
            Dot(px, cx, cy, 5, a);
        }

        /// <summary>Kemet — solar disc with rays over a horizon line.</summary>
        static void Sun(Color[] px, Color a, Color d)
        {
            int cx = W / 2, cy = H / 2 + 8;
            Circle(px, cx, cy, 34, a, 3);
            for (int i = 0; i < 16; i++)
            {
                float rad = i * 22.5f * Mathf.Deg2Rad;
                Line(px, cx + Mathf.Cos(rad) * 44, cy + Mathf.Sin(rad) * 44,
                     cx + Mathf.Cos(rad) * 62, cy + Mathf.Sin(rad) * 62, i % 2 == 0 ? a : d, 2);
            }
            Line(px, 30, 24, W - 30, 24, d, 2);
        }

        /// <summary>Amazigh — Tifinagh-flavoured zigzag diamond band.</summary>
        static void Zigzag(Color[] px, Color a, Color d)
        {
            for (int row = 0; row < 3; row++)
            {
                int y = 40 + row * 40;
                Color c = row == 1 ? a : d;
                for (int x = 20; x < W - 40; x += 36)
                {
                    Line(px, x, y, x + 18, y + 14, c, 2);
                    Line(px, x + 18, y + 14, x + 36, y, c, 2);
                }
            }
            Dot(px, W / 2, H / 2 + 4, 5, a);
        }

        /// <summary>Makeda — Aksumite stela stripe + a field of stars.</summary>
        static void Stars(Color[] px, Color a, Color d)
        {
            Line(px, 52, 18, 52, H - 18, a, 4);
            Line(px, 66, 18, 66, H - 18, d, 2);
            int[][] pts = {
                new[]{110,110}, new[]{160,120}, new[]{210,96}, new[]{246,124},
                new[]{120,56},  new[]{172,66},  new[]{224,48}
            };
            foreach (var p in pts)
            {
                int x = p[0], y = p[1];
                Line(px, x - 8, y, x + 8, y, a, 2);
                Line(px, x, y - 8, x, y + 8, a, 2);
            }
        }

        /// <summary>Kirinyaga — the white peak and ascending path chevrons.</summary>
        static void Peak(Color[] px, Color a, Color d)
        {
            Line(px, 70, 30, W / 2, 118, a, 3);
            Line(px, W / 2, 118, W - 70, 30, a, 3);
            Line(px, 100, 30, W - 100, 30, d, 2);
            for (int i = 0; i < 3; i++)
            {
                int y = 46 + i * 22;
                Line(px, 40, y, 56, y + 12, d, 2);
                Line(px, 56, y + 12, 72, y, d, 2);
            }
        }

        /// <summary>Trickster — a curving trail of footprint pairs.</summary>
        static void Tracks(Color[] px, Color a, Color d)
        {
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                int x = Mathf.RoundToInt(30 + t * (W - 60));
                int y = Mathf.RoundToInt(30 + Mathf.Sin(t * Mathf.PI * 1.2f) * 46 + t * 30f);
                Dot(px, x, y, 4, i % 2 == 0 ? a : d);
                Dot(px, x + 10, y + (i % 2 == 0 ? 8 : -8), 4, i % 2 == 0 ? d : a);
            }
        }

        /// <summary>Great Zimbabwe — chevron masonry courses of the Great Enclosure.</summary>
        static void Chevron(Color[] px, Color a, Color d)
        {
            for (int row = 0; row < 4; row++)
            {
                int y = 26 + row * 30;
                Color c = row % 2 == 0 ? a : d;
                for (int x = 16 + (row % 2) * 14; x < W - 30; x += 28)
                {
                    Line(px, x, y, x + 14, y + 14, c, 2);
                    Line(px, x + 14, y + 14, x + 28, y, c, 2);
                }
            }
        }
    }
}

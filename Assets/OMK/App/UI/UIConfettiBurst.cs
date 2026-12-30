using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Lightweight confetti: a burst of small rotating rects/diamonds
    /// that pop outward, fall, spin and fade over ~1.4 s. Self-contained —
    /// attach via <see cref="Spawn"/> on any RectTransform; it parents the
    /// pieces to that rect and destroys itself when done. No textures,
    /// no particle system — just pooled images and one Update.
    /// </summary>
    public sealed class UIConfettiBurst : MonoBehaviour
    {
        const int Count = 42;
        const float Lifetime = 1.4f;

        sealed class Piece
        {
            public RectTransform Rect;
            public Image Img;
            public Vector2 Vel;
            public float Spin;
        }

        readonly List<Piece> _pieces = new List<Piece>(Count);
        float _t;

        /// <summary>Fire a burst centered in <paramref name="parent"/>.</summary>
        public static UIConfettiBurst Spawn(RectTransform parent)
        {
            var go = new GameObject("Confetti", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            OMKTheme.StretchFill(rect);
            var burst = go.AddComponent<UIConfettiBurst>();
            burst.SpawnPieces(rect);
            return burst;
        }

        void SpawnPieces(RectTransform parent)
        {
            Color[] palette = { OMKTheme.Accent, OMKTheme.AccentBright, OMKTheme.Ok, OMKTheme.Info, OMKTheme.TextPrimary };
            for (int i = 0; i < Count; i++)
            {
                float size = Random.Range(8f, 20f);
                RectTransform r = OMKTheme.Center(parent, "c" + i, 0f, 80f, size, size);
                var img = r.gameObject.AddComponent<Image>();
                img.color = palette[i % palette.Length];
                img.raycastTarget = false;
                if (i % 3 == 0)
                    r.localEulerAngles = new Vector3(0f, 0f, 45f); // diamonds in the mix

                float ang = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                float speed = Random.Range(300f, 700f);
                _pieces.Add(new Piece
                {
                    Rect = r,
                    Img = img,
                    Vel = new Vector2(Mathf.Cos(ang) * speed, Mathf.Sin(ang) * speed),
                    Spin = Random.Range(-540f, 540f)
                });
            }
        }

        void Update()
        {
            _t += Time.unscaledDeltaTime;
            float dt = Time.unscaledDeltaTime;
            float fade = Mathf.Clamp01(1f - _t / Lifetime);

            for (int i = 0; i < _pieces.Count; i++)
            {
                Piece p = _pieces[i];
                p.Vel += Vector2.down * 1400f * dt;          // gravity pull
                p.Vel *= 1f - 0.8f * dt;                      // air drag
                p.Rect.anchoredPosition += p.Vel * dt;
                Vector3 e = p.Rect.localEulerAngles;
                p.Rect.localEulerAngles = new Vector3(e.x, e.y, e.z + p.Spin * dt);
                var c = p.Img.color;
                p.Img.color = new Color(c.r, c.g, c.b, fade);
            }

            if (_t >= Lifetime)
                Destroy(gameObject);
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OMK.App
{
    /// <summary>
    /// Scrolling telemetry ticker — a marquee strip that carries the
    /// nearest-signal readout across the screen like a news crawl.
    /// Two text copies chase each other inside a RectMask2D so the loop
    /// is seamless; a pulsing accent chip anchors the left edge.
    /// Call <see cref="SetContent"/> each refresh — the strip flashes
    /// briefly when the payload changes.
    /// </summary>
    public sealed class SignalTicker : MonoBehaviour
    {
        const float Speed = 74f;    // px/s, in canvas units
        const float Gap = 90f;      // spacing between the two copies

        TMP_Text _a;
        TMP_Text _b;
        RectTransform _mask;
        Image _flash;
        Image _chipImg;
        string _content = "";
        float _scroll;
        float _period = 1f;
        float _anim;

        float _speed = Speed;
        int _fontSize = OMKTheme.Caption + 2;
        float _chipW = 148f;

        /// <summary>Builds the strip inside <paramref name="root"/> (bg + chip + masked marquee).</summary>
        public static SignalTicker Attach(RectTransform root, string chipText,
            float chipW = 148f, int fontSize = 0, float speed = Speed)
        {
            var bg = root.gameObject.AddComponent<Image>();
            bg.sprite = OMKTheme.Box;
            bg.type = Image.Type.Sliced;
            bg.color = OMKTheme.Panel;
            bg.raycastTarget = true;

            var ticker = root.gameObject.AddComponent<SignalTicker>();
            if (fontSize > 0)
                ticker._fontSize = fontSize;
            ticker._chipW = chipW;
            ticker._speed = speed;

            // Left accent block.
            RectTransform chip = OMKTheme.Rect(root, "Chip", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 6f), new Vector2(chipW, -6f));
            var chipImg = chip.gameObject.AddComponent<Image>();
            chipImg.sprite = OMKTheme.Box;
            chipImg.type = Image.Type.Sliced;
            chipImg.color = OMKTheme.Accent;
            chipImg.raycastTarget = false;
            OMKTheme.TextAt(chip, "Label", chipText, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero,
                OMKTheme.Caption, TextAlignmentOptions.Center, OMKTheme.Bg, FontStyles.Bold, 3f);

            // Masked marquee region to the right of the chip.
            RectTransform mask = OMKTheme.Rect(root, "Mask", new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(chipW + 12f, 0f), new Vector2(-12f, 0f));
            var maskImg = mask.gameObject.AddComponent<Image>();
            maskImg.color = new Color(0f, 0f, 0f, 0f);
            mask.gameObject.AddComponent<RectMask2D>();

            ticker._mask = mask;
            ticker._chipImg = chipImg;

            ticker._a = ticker.MakeLine(mask, "A");
            ticker._b = ticker.MakeLine(mask, "B");

            // Thin accent rule under the marquee — ticker chrome.
            var ruleGo = new GameObject("Rule", typeof(RectTransform));
            var ruleRect = (RectTransform)ruleGo.transform;
            ruleRect.SetParent(mask, false);
            ruleRect.anchorMin = new Vector2(0f, 0f);
            ruleRect.anchorMax = new Vector2(1f, 0f);
            ruleRect.sizeDelta = new Vector2(0f, 2f);
            ruleRect.anchoredPosition = new Vector2(0f, -1f);
            var ruleImg = ruleGo.AddComponent<Image>();
            ruleImg.color = OMKTheme.AccentDim;
            ruleImg.raycastTarget = false;

            var flashGo = new GameObject("Flash", typeof(RectTransform));
            var flashRect = (RectTransform)flashGo.transform;
            flashRect.SetParent(root, false);
            flashRect.anchorMin = Vector2.zero;
            flashRect.anchorMax = Vector2.one;
            flashRect.offsetMin = Vector2.zero;
            flashRect.offsetMax = Vector2.zero;
            ticker._flash = flashGo.AddComponent<Image>();
            ticker._flash.color = new Color(OMKTheme.Accent.r, OMKTheme.Accent.g, OMKTheme.Accent.b, 0f);
            ticker._flash.raycastTarget = false;
            return ticker;
        }

        TMP_Text MakeLine(RectTransform mask, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(mask, false);
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(2000f, 0f);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.font = OMKTheme.Font;
            tmp.fontSize = _fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.color = OMKTheme.TextPrimary;
            tmp.characterSpacing = 3f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>Swaps the crawl payload; brief accent flash on change.</summary>
        public void SetContent(string content)
        {
            if (content == _content)
                return;
            _content = content;
            _a.text = content;
            _b.text = content;
            _a.ForceMeshUpdate();
            _period = Mathf.Max(1f, _a.preferredWidth + Gap);
            var c = _flash.color;
            c.a = 0.22f;
            _flash.color = c;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _anim += dt;
            _scroll += _speed * dt;
            if (_scroll >= _period)
                _scroll -= _period;

            float x1 = -_scroll;
            float x2 = x1 + _period;
            _a.rectTransform.anchoredPosition = new Vector2(x1, 0f);
            _b.rectTransform.anchoredPosition = new Vector2(x2, 0f);

            // Chip glows; flash decays.
            _chipImg.color = Color.Lerp(OMKTheme.Accent, OMKTheme.AccentBright,
                0.5f + 0.5f * Mathf.Sin(_anim * 2.6f));
            var c = _flash.color;
            if (c.a > 0f)
            {
                c.a = Mathf.Max(0f, c.a - dt * 0.5f);
                _flash.color = c;
            }
        }
    }
}

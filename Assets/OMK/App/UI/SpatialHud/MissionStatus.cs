using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Minimal mission line, bottom-left: active storyline name, relics
    /// found, one hairline progress bar. Text updates at ~1Hz.
    /// </summary>
    public sealed class MissionStatus
    {
        readonly TMP_Text _mission, _count;
        readonly Image _fill;
        readonly CanvasGroup _group;
        float _refresh;

        public bool Visible = true; // HudOracle pref

        public MissionStatus(Transform parent)
        {
            var root = OMKTheme.Rect(parent, "MissionStatus",
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(OMKTheme.Margin, 240f), new Vector2(OMKTheme.Margin + 320f, 302f));
            _group = root.gameObject.AddComponent<CanvasGroup>();

            _mission = OMKTheme.TextAt(root, "Mission", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -30f), new Vector2(0f, -2f),
                OMKTheme.Caption - 4, TextAlignmentOptions.MidlineLeft,
                SpatialHud.Faint, FontStyles.Bold, 3f);
            _count = OMKTheme.TextAt(root, "Count", "",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -54f), new Vector2(0f, -30f),
                OMKTheme.Caption - 4, TextAlignmentOptions.MidlineLeft,
                SpatialHud.White, FontStyles.Bold, 2f);
            var track = OMKTheme.Rect(root, "Track",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 3f));
            var ti = track.gameObject.AddComponent<Image>();
            ti.color = new Color(1f, 1f, 1f, 0.10f);
            ti.raycastTarget = false;
            var fr = OMKTheme.Rect(track, "Fill", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero);
            _fill = fr.gameObject.AddComponent<Image>();
            _fill.sprite = OMKTheme.Box;
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.color = SpatialHud.Cyan;
            _fill.raycastTarget = false;
        }

        /// <summary>Refresh content at ~1Hz; visibility fades smoothly.</summary>
        public void Tick(float dt, string mission, int found, int total)
        {
            SpatialHud.FadeTo(_group, Visible ? 0.92f : 0f, 8f, dt);
            _refresh -= dt;
            if (_refresh > 0f) return;
            _refresh = 1f;
            _mission.text = mission;
            _count.text = total > 0
                ? found + " OF " + total + " RELICS FOUND"
                : "";
            _fill.fillAmount = total > 0 ? (float)found / total : 0f;
        }
    }
}

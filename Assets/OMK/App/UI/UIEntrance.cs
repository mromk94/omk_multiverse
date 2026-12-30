using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// Self-driving entrance animation: fades a CanvasGroup in while
    /// sliding from a small offset, with an optional delay (row/button
    /// stagger). Attach to a screen root for a global transition or to
    /// individual elements for choreography. Plays once on enable —
    /// zero cost afterwards.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UIEntrance : MonoBehaviour
    {
        [Tooltip("Seconds to wait before animating.")]
        public float delay;

        [Tooltip("Slide distance in canvas units; 0 = fade only.")]
        public float slide = 34f;

        [Tooltip("Slide direction before settling to (0,0).")]
        public Vector2 direction = new Vector2(0f, 1f);

        public float duration = 0.28f;

        CanvasGroup _group;
        RectTransform _rect;
        Vector2 _rest;
        float _t;

        /// <summary>Attach an entrance to <paramref name="target"/>; adds the CanvasGroup if missing.</summary>
        public static UIEntrance Attach(RectTransform target, float delay = 0f, float slide = 34f, Vector2? direction = null, float duration = 0.28f)
        {
            var entrance = target.gameObject.AddComponent<UIEntrance>();
            entrance.delay = delay;
            entrance.slide = slide;
            if (direction.HasValue)
                entrance.direction = direction.Value;
            entrance.duration = duration;
            return entrance;
        }

        void Awake()
        {
            _group = GetComponent<CanvasGroup>();
            _rect = (RectTransform)transform;
            _rest = _rect.anchoredPosition;
            _t = -delay;
            if (_t < 0f)
            {
                _group.alpha = 0f;
                _rect.anchoredPosition = _rest + direction * slide;
            }
        }

        void OnEnable()
        {
            if (_group == null)
                return;
            _t = -delay;
            _group.alpha = 0f;
            _rect.anchoredPosition = _rest + direction * slide;
        }

        void Update()
        {
            if (_t >= 1f)
                return;
            _t += Time.unscaledDeltaTime / duration;
            float e = 1f - (1f - Mathf.Clamp01(_t)) * (1f - Mathf.Clamp01(_t)); // ease-out quad
            _group.alpha = e;
            _rect.anchoredPosition = Vector2.LerpUnclamped(_rest + direction * slide, _rest, e);
            if (_t >= 1f)
            {
                _group.alpha = 1f;
                _rect.anchoredPosition = _rest;
            }
        }
    }
}

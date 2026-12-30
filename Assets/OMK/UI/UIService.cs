using System.Collections.Generic;
using OMK.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OMK.UI
{
    /// <summary>
    /// UI lifecycle owner. Creates the overlay canvas (scaled for the
    /// itel A300+ reference resolution) and an EventSystem for touch input,
    /// then manages named screen panels. Canvas and EventSystem created here
    /// are destroyed on shutdown.
    /// </summary>
    public sealed class UIService : IUIService
    {
        // itel A300+ panel resolution (720 x 1576, ~20:9 portrait).
        static readonly Vector2 ReferenceResolution = new Vector2(720f, 1576f);

        readonly Dictionary<string, RectTransform> _screens = new Dictionary<string, RectTransform>();
        Canvas _canvas;
        EventSystem _eventSystem;

        public string ServiceName => "UI";
        public int InitPriority => 70;

        public Canvas RootCanvas => _canvas;

        public void Initialize(OMKServiceContext context)
        {
            var canvasGo = new GameObject("OMK UI", typeof(RectTransform));
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 0;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var eventGo = new GameObject("OMK EventSystem");
            _eventSystem = eventGo.AddComponent<EventSystem>();
            eventGo.AddComponent<StandaloneInputModule>();

            RegisterScreen("Boot");
            OMKLog.Info(ServiceName, "Canvas ready (" + ReferenceResolution.x + "x" + ReferenceResolution.y + " ref)");
        }

        public RectTransform RegisterScreen(string screenId)
        {
            if (string.IsNullOrEmpty(screenId))
                throw new System.ArgumentException("screenId must not be empty", nameof(screenId));

            if (_screens.TryGetValue(screenId, out RectTransform existing))
                return existing;

            var go = new GameObject("Screen_" + screenId, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            go.AddComponent<SafeAreaView>();
            rect.SetParent(_canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            go.SetActive(false);

            _screens[screenId] = rect;
            return rect;
        }

        public void ShowScreen(string screenId)
        {
            if (_screens.TryGetValue(screenId, out RectTransform screen))
                screen.gameObject.SetActive(true);
            else
                OMKLog.Warning(ServiceName, "Unknown screen '" + screenId + "'");
        }

        public void HideScreen(string screenId)
        {
            if (_screens.TryGetValue(screenId, out RectTransform screen))
                screen.gameObject.SetActive(false);
        }

        public void HideAll()
        {
            foreach (var pair in _screens)
                pair.Value.gameObject.SetActive(false);
        }

        public bool IsScreenVisible(string screenId) =>
            _screens.TryGetValue(screenId, out RectTransform screen) && screen.gameObject.activeSelf;

        public void Shutdown()
        {
            if (_canvas != null)
                Object.Destroy(_canvas.gameObject);
            if (_eventSystem != null)
                Object.Destroy(_eventSystem.gameObject);
            _screens.Clear();
            _canvas = null;
            _eventSystem = null;
        }
    }
}

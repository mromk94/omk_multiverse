using System;
using System.Collections.Generic;
using OMK.UI;

namespace OMK.App
{
    /// <summary>
    /// Screen flow for the hunt UI. Base screens form a back stack
    /// (menu → sub-screens); modal overlays (reveal/success cards) float
    /// above whichever base screen is current and don't join the stack.
    /// Only the current base screen and open modals are ticked.
    /// </summary>
    public sealed class ScreenNavigator
    {
        /// <summary>A screen lifecycle hook registered with the navigator.</summary>
        public interface IScreen
        {
            string Id { get; }

            /// <summary>False for screens the back stack should never return to (splash).</summary>
            bool Stackable { get; }

            void OnShown();
            void OnHidden();
            void Tick(float deltaTime);
        }

        readonly IUIService _ui;
        readonly Dictionary<string, IScreen> _screens = new Dictionary<string, IScreen>();
        readonly List<string> _stack = new List<string>();
        readonly HashSet<string> _modals = new HashSet<string>();
        readonly string _homeId;

        public ScreenNavigator(IUIService ui, string homeId)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
            _homeId = homeId;
        }

        public string Current { get; private set; }

        /// <summary>
        /// Player-pinned hunt object: discovery rows/radar "track" actions
        /// set it; CameraHunt prefers it over the nearest signal. Cleared
        /// when the object is collected or out of session.
        /// </summary>
        public string TrackedObjectId;

        /// <summary>Storyline picked on the Legacy screen — read by the detail screen.</summary>
        public string SelectedStorylineId;

        /// <summary>When set, Back/HandleBack from this screen goes
        /// straight home instead of walking the stack (the camera hunt
        /// screen exits to the main page, not into a buried middle of
        /// the flow). Registered by the screen itself.</summary>
        public string HomeOnBackId;

        /// <summary>Fired when the current base screen changes (screenId).</summary>
        public event Action<string> ScreenChanged;

        public void Register(IScreen screen)
        {
            if (screen == null || string.IsNullOrEmpty(screen.Id))
                throw new ArgumentException("screen must have an Id", nameof(screen));
            _screens[screen.Id] = screen;
        }

        /// <summary>Switches the base screen; the previous one joins the back stack when stackable.</summary>
        public void GoTo(string id)
        {
            if (Current == id || !_screens.TryGetValue(id, out IScreen next))
                return;

            string previous = Current;
            if (previous != null && _screens.TryGetValue(previous, out IScreen prev) && prev.Stackable)
                _stack.Add(previous);

            HideBase(previous);
            Current = id;
            _ui.ShowScreen(id);
            SafeLifecycle(next, next.OnShown, "OnShown");
            ScreenChanged?.Invoke(id);
        }

        /// <summary>Back to the previous base screen, or home when the stack is empty.</summary>
        public void Back()
        {
            string target = _stack.Count > 0 ? _stack[_stack.Count - 1] : _homeId;
            if (target == Current)
                return;
            if (_stack.Count > 0)
                _stack.RemoveAt(_stack.Count - 1);

            string previous = Current;
            HideBase(previous);
            Current = target;
            _ui.ShowScreen(target);
            if (_screens.TryGetValue(target, out IScreen screen))
                SafeLifecycle(screen, screen.OnShown, "OnShown");
            ScreenChanged?.Invoke(target);
        }

        /// <summary>
        /// OS-back handling (Android back gesture/button → Escape): closes
        /// the open modal if any, pops the back stack, or returns false
        /// when already at home so the caller may quit the app.
        /// </summary>
        public bool HandleBack()
        {
            if (_modals.Count > 0)
            {
                foreach (string id in _modals) { HideModal(id); break; }
                return true;
            }
            if (Current == HomeOnBackId && Current != _homeId)
            {
                GoHome();
                return true;
            }
            if (_stack.Count > 0 || Current != _homeId)
            {
                Back();
                return true;
            }
            return false;
        }

        /// <summary>Clears the stack and lands on the home screen.</summary>
        public void GoHome()
        {
            _stack.Clear();
            if (Current != _homeId)
            {
                string previous = Current;
                HideBase(previous);
                Current = _homeId;
                _ui.ShowScreen(_homeId);
                if (_screens.TryGetValue(_homeId, out IScreen screen))
                    SafeLifecycle(screen, screen.OnShown, "OnShown");
                ScreenChanged?.Invoke(_homeId);
            }
        }

        /// <summary>Opens a modal overlay above the current base screen.</summary>
        public void ShowModal(string id)
        {
            if (!_modals.Add(id) || !_screens.TryGetValue(id, out IScreen screen))
                return;
            _ui.ShowScreen(id);
            SafeLifecycle(screen, screen.OnShown, "OnShown");
        }

        public void HideModal(string id)
        {
            if (!_modals.Remove(id) || !_screens.TryGetValue(id, out IScreen screen))
                return;
            _ui.HideScreen(id);
            SafeLifecycle(screen, screen.OnHidden, "OnHidden");
        }

        public bool IsModalOpen(string id) => _modals.Contains(id);

        public void Tick(float deltaTime)
        {
            if (Current != null && _screens.TryGetValue(Current, out IScreen screen))
                screen.Tick(deltaTime);
            foreach (string id in _modals)
            {
                if (_screens.TryGetValue(id, out IScreen modal))
                    modal.Tick(deltaTime);
            }
        }

        void HideBase(string id)
        {
            if (id == null)
                return;
            // Hide FIRST: screen cleanup must never gate navigation — a
            // throwing or stalling OnHidden (e.g. a wedged camera HAL)
            // previously left the dying screen visible and the user
            // trapped on it, with every back press failing identically.
            _ui.HideScreen(id);
            if (_screens.TryGetValue(id, out IScreen screen))
                SafeLifecycle(screen, screen.OnHidden, "OnHidden");
        }

        void SafeLifecycle(IScreen screen, Action call, string what)
        {
            try { call(); }
            catch (Exception e)
            {
                OMK.Core.OMKLog.Error("Nav", what + " threw on '" + screen.Id + "': " + e.Message);
            }
        }
    }
}

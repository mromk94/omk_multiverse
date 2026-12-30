using OMK.Core;
using UnityEngine;

namespace OMK.UI
{
    /// <summary>
    /// Screen management. Owns a single Screen Space – Overlay canvas and a
    /// registry of named screens (RectTransform panels). Screens are toggled
    /// by id; content modules add their visual elements under the returned
    /// transform.
    /// </summary>
    public interface IUIService : IOMKService
    {
        Canvas RootCanvas { get; }

        /// <summary>Creates (or returns) a full-rect screen panel under the root canvas.</summary>
        RectTransform RegisterScreen(string screenId);

        void ShowScreen(string screenId);
        void HideScreen(string screenId);
        void HideAll();
        bool IsScreenVisible(string screenId);
    }
}

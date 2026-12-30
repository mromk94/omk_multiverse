using UnityEngine;

namespace OMK.Camera
{
    internal enum CameraPermissionState
    {
        Unknown = 0,
        Requesting = 1,
        Granted = 2,
        Denied = 3
    }

    /// <summary>
    /// Tracks the runtime CAMERA permission.
    ///
    /// On Android this goes through UnityEngine.Android.Permission — the
    /// live OS truth. Application.HasUserAuthorization(WebCam) does not
    /// reliably reflect the actual CAMERA grant on Android (it's the
    /// iOS-era API; some devices report granted while the OS permission
    /// is denied, which then surfaces as an empty WebCamTexture.devices
    /// list and a bogus NoDevice state).
    ///
    /// Off-Android it keeps the Application.RequestUserAuthorization path,
    /// which resolves instantly in the Editor. The CAMERA manifest entry
    /// is emitted automatically by Unity because WebCamTexture is used.
    /// </summary>
    internal sealed class CameraPermissionManager
    {
        AsyncOperation _request;
#if UNITY_ANDROID && !UNITY_EDITOR
        UnityEngine.Android.PermissionCallbacks _callbacks;
#endif

        public CameraPermissionState State { get; private set; } = CameraPermissionState.Unknown;

        public bool IsGranted =>
#if UNITY_ANDROID && !UNITY_EDITOR
            UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera);
#else
            Application.HasUserAuthorization(UserAuthorization.WebCam);
#endif

        public void Initialize()
        {
            State = IsGranted ? CameraPermissionState.Granted : CameraPermissionState.Unknown;
        }

        /// <summary>Issues the runtime request. No-op when already granted.</summary>
        public void Request()
        {
            if (IsGranted)
            {
                State = CameraPermissionState.Granted;
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            _callbacks = new UnityEngine.Android.PermissionCallbacks();
            _callbacks.PermissionGranted += _ => State = CameraPermissionState.Granted;
            _callbacks.PermissionDenied += _ => State = CameraPermissionState.Denied;
            _callbacks.PermissionDeniedAndDontAskAgain += _ => State = CameraPermissionState.Denied;
            UnityEngine.Android.Permission.RequestUserPermission(
                UnityEngine.Android.Permission.Camera, _callbacks);
            State = CameraPermissionState.Requesting;
#else
            _request = Application.RequestUserAuthorization(UserAuthorization.WebCam);
            State = CameraPermissionState.Requesting;
#endif
        }

        /// <summary>Polls the async request; resolves to Granted or Denied.</summary>
        public void Tick()
        {
            if (State == CameraPermissionState.Requesting)
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                // Android resolves via PermissionCallbacks — nothing to poll.
                return;
#else
                if (_request != null && !_request.isDone)
                    return;
                _request = null;
#endif
            }
            State = IsGranted ? CameraPermissionState.Granted
                : State == CameraPermissionState.Requesting ? CameraPermissionState.Denied
                : State;
        }
    }
}

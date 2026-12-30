using UnityEngine;

namespace OMK.Core
{
    /// <summary>
    /// Runtime permission gate for device features. On Android the manifest
    /// declares CAMERA + ACCESS_FINE_LOCATION (auto-emitted by Unity from
    /// WebCamTexture / LocationService usage), but both are *dangerous*
    /// permissions — they need an explicit runtime request before the
    /// sensors can start. The gate asks once, early, so the prompts land in
    /// front of the splash instead of interrupting gameplay.
    ///
    /// Location result is published via <see cref="LocationSettled"/> +
    /// <see cref="LocationGranted"/> so GpsService can defer
    /// Input.location.Start() until the grant lands. Camera keeps its own
    /// state machine (CameraPermissionManager) — the request here simply
    /// pre-warms it so CameraService sees the grant immediately.
    /// No-op off-Android and in the Editor (simulated sensors).
    /// </summary>
    public static class DevicePermissions
    {
        /// <summary>True once the location request resolved (granted or denied). Off-Android: immediately true.</summary>
        public static bool LocationSettled { get; private set; } = true;

        /// <summary>True when ACCESS_FINE_LOCATION is usable right now.</summary>
        public static bool LocationGranted { get; private set; } = true;

        /// <summary>Fires the startup permission requests. Call once per boot.</summary>
        public static void Request(MonoBehaviour host)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            LocationSettled = false;
            LocationGranted = false;
            host.StartCoroutine(Run());
#else
            if (host == null) { }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static System.Collections.IEnumerator Run()
        {
            LocationGranted = UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                UnityEngine.Android.Permission.FineLocation);

            // Queue both requests up front — Android serializes the dialogs.
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Camera);
            if (!LocationGranted)
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.FineLocation);

            // Wait for the location answer (cap at ~60s in case the user
            // backgrounds the app with a dialog up).
            float waited = 0f;
            while (!LocationGranted && waited < 60f)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                LocationGranted = UnityEngine.Android.Permission.HasUserAuthorizedPermission(
                    UnityEngine.Android.Permission.FineLocation);
            }
            LocationSettled = true;
            OMKLog.Info("Permissions", "Location " + (LocationGranted ? "granted" : "denied/timeout"));
        }
#endif
    }
}

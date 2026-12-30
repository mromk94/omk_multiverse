using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// Player-facing profile + settings, persisted through PlayerPrefs.
    /// Everything the Settings screen edits lands here; gameplay surfaces
    /// (squad mesh visibility, callsigns, audio) read the same keys.
    /// </summary>
    public static class PlayerProfile
    {
        const string KeyCallsign = "omk.callsign";
        const string KeyMeshHidden = "omk.meshHidden";
        const string KeyBrightness = "omk.brightness";
        const string KeyTutorialSeen = "omk.tutorialSeen";
        const string KeyHudArrows = "omk.hudArrows";
        const string KeyHudDistance = "omk.hudDistance";
        const string KeyHudScanner = "omk.hudScanner";
        const string KeyHudGrid = "omk.hudGrid";
        const string KeyHudOracle = "omk.hudOracle";
        const string KeyHudOpacity = "omk.hudOpacity";
        const string KeyCameraFx = "omk.cameraFx";
        const string KeyStoryline = "omk.storyline";

        /// <summary>Display name — seeded from the device on first run.</summary>
        public static string Callsign
        {
            get => PlayerPrefs.GetString(KeyCallsign, DefaultCallsign());
            set => PlayerPrefs.SetString(KeyCallsign, Sanitize(value));
        }

        /// <summary>When true the player is invisible to the LOCAL MESH scan.</summary>
        public static bool MeshHidden
        {
            get => PlayerPrefs.GetInt(KeyMeshHidden, 0) == 1;
            set => PlayerPrefs.SetInt(KeyMeshHidden, value ? 1 : 0);
        }

        /// <summary>Screen brightness 0..1 applied on device; default follows system.</summary>
        public static float Brightness
        {
            get => PlayerPrefs.GetFloat(KeyBrightness, 0.7f);
            set => PlayerPrefs.SetFloat(KeyBrightness, Mathf.Clamp01(value));
        }

        /// <summary>Set once the Field Guide tutorial has been seen.</summary>
        public static bool TutorialSeen
        {
            get => PlayerPrefs.GetInt(KeyTutorialSeen, 0) == 1;
            set => PlayerPrefs.SetInt(KeyTutorialSeen, value ? 1 : 0);
        }

        /// <summary>Hunt HUD: guidance/navigation arrows visible.</summary>
        public static bool HudArrows
        {
            get => PlayerPrefs.GetInt(KeyHudArrows, 1) == 1;
            set => PlayerPrefs.SetInt(KeyHudArrows, value ? 1 : 0);
        }

        /// <summary>Hunt HUD: distance readouts visible.</summary>
        public static bool HudDistance
        {
            get => PlayerPrefs.GetInt(KeyHudDistance, 1) == 1;
            set => PlayerPrefs.SetInt(KeyHudDistance, value ? 1 : 0);
        }

        /// <summary>Hunt HUD: scanner sweep + reticle spin animations.</summary>
        public static bool HudScanner
        {
            get => PlayerPrefs.GetInt(KeyHudScanner, 1) == 1;
            set => PlayerPrefs.SetInt(KeyHudScanner, value ? 1 : 0);
        }

        /// <summary>Hunt HUD: faint spatial grid over the camera feed.</summary>
        public static bool HudGrid
        {
            get => PlayerPrefs.GetInt(KeyHudGrid, 1) == 1;
            set => PlayerPrefs.SetInt(KeyHudGrid, value ? 1 : 0);
        }

        /// <summary>Hunt HUD: oracle narrative ticker visible.</summary>
        public static bool HudOracle
        {
            get => PlayerPrefs.GetInt(KeyHudOracle, 1) == 1;
            set => PlayerPrefs.SetInt(KeyHudOracle, value ? 1 : 0);
        }

        /// <summary>Hunt HUD overall opacity 0.35..1.</summary>
        public static float HudOpacity
        {
            get => PlayerPrefs.GetFloat(KeyHudOpacity, 1f);
            set => PlayerPrefs.SetFloat(KeyHudOpacity, Mathf.Clamp(value, 0.35f, 1f));
        }

        /// <summary>Camera feed enhancement intensity 0..1 (1 = full auto-boost).</summary>
        public static float CameraFx
        {
            get => PlayerPrefs.GetFloat(KeyCameraFx, 1f);
            set => PlayerPrefs.SetFloat(KeyCameraFx, Mathf.Clamp01(value));
        }

        /// <summary>Active storyline id (registry key; empty = registry default).</summary>
        public static string StorylineId
        {
            get => PlayerPrefs.GetString(KeyStoryline, "");
            set => PlayerPrefs.SetString(KeyStoryline, value ?? "");
        }

        /// <summary>Applies the stored brightness to the display (Android/iOS).</summary>
        public static void ApplyBrightness()
        {
#if !UNITY_EDITOR
            try { Screen.brightness = Brightness; }
            catch { }
#endif
        }

        static string DefaultCallsign()
        {
            // HUNTER-#### from the device hash — deterministic, no permission needed.
            int h = Mathf.Abs(SystemInfo.deviceUniqueIdentifier.GetHashCode()) % 9000 + 1000;
            return "HUNTER-" + h;
        }

        static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return DefaultCallsign();
            value = value.Trim().ToUpperInvariant();
            return value.Length > 14 ? value.Substring(0, 14) : value;
        }
    }
}

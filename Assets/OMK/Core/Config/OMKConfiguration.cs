using UnityEngine;

namespace OMK.Core
{
    /// <summary>
    /// Centralized configuration for the whole application. One asset lives in
    /// Assets/OMK/Resources/OMKConfiguration.asset; services read their tuning
    /// values exclusively through <see cref="OMKServiceContext.Config"/>.
    /// <see cref="Load"/> falls back to in-code defaults so the runtime never
    /// hard-fails when the asset is missing (e.g. in unit tests).
    /// </summary>
    [CreateAssetMenu(fileName = "OMKConfiguration", menuName = "OMK/Configuration", order = 0)]
    public sealed class OMKConfiguration : ScriptableObject
    {
        const string ResourcePath = "OMKConfiguration";

        [Header("Application")]
        public string productName = "OMK Multiverse";
        public string applicationVersion = "0.1.0";
        public OMKLogLevel minLogLevel = OMKLogLevel.Debug;

        [Header("Performance")]
        [Tooltip("Target framerate. 30 fps is the Alpha 0.1 budget for itel A300+.")]
        public int targetFrameRate = 30;
        [Tooltip("Rolling window (frames) used by the performance service.")]
        public int perfSampleWindow = 120;
        [Tooltip("Average frame time (ms) above which performance is Degraded.")]
        public float degradedFrameMs = 40f;
        [Tooltip("Average frame time (ms) above which performance is Critical.")]
        public float criticalFrameMs = 50f;

        [Header("GPS")]
        public float gpsDesiredAccuracyMeters = 5f;
        public float gpsUpdateDistanceMeters = 1f;
        public float gpsStartupTimeoutSeconds = 20f;
        public float gpsStaleFixSeconds = 5f;
        [Tooltip("Absolute jump ceiling (m) for ordinary short-interval fixes — reported accuracy never inflates it.")]
        public float gpsOutlierAbsoluteMeters = 15f;
        [Tooltip("Plausible on-foot speed (m/s) for the movement budget and cap growth.")]
        public float gpsMaxPlausibleSpeedMps = 5f;
        [Tooltip("Update gap (s) after which a large jump may be accepted as a re-fix if accuracy improved.")]
        public float gpsRefixGapSeconds = 4f;
        [Tooltip("A re-fix requires the new accuracy to beat the held accuracy by at least this factor.")]
        public float gpsRefixAccuracyRatio = 0.6f;
        [Tooltip("Hard ceiling (m) for a re-fix jump.")]
        public float gpsRefixMaxJumpMeters = 60f;
        [Tooltip("Rejected fixes must cluster within this radius (m) to count toward a relocation.")]
        public float gpsRelocationClusterMeters = 12f;
        [Tooltip("Consecutive clustered outliers that prove a genuine relocation (e.g. vehicle).")]
        public int gpsRelocationStreak = 4;

        [Header("Hunt")]
        [Tooltip("Player-to-object distance at which a hunt object becomes NEARBY (listed with distance and direction).")]
        public float huntSearchRadiusMeters = 100f;
        [Tooltip("Player-to-object distance at which a hunt object becomes DISCOVERABLE (revealed and claimable).")]
        public float huntDiscoveryRadiusMeters = 15f;
        [Tooltip("Maximum GPS horizontal accuracy accepted for collection, in meters.")]
        public float huntRequiredAccuracyMeters = 20f;
        [Tooltip("Seconds a claim interaction takes to complete.")]
        public float huntClaimSeconds = 1.5f;
        [Tooltip("Auto-start a hunt with the built-in simulated world at boot.")]
        public bool huntAutoStartWorld = true;
        [Tooltip("Optional URL of a JSON HuntSettings document applied over local defaults. Empty disables remote config.")]
        public string remoteConfigUrl = "";

        [Header("Camera Feed")]
        [Tooltip("Requested capture width; the driver picks the closest supported mode.")]
        public int cameraRequestedWidth = 640;
        [Tooltip("Requested capture height; the driver picks the closest supported mode.")]
        public int cameraRequestedHeight = 480;
        [Tooltip("Requested capture framerate.")]
        public int cameraRequestedFps = 30;
        [Tooltip("Seconds to wait for the first real frames before declaring startup failure.")]
        public float cameraStartupTimeoutSeconds = 10f;
        [Tooltip("Enter camera mode automatically at boot.")]
        public bool cameraAutoStart = false;

        [Header("Spatial")]
        [Tooltip("Fused snapshots per second produced by the spatial provider.")]
        public float spatialSnapshotHz = 10f;
        [Tooltip("Exponential smoothing time constant for compass heading (seconds).")]
        public float headingSmoothingSeconds = 0.35f;

        [Header("World Marker Projection")]
        [Tooltip("Estimated horizontal field of view of the device rear camera (degrees).")]
        public float markerCamFovH = 55f;
        [Tooltip("Estimated vertical field of view of the device rear camera (degrees).")]
        public float markerCamFovV = 70f;
        [Tooltip("Smallest marker scale for distant targets.")]
        public float markerMinScale = 0.55f;
        [Tooltip("Largest marker scale for near targets.")]
        public float markerMaxScale = 1.15f;
        [Tooltip("Distance (m) at or below which markers reach maximum scale.")]
        public float markerNearMeters = 12f;
        [Tooltip("Distance (m) where marker fade begins.")]
        public float markerFadeStartMeters = 50f;
        [Tooltip("Distance (m) where marker fade reaches its floor.")]
        public float markerFadeEndMeters = 110f;
        [Tooltip("Marker position/scale smoothing rate (higher = snappier).")]
        public float projectionSmoothing = 14f;
        [Tooltip("Maximum simultaneous world markers.")]
        public int maxVisibleMarkers = 6;
        [Tooltip("Pixel margin from the screen rim for edge indicators.")]
        public float edgeIndicatorMargin = 48f;
        [Tooltip("Show the animated guidance arrow around the reticle (1=on, 0=off).")]
        public int guidanceOverlayEnabled = 1;
        [Tooltip("Yaw tolerance (deg) around camera forward that counts as 'aligned' with the target.")]
        public float guidanceAlignYawDeg = 5f;

        [Header("World 3D Layer")]
        [Tooltip("Render the 3D relic layer over the camera feed (0=off).")]
        public int ar3DLayerEnabled = 1;
        [Tooltip("RenderTexture resolution as a fraction of the view size.")]
        public float ar3DRenderScale = 0.5f;
        [Tooltip("Closest display distance for a 3D relic, meters.")]
        public float ar3DMinDistMeters = 3f;
        [Tooltip("Farthest display distance for a 3D relic, meters.")]
        public float ar3DMaxDistMeters = 60f;
        [Tooltip("Virtual floor drop below the camera for Grounded placement (estimated, not a detected surface).")]
        public float groundDropMeters = 1.5f;
        [Tooltip("Elevation above the horizon for Airborne placement, degrees.")]
        public float airborneElevDeg = 14f;
        [Tooltip("Distance (m) where the 2D marker starts blending onto the creature's elevation.")]
        public float markerCreatureAlignMeters = 15f;
        [Tooltip("Smallest creature world scale — far relics stay a subtle beacon, never invisible.")]
        public float creatureScaleMin = 0.4f;
        [Tooltip("Largest creature world scale — near relics can't swallow the view.")]
        public float creatureScaleMax = 3f;
        [Tooltip("Distance (m) at which the creature renders at scale 1.")]
        public float creatureScaleReferenceMeters = 10f;
        [Tooltip("Scale exponent inside the reference distance (<1 = looming on approach).")]
        public float creatureScaleNearExponent = 0.4f;
        [Tooltip("Scale exponent beyond the reference distance.")]
        public float creatureScaleFarExponent = 0.55f;
        [Tooltip("Distance (m) where the close-range presence boost begins.")]
        public float creatureNearBoostStartMeters = 12f;
        [Tooltip("Distance (m) where the close-range presence boost peaks.")]
        public float creatureNearBoostEndMeters = 4f;
        [Tooltip("Peak close-range presence multiplier (1 = none).")]
        public float creatureNearBoostGain = 1.15f;

        /// <summary>Loads the resource asset, or creates defaults if absent.</summary>
        public static OMKConfiguration Load()
        {
            var config = Resources.Load<OMKConfiguration>(ResourcePath);
            if (config == null)
            {
                config = CreateInstance<OMKConfiguration>();
                OMKLog.Warning("Config", "OMKConfiguration asset not found in Resources — using built-in defaults");
            }
            return config;
        }
    }
}

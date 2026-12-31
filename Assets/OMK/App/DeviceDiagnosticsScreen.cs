using System.Text;
using OMK.Camera;
using OMK.Compass;
using OMK.Core;
using OMK.GPS;
using OMK.Gyroscope;
using OMK.Networking;
using OMK.Performance;
using OMK.Spatial;
using OMK.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OMK.App
{
    /// <summary>
    /// Device diagnostics: a full themed screen reporting camera state,
    /// GPS status/accuracy, compass, gyroscope, detected sensor
    /// capabilities, performance grade and network state. Refreshes at
    /// 4 Hz — cheap enough for Alpha 0.1 field testing.
    /// </summary>
    public sealed class DeviceDiagnosticsScreen : ScreenNavigator.IScreen
    {
        public const string ScreenId = "Diagnostics";
        const float RefreshSeconds = 0.25f;

        readonly OMKServiceRegistry _services;
        readonly OMKConfiguration _config;
        readonly TMP_Text _body;
        readonly StringBuilder _sb = new StringBuilder(512);
        float _refresh;

        public string Id => ScreenId;
        public bool Stackable => true;

        public DeviceDiagnosticsScreen(IUIService ui, OMKServiceRegistry services, OMKConfiguration config, ScreenNavigator nav)
        {
            _services = services;
            _config = config;

            RectTransform screen = ui.RegisterScreen(ScreenId);
            OMKTheme.Backdrop(screen, "Bg", OMKTheme.Bg);
            UIEntrance.Attach(screen, slide: 30f, direction: Vector2.right);

            Button back;
            OMKTheme.Header(screen, "DIAGNOSTICS", out back, out _);
            back.onClick.AddListener(() => nav.Back());

            _body = OMKTheme.TextAt(screen, "Body", "",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(OMKTheme.Margin, 120f), new Vector2(-OMKTheme.Margin, -130f),
                OMKTheme.Caption, TextAlignmentOptions.TopLeft, OMKTheme.TextPrimary);
            _body.textWrappingMode = TextWrappingModes.Normal;
            _body.lineSpacing = 14f;

            // Dev-only spatial diagnostic overlay — shown on the
            // CameraHunt screen; inert outside editor/dev builds.
            var arBtn = OMKTheme.Button(screen, "ArOverlay", "AR OVERLAY: —",
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(OMKTheme.Margin, 44f), new Vector2(OMKTheme.Margin + 230f, 96f),
                false, out _arLabel);
            arBtn.onClick.AddListener(() =>
            {
                SpatialDiagnosticOverlay.Enabled = !SpatialDiagnosticOverlay.Enabled;
                RefreshArLabel();
                OMKLog.Info("Diagnostics", "SpatialDiagnosticOverlay " +
                    (SpatialDiagnosticOverlay.Enabled ? "enabled" : "disabled"));
            });
            OMKTheme.TextAt(screen, "ArHint", "→ opens on CameraHunt",
                new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(OMKTheme.Margin + 242f, 44f), new Vector2(OMKTheme.Margin + 560f, 96f),
                OMKTheme.Caption, TextAlignmentOptions.MidlineLeft, OMKTheme.TextDisabled, FontStyles.Normal, 1f);
        }

        TMP_Text _arLabel;

        void RefreshArLabel()
        {
            if (_arLabel == null) return;
            _arLabel.text = !SpatialDiagnosticOverlay.DevAllowed
                ? "AR OVERLAY: DEV ONLY"
                : SpatialDiagnosticOverlay.Enabled ? "AR OVERLAY: ON" : "AR OVERLAY: OFF";
        }

        public void OnShown() { _refresh = 0f; RefreshArLabel(); Tick(RefreshSeconds); }
        public void OnHidden() { }

        public void Tick(float deltaTime)
        {
            _refresh -= deltaTime;
            if (_refresh > 0f)
                return;
            _refresh = RefreshSeconds;

            _services.TryGet(out ICameraService camera);
            _services.TryGet(out IGpsService gps);
            _services.TryGet(out ICompassService compass);
            _services.TryGet(out IGyroscopeService gyro);
            _services.TryGet(out ISpatialProvider spatial);
            _services.TryGet(out IPerformanceService perf);
            _services.TryGet(out INetworkingService net);
            SensorCapabilities caps = SensorCapabilityDetector.Detect();
            SpatialSnapshot snap = spatial != null ? spatial.Snapshot : default;

            var sb = _sb;
            sb.Length = 0;
            sb.Append("OMK MULTIVERSE ").Append(_config.applicationVersion).Append("\n\n");

            sb.Append("CAMERA: ").Append(camera != null ? camera.FeedState.ToString() : "no service");
            if (camera != null && camera.ActiveDeviceName != null)
                sb.Append(" | ").Append(camera.ActiveDeviceName);
            if (camera != null && camera.FeedTexture is Texture tex)
                sb.Append(" | ").Append(tex.width).Append('x').Append(tex.height);
            sb.Append('\n');

            sb.Append("GPS: ").Append(gps != null ? gps.Status.ToString() : "no service");
            if (snap.HasPositionFix)
                sb.Append(" | ").Append(snap.Position.Latitude.ToString("F6")).Append(", ")
                  .Append(snap.Position.Longitude.ToString("F6"))
                  .Append(" | ±").Append(snap.HorizontalAccuracyMeters.ToString("F1")).Append("m")
                  .Append(" | fix ").Append(snap.SecondsSinceFix.ToString("F1")).Append("s ago");
            sb.Append('\n');

            sb.Append("COMPASS: ").Append(compass != null && compass.IsAvailable ? "available" : "unavailable");
            if (snap.HeadingValid)
                sb.Append(" | true ").Append((snap.HeadingTrueDegrees % 360f).ToString("F0")).Append('°');
            if (compass != null && compass.IsAvailable)
                sb.Append(" | acc ").Append(compass.AccuracyDegrees.ToString("F0")).Append('°');
            sb.Append('\n');

            sb.Append("GYRO: ").Append(gyro != null && gyro.IsAvailable ? "available" : "unavailable");
            if (gyro != null && gyro.IsAvailable)
            {
                Vector3 e = snap.DeviceAttitude.eulerAngles;
                sb.Append(" | att (").Append(e.x.ToString("F0")).Append(", ")
                  .Append(e.y.ToString("F0")).Append(", ").Append(e.z.ToString("F0")).Append(')');
            }
            sb.Append('\n');

            // The authoritative orientation pipeline — active source,
            // confidence, camera pose. This is what the HUD markers use.
            var osrc = (OMK.Orientation.OrientationSource)snap.OrientationSource;
            sb.Append("ORIENT: ").Append(osrc);
            if (osrc != OMK.Orientation.OrientationSource.None)
                sb.Append(" | conf ").Append((snap.HeadingConfidence01 * 100f).ToString("F0")).Append('%')
                  .Append(" | cam ").Append(snap.CameraPitchDegrees.ToString("F0")).Append('°')
                  .Append('/').Append(snap.CameraRollDegrees.ToString("F0")).Append('°');
            sb.Append("\n\n");

            sb.Append("SENSORS: gyro ").Append(caps.GyroscopePresent ? "Y" : "N")
              .Append(" | compass ").Append(caps.CompassEnabled ? "Y" : "N")
              .Append(" | cams ").Append(caps.CameraDeviceCount)
              .Append(caps.HasRearCamera ? " (rear Y)" : " (rear N)")
              .Append(" | loc ").Append(caps.LocationEnabledByUser ? "on" : "off").Append('\n');

            if (perf != null)
                sb.Append("PERF: ").Append(perf.AverageFrameMs.ToString("F1")).Append("ms avg / ")
                  .Append(perf.WorstFrameMs.ToString("F1")).Append("ms worst | ").Append(perf.Grade).Append('\n');

            if (net != null)
                sb.Append("NET: ").Append(net.Connectivity);

            _body.text = sb.ToString();
        }
    }
}

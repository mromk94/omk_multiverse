using OMK.App;
using OMK.Compass;
using OMK.GPS;
using OMK.Hunt;
using OMK.Spatial;
using UnityEditor;
using UnityEngine;

namespace OMK.EditorTools
{
    /// <summary>
    /// Editor-only hunt simulator. In Play mode it moves the simulated player
    /// through GPS coordinates (teleport to a lat/lon, nudge by meters along
    /// a compass direction, or jump to any treasure), pins GPS accuracy and
    /// device heading, and lists live object states — everything needed to
    /// play and verify the hunt loop without hardware.
    /// </summary>
    public sealed class HuntSimulatorWindow : EditorWindow
    {
        double _lat = SimulatedHuntWorld.NairobiAnchor.Latitude;
        double _lon = SimulatedHuntWorld.NairobiAnchor.Longitude;
        double _alt = SimulatedHuntWorld.NairobiAnchor.Altitude;
        float _accuracy = 5f;
        float _heading;
        float _nudgeStep = 10f;
        Vector2 _scroll;
        double _nextRepaint;

        [MenuItem("OMK/Hunt Simulator")]
        public static void Open()
        {
            GetWindow<HuntSimulatorWindow>("Hunt Simulator");
        }

        void OnEnable()
        {
            EditorApplication.update += RepaintTick;
        }

        void OnDisable()
        {
            EditorApplication.update -= RepaintTick;
        }

        void RepaintTick()
        {
            // ~4 Hz repaint keeps distances/states live while playing.
            if (EditorApplication.timeSinceStartup >= _nextRepaint)
            {
                _nextRepaint = EditorApplication.timeSinceStartup + 0.25;
                Repaint();
            }
        }

        void OnGUI()
        {
            var services = OMKGameBootstrap.Services;
            if (!Application.isPlaying || services == null)
            {
                EditorGUILayout.HelpBox("Enter Play mode on the Bootstrap scene to drive the simulated player.", MessageType.Info);
                return;
            }

            services.TryGet(out GpsService gps);
            services.TryGet(out CompassService compass);
            services.TryGet(out IHuntService hunt);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            DrawPlayerSection(gps);
            EditorGUILayout.Space(8);
            DrawSensorsSection(gps, compass);
            EditorGUILayout.Space(8);
            DrawHuntSection(gps, hunt);
            EditorGUILayout.Space(8);
            DrawScreensSection(services);

            EditorGUILayout.EndScrollView();
        }

        void DrawPlayerSection(GpsService gps)
        {
            EditorGUILayout.LabelField("Simulated Player", EditorStyles.boldLabel);

            _lat = EditorGUILayout.DoubleField("Latitude", _lat);
            _lon = EditorGUILayout.DoubleField("Longitude", _lon);
            _alt = EditorGUILayout.DoubleField("Altitude (m)", _alt);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Teleport"))
                Teleport(gps, new GeoCoordinate(_lat, _lon, _alt));
            GUI.enabled = gps != null && gps.SimulatedOverrideActive;
            if (GUILayout.Button("Resume wander"))
                gps?.ClearSimulatedFix();
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();

            _nudgeStep = EditorGUILayout.FloatField("Nudge step (m)", _nudgeStep);

            EditorGUILayout.BeginHorizontal();
            NudgeButton(gps, "NW", 315f); NudgeButton(gps, "N", 0f);   NudgeButton(gps, "NE", 45f);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            NudgeButton(gps, "W", 270f);  GUILayout.FlexibleSpace();   NudgeButton(gps, "E", 90f);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            NudgeButton(gps, "SW", 225f); NudgeButton(gps, "S", 180f); NudgeButton(gps, "SE", 135f);
            EditorGUILayout.EndHorizontal();
        }

        void DrawSensorsSection(GpsService gps, CompassService compass)
        {
            EditorGUILayout.LabelField("Sensors", EditorStyles.boldLabel);

            float newAccuracy = EditorGUILayout.Slider("GPS accuracy (m)", _accuracy, 0f, 50f);
            if (!Mathf.Approximately(newAccuracy, _accuracy))
            {
                _accuracy = newAccuracy;
                if (gps != null && gps.SimulatedOverrideActive)
                    gps.SetSimulatedFix(gps.Current, _accuracy);
            }

            float newHeading = EditorGUILayout.Slider("Heading (°)", _heading, 0f, 360f);
            if (!Mathf.Approximately(newHeading, _heading))
            {
                _heading = newHeading;
                compass?.SetSimulatedHeading(_heading);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Release heading"))
            {
                compass?.ClearSimulatedHeading();
            }
            if (GUILayout.Button("Apply heading"))
            {
                compass?.SetSimulatedHeading(_heading);
            }
            EditorGUILayout.EndHorizontal();

            if (gps != null)
                EditorGUILayout.LabelField("Fix", gps.Current.ToString() + "   ±" + gps.AccuracyMeters.ToString("F1") + "m");
        }

        void DrawHuntSection(GpsService gps, IHuntService hunt)
        {
            EditorGUILayout.LabelField("Hunt Objects", EditorStyles.boldLabel);

            if (hunt == null)
            {
                EditorGUILayout.HelpBox("IHuntService not registered.", MessageType.Warning);
                return;
            }

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Session: " + (hunt.Session != null ? hunt.State.ToString() : "none"), GUILayout.Width(160));
            if (hunt.Session == null && GUILayout.Button("Begin (simulated world)"))
                hunt.BeginHunt(SimulatedHuntWorld.CreateNairobi());
            if (hunt.Session != null && GUILayout.Button("End"))
                hunt.EndHunt();
            if (hunt.State == HuntState.Active && GUILayout.Button("Pause"))
                hunt.PauseHunt();
            if (hunt.State == HuntState.Paused && GUILayout.Button("Resume"))
                hunt.ResumeHunt();
            EditorGUILayout.EndHorizontal();

            var views = hunt.Views;
            if (views == null)
                return;

            foreach (HuntObjectView view in views)
            {
                EditorGUILayout.BeginVertical("box");
                string dist = double.IsNaN(view.DistanceMeters) ? "no fix" : view.DistanceMeters.ToString("F0") + "m";
                string bearing = double.IsNaN(view.BearingDegrees) ? "" : " @ " + view.BearingDegrees.ToString("000") + "°";
                EditorGUILayout.LabelField(view.Object.DisplayName + "  [" + view.State + "]  " + dist + bearing);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Jump just outside"))
                    Teleport(gps, GeoMath.DestinationPoint(view.Object.Position, 0, view.Object.DiscoveryRadiusMeters > 0 ? view.Object.DiscoveryRadiusMeters + 5 : 20));
                if (GUILayout.Button("Jump inside"))
                    Teleport(gps, GeoMath.DestinationPoint(view.Object.Position, 0, 5));
                GUI.enabled = view.State == DiscoveryState.Discoverable;
                if (GUILayout.Button("Collect"))
                    hunt.TryInteract(view.Object.Id);
                GUI.enabled = true;
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
            }
        }

        void DrawScreensSection(OMK.Core.OMKServiceRegistry services)
        {
            EditorGUILayout.LabelField("Screens", EditorStyles.boldLabel);
            var nav = OMKGameBootstrap.Navigator;
            if (nav == null)
            {
                EditorGUILayout.HelpBox("Navigator unavailable.", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("Current: " + (nav.Current ?? "—"));
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Menu")) nav.GoTo(MainMenuScreen.ScreenId);
            if (GUILayout.Button("Discovery")) nav.GoTo(WorldDiscoveryScreen.ScreenId);
            if (GUILayout.Button("Radar")) nav.GoTo(HuntRadarScreen.ScreenId);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Camera")) nav.GoTo(CameraHuntScreen.ScreenId);
            if (GUILayout.Button("Inventory")) nav.GoTo(InventoryScreen.ScreenId);
            if (GUILayout.Button("Diagnostics")) nav.GoTo(DeviceDiagnosticsScreen.ScreenId);
            EditorGUILayout.EndHorizontal();
        }

        void NudgeButton(GpsService gps, string label, float bearingDeg)
        {
            if (!GUILayout.Button(label))
                return;
            GeoCoordinate from = gps != null && gps.SimulatedOverrideActive
                ? gps.Current
                : new GeoCoordinate(_lat, _lon, _alt);
            Teleport(gps, GeoMath.DestinationPoint(from, bearingDeg, _nudgeStep));
        }

        void Teleport(GpsService gps, GeoCoordinate target)
        {
            if (gps == null)
                return;
            gps.SetSimulatedFix(target, _accuracy);
            _lat = target.Latitude;
            _lon = target.Longitude;
            _alt = target.Altitude;
        }
    }
}

using OMK.Spatial;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// World-locked marker projection: turns a treasure's geographic
    /// position into a canvas-space screen point relative to the player's
    /// position and the phone's view direction.
    ///
    /// Axis model — deliberately split to avoid double-applying rotation:
    ///   yaw   — absolute compass heading (the camera azimuth for a
    ///           portrait phone); the target's bearing offset slides the
    ///           marker horizontally inside the estimated h-FOV cone.
    ///   pitch — camera elevation above the horizon (fused by the spatial
    ///           provider from gyro attitude, gravity fallback); the
    ///           target's relative elevation slides the marker vertically
    ///           inside the v-FOV cone.
    ///   roll  — ignored (markers stay screen-axis aligned).
    ///
    /// Nothing here is Unity-object-bound or per-frame allocating — safe
    /// to call for every visible hunt object each UI tick.
    /// </summary>
    public static class WorldProjection
    {
        /// <summary>Tunable projection parameters, mirrored from OMKConfiguration.</summary>
        public struct Settings
        {
            /// <summary>Estimated horizontal camera field of view, degrees.</summary>
            public float FovH;
            /// <summary>Estimated vertical camera field of view, degrees.</summary>
            public float FovV;
            /// <summary>Marker scale for far targets.</summary>
            public float MinScale;
            /// <summary>Marker scale at/below NearMeters.</summary>
            public float MaxScale;
            /// <summary>Distance (m) at which markers reach MaxScale.</summary>
            public float NearMeters;
            /// <summary>Distance (m) where marker alpha starts dropping.</summary>
            public float FadeStartMeters;
            /// <summary>Distance (m) where marker alpha reaches its floor.</summary>
            public float FadeEndMeters;
            /// <summary>Pixel margin from the screen rim for edge indicators.</summary>
            public float EdgeMargin;
        }

        /// <summary>One object's projected presentation for a single frame.</summary>
        public struct Result
        {
            /// <summary>Inputs were usable (valid coordinates, real numbers).</summary>
            public bool Valid;
            /// <summary>Inside the camera frustum and front hemisphere.</summary>
            public bool OnScreen;
            /// <summary>Behind the camera (|relative yaw| &gt; 90°).</summary>
            public bool Behind;
            /// <summary>Unclamped canvas-space position (centered px).</summary>
            public Vector2 Screen;
            /// <summary>Rim-clamped position for the edge indicator.</summary>
            public Vector2 Edge;
            /// <summary>Edge arrow direction: -1 left, +1 right, 0 none (top/bottom clamp only).</summary>
            public int EdgeDirX;
            /// <summary>Signed yaw offset from camera forward, −180…+180°.</summary>
            public float RelBearingDeg;
            /// <summary>Signed elevation offset from view center, degrees.</summary>
            public float RelPitchDeg;
            /// <summary>Player-to-target distance in meters.</summary>
            public double DistanceMeters;
            /// <summary>Distance-scaled marker size multiplier.</summary>
            public float Scale;
            /// <summary>Distance-faded marker alpha (floored — never vanishes in range).</summary>
            public float Alpha;
        }

        /// <summary>
        /// Projects <paramref name="target"/> into camera-relative canvas
        /// coordinates. <paramref name="headingDeg"/> is the device azimuth
        /// (compass true heading); <paramref name="cameraPitchDeg"/> is the
        /// camera's elevation above the horizon (+ looking up).
        /// <paramref name="screenSize"/> is the canvas rect in UI units.
        /// </summary>
        public static Result Project(
            GeoCoordinate player,
            GeoCoordinate target,
            float headingDeg,
            float cameraPitchDeg,
            Settings s,
            Vector2 screenSize)
        {
            var r = new Result();
            if (!player.IsValid || !target.IsValid ||
                float.IsNaN(headingDeg) || float.IsNaN(cameraPitchDeg))
                return r;
            r.Valid = true;

            double dist = GeoMath.DistanceMeters(player, target);
            double bearing = GeoMath.BearingDegrees(player, target);
            Vector3 enu = GeoMath.ToLocalMeters(player, target);

            r.DistanceMeters = dist;
            r.RelBearingDeg = Wrap180((float)bearing - headingDeg);

            // Target elevation above the horizon (ground treasures ≈ 0;
            // altitude-aware when the two altitudes genuinely differ).
            double horiz = System.Math.Sqrt((double)enu.x * enu.x + (double)enu.z * enu.z);
            double elev = System.Math.Atan2(enu.y, System.Math.Max(horiz, 0.1)) * (180.0 / System.Math.PI);
            r.RelPitchDeg = (float)elev - cameraPitchDeg;

            float hHalf = Mathf.Max(1f, s.FovH * 0.5f);
            float vHalf = Mathf.Max(1f, s.FovV * 0.5f);
            float halfW = screenSize.x * 0.5f;
            float halfH = screenSize.y * 0.5f;

            r.Behind = Mathf.Abs(r.RelBearingDeg) > 90f;
            r.OnScreen = !r.Behind
                && Mathf.Abs(r.RelBearingDeg) <= hHalf
                && Mathf.Abs(r.RelPitchDeg) <= vHalf;

            // Unclamped frustum position (markers may sit past the rim).
            r.Screen = new Vector2(
                r.RelBearingDeg / hHalf * halfW,
                r.RelPitchDeg / vHalf * halfH);

            // Rim-clamped edge position; behind-camera targets pin to the
            // side of the shortest turn (sign of the relative yaw).
            float ex = halfW - s.EdgeMargin;
            float ey = halfH - s.EdgeMargin;
            float edgeX = r.Behind
                ? Mathf.Sign(r.RelBearingDeg) * ex
                : Mathf.Clamp(r.Screen.x, -ex, ex);
            float edgeY = r.Behind
                ? 0f
                : Mathf.Clamp(r.Screen.y, -ey, ey);
            r.Edge = new Vector2(edgeX, edgeY);
            r.EdgeDirX = Mathf.Abs(r.Screen.x) > ex || r.Behind
                ? (int)Mathf.Sign(r.RelBearingDeg)
                : 0;

            // Distance → scale: nearMeters or closer is full size; further
            // shrinks toward MinScale on a soft power curve.
            float t = Mathf.Clamp01((float)(s.NearMeters / System.Math.Max(dist, 0.1)));
            r.Scale = Mathf.Lerp(s.MinScale, s.MaxScale, Mathf.Pow(t, 0.5f));

            // Distance → alpha: full until FadeStart, then eases to a floor
            // of 0.35 at FadeEnd — in-range signals never fully vanish.
            float fadeSpan = Mathf.Max(1f, s.FadeEndMeters - s.FadeStartMeters);
            float f = Mathf.Clamp01((float)((dist - s.FadeStartMeters) / fadeSpan));
            r.Alpha = Mathf.Lerp(1f, 0.35f, f);

            return r;
        }

        static float Wrap180(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }
    }
}

using OMK.Spatial;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// World-locked marker projection — THE single validated transform
    /// from geography to screen. The chain is vector math, not heading
    /// subtraction:
    ///
    ///   1. target geo-position → local ENU offset (meters, GeoMath)
    ///   2. ENU offset → normalized world direction (x east, y up, z north)
    ///   3. world direction → CAMERA-LOCAL direction via the inverse of
    ///      the authoritative device-attitude quaternion
    ///      (SpatialSnapshot.DeviceAttitude: +z = camera forward,
    ///      +x = camera right, +y = camera top edge)
    ///   4. camera-local dir → NDC via the same tangent projection the
    ///      world-3D render camera uses: ndc = (x/z)/tan(halfFov)
    ///      → screen pixels.
    ///
    /// Because step 3 uses the full quaternion, roll and pitch are
    /// handled correctly, not just yaw — and because step 4 is a real
    /// perspective divide, a marker lands on exactly the pixels the
    /// World3DLayer camera renders the creature at.
    ///
    /// Conventions for callers (unchanged semantics):
    ///   RelBearingDeg — signed camera-local azimuth atan2(x,z), −180…+180;
    ///     + = turn RIGHT. Stable across the 0/360 seam by construction.
    ///   RelPitchDeg  — signed camera-local elevation asin(y), −90…+90.
    ///   Behind       — cam-local z &lt; 0 (|azimuth| &gt; 90°).
    ///
    /// Nothing here is Unity-object-bound or per-frame allocating.
    /// </summary>
    public static class WorldProjection
    {
        /// <summary>Tunable projection parameters, mirrored from OMKConfiguration.</summary>
        public struct Settings
        {
            /// <summary>Estimated horizontal camera field of view, degrees
            /// — the vertical cone derives from this and the view aspect,
            /// matching World3DLayer's render camera exactly.</summary>
            public float FovH;
            /// <summary>Deprecated by the tangent projection — kept for
            /// config compatibility; vertical FOV is aspect-derived.</summary>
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
            /// <summary>Behind the camera (camera-local z &lt; 0).</summary>
            public bool Behind;
            /// <summary>Unclamped canvas-space position (centered px).</summary>
            public Vector2 Screen;
            /// <summary>Rim-clamped position for the edge indicator.</summary>
            public Vector2 Edge;
            /// <summary>Edge arrow direction: -1 left, +1 right, 0 none (top/bottom clamp only).</summary>
            public int EdgeDirX;
            /// <summary>Signed camera-local azimuth, −180…+180°; + = right.</summary>
            public float RelBearingDeg;
            /// <summary>Signed camera-local elevation, −90…+90°.</summary>
            public float RelPitchDeg;
            /// <summary>Player-to-target distance in meters.</summary>
            public double DistanceMeters;
            /// <summary>Geographic bearing to the target, 0–360°.</summary>
            public float BearingDeg;
            /// <summary>World elevation of the geographic point, degrees.</summary>
            public float GeoElevDeg;
            /// <summary>Normalized direction in camera space
            /// (+z forward, +x right, +y up).</summary>
            public Vector3 CamDir;
            /// <summary>Distance-scaled marker size multiplier.</summary>
            public float Scale;
            /// <summary>Distance-faded marker alpha (floored — never vanishes in range).</summary>
            public float Alpha;
        }

        /// <summary>
        /// Projects <paramref name="target"/> into camera-relative canvas
        /// coordinates. <paramref name="camAttitude"/> is the authoritative
        /// device attitude (SpatialSnapshot.DeviceAttitude — unity-space
        /// quaternion, forward = rear camera). For simulator overrides
        /// build it as <c>Quaternion.Euler(-pitch, azimuth, 0)</c>.
        /// </summary>
        public static Result Project(
            GeoCoordinate player,
            GeoCoordinate target,
            Quaternion camAttitude,
            Settings s,
            Vector2 screenSize)
        {
            var r = new Result();
            if (!player.IsValid || !target.IsValid)
                return r;
            // Attitude must be a real rotation — a NaN or zero quaternion
            // would poison every downstream marker instead of failing safe.
            float qm = camAttitude.x * camAttitude.x + camAttitude.y * camAttitude.y
                + camAttitude.z * camAttitude.z + camAttitude.w * camAttitude.w;
            if (float.IsNaN(qm) || qm < 1e-6f)
                return r;
            r.Valid = true;

            double dist = GeoMath.DistanceMeters(player, target);
            double bearing = GeoMath.BearingDegrees(player, target);
            Vector3 enu = GeoMath.ToLocalMeters(player, target);
            double horiz = System.Math.Sqrt((double)enu.x * enu.x + (double)enu.z * enu.z);

            r.DistanceMeters = dist;
            r.BearingDeg = (float)bearing;
            r.GeoElevDeg = (float)(System.Math.Atan2(enu.y, System.Math.Max(horiz, 0.1))
                * (180.0 / System.Math.PI));

            Vector3 wDir = enu.sqrMagnitude > 1e-4f ? enu.normalized : Vector3.forward;
            r.CamDir = CameraLocalDir(wDir, camAttitude);
            r.RelBearingDeg = Mathf.Atan2(r.CamDir.x, r.CamDir.z) * Mathf.Rad2Deg;
            r.RelPitchDeg = Mathf.Asin(Mathf.Clamp(r.CamDir.y, -1f, 1f)) * Mathf.Rad2Deg;

            ProjectCamDir(r.CamDir, s, screenSize,
                out r.Screen, out r.Edge, out r.OnScreen, out r.Behind);

            // Edge arrow: points the way the player must TURN — sign of
            // the camera-local azimuth, which is stable through 0/360
            // and through the behind-camera hemisphere (atan2 is signed).
            float ex = screenSize.x * 0.5f - s.EdgeMargin;
            r.EdgeDirX = !r.OnScreen && (r.Behind || Mathf.Abs(r.Screen.x) > ex)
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

        /// <summary>
        /// Builds a world-space direction (x east, y up, z north) for a
        /// geographic bearing + elevation, then transforms it into camera
        /// space with the inverse attitude — one validated transform used
        /// by every consumer (markers, edge guide, 3D layer).
        /// </summary>
        public static Vector3 CameraLocalDir(float bearingDeg, float elevDeg, Quaternion camAttitude)
        {
            float b = bearingDeg * Mathf.Deg2Rad;
            float e = elevDeg * Mathf.Deg2Rad;
            float ch = Mathf.Cos(e);
            // ENU: x = east, y = up, z = north.
            Vector3 w = new Vector3(Mathf.Sin(b) * ch, Mathf.Sin(e), Mathf.Cos(b) * ch);
            return Quaternion.Inverse(camAttitude) * w;
        }

        /// <summary>Camera-space transform of an already-built world dir.</summary>
        public static Vector3 CameraLocalDir(Vector3 worldDir, Quaternion camAttitude)
            => Quaternion.Inverse(camAttitude) * worldDir;

        /// <summary>
        /// Perspective-maps a camera-local direction onto the canvas:
        /// ndc = (x/z)/tan(halfFov) — identical to the layer camera's
        /// projection, so markers land where it renders. Behind-camera
        /// directions mirror-project for the elevation read but pin to
        /// the rim on the turn side.
        /// </summary>
        public static void ProjectCamDir(Vector3 c, Settings s, Vector2 screenSize,
            out Vector2 screen, out Vector2 edge, out bool onScreen, out bool behind)
        {
            float aspect = screenSize.x / Mathf.Max(1f, screenSize.y);
            float tanH = Mathf.Tan(Mathf.Max(1f, s.FovH * 0.5f) * Mathf.Deg2Rad);
            float tanV = tanH / aspect;
            float halfW = screenSize.x * 0.5f;
            float halfH = screenSize.y * 0.5f;
            float ex = halfW - s.EdgeMargin;
            float ey = halfH - s.EdgeMargin;

            behind = c.z < 0.0001f;
            if (!behind)
            {
                float nx = c.x / c.z / tanH;
                float ny = c.y / c.z / tanV;
                screen = new Vector2(nx * halfW, ny * halfH);
                onScreen = Mathf.Abs(nx) <= 1f && Mathf.Abs(ny) <= 1f;
                edge = new Vector2(
                    Mathf.Clamp(screen.x, -ex, ex),
                    Mathf.Clamp(screen.y, -ey, ey));
                return;
            }

            // Behind the camera: mirror through the rear image plane for
            // the elevation read (x/(−z)); horizontally the indicator pins
            // to the rim on the SHORTEST-TURN side — atan2's signed yaw,
            // which never flips across the wrap seam.
            float invZ = 1f / Mathf.Max(-c.z, 1e-4f);
            screen = new Vector2(c.x * invZ / tanH * halfW, c.y * invZ / tanV * halfH);
            onScreen = false;
            float relYaw = Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg;
            edge = new Vector2(Mathf.Sign(relYaw) * ex,
                Mathf.Clamp(screen.y, -ey, ey));
        }
    }
}

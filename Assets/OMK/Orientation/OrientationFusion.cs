using UnityEngine;

namespace OMK.Orientation
{
    /// <summary>
    /// THE coordinate-convention file — every sensor→world→Unity
    /// conversion for orientation lives here so sign fixes and axis
    /// remaps never leak into consumers.
    ///
    /// World frame: x=east, y=north, z=up (ENU — Android's world frame).
    /// Device frame: x=right, y=top edge, z=out of screen (Android's
    /// natural frame). Rotation matrix R maps device → world; R[row*3+col]
    /// row-major, column j = device axis j in world coords.
    ///
    /// Extraction rules (see AOSP SensorManager.getOrientation plus the
    /// camera-axis variants this app actually needs):
    ///   deviceYaw   = atan2(R12, R22)  — bearing of top-edge (compass convention)
    ///   camAzimuth  = atan2(−R13, −R23) — bearing of camera fwd (−z)
    ///   camPitch    = atan2(−R33, √(R13²+R23²)) — camera elevation
    ///   camRoll     = atan2(R31, R32)  — horizon tilt about the camera axis
    ///   devicePitch = asin(R32)        — top-edge elevation (+90 upright)
    ///   deviceRoll  = atan2(−R31, R33)
    /// </summary>
    public static class OrientationFusion
    {
        // Display rotation remap pairs (Display.getRotation() → new X,Y source axes)
        public const int AX_X = 1, AX_Y = 2, AX_Z = 3, AX_NEG_X = -1, AX_NEG_Y = -2, AX_NEG_Z = -3;

        public static float Wrap360(float deg) => (deg % 360f + 360f) % 360f;

        /// <summary>Signed shortest angular delta a→b, −180…+180.</summary>
        public static float DeltaAngle(float a, float b) => Mathf.DeltaAngle(a, b);

        /// <summary>Android rotation-vector values (x,y,z,w) → 3×3 device→world
        /// matrix (row-major float[9]). v may carry an extra heading-accuracy
        /// element — only the first 4 components are read.</summary>
        public static void RotationVectorToMatrix(float[] v, float[] r)
        {
            float x = v[0], y = v[1], z = v[2], w = v.Length > 3 ? v[3] : 1f;
            float xx = x * x, xy = x * y, xz = x * z, xw = x * w;
            float yy = y * y, yz = y * z, yw = y * w;
            float zz = z * z, zw = z * w;
            r[0] = 1f - 2f * (yy + zz); r[1] = 2f * (xy - zw);     r[2] = 2f * (xz + yw);
            r[3] = 2f * (xy + zw);      r[4] = 1f - 2f * (xx + zz); r[5] = 2f * (yz - xw);
            r[6] = 2f * (xz - yw);      r[7] = 2f * (yz + xw);     r[8] = 1f - 2f * (xx + yy);
        }

        /// <summary>Accelerometer + magnetometer fusion (AOSP getRotationMatrix):
        /// gravity defines the down axis, the magnetic field fixes north.
        /// <paramref name="accel"/> must point along PROPER acceleration
        /// (up at rest — Android's convention); <paramref name="mag"/> is the
        /// geomagnetic field in device coords. Returns false when either
        /// vector is degenerate.</summary>
        public static bool FusionRotationMatrix(Vector3 accel, Vector3 mag, float[] r)
        {
            float am = accel.magnitude, mm = mag.magnitude;
            if (am < 0.1f || mm < 0.1f) return false;
            Vector3 g = accel / am, e = mag / mm;
            Vector3 h = Vector3.Cross(e, g);            // horizontal east
            float hm = h.magnitude;
            if (hm < 0.05f) return false;               // field ∥ gravity — no heading info
            h /= hm;
            Vector3 m = Vector3.Cross(g, h);            // north
            // World axes expressed in device coords become ROWS of the
            // device→world matrix (columns = device axes in world, the
            // convention RotationVectorToMatrix/Extract/Attitude share).
            r[0] = h.x; r[1] = h.y; r[2] = h.z;
            r[3] = m.x; r[4] = m.y; r[5] = m.z;
            r[6] = g.x; r[7] = g.y; r[8] = g.z;
            return true;
        }

        /// <summary>Remaps the device→world matrix when the DISPLAY rotates
        /// (AOSP remapCoordinateSystem). xAxis/yAxis pick which original
        /// device axis becomes the display's new x/y (AX_* constants, sign
        /// flips allowed); the new z completes a right-handed frame.
        /// Call BEFORE extracting angles; pass the rotation only, never
        /// both this and a second correction elsewhere.</summary>
        public static void RemapAxes(float[] r, int xAxis, int yAxis, float[] dst)
        {
            // Gather source columns.
            Col(r, Mathf.Abs(xAxis), out float x0, out float x1, out float x2);
            Col(r, Mathf.Abs(yAxis), out float y0, out float y1, out float y2);
            if (xAxis < 0) { x0 = -x0; x1 = -x1; x2 = -x2; }
            if (yAxis < 0) { y0 = -y0; y1 = -y1; y2 = -y2; }
            // New z = x × y keeps the frame right-handed.
            float z0 = x1 * y2 - x2 * y1;
            float z1 = x2 * y0 - x0 * y2;
            float z2 = x0 * y1 - x1 * y0;
            dst[0] = x0; dst[1] = y0; dst[2] = z0;
            dst[3] = x1; dst[4] = y1; dst[5] = z1;
            dst[6] = x2; dst[7] = y2; dst[8] = z2;
        }

        /// <summary>Android Display rotation (0–3) → the remap pair that
        /// converts device-natural axes into display-relative axes.
        /// Portrait-locked apps always see rotation 0.</summary>
        public static void DisplayRemapAxes(int rotation, out int xAxis, out int yAxis)
        {
            switch (rotation)
            {
                case 1:  xAxis = AX_Y;      yAxis = AX_NEG_X; break; // landscape (90° CCW)
                case 2:  xAxis = AX_NEG_X;  yAxis = AX_NEG_Y; break; // upside down
                case 3:  xAxis = AX_NEG_Y;  yAxis = AX_X;     break; // landscape (90° CW)
                default: xAxis = AX_X;      yAxis = AX_Y;     break; // portrait
            }
        }

        static void Col(float[] r, int axis, out float x, out float y, out float z)
        {
            int c = axis - 1;   // AX_* constants are 1-based (AOSP convention)
            x = r[c]; y = r[3 + c]; z = r[6 + c];
        }

        /// <summary>All orientation angles from a device→world matrix,
        /// in one shot. Azimuths 0–360 clockwise from north, pitches
        /// +above horizon, rolls about the named axis.</summary>
        public static void Extract(float[] r,
            out float camAzimuth, out float camPitch, out float camRoll,
            out float deviceYaw, out float devicePitch, out float deviceRoll)
        {
            deviceYaw = Wrap360(Mathf.Atan2(r[1], r[4]) * Mathf.Rad2Deg);
            devicePitch = Mathf.Asin(Mathf.Clamp(r[7], -1f, 1f)) * Mathf.Rad2Deg;
            deviceRoll = Mathf.Atan2(-r[6], r[8]) * Mathf.Rad2Deg;

            // Camera forward = device −z → world = −col2 = (−r2, −r5, −r8).
            float fx = -r[2], fy = -r[5], fz = -r[8];
            float horiz = Mathf.Sqrt(fx * fx + fy * fy);
            camAzimuth = Wrap360(Mathf.Atan2(fx, fy) * Mathf.Rad2Deg);
            camPitch = Mathf.Atan2(fz, Mathf.Max(horiz, 1e-4f)) * Mathf.Rad2Deg;
            camRoll = Mathf.Atan2(r[6], r[7]) * Mathf.Rad2Deg;
        }

        /// <summary>Device attitude as a Unity quaternion. Unity's device
        /// frame differs from Android's only in z sign (Unity +z = into
        /// screen = camera forward), so the device attitude in the ENU
        /// world is LookRotation(cameraFwd, topEdge) — portrait camera
        /// attitude for free.</summary>
        public static Quaternion Attitude(float[] r)
        {
            // Columns of R in Unity world (x=east→x, z=up→y, y=north→z).
            Vector3 fwd = new Vector3(-r[2], -r[8], -r[5]);   // −z col → cam fwd
            Vector3 up = new Vector3(r[1], r[7], r[4]);       // +y col → top edge
            if (fwd.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.LookRotation(fwd, up.sqrMagnitude > 1e-6f ? up : Vector3.up);
        }

        /// <summary>
        /// Full attitude from a compass azimuth + gravity only — the
        /// UnityCompass fallback's attitude estimate. The compass azimuth
        /// on a portrait device tracks the CAMERA direction at AR poses
        /// (top-edge azimuth degenerates upright — the projection's
        /// horizontal component vanishes), so we treat it as the bearing
        /// of device −z. <paramref name="downDev"/> is the gravity vector
        /// pointing toward the ground in device coords (negate Android's
        /// accelerometer, which reports proper acceleration = up).
        /// </summary>
        public static void AttitudeFromAzimuthGravity(float azimuthDeg, Vector3 downDev, float[] dstR)
        {
            Vector3 g = -downDev;                        // world-up in device coords
            if (g.sqrMagnitude < 1e-6f) g = new Vector3(0f, 0f, 1f);
            g.Normalize();

            float rad = azimuthDeg * Mathf.Deg2Rad;
            float sx = Mathf.Sin(rad), cx = Mathf.Cos(rad);

            // Camera fwd (−z dev): z-component = −g.z; horizontal part
            // along azimuth bearing.
            float s = Mathf.Sqrt(Mathf.Max(0f, 1f - g.z * g.z));
            Vector3 f = new Vector3(s * sx, s * cx, -g.z);
            // Top-edge (+y dev): z-component = g.y; horizontal part along
            // azimuth — degenerates to pure vertical when upright, which
            // is correct (that's why top-edge azimuth is meaningless there).
            float h = Mathf.Sqrt(Mathf.Max(0f, 1f - g.y * g.y));
            Vector3 u0 = new Vector3(h * sx, h * cx, g.y);
            // Camera up = top edge orthogonalised to camera fwd
            // (Gram-Schmidt; they coincide only in the 90° side-roll
            // pose, where world-up is the fallback).
            Vector3 u = u0 - Vector3.Dot(u0, f) * f;
            if (u.sqrMagnitude < 1e-4f)
                u = Vector3.up - Vector3.Dot(Vector3.up, f) * f;
            u.Normalize();
            Vector3 x = Vector3.Cross(f, u);             // device x = y×z = u×(−f) = f×u
            dstR[0] = x.x;  dstR[1] = u.x;  dstR[2] = -f.x;
            dstR[3] = x.y;  dstR[4] = u.y;  dstR[5] = -f.y;
            dstR[6] = x.z;  dstR[7] = u.z;  dstR[8] = -f.z;
        }
    }
}

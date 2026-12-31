using System;

namespace OMK.Spatial
{
    /// <summary>
    /// Pure GPS fix-acceptance decision — no Unity objects, unit-testable
    /// like <see cref="GeoMath"/>. The caller (GpsService) owns the state
    /// (held position, timestamps, relocation cluster); this evaluates one
    /// incoming fix against the held one and classifies it.
    ///
    /// Rules, in order:
    ///   first fix / restarted service → accept (an anchor must exist);
    ///   jump within the on-foot motion budget → accept;
    ///   jump within the absolute cap → accept only if the new fix is at
    ///   least as confident as the held one (a low-confidence fix never
    ///   replaces a more reliable recent position);
    ///   jump beyond the cap → accept only as an accuracy-improved re-fix
    ///   after a real update gap; otherwise reject.
    ///
    /// The absolute cap grows ONLY with elapsed time between accepted
    /// fixes (delayed updates are legitimate) — reported accuracy never
    /// inflates it.
    /// </summary>
    public static class GpsFixFilter
    {
        public enum Verdict
        {
            /// <summary>No held position — the fix anchors the stream.</summary>
            AcceptFirst,
            /// <summary>Timestamps reset (service restarted) — trust it.</summary>
            AcceptRestart,
            /// <summary>Plausible on-foot movement.</summary>
            AcceptMove,
            /// <summary>Inside the absolute cap at equal/better confidence.</summary>
            AcceptWithinCap,
            /// <summary>Post-gap relocation with meaningfully better accuracy.</summary>
            AcceptRefix,
            /// <summary>Inside the cap but the fix is less confident than held.</summary>
            RejectLowConfidence,
            /// <summary>Beyond every bound — GPS glitch, hold position.</summary>
            RejectJump
        }

        public struct Settings
        {
            /// <summary>Displacement ceiling (m) for ordinary short-interval
            /// fixes; grows with elapsed time, never with accuracy.</summary>
            public float AbsoluteMeters;
            /// <summary>Plausible on-foot speed (m/s) for the motion budget.</summary>
            public float MaxSpeedMps;
            /// <summary>Update gap (s) after which a big jump may be a re-fix.</summary>
            public float RefixGapSeconds;
            /// <summary>A re-fix must improve on held accuracy by at least
            /// this factor (0.6 = new acc ≤ 60% of held).</summary>
            public float RefixAccuracyRatio;
            /// <summary>Hard ceiling (m) for a re-fix jump.</summary>
            public float RefixMaxMeters;
        }

        /// <summary>
        /// Classifies <paramref name="next"/> against the held position.
        /// <paramref name="dt"/> is the gap in the fix stream — seconds
        /// since the last SEEN fix (not the last accepted one). A genuine
        /// update delay widens the movement budget; rejected fixes
        /// streaming at full cadence never grow it.
        /// </summary>
        public static Verdict Evaluate(
            GeoCoordinate prev, bool hasPrev, float prevAcc,
            GeoCoordinate next, float nextAcc, double dt, in Settings s,
            out double jumpMeters, out double impliedSpeed)
        {
            jumpMeters = hasPrev ? GeoMath.DistanceMeters(prev, next) : 0.0;
            impliedSpeed = dt > 0.0 ? jumpMeters / dt : 0.0;

            if (!hasPrev)
                return Verdict.AcceptFirst;
            if (dt <= 0.0)
                return Verdict.AcceptRestart;

            // On-foot motion budget + a small bounded noise slack — the
            // slack scales with the NEW fix's accuracy and is hard-capped
            // so ±20m self-reports can't legitimise teleports.
            double plausible = s.MaxSpeedMps * dt + Math.Min(nextAcc * 0.25, 4.0);
            if (jumpMeters <= plausible)
                return Verdict.AcceptMove;

            // Absolute cap: grows with elapsed time (saturated) — delayed
            // updates are legitimate, unbounded growth is not.
            double cap = s.AbsoluteMeters
                + s.MaxSpeedMps * Math.Min(Math.Max(dt - 1.0, 0.0), 4.0);
            if (jumpMeters <= cap)
                return nextAcc <= prevAcc
                    ? Verdict.AcceptWithinCap
                    : Verdict.RejectLowConfidence;

            // Genuine re-fix after an update gap: a large jump is only
            // believable when the incoming fix is meaningfully MORE
            // confident than the position we hold.
            if (dt >= s.RefixGapSeconds
                && nextAcc <= prevAcc * s.RefixAccuracyRatio
                && jumpMeters <= s.RefixMaxMeters)
                return Verdict.AcceptRefix;

            return Verdict.RejectJump;
        }
    }
}

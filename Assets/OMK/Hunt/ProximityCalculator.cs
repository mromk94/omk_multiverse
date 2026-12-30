using OMK.Spatial;

namespace OMK.Hunt
{
    /// <summary>
    /// Geographic proximity math for hunt gameplay. Distance and bearing
    /// delegate to <see cref="GeoMath"/> (the single geodesy implementation);
    /// heading, radius and accuracy evaluation are hunt-specific and live
    /// here. Static and side-effect free — deterministic in tests.
    /// </summary>
    public static class ProximityCalculator
    {
        /// <summary>Haversine great-circle distance in meters.</summary>
        public static double HaversineDistanceMeters(GeoCoordinate a, GeoCoordinate b) =>
            GeoMath.DistanceMeters(a, b);

        /// <summary>Initial bearing from <paramref name="from"/> to <paramref name="to"/>, 0–360° clockwise from true north.</summary>
        public static double BearingDegrees(GeoCoordinate from, GeoCoordinate to) =>
            GeoMath.BearingDegrees(from, to);

        /// <summary>
        /// Signed shortest turn from the device heading to the target bearing,
        /// in degrees −180…+180. Positive means turn right (clockwise);
        /// negative means turn left.
        /// </summary>
        public static float RelativeHeadingDegrees(float targetBearingDeg, float deviceHeadingDeg)
        {
            float delta = (targetBearingDeg - deviceHeadingDeg) % 360f;
            if (delta > 180f) delta -= 360f;
            if (delta < -180f) delta += 360f;
            return delta;
        }

        /// <summary>
        /// Numeric slack absorbing geodesic round-trip error (DestinationPoint
        /// → Haversine) so radius boundaries behave inclusively under float
        /// noise. Far below any gameplay scale or GPS resolution.
        /// </summary>
        const double RadiusEpsilonMeters = 0.001;

        /// <summary>True when the player-to-object distance is inside the radius (boundary inclusive).</summary>
        public static bool IsWithinRadius(double distanceMeters, double radiusMeters) =>
            distanceMeters <= radiusMeters + RadiusEpsilonMeters;

        /// <summary>
        /// GPS accuracy gate for collection: a fix is usable only when its
        /// reported horizontal accuracy is a real, non-negative value at or
        /// under <paramref name="requiredMaxMeters"/>.
        /// </summary>
        public static bool IsAccuracyAcceptable(float accuracyMeters, float requiredMaxMeters) =>
            !float.IsNaN(accuracyMeters) &&
            accuracyMeters >= 0f &&
            accuracyMeters <= requiredMaxMeters;
    }
}

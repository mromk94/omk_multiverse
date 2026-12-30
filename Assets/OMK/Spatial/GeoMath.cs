using UnityEngine;

namespace OMK.Spatial
{
    /// <summary>
    /// Spherical-earth geodesy used by GPS, Spatial and Hunt. All angles in
    /// degrees, all distances in meters. Accuracy is adequate for hunt-scale
    /// distances (&lt; ~50 km); not intended for surveying.
    /// </summary>
    public static class GeoMath
    {
        public const double EarthRadiusMeters = 6371000.0;

        // Double-precision conversion factors — Mathf.Deg2Rad/Rad2Deg are
        // float constants and lose ~centimeters of accuracy per round trip
        // on coordinates far from 0° (e.g. longitude 36.8°E).
        const double Deg2Rad = System.Math.PI / 180.0;
        const double Rad2Deg = 180.0 / System.Math.PI;

        /// <summary>Great-circle distance between two coordinates (haversine).</summary>
        public static double DistanceMeters(GeoCoordinate a, GeoCoordinate b)
        {
            double lat1 = a.Latitude * Deg2Rad;
            double lat2 = b.Latitude * Deg2Rad;
            double dLat = (b.Latitude - a.Latitude) * Deg2Rad;
            double dLon = (b.Longitude - a.Longitude) * Deg2Rad;

            double s1 = System.Math.Sin(dLat * 0.5);
            double s2 = System.Math.Sin(dLon * 0.5);
            double h = s1 * s1 + System.Math.Cos(lat1) * System.Math.Cos(lat2) * s2 * s2;

            return 2.0 * EarthRadiusMeters * System.Math.Asin(System.Math.Sqrt(h));
        }

        /// <summary>Initial bearing from <paramref name="from"/> to <paramref name="to"/>, 0–360° clockwise from true north.</summary>
        public static double BearingDegrees(GeoCoordinate from, GeoCoordinate to)
        {
            double lat1 = from.Latitude * Deg2Rad;
            double lat2 = to.Latitude * Deg2Rad;
            double dLon = (to.Longitude - from.Longitude) * Deg2Rad;

            double y = System.Math.Sin(dLon) * System.Math.Cos(lat2);
            double x = System.Math.Cos(lat1) * System.Math.Sin(lat2)
                     - System.Math.Sin(lat1) * System.Math.Cos(lat2) * System.Math.Cos(dLon);

            double deg = System.Math.Atan2(y, x) * Rad2Deg;
            return (deg + 360.0) % 360.0;
        }

        /// <summary>Destination point reached by traveling <paramref name="distanceMeters"/> at <paramref name="bearingDeg"/> from <paramref name="origin"/>.</summary>
        public static GeoCoordinate DestinationPoint(GeoCoordinate origin, double bearingDeg, double distanceMeters)
        {
            double lat1 = origin.Latitude * Deg2Rad;
            double lon1 = origin.Longitude * Deg2Rad;
            double bearing = bearingDeg * Deg2Rad;
            double angular = distanceMeters / EarthRadiusMeters;

            double sinLat2 = System.Math.Sin(lat1) * System.Math.Cos(angular)
                           + System.Math.Cos(lat1) * System.Math.Sin(angular) * System.Math.Cos(bearing);
            double lat2 = System.Math.Asin(sinLat2);
            double lon2 = lon1 + System.Math.Atan2(
                System.Math.Sin(bearing) * System.Math.Sin(angular) * System.Math.Cos(lat1),
                System.Math.Cos(angular) - System.Math.Sin(lat1) * sinLat2);

            return new GeoCoordinate(lat2 * Rad2Deg, lon2 * Rad2Deg, origin.Altitude);
        }

        /// <summary>
        /// Converts a coordinate to a local ENU (East-North-Up) offset in
        /// meters relative to <paramref name="origin"/>. Suitable for placing
        /// world objects near the player.
        /// </summary>
        public static Vector3 ToLocalMeters(GeoCoordinate origin, GeoCoordinate target)
        {
            double latOrigin = origin.Latitude * Deg2Rad;
            double east = (target.Longitude - origin.Longitude) * Deg2Rad
                        * System.Math.Cos(latOrigin) * EarthRadiusMeters;
            double north = (target.Latitude - origin.Latitude) * Deg2Rad * EarthRadiusMeters;
            double up = target.Altitude - origin.Altitude;
            return new Vector3((float)east, (float)up, (float)north);
        }
    }
}

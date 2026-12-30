using OMK.Core;
using UnityEngine;

namespace OMK.Spatial
{
    /// <summary>
    /// Spatial math service: distance/bearing between geographic coordinates
    /// and conversion of geo coordinates into Unity world space relative to
    /// a moving origin (normally the player's latest GPS fix).
    /// </summary>
    public interface ISpatialService : IOMKService
    {
        double DistanceMeters(GeoCoordinate a, GeoCoordinate b);
        double BearingDegrees(GeoCoordinate from, GeoCoordinate to);
        GeoCoordinate DestinationPoint(GeoCoordinate origin, double bearingDeg, double distanceMeters);
        Vector3 ToLocalPosition(GeoCoordinate origin, GeoCoordinate target);
    }
}

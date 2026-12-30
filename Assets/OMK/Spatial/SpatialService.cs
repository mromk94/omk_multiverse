using OMK.Core;
using UnityEngine;

namespace OMK.Spatial
{
    /// <summary>
    /// Stateless spatial service delegating to <see cref="GeoMath"/>.
    /// Registered so hunt/gameplay code depends on an interface, not statics.
    /// </summary>
    public sealed class SpatialService : ISpatialService
    {
        public string ServiceName => "Spatial";
        public int InitPriority => 50;

        public void Initialize(OMKServiceContext context)
        {
            OMKLog.Debug(ServiceName, "Ready");
        }

        public void Shutdown() { }

        public double DistanceMeters(GeoCoordinate a, GeoCoordinate b) => GeoMath.DistanceMeters(a, b);
        public double BearingDegrees(GeoCoordinate from, GeoCoordinate to) => GeoMath.BearingDegrees(from, to);
        public GeoCoordinate DestinationPoint(GeoCoordinate origin, double bearingDeg, double distanceMeters) =>
            GeoMath.DestinationPoint(origin, bearingDeg, distanceMeters);
        public Vector3 ToLocalPosition(GeoCoordinate origin, GeoCoordinate target) =>
            GeoMath.ToLocalMeters(origin, target);
    }
}

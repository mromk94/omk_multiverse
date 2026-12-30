namespace OMK.Spatial
{
    /// <summary>
    /// World-space anchor coordinates shared across assemblies that can't
    /// see each other (e.g. OMK.Perception has no OMK.Hunt reference).
    /// The Nairobi sector is the alpha world's origin — simulated fixes,
    /// practice deploys and indoor training all root here.
    /// </summary>
    public static class SpatialAnchors
    {
        public static readonly GeoCoordinate Nairobi = new GeoCoordinate(-1.2921, 36.8219, 1660);
    }
}

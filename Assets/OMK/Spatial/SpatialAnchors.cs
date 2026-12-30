namespace OMK.Spatial
{
    /// <summary>
    /// World-space anchor coordinates shared across assemblies that can't
    /// see each other (e.g. OMK.Perception has no OMK.Hunt reference).
    /// The Lagos sector is the alpha world's origin — simulated fixes,
    /// practice deploys and indoor training all root here.
    /// </summary>
    public static class SpatialAnchors
    {
        public static readonly GeoCoordinate Home = new GeoCoordinate(6.5244, 3.3792, 38);
    }
}

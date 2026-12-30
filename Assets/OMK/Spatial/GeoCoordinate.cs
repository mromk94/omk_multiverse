namespace OMK.Spatial
{
    /// <summary>
    /// WGS84 position. Latitude/longitude in decimal degrees, altitude in
    /// meters above mean sea level (0 when unknown).
    /// </summary>
    public readonly struct GeoCoordinate
    {
        public GeoCoordinate(double latitude, double longitude, double altitude = 0.0)
        {
            Latitude = latitude;
            Longitude = longitude;
            Altitude = altitude;
        }

        public double Latitude { get; }
        public double Longitude { get; }
        public double Altitude { get; }

        public bool IsValid =>
            Latitude >= -90.0 && Latitude <= 90.0 &&
            Longitude >= -180.0 && Longitude <= 180.0;

        public override string ToString() =>
            Latitude.ToString("F6") + ", " + Longitude.ToString("F6") + " @ " + Altitude.ToString("F1") + "m";
    }
}

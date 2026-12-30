using OMK.Core;

namespace OMK.Compass
{
    /// <summary>
    /// Device magnetometer heading service. Headings are in degrees clockwise
    /// from north (0–360). True heading requires the location service to be
    /// running on some platforms; it may report 0 until a fix exists.
    /// </summary>
    public interface ICompassService : IOMKService
    {
        /// <summary>True when the device reports a compass sensor and it is enabled.</summary>
        bool IsAvailable { get; }

        /// <summary>Heading relative to true north in degrees, 0–360.</summary>
        float TrueHeading { get; }

        /// <summary>Heading relative to magnetic north in degrees, 0–360.</summary>
        float MagneticHeading { get; }

        /// <summary>Sensor accuracy in degrees. Negative means unreliable.</summary>
        float AccuracyDegrees { get; }
    }
}

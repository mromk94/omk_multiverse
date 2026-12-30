using OMK.Core;
using UnityEngine;

namespace OMK.Compass
{
    /// <summary>
    /// Owns the UnityEngine compass sensor lifecycle. Enables the sensor at
    /// boot and disables it at shutdown. Headings are read on demand from
    /// Input.compass — consumers should read once per frame at most and
    /// smooth the value for display (the spatial provider does this).
    /// In the Unity Editor the service emits a slow rotating simulated
    /// heading so fusion and UI can be tested without hardware.
    /// </summary>
    public sealed class CompassService : ICompassService
    {
        bool _simulating;
        float _simHeadingOverride = -1f;

        public string ServiceName => "Compass";
        public int InitPriority => 45;

        /// <summary>True while emitting a simulated heading (Unity Editor only).</summary>
        public bool IsSimulating => _simulating;

        /// <summary>True while a developer-supplied heading overrides the rotating simulation.</summary>
        public bool SimulatedOverrideActive => _simulating && _simHeadingOverride >= 0f;

        public bool IsAvailable => _simulating || Input.compass.enabled;
        public float TrueHeading => _simulating ? SimulatedHeading() : Input.compass.trueHeading;
        public float MagneticHeading =>
            _simulating ? (SimulatedHeading() + 357.5f) % 360f : Input.compass.magneticHeading;
        public float AccuracyDegrees => _simulating ? 4f : Input.compass.headingAccuracy;

        public void Initialize(OMKServiceContext context)
        {
            if (Application.isEditor)
            {
                _simulating = true;
                OMKLog.Info(ServiceName, "Editor mode — emitting simulated heading");
                return;
            }

            Input.compass.enabled = true;
            if (!Input.compass.enabled)
            {
                OMKLog.Warning(ServiceName, "Compass sensor not available on this device");
            }
            else
            {
                OMKLog.Info(ServiceName, "Compass enabled");
            }
        }

        /// <summary>
        /// Pins the simulated heading to a fixed value (editor tooling).
        /// Negative clears the override; only meaningful while
        /// <see cref="IsSimulating"/>.
        /// </summary>
        public void SetSimulatedHeading(float degrees)
        {
            _simHeadingOverride = degrees < 0f ? -1f : ((degrees % 360f) + 360f) % 360f;
        }

        /// <summary>Returns the simulation to its rotating default.</summary>
        public void ClearSimulatedHeading()
        {
            _simHeadingOverride = -1f;
        }

        public void Shutdown()
        {
            _simulating = false;
            _simHeadingOverride = -1f;
            Input.compass.enabled = false;
        }

        float SimulatedHeading()
        {
            if (_simHeadingOverride >= 0f)
                return _simHeadingOverride;
            return (Time.time * 10f) % 360f;
        }
    }
}

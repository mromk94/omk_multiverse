using System;
using OMK.Core;

namespace OMK.Performance
{
    public enum PerformanceGrade
    {
        Good = 0,
        Degraded = 1,
        Critical = 2
    }

    /// <summary>
    /// Frame-time and memory telemetry. Maintains a rolling window of frame
    /// times and classifies the device into a <see cref="PerformanceGrade"/>
    /// so gameplay and rendering can react (e.g. drop target framerate).
    /// </summary>
    public interface IPerformanceService : IOMKService, IOMKTickable
    {
        float AverageFrameMs { get; }
        float WorstFrameMs { get; }
        long ManagedMemoryBytes { get; }
        PerformanceGrade Grade { get; }

        /// <summary>Raised when Grade changes. Argument is the new grade.</summary>
        event Action<PerformanceGrade> GradeChanged;
    }
}

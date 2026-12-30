using System;
using OMK.Core;

namespace OMK.Performance
{
    /// <summary>
    /// Rolling-window performance monitor. Samples deltaTime each tick into
    /// a ring buffer (config.perfSampleWindow frames), computes average and
    /// worst frame time, and grades the device against the degraded/critical
    /// thresholds in OMKConfiguration. Emits GradeChanged on transitions so
    /// other services can degrade gracefully.
    /// </summary>
    public sealed class PerformanceService : IPerformanceService
    {
        float[] _samples;
        int _head;
        int _count;
        PerformanceGrade _grade = PerformanceGrade.Good;
        OMKConfiguration _config;

        public string ServiceName => "Performance";
        public int InitPriority => 15;

        public float AverageFrameMs { get; private set; }
        public float WorstFrameMs { get; private set; }
        public long ManagedMemoryBytes => GC.GetTotalMemory(false);
        public PerformanceGrade Grade => _grade;
        public event Action<PerformanceGrade> GradeChanged;

        public void Initialize(OMKServiceContext context)
        {
            _config = context.Config;
            _samples = new float[Math.Max(8, _config.perfSampleWindow)];
            _head = 0;
            _count = 0;
        }

        public void Tick(float deltaTime)
        {
            _samples[_head] = deltaTime * 1000f;
            _head = (_head + 1) % _samples.Length;
            if (_count < _samples.Length)
                _count++;

            Recompute();
        }

        public void Shutdown() { }

        void Recompute()
        {
            float sum = 0f;
            float worst = 0f;
            for (int i = 0; i < _count; i++)
            {
                float ms = _samples[i];
                sum += ms;
                if (ms > worst)
                    worst = ms;
            }
            if (_count == 0)
                return;

            AverageFrameMs = sum / _count;
            WorstFrameMs = worst;

            PerformanceGrade next =
                AverageFrameMs >= _config.criticalFrameMs ? PerformanceGrade.Critical :
                AverageFrameMs >= _config.degradedFrameMs ? PerformanceGrade.Degraded :
                PerformanceGrade.Good;

            if (next == _grade)
                return;

            _grade = next;
            OMKLog.Warning(ServiceName, "Grade -> " + next +
                " (avg " + AverageFrameMs.ToString("F1") + "ms, worst " + WorstFrameMs.ToString("F1") + "ms)");
            GradeChanged?.Invoke(next);
        }
    }
}

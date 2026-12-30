# Performance Budget — Alpha 0.1 (itel A300+)

Budgets are set for the **3 GB RAM base SKU** under sustained outdoor
(GPS-active) play. `PerformanceService` enforces the frame-time side at
runtime; the rest is enforced by review + profiling.

## Frame budget

| Metric | Budget | Enforcement |
|---|---|---|
| Target framerate | 30 fps | `Application.targetFrameRate = 30` (`RenderingService`) |
| Frame time | ≤ 33.3 ms avg | ring-buffer telemetry |
| Degraded threshold | ≥ 40 ms avg (120-frame window) | `PerformanceGrade.Degraded` event |
| Critical threshold | ≥ 50 ms avg | `PerformanceGrade.Critical` event |
| Worst frame (steady state) | ≤ 66 ms | `WorstFrameMs` telemetry |

Thresholds are tunable in `OMKConfiguration` (`degradedFrameMs`,
`criticalFrameMs`, `perfSampleWindow`).

## Memory budget

| Metric | Budget |
|---|---|
| Managed heap | ≤ 150 MB steady state |
| Total private memory | ≤ 1.0 GB (Go-edition ceiling) |
| GC spikes | zero per-frame allocations in Tick paths |
| Storage footprint | ≤ 200 MB installed |

`ManagedMemoryBytes` is exposed for on-screen diagnostics; per-frame
allocations in `Tick` are a code-review failure.

## Rendering budget

| Metric | Budget |
|---|---|
| Quality level | single `OMK Low` profile |
| Shadows | off (`shadows: 0`) |
| Pixel lights | 0 |
| Anti-aliasing | off |
| LOD bias | 0.7 |
| Camera far plane | 200 m |
| Draw calls | ≤ 60 visible (hunt overlay is UI + sparse world markers) |
| vSync | off — manual 30 fps cap |

## Thermal & battery

- GPS is the dominant drain on Go-edition hardware: the service requests
  5 m desired accuracy with a 1 m update distance — do not tighten
  without a power test.
- Screen stays awake only while the app runs
  (`SleepTimeout.NeverSleep`); on pause the hunt suspends and the OS may
  doze the sensors.
- 30 fps cap is deliberate: it keeps the Mali-G52 MC2 inside its
  efficient clock range and roughly halves sustained power vs 60.

## Startup budget

| Metric | Budget |
|---|---|
| Cold start to first frame | ≤ 3 s |
| Service initialization | ≤ 500 ms total (all 10 services) |
| GPS first fix (outdoors) | ≤ 20 s → `gpsStartupTimeoutSeconds` |

## What to do when the budget breaks

1. Read `PerformanceService` grade + `AverageFrameMs`/`WorstFrameMs`.
2. `Degraded` → hunt UI should slim effects; `Critical` → consider
   dropping target framerate to 24 via `RenderingService.ApplyProfile`.
3. Never raise budgets silently — change `OMKConfiguration` and this
   document together.

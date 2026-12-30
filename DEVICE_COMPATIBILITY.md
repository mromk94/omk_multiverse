# Device Compatibility — itel A300+ (reference device)

## Hardware profile

| Component | Spec |
|---|---|
| SoC | MediaTek Helio G81 (MT6769), 12 nm |
| CPU | Octa-core: 2× Cortex-A75 @ 2.0 GHz + 6× Cortex-A55 @ 1.7 GHz |
| GPU | Mali-G52 MC2 (GLES 3.2, Vulkan 1.x) |
| RAM | 3 / 4 / 6 GB (base SKU is 3 GB — design target) |
| Storage | 64 / 128 GB + microSD |
| Display | 6.78" IPS, 720×1576, ~20:9 portrait, up to 120 Hz |
| OS | Android 16 (Go edition) |
| GNSS | GPS, A-GPS, GLONASS, BeiDou, Galileo |
| Sensors | Accelerometer, magnetometer (compass), proximity |
| Connectivity | Dual-band Wi-Fi, Bluetooth 5.0, LTE |

## Project settings mapped to the device

| Requirement | Setting | Value |
|---|---|---|
| 64-bit build | `AndroidTargetArchitectures` | `2` (ARM64 only) |
| Runtime | `scriptingBackend.Android` | `1` (IL2CPP) |
| Min OS | `AndroidMinSdkVersion` | `26` (Android 8.0) — device ships 16 |
| Target OS | `AndroidTargetSdkVersion` | `0` (highest installed SDK) |
| Orientation | `defaultScreenOrientation` | `1` (Portrait); portrait-only autorotate flags |
| Graphics APIs | `m_BuildTargetGraphicsAPIs` | Automatic → Vulkan, GLES3 |
| Package id | `applicationIdentifier.Android` | `com.omk.multiverse` |
| Quality tier | QualitySettings | single level `OMK Low` |
| Color space | `m_ActiveColorSpace` | `0` (Gamma — cheapest on Mali-G52) |
| UI reference | `UIService.ReferenceResolution` | 720×1576 (native panel) |

## Sensor/feature notes

- **GPS:** multi-constellation GNSS is present; `GpsService` treats
  `Input.location.isEnabledByUser == false` as `GpsStatus.Disabled`
  rather than an error. Go-edition power management is aggressive —
  expect fixes to stall when the app is backgrounded (`OnApplicationPause`
  pauses the hunt).
- **Compass:** magnetometer present; `trueHeading` stays 0 until a GPS
  fix exists on some MediaTek builds. Consumers must tolerate
  `IsAvailable` and `AccuracyDegrees < 0`.
- **Camera-as-AR:** no ARCore dependency — Alpha 0.1 uses the Unity
  camera overlay path only, so no AR capability requirements exist.
- **Display:** 120 Hz panel, but the app caps at 30 fps (see
  `PERFORMANCE_BUDGET.md`) — Go-edition thermal and battery limits make
  higher caps counterproductive on the 3 GB SKU.

## Known risks / watchlist

1. **32-bit userspace check:** Android Go builds on some itel devices
   ship a 32-bit userspace even on 64-bit silicon. Verify the retail
   A300+ unit reports `arm64-v8a` in `adb shell getprop ro.product.cpu.abilist`.
   If it reports only `armeabi-v7a`, `AndroidTargetArchitectures` must be
   widened to `1|2` (ARMv7+ARM64) before release.
2. **RAM:** the 3 GB SKU leaves roughly 1.2–1.5 GB to the app after Go
   edition overhead. Stay inside the memory budget in
   `PERFORMANCE_BUDGET.md`.
3. **Vulkan on Mali-G52:** supported, but GLES3 is the more heavily
   tested path on Go-edition firmware. If device testing shows Vulkan
   artifacts, pin the graphics API list to OpenGLES3.

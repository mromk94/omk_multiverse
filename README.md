# OMK Multiverse — Alpha 0.1

Standalone Unity application for Android. First game: **OMK Hunt**, a
GPS/compass-driven real-world hunt experience targeting the itel A300+.

- **Engine:** Unity 6 LTS (`6000.3.0f1`)
- **Target:** Android, ARM64, IL2CPP, min SDK 26
- **Orientation:** Portrait only
- **Render pipeline:** Built-in RP, single low-tier quality profile

## Repository layout

```
Assets/OMK/
  App/          Composition root — OMKGameBootstrap + OMK.App asmdef,
                Screens/ (9 uGUI screens) + UI/ (OMKTheme palette,
                ScreenNavigator, UIObjectPool, UIEntrance, OMKVoice)
  Core/         OMK.Core: service contracts, registry, runtime, config, logging
  Camera/       ICameraService — scene camera + WebCamTexture feed pipeline
  Spatial/      GeoCoordinate, GeoMath, ISpatialService, ISpatialProvider,
                SpatialSnapshot, SensorCapabilityDetector
  GPS/          IGpsService — LocationService wrapper with status machine
  Compass/      ICompassService — magnetometer heading
  Gyroscope/    IGyroscopeService — device attitude + rotation rate
  Perception/   CameraGpsProvider — fused SpatialSnapshot (no ARCore)
  Hunt/         IHuntService + HuntEngine — proximity/discovery gameplay:
                HuntObject, HuntSession, DiscoveryEngine, ProximityCalculator,
                TreasureStateManager, CollectionController, RewardManager,
                SimulatedHuntWorld
  Rendering/    IRenderingService — fps cap, orientation, quality profile
  Networking/   INetworkingService — reachability + tick-driven HTTP GET
  Storage/      IStorageService — atomic JSON file persistence
  Performance/  IPerformanceService — rolling frame-time telemetry + grading
  UI/           IUIService — overlay canvas + named screen registry
  Editor/       Batch Android build entry point + OMK/Hunt Simulator window
                (editor-only assembly)
  Tests/        OMK.Tests — NUnit EditMode suite (deterministic, no frames)
  Resources/    OMKConfiguration.asset — centralized tuning
  Scenes/       Bootstrap.unity — the only scene in Alpha 0.1
```

## Boot flow

`Bootstrap.unity` contains a single GameObject (`OMKBootstrap`) carrying
`OMKGameBootstrap`. On `Awake` it:

1. Loads `OMKConfiguration` from `Resources` (falls back to defaults).
2. Composes the service graph into `OMKRuntime`.
3. Initializes every service in `InitPriority` order.
4. Pumps `IOMKTickable.Tick(deltaTime)` each frame from `Update`.
5. Shuts services down in reverse order on destroy.

See `ARCHITECTURE.md` for the full module contract and dependency rules.

## Building the APK

**Editor:** `OMK → Build → Android APK`, or File → Build Settings → Android → Build.

**Batch / CI:**

```
Unity -batchmode -projectPath <repo> -buildTarget Android \
      -executeMethod OMK.EditorTools.AndroidBuild.BuildApk \
      -buildOutput Builds/Android/OMK-Multiverse.apk -quit
```

Player settings (package id `com.omk.multiverse`, ARM64, portrait,
IL2CPP) are committed in `ProjectSettings.asset` — no build-time
overrides are applied.

## Runtime permissions

The OS will request at first launch:

- `CAMERA` and `ACCESS_FINE_LOCATION` — both requested at startup by
  `DevicePermissions` (OMK.Core) via `UnityEngine.Android.Permission`
  (requires the `com.unity.modules.androidjni` built-in package).
  `GpsService` holds `Input.location.Start()` until the grant lands
  and reports `Disabled` if denied; the camera keeps its own grant
  state machine (`CameraPermissionManager`) as a fallback.
- `INTERNET` / `ACCESS_NETWORK_STATE` — only needed once live
  endpoints exist; not forced on yet (`ForceInternetPermission: 0`).
- Manifest entries for CAMERA / FINE+COARSE LOCATION / VIBRATE are
  auto-emitted by Unity from WebCamTexture / LocationService /
  Handheld.Vibrate usage.

## Android behaviours

- Back gesture/button → `KeyCode.Escape` → `ScreenNavigator.HandleBack()`
  (closes open modal → pops back stack → quits at home). Enabled via
  `Input.backButtonLeavesApp = false`.
- Portrait-locked (`defaultInterfaceOrientation = Portrait`).
- Every screen root carries `SafeAreaView` — UI insets into
  `Screen.safeArea` (punch-hole / gesture bar) while the camera feed
  and app surface stay full-bleed (`androidRenderOutsideSafeArea: 1`).
- `OMKSound` persists MUSIC/SFX toggles (`omk.audio.*` PlayerPrefs);
  chips on the Main Menu flip them.

## Hunt UI

Nine code-built uGUI screens in dark/orange/white: Splash → Main Menu →
World Discovery, Hunt Radar, Camera Hunt, Inventory, Diagnostics, plus
Treasure Reveal and Collection Success modals. `ScreenNavigator` owns
the back stack + modals; repeated elements (discovery rows, radar
blips) come from `UIObjectPool`. The Camera Hunt screen overlays the
live feed with reticle, treasure sigil, compass edge-arrow, a cardinal
compass tape, HUD corner brackets, a scanline sweep, distance, claim
progress, GPS accuracy and the Collect button — screen-space overlays
only (no fake 3D anchoring), per Alpha scope.

Presentation layer: `OMKVoice` gives the hunt a narrator (an ORACLE
line per screen/state); each treasure carries `Tier` + `Lore` shown on
reveal, collection and in inventory. `UIEntrance` animates screen
entrances; radar blips breathe, marks rotate, success counts up.
Tracking connects screens: tap a Discovery row (or the Main Menu
nearest-signal card) to pin a target that Camera Hunt locks onto.

Squad Hunt (simulated) lists nearby hunters with live ping, presence
and a shared-signal activity feed — the shape real multiplayer sync
will fill. The camera feed is auto-enhanced (exposure/contrast/grain/
vignette shader with a luminance probe — low-light feeds get boosted,
the VISION chip shows the boost). All audio is synthesized at boot —
clicks, reveal/collect jingles, claim ticks, an ambient pad — plus
haptics on reveal/collect. ORACLE-1, a floating wisp companion,
comments on the hunt from the camera view. `./omk.sh start|play|
stop|restart|status|capture` drives the editor from the terminal.

On device, Diagnostics shows live camera/GPS/compass/gyro status. In the
Editor the feed uses the webcam and sensors are simulated.

## Documentation

- `ARCHITECTURE.md` — module map, service lifecycle, dependency rules
- `DEVICE_COMPATIBILITY.md` — itel A300+ hardware profile and requirements
- `PERFORMANCE_BUDGET.md` — frame, memory, and battery budgets

# OMK Multiverse — Architecture (Alpha 0.1)

## Design intent

One Unity standalone app hosting multiple games ("multiverse"). Every
capability lives behind an interface in its own assembly, and every
service runs under a single deterministic lifecycle owned by `OMKRuntime`.
Gameplay code never touches Unity subsystems (location, compass, camera,
canvas, HTTP, files) directly — it asks a service.

## Layers

```
┌─────────────────────────────────────────────────────────────┐
│ OMK.App (composition root — the only place services are new'd) │
├─────────────────────────────────────────────────────────────┤
│ OMK.Hunt  — gameplay domain (depends on GPS/Spatial/Compass)  │
│ OMK.Perception — CameraGpsProvider: fuses sensors into a      │
│                  unified SpatialSnapshot (no ARCore)          │
├──────────┬──────────┬──────────┬──────────┬─────────────────┤
│ Camera   │ GPS      │ Compass  │ Gyroscope│ UI              │
│ Spatial  │ Storage  │ Rendering│ Networking│ Performance    │
├──────────┴──────────┴──────────┴──────────┴─────────────────┤
│ OMK.Core — IOMKService, IOMKTickable, registry, runtime,      │
│            OMKConfiguration, OMKLog                           │
└─────────────────────────────────────────────────────────────┘
```

`OMK.Editor` (editor-only) holds batch build tooling; it is stripped
from players entirely.

## Service contract

```csharp
public interface IOMKService
{
    string ServiceName { get; }
    int    InitPriority { get; }          // lower initializes first
    void   Initialize(OMKServiceContext context);
    void   Shutdown();
}

public interface IOMKTickable { void Tick(float deltaTime); }
```

- `Initialize` runs once at boot, sorted by `InitPriority`.
- `Shutdown` runs once at teardown, in reverse order.
- `Tick` runs every frame from the bootstrap `Update` — services are
  tick-driven instead of spawning coroutines or MonoBehaviours.
- A service that throws during `Initialize` aborts boot and everything
  already started is shut down cleanly.
- Services resolve each other through `context.Services`
  (`OMKServiceRegistry`) by interface type — never by concrete class.

## Init order (Alpha 0.1)

| Priority | Service      | Responsibility |
|---------:|--------------|----------------|
| 10 | Rendering    | fps cap (30), vSync off, portrait, screen awake |
| 15 | Performance  | frame-time ring buffer, Good/Degraded/Critical grade |
| 20 | Storage      | `persistentDataPath/omk/*.json`, atomic writes |
| 30 | Networking   | reachability state + polled UnityWebRequests |
| 40 | GPS          | `Input.location` status machine, fix validation |
| 45 | Compass      | `Input.compass` enable/disable + headings |
| 46 | Gyroscope    | `Input.gyro` attitude + rotation rate |
| 50 | Spatial      | stateless geodesy (delegates to `GeoMath`) |
| 60 | Camera       | scene camera + WebCamTexture feed pipeline |
| 70 | UI           | overlay canvas (720×1576 ref) + EventSystem + screens |
| 80 | SpatialProvider | `CameraGpsProvider` — throttled fused snapshots |
| 100| Hunt         | HuntEngine shell — feeds SpatialSnapshot into gameplay |

## Camera perception pipeline

`CameraService` (OMK.Camera) orchestrates three internal components:

- `CameraPermissionManager` — runtime CAMERA permission via
  `Application.RequestUserAuthorization(UserAuthorization.WebCam)`
  (the manifest entry is emitted automatically by WebCamTexture usage).
  On Android the startup `DevicePermissions` gate (OMK.Core) pre-requests
  CAMERA + ACCESS_FINE_LOCATION so the grant is already in place, and
  `GpsService` defers `Input.location.Start()` until it lands.
- `CameraLifecycleManager` — WebCamTexture owner: rear-device selection,
  lightweight requested resolution (640×480@30), async startup with a
  timeout, suspend on app pause, texture release on stop.
- `CameraBackgroundRenderer` — RawImage on the UI canvas (first sibling,
  so screens draw above), correcting `videoRotationAngle`,
  `videoVerticallyMirrored`, and cover-fit scaling.

`SpatialSnapshot` + `ISpatialProvider` live in OMK.Spatial as contracts;
`CameraGpsProvider` (OMK.Perception) implements the fusion — GPS position,
exponentially-smoothed compass heading, gyro attitude and camera state at
`spatialSnapshotHz`. Every sensor is optional; missing hardware degrades
snapshot fields, never fails. `SensorCapabilityDetector` reports observed
capabilities for the diagnostics screen.

In the Unity Editor, GPS/Compass/Gyroscope emit simulated data (Nairobi
anchor fixes, rotating heading, rotating attitude); the camera feed uses
the real webcam. `GpsService.SetSimulatedFix` and
`CompassService.SetHeadingOverride` (concrete-class APIs, not on the
interfaces) let editor tooling move the simulated player — the
**OMK → Hunt Simulator** window teleports/nudges the player, sets fix
accuracy and heading, and jumps to any treasure.

## Hunt engine

`HuntService` is a thin shell: it adapts each `SpatialSnapshot` into a
`HuntPlayerState` DTO and pumps `HuntEngine.Update`. All gameplay rules
live in pure C# classes with no Unity lifecycle or sensor access:

- `TreasureStateManager` — owns the state graph (HIDDEN ⇄ NEARBY ⇄
  DISCOVERABLE → CLAIM_PENDING → COLLECTED) and rejects illegal moves.
- `DiscoveryEngine` — per-update proximity evaluation: distance, bearing,
  radius classification, demotions when the player leaves range.
- `ProximityCalculator` — haversine distance, bearing, relative heading,
  radius checks and the GPS-accuracy gate (delegates geodesy to
  `GeoMath`).
- `CollectionController` — claim flow: interact starts a timed claim
  (accuracy-gated); leaving the radius or degrading accuracy cancels.
- `RewardManager` — local point grants per collection, queued for a
  future server sync (no server integration in Alpha 0.1).
- `HuntSession` — run-scoped record (elapsed time, per-object states,
  collected count).
- `HuntObjectView` — per-update read model for UI (distance, bearing,
  relative heading, claim progress).

Thresholds (search 100 m, discovery 15 m, required accuracy ≤ 20 m,
claim duration) live in `HuntSettings`: defaults on `OMKConfiguration`,
overridable locally via `ApplySettings` and remotely via
`ApplyRemoteSettingsJson` — persisted under `omk.hunt.remoteSettings` and
re-applied on next boot. `SimulatedHuntWorld.CreateNairobi()` provides
five deterministic treasures around the Nairobi anchor for the local
prototype.

## Hunt UI (OMK.App)

All UI is code-built uGUI + TMP — no prefabs. `OMKTheme` centralizes the
palette (dark blue-black, #FF7A1A accent, white text), type scale and
shape builders (rings, diamonds, chips, buttons) including procedurally
generated sprites (circle, rounded box, chevron — no asset deps).

Every screen root carries `SafeAreaView` (OMK.UI), which anchors the
content rect to `Screen.safeArea` each frame — headers stay clear of the
punch-hole cutout and the gesture bar while the camera feed stays
full-bleed. The Android back gesture arrives as `KeyCode.Escape` and is
routed to `ScreenNavigator.HandleBack()` (`Input.backButtonLeavesApp =
false`): closes the open modal, pops the back stack, or quits at home.

`ScreenNavigator` (in OMKGameBootstrap) owns the flow: a back stack of
base screens plus modal overlays that float above them:

- Base: Splash (auto-advances) → MainMenu → WorldDiscovery (pooled
  sorted rows: distance, bearing, relative heading, state chip),
  HuntRadar (heading-up polar disc, sweep, pooled blips), CameraHunt,
  Inventory, Diagnostics.
- Modals: Reveal (fires on `ObjectRevealed` outside the camera screen),
  Success (fires on `RewardGranted`, count-up points animation).

Voice and flavor: `OMKVoice` renders one ORACLE narrator line per screen
(state-aware); `HuntObject.Tier`/`Lore` carry per-treasure fiction shown
in Reveal, Success and Inventory rows. `UIEntrance` gives every screen
a fade+slide entrance; rotating `TickRing`
marks, breathing radar blips, a camera scanline and HUD corner brackets
(`OMKTheme.HudFrame`) add motion at near-zero cost.

MainMenu navigation is `MenuCarousel` — a vertical scroll wheel of glass
cards (`OMKTheme.Glass` gradient + `Frame` border sprites) on a fake
cylinder: neighbours scale down, tilt around X and fade; the focused
card pulses with an accent frame and glow. Drag to spin with snap +
fling, tap a side card to focus it, tap the focused card to navigate.
`RectMask2D` clips the wheel; bg-tinted `Fade` sprites dissolve the
edges and accent rails mark the focus slot. The nearest signal is a
`SignalTicker` marquee crawl (accent chip + two-copy seamless loop +
flash on change); tapping it tracks that object.

`FieldGuideScreen` is the practice directory: "how to hunt" steps plus
four deployable relics — `IHuntService.DeployObject` projects a
`HuntObject` at bearing/distance from the live position into the
running session, and rows flip to a live DEPLOYED state with distance +
tap-to-track. `PartyScreen` splits channels: LOCAL MESH (same-WiFi
sweep → simulated hunters) and CLOUD RELAY (coming soon, backend-era).
`OMKSound`'s ambient loop is a 12.5 s/96 BPM bed — pad + kick/shaker/
rim + sub-bass swell, synthesized at boot.

Connectivity: `ScreenNavigator.TrackedObjectId` is the cross-screen
target — tapping a Discovery row or the MainMenu "NEAREST SIGNAL" card
tracks that object; CameraHunt's `PickTarget` prefers it over nearest,
clearing it when collected. `PartyScreen` simulates squad presence
(3 hunters, live ping jitter, drift, activity feed) — the UI + data
shape a real presence service fills later.

Feed enhancement: `CameraFeedEnhancer` applies the
`OMK/CameraFeedEnhance` material to the feed RawImage — exposure lift,
contrast, saturation, warm tint, vignette, grain, scanlines. A 16×16
luminance probe (one blit + readback per ~0.8 s) auto-boosts dark
feeds up to ×2.4; `ICameraService.EnhancementBoost` drives the
CameraHunt VISION chip.

Juice: `OMKSound` synthesizes all audio at boot (click, nav, reveal,
collect, claim tick, ambient 12 s pad loop — zero clip assets) on a
DDOL host; `OMKSound.Buzz()` wraps `Handheld.Vibrate` on device.
`UIConfettiBurst` fires on collection; `OracleWisp` is the floating
companion on CameraHunt (orbit satellites, drift, state barks via
`OMKVoice.Bark`).

CameraHunt overlays the live feed (camera-feed RawImage sits first on
the canvas, screens draw above): reticle, treasure sigil within a
forward cone, compass edge-arrow for off-screen targets, a sliding
cardinal compass tape, distance, GPS accuracy chip, claim progress
ring and the Collect button (enabled only in discovery radius with
acceptable accuracy). All overlays are screen-space — nothing is
falsely presented as world-anchored 3D. `UIObjectPool` pools
rows/blips; lists refresh at 4 Hz.

## Configuration

All tuning lives in `Assets/OMK/Resources/OMKConfiguration.asset`
(`OMKConfiguration` ScriptableObject). Services read `context.Config`;
nothing reads `PlayerPrefs`, env vars, or hardcodes thresholds outside
the asset. `OMKConfiguration.Load()` falls back to in-code defaults so
the runtime survives a missing asset (tests, corrupted builds).

## Logging

`OMKLog` is the only logging path: `[OMK][<tag>][<level>] message`,
filtered by `OMKConfiguration.minLogLevel`. Services use their
`ServiceName` as the tag. `Debug.Log*` is never called directly outside
`OMKLog`.

## Dependency rules

1. Everything depends on `OMK.Core`; `OMK.Core` depends on nothing.
2. Module assemblies reference only what they consume (e.g. `OMK.Hunt`
   → `OMK.Core`, `OMK.Spatial`, `OMK.Networking`, `OMK.Storage` — it reads
   position only through `ISpatialProvider`, never GPS/camera APIs).
3. Interfaces and DTOs live in the same assembly as their service.
4. No scene objects except the bootstrap; all runtime objects are
   created and owned by services (camera, canvas, event system).
5. No third-party packages, no coroutine hosts in the service layer,
   no `FindObjectOfType` outside the composition root's needs.

## Error posture

- Sensor unavailability degrades, never crashes: GPS `Disabled`/`Failed`
  states, compass `IsAvailable == false`, offline networking — all are
  first-class enum states surfaced to gameplay and UI.
- `HuntService` tolerates a missing `ISpatialProvider` (logs a warning,
  proximity evaluation idles) so partial boots stay debuggable.

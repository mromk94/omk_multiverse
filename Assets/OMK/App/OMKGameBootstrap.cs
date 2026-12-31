using System.Collections.Generic;
using OMK.App.Story;
using OMK.Camera;
using OMK.Compass;
using OMK.Core;
using OMK.GPS;
using OMK.Gyroscope;
using OMK.Hunt;
using OMK.Networking;
using OMK.Perception;
using OMK.Performance;
using OMK.Rendering;
using OMK.Spatial;
using OMK.Storage;
using OMK.UI;
using UnityEngine;

namespace OMK.App
{
    /// <summary>
    /// Application entry point. The single scene object in Bootstrap.unity:
    /// composes the service graph, runs OMKRuntime.Initialize once, builds
    /// the full hunt UI (splash → menu → discovery/radar/camera/inventory/
    /// diagnostics + reveal/success modals) through a ScreenNavigator,
    /// pumps Tick from Update, forwards app pause/resume to camera + hunt,
    /// and shuts the runtime down when the scene object is destroyed.
    /// </summary>
    public sealed class OMKGameBootstrap : MonoBehaviour
    {
        static OMKRuntime _runtime;

        /// <summary>Live service registry — lets editor tooling reach running services.</summary>
        public static OMKServiceRegistry Services => _runtime?.Services;

        /// <summary>Live screen navigator — lets editor tooling drive the UI flow.</summary>
        public static ScreenNavigator Navigator { get; private set; }

        readonly HashSet<string> _revealed = new HashSet<string>();
        ScreenNavigator _navigator;
        TreasureDiscoveryScreen _reveal;
        CollectionSuccessScreen _success;
        bool _ownsRuntime;

        void Awake()
        {
            if (_runtime != null)
            {
                OMKLog.Warning("Bootstrap", $"Second OMKGameBootstrap detected (id {GetInstanceID()}) — destroying duplicate");
                Destroy(gameObject);
                return;
            }

            DontDestroyOnLoad(gameObject);

#if UNITY_ANDROID && !UNITY_EDITOR
            // Keep Android back events inside the app — Update routes them
            // through the navigator; quitting happens from HandleBack == false.
            Input.backButtonLeavesApp = false;
#endif
            _runtime = Compose(OMKConfiguration.Load());
            _ownsRuntime = true;
            _runtime.Initialize();
            DevicePermissions.Request(this);

            if (_runtime.Services.TryGet(out IUIService ui))
            {
                _runtime.Services.TryGet(out IHuntService hunt);
                _runtime.Services.TryGet(out ISpatialProvider spatial);
                _runtime.Services.TryGet(out ICameraService cam);
                _runtime.Services.TryGet(out IQuestService quests);

                OMKSound.Initialize();
                OMKSound.StartAmbient();

                _navigator = new ScreenNavigator(ui, MainMenuScreen.ScreenId);
                Navigator = _navigator;
                _navigator.ScreenChanged += id => OMKSound.Play(OMKSound.Sfx.NavForward, 0.5f);

                _navigator.Register(new SplashScreen(ui, _navigator));
                _navigator.Register(new MainMenuScreen(ui, _navigator, hunt));
                _navigator.Register(new WorldDiscoveryScreen(ui, _navigator, hunt));
                _navigator.Register(new HuntRadarScreen(ui, _navigator, hunt, spatial));
                _runtime.Services.TryGet(out OMK.GPS.IGpsService gps);
                _navigator.Register(new CameraHuntScreen(ui, _navigator, hunt, spatial, cam, _runtime.Config, gps));
                _navigator.Register(new InventoryScreen(ui, _navigator, hunt));
                _navigator.Register(new DeviceDiagnosticsScreen(ui, _runtime.Services, _runtime.Config, _navigator));
                _navigator.Register(new PartyScreen(ui, _navigator, hunt, spatial));
                _navigator.Register(new FieldGuideScreen(ui, _navigator, hunt, spatial));
                _navigator.Register(new SettingsScreen(ui, _navigator));
                _navigator.Register(new LegacyScreen(ui, _navigator, quests));
                _navigator.Register(new LegacyDetailScreen(ui, _navigator, quests));
                PlayerProfile.ApplyBrightness();
                _reveal = new TreasureDiscoveryScreen(ui, _navigator);
                _navigator.Register(_reveal);
                _success = new CollectionSuccessScreen(ui, _navigator);
                _navigator.Register(_success);

                if (hunt != null)
                {
                    hunt.StateChanged += OnHuntStateChanged;
                    hunt.ObjectRevealed += OnObjectRevealed;
                    hunt.RewardGranted += OnRewardGranted;
                }

                _navigator.GoTo(SplashScreen.ScreenId);
            }
        }

        void Update()
        {
            // Mid-play domain reload deserializes this object: _ownsRuntime
            // survives (serialized) but _runtime/_navigator (statics + plain
            // refs) die and Awake never re-runs — a zombie. Warn once so the
            // stall is diagnosable; exit + re-enter Play to recover.
            if (_ownsRuntime && _runtime == null)
            {
                _ownsRuntime = false;
                OMKLog.Warning("Bootstrap", "Domain reloaded mid-play — runtime lost. Restart Play mode.");
                return;
            }
            if (_runtime == null)
                return;

            // Android back gesture/button arrives as Escape.
            if (Input.GetKeyDown(KeyCode.Escape) && _navigator != null)
            {
                if (_navigator.HandleBack())
                    OMKSound.Play(OMKSound.Sfx.NavBack, 0.5f);
                else
                    Application.Quit();
            }

            _runtime.Tick(Time.deltaTime);
            _navigator?.Tick(Time.deltaTime);
        }

        void OnApplicationPause(bool paused)
        {
            if (_runtime == null || !_runtime.IsInitialized)
                return;

            if (_runtime.Services.TryGet(out ICameraService camera))
                camera.OnApplicationPause(paused);

            if (paused && _runtime.Services.TryGet(out IHuntService hunt) && hunt.State == HuntState.Active)
                hunt.PauseHunt();
        }

        void OnDestroy()
        {
            OMKLog.Warning("Bootstrap", $"OnDestroy (id {GetInstanceID()}, owns={_ownsRuntime})");
            if (Navigator == _navigator)
                Navigator = null;
            _navigator = null;
            _reveal = null;
            _success = null;
            // Only the instance that composed the runtime may tear it down —
            // a duplicate's OnDestroy must not nuke the shared statics.
            if (_ownsRuntime && _runtime != null)
            {
                _runtime.Shutdown();
                _runtime = null;
            }
            _ownsRuntime = false;
        }

        // ── Hunt event → UI ─────────────────────────────────────────

        void OnHuntStateChanged(HuntState state)
        {
            // New session — reveal modals may be presented again.
            if (state == HuntState.Active)
                _revealed.Clear();
        }

        void OnObjectRevealed(HuntObject obj)
        {
            if (_navigator == null || obj == null)
                return;
            // On the camera screen the sigil is already the reveal feedback.
            if (_navigator.Current == CameraHuntScreen.ScreenId || _navigator.IsModalOpen(TreasureDiscoveryScreen.ScreenId))
                return;
            if (!_revealed.Add(obj.Id))
                return;

            // Best-effort view for the distance line.
            var view = new HuntObjectView(obj, DiscoveryState.Discoverable,
                double.NaN, double.NaN, 0f, false, 0f);
            if (_runtime.Services.TryGet(out IHuntService hunt) && hunt.Views != null)
            {
                IReadOnlyList<HuntObjectView> views = hunt.Views;
                for (int i = 0; i < views.Count; i++)
                {
                    if (views[i].Object == obj)
                    {
                        view = views[i];
                        break;
                    }
                }
            }

            _reveal.Present(view);
            _navigator.ShowModal(TreasureDiscoveryScreen.ScreenId);
            OMKSound.Play(OMKSound.Sfx.Reveal, 0.8f);
            OMKSound.Buzz();
        }

        void OnRewardGranted(RewardGrant grant)
        {
            if (_navigator == null || grant == null)
                return;
            HuntObject obj = null;
            if (_runtime.Services.TryGet(out IHuntService hunt) && hunt.Objects != null)
            {
                for (int i = 0; i < hunt.Objects.Count; i++)
                {
                    if (hunt.Objects[i].Id == grant.objectId)
                    {
                        obj = hunt.Objects[i];
                        break;
                    }
                }
            }
            _success.Present(grant, obj);
            _navigator.ShowModal(CollectionSuccessScreen.ScreenId);
            OMKSound.Play(OMKSound.Sfx.Collect, 0.9f);
            OMKSound.Buzz();
        }

        static OMKRuntime Compose(OMKConfiguration config)
        {
            var runtime = new OMKRuntime(config);
            runtime.RegisterService<IRenderingService>(new RenderingService());
            runtime.RegisterService<IPerformanceService>(new PerformanceService());
            runtime.RegisterService<IStorageService>(new JsonFileStorageService());
            runtime.RegisterService<INetworkingService>(new NetworkingService());
            runtime.RegisterService<IGpsService>(new GpsService());
            runtime.RegisterService<ICompassService>(new CompassService());
            runtime.RegisterService<IGyroscopeService>(new GyroscopeService());
            runtime.RegisterService<ISpatialService>(new SpatialService());
            runtime.RegisterService<ICameraService>(new CameraService());
            runtime.RegisterService<IUIService>(new UIService());
            runtime.RegisterService<Orientation.IOrientationService>(new Orientation.DeviceOrientationProvider());
            runtime.RegisterService<ISpatialProvider>(new CameraGpsProvider());
            runtime.RegisterService<IHuntService>(new HuntService());
            runtime.RegisterService<IQuestService>(new QuestService());
            return runtime;
        }
    }
}

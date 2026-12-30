using System;
using OMK.Core;
using OMK.UI;
using UnityEngine;

namespace OMK.Camera
{
    /// <summary>
    /// Camera lifecycle owner. Two responsibilities:
    ///
    /// 1. Scene camera — reuses Camera.main when the scene provides one,
    ///    otherwise creates a camera tuned for the hunt overlay (solid-color
    ///    clear, portrait, short far-plane for the low-end budget).
    ///
    /// 2. Device feed — drives the perception pipeline through three owned
    ///    components: <see cref="CameraPermissionManager"/> (runtime CAMERA
    ///    permission), <see cref="CameraLifecycleManager"/> (WebCamTexture
    ///    selection, async startup, suspend/resume, release) and
    ///    <see cref="CameraBackgroundRenderer"/> (portrait orientation,
    ///    mirroring and cover-fit onto the UI canvas).
    ///
    /// The feed runs only in camera mode: <see cref="StartCameraFeed"/>/
    /// <see cref="StopCameraFeed"/> are the mode boundary. Interruptions
    /// suspend and auto-resume without dropping state.
    /// </summary>
    public sealed class CameraService : ICameraService
    {
        const float NearClip = 0.1f;
        const float FarClip = 200f;
        const float FieldOfView = 60f;

        readonly CameraPermissionManager _permissions = new CameraPermissionManager();
        readonly CameraLifecycleManager _lifecycle = new CameraLifecycleManager();
        readonly CameraBackgroundRenderer _feedView = new CameraBackgroundRenderer();

        UnityEngine.Camera _camera;
        bool _ownsCamera;
        OMKConfiguration _config;
        OMKServiceContext _context;
        Canvas _uiCanvas;
        DeviceCameraState _feedState = DeviceCameraState.Off;
        bool _feedRequested;
        bool _resumeAfterPause;
        float _retryElapsed;
        int _retryCount;

        public string ServiceName => "Camera";
        public int InitPriority => 60;

        public UnityEngine.Camera Main => _camera;
        public Vector3 Position => _camera != null ? _camera.transform.position : Vector3.zero;

        public DeviceCameraState FeedState => _feedState;
        public bool IsFeedRunning => _feedState == DeviceCameraState.Running;
        public Texture FeedTexture => IsFeedRunning ? _lifecycle.Texture : null;

        public float EnhancementBoost => _feedView.EnhancementBoost;
        public float EnhancementIntensity
        {
            get => _feedView.EnhancementIntensity;
            set => _feedView.EnhancementIntensity = value;
        }
        public string ActiveDeviceName => _lifecycle.DeviceName;
        public event Action<DeviceCameraState> FeedStateChanged;

        public void Initialize(OMKServiceContext context)
        {
            _context = context;
            _config = context.Config;
            _permissions.Initialize();

            _camera = UnityEngine.Camera.main;
            if (_camera == null)
            {
                var go = new GameObject("OMK Main Camera");
                go.tag = "MainCamera";
                _camera = go.AddComponent<UnityEngine.Camera>();
                go.transform.position = new Vector3(0f, 1.6f, 0f);
                _ownsCamera = true;
                OMKLog.Info(ServiceName, "No camera in scene — created OMK Main Camera");
            }
            // Scene-provided cameras may lack a listener — without one the
            // whole audio graph is silent (procedural SFX + ambient pad).
            if (_camera.GetComponent<AudioListener>() == null)
                _camera.gameObject.AddComponent<AudioListener>();

            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            // OMK3D objects render only into the World3DLayer's RT —
            // never into the main camera (behind menus the feed may not
            // cover the screen).
            _camera.cullingMask &= ~(1 << 6);
            _camera.nearClipPlane = NearClip;
            _camera.farClipPlane = FarClip;
            _camera.fieldOfView = FieldOfView;
            OMKLog.Info(ServiceName, "Main camera ready (" + _camera.name + ")");

            if (_config.cameraAutoStart)
                StartCameraFeed();
        }

        public void Tick(float deltaTime)
        {
            _permissions.Tick();
            _lifecycle.Tick(deltaTime);

            switch (_feedState)
            {
                case DeviceCameraState.RequestingPermission:
                    if (_permissions.IsGranted)
                        BeginStart();
                    else if (_permissions.State == CameraPermissionState.Denied)
                    {
                        SetFeedState(DeviceCameraState.PermissionDenied);
                        OMKLog.Warning(ServiceName, "Camera permission denied — feed unavailable until re-requested");
                    }
                    break;

                case DeviceCameraState.Starting:
                    if (_lifecycle.Phase == CameraFeedPhase.Running)
                    {
                        AttachFeedView();
                        SetFeedState(DeviceCameraState.Running);
                    }
                    else if (_lifecycle.Phase == CameraFeedPhase.Failed)
                    {
                        SetFeedState(_lifecycle.Failure == CameraFeedFailure.NoDevice
                            ? DeviceCameraState.NoDevice
                            : DeviceCameraState.Error);
                    }
                    break;

                case DeviceCameraState.Running:
                    if (_lifecycle.Phase != CameraFeedPhase.Running)
                    {
                        // Unexpected driver stop — recover by restarting.
                        OMKLog.Warning(ServiceName, "Feed stopped unexpectedly — restarting");
                        _feedView.Detach();
                        BeginStart();
                        break;
                    }
                    _feedView.Refresh(_lifecycle.Texture, deltaTime);
                    break;

                case DeviceCameraState.PermissionDenied:
                    // Grant can arrive after the denial — settings toggle or
                    // a re-request resolving. Pick the feed back up.
                    if (_feedRequested && _permissions.IsGranted)
                        BeginStart();
                    break;

                case DeviceCameraState.NoDevice:
                case DeviceCameraState.Error:
                    // devices[] is empty until CAMERA is granted on Android,
                    // and can lag a beat behind the grant — retry briefly.
                    if (_feedRequested && _permissions.IsGranted && _retryCount < 5)
                    {
                        _retryElapsed += deltaTime;
                        if (_retryElapsed >= 2f)
                        {
                            _retryElapsed = 0f;
                            _retryCount++;
                            BeginStart();
                        }
                    }
                    break;

                case DeviceCameraState.Interrupted:
                    // Resume is driven by OnApplicationPause(false).
                    break;
            }
        }

        public void StartCameraFeed()
        {
            _feedRequested = true;
            _retryElapsed = 0f;
            _retryCount = 0;
            if (_feedState == DeviceCameraState.Running ||
                _feedState == DeviceCameraState.Starting ||
                _feedState == DeviceCameraState.RequestingPermission ||
                _feedState == DeviceCameraState.Interrupted)
                return;

            if (_permissions.IsGranted)
                BeginStart();
            else
            {
                _permissions.Request();
                SetFeedState(DeviceCameraState.RequestingPermission);
            }
        }

        public void StopCameraFeed()
        {
            _feedRequested = false;
            _resumeAfterPause = false;
            _lifecycle.Stop();
            _feedView.Detach();
            if (_feedState != DeviceCameraState.Off)
                SetFeedState(DeviceCameraState.Off);
            OMKLog.Info(ServiceName, "Camera mode exited — feed stopped");
        }

        public void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (_feedState == DeviceCameraState.Running || _feedState == DeviceCameraState.Starting)
                {
                    _resumeAfterPause = true;
                    _lifecycle.Suspend();
                    _feedView.Detach();
                    SetFeedState(DeviceCameraState.Interrupted);
                    OMKLog.Debug(ServiceName, "Feed suspended for app pause");
                }
                return;
            }

            if (_resumeAfterPause)
            {
                _resumeAfterPause = false;
                if (_feedRequested)
                {
                    OMKLog.Debug(ServiceName, "Resuming feed after pause");
                    BeginStart();
                }
                else
                {
                    SetFeedState(DeviceCameraState.Off);
                }
            }
        }

        public void SetPosition(Vector3 position)
        {
            if (_camera != null)
                _camera.transform.position = position;
        }

        public void LookAt(Vector3 worldTarget)
        {
            if (_camera != null)
                _camera.transform.LookAt(worldTarget);
        }

        public void Shutdown()
        {
            _feedRequested = false;
            _lifecycle.Stop();
            _feedView.Release();
            if (_ownsCamera && _camera != null)
                UnityEngine.Object.Destroy(_camera.gameObject);
            _camera = null;
        }

        void BeginStart()
        {
            _lifecycle.Start(_config);
            if (_lifecycle.Phase == CameraFeedPhase.Failed)
                SetFeedState(_lifecycle.Failure == CameraFeedFailure.NoDevice
                    ? DeviceCameraState.NoDevice
                    : DeviceCameraState.Error);
            else
                SetFeedState(DeviceCameraState.Starting);
        }

        void AttachFeedView()
        {
            if (_uiCanvas == null &&
                _context.Services.TryGet(out IUIService ui))
                _uiCanvas = ui.RootCanvas;

            if (_uiCanvas == null)
            {
                OMKLog.Warning(ServiceName, "UI canvas unavailable — feed runs headless");
                return;
            }
            _feedView.Attach(_uiCanvas, _lifecycle.Texture);
        }

        void SetFeedState(DeviceCameraState next)
        {
            if (_feedState == next)
                return;
            _feedState = next;
            FeedStateChanged?.Invoke(next);
        }
    }
}

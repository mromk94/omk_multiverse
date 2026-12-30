using OMK.Core;
using UnityEngine;

namespace OMK.Rendering
{
    /// <summary>
    /// Applies the Alpha 0.1 performance profile: vSync off (we cap manually),
    /// fixed target framerate from config, portrait orientation, and
    /// keep-screen-on while hunting. Re-applied whenever ApplyProfile is
    /// called (e.g. after performance grade changes).
    /// </summary>
    public sealed class RenderingService : IRenderingService
    {
        OMKConfiguration _config;

        public string ServiceName => "Rendering";
        public int InitPriority => 10;

        public int TargetFrameRate => _config != null ? _config.targetFrameRate : 30;

        public void Initialize(OMKServiceContext context)
        {
            _config = context.Config;
            ApplyProfile();
        }

        public void ApplyProfile()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFrameRate;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            OMKLog.Info(ServiceName, "Profile applied — " + TargetFrameRate + " fps, portrait, screen awake");
        }

        public void Shutdown() { }
    }
}

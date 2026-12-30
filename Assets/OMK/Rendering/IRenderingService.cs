using OMK.Core;

namespace OMK.Rendering
{
    /// <summary>
    /// Applies and enforces the rendering/quality profile for the current
    /// device tier. Single owner of framerate target, vSync, orientation and
    /// screen-timeout policy.
    /// </summary>
    public interface IRenderingService : IOMKService
    {
        int TargetFrameRate { get; }
        void ApplyProfile();
    }
}

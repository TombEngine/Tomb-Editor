#nullable enable

using System.Windows.Threading;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.WPF.Controls.Rendering;

namespace TombEditor.Commands.Navigation;

/// <summary>Gives the device that the 3D view and the previews of the calling UI thread share (<see cref="ViewportDevice"/>).</summary>
public sealed class ViewportGraphicsDeviceSource : IGraphicsDeviceSource
{
    /// <inheritdoc />
    public IRhiDevice Get()
        => ViewportDevice.Get(Dispatcher.CurrentDispatcher);
}

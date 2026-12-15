#nullable enable

using TombLib.Graphics;
using WadTool.Controls;

namespace WadTool.Services;

/// <summary>Makes the 3D preview panel of the main window, which needs the rendering device of the machine.</summary>
public interface IPreviewPanelFactory
{
    /// <summary>Makes the panel, ready to draw.</summary>
    /// <param name="configuration">The configuration that the panel reads.</param>
    /// <returns>The panel.</returns>
    PanelRenderingMainPreview Create(Configuration configuration);
}

/// <summary>Makes the preview panel over the shared rendering device.</summary>
public sealed class PreviewPanelFactory : IPreviewPanelFactory
{
    /// <inheritdoc />
    public PanelRenderingMainPreview Create(Configuration configuration)
    {
        // The device is initialized before the native WPF viewport draws its first frame.
        var panel = new PanelRenderingMainPreview { Configuration = configuration };

        panel.InitializeRendering(DeviceManager.DefaultDeviceManager.Device, configuration.RenderingItem_Antialias);

        return panel;
    }
}

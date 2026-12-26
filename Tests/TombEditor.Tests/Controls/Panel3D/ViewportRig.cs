using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using TombEditor.Navigation;
using TombEditor.Sessions;
using TombEditor.Tests.Surfaces;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Services;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

/// <summary>Makes the 3D view with the services of a rig, as the main window does.</summary>
internal static class ViewportRig
{
    /// <summary>Makes a view.</summary>
    /// <param name="rig">The rig.</param>
    /// <param name="editObject">Opens the window of an object, or <see langword="null"/> for nothing.</param>
    /// <returns>The view, which the test ends.</returns>
    public static LevelPanel CreatePanel(SurfaceRig rig, Action<ObjectInstance, IWindowOwner>? editObject = null)
        => new(
            rig.Provider.GetRequiredService<ILevelSessionHost>(),
            rig.Provider.GetRequiredService<IViewportService>(),
            rig.Provider.GetRequiredService<ISectorColoring>(),
            rig.Provider.GetRequiredService<CameraRequests>(),
            rig.Provider.GetRequiredService<ViewReader>(),
            editObject ?? (static (_, _) => { }));

    /// <summary>Shows a view in a window beside the screen.</summary>
    /// <param name="panel">The view.</param>
    /// <param name="size">The width and the height of the window.</param>
    /// <returns>What closes the window.</returns>
    public static IDisposable Show(LevelPanel panel, double size = 640.0)
    {
        var window = new Window { Content = panel, Width = size, Height = size, Left = -10000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None };

        window.Show();

        return new Shown(window);
    }

    private sealed class Shown(Window window) : IDisposable
    {
        public void Dispose()
            => window.Close();
    }
}

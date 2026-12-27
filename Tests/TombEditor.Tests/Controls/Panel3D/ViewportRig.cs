using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using TombEditor.Commands;
using TombEditor.Features.DockableViews;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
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
    public static LevelPanel CreatePanel(SurfaceRig rig, Action<ObjectInstance, IWindowOwner?>? editObject = null)
        => TestPanels.Of(rig.Workspace, new Windows(rig.Provider.GetRequiredService<ILevelSessionHost>(), editObject)).CreateViewport();

    /// <summary>
    /// Shows a view in a window beside the screen. How far a drag moves the camera depends on the size of the view, so the view has the same size in pixels on every machine: the window has no frame, whose
    /// width differs from system to system, and the scale of the screen is taken out.
    /// </summary>
    /// <param name="panel">The view.</param>
    /// <param name="size">The width and the height of the view, in pixels.</param>
    /// <returns>What closes the window.</returns>
    public static IDisposable Show(LevelPanel panel, int size = 634)
    {
        var window = new Window { Content = panel, Width = size, Height = size, Left = -10000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize };

        window.Show();

        DpiScale scale = VisualTreeHelper.GetDpi(window);

        (window.Width, window.Height) = (size / scale.DpiScaleX, size / scale.DpiScaleY);
        window.UpdateLayout();
        Assert.AreEqual(new System.Drawing.Size(size, size), panel.ClientSize, "The size of the view.");

        return new Shown(window);
    }

    // The windows would wait for the user, so none opens.
    private sealed class Windows(ILevelSessionHost sessions, Action<ObjectInstance, IWindowOwner?>? editObject) : IPanelActions
    {
        public ICommand GetCommand(string name)
            => HostedCommands.GetCommand(name, sessions);

        public void EditObject(ObjectInstance instance, IWindowOwner? owner)
            => editObject?.Invoke(instance, owner);

        public void EditTextureSounds(LevelTexture texture, IWindowOwner? owner)
        { }

        public void EditBumpMaps(LevelTexture texture, IWindowOwner? owner)
        { }
    }

    private sealed class Shown(Window window) : IDisposable
    {
        public void Dispose()
            => window.Close();
    }
}

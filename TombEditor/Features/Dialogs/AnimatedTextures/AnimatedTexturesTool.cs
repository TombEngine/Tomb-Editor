#nullable enable

using System;
using TombEditor.Composition;
using TombEditor.Controls;
using TombLib.WPF;
using TombLib.WPF.Features.AnimatedTextures;

namespace TombEditor.Features.Dialogs.AnimatedTextures;

/// <summary>Opens the window of the animated texture sets of the open level, which stays open beside the main window.</summary>
/// <param name="windows">Makes and shows the window.</param>
/// <param name="mapSource">What the texture map of the window reads.</param>
internal sealed class AnimatedTexturesTool(ToolWindows windows, TextureMapSource mapSource)
{
    /// <summary>Opens the window, or brings it to the front.</summary>
    public void Open()
    {
        TombEditorAnimatedTexturesContext? context = null;
        System.Windows.Window? mainWindow = System.Windows.Application.Current?.MainWindow;

        // The window can stay open while the level is saved or replaced or the editor closes, which a user starts in the main window. The main window is also activated in the
        // middle of the close of the window, before Cancel has put the old sets back, so the look at the sets waits for the end of that.
        void RecordChanges(object? sender, EventArgs e) => mainWindow?.Dispatcher.BeginInvoke(() => context?.RecordChanges());

        windows.ShowOrActivate(
            () =>
            {
                context = windows.Create<TombEditorAnimatedTexturesContext>(AppLocalization.Instance["TombLib.AnimatedTextures.Title"]);

                if (mainWindow is not null)
                    mainWindow.Activated += RecordChanges;

                var map = new WpfAnimatedTextureMapView();

                map.Attach(mapSource);

                return new AnimatedTexturesWindowViewModel(context, map);
            },
            mainWindow,
            // The window is modeless; the context listens to the messages of the services and must be released on close.
            closed: () =>
            {
                if (mainWindow is not null)
                    mainWindow.Activated -= RecordChanges;

                context?.RecordChanges();
                context?.Dispose();
            });
    }
}

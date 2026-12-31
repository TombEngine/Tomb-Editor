#nullable enable

using Nickelony.Toolkit.Windowing;
using System;
using System.Windows;
using TombLib.Wad;

namespace WadTool.Services;

/// <summary>Lets a dialog show how the selected object would look, in the 3D view of the main window. The wad and everything else of the program stay as they are.</summary>
public interface IObjectPreview
{
    /// <summary>Shows another state of the selected object and leaves the camera where it is.</summary>
    /// <param name="create">
    /// Makes the state, or gives <see langword="null"/> to keep the picture. It runs once the waiting input is handled, and only the newest one does, so fast changes do not queue up. After
    /// <see cref="End"/> it no longer runs.
    /// </param>
    void Show(Func<IWadObject?> create);

    /// <summary>
    /// Lets the user turn, move and zoom the camera of the view with the mouse while a modal dialog blocks the window of the view, until <see cref="End"/>. The dialog stays in front and keeps the
    /// keyboard, and nothing else of the program can be reached.
    /// </summary>
    /// <param name="dialog">The window of the dialog, which is on the screen.</param>
    void AllowCamera(Window dialog);

    /// <summary>Shows the object of the wad again, whatever it is now, and leaves the camera where it is.</summary>
    void End();

    /// <summary>Gets where the 3D view is, which a dialog should not cover.</summary>
    /// <returns>The bounds in pixels of the virtual desktop, or <see langword="null"/> when the view is not on the screen.</returns>
    WindowBounds? GetScreenBounds();
}

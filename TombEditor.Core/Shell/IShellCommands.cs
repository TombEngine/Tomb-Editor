using TombLib.Utils;

namespace TombEditor.Shell;

/// <summary>
/// The requests that the editor makes to its main window: one way, carried out by the window at once. The main window implements them and attaches itself to
/// <see cref="ShellCommands"/>, which the rest of the editor calls; while no window is attached (before it opens, or in a test), a request does nothing.
/// </summary>
/// <remarks>The requests are made on the UI thread.</remarks>
public interface IShellCommands
{
    /// <summary>Closes the main window, which ends the editor after it asked about unsaved changes.</summary>
    /// <returns><see langword="false"/> when the user kept the editor open, or when it has no window.</returns>
    bool Quit();

    /// <summary>Shows a tool window that is hidden, or hides one that is shown.</summary>
    /// <param name="name">The logical name of the tool window, such as <c>TexturePanel</c>.</param>
    void ToggleToolWindow(string name);

    /// <summary>Arranges the panels as a saved layout.</summary>
    /// <param name="layoutIndex">The index of the saved layout, or <c>-1</c> for the default layout.</param>
    void SwitchLayout(int layoutIndex);

    /// <summary>Brings a panel forward and gives the focus to its default control, such as its search box.</summary>
    /// <param name="containerName">The logical name of the panel, such as <c>ItemBrowser</c>.</param>
    void ActivateDefaultControl(string containerName);

    /// <summary>Opens the command palette.</summary>
    void ShowCommandPalette();

    /// <summary>Stops drawing the 3D view while its geometry is rebuilt, until <see cref="ResumeRendering"/>.</summary>
    void SuspendRendering();

    /// <summary>Draws the 3D view again after <see cref="SuspendRendering"/>.</summary>
    void ResumeRendering();

    /// <summary>Shows a texture area in the texture panel, scrolled to it and selected, and brings the panel forward.</summary>
    /// <param name="texture">The texture area; an area of no level texture changes nothing.</param>
    void ShowTexture(TextureArea texture);

    /// <summary>
    /// Gives the palette panel and the level the default colors, unless the panel takes its colors from the texture.
    /// </summary>
    void ResetPalette();
}

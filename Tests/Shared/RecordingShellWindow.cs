using System.Collections.Generic;
using TombEditor.Shell;
using TombLib.Utils;

namespace TestSupport;

/// <summary>
/// A main window that the shell requests of the editor reach in tests: it records each request as a short line.
/// </summary>
internal sealed class RecordingShellWindow : IShellCommands
{
    /// <summary>Gets the requests so far, in the order they arrived, such as <c>quit</c> or <c>layout 2</c>.</summary>
    public List<string> Requests { get; } = [];

    /// <summary>Gets or sets whether the user lets the window close.</summary>
    public bool ClosesOnQuit { get; set; } = true;

    /// <inheritdoc/>
    public bool Quit()
    {
        Requests.Add("quit");

        return ClosesOnQuit;
    }

    /// <inheritdoc/>
    public void ToggleToolWindow(string name)
        => Requests.Add("tool window " + name);

    /// <inheritdoc/>
    public void SwitchLayout(int layoutIndex)
        => Requests.Add("layout " + layoutIndex);

    /// <inheritdoc/>
    public void ActivateDefaultControl(string containerName)
        => Requests.Add("default control " + containerName);

    /// <inheritdoc/>
    public void ShowCommandPalette()
        => Requests.Add("palette");

    /// <inheritdoc/>
    public void SuspendRendering()
        => Requests.Add("suspend");

    /// <inheritdoc/>
    public void ResumeRendering()
        => Requests.Add("resume");

    /// <inheritdoc/>
    public void ShowTexture(TextureArea texture)
        => Requests.Add("texture");

    /// <inheritdoc/>
    public void ResetPalette()
        => Requests.Add("reset palette");
}

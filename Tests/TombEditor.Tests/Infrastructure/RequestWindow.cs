using TombEditor.Shell;
using TombLib.Utils;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// A main window that reports the requests that reach it by the names that the recorded files have for them. A tool window that is toggled and a layout that is switched to are announced to every view, so they
/// are recorded from there; a texture that is shown is not recorded.
/// </summary>
/// <param name="report">Takes the line of each request.</param>
/// <param name="window">The window that carries out the requests after they are reported, or <see langword="null"/> for none.</param>
internal sealed class RequestWindow(Action<string> report, IShellCommands? window = null) : IShellCommands
{
    /// <inheritdoc/>
    public bool Quit()
    {
        report("EditorQuitEvent");

        return window?.Quit() == true;
    }

    /// <inheritdoc/>
    public void ToggleToolWindow(string name)
        => window?.ToggleToolWindow(name);

    /// <inheritdoc/>
    public void SwitchLayout(int layoutIndex)
        => window?.SwitchLayout(layoutIndex);

    /// <inheritdoc/>
    public void ActivateDefaultControl(string containerName)
    {
        report("DefaultControlActivationEvent " + containerName);
        window?.ActivateDefaultControl(containerName);
    }

    /// <inheritdoc/>
    public void ShowCommandPalette()
    {
        report("CommandPaletteRequestedEvent");
        window?.ShowCommandPalette();
    }

    /// <inheritdoc/>
    public void SuspendRendering()
    {
        report("SuspendRenderingEvent");
        window?.SuspendRendering();
    }

    /// <inheritdoc/>
    public void ResumeRendering()
    {
        report("ResumeRenderingEvent");
        window?.ResumeRendering();
    }

    /// <inheritdoc/>
    public void ShowTexture(TextureArea texture)
        => window?.ShowTexture(texture);

    /// <inheritdoc/>
    public void ResetPalette()
    {
        report("ResetPaletteEvent");
        window?.ResetPalette();
    }
}

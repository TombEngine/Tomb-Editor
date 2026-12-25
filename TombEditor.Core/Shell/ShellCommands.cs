using System;
using TombLib.Utils;

namespace TombEditor.Shell;

/// <summary>
/// The shell requests of the program (one instance): they reach the main window that is attached, the last one to attach, and do nothing while none is.
/// </summary>
public sealed class ShellCommands : IShellCommands
{
    private readonly RequestTarget<IShellCommands> _window = new();

    /// <summary>Makes a main window the one that carries out the requests, in place of the one attached before.</summary>
    /// <param name="window">The window.</param>
    /// <returns>An attachment whose disposal detaches the window, unless another window attached since.</returns>
    public IDisposable Attach(IShellCommands window)
        => _window.Attach(window);

    /// <inheritdoc/>
    public void Quit()
        => _window.Current?.Quit();

    /// <inheritdoc/>
    public void ToggleToolWindow(string name)
        => _window.Current?.ToggleToolWindow(name);

    /// <inheritdoc/>
    public void SwitchLayout(int layoutIndex)
        => _window.Current?.SwitchLayout(layoutIndex);

    /// <inheritdoc/>
    public void ActivateDefaultControl(string containerName)
        => _window.Current?.ActivateDefaultControl(containerName);

    /// <inheritdoc/>
    public void ShowCommandPalette()
        => _window.Current?.ShowCommandPalette();

    /// <inheritdoc/>
    public void SuspendRendering()
        => _window.Current?.SuspendRendering();

    /// <inheritdoc/>
    public void ResumeRendering()
        => _window.Current?.ResumeRendering();

    /// <inheritdoc/>
    public void ShowTexture(TextureArea texture)
        => _window.Current?.ShowTexture(texture);

    /// <inheritdoc/>
    public void ResetPalette()
        => _window.Current?.ResetPalette();
}

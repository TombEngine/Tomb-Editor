using CommunityToolkit.Mvvm.Messaging;
using System;
using TombLib.Utils;

namespace TombEditor.Shell;

/// <summary>
/// The shell requests of the program (one instance): they reach the main window that is attached, the last one to attach, and do nothing while none is. Each request but the one for a
/// texture is also announced on the messenger before the window hears of it, with or without a window.
/// </summary>
/// <param name="messenger">The messenger of the program, on which the requests are announced.</param>
public sealed class ShellCommands(IMessenger messenger) : IShellCommands
{
    private readonly RequestTarget<IShellCommands> _window = new();

    /// <summary>Makes a main window the one that carries out the requests, in place of the one attached before.</summary>
    /// <param name="window">The window.</param>
    /// <returns>An attachment whose disposal detaches the window, unless another window attached since.</returns>
    public IDisposable Attach(IShellCommands window)
        => _window.Attach(window);

    /// <inheritdoc/>
    public bool Quit()
    {
        messenger.Send(new QuitRequestedMessage());

        return _window.Current?.Quit() == true;
    }

    /// <inheritdoc/>
    public void ToggleToolWindow(string name)
    {
        messenger.Send(new ToolWindowToggleRequestedMessage(name));
        _window.Current?.ToggleToolWindow(name);
    }

    /// <inheritdoc/>
    public void SwitchLayout(int layoutIndex)
    {
        messenger.Send(new LayoutSwitchRequestedMessage(layoutIndex));
        _window.Current?.SwitchLayout(layoutIndex);
    }

    /// <inheritdoc/>
    public void ActivateDefaultControl(string containerName)
    {
        messenger.Send(new DefaultControlRequestedMessage(containerName));
        _window.Current?.ActivateDefaultControl(containerName);
    }

    /// <inheritdoc/>
    public void ShowCommandPalette()
    {
        messenger.Send(new CommandPaletteRequestedMessage());
        _window.Current?.ShowCommandPalette();
    }

    /// <inheritdoc/>
    public void SuspendRendering()
    {
        messenger.Send(new RenderingSuspendedMessage());
        _window.Current?.SuspendRendering();
    }

    /// <inheritdoc/>
    public void ResumeRendering()
    {
        messenger.Send(new RenderingResumedMessage());
        _window.Current?.ResumeRendering();
    }

    /// <inheritdoc/>
    public void ShowTexture(TextureArea texture)
        => _window.Current?.ShowTexture(texture);

    /// <inheritdoc/>
    public void ResetPalette()
    {
        messenger.Send(new PaletteResetRequestedMessage());
        _window.Current?.ResetPalette();
    }
}

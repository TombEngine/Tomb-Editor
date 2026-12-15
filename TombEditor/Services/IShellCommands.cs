#nullable enable

namespace TombEditor.Services;

/// <summary>
/// The requests that a command makes to the main window: the shell raises an editor event and the window does the work.
/// </summary>
public interface IShellCommands
{
    /// <summary>Asks the window to close the editor.</summary>
    void Quit();

    /// <summary>Asks the window to take the focus.</summary>
    void Focus();

    /// <summary>Asks the window to show or hide a tool window.</summary>
    /// <param name="name">The logical name of the tool window, such as <c>TexturePanel</c>.</param>
    void ToggleToolWindow(string name);

    /// <summary>Asks the window to switch to a saved layout of its panels.</summary>
    /// <param name="layoutIndex">The index of the layout.</param>
    void SwitchLayout(int layoutIndex);

    /// <summary>Asks the window to give the focus to the default control of a panel.</summary>
    /// <param name="containerName">The logical name of the panel.</param>
    void ActivateDefaultControl(string containerName);
}

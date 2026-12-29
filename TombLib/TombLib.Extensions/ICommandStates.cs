namespace TombLib.Extensions;

/// <summary>
/// Lets the extension tell the program that its commands changed their state.
/// Only the program implements it, and a later version can add members.
/// </summary>
public interface ICommandStates
{
    /// <summary>
    /// Has the program ask <see cref="ExtensionCommand.Unavailable"/> and <see cref="ExtensionCommand.IsChecked"/> again, for the buttons of the toolbar. The program asks by itself after a
    /// command of the same extension ran, after a file was opened or changed for the first time, and after the options changed. It can be called on any thread.
    /// </summary>
    void Refresh();
}

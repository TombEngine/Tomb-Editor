using System;

namespace TombLib.Extensions;

/// <summary>
/// The place of the extension in the status bar of the program, for something that the user looks at now and then, such as the time of the last backup or the number of words of a script.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>Both methods can be called at any time and on any thread, also before the main window opens. When changes follow each other quickly, the bar shows only the last one.</para>
/// <para>
/// The item stands at the right side of the bar, and the texts of the program come first, except for the time of the last autosave: where there is no room, the items are behind one button with a
/// menu. The user can hide the item, which the extension does not see. It goes when the extension stops.
/// </para>
/// </remarks>
/// <example>
/// A backup that shows its last run, and starts one when the user clicks on it:
/// <code>
/// private void ShowBackup(string file)
///     =&gt; statusBar.Show(new StatusItem($"Last backup {DateTime.Now:t}") { ToolTip = file, Command = _backUp });
///
/// private void ShowFailure(string reason)
///     =&gt; statusBar.Show(new StatusItem("Backup failed") { State = StatusItemState.Error, ToolTip = reason, Command = _backUp });
/// </code>
/// </example>
public interface IExtensionStatusBar
{
    /// <summary>
    /// Shows the item, in place of the one that the extension showed before.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <exception cref="ArgumentException">The item has no text.</exception>
    void Show(StatusItem item);

    /// <summary>Takes the item out of the bar until the next <see cref="Show"/>.</summary>
    void Hide();
}

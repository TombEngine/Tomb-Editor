using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// The panels of the extension, for something that the user keeps open while the work goes on, such as notes, a list or a preview. In Tomb Editor the user docks them like those of the program; in WadTool and SoundTool
/// each is a window beside the main window. TombIDE has no panels, only windows (<see cref="IExtensionWindows"/>).
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// This library is experimental: it names types of WPF, and it changes or goes when the programs get another user interface.
/// </para>
/// <para>
/// In TombIDE the service is not there. So an extension that also runs in TombIDE names it as <c>IExtensionPanels? panels = null</c> in its constructor, gets <see langword="null"/> there and adds no panels, as
/// with every other service that a program does not have (<see cref="IExtension"/>).
/// </para>
/// <para>
/// The usual controls of WPF, such as <c>Button</c>, <c>TextBox</c>, <c>ListBox</c> or <c>DataGrid</c>, look like those of the program when they have no style of their own, and follow a change of the theme. For what the
/// extension draws itself, <see cref="ProgramResources"/> has the colors. Content that is written in code always works, and so does XAML of the extension itself. A library of controls lies in the folder of the
/// extension as every other library.
/// </para>
/// <para>
/// When the content throws an exception, the user is told the name of the extension, and the program goes on. Content that cannot be laid out or drawn, or that fails again and again, is replaced by a text with a button that
/// makes it anew. A panel and a window need an element of their own each: one that is shown elsewhere already is refused as a fault. An error in a native library or a recursion without end still ends the program.
/// </para>
/// <para>
/// While the keyboard focus is in a panel of Tomb Editor, the keys without Ctrl and Alt go to the panel, and so do those that select, copy, paste and delete, so the Delete key deletes nothing in the level. The other
/// keys of the editor with Ctrl or Alt work there too, except in a text box: it keeps many keys with Ctrl, among them Ctrl+S, Ctrl+O, Ctrl+Z and Ctrl+Y. In WadTool and SoundTool no key of the program works in a panel.
/// </para>
/// </remarks>
/// <example>
/// Notes and things to do of the open level, in a file beside it. They are saved with each change, because the text box does not hear that the user goes to a menu or opens another level. By then
/// <c>IOpenLevel.FileName</c> is that of the new level, so the panel remembers whose notes it shows. Notes of a level that was never saved are only in the panel, and are lost when another level is opened. Data that
/// belongs to the level, such as groups of its rooms, is better kept in the level file itself, with <c>IOwnLevelData</c>:
/// <code>
/// public sealed class LevelNotes(IExtensionPanels panels, IOpenLevel level) : IExtension
/// {
///     public void Register(IExtensionRegistration registration)
///         =&gt; panels.Add(new ExtensionPanel("notes", "Notes", CreateNotes));
///
///     private FrameworkElement CreateNotes(PanelPlace place)
///     {
///         var text = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
///         string? shown = null;
///
///         text.TextChanged += (_, _) =&gt; Save(shown, text.Text);
///         level.Opened += ShowNotes;
///         level.Saved += FollowName;
///         place.CancellationToken.Register(() =&gt; { level.Opened -= ShowNotes; level.Saved -= FollowName; });
///         ShowNotes();
///
///         return text;
///
///         Task ShowNotes(LevelNotice? notice = null)
///         {
///             // When the file cannot be read, the box stays empty and locked, so nothing replaces the notes in the file.
///             shown = null;
///             text.Clear();
///             text.IsEnabled = false;
///             text.Text = Load(level.FileName);
///             text.IsEnabled = true;
///             shown = level.FileName;
///
///             return Task.CompletedTask;
///         }
///
///         // The level has its first name now, or another one.
///         Task FollowName(LevelNotice notice)
///         {
///             if (text.IsEnabled &amp;&amp; level.FileName != shown)
///             {
///                 shown = level.FileName;
///                 Save(shown, text.Text);
///             }
///
///             return Task.CompletedTask;
///         }
///     }
///
///     private static string Load(string? level)
///         =&gt; level is not null &amp;&amp; File.Exists(GetFile(level)) ? File.ReadAllText(GetFile(level)) : string.Empty;
///
///     // A level without a name has no file for its notes yet, and one without notes needs none.
///     private static void Save(string? level, string notes)
///     {
///         if (level is not null &amp;&amp; (notes.Length &gt; 0 || File.Exists(GetFile(level))))
///             File.WriteAllText(GetFile(level), notes);
///     }
///
///     private static string GetFile(string level)
///         =&gt; Path.ChangeExtension(level, ".notes.txt");
/// }
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Panels)]
public interface IExtensionPanels
{
    /// <summary>
    /// Adds a panel. The extension calls it in <see cref="IExtension.Register"/>. The program adds an item to a menu, and a command that the user can give a key.
    /// </summary>
    /// <param name="panel">The panel.</param>
    /// <exception cref="ArgumentException">The name is not valid, the title is empty, the size is no positive number, or the extension has a panel of that name.</exception>
    /// <exception cref="InvalidOperationException">The extension has started already.</exception>
    void Add(ExtensionPanel panel);

    /// <summary>
    /// Shows a panel and brings it to the front. In Tomb Editor the user keeps the keyboard focus where it is. It can be called on any thread. The panel is shown
    /// in a turn of its own, also when the extension calls this on the UI thread: use <c>await</c>, because a wait that holds the UI thread never ends.
    /// </summary>
    /// <param name="name">The name of the panel.</param>
    /// <param name="cancellationToken">Gives up as long as the panel is not shown.</param>
    /// <returns>
    /// <see cref="OutcomeKind.Done"/>, also when it was shown before, or <see cref="OutcomeKind.Refused"/> with <see cref="RefusalKind.Busy"/> before <see cref="IProgram.Ready"/> and while the program waits with a window.
    /// </returns>
    /// <exception cref="ArgumentException">The extension has no panel of that name.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    Task<ShowOutcome> ShowAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hides a panel, whose content stays. It can be called on any thread, and hides the panel in a turn of its own, as <see cref="ShowAsync"/>.
    /// </summary>
    /// <param name="name">The name of the panel.</param>
    /// <param name="cancellationToken">Gives up as long as the panel is not hidden.</param>
    /// <returns><see cref="OutcomeKind.Done"/>, <see cref="OutcomeKind.Unchanged"/> when it was hidden before, or a refusal as in <see cref="ShowAsync"/>.</returns>
    /// <exception cref="ArgumentException">The extension has no panel of that name.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    Task<ShowOutcome> HideAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells whether a panel is shown now, also as a tab behind another one. It can be called on any thread.
    /// </summary>
    /// <param name="name">The name of the panel.</param>
    /// <returns><see langword="true"/> when it is shown.</returns>
    /// <exception cref="ArgumentException">The extension has no panel of that name.</exception>
    bool IsShown(string name);
}

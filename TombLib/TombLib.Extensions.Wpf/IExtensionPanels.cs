using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// The panels of the extension, for something that the user keeps open while the work goes on, such as notes, a list or a preview. In Tomb Editor the user docks them like those of the program; in WadTool and SoundTool
/// each is a window beside the main window.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// This library is experimental: it names types of WPF, and it changes or goes when the programs get another user interface.
/// </para>
/// <para>
/// The usual controls of WPF, such as <c>Button</c>, <c>TextBox</c>, <c>ListBox</c> or <c>DataGrid</c>, look like those of the program when they have no style of their own, and follow a change of the theme. For what the
/// extension draws itself, <see cref="ProgramResources"/> has the colors. Content that is written in code always works, and so does XAML of the extension itself. A library of controls lies in the folder of the
/// extension as every other library.
/// </para>
/// <para>
/// When the content throws an exception, the user is told the name of the extension, and the program goes on. Content that cannot be laid out or drawn, or that fails again and again, is replaced by a text with a button that
/// makes it anew. An error in a native library or a recursion without end still ends the program.
/// </para>
/// <para>
/// While the keyboard focus is in a panel, the keys that a text field uses go to the panel, so the Delete key deletes nothing in the level. The other keys of the program with Ctrl or Alt work there too.
/// </para>
/// </remarks>
/// <example>
/// Notes and things to do of the open level:
/// <code>
/// public sealed class LevelNotes(IExtensionPanels panels, IOpenLevel level, IExtensionFiles files) : IExtension
/// {
///     public void Register(IExtensionRegistration registration)
///         =&gt; panels.Add(new ExtensionPanel("notes", "Notes", CreateNotes) { Icon = "Icons/notes.png" });
///
///     private FrameworkElement CreateNotes(PanelPlace place)
///     {
///         var text = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
///         Func&lt;LevelNotice, Task&gt; opened = _ =&gt; { text.Text = Load(level.FileName); return Task.CompletedTask; };
///
///         level.Opened += opened;
///         place.CancellationToken.Register(() =&gt; level.Opened -= opened);
///         text.LostFocus += (_, _) =&gt; Save(level.FileName, text.Text);
///         text.Text = Load(level.FileName);
///
///         return text;
///     }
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
    /// Shows a panel and brings it to the front. In Tomb Editor the user keeps the keyboard focus where it is. It can be called on any thread.
    /// </summary>
    /// <param name="name">The name of the panel.</param>
    /// <param name="cancellationToken">Gives up as long as the panel is not shown.</param>
    /// <returns>
    /// <see cref="OutcomeKind.Done"/>, also when it was shown before, or <see cref="OutcomeKind.Refused"/> with <see cref="RefusalKind.Busy"/> before <see cref="IProgram.Ready"/> and while the program waits with a window.
    /// </returns>
    /// <exception cref="ArgumentException">The extension has no panel of that name.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    Task<PanelOutcome> ShowAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Hides a panel, whose content stays. It can be called on any thread.
    /// </summary>
    /// <param name="name">The name of the panel.</param>
    /// <param name="cancellationToken">Gives up as long as the panel is not hidden.</param>
    /// <returns><see cref="OutcomeKind.Done"/>, <see cref="OutcomeKind.Unchanged"/> when it was hidden before, or a refusal as in <see cref="ShowAsync"/>.</returns>
    /// <exception cref="ArgumentException">The extension has no panel of that name.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled, or the program ends.</exception>
    Task<PanelOutcome> HideAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Tells whether a panel is shown now, also as a tab behind another one. It can be called on any thread.
    /// </summary>
    /// <param name="name">The name of the panel.</param>
    /// <returns><see langword="true"/> when it is shown.</returns>
    /// <exception cref="ArgumentException">The extension has no panel of that name.</exception>
    bool IsShown(string name);
}

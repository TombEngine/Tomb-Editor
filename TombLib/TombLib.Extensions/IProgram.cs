using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// The program in which the extension runs.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// What is true of these events is true of all events that the programs give to extensions. A handler is called on the UI thread and returns a task; a handler that does not wait for anything returns
/// <see cref="Task.CompletedTask"/>. After an <c>await</c> it goes on in the UI thread. The program goes on meanwhile, unless the event says that it waits, so the next notice can come before the
/// handler has ended.
/// </para>
/// <para>
/// When a handler throws an exception, at once or after an <c>await</c>, the user is told the name of the extension, and the other extensions hear of the event all the same. An
/// <see cref="OperationCanceledException"/> ends a handler without a message.
/// </para>
/// </remarks>
public interface IProgram
{
    /// <summary>Gets the name of the program in the description file of an extension, such as <c>TombEditor</c>, <c>WadTool</c>, <c>SoundTool</c> or <c>TombIDE</c>.</summary>
    string Id { get; }

    /// <summary>Gets the name of the program that the user sees, such as <c>Tomb Editor</c>.</summary>
    string Name { get; }

    /// <summary>Gets the version of the program, such as 3.0.0, for example for the head of a report.</summary>
    Version Version { get; }

    /// <summary>
    /// Gets the version of this library that the program has. The program only starts an extension that fits it, so this is for a message to the author, or for an extension that uses something newer when it
    /// is there.
    /// </summary>
    Version LibraryVersion { get; }

    /// <summary>Gets the tag of the language of the program, such as <c>en</c> or <c>pt-BR</c>. The texts of the extension itself come from <see cref="IExtensionTexts"/>.</summary>
    string Language { get; }

    /// <summary>Gets a value indicating whether the program shows light text on a dark ground, for pictures and pages that should look like it.</summary>
    bool IsDarkTheme { get; }

    /// <summary>Raised when the user changes from a light theme to a dark one or back, also while the user only looks at one in the options. <see cref="IsDarkTheme"/> has the new value then.</summary>
    event Func<ThemeNotice, Task> ThemeChanged;

    /// <summary>
    /// Gets the token that is cancelled when the program ends, just before <see cref="Ending"/>. Work in the background hands it on or looks at it. The tokens of the commands that still run are cancelled
    /// at the same moment (<see cref="CommandRun.CancellationToken"/>).
    /// </summary>
    CancellationToken CancellationToken { get; }

    /// <summary>
    /// Raised once when the main window is shown and the user can work. An extension that does something by itself, such as watching a folder, starts it here.
    /// </summary>
    event Func<ProgramNotice, Task> Ready;

    /// <summary>
    /// Raised once when the user has closed the program, after the question about unsaved changes. The program waits for the handlers, but not longer than five seconds, and ends then. So an extension waits
    /// here for the end of its work and closes its files. It is not raised when the program crashes.
    /// </summary>
    /// <remarks>
    /// The UI thread goes on while the program waits, so work in the background that still asks for the open file gets its answer. A handler waits for such work with <c>await</c>: one that blocks the UI
    /// thread, for example with <see cref="Task.Wait()"/>, can keep the program from ending.
    /// </remarks>
    /// <example>
    /// An extension that ends its worker with the program:
    /// <code>
    /// program.Ready += _ =&gt; { _worker = Task.Run(() =&gt; WorkAsync(program.CancellationToken)); return Task.CompletedTask; };
    /// program.Ending += _ =&gt; _worker;
    /// </code>
    /// </example>
    event Func<ProgramNotice, Task> Ending;
}

/// <summary>
/// Tells that the program is light or dark now.
/// </summary>
/// <param name="IsDark">Whether it shows light text on a dark ground.</param>
public sealed record ThemeNotice(bool IsDark);

/// <summary>
/// Tells that the program is ready or that it ends.
/// </summary>
/// <param name="CancellationToken">
/// The token that is cancelled when the handler should end early: for <see cref="IProgram.Ready"/> when the program ends, and for <see cref="IProgram.Ending"/> when the program does not wait any longer.
/// </param>
public sealed record ProgramNotice(CancellationToken CancellationToken);

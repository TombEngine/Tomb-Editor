using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions;

/// <summary>
/// Lists the commands of the program, with those of all its extensions, and runs them. It can be used from <see cref="IProgram.Ready"/> on, and on any thread.
/// Only the program implements it, and a later version can add members.
/// </summary>
public interface IProgramCommands
{
    /// <summary>
    /// Gets the commands that can be run.
    /// </summary>
    /// <returns>The commands, in the order of the program.</returns>
    /// <exception cref="InvalidOperationException">The program is not ready.</exception>
    IReadOnlyList<ProgramCommand> GetAll();

    /// <summary>
    /// Runs a command as if the user had chosen it: it acts on what is selected, what it changes is in the undo list as the library of the program says for a command that an extension runs, usually under its own title, and it can open windows and wait for the
    /// user. Some commands ask nothing when they get values (<see cref="ProgramCommand.Values"/>). What a command itself tells the user is shown as always, and nothing more: the outcome tells
    /// the extension whether the command did its work, the user cancelled it, or why it did not do it.
    /// </summary>
    /// <remarks>
    /// A command of the program, also one that changes nothing, is <see cref="CommandOutcomeKind.Unavailable"/> while the program is busy, for example while a level is built or an object is
    /// open in an editor of its own, and always in work that may only read, such as the work before a build.
    /// The commands of the program may also be refused while the extension shows a window of its own that blocks the program, so close such a window before a command is run, or show one that
    /// does not block.
    /// A command that writes a file while the user goes on, such as an export, has ended here when the file is written, or when that has failed.
    /// </remarks>
    /// <param name="id">The id of the command (<see cref="ProgramCommand.Id"/>). The case does not count in the id of a command of an extension.</param>
    /// <param name="values">
    /// The values for a command that takes some, by their names (<see cref="ProgramCommand.Values"/>); one that is not named has its default. Some can be left out with
    /// another meaning than their default, such as the height of <c>FlattenFloor</c>, which their description says. So name only what you want to set, and do not pass on the defaults. A file or a folder is named with its full path. With <see langword="null"/> the command runs as
    /// if the user had started it, and asks for what it needs.
    /// </param>
    /// <param name="cancellationToken">Ends the run early, if the command can. A file that is being written is written to the end.</param>
    /// <returns>How the run ended. A command that fails throws nothing here.</returns>
    /// <exception cref="InvalidOperationException">The program is not ready.</exception>
    /// <example>
    /// A command that is run with the values that it names, here with a path instead of the file dialog:
    /// <code>
    /// CommandOutcome outcome = await commands.RunAsync("OpenLevel", new Dictionary&lt;string, object&gt; { ["path"] = path });
    ///
    /// if (outcome.Kind is not CommandOutcomeKind.Done)
    ///     messages.Show(outcome.Reason ?? "The level was not opened.");
    /// </code>
    /// </example>
    Task<CommandOutcome> RunAsync(string id, IReadOnlyDictionary<string, object>? values = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// A command of the program or of an extension.
/// </summary>
/// <param name="Id">The id. The one of a command of an extension is <c>extension.</c>, the id of the extension, a dot and the name of the command, all in lower case.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Category">The group in which lists show the command.</param>
/// <param name="Description">What the command does, or an empty text.</param>
public sealed record ProgramCommand(string Id, string Title, string Category, string Description)
{
    /// <summary>
    /// Gets the values that the command takes: the name under which <see cref="IProgramCommands.RunAsync"/> takes each, its kind, its title and its default. So a command can be run that the
    /// caller was not written for. An extension describes those of its commands with <see cref="ExtensionCommand.Values"/>; of the commands of the program, a few take some, such as the file to
    /// open, with its full path. A default can be what the user has set at the moment. It is empty for a command that takes none.
    /// </summary>
    public IReadOnlyList<ExtensionOption> Values { get; init; } = [];
}

/// <summary>
/// How the run of a command ended.
/// </summary>
/// <param name="Kind">The kind of the end.</param>
public sealed record CommandOutcome(CommandOutcomeKind Kind)
{
    /// <summary>Gets why the command did not do its work, or <see langword="null"/> when it did or gave no reason.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets what a command of an extension answered (<see cref="CommandRun.Answer"/>), or <see langword="null"/>.</summary>
    public string? Answer { get; init; }
}

/// <summary>
/// The kinds of ends of a run. A later version of the library can have more of them.
/// </summary>
public enum CommandOutcomeKind
{
    /// <summary>The command did its work.</summary>
    Done,

    /// <summary>The user or the caller cancelled it.</summary>
    Cancelled,

    /// <summary>It cannot run now, for example because nothing is selected or because it is running.</summary>
    Unavailable,

    /// <summary>No command has the id.</summary>
    NotFound,

    /// <summary>The command does not have such a value, or the value is not one that it can have.</summary>
    InvalidValues,

    /// <summary>It failed.</summary>
    Failed
}

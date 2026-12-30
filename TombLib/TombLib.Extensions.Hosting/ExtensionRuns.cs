using System;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Knows which run of an extension a call comes from. A run goes with the calls that it makes through every await and into other threads, so what the user does meanwhile is in none.
/// </summary>
public sealed class ExtensionRuns
{
    private readonly AsyncLocal<ExtensionRun?> _current = new();
    private readonly AsyncLocal<string?> _commandCaller = new();

    /// <summary>
    /// Gets the run that the caller belongs to, or <see langword="null"/> when it belongs to none. What a command leaves behind when it ends belongs to the work that ran the command, as long as that
    /// goes on.
    /// </summary>
    public ExtensionRun? Current => _current.Value?.Open;

    /// <summary>
    /// Gets the id of the extension that runs the command of the program that the caller belongs to (<see cref="RunProgramCommandAsync"/>), or <see langword="null"/> for one that the user runs and outside of a command.
    /// </summary>
    public string? CommandCaller => _commandCaller.Value;

    /// <summary>
    /// Runs a command for an extension, so that the program knows whose work the command does.
    /// </summary>
    /// <typeparam name="T">What the run answers.</typeparam>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="run">Runs the command.</param>
    /// <returns>What the run answers.</returns>
    public async Task<T> RunProgramCommandAsync<T>(string extensionId, Func<Task<T>> run)
    {
        // It ends with this method, whatever the caller does next.
        _commandCaller.Value = extensionId;

        return await run();
    }

    /// <summary>
    /// Begins a run. The async method that calls this belongs to it from here on, with everything that it calls.
    /// </summary>
    /// <param name="commandTitle">The title of the command that runs.</param>
    /// <param name="extensionId">The id of the extension that has the command, or <see langword="null"/>.</param>
    /// <param name="owner">What the program runs it for (<see cref="ExtensionRun.Owner"/>), or <see langword="null"/>.</param>
    /// <returns>The run, which ends when it is disposed.</returns>
    /// <remarks>A command that is run by something that may only read may only read too.</remarks>
    public ExtensionRun BeginCommand(string commandTitle, string? extensionId = null, object? owner = null)
    {
        // The dots of a title announce a window, which is nothing for a list of steps.
        string title = commandTitle.TrimEnd('.', '\u2026').Trim();

        return Begin(new(title.Length > 0 ? title : commandTitle, isReadOnly: Current is { IsReadOnly: true }, Current, extensionId, owner));
    }

    /// <summary>
    /// Begins the run of something that is no command and may read the open file without changing it. The async method that calls this belongs to it from here on, with everything that it calls.
    /// </summary>
    /// <param name="title">What runs.</param>
    /// <returns>The run, which ends when it is disposed.</returns>
    public ExtensionRun BeginReadOnly(string title)
        => Begin(new(title, isReadOnly: true, Current));

    /// <summary>
    /// Runs work of an extension whose edits are one undo step together, as those of a command are. Inside a run, such as one of a command, the work belongs to that one, and to its step.
    /// </summary>
    /// <param name="title">The title of the step.</param>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="file">What stands for the open file, which is the only one that the group can change, or <see langword="null"/> when none is open.</param>
    /// <param name="work">The work. What it leaves behind when it ends is in no group.</param>
    /// <returns>A task that ends as the work does.</returns>
    /// <exception cref="ArgumentException">There is no title.</exception>
    public async Task RunGroupAsync(string title, string extensionId, object? file, Func<Task> work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(work);

        if (Current is not null)
        {
            await work();
            return;
        }

        // The extension can keep the work for ever, and must not keep a closed file with it.
        using ExtensionRun group = Begin(new(title, isReadOnly: false, extensionId: extensionId, file: new WeakReference<object>(file!)));

        await work();
    }

    /// <summary>
    /// Calls something that belongs to no run, such as another extension that hears of a change.
    /// </summary>
    /// <param name="action">What to call.</param>
    public void CallOutside(Action action)
    {
        ExtensionRun? run = _current.Value;
        string? commandCaller = _commandCaller.Value;

        _current.Value = null;
        _commandCaller.Value = null;

        try
        {
            action();
        }
        finally
        {
            _current.Value = run;
            _commandCaller.Value = commandCaller;
        }
    }

    private ExtensionRun Begin(ExtensionRun run)
    {
        _current.Value = run;

        // The work of an extension is not that of the command that ran it.
        _commandCaller.Value = null;

        return run;
    }
}

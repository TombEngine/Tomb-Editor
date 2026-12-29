using System;
using System.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Knows which run of an extension a call comes from. A run goes with the calls that it makes through every await and into other threads, so what the user does meanwhile is in none.
/// </summary>
public sealed class ExtensionRuns
{
    private readonly AsyncLocal<ExtensionRun?> _current = new();

    /// <summary>
    /// Gets the run that the caller belongs to, or <see langword="null"/> when it belongs to none. What a command leaves behind when it ends belongs to the work that ran the command, as long as that
    /// goes on.
    /// </summary>
    public ExtensionRun? Current => _current.Value?.Open;

    /// <summary>
    /// Begins a run. The async method that calls this belongs to it from here on, with everything that it calls.
    /// </summary>
    /// <param name="commandTitle">The title of the command that runs.</param>
    /// <param name="owner">What the program runs it for (<see cref="ExtensionRun.Owner"/>), or <see langword="null"/>.</param>
    /// <returns>The run, which ends when it is disposed.</returns>
    /// <remarks>A command that is run by something that may only read may only read too.</remarks>
    public ExtensionRun BeginCommand(string commandTitle, object? owner = null)
    {
        // The dots of a title announce a window, which is nothing for a list of steps.
        string title = commandTitle.TrimEnd('.', '\u2026').Trim();

        return Begin(new(title.Length > 0 ? title : commandTitle, isReadOnly: Current is { IsReadOnly: true }, Current, owner));
    }

    /// <summary>
    /// Begins the run of something that is no command and may read the open file without changing it. The async method that calls this belongs to it from here on, with everything that it calls.
    /// </summary>
    /// <param name="title">What runs.</param>
    /// <returns>The run, which ends when it is disposed.</returns>
    public ExtensionRun BeginReadOnly(string title)
        => Begin(new(title, isReadOnly: true, Current));

    /// <summary>
    /// Calls something that belongs to no run, such as another extension that hears of a change.
    /// </summary>
    /// <param name="action">What to call.</param>
    public void CallOutside(Action action)
    {
        ExtensionRun? run = _current.Value;

        _current.Value = null;

        try
        {
            action();
        }
        finally
        {
            _current.Value = run;
        }
    }

    private ExtensionRun Begin(ExtensionRun run)
    {
        _current.Value = run;

        return run;
    }
}

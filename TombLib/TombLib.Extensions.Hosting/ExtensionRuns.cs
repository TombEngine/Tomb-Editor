using System;
using System.Threading;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Knows which run of an extension a call comes from. A run goes with the calls that it makes through every await and into other threads, so what the user does meanwhile is in none.
/// </summary>
public sealed class ExtensionRuns
{
    private readonly AsyncLocal<ExtensionRun?> _current = new();

    /// <summary>Gets the run that the caller belongs to, or <see langword="null"/> when it belongs to none or the run has ended.</summary>
    public ExtensionRun? Current => _current.Value is { IsEnded: false } run ? run : null;

    /// <summary>
    /// Begins a run. The async method that calls this belongs to it from here on, with everything that it calls.
    /// </summary>
    /// <param name="commandTitle">The title of the command that runs.</param>
    /// <returns>The run, which ends when it is disposed.</returns>
    public ExtensionRun BeginCommand(string commandTitle)
    {
        // The dots of a title announce a window, which is nothing for a list of steps.
        string title = commandTitle.TrimEnd('.', '\u2026').Trim();
        var run = new ExtensionRun(title.Length > 0 ? title : commandTitle);

        _current.Value = run;

        return run;
    }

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
}

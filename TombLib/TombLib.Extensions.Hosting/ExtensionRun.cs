using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// One run of a command of an extension (<see cref="ExtensionRuns"/>).
/// </summary>
/// <param name="title">The title of the command as the undo list shows it.</param>
public sealed class ExtensionRun(string title) : IDisposable
{
    private volatile bool _isEnded;

    /// <summary>Gets the title of the command as the undo list shows it.</summary>
    public string Title => title;

    /// <summary>Gets a value indicating whether the run has ended. What the extension still does then belongs to no run.</summary>
    internal bool IsEnded => _isEnded;

    /// <summary>Ends the run.</summary>
    public void Dispose()
        => _isEnded = true;
}

using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// One run of a command or of other work of an extension (<see cref="ExtensionRuns"/>).
/// </summary>
/// <param name="title">The title of the command as the undo list shows it, or the name of the other work.</param>
/// <param name="isReadOnly">Whether the run may read the open file and not change it.</param>
/// <param name="parent">The run that began this one, or <see langword="null"/>.</param>
public sealed class ExtensionRun(string title, bool isReadOnly, ExtensionRun? parent = null) : IDisposable
{
    private volatile bool _isEnded;

    /// <summary>Gets the title of the command as the undo list shows it, or the name of the other work.</summary>
    public string Title => title;

    /// <summary>Gets a value indicating whether the run may read the open file and not change it.</summary>
    public bool IsReadOnly => isReadOnly;

    /// <summary>Gets the run itself while it goes on, and after that the nearest one around it that goes on, or <see langword="null"/>.</summary>
    internal ExtensionRun? Open => _isEnded ? parent?.Open : this;

    /// <summary>Ends the run.</summary>
    public void Dispose()
        => _isEnded = true;
}

using System;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// One run of a command or of other work of an extension (<see cref="ExtensionRuns"/>).
/// </summary>
/// <param name="title">The title of the command as the undo list shows it, or the name of the other work.</param>
/// <param name="isReadOnly">Whether the run may read the open file and not change it.</param>
/// <param name="parent">The run that began this one, or <see langword="null"/>.</param>
/// <param name="extensionId">The id of the extension that began it, or <see langword="null"/>.</param>
/// <param name="owner">What the program runs the work for, or <see langword="null"/>.</param>
/// <param name="file">The open file that a group of edits belongs to, or <see langword="null"/> for other work.</param>
public sealed class ExtensionRun(string title, bool isReadOnly, ExtensionRun? parent = null, string? extensionId = null, object? owner = null, WeakReference<object>? file = null) : IDisposable
{
    private volatile object? _owner = owner;
    private volatile bool _isEnded;

    /// <summary>Gets the title of the command as the undo list shows it, or the name of the other work.</summary>
    public string Title => title;

    /// <summary>
    /// Gets the id of the extension whose command or group this is, or <see langword="null"/>. The undo step is one of this extension, also for what an object that another extension shares changes in the run.
    /// </summary>
    public string? ExtensionId => extensionId;

    /// <summary>Gets a value indicating whether the run may read the open file and not change it.</summary>
    public bool IsReadOnly => isReadOnly;

    /// <summary>
    /// Gets what the program runs the work for, such as one stroke of a tool, or <see langword="null"/>. The runs that begin inside this one have the same.
    /// </summary>
    public object? Owner => _owner ?? parent?.Owner;

    /// <summary>Gets a value indicating whether the run is a group of edits that an extension made itself (<see cref="ExtensionRuns.RunGroupAsync"/>).</summary>
    public bool IsGroup => file is not null;

    /// <summary>
    /// Tells whether the run may change an open file. A group changes only the one that was open when it began, so the rest of its work does not end up in another one.
    /// </summary>
    /// <param name="openFile">What stands for the open file.</param>
    /// <returns><see langword="false"/> for a group that belongs to another file.</returns>
    public bool CanChange(object openFile)
        => file is null || (file.TryGetTarget(out object? own) && ReferenceEquals(own, openFile));

    /// <summary>Gets the run itself while it goes on, and after that the nearest one around it that goes on, or <see langword="null"/>.</summary>
    internal ExtensionRun? Open => _isEnded ? parent?.Open : this;

    /// <summary>Goes on with the work for another owner, such as the next window of the options.</summary>
    /// <param name="next">The other owner.</param>
    internal void MoveTo(object next)
        => _owner = next;

    /// <summary>Ends the run.</summary>
    public void Dispose()
        => _isEnded = true;
}

using System;

namespace WadTool.Extensions;

/// <summary>
/// Changes the destination wad. It can be used on any thread.
/// </summary>
/// <remarks>
/// <para>
/// A change is one step in the undo list, which the user can undo at once.
/// </para>
/// <para>
/// The changes of one run of a command are one step together, with the title of the command, as long as nothing else comes between them. While the command waits, the user can go on working:
/// after a step of the user, an undo, a redo or a save, the next change of the run starts another step with the same title. A run that changes nothing leaves no step.
/// </para>
/// </remarks>
public interface IWadEdits
{
    /// <summary>
    /// Changes the wad. Nothing asks the user, and the wad is not saved.
    /// </summary>
    /// <param name="title">
    /// What the step does, such as <c>Sort the statics</c>. The undo list shows it after the name of the extension; the step of a command has the title of the command.
    /// </param>
    /// <param name="change">
    /// Makes the change. WadTool calls it on the UI thread before this method returns, and waits for it, so an extension prepares what takes long before. When it throws, the wad is as it was
    /// before.
    /// </param>
    /// <returns>Whether the wad changed. An exception of <paramref name="change"/> comes out of this method.</returns>
    /// <exception cref="ArgumentException">The title is empty.</exception>
    WadEditOutcome Run(string title, Action<IWadEdit> change);
}

/// <summary>
/// How a change of a wad ended.
/// </summary>
/// <param name="Kind">The kind of the end.</param>
/// <param name="Reason">Why the wad cannot be changed now, as a sentence for the user, or an empty text.</param>
public sealed record WadEditOutcome(WadEditOutcomeKind Kind, string Reason = "");

/// <summary>
/// The kinds of ends of a change. A later version of the library can have more of them.
/// </summary>
public enum WadEditOutcomeKind
{
    /// <summary>The wad changed.</summary>
    Done,

    /// <summary>The wad is as it was before, so there is no step to undo.</summary>
    Unchanged,

    /// <summary>The wad cannot be changed now: none is open, a window of WadTool works with it, or another change is running. The change was not called.</summary>
    Unavailable
}

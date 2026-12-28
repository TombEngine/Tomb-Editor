using System;
using System.Threading.Tasks;

namespace WadTool.Extensions;

/// <summary>
/// Tells about the wads that are open in WadTool. It can be used on any thread.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread, shortly after what they tell (<see cref="TombLib.Extensions.IProgram"/> says how handlers work): when WadTool has finished it, so <see cref="Get"/> gives the wad as it is then. Several changes in a row can be one notice.
/// </remarks>
public interface IOpenWads
{
    /// <summary>Raised after a wad was opened or made. The first save of a new wad raises it too, before <see cref="Saved"/>, because WadTool reads the wad back from its file.</summary>
    event Func<WadNotice, Task> Opened;

    /// <summary>Raised after a wad was closed and no other one took its place.</summary>
    event Func<WadNotice, Task> Closed;

    /// <summary>Raised after the objects of a wad changed, also by an undo.</summary>
    event Func<WadNotice, Task> Changed;

    /// <summary>Raised after a wad was saved.</summary>
    event Func<WadNotice, Task> Saved;

    /// <summary>
    /// Reads an open wad.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The wad as it is now, which does not follow later changes, or <see langword="null"/> when none is open there.</returns>
    OpenWad? Get(WadPlace place);

    /// <summary>
    /// Gets a number that grows with each change of a wad and each time that another one takes its place. As long as it is the same as <see cref="OpenWad.Revision"/>, that content is up to date.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The number. An empty place has one too.</returns>
    long GetRevision(WadPlace place);
}

/// <summary>
/// Tells that something happened to an open wad.
/// </summary>
/// <param name="Place">The place of the wad.</param>
/// <param name="Revision">The revision of the wad now (<see cref="IOpenWads.GetRevision"/>).</param>
public sealed record WadNotice(WadPlace Place, long Revision)
{
    /// <summary>
    /// Gets whether edits of the extension that hears this made all of the change (<see cref="IWadEdits"/>). An extension that edits the wad when it changes leaves out such a notice, or it would answer
    /// itself for ever. It is <see langword="false"/> when the user or another extension changed something too, and for a wad that was opened, closed or saved.
    /// </summary>
    public bool IsOwn { get; init; }
}

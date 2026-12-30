using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// Tells about the wads that are open in WadTool. It can be used on any thread.
/// Only WadTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// The events are raised on the UI thread, shortly after what they tell (<see cref="TombLib.Extensions.IProgram"/> says how handlers work): when WadTool has finished it, so a handler reads the wad as it is
/// then. Several changes in a row can be one notice.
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
    /// Tells whether a wad is open in a place.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <returns><see langword="true"/> when there is one.</returns>
    bool IsOpen(WadPlace place);

    /// <summary>
    /// Gets the file of an open wad.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The full path, or <see langword="null"/> when the wad was never saved or none is open there.</returns>
    string? GetFileName(WadPlace place);

    /// <summary>
    /// Gets a number that grows with each change of a wad and each time that another one takes its place. As long as it is the same as <see cref="OpenWad.Revision"/>, that content is up to date.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <returns>The number. An empty place has one too.</returns>
    long GetRevision(WadPlace place);

    /// <summary>
    /// Reads an open wad.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The wad as it is then, which does not follow later changes, or <see langword="null"/> when none is open there.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<OpenWad?> ReadAsync(WadPlace place, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads what one object of an open wad looks like. WadTool stays usable meanwhile. Read only the objects that are needed: the pictures of a wad take a lot of memory.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The model, or <see langword="null"/> when no wad is open there, or it does not have the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<WadModel?> ReadModelAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads what a static has beside its mesh. <see cref="SetStatic"/> changes it.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The values, or <see langword="null"/> when no wad is open there, or it has no static in the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<StaticValues?> ReadStaticAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the sprites of a sprite sequence with their places. <see cref="SetSprites"/> changes them.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The sprites, or <see langword="null"/> when no wad is open there, or it has no sprite sequence in the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<SpriteImage>?> ReadSpritesAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the bones of a moveable. <see cref="SetMoveable"/> changes them.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The bones in their order, or <see langword="null"/> when no wad is open there, or it has no moveable in the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<SkeletonBone>?> ReadSkeletonAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads all animations of a moveable with their key frames. WadTool stays usable meanwhile. <see cref="SetAnimations"/> changes them.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The animations in their order, or <see langword="null"/> when no wad is open there, or it has no moveable in the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<MoveableAnimation>?> ReadAnimationsAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the animated textures of a wad with their pictures. <see cref="SetAnimatedTextures"/> changes them.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The animated textures in their order, or <see langword="null"/> when no wad is open there.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<WadAnimatedTexture>?> ReadAnimatedTexturesAsync(WadPlace place, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the pictures that the meshes and the animated textures of a wad show, each once, with the files that they come from. Sprites have pictures of their own (<see cref="ReadSpritesAsync"/>). WadTool stays usable
    /// meanwhile, but the pictures of a large wad take a lot of memory.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The pictures, or <see langword="null"/> when no wad is open there.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<WadPicture>?> ReadPicturesAsync(WadPlace place, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the Lua properties that a moveable or a static can have, with the values of the wad. <see cref="SetLuaProperties"/> changes them.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>The properties, which are none for most engines, or <see langword="null"/> when no wad is open there, or it does not have the slot.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<WadLuaProperty>?> ReadLuaPropertiesAsync(WadPlace place, WadSlot slot, CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks for what the game does not take as it is: links to animations that are missing, wrong frames, meshes without the data of their lighting, textures and sprites that are too large,
    /// slots that the engine does not have, and more.
    /// </summary>
    /// <param name="place">The place of the wad.</param>
    /// <param name="slots">The objects to look at, or <see langword="null"/> for all. One that the wad does not have is left out.</param>
    /// <param name="cancellationToken">Cancels a search that waits for the UI thread.</param>
    /// <returns>The problems in the order of the objects, which is empty when all is well, or <see langword="null"/> when no wad is open there.</returns>
    /// <exception cref="OperationCanceledException">The search was canceled, or WadTool has ended.</exception>
    Task<IReadOnlyList<ObjectProblem>?> FindProblemsAsync(WadPlace place, IEnumerable<WadSlot>? slots = null, CancellationToken cancellationToken = default);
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

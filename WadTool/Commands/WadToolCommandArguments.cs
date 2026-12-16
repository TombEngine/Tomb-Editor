#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Wad;

namespace WadTool.Commands;

/// <summary>The arguments of <c>file.openDestination</c> and <c>file.openSource</c>.</summary>
/// <param name="Path">The wad to open, or <see langword="null"/> to ask the user with the file dialog.</param>
public sealed record OpenWadArguments(string? Path = null);

/// <summary>The arguments of <c>reference.load</c>.</summary>
/// <param name="Path">The level project (<c>.prj2</c>) to load, or <see langword="null"/> to ask the user with the file dialog.</param>
public sealed record LoadReferenceArguments(string? Path = null);

/// <summary>An object of a wad, as a command names it.</summary>
/// <param name="Kind">The kind: <c>moveable</c>, <c>static</c> or <c>spriteSequence</c>.</param>
/// <param name="TypeId">The slot of the object: the number of its type.</param>
public sealed record WadObjectIdArgument(string Kind, uint TypeId)
{
    /// <summary>The kind of a moveable.</summary>
    public const string Moveable = "moveable";

    /// <summary>The kind of a static mesh.</summary>
    public const string Static = "static";

    /// <summary>The kind of a sprite sequence.</summary>
    public const string SpriteSequence = "spriteSequence";

    /// <summary>Names an object id.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The argument for it.</returns>
    public static WadObjectIdArgument From(IWadObjectId id)
        => id switch
        {
            WadMoveableId moveable => new WadObjectIdArgument(Moveable, moveable.TypeId),
            WadStaticId @static => new WadObjectIdArgument(Static, @static.TypeId),
            WadSpriteSequenceId sequence => new WadObjectIdArgument(SpriteSequence, sequence.TypeId),
            _ => throw new ArgumentException("The id is of a kind that a command cannot name.", nameof(id))
        };

    /// <summary>Gets the object id that the argument names.</summary>
    /// <returns>The id.</returns>
    /// <exception cref="ArgumentException">The kind is not one of the three.</exception>
    public IWadObjectId ToId()
        => Kind switch
        {
            Moveable => new WadMoveableId(TypeId),
            Static => new WadStaticId(TypeId),
            SpriteSequence => new WadSpriteSequenceId(TypeId),
            _ => throw new ArgumentException("The kind of an object is moveable, static or spriteSequence, not \"" + Kind + "\".")
        };
}

/// <summary>The arguments of the commands that change objects of the destination wad.</summary>
/// <param name="Ids">The objects of the destination wad. They are required: a menu runs the command with the objects that are selected in the tree.</param>
public sealed record ObjectIdsArguments(IReadOnlyList<WadObjectIdArgument> Ids);

/// <summary>The arguments of <c>object.remove</c>.</summary>
/// <param name="Ids">The objects of the destination wad to remove.</param>
public sealed record RemoveObjectsArguments(IReadOnlyList<WadObjectIdArgument> Ids);

/// <summary>The arguments of <c>object.assignId</c>.</summary>
/// <param name="From">The slot of the object now.</param>
/// <param name="To">The slot to move it to; it must be free.</param>
public sealed record AssignIdArguments(WadObjectIdArgument From, WadObjectIdArgument To);

/// <summary>The arguments of <c>wad.info</c> and <c>objects.list</c>.</summary>
/// <param name="Area">The wad: <c>destination</c> (the default) or <c>source</c>.</param>
public sealed record WadAreaArguments(string? Area = null);

/// <summary>What a command that changes meshes or objects did.</summary>
/// <param name="Changed">The number of meshes, objects or ids that the command changed; zero when it did nothing.</param>
public sealed record ConversionResult(int Changed);

/// <summary>What <c>reference.load</c> answers.</summary>
/// <param name="Loaded">Whether a reference level is loaded now.</param>
/// <param name="Path">The file of the level project, or <see langword="null"/> when none is loaded.</param>
public sealed record ReferenceLevelSummary(bool Loaded, string? Path);

/// <summary>What <c>wad.info</c> answers.</summary>
/// <param name="Area">The wad that was asked about: <c>destination</c> or <c>source</c>.</param>
/// <param name="Loaded">Whether a wad is open.</param>
/// <param name="File">The file of the wad, or <see langword="null"/> when it has none.</param>
/// <param name="GameVersion">The game version of the wad, or <see langword="null"/> when none is open.</param>
/// <param name="HasUnsavedChanges">Whether the destination has changes that are not saved (always false for the source).</param>
/// <param name="Moveables">The number of moveables.</param>
/// <param name="Statics">The number of static meshes.</param>
/// <param name="SpriteSequences">The number of sprite sequences.</param>
public sealed record WadSummary(string Area, bool Loaded, string? File, string? GameVersion, bool HasUnsavedChanges, int Moveables, int Statics, int SpriteSequences);

/// <summary>An object in the answer of <c>objects.list</c>.</summary>
/// <param name="Id">The slot of the object, as the other commands take it.</param>
/// <param name="Name">The name of the slot in the game version of the wad.</param>
public sealed record WadObjectSummary(WadObjectIdArgument Id, string Name);

/// <summary>What <c>objects.list</c> answers.</summary>
/// <param name="Area">The wad that was asked about.</param>
/// <param name="Objects">The objects of the wad: the moveables, then the static meshes, then the sprite sequences, each in the order of its ids.</param>
public sealed record WadObjectList(string Area, IReadOnlyList<WadObjectSummary> Objects);

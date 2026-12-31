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

/// <summary>What a command that changes meshes or objects did.</summary>
/// <param name="Changed">The number of meshes, objects or ids that the command changed; zero when it did nothing.</param>
public sealed record ConversionResult(int Changed);

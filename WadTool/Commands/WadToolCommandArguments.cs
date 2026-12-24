#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Commands;

/// <summary>The arguments of <c>file.openDestination</c> and <c>file.openSource</c>.</summary>
/// <param name="Path">The wad to open, or <see langword="null"/> to ask the user with the file dialog.</param>
public sealed record OpenWadArguments(
    [property: Description("The full path of the wad to open; without it the user is asked with the file dialog.")] string? Path = null);

/// <summary>The arguments of <c>reference.load</c>.</summary>
/// <param name="Path">The level project (<c>.prj2</c>) to load, or <see langword="null"/> to ask the user with the file dialog.</param>
public sealed record LoadReferenceArguments(
    [property: Description("The full path of the level project (.prj2) to load; without it the user is asked with the file dialog.")] string? Path = null);

/// <summary>An object of a wad, as a command names it.</summary>
/// <param name="Kind">The kind: <c>moveable</c>, <c>static</c> or <c>spriteSequence</c>.</param>
/// <param name="TypeId">The slot of the object: the number of its type.</param>
public sealed record WadObjectIdArgument(
    [property: Description("The kind of the object: moveable, static or spriteSequence.")] string Kind,
    [property: Description("The slot of the object: the number of its type in the catalog of the game version, as objects.list names it.")] uint TypeId)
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
public sealed record ObjectIdsArguments(
    [property: Description("The objects of the destination wad, by kind and slot.")] IReadOnlyList<WadObjectIdArgument> Ids);

/// <summary>The arguments of <c>object.remove</c>.</summary>
/// <param name="Ids">The objects of the destination wad to remove.</param>
public sealed record RemoveObjectsArguments(
    [property: Description("The objects of the destination wad to remove, by kind and slot.")] IReadOnlyList<WadObjectIdArgument> Ids);

/// <summary>The arguments of <c>object.assignId</c>.</summary>
/// <param name="From">The slot of the object now.</param>
/// <param name="To">The slot to move it to; it must be free.</param>
public sealed record AssignIdArguments(
    [property: Description("The object of the destination wad, by its slot now.")] WadObjectIdArgument From,
    [property: Description("The slot to move it to, of the same kind; it must be free.")] WadObjectIdArgument To);

/// <summary>What <c>object.assignId</c> answers.</summary>
/// <param name="Id">The new slot of the object.</param>
/// <param name="Name">The name of the slot in the game version of the wad.</param>
public sealed record AssignIdResult(
    [property: Description("The new slot of the object, as the other commands take it.")] WadObjectIdArgument Id,
    [property: Description("The name of the slot in the game version of the wad.")] string Name) : WadEditAnswer;

/// <summary>The arguments of <c>wad.info</c>.</summary>
/// <param name="Area">The wad: <c>destination</c> (the default) or <c>source</c>.</param>
public sealed record WadAreaArguments(
    [property: Description("The wad: destination (the default), the wad that the commands change, or source, a wad that is only read.")] string? Area = null);

/// <summary>The arguments of <c>objects.list</c>: the wad, the filter and the page.</summary>
/// <param name="Area">The wad: <c>destination</c> (the default) or <c>source</c>.</param>
/// <param name="Name">Only objects whose name or mesh name contains this text, or <see langword="null"/> for every name.</param>
/// <param name="Offset">How many matching objects to skip.</param>
/// <param name="Limit">The most objects to answer.</param>
public sealed record ListObjectsArguments(
    [property: Description("The wad: destination (the default), the wad that the commands change, or source, a wad that is only read.")] string? Area = null,
    [property: Description("Only objects whose name, or the name of whose mesh for a static, contains this text, ignoring case. Without it every object.")] string? Name = null,
    [property: Description("How many matching objects to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its objects.")] int Offset = 0,
    [property: Description("The most objects to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>What a command that changes meshes or objects did.</summary>
/// <param name="Changed">The number of meshes, objects or ids that the command changed; zero when it did nothing.</param>
public sealed record ConversionResult(
    [property: Description("The number of meshes, objects or ids that the command changed; zero when it did nothing.")] int Changed) : WadEditAnswer;

/// <summary>What <c>reference.load</c> answers.</summary>
/// <param name="Loaded">Whether a reference level is loaded now.</param>
/// <param name="Path">The file of the level project, or <see langword="null"/> when none is loaded.</param>
public sealed record ReferenceLevelSummary(
    [property: Description("Whether a reference level is loaded now.")] bool Loaded,
    [property: Description("The file of the level project, or null when none is loaded.")] string? Path);

/// <summary>What <c>wad.info</c> answers.</summary>
/// <param name="Area">The wad that was asked about: <c>destination</c> or <c>source</c>.</param>
/// <param name="Loaded">Whether a wad is open.</param>
/// <param name="File">The file of the wad, or <see langword="null"/> when it has none.</param>
/// <param name="GameVersion">The game version of the wad, or <see langword="null"/> when none is open.</param>
/// <param name="HasUnsavedChanges">Whether the destination has changes that are not saved (always false for the source).</param>
/// <param name="Moveables">The number of moveables.</param>
/// <param name="Statics">The number of static meshes.</param>
/// <param name="SpriteSequences">The number of sprite sequences.</param>
public sealed record WadSummary(
    [property: Description("The wad that was asked about: destination or source.")] string Area,
    [property: Description("Whether a wad is open.")] bool Loaded,
    [property: Description("The file of the wad, or null when it has none (a new wad, or a converted legacy file that was not saved yet).")] string? File,
    [property: Description("The game version of the wad (TR1, TR2, TR3, TR4, TR5, TRNG or TombEngine), or null when none is open.")] string? GameVersion,
    [property: Description("Whether the destination has changes that are not saved; always false for the source.")] bool HasUnsavedChanges,
    [property: Description("The number of moveables.")] int Moveables,
    [property: Description("The number of static meshes.")] int Statics,
    [property: Description("The number of sprite sequences.")] int SpriteSequences);

/// <summary>An object in the answer of <c>objects.list</c>.</summary>
/// <param name="Id">The slot of the object, as the other commands take it.</param>
/// <param name="Name">The name of the slot in the game version of the wad.</param>
/// <param name="Mesh">The name of the mesh of a static, or <see langword="null"/>.</param>
public sealed record WadObjectSummary(
    [property: Description("The slot of the object, as the other commands take it.")] WadObjectIdArgument Id,
    [property: Description("The name of the slot in the game version of the wad.")] string Name,
    [property: Description("The name of the mesh of a static; left out when there is none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Mesh = null);

/// <summary>What <c>objects.list</c> answers.</summary>
/// <param name="Area">The wad that was asked about.</param>
/// <param name="Objects">The objects of the page: the moveables, then the static meshes, then the sprite sequences, each in the order of its ids.</param>
/// <param name="Total">The number of objects that match the filter.</param>
/// <param name="Offset">The offset of the first object of the page among the matches.</param>
/// <param name="Remaining">The number of matching objects after the page.</param>
public sealed record WadObjectList(
    [property: Description("The wad that was asked about: destination or source.")] string Area,
    [property: Description("The objects of this page: the moveables, then the static meshes, then the sprite sequences, each in the order of its slots.")] IReadOnlyList<WadObjectSummary> Objects,
    [property: Description("The number of objects of the wad that match the filter, on all pages.")] int Total,
    [property: Description("The position of the first object of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching objects after this page; ask again with a larger offset to read them.")] int Remaining);

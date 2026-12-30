using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Reads the event sets of the open level, and lists the functions that their nodes can have. <see cref="AddEventSet"/>, <see cref="ChangeEventSet"/> and <see cref="DeleteEventSet"/> change the sets. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// An extension can bring functions of its own: the Lua files in the folder <c>NodeCatalogs</c> beside its DLL are written like those in the folder <c>TEN Node Catalogs</c> of the program, whose <c>Readme.md</c> says how. Their nodes are in the
/// editor as long as the extension is on, and a build copies the files to the game with those of the program. The names of the functions must differ from all others, so begin them with the name of the extension. Without the extension, a level
/// keeps the nodes as they are, and the editor names the missing functions when the level is opened and when it is built.
/// </remarks>
public interface ILevelEventSets
{
    /// <summary>
    /// Gets the functions that a node can have: those of the program and those of the extensions that are on. While the extensions start, only those of the program are there; all are there from <see cref="IProgram.Ready"/> on.
    /// </summary>
    IReadOnlyList<NodeFunctionInfo> Functions { get; }

    /// <summary>Reads the event sets with all their nodes.</summary>
    /// <param name="cancellationToken">Cancels a read that waits for the UI thread.</param>
    /// <returns>A copy of the sets, or <see langword="null"/> when no level is open.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<LevelEventSets?> ReadAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// The event sets of a level.
/// </summary>
/// <param name="Revision">The revision of the level then (<see cref="IOpenLevel.Revision"/>).</param>
/// <param name="Sets">The sets for volumes and then the global ones, each in the order of the level.</param>
public sealed record LevelEventSets(long Revision, IReadOnlyList<LevelEventSet> Sets);

/// <summary>
/// A function that a node can have.
/// </summary>
/// <param name="Name">The name in Lua, without what stands before it in the file.</param>
/// <param name="Title">The name for people.</param>
public sealed record NodeFunctionInfo(string Name, string Title)
{
    /// <summary>Gets the group in the list of the editor.</summary>
    public string Section { get; init; } = string.Empty;

    /// <summary>Gets what it does.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets whether it is for conditions.</summary>
    public bool IsCondition { get; init; }

    /// <summary>Gets its arguments.</summary>
    public IReadOnlyList<NodeArgumentInfo> Arguments { get; init; } = [];

    /// <summary>Gets the events that it is made for (<see cref="LevelEvent.Type"/>).</summary>
    public IReadOnlyList<string> Events { get; init; } = [];
}

/// <summary>
/// An argument of a function for nodes.
/// </summary>
/// <param name="Name">The name.</param>
/// <param name="Type">The type as the catalogs write it, such as <c>Numerical</c>, <c>Boolean</c>, <c>String</c> or <c>Moveables</c>.</param>
/// <param name="Default">The value of a new node, as Lua writes it.</param>
public sealed record NodeArgumentInfo(string Name, string Type, string Default)
{
    /// <summary>Gets what it is for.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Gets what stands in square brackets in the catalog: the names of an <c>Enumeration</c>, whose values are their places, the least and the greatest value of a number with its decimals and its two steps, or what the names in a list have to contain.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];
}

using System;
using System.Collections.Generic;

namespace TombLib.Extensions;

/// <summary>
/// Tells about the engines that levels and wads can be for. It can be used on any thread, and the answers stay the same while the program runs.
/// Only the program implements it, and a later version can add members.
/// </summary>
public interface IEngineCatalog
{
    /// <summary>Gets the engines.</summary>
    IReadOnlyList<EngineInfo> Engines { get; }

    /// <summary>
    /// Gets the slots of wad objects that an engine has a name for, whether a wad has an object in them or not.
    /// </summary>
    /// <param name="engine">The name of the engine (<see cref="EngineInfo.Name"/>).</param>
    /// <returns>The slots, by kind and number. An engine without a list of names has none.</returns>
    /// <exception cref="ArgumentException">There is no such engine.</exception>
    IReadOnlyList<EngineSlot> GetSlots(string engine);
}

/// <summary>
/// An engine.
/// </summary>
/// <param name="Name">The name that levels and wads give, such as <c>TR4</c> or <c>TombEngine</c>. It does not change.</param>
/// <param name="Title">The name for the user.</param>
public sealed record EngineInfo(string Name, string Title)
{
    /// <summary>Gets the most rooms that a level can have, or <see langword="null"/> when no limit is known.</summary>
    public int? MaxRooms { get; init; }

    /// <summary>Gets the most sectors on each side of a room, the walls around it included, or <see langword="null"/> when no limit is known.</summary>
    public int? MaxRoomSize { get; init; }

    /// <summary>Gets the most lights in a room, or <see langword="null"/> when no limit is known.</summary>
    public int? MaxLightsInRoom { get; init; }

    /// <summary>Gets the most moveables in a level, or <see langword="null"/> when no limit is known.</summary>
    public int? MaxMoveables { get; init; }
}

/// <summary>
/// A slot that an engine has a name for.
/// </summary>
/// <param name="Slot">The slot.</param>
/// <param name="Name">The name of the object that belongs into it.</param>
public sealed record EngineSlot(WadSlot Slot, string Name);

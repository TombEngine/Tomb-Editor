#nullable enable

using System.ComponentModel;
using TombLib.LevelData.Analysis.Placeables;

namespace TombEditor.Commands.Placeables;

/// <summary>The arguments of <c>placeables.list</c>: the filters and the page.</summary>
/// <param name="Kind">Only objects of this kind, or <see langword="null"/> for every kind.</param>
/// <param name="Category">Only objects of this category, or <see langword="null"/> for every category.</param>
/// <param name="Name">Only objects whose name or Tomb Engine slot contains this text, or <see langword="null"/> for every name.</param>
/// <param name="IncludeInternal">Whether to list the internal objects as well.</param>
/// <param name="Offset">How many matching objects to skip.</param>
/// <param name="Limit">The most objects to answer.</param>
public sealed record PlaceableListArguments(
    [property: Description("Only objects of this kind: moveable, static or spriteSequence. Without it every kind.")] PlaceableKind? Kind = null,
    [property: Description("Only objects of this category: lara, enemy, pickup, keyItem, puzzleItem, keyHole, puzzleHole, switch, door, trap, vehicle, aiObject, shatterable, internal or other. Without it every category.")] PlaceableCategory? Category = null,
    [property: Description("Only objects whose name or Tomb Engine slot contains this text, ignoring case, for example \"door\" or \"medi\". Without it every name.")] string? Name = null,
    [property: Description("Whether to list the internal objects too: the animations of Lara, mesh swaps and the other objects that the engine uses but that are not placed in rooms. False by default; asking for the category internal lists them as well.")] bool IncludeInternal = false,
    [property: Description("How many matching objects to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its objects.")] int Offset = 0,
    [property: Description("The most objects to answer, from 1 to 200; 50 by default.")] int Limit = PlaceableListArguments.DefaultLimit)
{
    /// <summary>The number of objects that an answer holds when the arguments do not say.</summary>
    public const int DefaultLimit = 50;

    /// <summary>The most objects that one answer holds.</summary>
    public const int MaxLimit = 200;
}

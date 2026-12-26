#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace TombEditor.Commands.LevelStyle;

/// <summary>What <c>level.style</c> answers: the numbers of the level beside those of the sample levels of a style.</summary>
/// <param name="Style">The id of the design guide.</param>
/// <param name="Reading">How to read the numbers.</param>
/// <param name="SampleLevels">How many levels the ranges come from, or <see langword="null"/> when the guide has no numbers.</param>
/// <param name="Rooms">The rooms that were measured.</param>
/// <param name="FlipRooms">The flip rooms, which are left out.</param>
/// <param name="FloorSectors">The sectors of floor.</param>
/// <param name="Numbers">The numbers.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LevelStyleResult(
    [property: Description("The id of the design guide.")] string Style,
    [property: Description("How to read these numbers, and what limits them for this level.")] string Reading,
    [property: Description("How many sample levels the ranges come from, or null when the guide has no numbers: then only the numbers of this level are answered.")] int? SampleLevels,
    [property: Description("How many rooms the numbers come from: the rooms with at least two sectors where Lara can stand on dry ground.")] int Rooms,
    [property: Description("How many flip rooms the level has. They are left out: the level is measured with every flip map off.")] int FlipRooms,
    [property: Description("The sectors of dry floor where Lara can stand, floors on top of each other each on their own.")] int FloorSectors,
    [property: Description("The numbers, always all of them in the same order.")] IReadOnlyList<LevelStyleNumber> Numbers,
    [property: Description("The fingerprint of the values of this answer.")] string Fingerprint);

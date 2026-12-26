#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>A side section of a room (<see cref="RoomTextSection"/>).</summary>
/// <param name="From">The first sector along the cut that the section shows.</param>
/// <param name="To">The last sector along the cut that the section shows.</param>
/// <param name="Cut">Why the section shows less than was asked, or <see langword="null"/> when it shows all of it.</param>
/// <param name="Reading">How to read the grid: where the cut runs, the side it is seen from and the height of a row.</param>
/// <param name="Bottom">The height of the bottom of the lowest row, in clicks relative to the room.</param>
/// <param name="Top">The height of the top of the highest row, in clicks relative to the room.</param>
/// <param name="ClicksPerRow">How many clicks one row of the section spans.</param>
/// <param name="Section">The grid of the section.</param>
/// <param name="Portals">The portals that cover a sector of the cut, in the order of their letters.</param>
public sealed record RoomSectionView(int From, int To, string? Cut, string Reading, int Bottom, int Top, int ClicksPerRow, TextLayer Section, IReadOnlyList<MapPortal> Portals);

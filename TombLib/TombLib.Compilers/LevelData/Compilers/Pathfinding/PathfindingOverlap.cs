#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// An overlap of the enemy pathfinding data: a link between two boxes that an enemy can move along. The engines search from the target back to the enemy, so the overlap lets an enemy step out of
/// <see cref="Box"/> into <see cref="From"/>; the way back takes an overlap of its own, which nearly every pair of boxes has. The overlaps of a box are stored one after the other from
/// <see cref="PathfindingBox.OverlapIndex"/>, and the last one of the list has <see cref="End"/> set.
/// </summary>
/// <param name="From">The index of the box the overlap belongs to.</param>
/// <param name="Box">The index of the box the overlap leads to.</param>
/// <param name="Jump">Whether the boxes are joined by a jump over a gap of one or two sectors.</param>
/// <param name="Monkey">
/// Whether the overlap counts as a monkey swing: both boxes have one, or the last floor probe of the overlap test met a sector with one.
/// </param>
/// <param name="End">Whether this is the last overlap of the list of its box.</param>
public readonly record struct PathfindingOverlap(int From, int Box, bool Jump, bool Monkey, bool End);

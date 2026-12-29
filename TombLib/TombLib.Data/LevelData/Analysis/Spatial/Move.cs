#nullable enable

using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>A move of Lara from a place to the place next to it, or what stops her.</summary>
/// <param name="From">The place she moves from: a sector with a floor she stands on, or a sector of water.</param>
/// <param name="To">The place she gets to, or <see langword="null"/> when a wall is in the way.</param>
/// <param name="Direction">The side of the sector she leaves by, or <see cref="Direction.None"/> for a move up or down through water and for a jump.</param>
/// <param name="Kind">How she moves, or what stops her.</param>
/// <param name="Rise">How much higher the floor she gets to is than the floor she leaves, at the side they share, in world units (negative for a drop).
/// Out of water it is measured from the water surface; through water, between the water floors.</param>
/// <param name="Opening">The least room between floor and ceiling where she passes, in world units.</param>
public sealed record Move(RoomCell From, RoomCell? To, Direction Direction, MoveKind Kind, float Rise, float Opening);

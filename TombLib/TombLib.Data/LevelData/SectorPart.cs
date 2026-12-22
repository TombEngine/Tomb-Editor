#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;

namespace TombLib.LevelData;

/// <summary>
/// The part of a sector that a selection holds: nothing, the whole sector, or one diagonal half of its floor or its ceiling. A half is named by its corner at the right angle, away from the
/// diagonal, and by its surface; the floor and the ceiling split on their own, so their halves are different parts. A half means something only where its surface has a diagonal split.
/// </summary>
/// <remarks>
/// The corner names the triangle by geometry, not by face: which face (<see cref="SectorFace.Floor"/> or <see cref="SectorFace.Floor_Triangle2"/>) holds a half depends on the split, and a
/// half turn of the sector keeps the same corner valid. The <see langword="default"/> value is <see cref="None"/>.
/// </remarks>
public readonly struct SectorPart : IEquatable<SectorPart>
{
    // 0 none, 1 whole, and for a half 2 + corner * 2, plus 1 on the ceiling.
    private readonly byte _code;

    private SectorPart(byte code)
        => _code = code;

    /// <summary>Gets the part of a sector that is not selected.</summary>
    public static SectorPart None => default;

    /// <summary>Gets the whole sector.</summary>
    public static SectorPart Whole => new(1);

    /// <summary>Gets whether the part is nothing.</summary>
    public bool IsNone => _code == 0;

    /// <summary>Gets whether the part is the whole sector.</summary>
    public bool IsWhole => _code == 1;

    /// <summary>Gets whether the part is one diagonal half.</summary>
    public bool IsHalf => _code >= 2;

    /// <summary>Gets the corner of a half at its right angle, away from the diagonal.</summary>
    /// <exception cref="InvalidOperationException">The part is not a half.</exception>
    public SectorEdge Corner => (SectorEdge)((HalfCode() - 2) >> 1);

    /// <summary>Gets the surface of a half: <see cref="SectorVerticalPart.QA"/> for the floor, <see cref="SectorVerticalPart.WS"/> for the ceiling.</summary>
    /// <exception cref="InvalidOperationException">The part is not a half.</exception>
    public SectorVerticalPart Surface => ((HalfCode() - 2) & 1) == 0 ? SectorVerticalPart.QA : SectorVerticalPart.WS;

    /// <summary>Gets the other half of the same surface: the one across the diagonal.</summary>
    /// <exception cref="InvalidOperationException">The part is not a half.</exception>
    public SectorPart OtherHalf => Half((SectorEdge)(((int)Corner + 2) % 4), Surface);

    public static bool operator ==(SectorPart first, SectorPart second)
        => first._code == second._code;

    public static bool operator !=(SectorPart first, SectorPart second)
        => first._code != second._code;

    /// <summary>
    /// Gives a diagonal half of a surface.
    /// </summary>
    /// <param name="corner">The corner of the half at its right angle, away from the diagonal.</param>
    /// <param name="surface">The surface: <see cref="SectorVerticalPart.QA"/> (the floor) or <see cref="SectorVerticalPart.WS"/> (the ceiling).</param>
    /// <returns>The half.</returns>
    public static SectorPart Half(SectorEdge corner, SectorVerticalPart surface)
    {
        if (corner is < SectorEdge.XnZp or > SectorEdge.XnZn)
            throw new ArgumentOutOfRangeException(nameof(corner), corner, "A half is named by one of the four corners of the sector.");

        if (surface is not (SectorVerticalPart.QA or SectorVerticalPart.WS))
            throw new ArgumentOutOfRangeException(nameof(surface), surface, "Only the floor (QA) and the ceiling (WS) have diagonal halves.");

        return new SectorPart((byte)(2 + ((int)corner * 2) + (surface == SectorVerticalPart.WS ? 1 : 0)));
    }

    /// <summary>
    /// Gets whether a sector can hold the part: the whole sector always, a half only while its surface has a diagonal split (a diagonal step or a diagonal wall) whose diagonal leaves the
    /// half's corner at a right angle. A split that was turned by a quarter cuts through that corner, so the half does not exist there.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <returns><see langword="true"/> when the part is the whole sector or a half of the split surface; <see langword="false"/> for <see cref="None"/>.</returns>
    public bool IsValidOn(Sector sector)
    {
        if (!IsHalf)
            return IsWhole;

        DiagonalSplit split = Surface == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;

        // A split names the corner of one half (the split XnZp = 1 names the corner XnZp = 0); that corner and the opposite one are the corners of the two halves.
        return split != DiagonalSplit.None && ((int)split - 1) % 2 == (int)Corner % 2;
    }

    /// <summary>
    /// Gets the half of a surface that the part limits an edit of that surface to.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="surface">The surface that the edit changes.</param>
    /// <returns>
    /// The half, or <see langword="null"/> when the edit takes the whole surface: for the whole sector, a half of the other surface, an extra split (which has no halves), and a half that
    /// the sector cannot hold any more (<see cref="IsValidOn"/>).
    /// </returns>
    public SurfaceHalf? HalfOn(Sector sector, SectorVerticalPart surface)
    {
        if (!IsHalf || Surface != surface || !IsValidOn(sector))
            return null;

        DiagonalSplit split = surface == SectorVerticalPart.QA ? sector.Floor.DiagonalSplit : sector.Ceiling.DiagonalSplit;
        return Corner == split.GetMainCorner() ? SurfaceHalf.Main : SurfaceHalf.Step;
    }

    /// <inheritdoc />
    public bool Equals(SectorPart other)
        => _code == other._code;

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj is SectorPart other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
        => _code;

    /// <inheritdoc />
    public override string ToString()
    {
        if (IsNone)
            return "None";

        if (IsWhole)
            return "Whole";

        return $"Half({Corner}, {(Surface == SectorVerticalPart.QA ? "floor" : "ceiling")})";
    }

    private int HalfCode()
        => IsHalf ? _code : throw new InvalidOperationException("Only a half has a corner and a surface.");
}

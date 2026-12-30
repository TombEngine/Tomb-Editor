#nullable enable

using System.Numerics;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The point where the compilers match vertex colors across portals differently: how the colors of two rooms are blended into the color both give
/// a vertex they share. <see cref="PortalShadeMatcher{TColor}"/> holds what they share.
/// </summary>
/// <typeparam name="TColor">The vertex color of the compiler.</typeparam>
internal abstract class ShadeColorRules<TColor> where TColor : struct
{
    private protected ShadeColorRules() { }

    /// <summary>Blends the color of a vertex of the room beyond a portal with the color a vertex of this room has so far.</summary>
    /// <param name="otherColor">The color of the vertex of the room beyond the portal.</param>
    /// <param name="reference">The color the vertex of this room has so far: its own, or the one an earlier match gave it.</param>
    public abstract TColor Blend(TColor otherColor, TColor reference);

    /// <summary>Gets the light that a vertex color stands for, as <see cref="RoomFaces.Colors"/> holds it: 1 is normal brightness.</summary>
    public abstract Vector3 ToLight(TColor color);

    /// <summary>Gets the vertex color that stands for a light, as near as the compiler can write it. A light from <see cref="ToLight"/> gives its color back.</summary>
    public abstract TColor FromLight(Vector3 light);
}

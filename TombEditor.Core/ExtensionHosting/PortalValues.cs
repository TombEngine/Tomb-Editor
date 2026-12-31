#nullable enable

using System;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads and writes the values of a portal that an extension sees.
/// </summary>
public static class PortalValues
{
    private static readonly (LevelPortalOpacity Value, PortalOpacity Opacity)[] s_opacities =
    [
        (LevelPortalOpacity.None, PortalOpacity.None),
        (LevelPortalOpacity.SolidFaces, PortalOpacity.SolidFaces),
        (LevelPortalOpacity.TraversableFaces, PortalOpacity.TraversableFaces)
    ];

    private static readonly (PortalSide Side, PortalDirection Direction)[] s_sides =
    [
        (PortalSide.Floor, PortalDirection.Floor),
        (PortalSide.Ceiling, PortalDirection.Ceiling),
        (PortalSide.North, PortalDirection.WallPositiveZ),
        (PortalSide.East, PortalDirection.WallPositiveX),
        (PortalSide.South, PortalDirection.WallNegativeZ),
        (PortalSide.West, PortalDirection.WallNegativeX)
    ];

    /// <summary>Reads a portal.</summary>
    /// <param name="portal">The portal.</param>
    /// <returns>Its values.</returns>
    public static LevelPortal Read(PortalInstance portal) => new(
        Array.Find(s_sides, side => side.Direction == portal.Direction).Side,
        Array.Find(s_opacities, opacity => opacity.Opacity == portal.Opacity).Value,
        portal.Effect == PortalEffectType.ClassicMirror ? LevelPortalEffect.Mirror : LevelPortalEffect.None,
        ReadMirrored(portal.Properties));

    /// <summary>Gets the direction of a portal at a side of a room.</summary>
    /// <param name="side">The side.</param>
    /// <returns>The direction.</returns>
    public static PortalDirection GetDirection(PortalSide side)
        => Array.Find(s_sides, pair => pair.Side == side).Direction;

    /// <summary>Tells whether a change gives a portal other values than it has.</summary>
    /// <param name="change">The change.</param>
    /// <param name="portal">The portal.</param>
    /// <returns><see langword="true"/> when a value differs.</returns>
    public static bool Differ(PortalChange change, PortalInstance portal)
    {
        LevelPortal now = Read(portal);

        return now != now with { Opacity = change.Opacity ?? now.Opacity, Effect = change.Effect ?? now.Effect, Mirrored = change.Mirrored ?? now.Mirrored };
    }

    /// <summary>Writes the values that a change gives.</summary>
    /// <param name="change">The change.</param>
    /// <param name="portal">The portal.</param>
    public static void Write(PortalChange change, PortalInstance portal)
    {
        if (change.Opacity is { } opacity)
            portal.Opacity = Array.Find(s_opacities, pair => pair.Value == opacity).Opacity;

        if (change.Effect is { } effect)
            portal.Effect = effect == LevelPortalEffect.Mirror ? PortalEffectType.ClassicMirror : PortalEffectType.None;

        if (change.Mirrored is not { } mirrored)
            return;

        // A new object, because a copy of a portal, such as the one of a flip room, can share the old one with it.
        portal.Properties = new PortalProperties
        {
            ReflectLara = mirrored.HasFlag(MirrorContents.Lara),
            ReflectMoveables = mirrored.HasFlag(MirrorContents.Moveables),
            ReflectStatics = mirrored.HasFlag(MirrorContents.Statics),
            ReflectSprites = mirrored.HasFlag(MirrorContents.Sprites),
            ReflectLights = mirrored.HasFlag(MirrorContents.Lights)
        };
    }

    private static MirrorContents ReadMirrored(PortalProperties properties)
        => (properties.ReflectLara ? MirrorContents.Lara : 0)
            | (properties.ReflectMoveables ? MirrorContents.Moveables : 0)
            | (properties.ReflectStatics ? MirrorContents.Statics : 0)
            | (properties.ReflectSprites ? MirrorContents.Sprites : 0)
            | (properties.ReflectLights ? MirrorContents.Lights : 0);
}

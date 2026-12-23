#nullable enable

using System.Collections.Generic;
using System.Numerics;
using System.Threading;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// Gives the vertices that two rooms share at a portal one color, so the light does not jump where the rooms meet. Each vertex of a room in the box
/// of a portal (grown by one unit on its upper side, which reaches the geometry of the rooms whose portal lies one unit into the wall or above the
/// ceiling) is marked as on the portal; where it coincides with a vertex of the room beyond, the two colors are blended by the rules of the compiler.
/// Rooms set to not interpolate are left alone, solid portals only match in rooms set to interpolate, and a water room and a dry room match only when
/// one of them is set to interpolate. Flipped rooms are matched after the base rooms: a flipped room takes the color its base room gave a vertex shared
/// with a room that is not flipped, instead of blending again.
/// </summary>
/// <typeparam name="TColor">The vertex color of the compiler.</typeparam>
internal sealed class PortalShadeMatcher<TColor> where TColor : struct
{
    private readonly ShadeColorRules<TColor> _rules;
    private readonly Dictionary<ShadeMatchSignature, TColor> _colors = new();

    public PortalShadeMatcher(ShadeColorRules<TColor> rules)
        => _rules = rules;

    /// <summary>Matches the colors of every room, first between the rooms that are not flipped, then for the flipped rooms.</summary>
    /// <param name="rooms">The compiled rooms, in the order whose indices the portals and flip pairs name.</param>
    /// <param name="cancellationToken">Stops the matching between two rooms.</param>
    public void Match(IReadOnlyList<ShadeMatchRoom<TColor>> rooms, CancellationToken cancellationToken = default)
    {
        for (int flipped = 0; flipped <= 1; flipped++)
        {
            foreach (ShadeMatchRoom<TColor> room in rooms)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Match(rooms, room, flipped == 1);
            }
        }
    }

    /// <summary>Gets the color the matching gave a vertex of a room, if it gave one.</summary>
    public bool TryGetColor(ShadeMatchRoom<TColor> room, int vertex, out TColor color)
        => _colors.TryGetValue(SignatureOf(room, room.Positions[vertex]), out color);

    // The alternate group and the water flag are part of the signature, so a matched color goes only to the rooms of the same flip state and medium.
    private static ShadeMatchSignature SignatureOf(ShadeMatchRoom<TColor> room, Vector3 position) => new()
    {
        IsWater = room.IsWater,
        AlternateGroup = room.AlternateKind == AlternateKind.AlternateRoom ? room.AlternateGroup : -1,
        Position = new VectorInt3((int)position.X + room.X, (int)position.Y, (int)position.Z + room.Z)
    };

    private void Match(IReadOnlyList<ShadeMatchRoom<TColor>> rooms, ShadeMatchRoom<TColor> room, bool flipped)
    {
        if (room.InterpolationMode == RoomLightInterpolationMode.NoInterpolate)
            return;

        foreach (ShadeMatchPortal portal in room.Portals)
        {
            if (portal.Opacity == PortalOpacity.SolidFaces && room.InterpolationMode != RoomLightInterpolationMode.Interpolate)
                continue;

            ShadeMatchRoom<TColor> otherRoom = rooms[portal.AdjoiningRoom];

            // Winroomedit swapped every flipped room with its counterpart; here each portal decides. Without flipping, normal rooms and base rooms
            // match each other. Flipped, a flipped room matches flipped rooms of its own alternate group, normal rooms and base rooms; a base room
            // beyond the portal stands for its flipped room when that is of the same group.
            if (!flipped)
            {
                if (room.AlternateKind == AlternateKind.AlternateRoom || otherRoom.AlternateKind == AlternateKind.AlternateRoom)
                    continue;
            }
            else
            {
                if (otherRoom.AlternateKind == AlternateKind.BaseRoom && rooms[otherRoom.AlternateRoom].AlternateGroup == room.AlternateGroup)
                    otherRoom = rooms[otherRoom.AlternateRoom];

                if (room.AlternateKind != AlternateKind.AlternateRoom ||
                    (otherRoom.AlternateKind == AlternateKind.AlternateRoom && room.AlternateGroup != otherRoom.AlternateGroup))
                {
                    continue;
                }
            }

            if (otherRoom.InterpolationMode == RoomLightInterpolationMode.NoInterpolate)
                continue;

            // TRLE did not match a water room with a dry room; the interpolation mode of either room can ask for it.
            bool isWaterAndDryPair = room.IsWater ^ otherRoom.IsWater;

            if (isWaterAndDryPair &&
                room.InterpolationMode != RoomLightInterpolationMode.Interpolate &&
                otherRoom.InterpolationMode != RoomLightInterpolationMode.Interpolate)
            {
                continue;
            }

            MatchVertices(room, otherRoom, portal, flipped);
        }
    }

    private void MatchVertices(ShadeMatchRoom<TColor> room, ShadeMatchRoom<TColor> otherRoom, ShadeMatchPortal portal, bool flipped)
    {
        IReadOnlyList<VectorInt3> corners = portal.Corners;

        int x1 = corners[0].X;
        int y1 = corners[0].Y;
        int z1 = corners[0].Z;

        int x2 = x1 + 1;
        int y2 = y1 + 1;
        int z2 = z1 + 1;

        for (int i = 1; i < 4; i++)
        {
            if (corners[i].X < x1)
                x1 = corners[i].X;
            else if (corners[i].X > x2)
                x2 = corners[i].X + 1;

            if (corners[i].Y < y1)
                y1 = corners[i].Y;
            else if (corners[i].Y > y2)
                y2 = corners[i].Y + 1;

            if (corners[i].Z < z1)
                z1 = corners[i].Z;
            else if (corners[i].Z > z2)
                z2 = corners[i].Z + 1;
        }

        for (int i = 0; i < room.Positions.Length; i++)
        {
            Vector3 position = room.Positions[i];

            bool inBox = position.X >= x1 && position.X <= x2 && position.Y >= y1 && position.Y <= y2 && position.Z >= z1 && position.Z <= z2;

            if (!inBox)
                continue;

            room.OnPortal[i] = true;
            ShadeMatchSignature signature = SignatureOf(room, position);

            for (int j = 0; j < otherRoom.Positions.Length; j++)
            {
                bool isPresentInLookup = _colors.TryGetValue(signature, out TColor reference);

                if (!isPresentInLookup)
                    reference = room.Colors[i];

                Vector3 otherPosition = otherRoom.Positions[j];

                bool coincides = room.X + position.X == otherRoom.X + otherPosition.X &&
                                 position.Y == otherPosition.Y &&
                                 room.Z + position.Z == otherRoom.Z + otherPosition.Z;

                if (!coincides)
                    continue;

                TColor newColor;

                // A flipped room does not blend with a room that is not flipped: it takes the color its base room has there, so the vertex does not
                // end half way between two transitions.
                if (flipped && otherRoom.AlternateKind != AlternateKind.AlternateRoom)
                {
                    var baseSignature = new ShadeMatchSignature { IsWater = signature.IsWater, AlternateGroup = -1, Position = signature.Position };

                    if (!_colors.TryGetValue(baseSignature, out newColor))
                        newColor = otherRoom.Colors[j];
                }
                else
                {
                    newColor = _rules.Blend(otherRoom.Colors[j], reference);
                }

                if (!isPresentInLookup)
                    _colors.TryAdd(signature, newColor);
                else
                    _colors[signature] = newColor;
            }
        }
    }
}

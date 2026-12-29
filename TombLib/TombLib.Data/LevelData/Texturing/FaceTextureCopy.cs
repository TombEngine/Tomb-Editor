#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// Copies the textures of the faces of one sector to another one and leaves its shape as it is. Only what the source draws is copied, and only to what the target draws; every other face keeps
/// its texture.
/// </summary>
/// <remarks>
/// <para>
/// A wall gets the texture of the wall of the same name, whatever the heights are. Where one of the two is a triangle and the other one is not, or is a triangle of another outline, the texture is
/// laid over the wall as a fill does it, and the face shows its part of it. A floor or a ceiling can be one quad in one sector and two triangles in the other one, or be cut along the other
/// diagonal. The texture is then laid over the whole sector, and each face shows its part of it, as after a fill with the texture.
/// </para>
/// <para>
/// The corners of the texture of a floor or a ceiling belong to corners of the sector (<see cref="SectorEdge"/> counts them around the sector): the first corner of a quad lies at the last one of
/// the sector, and the second corner of a triangle at its right angle.
/// </para>
/// <para>
/// A triangle shows only a part of a texture. Laid over a face of another shape, it stays in the rectangle of that part, so no neighboring tile gets into it and an animated tile stays animated.
/// Where a turned triangle would continue beyond the rectangle, its corners are turned back until the texture fits. A part of a slanted picture fits in no turn. A triangle keeps it as it is, but a
/// quad would pinch it. The quad gets the continued picture instead, or all of the rectangle where the picture ends before. Two triangles of a floor or a ceiling that show one picture together
/// always keep to that picture.
/// </para>
/// </remarks>
public static class FaceTextureCopy
{
    private const int CornerCount = 4;
    private const float RoundingMargin = 0.25f;

    /// <summary>Gets the textured faces that a room draws in a sector.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <returns>The faces, in the order of their names. A face that kept only the area of a texture that was taken away has none.</returns>
    public static IReadOnlyList<DrawnFaceTexture> Read(Room room, int x, int z)
    {
        var faces = new List<DrawnFaceTexture>();

        foreach ((SectorFace face, TextureArea texture) in room.Sectors[x, z].GetFaceTextures().OrderBy(static entry => entry.Key))
        {
            if (texture.Texture is not null && room.Drawn.TryGet(new FaceId(x, z, face), out RoomFace drawn))
                faces.Add(new DrawnFaceTexture(face, drawn.Shape, GetHalfCorner(room, x, z, drawn, face), GetWallTriangle(room, drawn, face), texture));
        }

        return faces;
    }

    /// <summary>Adds to a plan what a sector gets from the faces of another one. Nothing changes yet.</summary>
    /// <param name="plan">The plan of the copy.</param>
    /// <param name="source">The faces to copy (<see cref="Read"/>). A face whose texture the level does not have has the <see cref="UnknownTexture"/>.</param>
    /// <param name="room">The room of the target, with its geometry built.</param>
    /// <param name="x">The target on X.</param>
    /// <param name="z">The target on Z.</param>
    public static void Plan(FaceTexturePlan plan, IReadOnlyList<DrawnFaceTexture> source, Room room, int x, int z)
    {
        foreach (DrawnFaceTexture copied in source.Where(static copied => copied.Face.IsWall()))
        {
            if (!room.Drawn.TryGet(new FaceId(x, z, copied.Face), out RoomFace drawn))
                plan.NotDrawn++;
            else if (copied.Texture.Texture is UnknownTexture)
                plan.WithoutTexture++;
            else
                Write(plan, room, new SectorFaceIdentity(x, z, copied.Face), FitWall(copied, room, x, z, drawn));
        }

        PlanSurface(plan, [.. source.Where(static copied => copied.Face.IsFloor())], room, x, z, SectorFace.Floor, SectorFace.Floor_Triangle2);
        PlanSurface(plan, [.. source.Where(static copied => copied.Face.IsCeiling())], room, x, z, SectorFace.Ceiling, SectorFace.Ceiling_Triangle2);
    }

    /// <summary>Gives the faces of a room the textures of a plan. The geometry and the light of the room need no new build.</summary>
    /// <param name="room">The room that the plan was made for.</param>
    /// <param name="plan">The plan.</param>
    public static void Apply(Room room, FaceTexturePlan plan)
    {
        foreach ((SectorFaceIdentity face, TextureArea texture) in plan.Writes)
        {
            Sector sector = room.Sectors[face.Position.X, face.Position.Y];

            sector.SetFaceTexture(face.Face, texture);
            room.Drawn.SetTexture(new FaceId(face), sector.GetFaceTexture(face.Face));
        }
    }

    private static void PlanSurface(FaceTexturePlan plan, IReadOnlyList<DrawnFaceTexture> source, Room room, int x, int z, SectorFace first, SectorFace second)
    {
        if (source.Count == 0)
            return;

        var used = new HashSet<SectorFace>();
        bool isWhole = false;
        int writesBefore = plan.Writes.Count;
        bool isOnePicture = source.Count == 2 && ShowTheSame(source[0], source[1], static copied => GetSectorCorners(copied.Texture, copied.HalfCorner));

        foreach (SectorFace face in (SectorFace[])[first, second])
        {
            if (!room.Drawn.TryGet(new FaceId(x, z, face), out RoomFace drawn))
                continue;

            isWhole |= drawn.Shape == FaceShape.Quad;

            if (WriteSurface(plan, source, isOnePicture, room, new SectorFaceIdentity(x, z, face), GetHalfCorner(room, x, z, drawn, face)) is { } taken)
                used.Add(taken);
        }

        // The second triangle of a quad is not drawn. It gets its part of a new texture too, so that the texture stays when a corner of the sector is moved later.
        if (isWhole && plan.Writes.Count > writesBefore)
        {
            SectorSurface surface = first == SectorFace.Floor ? room.Sectors[x, z].Floor : room.Sectors[x, z].Ceiling;
            _ = WriteSurface(plan, source, isOnePicture, room, new SectorFaceIdentity(x, z, second), surface.SplitDirectionIsXEqualsZ ? SectorEdge.XnZp : SectorEdge.XnZn);
        }

        foreach (DrawnFaceTexture copied in source)
        {
            if (used.Contains(copied.Face))
            {
                if (copied.Texture.Texture is UnknownTexture)
                    plan.WithoutTexture++;
            }
            else if (!isWhole || !source.Any(other => used.Contains(other.Face) && (isOnePicture || ShowTheSame(copied, other, static face => LayOverSector(face, isOnePicture: false, isTargetWhole: true)))))
            {
                plan.NotDrawn++;
            }
        }
    }

    // Returns the copied face that the target takes its texture from, also when the level does not have that texture.
    private static SectorFace? WriteSurface(FaceTexturePlan plan, IReadOnlyList<DrawnFaceTexture> source, bool isOnePicture, Room room, SectorFaceIdentity target, SectorEdge? halfCorner)
    {
        if (Pick(source, target.Face, halfCorner) is not { } copied)
            return null;

        if (copied.Texture.Texture is not UnknownTexture)
            Write(plan, room, target, FitSurface(copied, isOnePicture, halfCorner));

        return copied.Face;
    }

    // A triangle takes the texture of the same triangle, or of the quad. Where the other sector is cut along the other diagonal, each triangle lies half on both, so the names decide.
    private static DrawnFaceTexture? Pick(IReadOnlyList<DrawnFaceTexture> source, SectorFace face, SectorEdge? halfCorner)
    {
        if (halfCorner is not { } corner)
            return source[0];

        foreach (DrawnFaceTexture copied in source)
        {
            if (copied.HalfCorner is null || copied.HalfCorner == corner)
                return copied;
        }

        if (source.Any(copied => copied.HalfCorner == Turn(corner, 2)))
            return null;

        return source.Any(copied => copied.Face == face) ? source.First(copied => copied.Face == face) : source[0];
    }

    private static void Write(FaceTexturePlan plan, Room room, SectorFaceIdentity face, in TextureArea texture)
    {
        if (room.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face) != texture)
            plan.Add(face, texture);
    }

    private static TextureArea FitSurface(in DrawnFaceTexture copied, bool isOnePicture, SectorEdge? halfCorner)
    {
        if (copied.HalfCorner == halfCorner || LayOverSector(copied, isOnePicture, isTargetWhole: halfCorner is null) is not { } corners)
            return copied.Texture;

        TextureArea texture = copied.Texture;

        if (halfCorner is { } corner)
        {
            texture.TexCoord0 = corners[(int)Turn(corner, 3)];
            texture.TexCoord1 = corners[(int)corner];
            texture.TexCoord2 = corners[(int)Turn(corner, 1)];
            texture.TexCoord3 = texture.TexCoord2;
        }
        else
        {
            for (int i = 0; i < CornerCount; i++)
                texture.SetTexCoord((i + 1) % CornerCount, corners[i]);
        }

        texture.ClampToBounds();

        // A part without an area would make the face invisible.
        return texture.TextureIsDegenerate ? copied.Texture : texture;
    }

    // Gets the point of the texture at each corner of the sector, or null where a triangle has to keep its area.
    private static Vector2[]? LayOverSector(in DrawnFaceTexture copied, bool isOnePicture, bool isTargetWhole)
    {
        SectorEdge? halfCorner = copied.HalfCorner;
        Vector2[] corners = GetSectorCorners(copied.Texture, halfCorner);

        if (halfCorner is null || isOnePicture)
            return corners;

        Vector2[]? inside = ContinueInside(copied.Texture, texture => GetSectorCorners(texture, halfCorner));

        if (inside is not null || !isTargetWhole)
            return inside;

        return AreInPicture(corners, copied.Texture) ? corners : GetRectangle(copied.Texture, corners);
    }

    // Continues the texture of a triangle at the corner of the sector that it does not have.
    private static Vector2[] GetSectorCorners(TextureArea texture, SectorEdge? halfCorner)
    {
        var corners = new Vector2[CornerCount];

        if (halfCorner is { } corner)
        {
            corners[(int)Turn(corner, 3)] = texture.TexCoord0;
            corners[(int)corner] = texture.TexCoord1;
            corners[(int)Turn(corner, 1)] = texture.TexCoord2;
            corners[(int)Turn(corner, 2)] = texture.TexCoord0 + texture.TexCoord2 - texture.TexCoord1;
        }
        else
        {
            for (int i = 0; i < CornerCount; i++)
                corners[i] = texture.GetTexCoord((i + 1) % CornerCount);
        }

        return corners;
    }

    // Lays a triangle over a whole face so that all four points stay in the rectangle of the triangle: as it is, or else with its corners turned.
    private static Vector2[]? ContinueInside(TextureArea triangle, params Func<TextureArea, Vector2[]>[] ways)
    {
        Rectangle2 rectangle = triangle.GetRect(true);

        for (int turns = 0; turns < 3; turns++)
        {
            if (ways.Select(layOver => layOver(triangle)).FirstOrDefault(corners => AreInside(corners, rectangle)) is { } fitting)
                return fitting;

            triangle.Rotate(1, isTriangle: true);
        }

        return null;
    }

    private static bool AreInPicture(Vector2[] points, in TextureArea texture)
        => texture.TextureIsUnavailable || AreInside(points, new Rectangle2(0.0f, 0.0f, texture.Texture.Image.Width, texture.Texture.Image.Height));

    private static bool AreInside(Vector2[] points, Rectangle2 rectangle)
        => points.All(point => Vector2.Distance(point, Vector2.Clamp(point, rectangle.Start, rectangle.End)) <= RoundingMargin);

    // Gets all of the rectangle that a triangle shows a part of, turned and mirrored as the continued picture is: each corner of the picture gets a corner of the rectangle near to it.
    private static Vector2[] GetRectangle(in TextureArea triangle, Vector2[] picture)
    {
        Rectangle2 rectangle = triangle.GetRect(true);
        Vector2[] corners = [new(rectangle.X0, rectangle.Y1), rectangle.Start, new(rectangle.X1, rectangle.Y0), rectangle.End];

        return Enumerable.Range(0, 2 * CornerCount)
            .Select(turn => Enumerable.Range(0, CornerCount).Select(i => corners[(turn + (turn < CornerCount ? i : CornerCount - i)) % CornerCount]).ToArray())
            .MinBy(turned => turned.Zip(picture).Sum(static pair => Vector2.DistanceSquared(pair.First, pair.Second)))!;
    }

    // Two triangles that are parts of one texture look like one quad with it.
    private static bool ShowTheSame(in DrawnFaceTexture copied, in DrawnFaceTexture other, Func<DrawnFaceTexture, Vector2[]?> layOver)
    {
        const float tolerance = 0.01f;

        return copied.Texture.Texture == other.Texture.Texture && copied.Texture.BlendMode == other.Texture.BlendMode && copied.Texture.DoubleSided == other.Texture.DoubleSided
            && layOver(copied) is { } corners && layOver(other) is { } otherCorners && corners.Zip(otherCorners).All(static pair => Vector2.Distance(pair.First, pair.Second) < tolerance);
    }

    // The corners of a triangle do not lie where those of a quad or of another triangle do, so the texture would be turned or smeared as it is.
    private static TextureArea FitWall(in DrawnFaceTexture copied, Room room, int x, int z, in RoomFace drawn)
    {
        TextureArea texture = copied.Texture;

        if (texture.TextureIsInvisible || copied.WallTriangle == GetWallTriangle(room, drawn, copied.Face))
            return texture;

        TextureArea fitted = texture;

        // A wall that became a triangle later still has the four corners of the texture of the quad.
        if (texture.TextureIsTriangle && copied.WallTriangle is { HasEdge: true } triangle)
            fitted = LayOverWall(texture, triangle, room.Drawn, drawn);
        else if (drawn.Shape == FaceShape.Triangle)
            _ = FaceTextureFit.TryFit(room, new VectorInt2(x, z), copied.Face, texture, uvFixer: true, autocorrectCeiling: false, out fitted);

        return fitted.TextureIsDegenerate ? texture : fitted;
    }

    // Gives each corner of the target the point that the texture of a triangle has at its place, when it is laid over the whole wall.
    private static TextureArea LayOverWall(TextureArea texture, WallTriangle triangle, RoomFaces faces, in RoomFace target)
    {
        float[] heights = WallTriangle.GetHeights(faces, target);
        WallTriangle? targetTriangle = target.Shape == FaceShape.Triangle ? WallTriangle.Of(faces, target) : null;
        Vector2[] points = GetPoints(GetWallCorners(texture, triangle));

        if (!AreInside(points, texture.GetRect(true)))
        {
            Vector2[]? wall = ContinueInside(texture, laid => GetWallCorners(laid, triangle));

            if (wall is null && targetTriangle is not null)
                return texture;

            wall ??= FindTile(texture, triangle);

            if (wall is not null)
                points = GetPoints(wall);
            else if (!AreInPicture(points, texture))
                points = GetPoints(GetRectangle(texture, GetWallCorners(texture, triangle)));
        }

        for (int i = 0; i < CornerCount; i++)
            texture.SetTexCoord(i, points[i]);

        texture.ClampToBounds();

        return texture;

        Vector2[] GetPoints(Vector2[] wall) => [.. Enumerable.Range(0, CornerCount).Select(i =>
        {
            int corner = Math.Min(i, heights.Length - 1);
            return IsOnLeft(corner) ? Vector2.Lerp(wall[0], wall[1], heights[corner]) : Vector2.Lerp(wall[3], wall[2], heights[corner]);
        })];

        // Only the tip of a triangle is at its end of the wall. The first two corners of a quad are on the left.
        bool IsOnLeft(int corner)
            => targetTriangle is { } outline ? (outline.HasTipOnLeft ? corner == 0 : corner != 1) : corner < 2;
    }

    // Finds the tile of a triangle whose tip is between the ends of its edge, where the texture was mirrored or is just half of the tile.
    private static Vector2[]? FindTile(TextureArea texture, WallTriangle triangle)
    {
        Rectangle2 rectangle = texture.GetRect(true);
        WallTriangle mirrored = new(triangle.HasTipOnLeft, 1.0f - triangle.Bottom, 1.0f - triangle.Top, 1.0f - triangle.Tip);
        WallTriangle low = new(triangle.HasTipOnLeft, 1.0f, 0.0f, 0.0f);

        bool isHalf = texture.TexCoords.All(point => IsAtEnd(point.X, rectangle.X0, rectangle.X1) && IsAtEnd(point.Y, rectangle.Y0, rectangle.Y1));

        return isHalf
            ? ContinueInside(texture, laid => GetWallCorners(laid, low), laid => GetWallCorners(laid, low with { Tip = 1.0f }))
            : ContinueInside(texture, laid => GetWallCorners(laid, mirrored));

        static bool IsAtEnd(float value, float start, float end)
            => Math.Min(value - start, end - value) <= RoundingMargin;
    }

    // Continues the texture of a triangle over the whole wall. The corners are in the order of those of a quad.
    private static Vector2[] GetWallCorners(TextureArea texture, WallTriangle triangle)
    {
        (Vector2 tip, Vector2 top) = triangle.HasTipOnLeft ? (texture.TexCoord0, texture.TexCoord1) : (texture.TexCoord1, texture.TexCoord0);
        Vector2 up = (top - texture.TexCoord2) / (triangle.Top - triangle.Bottom);

        // The points at the lowest height of the wall, at each end of it.
        Vector2 belowEdge = texture.TexCoord2 - up * triangle.Bottom;
        Vector2 belowTip = tip - up * triangle.Tip;
        (Vector2 left, Vector2 right) = triangle.HasTipOnLeft ? (belowTip, belowEdge) : (belowEdge, belowTip);

        return [left, left + up, right + up, right];
    }

    private static WallTriangle? GetWallTriangle(Room room, in RoomFace drawn, SectorFace face)
        => face.IsWall() && drawn.Shape == FaceShape.Triangle ? WallTriangle.Of(room.Drawn, drawn) : null;

    // The second corner of a triangle is the one at its right angle.
    private static SectorEdge? GetHalfCorner(Room room, int x, int z, in RoomFace drawn, SectorFace face)
    {
        if (face.IsWall() || drawn.Shape != FaceShape.Triangle)
            return null;

        Vector3 corner = room.Drawn.SectorPositionOf(room.Drawn.Corner(drawn, 1));
        bool isPositiveX = corner.X > (x + 0.5f) * Level.SectorSizeUnit;
        bool isPositiveZ = corner.Z > (z + 0.5f) * Level.SectorSizeUnit;

        return (isPositiveX, isPositiveZ) switch
        {
            (false, true) => SectorEdge.XnZp,
            (true, true) => SectorEdge.XpZp,
            (true, false) => SectorEdge.XpZn,
            (false, false) => SectorEdge.XnZn
        };
    }

    private static SectorEdge Turn(SectorEdge corner, int steps)
        => (SectorEdge)(((int)corner + steps) % CornerCount);
}

#nullable enable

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
/// A wall gets the texture of the wall of the same name, whatever the heights are. A floor or a ceiling can be one quad in one sector and two triangles in the other one, or be cut along the other
/// diagonal. The texture is then laid over the whole sector, and each face shows its part of it, as after a fill with the texture.
/// </para>
/// <para>
/// The corners of the texture of a floor or a ceiling belong to corners of the sector (<see cref="SectorEdge"/> counts them around the sector): the first corner of a quad lies at the last one of
/// the sector, and the second corner of a triangle at its right angle.
/// </para>
/// </remarks>
public static class FaceTextureCopy
{
    private const int CornerCount = 4;

    /// <summary>Gets the textured faces that a room draws in a sector.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <returns>The faces, in the order of their names.</returns>
    public static IReadOnlyList<DrawnFaceTexture> Read(Room room, int x, int z)
    {
        var faces = new List<DrawnFaceTexture>();

        foreach ((SectorFace face, TextureArea texture) in room.Sectors[x, z].GetFaceTextures().OrderBy(static entry => entry.Key))
        {
            if (room.Drawn.TryGet(new FaceId(x, z, face), out RoomFace drawn))
                faces.Add(new DrawnFaceTexture(face, drawn.Shape, GetHalfCorner(room, x, z, drawn, face), texture));
        }

        return faces;
    }

    /// <summary>Adds to a plan what a sector gets from the faces of another one. Nothing changes yet.</summary>
    /// <param name="plan">The plan of the copy.</param>
    /// <param name="source">The faces to copy (<see cref="Read"/>). A face whose texture the level does not have has no <see cref="TextureArea.Texture"/>.</param>
    /// <param name="room">The room of the target, with its geometry built.</param>
    /// <param name="x">The target on X.</param>
    /// <param name="z">The target on Z.</param>
    public static void Plan(FaceTexturePlan plan, IReadOnlyList<DrawnFaceTexture> source, Room room, int x, int z)
    {
        foreach (DrawnFaceTexture copied in source.Where(static copied => copied.Face.IsWall()))
        {
            if (!room.Drawn.TryGet(new FaceId(x, z, copied.Face), out RoomFace drawn))
                plan.NotDrawn++;
            else if (copied.Texture.Texture is null)
                plan.WithoutTexture++;
            else
                Write(plan, room, new SectorFaceIdentity(x, z, copied.Face), FitWall(copied, room, x, z, drawn.Shape));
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

        foreach (SectorFace face in (SectorFace[])[first, second])
        {
            if (!room.Drawn.TryGet(new FaceId(x, z, face), out RoomFace drawn))
                continue;

            isWhole |= drawn.Shape == FaceShape.Quad;

            if (WriteSurface(plan, source, room, new SectorFaceIdentity(x, z, face), GetHalfCorner(room, x, z, drawn, face)) is { } taken)
                used.Add(taken);
        }

        // The second triangle of a quad is not drawn. It gets its part of a new texture too, so that the texture stays when a corner of the sector is moved later.
        if (isWhole && plan.Writes.Count > writesBefore)
        {
            SectorSurface surface = first == SectorFace.Floor ? room.Sectors[x, z].Floor : room.Sectors[x, z].Ceiling;
            _ = WriteSurface(plan, source, room, new SectorFaceIdentity(x, z, second), surface.SplitDirectionIsXEqualsZ ? SectorEdge.XnZp : SectorEdge.XnZn);
        }

        foreach (DrawnFaceTexture copied in source)
        {
            if (used.Contains(copied.Face))
            {
                if (copied.Texture.Texture is null)
                    plan.WithoutTexture++;
            }
            else if (!isWhole || !source.Any(other => used.Contains(other.Face) && ShowTheSame(copied, other)))
            {
                plan.NotDrawn++;
            }
        }
    }

    // Returns the copied face that the target takes its texture from, also when the level does not have that texture.
    private static SectorFace? WriteSurface(FaceTexturePlan plan, IReadOnlyList<DrawnFaceTexture> source, Room room, SectorFaceIdentity target, SectorEdge? halfCorner)
    {
        if (Pick(source, target.Face, halfCorner) is not { } copied)
            return null;

        if (copied.Texture.Texture is not null)
            Write(plan, room, target, FitSurface(copied, halfCorner));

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

    private static TextureArea FitSurface(in DrawnFaceTexture copied, SectorEdge? halfCorner)
    {
        if (copied.HalfCorner == halfCorner)
            return copied.Texture;

        Vector2[] corners = LayOverSector(copied);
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

    // Gets the point of the texture at each corner of the sector. That of the corner that a triangle does not have continues the texture.
    private static Vector2[] LayOverSector(in DrawnFaceTexture copied)
    {
        var corners = new Vector2[CornerCount];
        TextureArea texture = copied.Texture;

        if (copied.HalfCorner is { } corner)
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

    // Two triangles that are parts of one texture look like one quad with it.
    private static bool ShowTheSame(in DrawnFaceTexture copied, in DrawnFaceTexture other)
    {
        const float tolerance = 0.01f;

        return copied.Texture.Texture == other.Texture.Texture && copied.Texture.BlendMode == other.Texture.BlendMode && copied.Texture.DoubleSided == other.Texture.DoubleSided
            && LayOverSector(copied).Zip(LayOverSector(other)).All(static pair => Vector2.Distance(pair.First, pair.Second) < tolerance);
    }

    // The corners of a triangle do not lie where those of a quad do, so the texture of a quad would be turned on it.
    private static TextureArea FitWall(in DrawnFaceTexture copied, Room room, int x, int z, FaceShape shape)
    {
        bool becomesTriangle = copied.Shape == FaceShape.Quad && shape == FaceShape.Triangle && !copied.Texture.TextureIsInvisible;

        return becomesTriangle && FaceTextureFit.TryFit(room, new VectorInt2(x, z), copied.Face, copied.Texture, uvFixer: true, autocorrectCeiling: false, out TextureArea fitted)
            && !fitted.TextureIsDegenerate ? fitted : copied.Texture;
    }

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

using System.Globalization;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// A deterministic text form of the geometry of the rooms of a level (<see cref="RoomFaces"/>): every face in the order of the names
/// with its shape and its triangles (positions, the normal that the lighting uses, editor UVs and texture), the colors of the vertices by position,
/// and the counts that <see cref="RoomGeometryStatisticsExtensions.GetGeometryStatistics"/> gives. Floats are written so that they read back to the same value.
/// </summary>
internal static class RoomGeometryDump
{
    /// <summary>Writes the geometry of every room of a level, in the order of the room slots.</summary>
    /// <param name="level">The level, with the geometry of its rooms built.</param>
    public static string Create(Level level)
    {
        var text = new StringBuilder();

        for (int slot = 0; slot < level.Rooms.Length; slot++)
        {
            Room? room = level.Rooms[slot];

            if (room is not null)
                AppendRoom(text, slot, room);
        }

        return text.ToString();
    }

    /// <summary>Writes the geometry of one room.</summary>
    /// <param name="text">The text to append to.</param>
    /// <param name="slot">The slot of the room in its level.</param>
    /// <param name="room">The room, with its geometry built.</param>
    public static void AppendRoom(StringBuilder text, int slot, Room room)
    {
        RoomFaces faces = room.Drawn;

        room.GetGeometryStatistics(out int statisticVertices, out int statisticFaces);

        text.Append("== Room ").Append(slot).Append(' ').Append(room.Name)
            .Append(" size=").Append(room.NumXSectors).Append('x').Append(room.NumZSectors)
            .Append(" position=").Append(Invariant.I(room.Position.X)).Append(',').Append(Invariant.I(room.Position.Y)).Append(',').Append(Invariant.I(room.Position.Z))
            .AppendLine(" ==");
        text.Append("statistics: vertices=").Append(statisticVertices).Append(" faces=").Append(statisticFaces).AppendLine();
        text.Append("geometry: vertices=").Append(faces.Positions.Count)
            .Append(" triangles=").Append(faces.GetTriangles().Count())
            .Append(" double-sided=").Append(faces.GetTriangles().Count(triangle => faces.TextureOf(triangle.Face).DoubleSided))
            .Append(" positions=").Append(faces.SharedVertices.Count)
            .Append(" faces=").Append(faces.Faces.Count).AppendLine();

        AppendUncoveredVertices(text, faces);

        foreach (RoomFace face in faces.SortedFaces)
            AppendFace(text, room, face);

        AppendColors(text, faces);
        text.AppendLine();
    }

    /// <summary>
    /// Formats a float so that it reads back to the same value (shortest round-trip form, invariant culture). Negative zero is written as zero: its
    /// sign comes from the order of the operations that gave it, not from the geometry.
    /// </summary>
    /// <param name="value">The value.</param>
    public static string R(float value)
        => (value == 0.0f ? 0.0f : value).ToString("R", CultureInfo.InvariantCulture);

    private static string R(Vector3 value)
        => "(" + R(value.X) + "," + R(value.Y) + "," + R(value.Z) + ")";

    private static string R(Vector2 value)
        => "(" + R(value.X) + "," + R(value.Y) + ")";

    private static void AppendFace(StringBuilder text, Room room, RoomFace face)
    {
        RoomFaces faces = room.Drawn;

        if (!face.Id.TryGetSector(out SectorFaceIdentity identity))
            throw new NotSupportedException($"The text form has no line for {face.Id}, which belongs to no sector.");

        FaceShape shape = room.GetFaceShape(identity.Position.X, identity.Position.Y, identity.Face);

        text.Append(identity.Position.X).Append(',').Append(identity.Position.Y).Append(' ').Append(identity.Face)
            .Append(' ').Append(shape).Append(" start=").Append(face.FirstVertex).Append(" count=").Append(face.VertexCount).AppendLine();

        for (int vertex = face.FirstVertex; vertex + 2 < face.FirstVertex + face.VertexCount; vertex += 3)
        {
            Vector3 p0 = faces.Positions[vertex];
            Vector3 p1 = faces.Positions[vertex + 1];
            Vector3 p2 = faces.Positions[vertex + 2];

            // The normal that the lighting of the room computes for the triangle.
            Vector3 normal = Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0));

            text.Append("  p=").Append(R(p0)).Append(R(p1)).Append(R(p2))
                .Append(" n=").Append(R(normal))
                .Append(" uv=").Append(R(faces.EditorCoordinates[vertex])).Append(R(faces.EditorCoordinates[vertex + 1])).Append(R(faces.EditorCoordinates[vertex + 2]));

            AppendTexture(text, room.Level, faces.TextureOfTriangle(face, vertex));
            text.AppendLine();
        }

        if (face.VertexCount % 3 != 0)
            text.Append("  ").Append(face.VertexCount % 3).AppendLine(" vertices left over");
    }

    private static void AppendTexture(StringBuilder text, Level level, TextureArea area)
    {
        if (area.Texture is null)
            return;

        if (area.Texture == TextureInvisible.Instance)
        {
            text.Append(" tex=invisible");
            return;
        }

        int index = level.Settings.Textures.IndexOf(area.Texture as LevelTexture);

        text.Append(" tex=").Append(index >= 0 ? index.ToString(CultureInfo.InvariantCulture) : area.Texture.GetType().Name)
            .Append(R(area.TexCoord0)).Append(R(area.TexCoord1)).Append(R(area.TexCoord2)).Append(R(area.TexCoord3))
            .Append(' ').Append(area.BlendMode);

        if (area.DoubleSided)
            text.Append(" double-sided");
    }

    private static void AppendUncoveredVertices(StringBuilder text, RoomFaces faces)
    {
        var covered = new bool[faces.Positions.Count];

        foreach (RoomFace face in faces.Faces)
            covered.AsSpan(face.FirstVertex, face.VertexCount).Fill(true);

        int uncovered = covered.Count(isCovered => !isCovered);

        if (uncovered > 0)
            text.Append("vertices outside every face: ").Append(uncovered).AppendLine();
    }

    // The relight gives every vertex at one position the same color, so the colors are written once per position, in the order of the positions;
    // a position whose vertices differ lists every color it has.
    private static void AppendColors(StringBuilder text, RoomFaces faces)
    {
        text.AppendLine("colors:");

        foreach (Vector3 position in faces.SharedVertices.Keys.OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z))
        {
            IEnumerable<Vector3> colors = faces.SharedVertices[position].Select(vertex => faces.Colors[vertex]).Distinct();

            text.Append("  ").Append(R(position)).Append(' ').AppendJoin(' ', colors.Select(R)).AppendLine();
        }
    }
}

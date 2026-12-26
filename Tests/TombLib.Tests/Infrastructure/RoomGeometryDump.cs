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
/// A deterministic text form of the geometry that <see cref="RoomGeometry"/> builds for the rooms of a level: every face of the vertex range lookup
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
        RoomGeometry geometry = room.RoomGeometry;

        room.GetGeometryStatistics(out int statisticVertices, out int statisticFaces);

        text.Append("== Room ").Append(slot).Append(' ').Append(room.Name)
            .Append(" size=").Append(room.NumXSectors).Append('x').Append(room.NumZSectors)
            .Append(" position=").Append(Invariant.I(room.Position.X)).Append(',').Append(Invariant.I(room.Position.Y)).Append(',').Append(Invariant.I(room.Position.Z))
            .AppendLine(" ==");
        text.Append("statistics: vertices=").Append(statisticVertices).Append(" faces=").Append(statisticFaces).AppendLine();
        text.Append("geometry: vertices=").Append(geometry.VertexPositions.Count)
            .Append(" triangles=").Append(geometry.TriangleSectorInfo.Count)
            .Append(" double-sided=").Append(geometry.DoubleSidedTriangleCount)
            .Append(" positions=").Append(geometry.SharedVertices.Count)
            .Append(" faces=").Append(geometry.VertexRangeLookup.Count).AppendLine();

        AppendUncoveredVertices(text, geometry);

        foreach (KeyValuePair<SectorFaceIdentity, VertexRange> entry in geometry.VertexRangeLookup)
            AppendFace(text, room, entry.Key, entry.Value);

        AppendColors(text, geometry);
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

    private static void AppendFace(StringBuilder text, Room room, SectorFaceIdentity identity, VertexRange range)
    {
        RoomGeometry geometry = room.RoomGeometry;
        FaceShape shape = room.GetFaceShape(identity.Position.X, identity.Position.Y, identity.Face);

        text.Append(identity.Position.X).Append(',').Append(identity.Position.Y).Append(' ').Append(identity.Face)
            .Append(' ').Append(shape).Append(" start=").Append(range.Start).Append(" count=").Append(range.Count).AppendLine();

        for (int vertex = range.Start; vertex + 2 < range.Start + range.Count; vertex += 3)
        {
            Vector3 p0 = geometry.VertexPositions[vertex];
            Vector3 p1 = geometry.VertexPositions[vertex + 1];
            Vector3 p2 = geometry.VertexPositions[vertex + 2];

            // The normal that the lighting of the room computes for the triangle.
            Vector3 normal = Vector3.Normalize(Vector3.Cross(p1 - p0, p2 - p0));

            text.Append("  p=").Append(R(p0)).Append(R(p1)).Append(R(p2))
                .Append(" n=").Append(R(normal))
                .Append(" uv=").Append(R(geometry.VertexEditorUVs[vertex])).Append(R(geometry.VertexEditorUVs[vertex + 1])).Append(R(geometry.VertexEditorUVs[vertex + 2]));

            int triangle = vertex / 3;
            SectorFaceIdentity info = geometry.TriangleSectorInfo[triangle];

            if (info != identity)
                text.Append(" info=").Append(info.Position.X).Append(',').Append(info.Position.Y).Append(' ').Append(info.Face);

            AppendTexture(text, room.Level, geometry.TriangleTextureAreas[triangle]);
            text.AppendLine();
        }

        if (range.Count % 3 != 0)
            text.Append("  ").Append(range.Count % 3).AppendLine(" vertices left over");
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

    private static void AppendUncoveredVertices(StringBuilder text, RoomGeometry geometry)
    {
        var covered = new bool[geometry.VertexPositions.Count];

        foreach (VertexRange range in geometry.VertexRangeLookup.Values)
        {
            for (int i = range.Start; i < range.Start + range.Count; i++)
                covered[i] = true;
        }

        int uncovered = covered.Count(isCovered => !isCovered);

        if (uncovered > 0)
            text.Append("vertices outside every face: ").Append(uncovered).AppendLine();
    }

    // The relight gives every vertex at one position the same color, so the colors are written once per position, in the order of the positions;
    // a position whose vertices differ lists every color it has.
    private static void AppendColors(StringBuilder text, RoomGeometry geometry)
    {
        text.AppendLine("colors:");

        foreach (Vector3 position in geometry.SharedVertices.Keys.OrderBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z))
        {
            IEnumerable<Vector3> colors = geometry.SharedVertices[position].Select(vertex => geometry.VertexColors[vertex]).Distinct();

            text.Append("  ").Append(R(position)).Append(' ').AppendJoin(' ', colors.Select(R)).AppendLine();
        }
    }
}

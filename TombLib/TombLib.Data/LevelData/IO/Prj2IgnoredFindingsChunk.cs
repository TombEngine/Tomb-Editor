#nullable enable

using System.Collections.Immutable;
using TombLib.IO;
using TombLib.LevelData.Analysis.Checks;

namespace TombLib.LevelData.IO;

/// <summary>Writes and reads the messages of the level checks that are ignored (<see cref="IgnoredFindings"/>), as a chunk of the level settings or of a room of a PRJ2 file.</summary>
/// <remarks>
/// The chunk is written only when something is ignored, so the file of every other level has the same bytes as before the list existed. The ids are not compared with those of the checks: one that this version does not
/// know comes from a newer one and is kept, and so is a note that is longer than the editor allows.
/// </remarks>
internal static class Prj2IgnoredFindingsChunk
{
    /// <summary>Writes the list, unless it is empty.</summary>
    /// <param name="chunkIO">The writer, inside the chunk of the level settings or of the room.</param>
    /// <param name="ignored">The list.</param>
    public static void Write(ChunkWriter chunkIO, ImmutableSortedDictionary<string, string> ignored)
    {
        if (ignored.IsEmpty)
            return;

        using (chunkIO.WriteChunk(Prj2Chunks.IgnoredFindings, long.MaxValue))
        {
            foreach ((string id, string note) in ignored)
            {
                using (chunkIO.WriteChunk(Prj2Chunks.IgnoredFinding, long.MaxValue))
                {
                    chunkIO.WriteChunkString(Prj2Chunks.IgnoredFindingId, id);

                    if (note.Length > 0)
                        chunkIO.WriteChunkString(Prj2Chunks.IgnoredFindingNote, note);

                    chunkIO.WriteChunkEnd();
                }
            }

            chunkIO.WriteChunkEnd();
        }
    }

    /// <summary>Reads the list from its chunk.</summary>
    /// <param name="chunkIO">The reader, at the children of the chunk of the list.</param>
    /// <returns>The list.</returns>
    public static ImmutableSortedDictionary<string, string> Read(ChunkReader chunkIO)
    {
        ImmutableSortedDictionary<string, string> ignored = IgnoredFindings.None;

        chunkIO.ReadChunks((id, _) =>
        {
            if (id != Prj2Chunks.IgnoredFinding)
                return false;

            string finding = string.Empty;
            string note = string.Empty;

            chunkIO.ReadChunks((childId, childSize) =>
            {
                if (childId == Prj2Chunks.IgnoredFindingId)
                    finding = chunkIO.ReadChunkString(childSize);
                else if (childId == Prj2Chunks.IgnoredFindingNote)
                    note = chunkIO.ReadChunkString(childSize);
                else
                    return false;

                return true;
            });

            if (finding.Length > 0)
                ignored = ignored.SetItem(finding, note);

            return true;
        });

        return ignored;
    }
}

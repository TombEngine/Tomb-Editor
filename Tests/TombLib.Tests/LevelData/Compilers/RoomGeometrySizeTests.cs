using System.IO;
using TombLib.IO;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The size of the room geometry in a classic level file, which tells a reader how many words to read or to skip: it is stored in 32 bits, so a room with more words than 16 bits can count
/// has its real size.
/// </summary>
[TestClass]
public class RoomGeometrySizeTests
{
    private const int RoomInfoSize = 16;

    // The writers of the formats and the number of words that each writes for a vertex.
    private static readonly (string Format, Action<tr_room, BinaryWriterEx> Write, int WordsOfAVertex)[] s_formats =
    [
        ("TR1", static (room, writer) => room.WriteTr1(writer), 4),
        ("TR2", static (room, writer) => room.WriteTr2(writer), 6),
        ("TR3", static (room, writer) => room.WriteTr3(writer), 6),
        ("TR4", static (room, writer) => room.WriteTr4(writer), 6)
    ];

    [TestMethod]
    [DataRow(4)]
    [DataRow(30_000)]
    public void TheSizeOfARoomCountsEveryWord(int vertices)
    {
        foreach ((string format, Action<tr_room, BinaryWriterEx> write, int wordsOfAVertex) in s_formats)
        {
            var room = new tr_room
            {
                Vertices = [.. new tr_room_vertex[vertices]],
                Quads = [],
                Triangles = [],
                Sprites = [],
                Portals = [],
                Sectors = [],
                Lights = [],
                StaticMeshes = []
            };

            using var stream = new MemoryStream();
            using var writer = new BinaryWriterEx(stream);

            write(room, writer);
            writer.Flush();

            // The four counts of the vertices, the quads, the triangles and the sprites are part of the geometry.
            Assert.AreEqual((uint)((vertices * wordsOfAVertex) + 4), BitConverter.ToUInt32(stream.ToArray(), RoomInfoSize), format);
        }
    }
}

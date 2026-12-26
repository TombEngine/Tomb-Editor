using System.IO;
using System.Threading;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// Rooms of old PRJ2 files, which held the strengths of mist and reflection in a chunk each. A room has one light effect now, so when an old room had
/// both, the mist wins.
/// </summary>
[TestClass]
public class Prj2OldLightEffectTests
{
    [TestMethod]
    [DataRow((byte)2, (byte)3, RoomLightEffect.Mist, (byte)2, DisplayName = "Both: mist wins")]
    [DataRow((byte)2, (byte)0, RoomLightEffect.Mist, (byte)2, DisplayName = "Mist only")]
    [DataRow((byte)0, (byte)3, RoomLightEffect.Reflection, (byte)3, DisplayName = "Reflection only")]
    public void AnOldRoomWithMistAndReflectionBecomesARoomWithOneEffect(byte mist, byte reflection, RoomLightEffect effect, byte strength)
    {
        Level loaded = Load(CreateOldFile(mist, reflection));

        Assert.AreEqual(effect, loaded.Rooms[0].Properties.LightEffect);
        Assert.AreEqual(strength, loaded.Rooms[0].Properties.LightEffectStrength);
        Assert.IsFalse(loaded.Settings.HasUnknownData, "The old chunks are ones this version knows.");
    }

    /// <summary>A saved level whose only room has the two old chunks, in the order in which old versions wrote them, instead of today's.</summary>
    private static byte[] CreateOldFile(byte mist, byte reflection)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomProperties properties = builder.AddRoom("Pool", 5, 5, slot: 0).Room.Properties;
        properties.LightEffect = RoomLightEffect.Default;
        properties.LightEffectStrength = 1;

        using var stream = new MemoryStream();
        Prj2Writer.SaveToPrj2(stream, builder.Build());
        byte[] file = stream.ToArray();

        byte[] today = Encode(writer =>
        {
            writer.WriteChunkInt(Prj2Chunks.RoomLightEffect, (int)RoomLightEffect.Default);
            writer.WriteChunkInt(Prj2Chunks.RoomLightEffectStrength2, 1);
        });

        // The sizes around the room stay right when the old chunks are as long as the new ones, so a room name fills them up.
        byte[] old = EncodeOld(mist, reflection, nameLength: 0);
        old = EncodeOld(mist, reflection, nameLength: today.Length - old.Length);

        int offset = file.AsSpan().IndexOf(today);
        Assert.IsTrue(offset >= 0, "The light effect of the room is in the file.");
        old.CopyTo(file.AsSpan(offset, today.Length));

        return file;
    }

    private static byte[] EncodeOld(byte mist, byte reflection, int nameLength) => Encode(writer =>
    {
        writer.WriteChunkInt(Prj2Chunks.RoomMistLevel, mist);
        writer.WriteChunkInt(Prj2Chunks.RoomReflectionLevel, reflection);
        writer.WriteChunkString(Prj2Chunks.RoomName, new string('x', nameLength));
    });

    private static byte[] Encode(Action<ChunkWriter> write)
    {
        using var stream = new MemoryStream();

        using (var raw = new BinaryWriterFast(stream))
            write(new ChunkWriter([], raw));

        // The writer starts with the four bytes of the compression.
        return stream.ToArray()[sizeof(int)..];
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2("old.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }
}

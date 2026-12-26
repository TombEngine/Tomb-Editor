#if !DEBUG // A Debug build stops at the first chunk that cannot be read instead of leaving it out.

using System.IO;
using System.Text;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// A file with a part that cannot be read opens without that part and says so, because the next save would make the loss final. A file without damage says nothing.
/// </summary>
[TestClass]
public class DamagedFileTests
{
    [TestMethod]
    public void ALevelSaysThatPartsOfItsFileCouldNotBeRead()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Hall", 6, 6, slot: 0);

        room.Add(new MemoInstance { Text = "damage me" });
        room.Add(new CameraInstance { LuaName = "kept" });

        using var saved = new MemoryStream();

        Prj2Writer.SaveToPrj2(saved, builder.Build());

        byte[] file = saved.ToArray();

        Assert.IsFalse(Load(file).HasDamagedData);

        DamageLengthBefore(file, "damage me");

        Level loaded = Load(file);

        Assert.IsTrue(loaded.HasDamagedData);
        Assert.IsFalse(loaded.Settings.HasUnknownData, "The level can be saved; it is not of a newer version.");
        Assert.AreEqual("kept", ((CameraInstance)loaded.Rooms[0].Objects.Single()).LuaName);
    }

    [TestMethod]
    public void AWadSaysThatPartsOfItsFileCouldNotBeRead()
    {
        using var saved = new MemoryStream();

        Wad2Writer.SaveToStream(WadFixture.Create(), saved);

        byte[] file = saved.ToArray();

        Assert.IsFalse(LoadWad(file).HasDamagedData);

        // A chunk of a mesh that claims to be longer than an array can be.
        int name = file.AsSpan().IndexOf(Encoding.ASCII.GetBytes("W2MeshName"));
        Assert.IsTrue(name >= 0, "The wad has a mesh with a name.");

        int size = name + "W2MeshName".Length;
        Assert.IsTrue(file[size] < 64, "The size of the name is one byte.");
        file[size] = 0x7F;

        Wad2 loaded = LoadWad(file);

        Assert.IsTrue(loaded.HasDamagedData);
        Assert.IsFalse(loaded.HasUnknownData);
    }

    [TestMethod]
    public void NoWadOfTheSuiteIsDamaged()
    {
        string[] files = Directory.GetFiles(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Resources", "assets", "Wads"), "*.wad2", SearchOption.AllDirectories);

        Assert.AreNotEqual(0, files.Length);

        foreach (string file in files)
            Assert.IsFalse(Wad2Loader.LoadFromFile(file, withSounds: false).HasDamagedData, file);
    }

    // The length of a text is stored as four bytes in front of it. A negative one cannot be read.
    private static void DamageLengthBefore(byte[] file, string text)
    {
        int start = file.AsSpan().IndexOf(Encoding.UTF8.GetBytes(text));

        Assert.IsTrue(start >= 4, "The text is in the file.");
        file.AsSpan(start - 4, 4).Fill(0xFF);
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2("damaged.prj2", stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }

    private static Wad2 LoadWad(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Wad2Loader.LoadFromStream(stream, "damaged.wad2");
    }
}

#endif

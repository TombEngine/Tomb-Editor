using System;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Core.Tests.Rendering.Emitters;

[TestClass]
public sealed class RealWadTests
{
    [TestMethod]
    public void EmittersWithTheSuppliedWad()
    {
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        level.Level.Settings.Wads.Clear();
        string folder = AppContext.BaseDirectory;

        while (!Directory.Exists(Path.Combine(folder, "TombEditor", "Resources")))
            folder = Path.GetDirectoryName(folder)!;

        level.Level.Settings.Wads.Add(new ReferencedWad(level.Level.Settings, Path.Combine(folder, "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2")));
        Room room = level.AddRoom(12, 7);
        level.Add(room, EmitterKind.Flame, new Vector3(4 * 1024f, 200f, 4 * 1024f));
        level.Add(room, EmitterKind.WhiteSmoke, new Vector3(8 * 1024f, 200f, 4 * 1024f));
        using var view = new EmitterView(level.Level, 512, 256);
        byte[] off = view.Draw(false), still = view.Draw(true), moving = view.Draw(true, TimeSpan.FromSeconds(3));
        Console.WriteLine($"PROBE changed still {off.Zip(still).Count(p => p.First != p.Second)} moving {off.Zip(moving).Count(p => p.First != p.Second)}");
        view.Write("real.png", still, moving);
        Assert.IsTrue(off.Zip(moving).Count(p => p.First != p.Second) > 500);
    }
}

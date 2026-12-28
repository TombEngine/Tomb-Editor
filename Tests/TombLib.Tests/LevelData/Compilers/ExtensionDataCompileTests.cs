using TestSupport;
using TombLib.IO;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The compiled level has nothing of what extensions keep in the level file and in the wads.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ExtensionDataCompileTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ACompiledLevelIsTheSameWithTheDataOfExtensions(TRVersion.Game engine)
    {
        (string portable, string windowsOnly) = Compile(engine, keepsData: false);

        Assert.AreEqual((portable, windowsOnly), Compile(engine, keepsData: true));
    }

    private static (string Portable, string WindowsOnly) Compile(TRVersion.Game engine, bool keepsData)
    {
        Level level = CompileLevels.Build(EngineRulesGoldenTests.AddThings, engine);

        if (keepsData)
        {
            var part = new ExtensionPart("sample.notes", "Room Notes", 1, new byte[1000]);

            level.ExtensionParts = level.ExtensionParts.With(part with { Rooms = [.. level.ExistingRooms.Select(static room => new ExtensionReference(room))] });

            foreach (ReferencedWad wad in level.Settings.Wads)
                wad.Wad.ExtensionParts = wad.Wad.ExtensionParts.With(part);
        }

        CompiledOutput output = CompiledOutput.Of(level);

        return (output.Portable, output.WindowsOnly);
    }
}

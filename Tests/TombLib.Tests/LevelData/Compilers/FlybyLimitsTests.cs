using System.Collections;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>Flyby cameras that the game has no room for: the level gets them all, and the build says what is wrong.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class FlybyLimitsTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 7)]
    [DataRow(TRVersion.Game.TR5, 15)]
    public void ASequenceAboveTheHighestOfTheEngine_IsAWarning(TRVersion.Game version, int highest)
    {
        Assert.AreEqual(0, WarningsWith(version, 1, "flyby sequence", (highest, 0)).Count);

        string warning = WarningsWith(version, 3, "flyby sequence", (highest, 0), (highest + 1, 0), (highest + 1, 1)).Single();

        StringAssert.StartsWith(warning, $"The flyby sequence {highest + 1} is above {highest}, the highest that {version} has room for");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 128)]
    [DataRow(TRVersion.Game.TR5, 256)]
    public void MoreCamerasThanTheEngineHasRoomFor_AreAWarning(TRVersion.Game version, int room)
    {
        Assert.AreEqual(0, WarningsWith(version, room, "flyby cameras", Cameras(room)).Count);
        StringAssert.StartsWith(WarningsWith(version, room + 1, "flyby cameras", Cameras(room + 1)).Single(), $"Level has {room + 1} flyby cameras, but {version} has room for {room}.");

        static (int Sequence, int Number)[] Cameras(int count)
            => [.. Enumerable.Range(0, count).Select(static index => (index % 4, index / 4))];
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR3X)]
    public void TheOtherEnginesHaveNoSuchWarning(TRVersion.Game version)
        => Assert.AreEqual(0, WarningsWith(version, 1, "flyby", (200, 0)).Count);

    private static IReadOnlyList<string> WarningsWith(TRVersion.Game version, int written, string topic, params (int Sequence, int Number)[] cameras)
    {
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder room = builder.AddRoom("Hall", 6, 6);

            foreach ((int sequence, int number) in cameras)
                room.Add(new FlybyCameraInstance { Position = new Vector3(3000.0f, 512.0f, 3000.0f), Sequence = (ushort)sequence, Number = (ushort)number });
        }, version);

        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler => Invariant.I(((ICollection)CompilerStateText.RequiredField(compiler, "_flyByCameras")).Count));

        Assert.AreEqual(Invariant.I(written), compiled.State, "Every camera is written.");
        return [.. compiled.Warnings.Where(text => text.Contains(topic, StringComparison.Ordinal))];
    }
}

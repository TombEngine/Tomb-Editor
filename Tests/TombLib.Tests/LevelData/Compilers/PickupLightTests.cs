using System.Collections;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The light that a moveable without a tint has in the level file: a mark for "none", but the full light for a pickup that TR1 draws as a sprite.</summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public class PickupLightTests
{
    // The pistols of the inventory, which the level file has as the pickup 84, and a wolf.
    private const uint Pistols = 99;
    private const uint Wolf = 7;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "84: 0FE0", "7: FFFF")]
    [DataRow(TRVersion.Game.TR1X, "84: FFFF", "7: FFFF")]
    public void APickupWithoutATintHasTheFullLightInTr1(TRVersion.Game version, string pickup, string wolf)
        => Assert.AreEqual($"{pickup}, {wolf}", LightsOf(version, Vector3.One));

    [TestMethod]
    public void ATintedPickupOfTr1KeepsItsTint()
        => Assert.AreEqual(LightsOf(TRVersion.Game.TR1X, new Vector3(0.5f)).Split(", ")[0], LightsOf(TRVersion.Game.TR1, new Vector3(0.5f)).Split(", ")[0]);

    // Each moveable of the level file with its light, without Lara.
    private static string LightsOf(TRVersion.Game version, Vector3 tint)
    {
        Level level = CompileLevels.Build(builder =>
        {
            RoomBuilder hall = builder.AddRoom("Hall", 6, 6);

            foreach (uint slot in new[] { Pistols, Wolf })
            {
                InMemoryWad.AddMoveable(builder.Level.Settings, new WadMoveableId(slot));
                hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Position = new Vector3(2.5f, 0.0f, 2.5f) * Level.SectorSizeUnit, Color = tint });
            }
        }, version);

        return CompiledLevel.Compile(level, static compiler
            => string.Join(", ", ((IEnumerable)CompilerStateText.RequiredField(compiler, "_items")).Cast<tr_item>().Where(static item => item.ObjectID != 0).Select(static item => $"{item.ObjectID}: {item.Intensity1:X4}"))).State;
    }
}

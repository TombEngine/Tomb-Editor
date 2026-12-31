using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

/// <summary>
/// TR3 to TR5 leave the print of the left foot only for a command with the condition for it, and TombEngine has an effect for each foot. A moveable that goes from one to the other keeps its feet.
/// </summary>
[TestClass]
public class FootstepCommandsTests
{
    private const uint Lara = 0;

    [TestInitialize]
    public void LoadCatalog()
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 32, WadFootstepFlipeffectCondition.LeftFoot, 32, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR4, 32, WadFootstepFlipeffectCondition.RightFoot, 33, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR4, 32, WadFootstepFlipeffectCondition.Always, 33, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TRNG, 32, WadFootstepFlipeffectCondition.RightFoot, 33, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR3, 32, WadFootstepFlipeffectCondition.RightFoot, 33, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR5, 32, WadFootstepFlipeffectCondition.RightFoot, 33, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR2, 32, WadFootstepFlipeffectCondition.Always, 32, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR4, 12, WadFootstepFlipeffectCondition.LeftFoot, 12, WadFootstepFlipeffectCondition.LeftFoot)]
    public void AFootstepOfAnOldGameIsTheSameFootInTombEngine(TRVersion.Game version, int number, WadFootstepFlipeffectCondition condition, int expected, WadFootstepFlipeffectCondition expectedCondition)
    {
        WadMoveable moveable = Create(WadAnimCommandType.FlipEffect, number, (short)condition);

        moveable.ConvertMoveable(version, new Wad2());

        AssertCommand(moveable, expected, (short)expectedCondition);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 32, 32, WadFootstepFlipeffectCondition.LeftFoot)]
    [DataRow(TRVersion.Game.TR4, 33, 32, WadFootstepFlipeffectCondition.RightFoot)]
    [DataRow(TRVersion.Game.TR3, 33, 32, WadFootstepFlipeffectCondition.RightFoot)]
    [DataRow(TRVersion.Game.TR5, 33, 32, WadFootstepFlipeffectCondition.RightFoot)]
    [DataRow(TRVersion.Game.TR1, 33, 33, WadFootstepFlipeffectCondition.Always)]
    [DataRow(TRVersion.Game.TR4, 12, 12, WadFootstepFlipeffectCondition.Always)]
    public void AFootstepOfTombEngineIsTheSameFootInAnOldGame(TRVersion.Game version, int number, int expected, WadFootstepFlipeffectCondition expectedCondition)
    {
        WadMoveable moveable = Create(WadAnimCommandType.FlipEffect, number, 0);

        moveable.ConvertCommandsFromTombEngine(version);

        AssertCommand(moveable, expected, (short)expectedCondition);
    }

    // The two sounds of TR2 with the number 0 in TombEngine are 0 and 20, and the sound 9999 is in no catalog.
    [TestMethod]
    [DataRow(TRVersion.Game.TR2, 0, 0)]
    [DataRow(TRVersion.Game.TR2, 476, 77)]
    [DataRow(TRVersion.Game.TR3, 875, 38)]
    [DataRow(TRVersion.Game.TR3, 179, 179)]
    [DataRow(TRVersion.Game.TR4, 200, 200)]
    [DataRow(TRVersion.Game.TR2, 9999, 9999)]
    public void ASoundOfTombEngineGetsTheNumberOfTheOldGame(TRVersion.Game version, int number, int expected)
    {
        WadMoveable moveable = Create(WadAnimCommandType.PlaySound, number, (short)WadSoundEnvironmentType.Land);

        moveable.ConvertCommandsFromTombEngine(version);

        AssertCommand(moveable, expected, (short)WadSoundEnvironmentType.Land);
    }

    private static WadMoveable Create(WadAnimCommandType type, int number, short condition)
    {
        WadMoveable moveable = WadFixture.BareMoveable(Lara, WadFixture.GradientTexture(16, 16));
        WadAnimation animation = WadFixture.Animation("Walk", 1, 0, 2, moveable.Bones.Count, 0, 0);

        animation.AnimCommands.Clear();
        animation.AnimCommands.Add(new WadAnimCommand { Type = type, Parameter1 = 1, Parameter2 = (short)number, Parameter3 = condition });
        moveable.Animations.Clear();
        moveable.Animations.Add(animation);

        return moveable;
    }

    private static void AssertCommand(WadMoveable moveable, int number, short condition)
    {
        WadAnimCommand command = moveable.Animations.Single().AnimCommands.Single();

        Assert.AreEqual(1, command.Parameter1, "The frame stays.");
        Assert.AreEqual((number, condition), ((int)command.Parameter2, command.Parameter3));
    }
}

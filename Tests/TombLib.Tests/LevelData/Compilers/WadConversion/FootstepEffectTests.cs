using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.WadConversion;

/// <summary>TombEngine has an effect for each foot and reads no condition, so a footprint that a converted wad still has with the condition for the right foot gets the effect for it.</summary>
[TestClass]
[DoNotParallelize]
public sealed class FootstepEffectTests
{
    [TestMethod]
    [DataRow(32, WadFootstepFlipeffectCondition.Always, 32)]
    [DataRow(32, WadFootstepFlipeffectCondition.LeftFoot, 32)]
    [DataRow(32, WadFootstepFlipeffectCondition.RightFoot, 33)]
    [DataRow(33, WadFootstepFlipeffectCondition.Always, 33)]
    [DataRow(12, WadFootstepFlipeffectCondition.RightFoot, 12)]
    public void TheLevelHasTheEffectOfTheFoot(int number, WadFootstepFlipeffectCondition condition, int expected)
    {
        Level level = CompileLevels.Build("Steps", TRVersion.Game.TombEngine);
        List<WadAnimCommand> commands = level.Settings.WadTryGetMoveable(WadMoveableId.Lara).Animations[0].AnimCommands;

        commands.Clear();
        commands.Add(new WadAnimCommand { Type = WadAnimCommandType.FlipEffect, Parameter1 = 5, Parameter2 = (short)number, Parameter3 = (short)condition });

        CompiledLevel compiled = CompiledLevel.Compile(level, static compiler =>
        {
            TombEngineMoveable lara = CompilerStateText.Entries(CompilerStateText.RequiredField(compiler, "_moveables")).Cast<TombEngineMoveable>().First();

            return string.Join(' ', lara.Animations[0].CommandData);
        });

        // The kind of the command, the effect and the frame.
        Assert.AreEqual($"6 {expected} 5", compiled.State);
    }
}

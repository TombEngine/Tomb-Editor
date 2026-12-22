using System.Collections;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The flags of a flyby camera go into the level as they are, but for bit 15: a flyby camera that has it does not work in TombEngine, so the TombEngine compiler leaves it out,
/// and the classic engines still get it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class FlybyCameraFlagsTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, (ushort)0x0401)]
    [DataRow(TRVersion.Game.TR4, (ushort)0x8401)]
    [DataRow(TRVersion.Game.TRNG, (ushort)0x8401)]
    [DataRow(TRVersion.Game.TR5, (ushort)0x8401)]
    public void OnlyTombEngineLosesBit15(TRVersion.Game version, ushort expected)
    {
        Level level = CompileLevels.Build(builder => builder.AddRoom("Hall", 6, 6).Add(new FlybyCameraInstance { Position = new Vector3(3000.0f, 512.0f, 3000.0f), Flags = 0x8401 }), version);

        CompiledLevel compiled = CompiledLevel.Compile(level, compiler =>
        {
            object camera = ((IEnumerable)CompilerStateText.RequiredField(compiler, "_flyByCameras")).Cast<object>().Single();
            return Invariant.I((ushort)CompilerStateText.RequiredField(camera, "Flags"));
        });

        Assert.AreEqual(Invariant.I(expected), compiled.State);
    }
}

using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The classic compilers write the four corner values of a triangulated floor or ceiling as 4-bit unsigned numbers of clicks. A value outside 0 to 15
/// is clamped to the nearest end of that range, with a warning.
/// </summary>
[TestClass]
public class TriangleCornerValueTests
{
    [TestMethod]
    public void AValueInRangeIsWrittenAsItIs()
    {
        var (compiler, reporter, room) = CreateCompiler();

        Assert.AreEqual((ushort)0, compiler.TriangleCollisionGetUnsigned(0, room, new VectorInt2(1, 1)));
        Assert.AreEqual((ushort)7, compiler.TriangleCollisionGetUnsigned(7, room, new VectorInt2(1, 1)));
        Assert.AreEqual((ushort)15, compiler.TriangleCollisionGetUnsigned(15, room, new VectorInt2(1, 1)));
        Assert.AreEqual(0, reporter.Warnings.Count);
    }

    [TestMethod]
    public void AValueAboveFifteenClampsToFifteen()
    {
        var (compiler, reporter, room) = CreateCompiler();

        Assert.AreEqual((ushort)15, compiler.TriangleCollisionGetUnsigned(16, room, new VectorInt2(1, 1)));
        Assert.AreEqual((ushort)15, compiler.TriangleCollisionGetUnsigned(40, room, new VectorInt2(1, 1)));
        Assert.AreEqual(2, reporter.Warnings.Count);
    }

    [TestMethod]
    public void AValueBelowZeroClampsToZero()
    {
        var (compiler, reporter, room) = CreateCompiler();

        Assert.AreEqual((ushort)0, compiler.TriangleCollisionGetUnsigned(-1, room, new VectorInt2(1, 1)));
        Assert.AreEqual((ushort)0, compiler.TriangleCollisionGetUnsigned(-20, room, new VectorInt2(1, 1)));
        Assert.AreEqual(2, reporter.Warnings.Count);
    }

    private static (LevelCompilerClassicTR Compiler, CollectingProgressReporter Reporter, Room Room) CreateCompiler()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        Room room = builder.AddRoom("Room", 4, 4).Room;
        var reporter = new CollectingProgressReporter();

        return (new LevelCompilerClassicTR(builder.Build(), "level.tr4", reporter), reporter, room);
    }
}

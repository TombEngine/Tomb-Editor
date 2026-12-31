using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// The collision of every floor and ceiling that the TombEngine compiler writes for the compile levels: the split angle, the two portals and the two
/// planes of each sector, with every float written to its exact value. The compiled output goldens round the planes to four decimals and the whole-file
/// checksum that holds their bits is compared on Windows only, so these lock the planes bit for bit on every platform.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEngineCollisionGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "TombEngine", "Goldens");

    public static IEnumerable<object[]> Levels
        => CompileLevels.Names.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void TheCollisionOfEverySectorIsWhatTheGoldenSays(string levelName)
    {
        Level level = CompileLevels.Build(levelName, TRVersion.Game.TombEngine);
        CompiledLevel compiled = CompiledLevel.Compile(level, compiler => Describe(level, compiler), game => CompileLevels.FillGameFolder(levelName, level, game));

        Golden.Verify(s_goldenFolder, levelName + ".collision", compiled.State);
    }

    // Every room in the order of the file, and every sector of it in the order of the file (columns of Z for each X).
    private static string Describe(Level level, LevelCompiler compiler)
    {
        var tempRooms = (Dictionary<Room, TombEngineRoom>)CompilerStateText.RequiredField(compiler, "_tempRooms");
        var text = new StringBuilder();

        foreach (Room room in level.ExistingRooms)
        {
            TombEngineRoom compiled = tempRooms[room];
            text.AppendLine("room " + room.Name + ":");

            for (int x = 0; x < compiled.NumXSectors; x++)
            {
                for (int z = 0; z < compiled.NumZSectors; z++)
                {
                    TombEngineRoomSector sector = compiled.Sectors[compiled.NumZSectors * x + z];
                    text.AppendLine("  " + Invariant.I(x) + "," + Invariant.I(z) + " floor " + Collision(sector.FloorCollision)
                        + " ceiling " + Collision(sector.CeilingCollision));
                }
            }
        }

        return text.ToString();
    }

    private static string Collision(TombEngineCollisionInfo collision)
    {
        return Exact(collision.SplitAngle) + " portals " + Invariant.I(collision.Portals[0]) + "," + Invariant.I(collision.Portals[1])
            + " planes " + Plane(collision.Planes[0]) + " " + Plane(collision.Planes[1]);
    }

    private static string Plane(Vector3 plane)
        => "(" + Exact(plane.X) + " " + Exact(plane.Y) + " " + Exact(plane.Z) + ")";

    // The shortest text that reads back as the same float, so two values with different bits never print alike (negative zero prints as -0).
    private static string Exact(float value)
        => value.ToString("R", CultureInfo.InvariantCulture);
}

using TestSupport;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// Compares what edits of ordinary rooms leave behind (<see cref="RoomOperations"/>) with a golden, a line for each edit: the sectors with their heights and textures, the drawn faces with the
/// light, and the objects.
/// </summary>
[TestClass]
public class RoomOperationsGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "Goldens");

    [TestMethod]
    public void EditedRoomsAreWhatTheGoldenSays()
    {
        CatalogSetup.EnsureLoaded();
        Golden.Verify(s_goldenFolder, "RoomOperations", RoomOperations.Describe());
    }
}

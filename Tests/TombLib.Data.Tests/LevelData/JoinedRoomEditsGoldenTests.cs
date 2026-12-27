using TestSupport;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// Compares what edits of rooms with portals, flip rooms, ghost blocks and diagonal steps leave behind, and what these rooms answer about their shape (<see cref="JoinedRoomEdits"/>), with a
/// golden, a line for each edit.
/// </summary>
[TestClass]
public class JoinedRoomEditsGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "Goldens");

    [TestMethod]
    public void EditedRoomsAreWhatTheGoldenSays()
    {
        CatalogSetup.EnsureLoaded();
        Golden.Verify(s_goldenFolder, "JoinedRoomEdits", JoinedRoomEdits.Describe());
    }
}

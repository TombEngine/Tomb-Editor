using System.IO;
using TestSupport;
using TombEditor.Commands.LevelFiles;
using TombEditor.Navigation;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// A damaged level file whose game version is a number of 0 or below: the main window with its panels, menus and map shows the level and its objects, so that the user can give it a game version.
/// </summary>
[TestClass]
[DoNotParallelize]
public class DamagedGameVersionTests
{
    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void TheMainWindowShowsTheLevel(int number)
    {
        string path = Path.Combine(Path.GetTempPath(), "te-damaged-version-" + Guid.NewGuid().ToString("N") + ".prj2");

        try
        {
            Level saved = FixtureLevel.CreateLevel(TRVersion.Game.TR4).Level;

            saved.Settings.Wads.Clear();
            saved.Settings.GameVersion = (TRVersion.Game)number;
            Prj2Writer.SaveToPrj2(path, saved);

            StaUiThread.Run(() =>
            {
                using SurfaceRig rig = SurfaceRig.Create();
                Level level = Prj2Loader.LoadFromPrj2(path, null!, CancellationToken.None, new Prj2Loader.Settings());

                Assert.IsNull(LevelFileServices.GetIncompatibility(level));
                _ = rig.Workspace.Get<LevelFileServices>().Install(level, path);
                SurfaceRig.Pump();

                foreach (Room room in level.ExistingRooms)
                {
                    rig.Workspace.Get<RoomNavigation>().SelectRoom(room);

                    foreach (ObjectInstance instance in room.AnyObjects.ToList())
                    {
                        rig.Workspace.Selection.SelectObject(instance);
                        SurfaceRig.Pump();
                    }
                }

                Assert.AreSame(level, rig.Workspace.Level);
                Assert.AreEqual((TRVersion.Game)number, level.Settings.GameVersion);
            });
        }
        finally
        {
            File.Delete(path);
        }
    }
}

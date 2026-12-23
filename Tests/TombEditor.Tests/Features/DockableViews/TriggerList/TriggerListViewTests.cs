using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.DockableViews.TriggerList;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.TriggerList;

/// <summary>The list box of the trigger list.</summary>
[TestClass]
[DoNotParallelize]
public class TriggerListViewTests
{
    [TestMethod]
    public void OnlyADoubleClickOnARowEditsTheTrigger()
        => StaUiThread.Run(() =>
        {
            using var scenario = new RoomStructureScenario();
            var area = new RectangleInt2(8, 8, 11, 10);

            for (int count = 0; count < 20; count++)
                _ = scenario.Room1.AddObject(scenario.Level, new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.Camera });

            scenario.Editor.SelectRoom(scenario.Room1);

            var view = new TriggerListView();

            try
            {
                using (new ShownView(view, width: 300.0, height: 220.0))
                {
                    // The list follows the selected sectors.
                    scenario.Editor.SelectedSectors = new SectorSelection { Region = area };
                    scenario.Editor.SelectedObject = scenario.TriggerInRoom1;
                    ShownView.Pump();

                    var list = (ListBox)view.FindName("TriggersList");

                    DoubleClickCheck.RowsOnly(list, ((TriggerListViewModel)list.DataContext).EditTriggerCommand);
                }
            }
            finally
            {
                view.Cleanup();
            }
        });
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.WPF;

namespace TombEditor.Tests.Commands.Objects;

/// <summary>The commands that ask before they delete: the question names what goes, and only Yes deletes.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectInteractiveCommandsTests
{
    [TestMethod]
    public void FindingAnImportedGeometry_PassesTheInstancesWithoutAModel()
    {
        using var scenario = new RoomStructureScenario();
        var geometry = new ImportedGeometry();
        var instance = new ImportedGeometryInstance { Model = geometry };

        scenario.Room0.AddObject(scenario.Level, new ImportedGeometryInstance());
        scenario.Room1.AddObject(scenario.Level, instance);

        ObjectInteractiveCommands.LocateImportedGeometry(scenario.Editor, geometry);

        Assert.AreSame(instance, scenario.Editor.SelectedObject);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DeleteAllLights_AsksAboutTheSelectedRoomsAndDeletesOnlyThere(bool isConfirmed) => StaUiThread.Run(() =>
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        Level level = editor.Level;
        Room selected = editor.SelectedRoom;
        var other = level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1");
        string question = string.Empty;

        _ = selected.AddObject(level, new LightInstance(LightType.Point));
        _ = other.AddObject(level, new LightInstance(LightType.Point));

        var owner = new Window { Left = -10000, Top = -10000, Width = 100, Height = 100, ShowInTaskbar = false, ShowActivated = false };

        try
        {
            owner.Show();
            owner.Dispatcher.BeginInvoke(
                () =>
                {
                    Window box = owner.OwnedWindows[0];

                    question = string.Join(" ", FindAll<TextBlock>(box).Select(static text => text.Text));

                    if (isConfirmed)
                        FindAll<Button>(box).First(static button => button.Content?.ToString()?.Contains("Yes", StringComparison.Ordinal) == true).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    else
                        box.Close();
                },
                DispatcherPriority.ApplicationIdle);

            ObjectDeletionCommands.DeleteAllLights(new CommandArgs(owner.GetWin32Window(), editor));
        }
        finally
        {
            owner.Close();
        }

        StringAssert.Contains(question, "lights in selected rooms");
        Assert.AreEqual(isConfirmed ? 0 : 1, selected.Objects.OfType<LightInstance>().Count());
        Assert.AreEqual(1, other.Objects.OfType<LightInstance>().Count(), "The room that is not selected keeps its light.");
    });

    private static IEnumerable<T> FindAll<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);

            if (child is T found)
                yield return found;

            foreach (T inner in FindAll<T>(child))
                yield return inner;
        }
    }
}

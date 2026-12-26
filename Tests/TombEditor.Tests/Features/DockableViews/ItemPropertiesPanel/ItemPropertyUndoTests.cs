using System.Windows;
using TestSupport;
using TombEditor.Features.DockableViews.ItemPropertiesPanel;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.ViewModels;

namespace TombEditor.Tests.Features.DockableViews.ItemPropertiesPanel;

/// <summary>The changes of the item properties panel are undo steps, and changes that belong together are one.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ItemPropertyUndoTests
{
    [TestMethod]
    public void QuickChangesOfOneProperty_AreOneStep()
    {
        using var workspace = Workspace.Create();
        MoveableInstance door = AddDoor(workspace);
        long now = 0;
        var undo = workspace.MakePanel<ItemPropertyUndo>((Func<long>)(() => now));

        undo.Track(door);

        // A held button of a number box, then a pause, then another property, then a change of something else in between.
        Set("Speed", "6", 0);
        Set("Speed", "7", 400);
        Set("Speed", "8", 900);
        Set("Speed", "9", 5000);
        Set("Delay", "1", 5100);
        workspace.Undo.PushObjectPropertyChanged(door);
        Set("Delay", "2", 5200);

        var values = new List<string?>();

        while (workspace.Undo.UndoPossible)
        {
            workspace.Undo.Undo();
            values.Add(door.LuaProperties.GetValue("Speed") + "/" + door.LuaProperties.GetValue("Delay"));
        }

        CollectionAssert.AreEqual(new[] { "9/1", "9/1", "9/", "8/", "/" }, values, string.Join(' ', values));

        void Set(string property, string value, long time)
        {
            now = time;
            door.LuaProperties.SetValue(property, value);
            undo.Commit(property);
        }
    }

    [TestMethod]
    public void AValueThatStaysTheSame_IsNoStep()
    {
        using var workspace = Workspace.Create();
        MoveableInstance door = AddDoor(workspace);
        var undo = workspace.MakePanel<ItemPropertyUndo>();

        undo.Track(door);
        undo.Commit("Speed");

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AnEditOfThePanel_IsOneStep_AndThePanelShowsTheUndo() => StaUiThread.Run(() =>
    {
        DarkUiTestApplication.Install(Application.Current);
        using var services = new DialogServiceScope();
        using IDisposable catalog = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);
        using var workspace = Workspace.Create();
        MoveableInstance door = AddDoor(workspace);

        workspace.Selection.SelectObject(door);

        var view = new ItemPropertiesView();
        TestPanels.Of(workspace).Attach(view);

        try
        {
            LuaPropertyGridViewModel grid = view.propertyGrid.ViewModel ?? throw new InvalidOperationException("The panel has a grid.");

            grid.Properties.Single().IntValue = 7;

            Assert.AreEqual("7", door.LuaProperties.GetValue("Speed"));

            // The color picker tries out values before one is taken.
            grid.Edit(grid.Properties.Single(), () =>
            {
                grid.Properties.Single().IntValue = 8;
                grid.Properties.Single().IntValue = 9;
            });

            // A pick that is canceled ends with the value it began with.
            grid.Edit(grid.Properties.Single(), () =>
            {
                grid.Properties.Single().IntValue = 3;
                grid.Properties.Single().IntValue = 9;
            });

            // The steps came quickly after each other, so all of them are one.
            workspace.Undo.Undo();

            Assert.IsNull(door.LuaProperties.GetValue("Speed"));
            Assert.AreEqual(5, grid.Properties.Single().IntValue);
            Assert.IsFalse(workspace.Undo.UndoPossible);

            workspace.Undo.Redo();

            Assert.AreEqual(9, grid.Properties.Single().IntValue);
        }
        finally
        {
            view.Cleanup();
        }
    });

    private static MoveableInstance AddDoor(Workspace workspace)
    {
        var door = new MoveableInstance { WadObjectId = new WadMoveableId(10) };

        _ = workspace.Room.AddObject(workspace.Level, door);

        return door;
    }
}

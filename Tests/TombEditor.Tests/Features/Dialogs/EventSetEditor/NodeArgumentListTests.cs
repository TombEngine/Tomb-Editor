using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Wad;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>The lists in the nodes follow the level while the event set editor is open.</summary>
[TestClass]
[DoNotParallelize]
public class NodeArgumentListTests
{
    [TestMethod]
    public void AnObjectThatIsNewerThanTheWindow_IsTheOneInTheNode()
        => Run((rig, viewModel) =>
        {
            StaticInstance added = AddStatic(rig, "brand_new_static");

            rig.Workspace.Document.AnnounceObjectChange(added, ObjectChangeType.Add);
            NodeEditor(viewModel).CreateNodeForObject(added, new Point(300.0, 300.0));

            Assert.AreEqual("\"brand_new_static\"", StaticOf(viewModel).Value);

            // A new name announces no new object.
            added.LuaName = "renamed_static";
            NodeEditor(viewModel).CreateNodeForObject(added, new Point(100.0, 100.0));

            Assert.AreEqual("\"renamed_static\"", StaticOf(viewModel).Value);
        });

    [TestMethod]
    public void TheShownListsFollowTheLevel_AndKeepTheValueOfANode()
        => Run((rig, viewModel) =>
        {
            NodeEditor(viewModel).CreateNodeForObject(rig.Handles.Statue, new Point(300.0, 300.0));

            string value = StaticOf(viewModel).Value;
            ArgumentViewModel argument = ArgumentOf(viewModel);
            var list = new ComboBox { DataContext = argument, DisplayMemberPath = nameof(ArgumentListItem.Display) };

            list.SetBinding(ItemsControl.ItemsSourceProperty, nameof(ArgumentViewModel.Items));
            list.SetBinding(System.Windows.Controls.Primitives.Selector.SelectedItemProperty, nameof(ArgumentViewModel.SelectedItem));
            ShownView.Pump();

            StaticInstance added = AddStatic(rig, "brand_new_static");

            rig.Workspace.Document.AnnounceObjectChange(added, ObjectChangeType.Add);
            SurfaceRig.Pump();

            Assert.IsTrue(argument.Items.Any(static item => item.Value == "\"brand_new_static\""), "The new object is in the list.");
            Assert.AreEqual(value, argument.SelectedItem?.Value);
            Assert.AreEqual(value, StaticOf(viewModel).Value);

            // The entry goes with its object. The node keeps the name until the user picks another object, and shows that nothing is chosen.
            Room room = rig.Handles.Statue.Room;

            room.RemoveObject(rig.Workspace.Level, rig.Handles.Statue);
            rig.Workspace.Document.AnnounceObjectChange(rig.Handles.Statue, ObjectChangeType.Remove, room);
            SurfaceRig.Pump();

            Assert.IsNull(argument.SelectedItem);
            Assert.AreEqual(value, StaticOf(viewModel).Value);

            argument.HandleDrop(added);

            Assert.AreEqual("\"brand_new_static\"", StaticOf(viewModel).Value);
        });

    [TestMethod]
    [DataRow("CLASSIC_ROLLINGBALL", "CLASSIC_ROLLING_BALL")]
    [DataRow("CLASSIC_ROLLING_BALL", "CLASSIC_ROLLING_BALL")]
    [DataRow("INVENTORY_POLAROID", "INVENTORY_PHOTO")]
    public void AnObjectThatWasSavedUnderAFormerName_StaysTheSameObject(string savedName, string name)
        => Run((rig, _) =>
        {
            const string prefix = "TEN.Objects.ObjID.";
            var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

            // The first object of the list is another one.
            foreach (uint id in new uint[] { 0, 433, 1004 })
                wad.Moveables.Add(new WadMoveableId(id), new WadMoveable(new WadMoveableId(id)));

            rig.Workspace.Level.Settings.Wads.Add(InMemoryWad.Create(wad));

            List<TriggerNodeArgument> arguments = [new TriggerNodeArgument { Name = "slot", Value = prefix + savedName }];
            var argument = new ArgumentViewModel(arguments, 0, new ArgumentLayout { Type = ArgumentType.WadSlots }, new ArgumentDataProvider(rig.Workspace.Get<EventSetEditorLevel>(), []));

            Assert.AreEqual(name, argument.SelectedItem?.Display);
            Assert.AreEqual(prefix + name, arguments[0].Value);
        });

    [TestMethod]
    [DataRow("\"gone\"")]
    [DataRow("TEN.Something")]
    public void ANameThatIsNotInTheList_StaysInTheNode_AndNothingIsChosen(string value)
        => Run((rig, _) =>
        {
            (ArgumentViewModel argument, List<TriggerNodeArgument> arguments) = OpenStatic(rig, value);

            Assert.IsNotNull(rig.Handles.Statue.LuaName, "The list has another object.");
            Assert.AreEqual(1, argument.Items.Count);
            Assert.IsNull(argument.SelectedItem);
            Assert.AreEqual(value, arguments[0].Value);

            argument.SelectedItem = argument.Items[0];
            Assert.AreEqual(argument.Items[0].Value, arguments[0].Value, "The choice of the user counts.");
        });

    [TestMethod]
    [DataRow("")]
    [DataRow("0")]
    [DataRow("7")]
    [DataRow("false")]
    public void AnEmptyValueOrANumber_TakesAnEntryOfTheList(string value)
        => Run((rig, _) =>
        {
            (ArgumentViewModel argument, List<TriggerNodeArgument> arguments) = OpenStatic(rig, value);

            Assert.AreEqual(argument.Items[0], argument.SelectedItem);
            Assert.AreEqual(argument.Items[0].Value, arguments[0].Value);
        });

    private static (ArgumentViewModel ViewModel, List<TriggerNodeArgument> Arguments) OpenStatic(SurfaceRig rig, string value)
    {
        List<TriggerNodeArgument> arguments = [new TriggerNodeArgument { Name = "static", Value = value }];
        return (new ArgumentViewModel(arguments, 0, new ArgumentLayout { Type = ArgumentType.Statics }, new ArgumentDataProvider(rig.Workspace.Get<EventSetEditorLevel>(), [])), arguments);
    }

    private static StaticInstance AddStatic(SurfaceRig rig, string name)
    {
        var instance = new StaticInstance { WadObjectId = rig.Handles.Statue.WadObjectId, LuaName = name };

        rig.Handles.Hall.AddObject(rig.Workspace.Level, instance);

        return instance;
    }

    private static NodeEditorViewModel NodeEditor(EventSetEditorWindowViewModel viewModel)
        => viewModel.NodeEditor ?? throw new InvalidOperationException("The event has nodes.");

    private static ArgumentViewModel ArgumentOf(EventSetEditorWindowViewModel viewModel)
        => NodeEditor(viewModel).Nodes[^1].Arguments[0];

    private static TriggerNodeArgument StaticOf(EventSetEditorWindowViewModel viewModel)
        => NodeEditor(viewModel).Nodes[^1].Node.Arguments[0];

    private static void Run(Action<SurfaceRig, EventSetEditorWindowViewModel> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            var set = new VolumeEventSet { Name = "Nodes" };

            foreach (Event entry in set.Events.Values)
                entry.Mode = EventSetMode.NodeEditor;

            if (string.IsNullOrEmpty(rig.Handles.Statue.LuaName))
                rig.Handles.Statue.LuaName = "statue";

            rig.Workspace.Level.Settings.VolumeEventSets.Add(set);
            rig.Workspace.Selection.SelectObject(null);

            var viewModel = rig.Workspace.MakeTool<EventSetEditorWindowViewModel>(false);

            viewModel.SelectedSet = set;

            try
            {
                body(rig, viewModel);
            }
            finally
            {
                viewModel.OnWindowClosed();
            }
        });
}

using System.Windows.Controls;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.DockableViews.RoomOptions;

/// <summary>What is typed into the tags box of the Room Options panel is in the room at once, so saving the level right after typing saves it.</summary>
[TestClass]
[DoNotParallelize]
public class RoomTagsInputTests
{
    [TestMethod]
    public void EveryLetterIsInTheRoom_AndTheWholeInputIsOneUndoStep()
        => Run((rig, view, input) =>
        {
            Room room = rig.Handles.Hall;
            string before = Tags(room);

            rig.Workspace.Undo.ClearAll();

            foreach (string text in new[] { "m", "main", "main ", "main c", "main cave" })
            {
                input.Text = text;
                ShownView.Pump();

                Assert.AreEqual(text, input.Text, "The box keeps what was typed.");
                Assert.AreEqual(text.Trim(), Tags(room));
            }

            rig.Workspace.Undo.Undo();
            ShownView.Pump();

            Assert.AreEqual(before, Tags(room));
            Assert.AreEqual(before, input.Text);
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible, "One step.");
        });

    [TestMethod]
    public void AnotherRoomWhileTyping_KeepsTheTagsOfTheFirst()
        => Run((rig, view, input) =>
        {
            input.Text = "main cave";
            rig.Workspace.Selection.SelectRooms([rig.Handles.Annex]);
            SurfaceRig.Pump();
            ShownView.Pump();

            Assert.AreEqual("main cave", Tags(rig.Handles.Hall));
            Assert.AreEqual(string.Empty, Tags(rig.Handles.Annex));
            Assert.AreEqual(string.Empty, input.Text);
        });

    [TestMethod]
    public void AClickIntoTheBoxAndOutOfItChangesNothing()
        => Run((rig, view, input) =>
        {
            Room room = rig.Handles.Hall;

            // A level of an older version can have capitals in its tags.
            room.Properties.Tags = ["Main", "CAVE"];
            rig.Workspace.Document.AnnounceRoomPropertiesChange(room);
            ShownView.Pump();
            rig.Workspace.Undo.ClearAll();
            rig.Workspace.Document.MarkSaved();

            ShownView.Focus(input);
            ShownView.Focus(ShownView.Find<CheckBox>(view).First(static box => box is { IsVisible: true, IsEnabled: true }));

            Assert.AreEqual("Main CAVE", Tags(room));
            Assert.AreEqual("Main CAVE", input.Text);
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
        });

    [TestMethod]
    public void OneClickTakesASuggestion()
        => Run((rig, view, input) =>
        {
            rig.Handles.Annex.Properties.Tags = ["cavern", "cavity"];
            rig.Workspace.Document.AnnounceRoomListChange();
            SurfaceRig.Pump();

            input.Text = "main cav";
            ShownView.Pump();

            ListBox list = view.tagsBox.SuggestionBox ?? throw new InvalidOperationException("The box has a list.");

            Assert.IsTrue(view.tagsBox.IsSuggestionVisible);
            ShownView.Click((ListBoxItem)list.ItemContainerGenerator.ContainerFromItem("cavity"));

            Assert.AreEqual("main cavity", input.Text);
            Assert.AreEqual("main cavity", Tags(rig.Handles.Hall));
            Assert.IsFalse(view.tagsBox.IsSuggestionVisible);
        });

    private static void Run(Action<SurfaceRig, RoomOptionsView, TextBox> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            rig.Workspace.Selection.SelectRooms([rig.Handles.Hall]);

            var view = new RoomOptionsView();
            TestPanels.Of(rig.Workspace).Attach(view);

            using (new ShownView(view, width: 340.0, height: 700.0))
            {
                TextBox input = view.tagsBox.InputTextBox ?? throw new InvalidOperationException("The box has a text box.");

                ShownView.Focus(input);
                body(rig, view, input);
            }

            view.Cleanup();
        });

    private static string Tags(Room room)
        => string.Join(' ', room.Properties.Tags);
}

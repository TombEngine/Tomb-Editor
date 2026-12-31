using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.WPF.Features.AnimatedTextures;

namespace TombEditor.Tests.Features.Dialogs.AnimatedTextures;

/// <summary>The frames and the numbers of the animated textures window.</summary>
[TestClass]
[DoNotParallelize]
public class AnimatedTexturesWindowTests
{
    [TestMethod]
    public void DeleteRemovesAllSelectedFrames()
        => Run((_, viewModel, grid) =>
        {
            Select(viewModel, grid, 1, 3);
            viewModel.DeleteFrameCommand.Execute(null);

            Assert.AreEqual("1 3 5", Repeats(viewModel));
            Assert.AreEqual(3, viewModel.SelectedFrame?.Repeat);
        });

    [TestMethod]
    public void MoveTakesAllSelectedFrames_AndTheyStaySelected()
        => Run((_, viewModel, grid) =>
        {
            Select(viewModel, grid, 1, 2);
            viewModel.MoveFrameUpCommand.Execute(null);
            ShownView.Pump();

            Assert.AreEqual("2 3 1 4 5", Repeats(viewModel));

            viewModel.MoveFrameUpCommand.Execute(null);
            ShownView.Pump();

            Assert.AreEqual("2 3 1 4 5", Repeats(viewModel), "At the top they keep their order.");
            Assert.AreEqual(2, grid.SelectedItems.Count);

            for (int count = 0; count < 4; count++)
            {
                viewModel.MoveFrameDownCommand.Execute(null);
                ShownView.Pump();
            }

            Assert.AreEqual("1 4 5 2 3", Repeats(viewModel));
        });

    [TestMethod]
    public void ARepeatCountIsKept_WhenTheWindowClosesAfterTab()
        => Run((rig, viewModel, grid) =>
        {
            grid.CurrentCell = new DataGridCellInfo(viewModel.Frames[0], grid.Columns[1]);
            ShownView.Focus(grid);

            Assert.IsTrue(grid.BeginEdit());
            ShownView.Pump();

            ShownView.Find<TextBox>(grid).Single().Text = "7";

            // Tab leaves the cell, not the row.
            Assert.IsTrue(grid.CommitEdit(DataGridEditingUnit.Cell, exitEditingMode: true));

            Window.GetWindow(grid)?.Close();
            ShownView.Pump();

            Assert.AreEqual(7, rig.Workspace.Level.Settings.AnimatedTextureSets[0].Frames[0].Repeat);
        });

    [TestMethod]
    public void TheTextureOfAFrameIsPickedInItsCell()
        => Run((rig, viewModel, grid) =>
        {
            var other = new LevelTexture(rig.Workspace.Level.Settings, string.Empty);

            rig.Workspace.Level.Settings.Textures.Add(other);
            grid.CurrentCell = new DataGridCellInfo(viewModel.Frames[0], grid.Columns[2]);
            ShownView.Focus(grid);

            Assert.IsTrue(grid.BeginEdit());
            ShownView.Pump();

            ComboBox textures = ShownView.Find<ComboBox>(grid).Single();

            Assert.IsTrue(textures.IsVisible);
            Assert.AreEqual(0, ShownView.Find<TextBox>(grid).Count(static box => box.IsVisible && box.TemplatedParent is DataGridCell));
            Assert.AreSame(rig.Handles.Texture, textures.SelectedItem);

            textures.SelectedItem = other;
            Assert.IsTrue(grid.CommitEdit(DataGridEditingUnit.Row, exitEditingMode: true));
            ShownView.Pump();

            Assert.AreSame(other, rig.Workspace.Level.Settings.AnimatedTextureSets[0].Frames[0].Texture);
        });

    [TestMethod]
    public void TheNumbersOfALevelThatAreHigh_StayAsTheyAre()
        => Run((rig, viewModel, _) =>
        {
            AnimatedTextureSet set = rig.Workspace.Level.Settings.AnimatedTextureSets[0];

            Assert.AreEqual(500.5f, set.Fps);

            NumericUpDown speed = SpeedOf(viewModel);

            Assert.AreEqual(500.5, speed.Value, 0.01);

            viewModel.SelectedAnimationType = AnimatedTextureAnimationType.UVRotate;
            ShownView.Pump();

            Assert.AreEqual(720.55f, set.TenUvRotateDirection);
            Assert.AreEqual(300.25f, set.TenUvRotateSpeed);
        });

    [TestMethod]
    public void TheCaptionsNameTheUnits()
        => Run((_, viewModel, _) =>
        {
            string frames = viewModel.SpeedCaption;
            string rotation = viewModel.UvRotateCaption;

            viewModel.SelectedAnimationType = AnimatedTextureAnimationType.UVRotate;

            StringAssert.Contains(viewModel.SpeedCaption, "ycles");
            StringAssert.Contains(viewModel.UvRotateCaption, "degrees");
            Assert.AreNotEqual(frames, viewModel.SpeedCaption);
            Assert.AreNotEqual(rotation, viewModel.UvRotateCaption);
        });

    [TestMethod]
    public void ReplacedSettingsCloseTheWindow_AndItsEditsStayInTheSettingsThatItEdited()
        => Run((rig, viewModel, _) =>
        {
            var edited = rig.Workspace.Level.Settings;
            var replaced = edited.Clone();

            viewModel.Frames[0].Repeat = 9;

            // The new settings have other textures too, so the window hears of the textures before it hears of the settings.
            replaced.Textures.Add(new LevelTexture(replaced, string.Empty));
            rig.Workspace.Document.UpdateLevelSettings(replaced);

            Assert.AreEqual(true, viewModel.DialogResult);
            Assert.AreEqual(9, edited.AnimatedTextureSets[0].Frames[0].Repeat);
            Assert.AreEqual(1, rig.Workspace.Level.Settings.AnimatedTextureSets[0].Frames[0].Repeat);
        });

    [TestMethod]
    public void AnotherLevelClosesTheWindow_AndGetsNoUndoStepOfTheEdits()
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var context = rig.Workspace.MakeTool<TombEditorAnimatedTexturesContext>();
            var levels = new List<Level>();

            context.OnContextInvalidated = () => levels.Add(rig.Workspace.Level);
            context.AnimatedTextureSets.Clear();

            Level opened = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);

            rig.Workspace.Open(opened);
            context.RecordChanges();

            Assert.AreSame(opened, levels.Distinct().Single(), "The window closes when the new level is open already.");
            Assert.IsFalse(rig.Workspace.Undo.UndoPossible);
            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges);
        });

    private static AnimatedTexturesWindow? s_view;

    private static NumericUpDown SpeedOf(AnimatedTexturesWindowViewModel viewModel)
        => ShownView.Find<NumericUpDown>(s_view ?? throw new InvalidOperationException("The window is shown."))
            .First(box => box.IsVisible && Math.Abs(box.Value - viewModel.Fps) < 0.01);

    private static void Select(AnimatedTexturesWindowViewModel viewModel, DataGrid grid, params int[] indices)
    {
        grid.UnselectAll();

        foreach (int index in indices)
            _ = grid.SelectedItems.Add(viewModel.Frames[index]);

        ShownView.Pump();
    }

    // The frames are told apart by their repeat count.
    private static string Repeats(AnimatedTexturesWindowViewModel viewModel)
        => string.Join(' ', viewModel.Frames.Select(static frame => frame.Repeat));

    private static void Run(Action<SurfaceRig, AnimatedTexturesWindowViewModel, DataGrid> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            List<AnimatedTextureSet> sets = rig.Workspace.Level.Settings.AnimatedTextureSets;
            var set = new AnimatedTextureSet
            {
                Name = "Frames",
                AnimationType = AnimatedTextureAnimationType.Frames,
                Fps = 500.5f,
                TenUvRotateSpeed = 300.25f,
                TenUvRotateDirection = 720.55f
            };

            for (int index = 0; index < 5; index++)
            {
                set.Frames.Add(new AnimatedTextureFrame
                {
                    Texture = rig.Handles.Texture,
                    TexCoord1 = new Vector2(64.0f, 0.0f),
                    TexCoord2 = new Vector2(64.0f, 64.0f),
                    TexCoord3 = new Vector2(0.0f, 64.0f),
                    Repeat = index + 1
                });
            }

            sets.Clear();
            sets.Add(set);

            using var context = rig.Workspace.MakeTool<TombEditorAnimatedTexturesContext>();
            var viewModel = new AnimatedTexturesWindowViewModel(context, new WpfAnimatedTextureMapView().Reading(rig.Workspace));

            s_view = new AnimatedTexturesWindow();

            using (new ShownView(s_view, viewModel, 1000.0, 700.0))
                body(rig, viewModel, ShownView.Find<DataGrid>(s_view).Single());

            s_view = null;
        });
}

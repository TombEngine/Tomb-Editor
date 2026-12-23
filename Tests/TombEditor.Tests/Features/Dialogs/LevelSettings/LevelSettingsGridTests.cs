using System.Collections;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TestSupport;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Dialogs;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The buttons beside the lists of the level settings, and the Delete key in them, act on every selected row, in the window that the editor opens.</summary>
[TestClass]
[DoNotParallelize]
public class LevelSettingsGridTests
{
    [TestMethod]
    public void Textures()
        => MoveAndDelete(static window => new(window.Textures, window.DeleteTextureCommand, window.MoveTextureUpCommand, window.MoveTextureDownCommand));

    [TestMethod]
    public void ObjectFiles()
        => MoveAndDelete(static window => new(window.WadRows, window.DeleteWadCommand, window.MoveWadUpCommand, window.MoveWadDownCommand));

    [TestMethod]
    public void ImportedGeometry()
        => MoveAndDelete(static window => new(window.ImportedGeometries, window.DeleteImportedGeometryCommand));

    [TestMethod]
    public void SoundCatalogs()
        => MoveAndDelete(static window => new(window.SoundCatalogs, window.DeleteSoundCatalogCommand, window.MoveSoundCatalogUpCommand, window.MoveSoundCatalogDownCommand));

    [TestMethod]
    public void SamplePaths()
        => MoveAndDelete(static window => new(window.SampleRows, window.DeleteSampleCommand, window.MoveSampleUpCommand, window.MoveSampleDownCommand));

    [TestMethod]
    public void NewTexturesAreSelected()
        => AddSelectsTheNewRow(static window => window.Textures, static window =>
        {
            window.AddTextureFiles(["new1.png", "new2.png"]);

            return Task.CompletedTask;
        });

    [TestMethod]
    public void NewObjectFilesAreSelected()
        => AddSelectsTheNewRow(static window => window.WadRows, static window => window.AddWadFilesAsync(["new1.wad2", "new2.wad2"]));

    [TestMethod]
    public void NewSoundCatalogsAreSelected()
        => AddSelectsTheNewRow(static window => window.SoundCatalogs, static window => window.AddSoundCatalogFilesAsync(["new1.xml", "new2.xml"]));

    [TestMethod]
    public void ANewSampleFolderIsSelected()
        => AddSelectsTheNewRow(static window => window.SampleRows, static window =>
        {
            window.AddSampleFolder("NewSounds");

            return Task.CompletedTask;
        });

    [TestMethod]
    public void TheFilterOfTheSoundList_ChangesNeitherTheSoundsOfTheLevelNorTheMarkedRow()
        => Run((view, viewModel) =>
        {
            viewModel.SelectAllSoundsCommand.Execute(null);

            DataGrid grid = ShowGrid(view, viewModel.ShownSoundInfos.Items);
            SearchBox filter = ShownView.Find<SearchBox>(view).Single(static box => box.Name == "SoundFilterBox");
            SoundInfoRow[] rows = [.. viewModel.SoundInfos];
            SoundInfoRow marked = rows[1];

            Assert.AreEqual(3, rows.Length);
            Select(grid, marked);
            marked.Selected = false;

            filter.Text = rows[0].Name;
            Assert.AreEqual(3, grid.Items.Count, "The filter waits for the end of the typing.");
            ShownView.Focus(filter);
            Assert.IsTrue(ShownView.Press(filter, Key.Enter));
            ShownView.Pump();

            Assert.AreSame(rows[0], grid.Items.Cast<object>().Single());
            Assert.AreEqual(0, grid.SelectedItems.Count);
            CollectionAssert.AreEqual(new[] { true, false, true }, rows.Select(static row => row.Selected).ToArray());

            filter.Clear();
            ShownView.Pump();
            CollectionAssert.AreEqual(rows, grid.Items);
            Assert.AreSame(marked, grid.SelectedItem, "The row is marked again.");
            CollectionAssert.AreEqual(new[] { true, false, true }, rows.Select(static row => row.Selected).ToArray());
        }, static settings =>
        {
            string file = Path.GetTempFileName();

            try
            {
                File.WriteAllText(file, "WOLF: wolf VOL60\nBEAR: bear VOL60\nLION: lion VOL60\n");
                File.Move(file, file + ".txt");
                settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, file + ".txt"));
            }
            finally
            {
                File.Delete(file + ".txt");
            }
        });

    // Of several new rows the last one is selected, whatever was selected before.
    private static void AddSelectsTheNewRow(Func<LevelSettingsWindowViewModel, IList> getRows, Func<LevelSettingsWindowViewModel, Task> add)
        => Run((view, viewModel) =>
        {
            IList rows = getRows(viewModel);
            DataGrid grid = ShowGrid(view, rows);

            Select(grid, rows[0]!, rows[1]!);

            Task added = add(viewModel);

            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                ShownView.Pump();

                return added.IsCompleted;
            }, TimeSpan.FromSeconds(30)));

            added.GetAwaiter().GetResult();
            ShownView.Pump();

            Assert.IsTrue(rows.Count > 4);
            Assert.AreSame(rows[^1], grid.SelectedItems.Cast<object>().Single());
        });

    private sealed record ListOfTheWindow(IList Rows, ICommand Delete, ICommand? Up = null, ICommand? Down = null);

    private static void MoveAndDelete(Func<LevelSettingsWindowViewModel, ListOfTheWindow> getList)
        => Run((view, viewModel) =>
        {
            ListOfTheWindow list = getList(viewModel);
            DataGrid grid = ShowGrid(view, list.Rows);
            object[] rows = [.. list.Rows.Cast<object>()];

            Assert.AreEqual(4, rows.Length);
            Assert.IsFalse(ButtonOf(view, list.Delete).IsEnabled, "Nothing is selected.");

            Select(grid, rows[1], rows[2]);

            if (list.Up is not null && list.Down is not null)
            {
                Click(ButtonOf(view, list.Up));
                CollectionAssert.AreEqual(new[] { rows[1], rows[2], rows[0], rows[3] }, list.Rows);

                Click(ButtonOf(view, list.Down));
                CollectionAssert.AreEqual(rows, list.Rows, "The rows are still selected after a move.");
            }

            DataGridCell cell = ShownView.Find<DataGridCell>(grid.ItemContainerGenerator.ContainerFromItem(rows[1])).First(static cell => cell.Focusable);

            ShownView.Focus(cell);
            _ = ShownView.Press(cell, Key.Delete);
            CollectionAssert.AreEqual(new[] { rows[0], rows[3] }, list.Rows, "The Delete key takes both rows.");

            Select(grid, rows[0], rows[3]);
            Click(ButtonOf(view, list.Delete));
            Assert.AreEqual(0, list.Rows.Count, "The button takes both rows.");
        });

    private static DataGrid ShowGrid(LevelSettingsWindow view, IEnumerable rows)
    {
        TabControl tabs = ShownView.Find<TabControl>(view).First();

        for (int index = 0; index < tabs.Items.Count; index++)
        {
            tabs.SelectedIndex = index;
            ShownView.Pump();

            if (ShownView.Find<DataGrid>(view).FirstOrDefault(grid => grid.IsVisible && ReferenceEquals(grid.ItemsSource, rows)) is { } found)
                return found;
        }

        throw new AssertFailedException("No tab shows the list.");
    }

    private static Button ButtonOf(LevelSettingsWindow view, ICommand command)
        => ShownView.Find<Button>(view).First(button => button.IsVisible && ReferenceEquals(button.Command, command));

    private static void Click(Button button)
    {
        Assert.IsTrue(button.IsEnabled);

        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        ShownView.Pump();
    }

    private static void Select(DataGrid grid, params object[] rows)
    {
        grid.UnselectAll();

        foreach (object row in rows)
            _ = grid.SelectedItems.Add(row);

        ShownView.Pump();
    }

    private static void Run(Action<LevelSettingsWindow, LevelSettingsWindowViewModel> body, Action<TombLib.LevelData.LevelSettings>? change = null)
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using Editor editor = UndoTestSupport.CreateEditor();
            var settings = editor.Level.Settings;

            // The question before models are deleted.
            Mock.Get(scope.Messages).SetReturnsDefault(true);

            settings.Textures.Clear();
            settings.Wads.Clear();
            settings.ImportedGeometries.Clear();
            settings.SoundCatalogs.Clear();
            settings.WadSoundPaths.Clear();

            for (int index = 0; index < 4; index++)
            {
                settings.Textures.Add(new LevelTexture());
                settings.Wads.Add(new ReferencedWad());
                settings.ImportedGeometries.Add(new ImportedGeometry());
                settings.SoundCatalogs.Add(new ReferencedSoundCatalog());
                settings.WadSoundPaths.Add(new WadSoundPath("Sounds" + index));
            }

            change?.Invoke(settings);

            using ServiceProvider provider = new ServiceCollection().AddDialogHost(EditorDialogCatalog.Register).BuildServiceProvider();
            var viewModel = new LevelSettingsWindowViewModel(editor);

            provider.GetRequiredService<DialogHost>().ShowTool(viewModel);
            ShownView.Pump();

            LevelSettingsWindow view = Application.Current.Windows.OfType<Window>().SelectMany(ShownView.Find<LevelSettingsWindow>).Single();

            try
            {
                body(view, viewModel);
            }
            finally
            {
                Window.GetWindow(view)?.Close();
                ShownView.Pump();
            }
        });
}

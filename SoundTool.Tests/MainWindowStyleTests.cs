using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.Services;
using SoundTool.ViewModels;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using TestSupport;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Tests;

/// <summary>Checks that the main window uses the DarkUI search box and the status severity instead of a plain text box and a colour of its own.</summary>
[TestClass]
[DoNotParallelize]
public class MainWindowStyleTests
{
    [TestMethod]
    public void SearchFieldIsASearchBoxThatSubmitsTheSearch()
    {
        StaUiThread.Run(() =>
        {
            var viewModel = CreateViewModel();
            var window = new MainWindow(new Configuration(), viewModel);

            Flush();

            var search = FindDescendants<SearchBox>(window).Single();

            Assert.AreSame(viewModel.SearchCommand, search.SubmitCommand);

            search.Text = "step";

            Flush();

            Assert.AreEqual("step", viewModel.SearchText);
        });
    }

    [TestMethod]
    public void SamplesThatWereNotFoundAreRowsWithTheErrorSeverity()
    {
        StaUiThread.Run(() =>
        {
            var window = new MainWindow(new Configuration(), CreateViewModel());
            var samples = FindDescendants<DataGrid>(window).Single(grid => grid.RowStyle is not null);
            var row = new DataGridRow { Style = samples.RowStyle, DataContext = new SampleViewModel("missing.wav") { ResolvedPath = "[not found]" } };

            row.ApplyTemplate();
            row.Measure(new Size(200.0, 30.0));
            Flush();

            Assert.AreEqual(StatusSeverity.Error, Status.GetSeverity(row));

            row.DataContext = new SampleViewModel("found.wav") { ResolvedPath = "C:\found.wav" };

            Flush();

            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(row));
        });
    }

    private static MainViewModel CreateViewModel()
        => new(new Configuration(), new Dialogs(), new Messages());

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static IEnumerable<T> FindDescendants<T>(DependencyObject root)
        where T : DependencyObject
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match)
                yield return match;

            foreach (var descendant in FindDescendants<T>(child))
                yield return descendant;
        }
    }

    private sealed class Dialogs : ISoundToolDialogs
    {
        public string? OpenFile(string title, string filter, string? initialPath = null) => null;
        public string[] OpenSamples(string? initialDirectory = null) => [];
        public string? SaveFile(string title, string filter, string? initialPath = null) => null;
        public string? SelectFolder(string title, string? initialPath = null) => null;
        public string? Prompt(string title, string label, string value = "") => null;
        public void ShowOptions(Configuration configuration) { }
        public void ShowAbout() { }
        public void Close() { }
    }

    private sealed class Messages : IMessageService
    {
        public void ShowInformation(string message, string caption = "Information") { }
        public void ShowError(string message, string caption = "Error") { }
        public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false) => true;

        public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue,
            T? cancelValue = null, T? defaultValue = null, bool isRisky = false) where T : struct => yesValue;
    }
}

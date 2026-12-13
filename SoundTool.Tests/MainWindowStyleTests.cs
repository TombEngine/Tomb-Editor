using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SoundTool.ViewModels;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using TestSupport;

namespace SoundTool.Tests;

/// <summary>Checks that the main window uses the DarkUI search box and the status severity instead of a plain text box and a color of its own.</summary>
[TestClass]
[DoNotParallelize]
public class MainWindowStyleTests
{
    [TestMethod]
    public void SearchFieldIsASearchBoxThatSubmitsTheSearch()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var viewModel = host.ViewModel;
            var window = host.Provider.GetRequiredService<MainWindow>();

            Flush();

            var search = FindDescendants<SearchBox>(window).Single();

            Assert.AreSame(window.Commands["sound.findNext"], search.SubmitCommand, "The search runs through the command host.");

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
            using var host = new SoundToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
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
}

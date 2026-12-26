using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF;
using TestSupport;
using TombEditor.Features.Dialogs.Operation;
using TombLib.Utils;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Theming;

[TestClass]
[DoNotParallelize]
public class OperationDialogThemeTests
{
    [TestCleanup]
    public void RestoreDark()
        => StaUiThread.Run(() => ThemeManager.Apply(Theme.Dark));

    [TestMethod]
    public void TheViewModelReportsSeveritiesAndTheViewMapsThemToStatusColors()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var viewModel = new OperationDialogWindowViewModel("Test", false, false, (_, _) => { }, new LocalizationService());
            var reporter = (IProgressReporter)viewModel;

            reporter.ReportInfo("plain");
            reporter.ReportWarn("careful");
            Pump();

            Assert.AreEqual(StatusSeverity.None, viewModel.LogEntries[0].Severity);
            Assert.AreEqual(StatusSeverity.Warning, viewModel.LogEntries[1].Severity);

            var view = new OperationDialogWindow { DataContext = viewModel };

            view.Measure(new Size(600, 420));
            view.Arrange(new Rect(0, 0, 600, 420));
            view.UpdateLayout();

            var list = FindList(view);
            var rows = Enumerable.Range(0, 2).Select(index => (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(index)).ToList();

            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(rows[0]));
            Assert.AreEqual(StatusSeverity.Warning, Status.GetSeverity(rows[1]));

            viewModel.LogSeverity = StatusSeverity.Success;

            var success = ((SolidColorBrush)Application.Current.FindResource("Brush_Status_Success_Background")).Color;

            Assert.AreEqual(success, ((SolidColorBrush)list.Background).Color);

            viewModel.LogSeverity = StatusSeverity.Error;

            var error = ((SolidColorBrush)Application.Current.FindResource("Brush_Status_Error_Background")).Color;

            Assert.AreEqual(error, ((SolidColorBrush)list.Background).Color);
        });
    }

    [TestMethod]
    public void TheLogKeepsItsLastEntryInSightWhileEntriesAreAdded()
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var viewModel = new OperationDialogWindowViewModel("Test", false, false, (_, _) => { }, new LocalizationService());
            var reporter = (IProgressReporter)viewModel;
            var view = new OperationDialogWindow { DataContext = viewModel };
            var window = new Window
            {
                Content = view,
                Width = 600,
                Height = 160,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            window.Show();

            try
            {
                for (int index = 0; index < 100; index++)
                    reporter.ReportInfo("entry " + index);

                // The entries arrive on the dispatcher, the behavior then asks the list to scroll, and the scroll waits for a layout pass.
                for (int round = 0; round < 3; round++)
                {
                    window.UpdateLayout();

                    Pump();
                }

                ScrollViewer scroller = FindScroller(FindList(view)) ?? throw new AssertFailedException("The list has no scroll viewer.");

                Assert.AreEqual(100, viewModel.LogEntries.Count);
                Assert.IsTrue(scroller.ScrollableHeight > 0, "The entries do not fit.");
                Assert.AreEqual(scroller.ScrollableHeight, scroller.VerticalOffset, 0.5, "The last entry is in sight.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            ScrollViewer? found = child as ScrollViewer ?? FindScroller(child);

            if (found is not null)
                return found;
        }

        return null;
    }

    private static ListBox FindList(DependencyObject parent)
        => FindListOrNull(parent) ?? throw new AssertFailedException("The dialog has no list.");

    private static ListBox? FindListOrNull(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);

            if (child is ListBox list)
                return list;

            if (FindListOrNull(child) is { } found)
                return found;
        }

        return null;
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();

        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }
}

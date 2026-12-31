using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.Features.Dialogs.TexturePreview;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>What the level settings show beside a path: the absolute path, the picture or why there is none, and the place of a preview window.</summary>
[TestClass]
[DoNotParallelize]
public class LevelSettingsPreviewTests
{
    private static readonly Rect s_window = new(100.0, 100.0, 1000.0, 800.0);
    private static readonly Size s_preview = new(300.0, 400.0);

    [TestMethod]
    public void APreviewStandsLeftOfItsCell_CenteredOnIt()
    {
        Point place = LevelSettingsWindow.FitPreview(new Rect(700.0, 500.0, 60.0, 20.0), s_window, s_preview, scale: 1.0);

        Assert.AreEqual(new Point(395.0, 310.0), place);
    }

    [TestMethod]
    public void TheMarginsGrowWithTheScale()
    {
        Point place = LevelSettingsWindow.FitPreview(new Rect(-700.0, 850.0, 90.0, 30.0), new Rect(-1000.0, 100.0, 1000.0, 800.0), new Size(450.0, 600.0), scale: 1.5);

        Assert.AreEqual(new Point(-1157.5, 292.5), place);
    }

    [TestMethod]
    public void APreviewStaysInsideTheWindow()
    {
        Assert.AreEqual(105.0, LevelSettingsWindow.FitPreview(new Rect(700.0, 150.0, 60.0, 20.0), s_window, s_preview, scale: 1.0).Y);
        Assert.AreEqual(495.0, LevelSettingsWindow.FitPreview(new Rect(700.0, 850.0, 60.0, 20.0), s_window, s_preview, scale: 1.0).Y);
        Assert.AreEqual(105.0, LevelSettingsWindow.FitPreview(new Rect(700.0, 850.0, 60.0, 20.0), s_window, new Size(300.0, 2000.0), scale: 1.0).Y, "The top is what the user needs.");
    }

    [TestMethod]
    public void APreviewThatLosesTheFocus_ClosesOnlyAfterTheOtherWindowHasIt()
        => StaUiThread.Run(() =>
        {
            using Workspace workspace = Workspace.Create();
            var other = new Window { Width = 200.0, Height = 100.0, ShowInTaskbar = false };
            var preview = new TexturePreviewWindow { DataContext = new TexturePreviewWindowViewModel(null, workspace.Get<TextureMapSource>()) };
            bool isClosed = false;
            bool? wasClosedInside = null;

            preview.Closed += (_, _) => isClosed = true;
            preview.Deactivated += (_, _) => wasClosedInside ??= isClosed;

            try
            {
                other.Show();
                preview.Owner = other;
                preview.Show();
                preview.Activate();
                other.Activate();
                ShownView.Pump();

                Assert.IsFalse(wasClosedInside, "Closed during the change, Windows brings the window of another program to the front.");
                Assert.IsTrue(isClosed);
            }
            finally
            {
                other.Close();
            }
        });

    [TestMethod]
    [DataRow(0x0201, -2, true)]
    [DataRow(0x0204, -2, true)]
    [DataRow(0x0200, -2, false)]
    [DataRow(0x0201, 1, false)]
    public void APreviewClosesAtAClickOnAWindowThatIsBlocked(int mouseMessage, int hitTest, bool isClosedByIt)
        => StaUiThread.Run(() =>
        {
            using Workspace workspace = Workspace.Create();
            var blocked = new Window { Width = 200.0, Height = 100.0, ShowInTaskbar = false };
            var preview = new TexturePreviewWindow { DataContext = new TexturePreviewWindowViewModel(null, workspace.Get<TextureMapSource>()) };
            bool isClosed = false;

            preview.Closed += (_, _) => isClosed = true;

            try
            {
                blocked.Show();
                BlockedWindowClicks.CloseOnClick(preview);
                preview.Show();
                ShownView.Pump();

                // What Windows sends to a disabled window under the pointer.
                _ = SendMessage(new WindowInteropHelper(blocked).Handle, 0x0020, 0, (mouseMessage << 16) | (hitTest & 0xFFFF));
                ShownView.Pump();

                Assert.AreEqual(isClosedByIt, isClosed);
            }
            finally
            {
                if (!isClosed)
                    preview.Close();

                blocked.Close();
            }
        });

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, int message, nint wordParameter, nint longParameter);

    [TestMethod]
    public void APathShowsItsAbsolutePath_WhichFollowsTheText()
        => StaUiThread.Run(() =>
        {
            var settings = new TombLib.LevelData.LevelSettings { LevelFilePath = @"C:\Levels\Test\level.prj2" };
            string directory = TombLib.LevelData.LevelSettings.VariableCreate(VariableType.LevelDirectory);
            var box = new TextBox { Text = directory + @"\first.png" };

            PathToolTip.SetSettings(box, settings);

            using (new ShownView(box, width: 300.0, height: 100.0))
            {
                Assert.AreEqual(@"C:\Levels\Test\first.png", OpenToolTip(box));

                box.Text = directory + @"\second.png";

                Assert.AreEqual(@"C:\Levels\Test\second.png", OpenToolTip(box));

                box.Text = string.Empty;

                Assert.IsNull(OpenToolTip(box), "Nothing to show.");
            }
        });

    [TestMethod]
    public void APictureThatCannotBeLoaded_SaysWhy()
    {
        using var scope = new DialogServiceScope();
        using Workspace workspace = Workspace.Create();
        using var viewModel = workspace.MakeWindow<LevelSettingsWindowViewModel>();

        Assert.AreEqual(string.Empty, viewModel.Font.PreviewError);

        viewModel.Font.IsCustom = true;
        viewModel.Font.Path = @"Z:\nowhere\missing.pc";

        Assert.IsFalse(viewModel.Font.IsPreviewValid);
        StringAssert.Contains(viewModel.Font.PreviewError, "could not be loaded");

        viewModel.Font.IsAuto = true;

        Assert.AreEqual(string.Empty, viewModel.Font.PreviewError);
    }

    private static object? OpenToolTip(FrameworkElement element)
    {
        var e = (ToolTipEventArgs)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(ToolTipEventArgs));

        e.RoutedEvent = ToolTipService.ToolTipOpeningEvent;
        element.RaiseEvent(e);

        return e.Handled ? null : element.ToolTip;
    }
}

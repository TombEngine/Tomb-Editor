using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TestSupport;
using TombEditor.Tests.Surfaces;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Tests;

/// <summary>
/// When the window of a message opens: after the work that sent the message, which may be in the middle of a change of another window.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class PopUpInfoTests
{
    [TestMethod]
    public void TheWindowOpensAfterTheWorkThatSentTheMessage() => Run((popup, anchor, countWindows) =>
    {
        popup.Show(anchor, PopupAlignment.Center, "First");
        popup.Show(anchor, PopupAlignment.Center, "Second");

        Assert.AreEqual(0, countWindows());

        SurfaceRig.Pump();
        Assert.AreEqual(1, countWindows());
    });

    [TestMethod]
    public void ALongerTextInAnOpenWindow_IsDrawnAfterTheWorkThatSentIt() => Run((popup, anchor, countWindows) =>
    {
        int frames = 0;

        popup.Show(anchor, PopupAlignment.Center, "Saved.");
        SurfaceRig.Pump();
        Assert.AreEqual(1, countWindows());

        CompositionTarget.Rendering += CountFrame;

        try
        {
            popup.Show(anchor, PopupAlignment.Center, "A much longer message than the one before.");
            Assert.AreEqual(0, frames);
        }
        finally
        {
            CompositionTarget.Rendering -= CountFrame;
        }

        void CountFrame(object? sender, EventArgs e)
            => frames++;
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageOverAViewThatGotSmaller_IsDrawnAfterTheWorkThatSentIt(bool isHidden) => Run((popup, anchor, countWindows) =>
    {
        int frames = 0;

        popup.Show(anchor, PopupAlignment.Center, "A message that is so long that it takes all the width that the view leaves to it.");
        SurfaceRig.Pump();
        Assert.AreEqual(1, countWindows());

        if (isHidden)
            popup.Hide();

        anchor.Width = 150;
        SurfaceRig.Pump();

        CompositionTarget.Rendering += CountFrame;

        try
        {
            popup.Show(anchor, PopupAlignment.Center, "Saved.");
            Assert.AreEqual(0, frames);
        }
        finally
        {
            CompositionTarget.Rendering -= CountFrame;
        }

        SurfaceRig.Pump();
        Assert.AreEqual(1, countWindows());

        void CountFrame(object? sender, EventArgs e)
            => frames++;
    });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AMessageThatIsTakenBackBeforeItsWindowOpens_IsNotShown(bool isDisposed) => Run((popup, anchor, countWindows) =>
    {
        popup.Show(anchor, PopupAlignment.Center, "Text");

        if (isDisposed)
            popup.Dispose();
        else
            popup.Hide();

        SurfaceRig.Pump();
        Assert.AreEqual(0, countWindows());
    });

    private static void Run(Action<PopUpInfo, FrameworkElement, Func<int>> test) => StaUiThread.Run(() =>
    {
        var anchor = new Border();
        var owner = new Window { Content = anchor, Width = 400, Height = 300, Left = -10000, Top = 0, ShowActivated = false, ShowInTaskbar = false };
        var popup = new PopUpInfo();

        owner.Show();

        try
        {
            SurfaceRig.Pump();

            Window[] before = [.. Application.Current.Windows.Cast<Window>()];

            test(popup, anchor, () => Application.Current.Windows.Cast<Window>().Except(before).Count(static window => window.IsVisible));
        }
        finally
        {
            popup.Dispose();
            owner.Close();
        }
    });
}

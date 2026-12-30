using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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

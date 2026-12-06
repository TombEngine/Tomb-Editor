using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="ThemeTokens"/>, the one way for code that draws to read a token (review 6, S4): the colour of a colour or a brush token, a frozen brush and pen
/// with an opacity, one fallback for a token that is not merged, and the subscription that lasts from <c>Loaded</c> to <c>Unloaded</c>.
/// </summary>
[TestClass]
public class ThemeTokensTests
{
    [TestMethod]
    public void AColourAndABrushTokenGiveTheSameColour_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color expected = ((SolidColorBrush)Application.Current.FindResource("Brush_Border_Strong")).Color;

                Assert.AreEqual(expected, ThemeTokens.Color("Color_Border_Strong"), theme.ToString());
                Assert.AreEqual(expected, ThemeTokens.Color("Brush_Border_Strong"), theme.ToString());
                Assert.AreEqual(expected, ThemeTokens.Brush("Brush_Border_Strong").Color, theme.ToString());
            });
        }
    }

    [TestMethod]
    public void ATokenThatIsNotMerged_DrawsNothing()
    {
        DarkUiTestHost.Run(() =>
        {
            Assert.AreEqual(Colors.Transparent, ThemeTokens.Color("Color_No_Such_Token"));
            Assert.AreEqual(Colors.Transparent, ThemeTokens.Brush("Brush_No_Such_Token").Color);
            Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)ThemeTokens.Pen("Brush_No_Such_Token", 1.0).Brush).Color);
        });
    }

    [TestMethod]
    public void TheBrushAndThePenAreFrozen_AndTheOpacityScalesTheAlpha()
    {
        DarkUiTestHost.Run(() =>
        {
            Color token = ThemeTokens.Color("Color_Border_Strong");
            SolidColorBrush half = ThemeTokens.Brush("Brush_Border_Strong", 0.5);
            Pen pen = ThemeTokens.Pen("Brush_Border_Strong", 2.0, 0.25);

            Assert.IsTrue(half.IsFrozen);
            Assert.AreEqual((byte)Math.Round(token.A * 0.5), half.Color.A);
            Assert.AreEqual(token.R, half.Color.R);
            Assert.IsTrue(pen.IsFrozen);
            Assert.AreEqual(2.0, pen.Thickness);
            Assert.AreEqual((byte)Math.Round(token.A * 0.25), ((SolidColorBrush)pen.Brush).Color.A);
            Assert.AreEqual((byte)0, ThemeTokens.Brush("Brush_Border_Strong", -3.0).Color.A, "an opacity below 0 is 0");
            Assert.AreEqual(token, ThemeTokens.Brush("Brush_Border_Strong", 7.0).Color, "an opacity above 1 is 1");
        });
    }

    [TestMethod]
    public void TheScope_ReadsTheResourcesOfItsOwnTree()
    {
        DarkUiTestHost.Run(() =>
        {
            var element = new Border();

            element.Resources["Color_Surface"] = Colors.Magenta;

            Assert.AreEqual(Colors.Magenta, ThemeTokens.Color("Color_Surface", element));
            Assert.AreNotEqual(Colors.Magenta, ThemeTokens.Color("Color_Surface"));
        });
    }

    [TestMethod]
    public void WhenChanged_CallsTheActionOnLoad_AndOnAChangeWhileLoaded_AndNotOtherwise()
    {
        DarkUiTestHost.Run(() =>
        {
            int calls = 0;
            var element = new Border();

            using IDisposable subscription = ThemeTokens.WhenChanged(element, () => calls++);

            ThemeManager.Reapply();
            Assert.AreEqual(0, calls, "not loaded yet");

            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            Assert.AreEqual(1, calls, "the load");

            ThemeManager.Reapply();
            Assert.AreEqual(2, calls, "a change while loaded");

            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            ThemeManager.Reapply();
            Assert.AreEqual(4, calls, "a second load is one subscription, not two");

            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            ThemeManager.Reapply();
            Assert.AreEqual(4, calls, "unloaded");

            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            ThemeManager.Reapply();
            Assert.AreEqual(6, calls, "loaded again");
        });
    }

    [TestMethod]
    public void ADeferredSubscription_RunsAChangeAfterTheOtherSubscribersOfTheEvent_AndTheLoadAtOnce()
    {
        DarkUiTestHost.Run(() =>
        {
            var order = new List<string>();
            var element = new Border();
            Action<ThemeDefinition> later = _ => order.Add("subscriber");

            using IDisposable subscription = ThemeTokens.WhenChanged(element, () => order.Add("action"), deferred: true);

            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            CollectionAssert.AreEqual(new[] { "action" }, order, "the load is at once");

            order.Clear();
            ThemeManager.ThemeDefinitionChanged += later;

            try
            {
                ThemeManager.Reapply();
                CollectionAssert.AreEqual(new[] { "subscriber" }, order, "the change waits for the dispatcher");

                Flush();
                CollectionAssert.AreEqual(new[] { "subscriber", "action" }, order);
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= later;
            }
        });
    }

    [TestMethod]
    public void Dispose_EndsTheSubscriptionForGood()
    {
        DarkUiTestHost.Run(() =>
        {
            int calls = 0;
            var element = new Border();
            IDisposable subscription = ThemeTokens.WhenChanged(element, () => calls++);

            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            subscription.Dispose();
            subscription.Dispose();
            ThemeManager.Reapply();
            element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            ThemeManager.Reapply();

            Assert.AreEqual(1, calls);
        });
    }

    [TestMethod]
    public void AnElementThatIsAlreadyLoaded_IsSubscribedAtOnce()
    {
        DarkUiTestHost.Run(() =>
        {
            int calls = 0;
            var element = new Border();
            var window = new Window { Width = 50, Height = 50, Left = -30000, Top = -30000, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Content = element };

            try
            {
                window.Show();
                Flush();

                Assert.IsTrue(element.IsLoaded);

                using IDisposable subscription = ThemeTokens.WhenChanged(element, () => calls++);

                Assert.AreEqual(1, calls);

                ThemeManager.Reapply();
                Assert.AreEqual(2, calls);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AnElementThatWasUnloaded_IsNotKeptAliveByTheThemeEvent()
    {
        DarkUiTestHost.Run(() =>
        {
            WeakReference reference = LoadAndUnload();

            for (int i = 0; i < 3 && reference.IsAlive; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Flush();
            }

            Assert.IsFalse(reference.IsAlive, "the theme event keeps the element alive");
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference LoadAndUnload()
    {
        var element = new Border();

        _ = ThemeTokens.WhenChanged(element, element.InvalidateVisual);
        element.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        element.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));

        return new WeakReference(element);
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
}

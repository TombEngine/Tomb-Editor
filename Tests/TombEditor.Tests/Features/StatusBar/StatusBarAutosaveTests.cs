using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.AutoSave;
using TombEditor.Settings;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.StatusBars;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.StatusBar;

/// <summary>
/// The autosave text of the status bar of the real window, and the item of an extension beside it: what they say, where they stand, and which one gives way first.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class StatusBarAutosaveTests
{
    private static readonly DateTime s_time = new(2026, 1, 2, 21, 17, 5);

    private const string Counter = """
        public sealed class Entry : IExtension
        {
            public Entry(IExtensionStatusBar statusBar) => statusBar.Show(new StatusItem("1248 words"));

            public void Register(IExtensionRegistration registration) { }
        }
        """;

    [TestMethod]
    [Timeout(120000)]
    public void TheTextStandsInTheMiddle_GetsShorterAndGoes_BeforeAnyOtherText() => Run(static (rig, shown) =>
    {
        TextBlock text = FindText(rig);
        string time = s_time.ToString("t", CultureInfo.CurrentCulture);

        Assert.AreEqual(string.Empty, text.Text);

        Send(rig, new AutoSaveCompletedMessage(@"C:\Levels\bars.prj2", s_time, null));
        Assert.AreEqual("Autosaved " + time, text.Text);
        Assert.AreEqual(@"C:\Levels\bars.prj2" + Environment.NewLine + s_time, ((FrameworkElement)((FrameworkElement)text.Parent).Parent).ToolTip);

        shown.Resize(1800.0, 900.0);

        Point middle = text.TranslatePoint(new Point(text.ActualWidth / 2.0, 0.0), shown.Content);

        Assert.AreEqual(900.0, middle.X, 1.0);

        // The window gets narrower: each text is followed only by the next shorter one, and the item stays whole until there is none.
        var texts = new List<string>();
        ExtensionStatusItemsView items = rig.Window.statusBarView.ExtensionItems;

        for (double width = 1800.0; !items.HasOverflow() && width > 400.0; width -= 10.0)
        {
            shown.Resize(width, 900.0);

            if (!items.HasOverflow() && (texts.Count == 0 || texts[^1] != text.Text))
                texts.Add(text.Text);
        }

        CollectionAssert.AreEqual(new[] { "Autosaved " + time, "Autosaved", string.Empty }, texts);
        Assert.IsTrue(items.HasOverflow());
    });

    [TestMethod]
    [Timeout(120000)]
    public void AFailureSaysSo_WithTheReasonInTheTooltip_AndStaysBeforeTheItems() => Run(static (rig, shown) =>
    {
        TextBlock text = FindText(rig);

        Send(rig, new AutoSaveCompletedMessage(string.Empty, s_time, new IOException("The disk is full.")));

        Assert.AreEqual("Autosave failed!", text.Text);
        Assert.AreEqual("The disk is full." + Environment.NewLine + s_time, ((FrameworkElement)((FrameworkElement)text.Parent).Parent).ToolTip);

        ExtensionStatusItemsView items = rig.Window.statusBarView.ExtensionItems;

        for (double width = 1600.0; !items.HasOverflow() && width > 400.0; width -= 10.0)
        {
            shown.Resize(width, 900.0);
            Assert.AreEqual("Autosave failed!", text.Text, $"At {width}.");
        }

        Assert.IsTrue(items.HasOverflow());

        // The item does not come back where the failure finds no room any more.
        for (double width = shown.Content.ActualWidth; text.Text.Length > 0 && width > 200.0; width -= 10.0)
        {
            shown.Resize(width, 900.0);
            Assert.IsTrue(items.HasOverflow(), $"At {width}.");
        }

        Assert.AreEqual(string.Empty, text.Text);
    });

    private static void Run(Action<SurfaceRig, ShownContent> body) => StaUiThread.Run(() =>
    {
        using var folder = new ExtensionFolder();
        string id = folder.AddFor(["TombEditor"], "Counter", "TombEditor", Counter);
        using var rig = SurfaceRig.Create(configure: AddServices, start: Start);
        using var shown = new ShownContent(rig.Window, 1600.0, 900.0);

        body(rig, shown);

        void AddServices(IServiceCollection services)
            => services.AddTransient<ILocalizationService>(static _ => new LocalizationService(AppLocalization.CreateEnglish()))
                .AddSingleton(new ExtensionEnvironment(SuiteUserData.TombEditor, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en"));

        void Start(IServiceProvider provider)
        {
            var extensions = provider.GetRequiredService<ExtensionHost>();

            _ = provider.GetRequiredService<ISettings>().SetAsync(ExtensionSettings.TurnedOn, [id]).Result;
            extensions.Find();
            extensions.StartAsync().GetAwaiter().GetResult();
            Assert.AreEqual(1, extensions.Running.Count, extensions.Failures.FirstOrDefault()?.Reason);
        }
    });

    private static void Send(SurfaceRig rig, AutoSaveCompletedMessage message)
    {
        rig.Provider.GetRequiredService<IMessenger>().Send(message);
        SurfaceRig.Pump();
        rig.Window.statusBarView.UpdateLayout();
    }

    private static TextBlock FindText(SurfaceRig rig)
        => LayoutFit.Descendants(rig.Window.statusBarView).OfType<FittingText>().Select(static text => (TextBlock)text.Child).Single();
}

file static class ItemsExtensions
{
    /// <summary>Tells whether an item has no room.</summary>
    public static bool HasOverflow(this ExtensionStatusItemsView items)
        => LayoutFit.Descendants(items).OfType<OverflowRow>().Any(static row => row.HiddenItems.Count > 0);
}

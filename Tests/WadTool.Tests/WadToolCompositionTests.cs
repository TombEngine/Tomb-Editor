using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using TestSupport;
using TombLib.Services;
using TombLib.Services.Abstract;
using TombLib.Wad;
using TombLib.Workbench.Keys;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;
using WadTool.Composition;
using WadTool.Features.Dialogs;
using WadTool.Notifications;
using WadTool.Services;
using WadTool.Settings;

namespace WadTool.Tests;

/// <summary>The composition root of WadTool: what the container resolves, with fakes for the dialogs.</summary>
[TestClass]
[DoNotParallelize]
public class WadToolCompositionTests
{
    [TestMethod]
    public void TheToolObjectAndTheReferenceLevelAreOneInstanceEach_AndTheReadersGetTheLiveConfigurationAndTheNotificationsOfTheMainWindow()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            var tool = host.Tool;

            Assert.AreSame(tool, host.Provider.GetRequiredService<WadToolClass>());
            Assert.AreSame(host.Provider.GetRequiredService<ReferenceLevelService>(), host.Provider.GetRequiredService<IReferenceLevelService>());
            Assert.AreSame(host.Session.Configuration, host.Provider.GetRequiredService<Configuration>(), "The readers work on the live configuration of the session.");
            Assert.AreSame(host.Notifications, host.Provider.GetRequiredService<INotificationService>(), "What the operations of the main window post is what the main window shows.");
        });
    }

    [TestMethod]
    public void TheServicesOfTheProgram_PassTheChecksOfADebugBuild_WhenTheContainerIsBuilt()
    {
        string folder = Path.Combine(Path.GetTempPath(), "wadtool-composition-" + Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();

        // What WPFInitializer registers and a constructor of the tool's services takes (the dialog host, which the launcher of the editors and the tool windows of an editor
        // session take), and the real dialogs. The services that it makes by factories are not checked, as no factory runs. The two services that Program registers itself are
        // made by their constructors, so they are checked as well.
        services.AddTransient<ILocalizationService, LocalizationService>();
        services.AddSingleton<IMessageService, MessageBoxService>();
        services.AddDialogHost(WadToolDialogCatalog.Register);
        services.AddSingleton<ICustomGeometrySettingsPresetIOService, CustomGeometrySettingsPresetIOService>();
        services.AddSingleton<IColorPickerService, ColorPickerService>();
        services.AddWadTool(
            WadToolSettingsSession.CreateDetached(new Configuration()),
            Path.Combine(folder, "WadToolKeyBindings.json"),
            "t" + Guid.NewGuid().ToString("N")[..20],
            Path.Combine(folder, "AgentSettings.json"));

        // A service that is made by its constructor and takes something that nobody registered, or a service of the root that takes a scoped service, throws here.
        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsFalse(Directory.Exists(folder), "Building the container makes no service, so it writes no file.");
    }

    [TestMethod]
    public void TheKeysOfTheObjectsUseTheProbeOfTheDestinationTree()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            Assert.IsInstanceOfType(host.Provider.GetRequiredService<IEditorFocusProbe>(), typeof(WadTreeFocus), "The stock probe would take its place if it were registered first, and Delete would never fire.");
        });
    }

    [TestMethod]
    public void TheDialogsOfATestReplaceTheOnesOfTheProgram()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            Assert.AreSame(host.Dialogs, host.Provider.GetRequiredService<IWadToolDialogs>());
            Assert.IsNotNull(host.Provider.GetRequiredService<WadToolWindowSlot>());
            Assert.IsNotNull(host.Host, "The command host of the workbench is there.");
        });
    }

    [TestMethod]
    public void TheSelectionIsWhatTheTreesOfTheOpenWadsReport_AndTheDocumentIsTheStateOfTheDestination()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            var tool = host.Tool;
            var selection = host.Provider.GetRequiredService<IWadSelection>();
            var document = host.Provider.GetRequiredService<IWadDocument>();

            Assert.AreEqual(0, selection.GetSelectedObjects(WadArea.Destination).Count);
            Assert.IsNull(document.DestinationWad);
            Assert.IsFalse(document.HasUnsavedChanges, "No destination has no changes.");

            tool.DestinationWad = WadFixture.Create();
            tool.SourceWad = WadFixture.CreateSource();
            host.SelectInTree(WadArea.Destination, [new WadMoveableId(7)]);
            host.SelectInTree(WadArea.Source, [new WadStaticId(3), new WadStaticId(4)]);

            Assert.AreSame(tool.DestinationWad, document.DestinationWad);
            Assert.AreSame(tool.SourceWad, document.SourceWad);
            Assert.AreEqual(1, selection.GetSelectedObjects(WadArea.Destination).Count);
            Assert.AreEqual(2, selection.GetSelectedObjects(WadArea.Source).Count);

            tool.ToggleUnsavedChanges(false);
            Assert.IsFalse(document.HasUnsavedChanges);
            tool.ToggleUnsavedChanges();
            Assert.IsTrue(document.HasUnsavedChanges);
        });
    }
}

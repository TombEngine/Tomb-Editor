using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using TestSupport;
using TombLib.Services;
using TombLib.Services.Abstract;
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
    public void TheReferenceLevelIsOneInstance_AndTheReadersGetTheLiveConfigurationAndTheNotificationsOfTheMainWindow()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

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
}

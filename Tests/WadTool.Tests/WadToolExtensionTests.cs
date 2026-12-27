#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombLib.Extensions.Hosting;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.WPF.Services;
using WadTool.Commands;
using WadTool.Features.Dialogs.Options;
using WadTool.Notifications;
using WadTool.Settings;

namespace WadTool.Tests;

/// <summary>
/// The extensions in WadTool: their commands in the main window, their messages, and their page in the options.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolExtensionTests
{
    private const string OneCommand = """
        public sealed class Entry(IExtensionMessages messages, IProgram program) : IExtension
        {
            public void Register(IExtensionRegistration registration)
            {
                registration.Add(new SwitchOption("Loud", "Say it loudly"));
                registration.Add(new ExtensionCommand("Run", "Say hello", _ => { messages.Show("Hello from " + program.Name, MessageKind.Warning); return Task.CompletedTask; })
                {
                    DefaultKey = "Ctrl+Alt+R",
                    MenuPath = ["Greetings"]
                });
                registration.Add(new ExtensionCommand("Save", "Save too", _ => Task.CompletedTask) { DefaultKey = "Ctrl+S" });
            }
        }
        """;

    [TestMethod]
    [Timeout(60000)]
    public void AnExtensionForBothEditors_HasItsCommandsInTheMenuAndUnderFreeKeys()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder, folder.AddForBothEditors("Both", SuiteUserData.WadTool, OneCommand));
            var shown = new List<string>();

            host.Provider.GetRequiredService<NotificationService>().Posted += message => shown.Add($"{message.Type}: {message.Text}");

            MenuItem menu = host.Provider.GetRequiredService<MainWindow>().extensionsMenu;
            MenuItem[] items = [.. menu.Items.Cast<MenuItem>()];

            Assert.AreEqual(Visibility.Visible, menu.Visibility);
            Assert.AreEqual("Greetings, Save too", string.Join(", ", items.Select(static item => item.Header)));

            ((MenuItem)items[0].Items[0]!).Command.Execute(null);
            Assert.AreEqual("Warning: Both: Hello from WadTool", string.Join("\n", shown));

            WorkbenchKeyBinding[] keys = [.. host.Provider.GetServices<IKeyBindingContributor>().SelectMany(static contributor => contributor.CreateKeyBindings(Nickelony.Toolkit.KeyBindings.PrimaryModifierProfile.Windows))];

            Assert.AreEqual(1, keys.Single(static key => key.CommandId == "extension.test.Both.Run").DefaultBindings.Count);
            Assert.AreEqual(0, keys.Single(static key => key.CommandId == "extension.test.Both.Save").DefaultBindings.Count, "WadTool saves with that key.");
        });

    [TestMethod]
    [Timeout(60000)]
    public void WithoutExtensionsTheMenuIsHidden()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            using WadToolTestHost host = Create(folder);

            Assert.AreEqual(Visibility.Collapsed, host.Provider.GetRequiredService<MainWindow>().extensionsMenu.Visibility);
        });

    [TestMethod]
    [Timeout(60000)]
    public void ThePageOfTheOptionsStoresSwitchesAndOptions_AndTheSearchFindsThem()
        => StaUiThread.Run(static () =>
        {
            using var folder = new ExtensionFolder();
            string id = folder.AddForBothEditors("Both", SuiteUserData.WadTool, OneCommand);
            using WadToolTestHost host = Create(folder, id, "absent.extension");
            using var themes = ThemingTestHost.Create();
            ExtensionsViewModel page = ActivatorUtilities.CreateInstance<ExtensionsViewModel>(host.Provider);
            var options = new OptionsWindowViewModel(host.Session, localizationService: new LocalizationService(), themes: themes, extensions: page);

            options.SearchText = "loudly";
            Assert.AreSame(page, options.Tabs.Single(static tab => tab.IsVisible).AllItems.Single().Extensions);

            page.Items.Single().IsTurnedOn = false;
            ((SwitchOptionRow)page.Options.Groups.Single().Rows.Single()).IsOn = true;
            options.ApplyCommand.ExecuteAsync(null).GetAwaiter().GetResult();

            WadToolSettings stored = host.Session.Store.Current;
            Assert.AreEqual("absent.extension", string.Join(", ", stored.ExtensionsTurnedOn));
            Assert.AreEqual("True", stored.ExtensionOptions[id + "/Loud"]);

            options.OnClosed();
        });

    private static WadToolTestHost Create(ExtensionFolder folder, params string[] turnedOn)
    {
        var session = WadToolSettingsSession.CreateDetached(new Configuration());
        session.Store.Update(current => current with { ExtensionsTurnedOn = turnedOn });

        var host = new WadToolTestHost(session, configure: services => services.AddSingleton(
            new ExtensionEnvironment(SuiteUserData.WadTool, "WadTool", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en")));
        var extensions = host.Provider.GetRequiredService<ExtensionHost>();

        extensions.Find();
        extensions.StartAsync().GetAwaiter().GetResult();
        Assert.AreEqual(0, extensions.Failures.Count, extensions.Failures.FirstOrDefault()?.Reason);

        return host;
    }
}

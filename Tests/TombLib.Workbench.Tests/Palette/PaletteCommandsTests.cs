using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.QuickPick;
using TombLib.Workbench.Commands;
using TombLib.Workbench.DependencyInjection;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.DependencyInjection;

namespace TombLib.Workbench.Tests.Palette;

[TestClass]
public class PaletteCommandsTests
{
    private static readonly KeyStroke s_commandsKey = new(KeyCode.P, KeyModifiers.Control | KeyModifiers.Shift);
    private static readonly KeyStroke s_filesKey = new(KeyCode.P, KeyModifiers.Control);

    [TestMethod]
    public void EveryModeOfTheTableHasACommandThatNeedsItsProvider()
    {
        WpfTestHost.Run(() =>
        {
            using ServiceProvider provider = Build(out _);

            var commands = provider.GetRequiredService<CommandHost>();
            var palette = provider.GetRequiredService<PaletteHost>();

            foreach (PaletteMode mode in PaletteModes.All)
            {
                Assert.IsTrue(commands.Catalog.TryGetDescriptor(mode.CommandId, out _), $"{mode.CommandId} is not registered.");
                Assert.AreEqual(palette.IsAvailable(mode), commands.CanRun(mode.CommandId), $"{mode.CommandId} follows its provider.");
            }

            Assert.IsTrue(commands.CanRun("palette.commands"));
            Assert.IsTrue(commands.CanRun("palette.modes"));
            Assert.IsFalse(commands.CanRun("palette.files"), "No provider serves the files mode yet.");

            CommandRunResult unavailable = WpfTestHost.Await(commands.RunAsync(new CommandRunRequest("palette.files")));

            Assert.AreEqual(CommandRunOutcome.Unavailable, unavailable.Outcome);
            StringAssert.Contains(unavailable.Message, "Files");
        });
    }

    [TestMethod]
    public void TheCommandOpensThePaletteInItsMode()
    {
        WpfTestHost.Run(() =>
        {
            using ServiceProvider provider = Build(out _);

            var commands = provider.GetRequiredService<CommandHost>();
            var palette = provider.GetRequiredService<PaletteHost>();

            Assert.AreEqual(CommandRunOutcome.Completed, WpfTestHost.Await(commands.RunAsync(new CommandRunRequest("palette.commands"))).Outcome);
            Assert.IsTrue(palette.IsOpen);
            Assert.AreEqual(">", palette.Controller.State.Text);

            using IDisposable handle = palette.AddMode(PaletteModes.Line, new LineProvider());

            Assert.IsTrue(commands.CanRun("palette.line"), "A mode that is registered later makes its command available.");
            WpfTestHost.Await(commands.RunAsync(new CommandRunRequest("palette.line")));
            Assert.AreEqual(":", palette.Controller.State.Text);
        });
    }

    [TestMethod]
    public void ThePaletteCommandsAreInteractiveSoTheAgentBridgeNeverOffersThem()
    {
        WpfTestHost.Run(() =>
        {
            using ServiceProvider provider = Build(out _);

            var commands = provider.GetRequiredService<CommandHost>();

            foreach (PaletteMode mode in PaletteModes.All)
            {
                Assert.IsTrue(commands.Catalog.TryGetDescriptor(mode.CommandId, out CommandDescriptor? descriptor));
                Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, mode.CommandId);
            }
        });
    }

    [TestMethod]
    public async Task TheDefaultKeysAreDeclaredWithoutConflictsAndFallThroughWhileAModeIsMissing()
    {
        string folder = Path.Combine(Path.GetTempPath(), "workbench-palette-keys-" + Guid.NewGuid().ToString("N"));

        try
        {
            using ServiceProvider provider = Build(out _, Path.Combine(folder, "keybindings.json"));

            var factory = provider.GetRequiredService<WorkbenchKeyBindingsFactory>();
            WorkbenchKeyBindings keys = await factory.GetAsync();
            var commands = provider.GetRequiredService<CommandHost>();

            Assert.AreEqual(0, keys.FindUnknownCommands(commands.Catalog).Count, "Every declared binding names a registered command.");
            Assert.AreEqual("Ctrl+Shift+P / F1", keys.GetDisplayText("palette.commands"));

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(s_filesKey), "Without a files provider the key keeps its usual route.");

            await WpfTestHost.Dispatcher.InvokeAsync(() =>
            {
                var palette = provider.GetRequiredService<PaletteHost>();

                using IDisposable handle = palette.AddMode(PaletteModes.Files, new LineProvider());

                Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(s_filesKey));
                Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(s_commandsKey));
            });
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void TheModeContributorIsOptionalAndTheHostIsAShareableSingleton()
    {
        WpfTestHost.Run(() =>
        {
            using ServiceProvider provider = Build(out _);

            Assert.AreSame(provider.GetRequiredService<PaletteHost>(), provider.GetRequiredService<PaletteHost>());
        });
    }

    private static ServiceProvider Build(out FakeEditorFocus focus, string? keysPath = null)
    {
        focus = new FakeEditorFocus();

        var services = new ServiceCollection();

        services
            .AddSingleton<IEditorFocusProbe>(focus)
            .AddWorkbenchCommands()
            .AddWorkbenchPalette()
            .AddWorkbenchKeyBindings(keysPath ?? Path.Combine(Path.GetTempPath(), "workbench-palette-keys-unused.json"));

        return services.BuildServiceProvider();
    }

    private sealed class LineProvider : IQuickPickProvider
    {
        public string Prefix => ":";

        public string Name => "Go to Line";

        public string Placeholder => "Type a line";

        public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<QuickPickItem>>([]);

        public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}

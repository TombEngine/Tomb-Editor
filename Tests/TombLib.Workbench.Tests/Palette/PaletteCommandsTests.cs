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
            Assert.AreEqual("Ctrl+Shift+P", keys.GetDisplayText("palette.commands"));
            Assert.IsFalse(keys.Descriptors.Any(static descriptor => descriptor.DefaultBindings.Contains(new KeyChord(new KeyStroke(KeyCode.F1, KeyModifiers.None)))), "F1 belongs to the script editors of the studio, not to the palette.");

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
    public void TheStudioTranslatesTheTitlesAndTheReasonsThroughTheLabels()
    {
        WpfTestHost.Run(() =>
        {
            var services = new ServiceCollection();

            services
                .AddSingleton<IEditorFocusProbe>(new FakeEditorFocus())
                .AddSingleton(new PaletteCommandLabels { Category = "Palette (de)", GetTitle = static mode => "Titel " + mode.Name, GetUnavailableReason = static mode => "Nicht verfuegbar: " + mode.Name })
                .AddWorkbenchCommands()
                .AddWorkbenchPalette();

            using ServiceProvider provider = services.BuildServiceProvider();

            var commands = provider.GetRequiredService<CommandHost>();

            Assert.IsTrue(commands.Catalog.TryGetDescriptor("palette.files", out CommandDescriptor? files));
            Assert.AreEqual("Titel Files", files.Title);
            Assert.AreEqual("Palette (de)", files.Category);
            Assert.AreEqual("Nicht verfuegbar: Files", WpfTestHost.Await(commands.RunAsync(new CommandRunRequest("palette.files"))).Message);
        });
    }

    [TestMethod]
    public void TheEnglishDefaultsStayWhenTheStudioRegistersNoLabels()
    {
        WpfTestHost.Run(() =>
        {
            using ServiceProvider provider = Build(out _);

            var commands = provider.GetRequiredService<CommandHost>();

            Assert.IsTrue(commands.Catalog.TryGetDescriptor("palette.commands", out CommandDescriptor? descriptor));
            Assert.AreEqual("Show All Commands", descriptor.Title);
            Assert.AreEqual("Palette", descriptor.Category);
        });
    }

    [TestMethod]
    public async Task ACommandThatTakesAChordOfThePaletteFailsTheCompositionAndNamesBothCommands()
    {
        var services = new ServiceCollection();

        services
            .AddSingleton<IEditorFocusProbe>(new FakeEditorFocus())
            .AddWorkbenchCommands()
            .AddWorkbenchPalette()
            .AddWorkbenchKeyBindings(Path.Combine(Path.GetTempPath(), "workbench-palette-clash-unused.json"))
            .AddKeyBindingContributor<GoToLineKeys>();

        using ServiceProvider provider = services.BuildServiceProvider();

        ArgumentException exception = await Assert.ThrowsExceptionAsync<ArgumentException>(() => provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync());

        StringAssert.Contains(exception.Message, "palette.line");
        StringAssert.Contains(exception.Message, "edit.goToLine", "Go to line is palette.line: the studio command cannot claim Ctrl+G as well.");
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

    private sealed class GoToLineKeys : IKeyBindingContributor
    {
        public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
            => [WorkbenchKeyBinding.Create("edit.goToLine", KeyScope.Global, primary.Stroke(KeyCode.G))];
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

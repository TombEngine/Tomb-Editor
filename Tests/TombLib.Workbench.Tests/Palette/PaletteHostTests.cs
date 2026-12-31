using System.IO;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Commands;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Surfaces;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Palette;

[TestClass]
public class PaletteHostTests
{
    [TestMethod]
    public void OpenCommands_ListsTheCommandsOfTheCatalogAndDimsTheUnavailableOnes()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            Assert.IsTrue(palette.Open(PaletteModes.Commands));
            WaitForRows(palette);

            Dictionary<string, QuickPickItem> items = ItemsOf(palette);

            CollectionAssert.AreEquivalent(new[] { "file.save", "edit.cut", "build.run" }, items.Keys.ToArray());
            Assert.IsTrue(items["file.save"].IsEnabled);
            Assert.IsFalse(items["edit.cut"].IsEnabled, "A command whose availability check names a reason is listed dimmed.");
            Assert.AreEqual("Nothing is selected.", items["edit.cut"].Detail);
        });
    }

    [TestMethod]
    public void CommandsWithoutPrefix_MakeTheCommandModeTheOneModeOfATextWithNoPrefix()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);

            using (var without = new PaletteHost(commands))
                Assert.IsFalse(without.IsAvailable(PaletteModes.Files), "Without the option the empty prefix belongs to a files mode that a slice adds.");

            using var palette = new PaletteHost(commands, new PaletteHostOptions { CommandsWithoutPrefix = true });

            CollectionAssert.AreEqual(new[] { string.Empty }, palette.GetModes().Select(static mode => mode.Prefix).ToArray(), "The command mode is the only mode, under the empty prefix.");
            Assert.ThrowsException<ArgumentException>(() => palette.AddMode(PaletteModes.Files, new ListProvider(string.Empty, "Files", ["a.txt"])));

            palette.Controller.Open(string.Empty);
            WaitForRows(palette);
            CollectionAssert.AreEquivalent(new[] { "file.save", "edit.cut", "build.run" }, ItemsOf(palette).Keys.ToArray());

            // Open types the prefix of the mode, which is no part of what the user searches for.
            palette.Open(PaletteModes.Commands, "build");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual(["build.run"]), "the build command");
            Assert.IsTrue(WpfTestHost.Await(palette.Controller.AcceptAsync()));

            // One list of recently used commands serves the text with the prefix and the text without it, and the list of modes shows the mode once.
            palette.Controller.Open(string.Empty);
            WpfTestHost.WaitUntil(() => palette.Controller.State.Rows.FirstOrDefault(static row => row.Item is not null)?.Item?.Key == "build.run", "the command that was run to lead the list");

            palette.Controller.SetText("?");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual([string.Empty]), "one row for the command mode in the list of modes");
        });
    }

    [TestMethod]
    public void Filtering_NarrowsTheListByWordsInTheTitle()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            palette.Open(PaletteModes.Commands);
            WaitForRows(palette);

            palette.Controller.SetText(">sav");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual(["file.save"]), "the list to narrow to the save command");

            palette.Controller.SetText(">no such command");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Count == 0 && palette.Controller.State.Rows.Any(static row => row.Message is not null), "the empty row");
        });
    }

    [TestMethod]
    public void Accept_RunsTheCommandThroughTheHostRunner()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out Dictionary<string, int> runs);
            using var palette = new PaletteHost(commands);
            var ran = new List<CommandRunCompletedEventArgs>();

            commands.CommandRunCompleted += (_, e) => ran.Add(e);

            palette.Open(PaletteModes.Commands, "build");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual(["build.run"]), "the build command");

            Assert.IsTrue(WpfTestHost.Await(palette.Controller.AcceptAsync()));
            WpfTestHost.WaitUntil(() => runs.GetValueOrDefault("build.run") == 1, "the accepted command to run");

            Assert.IsFalse(palette.IsOpen, "Accepting closes the palette.");
            Assert.AreEqual("build.run", ran.Single().Request.CommandId, "The palette goes through the one runner, so Ran has one entry.");
        });
    }

    [TestMethod]
    public void AnUnavailableCommandIsNotAccepted()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out Dictionary<string, int> runs);
            using var palette = new PaletteHost(commands);

            palette.Open(PaletteModes.Commands, "cut");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).ContainsKey("edit.cut"), "the cut command");

            Assert.IsFalse(WpfTestHost.Await(palette.Controller.AcceptAsync()), "The controller never accepts a dimmed item.");
            Assert.AreEqual(0, runs.GetValueOrDefault("edit.cut"));
        });
    }

    [TestMethod]
    public void TheShortcutTextComesFromTheSourceOnEveryListing()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands) { GetShortcutText = static id => id == "file.save" ? "Ctrl+S" : "" };

            palette.Open(PaletteModes.Commands);
            WaitForRows(palette);

            Assert.AreEqual("Ctrl+S", ItemsOf(palette)["file.save"].TrailingText);
            Assert.IsNull(ItemsOf(palette)["build.run"].TrailingText);

            palette.Dismiss();
            palette.GetShortcutText = static id => id == "file.save" ? "Ctrl+Alt+S" : null;
            palette.Open(PaletteModes.Commands);
            WpfTestHost.WaitUntil(() => ItemsOf(palette).TryGetValue("file.save", out QuickPickItem? item) && item.TrailingText == "Ctrl+Alt+S", "the rebound shortcut");
        });
    }

    [TestMethod]
    public void RefineCommandItem_LeavesACommandOutDimsAnotherAndTheDimmedOneIsNotAccepted()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out Dictionary<string, int> runs);

            using var palette = new PaletteHost(
                commands,
                new PaletteHostOptions
                {
                    RefineCommandItem = static item => item.Key switch
                    {
                        "file.save" => null,
                        "build.run" => item with { IsEnabled = false, Detail = "Not now." },
                        _ => item
                    }
                });

            palette.Open(PaletteModes.Commands);
            WaitForRows(palette);

            Dictionary<string, QuickPickItem> items = ItemsOf(palette);

            CollectionAssert.AreEquivalent(new[] { "edit.cut", "build.run" }, items.Keys.ToArray(), "The command that the host leaves out is not listed.");
            Assert.IsFalse(items["build.run"].IsEnabled);
            Assert.AreEqual("Not now.", items["build.run"].Detail);

            palette.Controller.SetText(">build");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual(["build.run"]), "the build command");

            Assert.IsFalse(WpfTestHost.Await(palette.Controller.AcceptAsync()), "The controller never accepts a dimmed item.");
            Assert.AreEqual(0, runs.GetValueOrDefault("build.run"));
        });
    }

    [TestMethod]
    public void TheTextProviderTranslatesTitleAndCategory()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands, new PaletteHostOptions { Text = new GermanText() });

            palette.Open(PaletteModes.Commands);
            WaitForRows(palette);

            QuickPickItem save = ItemsOf(palette)["file.save"];

            Assert.AreEqual("Speichern", save.Label);
            Assert.AreEqual("Datei", save.Description);
        });
    }

    [TestMethod]
    public void ExternalOpener_TakesTheOpenInPlaceOfTheOwnControllerAndGetsThePrefixAndTheQuery()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);
            var opened = new List<string>();

            using IDisposable handle = palette.AddMode(PaletteModes.Line, new ListProvider(":", "Go to Line", ["10"]));

            palette.ExternalOpener = opened.Add;

            Assert.IsTrue(palette.Open(PaletteModes.Line));
            Assert.IsTrue(palette.Open(PaletteModes.Commands, "sav"));
            Assert.IsFalse(palette.Open(PaletteModes.WorkspaceSymbols), "A mode without a provider opens nothing, whoever shows the quick pick.");

            CollectionAssert.AreEqual(new[] { ":", ">sav" }, opened);
            Assert.IsFalse(palette.IsOpen, "The palette made no controller of its own.");

            palette.ExternalOpener = null;

            Assert.IsTrue(palette.Open(PaletteModes.Line));
            Assert.IsTrue(palette.IsOpen, "Without an external opener the palette opens itself.");
        });
    }

    [TestMethod]
    public void GetModes_ListsTheProvidersUnderThePrefixesOfTheTableAndModesChangedSaysWhenTheyChange()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);
            int changes = 0;

            palette.ModesChanged += (_, _) => changes++;

            CollectionAssert.AreEqual(new[] { ">" }, palette.GetModes().Select(static mode => mode.Prefix).ToArray());

            IDisposable handle = palette.AddMode(PaletteModes.Line, new ListProvider("zzz", "Go to Line", ["10"]));

            CollectionAssert.AreEqual(new[] { ">", ":" }, palette.GetModes().Select(static mode => mode.Prefix).ToArray(), "The prefix is the one of the table, not the one the provider reports.");
            Assert.AreEqual(1, changes);

            handle.Dispose();

            CollectionAssert.AreEqual(new[] { ">" }, palette.GetModes().Select(static mode => mode.Prefix).ToArray());
            Assert.AreEqual(2, changes);
            Assert.IsFalse(palette.IsOpen, "Asking for the modes made no controller.");
        });
    }

    [TestMethod]
    public void AddMode_OffersAProviderUnderThePrefixOfTheTable()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);
            var lines = new ListProvider("zzz", "Go to Line", ["10", "20"]);

            Assert.IsFalse(palette.IsAvailable(PaletteModes.Line));
            Assert.IsFalse(palette.Open(PaletteModes.Line), "Nothing opens while no provider serves the mode.");

            using IDisposable handle = palette.AddMode(PaletteModes.Line, lines);

            CollectionAssert.AreEqual(new[] { PaletteModes.Commands, PaletteModes.Line, PaletteModes.Modes }, palette.Modes.ToArray());
            Assert.IsTrue(palette.Open(PaletteModes.Line));
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Count == 2, "the items of the extra mode");

            Assert.AreEqual(":", palette.Controller.State.Text, "The text the user sees starts with the prefix of the table, not the one the provider reports ('zzz').");

            palette.Controller.SetText(":20");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual(["20"]), "the filtered items");
        });
    }

    [TestMethod]
    public void AddMode_WhileThePaletteIsOpenKeepsTheSessionAndTheControllerAndTheNextSessionHasTheMode()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            palette.Open(PaletteModes.Commands);
            WaitForRows(palette);

            QuickPickController open = palette.Controller;

            using IDisposable handle = palette.AddMode(PaletteModes.Line, new ListProvider(":", "Go to Line", ["10"]));

            Assert.IsTrue(palette.IsOpen, "A module that activates under an open palette does not close it.");
            Assert.AreSame(open, palette.Controller, "The controller takes the new set of modes; it is not replaced.");
            Assert.IsTrue(palette.IsAvailable(PaletteModes.Line), "The registration is current at once.");

            palette.Dismiss();

            Assert.IsFalse(palette.IsOpen);
            Assert.AreSame(open, palette.Controller);
            Assert.IsTrue(palette.Open(PaletteModes.Line));
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Count == 1, "the items of the mode that waited");
        });
    }

    [TestMethod]
    public void AddMode_WhileThePaletteIsOpenAppliesAtOnceWhenTheUserOpensAnotherMode()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            palette.Open(PaletteModes.Commands);
            WaitForRows(palette);

            using IDisposable handle = palette.AddMode(PaletteModes.Line, new ListProvider(":", "Go to Line", ["10"]));

            Assert.IsTrue(palette.Open(PaletteModes.Line), "The mode that was added under the open palette opens with its prefix.");
            Assert.AreEqual(":", palette.Controller.State.Text);
        });
    }

    [TestMethod]
    public void TheRecentsOfAHostWithoutAFileSurviveAChangeOfTheModes()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            palette.Open(PaletteModes.Commands, "save");
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Keys.SequenceEqual(["file.save"]), "the save command");
            Assert.IsTrue(WpfTestHost.Await(palette.Controller.AcceptAsync()));

            QuickPickController first = palette.Controller;

            using IDisposable handle = palette.AddMode(PaletteModes.Line, new ListProvider(":", "Go to Line", ["10"]));

            Assert.AreSame(first, palette.Controller, "The controller takes the new set of modes; it is not replaced.");

            palette.Open(PaletteModes.Commands);
            WpfTestHost.WaitUntil(
                () => palette.Controller.State.Rows.FirstOrDefault(static row => row.Item is not null)?.Item?.Key == "file.save",
                "the command the user used to lead the list of the new controller");
        });
    }

    [TestMethod]
    public void TheListOfModesNamesEveryRegisteredMode()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            using IDisposable handle = palette.AddMode(PaletteModes.OpenEditors, new ListProvider("edt ", "Open Editors", ["a.lua"]));

            Assert.IsTrue(palette.Open(PaletteModes.Modes));
            WaitForRows(palette);

            string[] labels = [.. ItemsOf(palette).Values.Select(static item => item.Label)];

            CollectionAssert.IsSubsetOf(new[] { "Commands", "Open Editors" }, labels);
        });
    }

    [TestMethod]
    public void AddMode_RefusesTakenReservedAndForeignModes()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);
            var provider = new ListProvider("x", "X", []);

            using IDisposable handle = palette.AddMode(PaletteModes.Line, provider);

            Assert.ThrowsException<ArgumentException>(() => palette.AddMode(PaletteModes.Line, new ListProvider("x", "X", [])), "A row of the table is taken once.");
            Assert.ThrowsException<ArgumentException>(() => palette.AddMode(PaletteModes.Commands, new ListProvider("x", "X", [])), "The command mode is registered by the host.");
            Assert.ThrowsException<ArgumentException>(() => palette.AddMode(PaletteModes.Modes, new ListProvider("x", "X", [])), "The list of modes belongs to the library.");
            Assert.ThrowsException<ArgumentException>(() => palette.AddMode(new PaletteMode("mine", "!", "Mine", "palette.mine"), new ListProvider("x", "X", [])), "A mode must be a row of the table.");
            Assert.ThrowsException<ArgumentException>(() => palette.AddMode(PaletteModes.Files, provider), "A provider serves one mode.");
        });
    }

    [TestMethod]
    public void DisposingTheHandleRemovesTheModeFromTheNextSessionOfTheSameController()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            using var palette = new PaletteHost(commands);

            QuickPickController first = palette.Controller;
            IDisposable handle = palette.AddMode(PaletteModes.Line, new ListProvider(":", "Go to Line", ["10"]));

            Assert.IsTrue(palette.Open(PaletteModes.Line));
            WpfTestHost.WaitUntil(() => ItemsOf(palette).Count == 1, "the items of the extra mode");
            palette.Dismiss();

            Assert.IsTrue(palette.Open(PaletteModes.Modes));
            WaitForRows(palette);
            CollectionAssert.Contains(ItemsOf(palette).Values.Select(static item => item.Label).ToArray(), "Go to Line", "The controller lists the mode while it is registered.");
            palette.Dismiss();

            handle.Dispose();
            handle.Dispose();

            Assert.AreSame(first, palette.Controller, "Removing a mode does not replace the controller.");
            Assert.IsFalse(palette.IsAvailable(PaletteModes.Line));
            Assert.IsFalse(palette.Open(PaletteModes.Line));
            CollectionAssert.AreEqual(new[] { PaletteModes.Commands, PaletteModes.Modes }, palette.Modes.ToArray());

            // The controller itself, not only the host, has lost the mode: its next session lists the modes without it.
            Assert.IsTrue(palette.Open(PaletteModes.Modes));
            WaitForRows(palette);
            CollectionAssert.DoesNotContain(ItemsOf(palette).Values.Select(static item => item.Label).ToArray(), "Go to Line");
        });
    }

    [TestMethod]
    public void AContributorSuppliesItsModesWhenTheHostIsCreated()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            var contributor = new FixedContributor(new PaletteModeRegistration(PaletteModes.OpenEditors, new ListProvider("edt ", "Open Editors", ["a.lua"])));
            using var palette = new PaletteHost(commands, contributors: [contributor]);

            Assert.IsTrue(palette.IsAvailable(PaletteModes.OpenEditors));
        });
    }

    [TestMethod]
    public void TheRecentlyUsedCommandsSurviveARestart()
    {
        string folder = Path.Combine(Path.GetTempPath(), "workbench-palette-" + Guid.NewGuid().ToString("N"));
        string recents = Path.Combine(folder, "palette-recent.json");

        try
        {
            WpfTestHost.Run(() =>
            {
                using CommandHost commands = CreateCommands(out _);

                using (var first = new PaletteHost(commands, new PaletteHostOptions { RecentsPath = recents }))
                {
                    first.Open(PaletteModes.Commands, "build");
                    WpfTestHost.WaitUntil(() => ItemsOf(first).ContainsKey("build.run"), "the build command");
                    WpfTestHost.Await(first.Controller.AcceptAsync());
                }

                WpfTestHost.WaitUntil(() => File.Exists(recents), "the recents file");

                using var second = new PaletteHost(commands, new PaletteHostOptions { RecentsPath = recents });

                second.Open(PaletteModes.Commands);
                WpfTestHost.WaitUntil(() => second.Controller.State.Rows.Any(static row => row.Item is not null), "the listing");

                Assert.AreEqual("build.run", second.Controller.State.Rows.First(static row => row.Item is not null).Item!.Key, "The recent command comes first.");
            });
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    [TestMethod]
    public void ADisposedHostRefusesTheController()
    {
        WpfTestHost.Run(() =>
        {
            using CommandHost commands = CreateCommands(out _);
            var palette = new PaletteHost(commands);

            palette.Dispose();
            palette.Dispose();

            Assert.ThrowsException<ObjectDisposedException>(() => palette.Controller);
        });
    }

    private static CommandHost CreateCommands(out Dictionary<string, int> runs)
    {
        var counted = new Dictionary<string, int>();
        var host = new CommandHost();

        CommandDescriptor Command(string id, string title, string category)
            => CommandDescriptor.CreateWithoutResult(
                    id,
                    CommandKind.Action,
                    (_, _) =>
                    {
                        counted[id] = counted.GetValueOrDefault(id) + 1;

                        return Task.CompletedTask;
                    })
                .WithTitle(title)
                .WithCategory(category);

        host.Register(
            "test",
            [
                Command("file.save", "Save", "File"),
                Command("edit.cut", "Cut", "Edit").WithAvailability(() => "Nothing is selected."),
                Command("build.run", "Build Project", "Build")
            ]);

        runs = counted;

        return host;
    }

    private static void WaitForRows(PaletteHost palette)
        => WpfTestHost.WaitUntil(() => palette.Controller.State.Rows.Any(static row => row.Item is not null), "the palette to list");

    private static Dictionary<string, QuickPickItem> ItemsOf(PaletteHost palette)
        => palette.Controller.State.Rows.Where(static row => row.Item is not null).ToDictionary(static row => row.Item!.Key, static row => row.Item!);

    private sealed class GermanText : ICommandTextProvider
    {
        public string? GetTitle(CommandDescriptor command)
            => command.Id == "file.save" ? "Speichern" : null;

        public string? GetCategory(CommandDescriptor command)
            => command.Category == "File" ? "Datei" : null;

        public string? GetMenuTitle(string menuPath)
            => null;

        public char? GetMenuAccessKey(string menuPath)
            => null;
    }

    private sealed class FixedContributor(PaletteModeRegistration registration) : IPaletteModeContributor
    {
        public IEnumerable<PaletteModeRegistration> CreateModes()
            => [registration];
    }

    private sealed class ListProvider(string prefix, string name, string[] items) : IQuickPickProvider
    {
        public string Prefix => prefix;

        public string Name => name;

        public string Placeholder => name;

        public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<QuickPickItem>>([.. items.Select(static item => new QuickPickItem(item, item))]);

        public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}

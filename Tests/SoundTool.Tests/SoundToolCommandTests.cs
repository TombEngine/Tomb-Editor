#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using SoundTool.Agent;
using SoundTool.Commands;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Tests;

/// <summary>
/// The composition root and the commands of SoundTool: every command is registered once with the kind that says what it needs, the commands for agents
/// run without a dialog, and the host is what the views run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolCommandTests
{
    // The id, the kind and the key of the title of each command. A change of a kind is deliberate: it changes what an agent may run.
    private static readonly (string Id, CommandKind Kind, string TitleKey)[] s_commands =
    [
        (SoundToolCommandIds.FileNew, CommandKind.Interactive, "FileNew"),
        (SoundToolCommandIds.FileOpen, CommandKind.Interactive, "FileOpen"),
        (SoundToolCommandIds.FileSave, CommandKind.Interactive, "FileSave"),
        (SoundToolCommandIds.FileSaveAs, CommandKind.Interactive, "FileSaveAs"),
        (SoundToolCommandIds.FileClearRecent, CommandKind.Action, "FileClearRecent"),
        (SoundToolCommandIds.CatalogNew, CommandKind.Action, "CatalogNew"),
        (SoundToolCommandIds.CatalogOpen, CommandKind.Action, "CatalogOpen"),
        (SoundToolCommandIds.CatalogSave, CommandKind.Action, "CatalogSave"),
        (SoundToolCommandIds.CatalogSaveAs, CommandKind.Action, "CatalogSaveAs"),
        (SoundToolCommandIds.ReferenceLoad, CommandKind.Interactive, "ReferenceLoad"),
        (SoundToolCommandIds.ReferenceUnload, CommandKind.Action, "ReferenceUnload"),
        (SoundToolCommandIds.ReferenceOpen, CommandKind.Action, "ReferenceOpen"),
        (SoundToolCommandIds.AppExit, CommandKind.Interactive, "AppExit"),
        (SoundToolCommandIds.CatalogList, CommandKind.Query, "CatalogList"),
        (SoundToolCommandIds.SoundAdd, CommandKind.Interactive, "SoundAdd"),
        (SoundToolCommandIds.SoundCreate, CommandKind.Action, "SoundCreate"),
        (SoundToolCommandIds.SoundSelect, CommandKind.Action, "SoundSelect"),
        (SoundToolCommandIds.SoundGet, CommandKind.Query, "SoundGet"),
        (SoundToolCommandIds.SoundEdit, CommandKind.Action, "SoundEdit"),
        (SoundToolCommandIds.SoundSetSamples, CommandKind.Action, "SoundSetSamples"),
        (SoundToolCommandIds.SoundAssignId, CommandKind.Action, "SoundAssignId"),
        (SoundToolCommandIds.SoundChangeId, CommandKind.Interactive, "SoundChangeId"),
        (SoundToolCommandIds.SoundRemove, CommandKind.Action, "SoundRemove"),
        (SoundToolCommandIds.SoundSetIncluded, CommandKind.Action, "SoundSetIncluded"),
        (SoundToolCommandIds.SoundDelete, CommandKind.Interactive, "SoundDelete"),
        (SoundToolCommandIds.SoundCopy, CommandKind.Action, "SoundCopy"),
        (SoundToolCommandIds.SoundPaste, CommandKind.Action, "SoundPaste"),
        (SoundToolCommandIds.SoundReset, CommandKind.Action, "SoundReset"),
        (SoundToolCommandIds.SoundPlay, CommandKind.Action, "SoundPlay"),
        (SoundToolCommandIds.SoundStop, CommandKind.Action, "SoundStop"),
        (SoundToolCommandIds.SoundFindNext, CommandKind.Interactive, "SoundFindNext"),
        (SoundToolCommandIds.SoundIncludeAll, CommandKind.Action, "SoundIncludeAll"),
        (SoundToolCommandIds.SoundExcludeAll, CommandKind.Action, "SoundExcludeAll"),
        (SoundToolCommandIds.SampleAdd, CommandKind.Interactive, "SampleAdd"),
        (SoundToolCommandIds.SampleBrowse, CommandKind.Interactive, "SampleBrowse"),
        (SoundToolCommandIds.SampleDelete, CommandKind.Action, "SampleDelete"),
        (SoundToolCommandIds.SampleAddFiles, CommandKind.Action, "SampleAddFiles"),
        (SoundToolCommandIds.SfxBuildTr2, CommandKind.Interactive, "SfxBuildTr2"),
        (SoundToolCommandIds.SfxBuildTr3, CommandKind.Interactive, "SfxBuildTr3"),
        (SoundToolCommandIds.SfxUnpack, CommandKind.Interactive, "SfxUnpack"),
        (SoundToolCommandIds.SfxBuild, CommandKind.Action, "SfxBuild"),
        (SoundToolCommandIds.SfxExtract, CommandKind.Action, "SfxExtract"),
        (SoundToolCommandIds.ToolsOptions, CommandKind.Interactive, "ToolsOptions"),
        (SoundToolCommandIds.HelpAbout, CommandKind.Interactive, "HelpAbout"),
        ("edit.undo", CommandKind.Action, "EditUndo"),
        ("edit.redo", CommandKind.Action, "EditRedo")
    ];

    [TestMethod]
    public void TheRootResolvesTheViewModelAndTheHostWithEveryCommandOnce()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Assert.IsNotNull(host.ViewModel);

            string[] ids = [.. host.Host.Catalog.Descriptors.Select(descriptor => descriptor.Id)];

            CollectionAssert.AreEquivalent(s_commands.Select(command => command.Id).ToArray(), ids);
            Assert.AreEqual(ids.Length, ids.Distinct(StringComparer.Ordinal).Count(), "No id is registered twice.");
            Assert.AreSame(host.Host, host.Provider.GetRequiredService<CommandHost>(), "There is one host.");
        });
    }

    [TestMethod]
    public void EveryCommandHasTheKindOfTheTable_AndALocalizedTitleAndCategory()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var text = host.Provider.GetRequiredService<ILocalizationService>();

            foreach (var (id, kind, titleKey) in s_commands)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.AreEqual(kind, descriptor.Kind, id);

                Assert.IsTrue(text.TryGet("~SoundTool.Commands." + titleKey, out string? title), id + " has no title text.");
                Assert.AreEqual(title, descriptor.Title, id);

                Assert.IsFalse(string.IsNullOrWhiteSpace(descriptor.Category), id + " has no category.");
                Assert.IsFalse(descriptor.Category!.StartsWith("Category", StringComparison.Ordinal), id + " has the key of its category and not the text.");
            }
        });
    }

    [TestMethod]
    public void TheCommandsOfTheSelectionAreUnavailableUntilASoundIsSelected_AndTheStateNoticeReachesTheCommand()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var commands = host.Provider.GetRequiredService<HostCommands>();
            var delete = commands[SoundToolCommandIds.SoundDelete];
            int notices = 0;

            delete.CanExecuteChanged += (_, _) => notices++;

            Assert.IsFalse(delete.CanExecute(null));
            Assert.IsFalse(host.Host.CanRun(SoundToolCommandIds.SoundCopy));
            Assert.IsFalse(host.Host.CanRun(SoundToolCommandIds.SoundPlay), "Preview needs a reference project and a sound.");
            Assert.IsTrue(host.Host.CanRun(SoundToolCommandIds.FileSave), "An untitled catalog can be saved.");

            host.ViewModel.CreateSound(1);

            Assert.IsTrue(delete.CanExecute(null));
            Assert.IsTrue(host.Host.CanRun(SoundToolCommandIds.SoundCopy));
            Assert.IsTrue(notices > 0, "The selection changed, so the menus read the availability again.");
        });
    }

    [TestMethod]
    public void TheCommandsForAgentsRunWithoutADialog()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            var created = Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(7, "STEP"));
            var second = Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(3));
            var selected = Run(host, SoundToolCommandIds.SoundSelect, new SoundSelectArguments(7));
            var listed = Run(host, SoundToolCommandIds.CatalogList);

            Assert.AreEqual(CommandRunOutcome.Completed, created.Outcome, created.Message);
            Assert.AreEqual(new SoundSummary(7, "STEP", 0, false), created.ReadValue<SoundSummary>());
            Assert.AreEqual("NEW_SOUND", second.ReadValue<SoundSummary>()?.Name, "Without a name the sound has the default name of a new sound.");
            Assert.AreEqual(7, selected.ReadValue<SoundSummary>()?.Id);
            Assert.AreEqual(7, host.ViewModel.SelectedSound?.Id);

            var catalog = listed.ReadValue<CatalogSummary>() ?? throw new AssertFailedException("catalog.list answered nothing.");

            Assert.IsTrue(catalog.HasUnsavedChanges);
            Assert.IsNull(catalog.File);
            CollectionAssert.AreEqual(new[] { 3, 7 }, catalog.Sounds.Select(sound => sound.Id).ToArray(), "The sounds come in the order of their ids.");

            Assert.AreEqual(0, host.Dialogs.PromptRequests + host.Dialogs.OpenRequests + host.Dialogs.SaveRequests, "No dialog was asked.");
            Assert.AreEqual(0, host.Messages.Confirmations);
            Assert.AreEqual(0, host.Messages.Errors.Count);
        });
    }

    [TestMethod]
    public void TheCommandsForAgentsRefuseAnIdThatCannotBeUsed()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(4));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(4)).Outcome, "The id is assigned.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(-1)).Outcome, "The id is negative.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SoundSelect, new SoundSelectArguments(99)).Outcome, "No sound has the id.");
            Assert.AreEqual(1, host.ViewModel.Sounds.Count);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, SoundToolCommandIds.SoundCreate).Outcome, "The id is required, so a run without arguments is refused.");
        });
    }

    [TestMethod]
    public void TheCommandsThatEditSoundsChangeOnlyWhatTheyAreGiven_AndAnswerTheNewState()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(4, "DOOR"));
            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(9, "WIND"));

            var original = ReadDetails(Run(host, SoundToolCommandIds.SoundGet, new SoundArguments(4)));
            var catalogBefore = host.ViewModel.GetCatalogSummary();

            var edited = Run(host, SoundToolCommandIds.SoundEdit, new SoundEditArguments(4, Volume: 60, Pitch: -20, Range: 12, Global: true, Mode: WadSoundLoopBehaviour.OneShotWait));
            var details = ReadDetails(edited);

            Assert.AreEqual(CommandRunOutcome.Completed, edited.Outcome, edited.Message);
            Assert.AreEqual((60, -20, 12, true, WadSoundLoopBehaviour.OneShotWait), (details.Volume, details.Pitch, details.Range, details.Global, details.Mode));
            Assert.AreEqual(("DOOR", 100, false), (details.Name, details.Chance, details.Included), "The properties that were not given keep their value.");
            Assert.AreEqual(9, host.ViewModel.SelectedSound?.Id, "A change of a sound by id does not move the selection.");
            Assert.AreNotEqual(original.Fingerprint, details.Fingerprint, "The fingerprint of a sound changes when the sound changes.");
            Assert.AreNotEqual(catalogBefore.Fingerprint, host.ViewModel.GetCatalogSummary().Fingerprint, "The fingerprint of the catalog changes when a sound changes.");

            var samples = ReadDetails(Run(host, SoundToolCommandIds.SoundSetSamples, new SoundSamplesArguments(4, ["door_b", "door_a.wav", "door_b.wav"])));

            CollectionAssert.AreEqual(new[] { "door_b.wav", "door_a.wav", "door_b.wav" }, samples.Samples.ToArray(), "The samples come in the given order, with .wav added.");

            var read = ReadDetails(Run(host, SoundToolCommandIds.SoundGet, new SoundArguments(4)));

            Assert.AreEqual(60, read.Volume);
            Assert.AreEqual(samples.Fingerprint, read.Fingerprint, "Reading a sound that did not change gives the fingerprint of the last edit.");
            CollectionAssert.AreEqual(samples.Samples.ToArray(), read.Samples.ToArray());

            var assigned = ReadDetails(Run(host, SoundToolCommandIds.SoundAssignId, new SoundAssignIdArguments(4, 20)));

            Assert.AreEqual((20, "DOOR", 60, 3), (assigned.Id, assigned.Name, assigned.Volume, assigned.Samples.Count), "The sound keeps everything but its id.");
            CollectionAssert.AreEquivalent(new[] { 9, 20 }, host.ViewModel.Sounds.Select(sound => sound.Id).ToArray());

            var included = Run(host, SoundToolCommandIds.SoundSetIncluded, new SoundSetIncludedArguments([20], true)).ReadValue<CatalogSummary>();

            Assert.IsTrue(included?.Sounds.Single(sound => sound.Id == 20).Included);
            Assert.IsFalse(included?.Sounds.Single(sound => sound.Id == 9).Included, "The sounds that are not named keep their value.");

            var removed = Run(host, SoundToolCommandIds.SoundRemove, new SoundRemoveArguments([9])).ReadValue<CatalogSummary>();

            CollectionAssert.AreEqual(new[] { 20 }, removed?.Sounds.Select(sound => sound.Id).ToArray());
            Assert.AreEqual(20, host.ViewModel.SelectedSound?.Id, "The selected sound went, so the selection moved to a sound that is left.");

            Assert.AreEqual(0, host.Dialogs.PromptRequests + host.Dialogs.OpenRequests + host.Dialogs.SaveRequests, "No dialog was asked.");
            Assert.AreEqual(0, host.Messages.Confirmations);
        });
    }

    [TestMethod]
    public void TheCommandsThatEditSoundsRefuseAValueTheyCannotUse_AndChangeNothing()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(4, "DOOR"));
            Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(5, "TAKEN"));

            var before = host.ViewModel.FindSound(4).ToState();

            void Refused<TArguments>(string id, TArguments arguments, string reason)
                => Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, id, arguments).Outcome, reason);

            Refused(SoundToolCommandIds.SoundEdit, new SoundEditArguments(4, Volume: 101), "The volume is at most 100 percent.");
            Refused(SoundToolCommandIds.SoundEdit, new SoundEditArguments(4, Pitch: -101), "The pitch is at least -100 percent.");
            Refused(SoundToolCommandIds.SoundEdit, new SoundEditArguments(4, Range: 256), "The range is at most 255 sectors.");
            Refused(SoundToolCommandIds.SoundEdit, new SoundEditArguments(4, Volume: 50, Chance: -1), "The chance is at least 0 percent, and the valid volume is not applied alone.");
            Refused(SoundToolCommandIds.SoundEdit, new SoundEditArguments(4, Name: " "), "The name is not blank.");
            Refused(SoundToolCommandIds.SoundEdit, new SoundEditArguments(99, Volume: 50), "No sound has the id.");
            Refused(SoundToolCommandIds.SoundGet, new SoundArguments(99), "No sound has the id.");
            Refused(SoundToolCommandIds.SoundSetSamples, new SoundSamplesArguments(4, ["ok.wav", Path.Combine("folder", "inside.wav")]), "A sample is named without a folder.");
            Refused(SoundToolCommandIds.SoundSetSamples, new SoundSamplesArguments(4, [""]), "A sample name is not blank.");
            Refused(SoundToolCommandIds.SoundAssignId, new SoundAssignIdArguments(4, 5), "The id is taken.");
            Refused(SoundToolCommandIds.SoundAssignId, new SoundAssignIdArguments(4, -1), "The id is negative.");
            Refused(SoundToolCommandIds.SoundRemove, new SoundRemoveArguments([4, 99]), "One id names no sound, so none is removed.");
            Refused(SoundToolCommandIds.SoundRemove, new SoundRemoveArguments([]), "No sound is named.");
            Refused(SoundToolCommandIds.SoundSetIncluded, new SoundSetIncludedArguments([4, 99], true), "One id names no sound, so none changes.");

            Assert.AreEqual(before, host.ViewModel.FindSound(4).ToState(), "A refused command changed the sound.");
            Assert.AreEqual(2, host.ViewModel.Sounds.Count);
        });
    }

    [TestMethod]
    public void EveryCommandThatAnAgentCanReachSaysWhatItDoes()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            foreach (string id in SoundToolAgentRules.Create(host.Host).CommandIds)
            {
                Assert.IsTrue(host.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);

                string description = descriptor.Description ?? string.Empty;

                Assert.IsFalse(string.IsNullOrWhiteSpace(description), id + " has no description, which the agent reads to choose a command.");
                Assert.IsFalse(description.EndsWith("Description", StringComparison.Ordinal), id + " has the key of its description and not the text.");
            }
        });
    }

    [TestMethod]
    public void AddSoundIsTheInteractiveWrapperOfTheSameCode()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            host.Dialogs.Prompts.Enqueue("12");

            var result = Run(host, SoundToolCommandIds.SoundAdd);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreEqual(1, host.Dialogs.PromptRequests, "The user was asked for the id.");
            Assert.AreEqual(12, host.ViewModel.SelectedSound?.Id);
            Assert.AreEqual("NEW_SOUND", host.ViewModel.SelectedSound?.Name);
        });
    }

    [TestMethod]
    public void OpenTakesAnOptionalPath_AndWithoutOneAsksTheUser()
    {
        StaUiThread.Run(() =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "soundtool-open-test-" + Guid.NewGuid().ToString("N"));
            string catalog = Path.Combine(folder, "catalog.xml");

            Directory.CreateDirectory(folder);

            try
            {
                using var host = new SoundToolTestHost();

                Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(5, "ONE"));
                host.Dialogs.SavePath = catalog;
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.FileSaveAs).Outcome);
                Assert.IsTrue(File.Exists(catalog));
                CollectionAssert.AreEqual(new[] { catalog }, RecentFileList.NewestFirst(host.Settings.Current.RecentFiles).ToArray(), "A saved catalog is a recent file of the settings.");

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.FileNew).Outcome);
                Assert.AreEqual(0, host.ViewModel.Sounds.Count);

                var opened = Run(host, SoundToolCommandIds.FileOpen, new OpenCatalogArguments(catalog));

                Assert.AreEqual(CommandRunOutcome.Completed, opened.Outcome, opened.Message);
                Assert.AreEqual(0, host.Dialogs.OpenRequests, "A path was given, so the user was not asked.");
                Assert.AreEqual(5, opened.ReadValue<CatalogSummary>()?.Sounds.Single().Id);
                Assert.AreEqual(catalog, host.Settings.Current.LastCatalogPath);

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.FileOpen).Outcome, "The key and the menu run it without arguments.");
                Assert.AreEqual(1, host.Dialogs.OpenRequests, "The user was asked for the file.");

                Run(host, SoundToolCommandIds.FileClearRecent);

                Assert.AreEqual(0, host.Settings.Current.RecentFiles.Count);
            }
            finally
            {
                Directory.Delete(folder, recursive: true);
            }
        });
    }

    [TestMethod]
    public void EveryCommandIdAndShortcutIdThatTheXamlNamesExistsInTheCatalog()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            string folder = Path.Combine(RepositoryLocator.FindRoot(), "SoundTool");
            string[] files = [.. Directory.EnumerateFiles(folder, "*.xaml", SearchOption.AllDirectories).Where(file => !file.Contains(@"\obj\") && !file.Contains(@"\bin\"))];
            var ids = files
                .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"(?:Commands|Shortcuts|Titles)\[([^\]\s]+)\]").Select(match => match.Groups[1].Value))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            Assert.IsTrue(ids.Length >= 20, "The XAML of the window names its commands.");

            string[] missing = [.. ids.Where(id => !host.Host.Catalog.TryGetDescriptor(id, out _))];

            Assert.AreEqual(string.Empty, string.Join(", ", missing), "A typo makes an item that is always disabled.");
        });
    }

    private static SoundDetails ReadDetails(CommandRunResult result)
        => result.ReadValue<SoundDetails>() ?? throw new AssertFailedException("The command answered no sound: " + result.Outcome + " " + result.Message);

    private static CommandRunResult Run(SoundToolTestHost host, string id)
        => host.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    private static CommandRunResult Run<TArguments>(SoundToolTestHost host, string id, TArguments arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}

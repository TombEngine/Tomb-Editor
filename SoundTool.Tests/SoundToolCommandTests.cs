#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using SoundTool.Commands;
using SoundTool.ViewModels;
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TestSupport;
using TombLib.Utils;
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
        (SoundToolCommandIds.ReferenceLoad, CommandKind.Interactive, "ReferenceLoad"),
        (SoundToolCommandIds.ReferenceUnload, CommandKind.Action, "ReferenceUnload"),
        (SoundToolCommandIds.AppExit, CommandKind.Interactive, "AppExit"),
        (SoundToolCommandIds.CatalogList, CommandKind.Query, "CatalogList"),
        (SoundToolCommandIds.SoundAdd, CommandKind.Interactive, "SoundAdd"),
        (SoundToolCommandIds.SoundCreate, CommandKind.Action, "SoundCreate"),
        (SoundToolCommandIds.SoundSelect, CommandKind.Action, "SoundSelect"),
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
        (SoundToolCommandIds.SfxBuildTr2, CommandKind.Interactive, "SfxBuildTr2"),
        (SoundToolCommandIds.SfxBuildTr3, CommandKind.Interactive, "SfxBuildTr3"),
        (SoundToolCommandIds.SfxUnpack, CommandKind.Interactive, "SfxUnpack"),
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

            string folder = Path.Combine(XamlLocalizationKeys.FindRepositoryRoot(), "SoundTool");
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

    private static CommandRunResult Run(SoundToolTestHost host, string id)
        => host.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    private static CommandRunResult Run<TArguments>(SoundToolTestHost host, string id, TArguments arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}

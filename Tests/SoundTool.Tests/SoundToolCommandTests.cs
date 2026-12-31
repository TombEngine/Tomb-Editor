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
/// The composition root and the commands of SoundTool: every command is registered once with the kind that says what it needs, and the host is what the
/// views run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SoundToolCommandTests
{
    // The id, the kind and the key of the title of each command. A change of a kind is deliberate: a command that is not Interactive never waits for an answer.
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
        (SoundToolCommandIds.SoundAdd, CommandKind.Interactive, "SoundAdd"),
        (SoundToolCommandIds.SoundChangeId, CommandKind.Interactive, "SoundChangeId"),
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
    public void AnIdMustBeFreeAndNotNegative_AndASoundKeepsEverythingButItsId()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();
            var model = host.ViewModel;
            var sound = model.CreateSound(4, "DOOR");

            sound.Volume = 60;
            sound.Samples.Add(new SampleViewModel("door.wav"));
            model.CreateSound(5, "TAKEN");
            model.SelectedSound = sound;

            var before = sound.ToState();

            Assert.ThrowsException<InvalidOperationException>(() => model.CreateSound(4), "The id is assigned.");
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => model.CreateSound(-1), "The id is negative.");
            Assert.ThrowsException<InvalidOperationException>(() => model.AssignId(4, 5), "The id is taken.");
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => model.AssignId(4, -1), "The id is negative.");
            Assert.AreEqual(before, model.FindSound(4).ToState(), "A refused change leaves the sound as it was.");
            Assert.AreEqual(2, model.Sounds.Count);

            model.AssignId(4, 20);

            var moved = model.FindSound(20).ToState();

            Assert.AreEqual(("DOOR", 60, 1), (moved.Name, moved.Volume, moved.Samples.Length));
            Assert.AreEqual(20, model.SelectedSound?.Id, "The sound stays selected under its new id.");
            CollectionAssert.AreEquivalent(new[] { 5, 20 }, model.Sounds.Select(item => item.Id).ToArray());
        });
    }

    [TestMethod]
    public void AddSoundAsksForTheIdAndSelectsTheNewSound()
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

                host.ViewModel.CreateSound(5, "ONE");
                host.Dialogs.SavePath = catalog;
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.FileSaveAs).Outcome);
                Assert.IsTrue(File.Exists(catalog));
                CollectionAssert.AreEqual(new[] { catalog }, RecentFileList.NewestFirst(host.Settings.Current.RecentFiles).ToArray(), "A saved catalog is a recent file of the settings.");

                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.FileNew).Outcome);
                Assert.AreEqual(0, host.ViewModel.Sounds.Count);

                var opened = Run(host, SoundToolCommandIds.FileOpen, new OpenCatalogArguments(catalog));

                Assert.AreEqual(CommandRunOutcome.Completed, opened.Outcome, opened.Message);
                Assert.AreEqual(0, host.Dialogs.OpenRequests, "A path was given, so the user was not asked.");
                Assert.AreEqual(catalog, opened.ReadValue<string>(), "The result names the file of the catalog.");
                Assert.AreEqual(5, host.ViewModel.Sounds.Single().Id);
                Assert.AreEqual(catalog, host.Settings.Current.LastCatalogPath);

                Assert.AreEqual(CommandRunOutcome.Unavailable, Run(host, SoundToolCommandIds.FileOpen).Outcome, "The key and the menu run it without arguments. The user chose no file, so nothing was opened.");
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
    public void ACommandThatDoesNothingIsNotCompleted()
    {
        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            host.Dialogs.Prompts.Enqueue("12");
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SoundAdd).Outcome);
            Assert.AreEqual(CommandRunOutcome.Unavailable, Run(host, SoundToolCommandIds.SoundPaste).Outcome, "The clipboard is empty.");
            Assert.AreEqual(CommandRunOutcome.Unavailable, Run(host, SoundToolCommandIds.SampleDelete).Outcome, "No sample is selected.");

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SoundCopy).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.SoundPaste).Outcome);

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, SoundToolCommandIds.AppExit).Outcome);
            host.Dialogs.ClosesOnRequest = false;
            Assert.IsInstanceOfType(Run(host, SoundToolCommandIds.AppExit).Exception, typeof(OperationCanceledException), "The user kept the program open.");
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

    private static CommandRunResult Run(SoundToolTestHost host, string id)
        => host.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    private static CommandRunResult Run<TArguments>(SoundToolTestHost host, string id, TArguments arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}

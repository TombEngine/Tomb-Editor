using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Documents;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The wads that an extension opens, makes, saves and closes by their paths.
/// </summary>
[TestClass]
public sealed class WadFilesByPathTests
{
    private readonly string _folder = Directory.CreateTempSubdirectory("wad-files-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task ManyWadsAreOpenedChangedAndSaved_WithoutAQuestion()
    {
        using var scope = new ToolScope();
        IWadFiles files = CreateFiles(scope);
        IWadEdits edits = scope.CreateEdits("Batch");
        string first = Write("First.wad2");
        string second = Write("Second.wad2");

        foreach (string file in new[] { first, second })
        {
            AssertDone(await files.OpenAsync(WadPlace.Destination, file));
            Assert.AreEqual(OutcomeKind.Unchanged, (await files.SaveAsync()).Kind, "A wad without changes is not written again.");
            Assert.AreEqual(OutcomeKind.Done, (await edits.ApplyAsync(new WadEdit("Tidy", [new DeleteObject(new WadSlot(WadObjectKind.Static, 5))]))).Kind);
            AssertDone(await files.SaveAsync());
            Assert.IsFalse(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
        }

        AssertDone(await files.OpenAsync(WadPlace.Source, first));
        Assert.IsFalse(scope.Wads.Source!.Statics.ContainsKey(new WadStaticId(5)));
        Assert.AreEqual(second, scope.Wads.Destination.FileName);

        AssertDone(await files.CloseAsync(WadPlace.Source));
        AssertDone(await files.CloseAsync(WadPlace.Destination));
        Assert.IsNull(scope.Workspace.Source);
        Assert.IsNull(scope.Workspace.Destination);
        Assert.AreEqual(OutcomeKind.Unchanged, (await files.CloseAsync(WadPlace.Destination)).Kind);
        AssertRefused(RefusalKind.NothingOpen, "No destination wad is open.", await files.SaveAsync());
    }

    [TestMethod]
    public async Task ANewWadIsSavedUnderAName_AsByHand()
    {
        using var scope = new ToolScope();
        IWadFiles files = CreateFiles(scope);
        string file = Path.Combine(_folder, "New.wad2");

        AssertDone(await files.CreateAsync("TombEngine"));
        Assert.AreEqual(TRVersion.Game.TombEngine, scope.Wads.Destination.GameVersion);
        AssertRefused(RefusalKind.NotPossible, "The wad has no file yet. Save it under a name first.", await files.SaveAsync());

        AssertDone(await files.SaveAsync(file));
        Assert.AreEqual(file, scope.Wads.Destination.FileName);
        Assert.AreEqual(OutcomeKind.Unchanged, (await files.SaveAsync()).Kind);

        string copy = Path.Combine(_folder, "Copy.wad2");

        AssertDone(await files.SaveAsync(copy));
        Assert.AreEqual(copy, scope.Wads.Destination.FileName, "Another name is a save as.");
        Assert.IsTrue(File.Exists(file));
    }

    [TestMethod]
    [DataRow(MessageBoxOutcome.Cancel)]
    [DataRow(MessageBoxOutcome.No)]
    [DataRow(MessageBoxOutcome.Yes)]
    public async Task TheUserIsAskedAboutUnsavedChanges_BeforeTheWadIsReplacedOrClosed(MessageBoxOutcome answer)
    {
        var dialogs = new TestWadToolDialogs { SaveAnswer = answer };
        using var scope = new ToolScope(dialogs: dialogs);
        IWadFiles files = CreateFiles(scope);
        string file = Write("Wad.wad2");
        string other = Write("Other.wad2");
        Func<Task<WadFileOutcome>>[] calls = [() => files.OpenAsync(WadPlace.Destination, other), () => files.CreateAsync("TR4"), () => files.CloseAsync(WadPlace.Destination)];

        foreach (Func<Task<WadFileOutcome>> call in calls)
        {
            // The wads are clean at this point or were kept, so nothing is asked.
            scope.Workspace.Close(WadArea.Destination);
            AssertDone(await files.OpenAsync(WadPlace.Destination, Write("Wad.wad2")));
            _ = scope.CreateEdits("Batch").Apply("Tidy", new DeleteObject(new WadSlot(WadObjectKind.Static, 5)));
            dialogs.Requests.Clear();

            Wad2 wad = scope.Wads.Destination;
            WadFileOutcome outcome = await call();

            CollectionAssert.AreEqual(new[] { nameof(TestWadToolDialogs.AskToSaveChanges) }, dialogs.Requests);

            if (answer == MessageBoxOutcome.Cancel)
            {
                AssertRefused(RefusalKind.Declined, "The user did not want it.", outcome);
                Assert.AreSame(wad, scope.Wads.Destination);
                Assert.IsTrue(WadDocumentState.Of(scope.Workspace.Destination!).HasUnsavedChanges);
            }
            else
            {
                AssertDone(outcome);
                Assert.AreNotSame(wad, scope.Workspace.Destination?.Wad);
            }

            Assert.AreEqual(answer != MessageBoxOutcome.Yes, Wad2.ImportFromFile(file, true, dialogs.LoadQuestions).Statics.ContainsKey(new WadStaticId(5)));
        }
    }

    [TestMethod]
    public async Task WhatFails_LeavesTheWadsAndSaysWhy()
    {
        using var scope = new ToolScope();
        IWadFiles files = CreateFiles(scope);
        string file = Write("Wad.wad2");
        string broken = Path.Combine(_folder, "Broken.wad2");

        File.WriteAllText(broken, "nothing");
        AssertDone(await files.OpenAsync(WadPlace.Destination, file));

        Wad2 wad = scope.Wads.Destination;
        WadFileOutcome outcome = await files.OpenAsync(WadPlace.Destination, broken);

        Assert.AreEqual((OutcomeKind.Refused, RefusalKind.Failed), (outcome.Kind, outcome.Refusal));
        Assert.IsFalse(string.IsNullOrWhiteSpace(outcome.Reason));
        Assert.AreSame(wad, scope.Wads.Destination);
        Assert.AreEqual(RefusalKind.Failed, (await files.OpenAsync(WadPlace.Source, Path.Combine(_folder, "Missing.wad2"))).Refusal);

        // The dialogs of this scope fail when one of them is shown, so nothing but the outcome tells it.
        outcome = await files.SaveAsync(Path.Combine(_folder, "No such folder", "Wad.wad2"));
        Assert.AreEqual(RefusalKind.Failed, outcome.Refusal);
        Assert.IsFalse(string.IsNullOrWhiteSpace(outcome.Reason));
        Assert.AreEqual(file, scope.Wads.Destination.FileName);

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.OpenAsync(WadPlace.Destination, "Wad.wad2"));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.SaveAsync(Path.Combine(_folder, "Wad.wad")));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => files.CreateAsync("TR9"));
    }

    [TestMethod]
    public async Task AnotherWadOrAnOpenEditor_KeepsTheExtensionFromSavingTheWrongThing()
    {
        using var scope = new ToolScope();
        IOpenWads wads = CreateWads(scope);
        IWadFiles files = CreateFiles(scope, wads);
        string file = Write("Wad.wad2");

        AssertDone(await files.OpenAsync(WadPlace.Destination, file));

        long revision = wads.GetRevision(WadPlace.Destination);

        AssertDone(await files.OpenAsync(WadPlace.Destination, Write("Other.wad2")));
        AssertRefused(RefusalKind.Changed, "The wad has changed since the extension read it.", await files.SaveAsync(file, revision));
        AssertRefused(RefusalKind.Changed, "The wad has changed since the extension read it.", await files.CloseAsync(WadPlace.Destination, revision));

        using (scope.OpenEditor(new WadStaticId(5)))
        {
            foreach (WadFileOutcome outcome in new[] { await files.SaveAsync(file), await files.CloseAsync(WadPlace.Destination), await files.OpenAsync(WadPlace.Source, file) })
                AssertRefused(RefusalKind.Busy, "Close the window that is open over the main window of WadTool first.", outcome);
        }

        AssertDone(await files.SaveAsync(file, wads.GetRevision(WadPlace.Destination)));
    }

    // The wad that something else has written would be gone, as with the path that the wad was opened from.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AFileThatSomethingElseHasWritten_IsAskedAboutAlsoThroughALink(bool answer)
    {
        var dialogs = new TestWadToolDialogs { ReplaceChangedFileAnswer = answer };
        using var scope = new ToolScope(dialogs: dialogs);
        IWadFiles files = CreateFiles(scope);
        string folder = Directory.CreateDirectory(Path.Combine(_folder, "Wads")).FullName;
        string link = Path.Combine(_folder, "Link");

        FolderLink.Create(link, folder);
        AssertDone(await files.OpenAsync(WadPlace.Destination, Write(Path.Combine("Wads", "Wad.wad2"))));
        File.WriteAllText(Path.Combine(folder, "Wad.wad2"), "something else");
        dialogs.Requests.Clear();

        WadFileOutcome outcome = await files.SaveAsync(Path.Combine(link, "Wad.wad2"));

        CollectionAssert.AreEqual(new[] { nameof(TestWadToolDialogs.ConfirmReplaceChangedFile) }, dialogs.Requests);
        Assert.AreEqual(answer ? OutcomeKind.Done : OutcomeKind.Refused, outcome.Kind, outcome.Reason);
        Assert.AreEqual(answer, new FileInfo(Path.Combine(folder, "Wad.wad2")).Length > 100);
    }

    private string Write(string name)
    {
        string file = Path.Combine(_folder, name);

        Wad2Writer.SaveToFile(WadFixture.Create(), file);

        return file;
    }

    private static IOpenWads CreateWads(ToolScope scope)
        => ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());

    private static IWadFiles CreateFiles(ToolScope scope, IOpenWads? wads = null)
        => ActivatorUtilities.CreateInstance<WadFilesByPath>(scope.Services, wads ?? CreateWads(scope), scope.CreateFileRuns(), new ExtensionRuns());

    private static void AssertDone(WadFileOutcome outcome)
        => Assert.AreEqual(new WadFileOutcome(OutcomeKind.Done), outcome);

    private static void AssertRefused(RefusalKind kind, string reason, WadFileOutcome outcome)
        => Assert.AreEqual(new WadFileOutcome(OutcomeKind.Refused) { Refusal = kind, Reason = reason }, outcome);
}

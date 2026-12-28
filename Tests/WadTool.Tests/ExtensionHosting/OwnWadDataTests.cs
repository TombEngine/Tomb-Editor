using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using System;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.IO;
using TombLib.LevelData.IO;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// What extensions keep in the files of the wads: a change of the destination wad is one step with everything else, each extension sees only its own, and it belongs to the file and not to the objects.
/// </summary>
[TestClass]
public sealed class OwnWadDataTests
{
    private static readonly ExtensionData s_first = ExtensionData.FromText(1, "first");
    private static readonly ExtensionData s_second = ExtensionData.FromText(2, "second");
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_sourceStatic = new(WadObjectKind.Static, WadFixture.SourceStaticId);

    [TestMethod]
    public void AChangeOfTheDataAndTheWadIsOneStep()
    {
        using var scope = Open();
        OwnWadData own = Read(scope, "Credits");
        byte[] before = Save(scope.Wads.Destination);
        int notices = scope.DestinationChanges;

        Assert.IsNull(own.Read(WadPlace.Destination));

        WadEditOutcome outcome = Edit(scope, "Credits", static edit =>
        {
            edit.SetOwnData(s_second);
            edit.Delete(s_static);
            edit.SetOwnData(s_first);
        });

        byte[] after = Save(scope.Wads.Destination);

        Assert.AreEqual(WadEditOutcomeKind.Done, outcome.Kind);
        Assert.AreEqual(s_first, own.Read(WadPlace.Destination));
        Assert.IsNull(own.Read(WadPlace.Source));
        Assert.IsTrue(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(notices + 1, scope.DestinationChanges);

        Undo(scope);
        CollectionAssert.AreEqual(before, Save(scope.Wads.Destination));
        Assert.IsNull(own.Read(WadPlace.Destination));
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(notices + 2, scope.DestinationChanges);

        Assert.AreEqual(UndoOutcome.Applied, GetHistory(scope).RedoAsync().AsTask().GetAwaiter().GetResult().Outcome);
        CollectionAssert.AreEqual(after, Save(scope.Wads.Destination));
    }

    [TestMethod]
    public void DataAloneIsAStep_AndTheSameDataIsNone()
    {
        using var scope = Open();
        OwnWadData own = Read(scope, "Credits");
        byte[] before = Save(scope.Wads.Destination);

        Assert.AreEqual(WadEditOutcomeKind.Unchanged, Edit(scope, "Credits", static edit => edit.SetOwnData(null)).Kind);
        Assert.AreEqual(WadEditOutcomeKind.Done, Edit(scope, "Credits", static edit => edit.SetOwnData(s_first)).Kind);
        Assert.AreEqual(WadEditOutcomeKind.Unchanged, Edit(scope, "Credits", static edit => edit.SetOwnData(ExtensionData.FromText(1, "first"))).Kind);
        Assert.AreEqual(1, GetHistory(scope).UndoDescriptions.Count);

        Assert.AreEqual(WadEditOutcomeKind.Done, Edit(scope, "Credits", static edit => edit.SetOwnData(null)).Kind);
        CollectionAssert.AreEqual(before, Save(scope.Wads.Destination));

        Undo(scope);
        Assert.AreEqual(s_first, own.Read(WadPlace.Destination));
    }

    [TestMethod]
    public void TwoExtensionsHaveTheirOwnData()
    {
        using var scope = Open();

        Edit(scope, "Credits", static edit => edit.SetOwnData(s_first));
        Edit(scope, "Import", static edit => edit.SetOwnData(s_second));
        Assert.AreEqual(s_first, Read(scope, "Credits").Read(WadPlace.Destination));
        Assert.AreEqual(s_second, Read(scope, "Import").Read(WadPlace.Destination));

        Edit(scope, "Credits", static edit => edit.SetOwnData(null));
        Assert.IsNull(Read(scope, "Credits").Read(WadPlace.Destination));
        Assert.AreEqual(s_second, Read(scope, "Import").Read(WadPlace.Destination));
    }

    [TestMethod]
    public void AChangeThatFailsLeavesTheData()
    {
        using var scope = Open();

        Edit(scope, "Credits", static edit => edit.SetOwnData(s_first));

        byte[] before = Save(scope.Wads.Destination);
        IWadEdit? kept = null;

        Assert.ThrowsException<ArgumentException>(() => Edit(scope, "Credits", edit =>
        {
            kept = edit;
            edit.SetOwnData(s_second);
            edit.Delete(new WadSlot(WadObjectKind.Static, 999));
        }));

        CollectionAssert.AreEqual(before, Save(scope.Wads.Destination));
        Assert.ThrowsException<InvalidOperationException>(() => kept!.SetOwnData(null));
        CollectionAssert.AreEqual(before, Save(scope.Wads.Destination));
    }

    [TestMethod]
    public void AnObjectOfAnotherWadLeavesTheDataBehind()
    {
        using var scope = Open();

        scope.Wads.Source.ExtensionParts = ExtensionParts.None.With(new ExtensionPart("test.credits", "Credits", 1, new byte[] { 1 }));
        Assert.IsNotNull(Read(scope, "Credits").Read(WadPlace.Source));

        Edit(scope, "Credits", static edit => edit.Copy(WadPlace.Source, [new WadCopy(s_sourceStatic)]));
        Assert.IsNull(Read(scope, "Credits").Read(WadPlace.Destination));

        Edit(scope, "Credits", static edit => edit.SetOwnData(s_first));
        Assert.AreEqual(1, Read(scope, "Credits").Read(WadPlace.Source)?.Bytes.Length, "The source stays as it is.");
    }

    [TestMethod]
    public void AWadConvertedToTombEngineKeepsTheData()
    {
        using var scope = Open();

        Edit(scope, "Credits", static edit => edit.SetOwnData(s_first));

        Assert.AreSame(scope.Wads.Destination.ExtensionParts, WadEngineConversion.ToTombEngine(scope.Wads.Destination, TombEngineConverter.ReferenceWadPath).ExtensionParts);
    }

    [TestMethod]
    public void AWadThatIsSavedForTheFirstTimeHasTheDataAfterwards()
    {
        string folder = Directory.CreateTempSubdirectory("OwnWadData").FullName;

        try
        {
            var dialogs = new TestWadToolDialogs { SavePath = Path.Combine(folder, "new.wad2") };
            using var scope = new ToolScope(dialogs: dialogs) { Wads = { Destination = WadFixture.Create() } };

            Edit(scope, "Credits", static edit => edit.SetOwnData(s_first));
            scope.Shell.Save(saveAs: false);
            Assert.AreEqual(s_first, Read(scope, "Credits").Read(WadPlace.Destination));

            scope.Shell.Load(WadArea.Destination, dialogs.SavePath);
            Assert.AreEqual(s_first, Read(scope, "Credits").Read(WadPlace.Destination));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ToolScope Open()
    {
        var scope = new ToolScope { Wads = { Destination = WadFixture.Create(), Source = WadFixture.CreateSource() } };

        scope.Wads.MarkSaved();

        return scope;
    }

    private static OwnWadData Read(ToolScope scope, string extension)
        => ActivatorUtilities.CreateInstance<OwnWadData>(scope.Services, ExtensionServiceAccess.Describe(extension));

    private static WadEditOutcome Edit(ToolScope scope, string extension, Action<IWadEdit> change)
        => ActivatorUtilities.CreateInstance<WadEdits>(scope.Services, ExtensionServiceAccess.Describe(extension), new ExtensionNotices(new WadToolExtensionMessages(scope.Notifications))).Run("Change", change);

    private static void Undo(ToolScope scope)
        => Assert.AreEqual(UndoOutcome.Applied, GetHistory(scope).UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);

    private static UndoHistory GetHistory(ToolScope scope)
        => WadHistory.Of(scope.Workspace.Destination!).History;

    private static byte[] Save(Wad2 wad)
    {
        using var stream = new MemoryStream();

        Wad2Writer.SaveToStream(wad, stream);

        return stream.ToArray();
    }
}

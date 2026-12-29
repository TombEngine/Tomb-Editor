using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using TestSupport;
using WadTool.History;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// Goes back and forth over the newest step of the destination wad.
/// </summary>
internal static class UndoRedo
{
    /// <summary>Undoes the newest step and does it again, and requires the wad to be exactly what it was before the step and after it.</summary>
    /// <param name="scope">The services.</param>
    /// <param name="before">The wad before the step.</param>
    public static void AssertExact(ToolScope scope, string before)
    {
        UndoHistory history = WadHistory.Of(scope.Workspace.Destination!).History;
        string after = WadTextDump.Dump(scope.Wads.Destination);
        byte[] saved = WadBytes.Save(scope.Wads.Destination);

        _ = history.UndoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(before, WadTextDump.Dump(scope.Wads.Destination), "Undo.");

        _ = history.RedoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(after, WadTextDump.Dump(scope.Wads.Destination), "Redo.");
        CollectionAssert.AreEqual(saved, WadBytes.Save(scope.Wads.Destination));
    }
}

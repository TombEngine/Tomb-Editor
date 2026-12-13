using System.IO;
using System.Reflection;
using System.Text;
using TestSupport;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// Runs a command that changes the level, then undoes it as far as the editor can, then redoes it, and compares the level (without the state of the user
/// interface) with the fixture after the undo and with the level after the command after the redo. The golden of a case says what happened, so a command whose undo
/// is incomplete has its actual result frozen in its golden and is not a failure; the guard against a change is the golden.
/// </summary>
/// <remarks>
/// <para>KNOWN GAPS: the goldens whose verdict is "no" or whose undo depth is 0. They freeze the editor as it is; the merges of the lane that fixes the undo will turn
/// several of them to "yes" and their goldens are then regenerated on purpose.</para>
/// <list type="bullet">
/// <item><description>No undo step (depth 0): GenerateObjectNames pushes nothing to the undo manager. (LockRoom, ToggleOpacity and
/// SetStaticMeshesColorToRoomLight were closed by E1; DeleteRooms.room, SplitRoom, MirrorRoomsX and SplitSectorObjectOnSelection by E3.)</description></item>
/// <item><description>Delete: the undo puts the object back at the end of the room's list (the indexes of the objects after it shift) and does not restore the triggers
/// that point at it, one of them in another room.</description></item>
/// <item><description>Delete.trigger: the undo restores nothing and there is nothing to redo.</description></item>
/// <item><description>DuplicateRoom: the undo leaves the copy of the room.</description></item>
/// <item><description>ClearAllTexturesInLevel: the undo (15 steps) misses the textured face of the annex.</description></item>
/// <item><description>AddPortal and NewRoomUp: the undo restores the fixture, but the redo does not bring back the level after the command.</description></item>
/// </list>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class UndoRoundTripTests
{
    private const int StepLimit = 100;

    /// <summary>Gets the commands (and their case names) of the round trips: geometry, textures, objects, rooms and triggers.</summary>
    public static IEnumerable<object[]> Cases
        =>
        [
            ["RaiseQA1Click", ""],
            ["LowerWS4Click", ""],
            ["FlattenFloor", ""],
            ["SetWall", ""],
            ["SetBox", ""],
            ["SetDiagonalFloorStep", ""],
            ["FlipFloorSplit", ""],
            ["GridWallsIn3", ""],
            ["SmoothFloor", ""],
            ["ResetGeometry", ""],
            ["TextureFloor", ""],
            ["ClearAllTexturesInRoom", ""],
            ["ClearAllTexturesInLevel", ""],
            ["MoveObjectUp", ""],
            ["RotateObjectLeft", ""],
            ["Delete", ""],
            ["Delete", "trigger"],
            ["MoveObjectToCurrentRoom", ""],
            ["AddGhostBlocksToSelection", ""],
            ["SplitSectorObjectOnSelection", ""],
            ["ToggleOpacity", ""],
            ["SetStaticMeshesColorToRoomLight", ""],
            ["GenerateObjectNames", ""],
            ["DeleteRooms", "room"],
            ["DuplicateRoom", ""],
            ["NewRoomUp", ""],
            ["MoveRoomLeft", ""],
            ["AddPortal", ""],
            ["MirrorRoomsX", ""],
            ["SplitRoom", ""],
            ["LockRoom", ""]
        ];

    /// <summary>Gets the display name of a case.</summary>
    public static string DisplayName(MethodInfo method, object[] data)
        => (string)data[0] + (((string)data[1]).Length == 0 ? string.Empty : "." + (string)data[1]);

    [TestMethod]
    [DynamicData(nameof(Cases), DynamicDataSourceType.Property, DynamicDataDisplayName = nameof(DisplayName))]
    public void UndoAndRedoDoWhatTheGoldenSays(string command, string caseName)
    {
        CommandCase commandCase = CommandCases.Find(command, caseName);
        string text = CommandRunner.Run(commandCase, Describe, withoutUiState: true);

        Golden.Verify(CharacterizationPaths.UndoGoldens, commandCase.GoldenName, text);
    }

    private static string Describe(CommandExecution execution)
    {
        Assert.AreEqual(0, execution.RefusedWindows.Length, "The command tried to open a window: " + string.Join("; ", execution.RefusedWindows));

        EditorUndoManager undo = execution.Editor.UndoManager;
        LevelDumpOptions options = LevelDumpOptions.WithoutUiState;
        string fixture = execution.DumpBeforeWithoutUiState;
        string afterCommand = execution.DumpAfterWithoutUiState;
        var text = new StringBuilder();

        text.AppendLine("command: " + execution.Command.Name);
        text.AppendLine("case: " + (execution.Case.Name.Length == 0 ? "(primary)" : execution.Case.Name));
        text.AppendLine("outcome of the command: " + (execution.Exception is { } exception ? "threw " + CommandRunner.DescribeException(exception) : "completed"));
        text.AppendLine("level changed by the command: " + Count(fixture, afterCommand));

        int undoSteps = 0;

        while (undo.UndoPossible && undoSteps < StepLimit)
        {
            undo.Undo();
            undoSteps++;
        }

        string afterUndo = execution.Dump(options);
        int redoSteps = 0;

        while (undo.RedoPossible && redoSteps < StepLimit)
        {
            undo.Redo();
            redoSteps++;
        }

        string afterRedo = execution.Dump(options);

        text.AppendLine("undo depth after the command: " + undoSteps);
        text.AppendLine("redo depth after the undo: " + redoSteps);
        text.AppendLine("undo restores the fixture: " + Verdict(fixture, afterUndo));
        AppendDifference(text, fixture, afterUndo);
        text.AppendLine("redo restores the level after the command: " + Verdict(afterCommand, afterRedo));
        AppendDifference(text, afterCommand, afterRedo);
        text.AppendLine("undo and redo possible at the end: " + undo.UndoPossible + " / " + undo.RedoPossible);

        return text.ToString();
    }

    private static string Count(string expected, string actual)
        => LineDiff.Compare(expected, actual).Count is var count and > 0 ? $"yes ({count} lines)" : "no";

    private static string Verdict(string expected, string actual)
        => LineDiff.Compare(expected, actual).Count is var count and > 0 ? $"no, {count} lines differ" : "yes";

    private static void AppendDifference(StringBuilder text, string expected, string actual)
    {
        foreach (string line in LineDiff.Compare(expected, actual))
            text.AppendLine("  " + line);
    }

    [TestMethod]
    public void ThereAreNoUndoGoldensOfCasesThatAreNotRun()
    {
        var expected = Cases.Select(item => CommandCases.Find((string)item[0], (string)item[1]).GoldenName + ".txt").ToHashSet(StringComparer.OrdinalIgnoreCase);
        List<string> orphans = Directory.Exists(CharacterizationPaths.UndoGoldens)
            ? Directory.GetFiles(CharacterizationPaths.UndoGoldens, "*.txt").Select(path => Path.GetFileName(path)).Where(name => !expected.Contains(name)).ToList()
            : [];

        if (Golden.Updating)
        {
            foreach (string orphan in orphans)
                File.Delete(Path.Combine(CharacterizationPaths.UndoGoldens, orphan));

            Assert.Fail($"Deleted {orphans.Count} undo golden files of cases that are not run. Run the tests again without {Golden.UpdateVariable}.");
        }

        CollectionAssert.AreEquivalent(Array.Empty<string>(), orphans, "These undo golden files belong to no case. Delete them.");
    }
}

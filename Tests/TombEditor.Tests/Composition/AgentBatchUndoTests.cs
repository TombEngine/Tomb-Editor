using CommandRunner = TombEditor.Tests.Characterization.CommandRunner;
using Nickelony.Toolkit.Commands;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Tests.Composition;

/// <summary>
/// What a batch or a preview of an agent takes back: every listed action leaves the level as it was when the preview ends, or a batch refuses it
/// (<see cref="TombEditorAgentRules.CannotBeUndone"/>) and leaves the level as it was as well.
/// </summary>
[TestClass]
[DoNotParallelize]
public partial class AgentBatchUndoTests
{
    [TestMethod]
    public void EveryListedActionIsTakenBackByAPreview_OrIsRefusedByOne()
    {
        var problems = new List<string>();

        foreach ((string id, Characterization.Selection selection, Func<Workspace, FixtureHandles, string?> arguments) in Cases())
        {
            PreviewRun run = Preview(id, selection, arguments);
            bool isRefused = TombEditorAgentRules.CannotBeUndone.Contains(id);

            if (isRefused && run.Result.Outcome != CommandRunOutcome.Unavailable)
                problems.Add($"{id} cannot be undone, but the preview ended as {run.Result.Outcome}: {run.Result.Message}");
            else if (!isRefused && run.Result.Outcome != CommandRunOutcome.Completed)
                problems.Add($"{id} did not complete: {run.Result.Message}");

            if (run.Changes.Count > 0)
                problems.Add($"{id} left changes behind: {string.Join(" | ", run.Changes.Take(6))}");
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    // A run of every action: those of the groups, the commands of the history, which a batch refuses before it reads their arguments, and the view.
    private static IEnumerable<(string Id, Characterization.Selection Selection, Func<Workspace, FixtureHandles, string?> Arguments)> Cases()
    {
        var runs = TombEditorAgentRulesTests.Runs();

        foreach (string id in TombEditorAgentRulesTests.ReachableActions())
        {
            if (runs.TryGetValue(id, out var run))
                yield return (id, run.Selection, run.Arguments);
            else if (id == NavigationCommandIds.Focus)
                yield return (id, Characterization.Selection.InRoom, static (_, _) => "{\"room\": 0}");
            else
                yield return (id, Characterization.Selection.InRoom, static (_, _) => null);
        }
    }

    // Runs one command in a preview, as the bridge does for an agent, and tells how the level differs after it.
    private static PreviewRun Preview(string id, Characterization.Selection selection, Func<Workspace, FixtureHandles, string?> arguments)
    {
        using var strict = new DialogServiceScope(strict: true);
        using IDisposable catalog = DoorLuaCatalog.Use(DoorLuaCatalog.Speed);

        PreviewRun? run = null;

        var commandCase = new CommandCase("SwitchTool3", string.Empty, selection, Action: (workspace, handles) =>
        {
            CommandRunRequest request = GroupHostRig.CreateRequest(id, arguments(workspace, handles));
            Level level = workspace.Level;

            // The undo builds the geometry of the rooms again, which the setup of a run may have left out of date.
            foreach (Room room in level.ExistingRooms)
                room.BuildGeometry();

            string before = Dump(id, level);

            using var rig = GroupHostRig.Create(workspace);

            CommandBatchResult result = rig.Host
                .CreateRunner(static _ => AgentRunOrigin.BeginAgentRun(), static _ => AgentRunOrigin.BeginAgentRun())
                .RunBatchAsync(new CommandBatchRequest([request]) { Preview = true })
                .GetAwaiter()
                .GetResult();

            Assert.AreSame(level, workspace.Level, id + " replaced the level.");

            run = new PreviewRun(result, LineDiff.Compare(before, Dump(id, level)));
        });

        Exception? failure = CommandRunner.Run(commandCase, static execution => execution.Exception);

        Assert.IsNull(failure, id + ": " + failure);

        return run ?? throw new InvalidOperationException(id + " did not run.");
    }

    // The undo of a move to another room puts the object back at the end of the list of its old room, as it always did, so its places in the lists are left out.
    private static string Dump(string id, Level level)
    {
        string dump = LevelTextDump.Create(level, LevelDumpOptions.WithoutUiState);

        return id == ObjectsCommandIds.MoveToRoom ? string.Join('\n', ObjectPlace().Replace(dump, "$1").Split('\n').Order(StringComparer.Ordinal)) : dump;
    }

    [GeneratedRegex(@"(obj#|obj\[)\d+")]
    private static partial Regex ObjectPlace();

    private sealed record PreviewRun(CommandBatchResult Result, IReadOnlyList<string> Changes);
}

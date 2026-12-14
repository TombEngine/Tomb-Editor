using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Undo;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The list of the commands of Tomb Editor that an agent can reach (<see cref="TombEditorAgentRules"/>): pinned by a golden with the kinds and the shapes of the arguments and answers,
/// every id a core of the real host, every Action run with strict dialogs, and no Interactive command, undo or selection command on it. The list is data; no bridge consumes it yet.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorAgentRulesTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", "Composition", "Goldens");

    // The cores that stay off the list on purpose, each with the reason (see the remarks of TombEditorAgentRules).
    private static readonly Dictionary<string, string> s_withheld = new(StringComparer.Ordinal)
    {
        [TombEditorUndoContributor.UndoId] = "an agent would take back the work of the user",
        [TombEditorUndoContributor.RedoId] = "an agent that redid would change what the user can redo",
        [RoomCommandIds.SelectConnected] = "it changes the selection of the user only",
        [RoomCommandIds.SelectWhere] = "it changes the selection of the user only",
        [RoomCommandIds.SelectByTags] = "it changes the selection of the user only",
        [RoomCommandIds.SelectPrevious] = "it changes the selection of the user only",
        [RoomCommandIds.SwitchFlip] = "it selects the flip room and changes no level data"
    };

    [TestMethod]
    public void TheListOfTheCommandsOfAnAgentIsPinned_WithTheKindsAndTheShapesOfTheirArgumentsAndAnswers()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);
            var text = new StringBuilder();

            foreach (string id in TombEditorAgentRules.CommandIds)
            {
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id + " is a command of the catalog.");

                _ = text.Append("id: ").AppendLine(id)
                    .Append("kind: ").AppendLine(descriptor.Kind.ToString())
                    .Append("arguments: ").AppendLine(descriptor.ParameterSchema.ToString())
                    .Append("answer: ").AppendLine(descriptor.ResultSchema?.ToString() ?? "(none)")
                    .AppendLine();
            }

            Golden.Verify(s_goldenFolder, "AgentCommands", text.ToString());
        });
    }

    [TestMethod]
    public void TheBridgeNameIsTombEditor_AndTheRuleHoldsTheListAndNothingElse()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);
            AgentAllowRule rule = TombEditorAgentRules.Create();

            Assert.AreEqual("tombeditor", TombEditorAgentRules.BridgeName);
            Assert.AreEqual(TombEditorAgentRules.CommandIds.Count, TombEditorAgentRules.CommandIds.Distinct(StringComparer.Ordinal).Count(), "No id is on the list twice.");
            Assert.AreEqual(TombEditorAgentRules.CommandIds.Count, rule.CommandIds.Count);

            foreach (CommandDescriptor descriptor in rig.Host.Catalog.Descriptors)
                Assert.AreEqual(TombEditorAgentRules.CommandIds.Contains(descriptor.Id), rule.Allows(descriptor), descriptor.Id);
        });
    }

    [TestMethod]
    public void EveryIdOnTheListIsRegisteredInTheRealHost_AsAnActionOrAQuery()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            foreach (string id in TombEditorAgentRules.CommandIds)
            {
                Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id + " is registered once.");
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
                Assert.IsTrue(descriptor.Kind is CommandKind.Action or CommandKind.Query, id + " is an Action or a Query, not " + descriptor.Kind + ".");
            }
        });
    }

    [TestMethod]
    public void NoInteractiveCommandAndNoWithheldCoreIsOnTheList()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            foreach (CommandDescriptor descriptor in rig.Host.Catalog.Descriptors.Where(static descriptor => descriptor.Kind == CommandKind.Interactive))
                Assert.IsFalse(TombEditorAgentRules.CommandIds.Contains(descriptor.Id), descriptor.Id + " is Interactive.");

            foreach ((string id, string reason) in s_withheld)
            {
                Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out _), id + " is a command of the catalog, so the list of the withheld ids is not stale.");
                Assert.IsFalse(TombEditorAgentRules.CommandIds.Contains(id), id + " is out of reach: " + reason + ".");
            }
        });
    }

    [TestMethod]
    public void EveryCoreOfTheGroupsIsOnTheListOrWithheldWithAReason()
    {
        StaUiThread.Run(() =>
        {
            using var editor = UndoTestSupport.CreateEditor();
            using var rig = GroupHostRig.Create(editor);

            string[] claimed = [.. rig.Services.GetServices<ICommandGroup>().SelectMany(static group => group.ClaimedIds)];
            string[] cores = [.. rig.Host.Catalog.Descriptors
                .Where(static descriptor => descriptor.Kind is CommandKind.Action or CommandKind.Query)
                .Select(static descriptor => descriptor.Id)
                .Where(id => !claimed.Contains(id))];

            foreach (string id in cores)
                Assert.IsTrue(TombEditorAgentRules.CommandIds.Contains(id) || s_withheld.ContainsKey(id), id + " is neither on the list nor withheld on purpose.");
        });
    }

    [TestMethod]
    public void EveryCoreOnTheListRunsWithStrictDialogs_AndShowsNothing()
    {
        Dictionary<string, (Selection Selection, Func<Editor, FixtureHandles, string?> Arguments)> runs = Runs();

        foreach (string id in TombEditorAgentRules.CommandIds)
        {
            Assert.IsTrue(runs.TryGetValue(id, out var run), id + " has no run in the tables of the groups.");

            StrictCoreRun result = ObjectsCommandTests.RunStrict(id, run.Arguments, run.Selection);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Result.Outcome, id + ": " + result.Result.Message);
            result.AssertShowedNothing(id);
        }
    }

    // One run of each core of the list that completes on the fixture, from the tables that the groups run their cores by.
    private static Dictionary<string, (Selection Selection, Func<Editor, FixtureHandles, string?> Arguments)> Runs()
    {
        var runs = new Dictionary<string, (Selection, Func<Editor, FixtureHandles, string?>)>(StringComparer.Ordinal);

        foreach (object[] row in RoomGroupTests.Cores)
        {
            string json = (string)row[1];
            Selection selection = (string)row[2] == "previous" ? CommandCases.Find("SelectPreviousRoom").Selection : Selection.InRoom;

            runs.TryAdd((string)row[0], (selection, (_, _) => json.Length == 0 ? null : json));
        }

        foreach (object[] row in SectorGroupTests.Cores)
        {
            string json = (string)row[1];

            runs.TryAdd((string)row[0], (Selection.InSectors, (_, _) => json));
        }

        foreach ((string id, CommandRunOutcome outcome, Func<Editor, FixtureHandles, string?> arguments) in ObjectsCommandTests.StrictCases())
        {
            if (outcome == CommandRunOutcome.Completed)
                runs.TryAdd(id, (Selection.InSectors, arguments));
        }

        runs.TryAdd(RoomCommandIds.List, (Selection.InRoom, (_, _) => null));
        runs.TryAdd(SectorCommandIds.Get, (Selection.InSectors, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}}"));
        runs.TryAdd(SectorCommandIds.Randomize, (Selection.InSectors, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 2, \"z0\": 2, \"x1\": 5, \"z1\": 4}, \"surface\": \"floor\", \"direction\": \"up\", \"seed\": 12345}"));
        runs.TryAdd(SectorCommandIds.AddPortal, (CommandCases.Find("AddPortal").Selection, (_, _) => "{\"room\": 0, \"area\": {\"x0\": 6, \"z0\": 4, \"x1\": 6, \"z1\": 5}}"));

        return runs;
    }
}

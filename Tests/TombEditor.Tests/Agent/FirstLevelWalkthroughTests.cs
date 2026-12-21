using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Undo;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.Lights;
using TombEditor.Settings;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Tests.Agent;

/// <summary>
/// The walkthrough of <c>docs/first-level-walkthrough.md</c>, which builds, textures, lights, checks, saves and compiles a level only through the commands of
/// an agent. One test runs its calls through the real command host as an agent and compares the answers and the undo steps with what the document says; the other,
/// which needs no WPF, checks every call against the list of the commands of an agent, their kinds and the shapes of their arguments and answers. The calls of the
/// play test go to the projects server of TombIDE, which the tests of TombIDE check.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FirstLevelWalkthroughTests
{
    // The placeholders of the document: the files of the machine that a run gives.
    private const string LevelFolder = "level folder";
    private const string GameFolder = "game folder";
    private const string WadFile = "wad file";
    private const string TextureFile = "texture file";

    // The server of TombIDE that the play test talks to; the document names it on those calls.
    private const string ProjectsServer = "projects";

    // The actions of the document that make no undo step, as the document says: the bake of the lighting is not in the history, and a save or a compile writes files and
    // leaves the level as it was. A new level starts a new history.
    private static readonly HashSet<string> s_noUndoStep = new(StringComparer.Ordinal)
    {
        LightsCommandIds.Relight,
        LevelFileCommandIds.Save,
        LevelBuildCommandIds.Compile
    };

    private static string Document
        => Path.Combine(RepositoryLocator.FindRoot(), "docs", "first-level-walkthrough.md");

    [TestMethod]
    public void EveryCallIsACommandOfAnAgent_OfTheKindOfItsTool_WithArgumentsAndAnswersOfItsShape_AndTheCallsThatAutoAsksAboutAreMarked()
    {
        AgentWalkthrough walkthrough = AgentWalkthrough.Read(Document);
        var schemas = AgentCommandSchemas.Read(Path.Combine(RepositoryLocator.FindRoot(), "Tests", "TombEditor.Tests", "Composition", "Goldens", "AgentCommands.txt"));
        string[] placeholders = [LevelFolder, GameFolder, WadFile, TextureFile];
        IReadOnlyList<WalkthroughCall> calls = walkthrough.CallsOf(null);

        Assert.IsTrue(calls.Count > 0, "The document has calls.");
        Assert.IsTrue(walkthrough.Calls.All(static call => call.Server is null or ProjectsServer), "The document talks to Tomb Editor and to the projects server of TombIDE, and to no other server.");

        foreach (WalkthroughCall call in calls)
        {
            Assert.IsTrue(TombEditorAgentRules.CommandIds.Contains(call.Id), call.Where + " is a command that an agent reaches without Full control.");
            Assert.AreEqual(TombEditorAgentRules.OffByDefault.Contains(call.Id), call.Asks, call.Where + " is marked as asking exactly when Auto mode asks about it.");
            Assert.IsTrue(schemas.TryGet(call.Id, out AgentCommandShape? shape), call.Where + " has its shapes in the golden of the agent commands.");
            Assert.AreEqual(shape.IsQuery, call.IsQuery, call.Where + " reads state through query_command and changes it through run_command, as the server tells an agent to.");

            foreach (string placeholder in AgentWalkthrough.PlaceholdersOf(call.Text))
                CollectionAssert.Contains(placeholders, placeholder, call.Where + " uses a placeholder that the run gives.");

            using (var arguments = JsonDocument.Parse(call.ReadArguments(placeholders.ToDictionary(name => name, name => "<" + name + ">")) ?? "{}"))
            {
                IReadOnlyList<string> problems = JsonSchemaCheck.FindProblems(shape.Arguments, arguments.RootElement, partial: false);

                Assert.AreEqual(0, problems.Count, call.Where + ": " + string.Join(" ", problems));
            }

            if (call.AnswerText is null)
                continue;

            Assert.IsNotNull(shape.Answer, call.Where + " answers something.");

            using var answer = JsonDocument.Parse(call.AnswerText);
            IReadOnlyList<string> answerProblems = JsonSchemaCheck.FindProblems(shape.Answer.Value, answer.RootElement, partial: true);

            Assert.AreEqual(0, answerProblems.Count, $"The answer of {call.Where} (line {call.AnswerLine}): " + string.Join(" ", answerProblems));
        }
    }

    // Needs WPF and Windows: the editor, its command host and the compiler of the level.
    [TestMethod]
    public void TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAndLeavesTheUndoStepsAsTheDocumentShows()
    {
        IReadOnlyList<WalkthroughCall> calls = AgentWalkthrough.Read(Document).CallsOf(null);
        string root = RepositoryLocator.FindRoot();
        string folder = Path.Combine(Path.GetTempPath(), "te-walkthrough-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(folder, "Game");

        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [LevelFolder] = folder,
            [GameFolder] = game,
            [WadFile] = Path.Combine(root, "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2"),
            [TextureFile] = Path.Combine(root, "TombEditor", "Resources", "assets", "Textures", "default.png")
        };

        // The compile writes into the Data folder of the game, which must exist, as in a game folder of the user.
        _ = Directory.CreateDirectory(Path.Combine(game, "Data"));
        CatalogSetup.EnsureLoaded();

        try
        {
            StaUiThread.Run(() =>
            {
                // The history keeps every step of the walkthrough, so each edit shows as a step of its own.
                using var editor = UndoTestSupport.CreateEditor(TestSettings.With(GeneralSettings.UndoDepth, 100));
                using var rig = GroupHostRig.Create(editor);

                // The gate of the runner marks its runs as the agent bridge does, so the steps are steps of an agent.
                CommandRunner runner = rig.Host.CreateRunner(static _ => AgentRunOrigin.BeginAgentRun());

                foreach (WalkthroughCall call in calls)
                {
                    Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(call.Id, out CommandDescriptor? descriptor), call.Where + " is registered.");
                    Assert.AreEqual(call.IsQuery, descriptor.Kind == CommandKind.Query, call.Where + " goes to the tool of its kind.");

                    int stepsBefore = editor.UndoManager.Bridge.History.UndoDescriptions.Count;
                    CommandRunResult result = runner.RunAsync(GroupHostRig.CreateRequest(call.Id, call.ReadArguments(values))).GetAwaiter().GetResult();

                    Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, call.Where + ": " + result.Message);
                    CheckUndoSteps(call, descriptor, editor.UndoManager.Bridge.History, stepsBefore);

                    if (call.AnswerText is null)
                        continue;

                    Assert.IsNotNull(result.Value, call.Where + " answers something.");

                    using var expected = JsonDocument.Parse(call.AnswerText);
                    string? mismatch = JsonSubset.FindMismatch(expected.RootElement, result.Value.Value);

                    Assert.IsNull(mismatch, $"{call.Where} does not answer as the document shows (line {call.AnswerLine}): {mismatch}");
                }
            });

            Assert.IsTrue(File.Exists(Path.Combine(folder, "FirstLevel.prj2")), "The level was saved.");
            Assert.IsTrue(new FileInfo(Path.Combine(game, "Data", "FirstLevel.ten")).Length > 0, "The level was compiled into the game.");
        }
        finally
        {
            DeleteFolder(folder);
        }
    }

    // What the document says of the undo: a query changes nothing, every other edit is one step of the agent named after its command, and the actions that it names make none.
    private static void CheckUndoSteps(WalkthroughCall call, CommandDescriptor descriptor, UndoHistory history, int stepsBefore)
    {
        if (call.Id == LevelFileCommandIds.New)
            return;

        if (call.IsQuery || s_noUndoStep.Contains(call.Id))
        {
            Assert.AreEqual(stepsBefore, history.UndoDescriptions.Count, call.Where + " made no undo step.");
            return;
        }

        Assert.AreEqual(stepsBefore + 1, history.UndoDescriptions.Count, call.Where + " is one undo step.");
        Assert.AreEqual(AgentRunOrigin.AgentAuthor, history.UndoAuthors[0], call.Where + " is a step of the agent.");
        StringAssert.EndsWith(history.UndoDescriptions[0], descriptor.Title ?? descriptor.Id, call.Where + " is named after its command.");
    }

    // The folder goes when the run is over. A file that the editor or the compiler still holds after a failure must not hide that failure, so a folder that cannot go
    // yet is left in the temporary folder.
    private static void DeleteFolder(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"The folder of the walkthrough was left at {folder}: {exception.Message}");
        }
    }
}

using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;

namespace TombEditor.Tests.Agent;

/// <summary>
/// The walkthrough of <c>docs/first-level-walkthrough.md</c>, which builds, textures, lights, checks, saves and compiles a level only through the commands of
/// an agent. One test runs its calls through the real command host as an agent and compares the answers with the document; the other, which needs no WPF,
/// checks every call against the list of the commands of an agent and the shapes of their arguments and answers.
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

    private static string Document
        => Path.Combine(RepositoryLocator.FindRoot(), "docs", "first-level-walkthrough.md");

    [TestMethod]
    public void EveryCallIsACommandOfAnAgent_WithArgumentsAndAnswersOfItsShape_AndTheCallsThatAutoAsksAboutAreMarked()
    {
        AgentWalkthrough walkthrough = AgentWalkthrough.Read(Document);
        var schemas = AgentCommandSchemas.Read(Path.Combine(RepositoryLocator.FindRoot(), "Tests", "TombEditor.Tests", "Composition", "Goldens", "AgentCommands.txt"));
        string[] placeholders = [LevelFolder, GameFolder, WadFile, TextureFile];

        Assert.IsTrue(walkthrough.Calls.Count > 0, "The document has calls.");

        foreach (WalkthroughCall call in walkthrough.Calls)
        {
            Assert.IsTrue(TombEditorAgentRules.CommandIds.Contains(call.Id), call.Where + " is a command that an agent reaches without Full control.");
            Assert.AreEqual(TombEditorAgentRules.OffByDefault.Contains(call.Id), call.Asks, call.Where + " is marked as asking exactly when Auto mode asks about it.");
            Assert.IsTrue(schemas.TryGet(call.Id, out JsonElement argumentSchema, out JsonElement? answerSchema), call.Where + " has its shapes in the golden of the agent commands.");

            foreach (string placeholder in AgentWalkthrough.PlaceholdersOf(call.Text))
                CollectionAssert.Contains(placeholders, placeholder, call.Where + " uses a placeholder that the run gives.");

            using (var arguments = JsonDocument.Parse(call.ReadArguments(placeholders.ToDictionary(name => name, name => "<" + name + ">")) ?? "{}"))
            {
                IReadOnlyList<string> problems = JsonSchemaCheck.FindProblems(argumentSchema, arguments.RootElement, partial: false);

                Assert.AreEqual(0, problems.Count, call.Where + ": " + string.Join(" ", problems));
            }

            if (call.AnswerText is null)
                continue;

            Assert.IsNotNull(answerSchema, call.Where + " answers something.");

            using var answer = JsonDocument.Parse(call.AnswerText);
            IReadOnlyList<string> answerProblems = JsonSchemaCheck.FindProblems(answerSchema.Value, answer.RootElement, partial: true);

            Assert.AreEqual(0, answerProblems.Count, $"The answer of {call.Where} (line {call.AnswerLine}): " + string.Join(" ", answerProblems));
        }
    }

    // Needs WPF and Windows: the editor, its command host and the compiler of the level.
    [TestMethod]
    public void TheWalkthroughBuildsChecksAndCompilesTheLevel_AndEveryCallAnswersAsTheDocumentShows()
    {
        AgentWalkthrough walkthrough = AgentWalkthrough.Read(Document);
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
                using var editor = UndoTestSupport.CreateEditor();
                using var rig = GroupHostRig.Create(editor);
                var runner = rig.Host.CreateRunner();

                foreach (WalkthroughCall call in walkthrough.Calls)
                {
                    CommandRunResult result = runner.RunAsync(GroupHostRig.CreateRequest(call.Id, call.ReadArguments(values))).GetAwaiter().GetResult();

                    Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, call.Where + ": " + result.Message);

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
            Directory.Delete(folder, recursive: true);
        }
    }
}

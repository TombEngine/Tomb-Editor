using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.Json;
using TestSupport;
using TombEditor.Agent;
using TombEditor.Commands;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelSetup;
using TombEditor.Sessions;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Agent;

/// <summary>
/// What the question for a call of an agent says about the files outside the level: the full path of the program that <c>level.play</c> starts and of the file that a compile writes, and the
/// edits of the level settings that change either, about which Auto asks.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombEditorAgentCallEffectsTests
{
    private static readonly string s_folder = Path.Combine(Path.GetTempPath(), "te-effects");

    [TestMethod]
    public void TheQuestionsOfPlayAndCompileNameTheFullPathOfTheProgramAndOfTheFile()
    {
        WithWorkspace((workspace, effects) =>
        {
            string program = Path.Combine(s_folder, "Tomb4.exe");
            string file = Path.Combine(s_folder, "data", "cave.tr4");

            AgentCallEffect? play = Describe(effects, LevelBuildCommandIds.Play);
            AgentCallEffect? compile = Describe(effects, LevelBuildCommandIds.Compile);

            StringAssert.Contains(play?.Text, program);
            StringAssert.Contains(play?.Text, file);
            StringAssert.Contains(compile?.Text, file);
            Assert.IsNull(Describe(effects, RoomCommandIds.Rename), "Every other command is named by its arguments.");

            workspace.Level.Settings.GameExecutableFilePath = "C:\\a.exe\nIt starts nothing.";

            Assert.AreEqual(2, Describe(effects, LevelBuildCommandIds.Play)?.Text?.Split(Environment.NewLine).Length, "A path cannot add a line to the question.");
        });
    }

    [TestMethod]
    [DataRow("{\"gameExecutableFilePath\": \"$(GameDirectory)/other.exe\"}", "other.exe")]
    [DataRow("{\"GAMEEXECUTABLEFILEPATH\": \"$(GameDirectory)/other.exe\"}", "other.exe")]
    [DataRow("{\"gameLevelFilePath\": \"$(GameDirectory)/data/title.tr4\"}", "title.tr4")]
    [DataRow("{\"gameDirectory\": \"$(EditorDirectory)/Elsewhere\"}", "Elsewhere")]
    [DataRow("{\"engine\": \"tR2\"}", "cave.tr2")]
    [DataRow("{\"fastMode\": true, \"gameExecutableFilePath\": \"$(GameDirectory)/other.exe\"}", "other.exe")]
    public void AutoAsksAboutAnEditThatChangesAGamePath_AndTheQuestionNamesTheNewPath(string arguments, string newName)
    {
        WithWorkspace((workspace, effects) =>
        {
            AgentCallEffect? effect = Describe(effects, LevelSetupCommandIds.Edit, arguments);

            Assert.IsTrue(effect?.AsksInAuto);
            StringAssert.Contains(effect.Text, newName);

            // The edit does what the question said.
            using var rig = GroupHostRig.Create(workspace);
            CommandRunResult result = rig.Run(LevelSetupCommandIds.Edit, arguments);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);

            LevelSettings settings = workspace.Level.Settings;

            foreach (string path in new[] { settings.GameDirectory, settings.GameLevelFilePath, settings.GameExecutableFilePath }.Select(path => settings.MakeAbsolute(path)).Where(path => path.Contains(newName)))
                StringAssert.Contains(effect.Text, path);
        });
    }

    [TestMethod]
    [DataRow("{}")]
    [DataRow("{\"fastMode\": true}")]
    [DataRow("{\"gameExecutableFilePath\": \"$(GameDirectory)/Tomb4.exe\", \"gameLevelFilePath\": \"$(GameDirectory)/data/cave.tr4\"}")]
    public void AutoDoesNotAskAboutAnEditThatLeavesTheGamePathsAsTheyAre(string arguments)
        => WithWorkspace((_, effects) => Assert.AreEqual(new AgentCallEffect(null), Describe(effects, LevelSetupCommandIds.Edit, arguments)));

    [TestMethod]
    public void AutoAsksAboutAnEditWhoseGamePathsCannotBeRead()
        => WithWorkspace((_, effects) => Assert.IsTrue(Describe(effects, LevelSetupCommandIds.Edit, "{\"gameDirectory\": 5}")?.AsksInAuto));

    private static AgentCallEffect? Describe(TombEditorAgentCallEffects effects, string id, string? arguments = null)
    {
        using JsonDocument? document = arguments is null ? null : JsonDocument.Parse(arguments);

        return effects.Describe(CommandDescriptor.CreateWithoutResult(id, CommandKind.Action, static (_, _) => Task.CompletedTask), document?.RootElement);
    }

    // A TR4 level whose game folder is a full path; nothing in it exists.
    private static void WithWorkspace(Action<Workspace, TombEditorAgentCallEffects> test)
    {
        StaUiThread.Run(() =>
        {
            using Workspace workspace = Workspace.Create();
        var sessions = workspace.Get<ILevelSessionHost>();
            LevelSettings settings = workspace.Level.Settings;

            settings.GameVersion = TRVersion.Game.TR4;
            settings.GameDirectory = s_folder;
            settings.GameLevelFilePath = "$(GameDirectory)/data/cave.tr4";
            settings.GameExecutableFilePath = "$(GameDirectory)/Tomb4.exe";

            test(workspace, new TombEditorAgentCallEffects(sessions, new LocalizationService(AppLocalization.CreateEnglish())));
        });
    }
}

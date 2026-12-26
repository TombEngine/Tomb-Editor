using System.IO;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.LevelBuild;

/// <summary>Build level and Build level and play of the menu: what each refuses and tells, what it writes, and what it leaves in the settings of the level.</summary>
/// <remarks>The goldens are the files of <c>Commands/LevelBuild/Goldens</c>.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class LevelBuildActionsTests
{
    [TestMethod]
    public void Build()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelBuild");

            log.Write("a level with a missing wad", [], static s =>
            {
                Prepare(s);
                s.Settings.Wads.Add(new ReferencedWad(s.Settings, s.PathOf("gone.wad2")));
            }, static s => Run(s, "BuildLevel"));
            log.Write("into a folder that is gone", [], static s =>
            {
                Prepare(s);
                s.Settings.GameLevelFilePath = s.PathOf("gone/level.ten");
            }, static s => Run(s, "BuildLevel"));
            log.Write("a level", [], Prepare, static s => Run(s, "BuildLevel"));
            log.Write("a level whose sounds are found", [], static s =>
            {
                Prepare(s);
                s.Settings.SelectedSounds.Clear();
                s.Settings.AutoAssignSoundsIfNoSelection = true;
            }, static s => Run(s, "BuildLevel"));
            log.Write("over a file that something holds", [], static s =>
            {
                Prepare(s);
                s.CreateText("level.ten");
                s.Hold("level.ten");
            }, static s => Run(s, "BuildLevel"));
            log.Verify();
        });

    [TestMethod]
    public void BuildAndPlay()
        => StaUiThread.Run(() =>
        {
            var log = new FileActionLog("Commands/LevelBuild");

            foreach (string command in new[] { "BuildAndPlay", "BuildAndPlayPreview" })
            {
                log.Write($"{command} without Lara", [], static s =>
                {
                    Prepare(s);
                    s.Settings.FastMode = true;
                }, s => Run(s, command));
                log.Write($"{command} of a level that is refused", [], static s =>
                {
                    PrepareWithLara(s);
                    s.Settings.FastMode = true;
                    s.Settings.GameLevelFilePath = s.PathOf("gone/level.ten");
                }, s => Run(s, command));
                log.Write($"{command} without the game", [], PrepareWithLara, s => Run(s, command));
            }

            log.Verify();
        });

    // A level that a build can compile and that needs nothing to be filled in.
    private static void Prepare(FileActionScenario s)
    {
        string wad = Path.Combine(Golden.RepositoryRoot, "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2");

        CatalogSetup.EnsureLoaded();
        s.Settings.Wads.Add(new ReferencedWad(s.Settings, wad));
        s.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(s.Settings, s.CreateSounds("sounds.xml")));
        s.Settings.SelectedSounds.Add(300);
        s.Settings.GameDirectory = s.Folder;
        s.Settings.GameExecutableFilePath = s.PathOf("game.exe");
        s.Settings.GameLevelFilePath = s.PathOf("level.ten");
    }

    private static void PrepareWithLara(FileActionScenario s)
    {
        Prepare(s);
        InMemoryWad.AddLara(s.Settings);
        s.Editor.Level.Rooms[0].AddObject(s.Editor.Level, new MoveableInstance { WadObjectId = TombLib.Wad.WadMoveableId.Lara, Position = new(5120.0f, 0.0f, 5120.0f) });
    }

    private static object? Run(FileActionScenario s, string command)
    {
        CommandHandler.GetCommand(command).Execute(new CommandArgs(UndoTestSupport.Owner, s.Editor.Service<LevelSession>()));
        return $"fast mode {s.Settings.FastMode}, sounds {s.Settings.SelectedSounds.Count > 0}";
    }
}

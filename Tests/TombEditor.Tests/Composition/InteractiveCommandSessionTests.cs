using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Navigation;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The command table is built once for the program, and the classes that hold the bodies of its commands belong to a level session: the open session gives each class that the table names, and a command
/// works on the level that is open when it runs.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class InteractiveCommandSessionTests
{
    [TestMethod]
    public void TheOpenSessionGivesEveryClassThatTheTableNames()
    {
        Type[] named = [.. ClassesThatTheTableNames().Order(StringComparer.Ordinal).Select(static name => typeof(CommandHandler).Assembly.GetTypes().Single(type => type.Name == name))];

        Assert.IsTrue(named.Contains(typeof(RoomInteractiveCommands)), "A family is read.");
        Assert.IsTrue(named.Contains(typeof(ClipboardInteractiveCommands)) && named.Contains(typeof(ObjectDeletionCommands)), "The classes of single entries are read.");

        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(TestSettings.Create())
            .AddSingleton<ILocalizationService>(new LocalizationService())
            .AddLocatedDialogServices().AddTombEditorState()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var workspace = new Workspace(provider, Level.CreateSimpleLevel());
        var sessions = workspace.Get<ILevelSessionHost>();
        IServiceProvider services = sessions.Current!.Services;

        foreach (Type type in named)
            Assert.IsNotNull(services.GetService(type), type.Name + ": registered as a service of the level session.");
    }

    [TestMethod]
    public void ACommandWorksOnTheLevelThatIsOpenWhenItRuns()
    {
        using Workspace workspace = Workspace.Create();
        CommandObj move = CommandHandler.GetCommand("MoveRoomRight");
        Room first = workspace.Room;

        move.Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

        VectorInt3 firstMoved = first.Position;
        Room second = OpenLevel(workspace);
        VectorInt3 start = second.Position;

        move.Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

        Assert.AreEqual(start + new VectorInt3(1, 0, 0), second.Position);
        Assert.AreEqual(firstMoved, first.Position, "The first level is left alone.");

        workspace.Undo.Undo();

        Assert.AreEqual(start, second.Position);
    }

    // The names in the source: a table is not asked, as it knows the class of a body only when the body runs.
    private static IEnumerable<string> ClassesThatTheTableNames()
        => Directory.EnumerateFiles(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Commands"), "*InteractiveCommands.cs", SearchOption.AllDirectories)
            .Select(File.ReadAllText)
            .SelectMany(static text => Regex.Matches(text, @"commands\.For<(?<name>\w+)>\(\)|\((?<name>\w+) \w+, CommandArgs \w+\) =>"))
            .Select(static match => match.Groups["name"].Value)
            .Distinct();

    private static Room OpenLevel(Workspace workspace)
    {
        Level level = Level.CreateSimpleLevel();
        var room = new Room(level, 10, 8, Vector3.One) { Position = new VectorInt3(43, 0, 44) };

        level.Rooms[0] = room;
        workspace.Open(level);
        workspace.Get<RoomNavigation>().SelectRoom(room);

        return room;
    }
}

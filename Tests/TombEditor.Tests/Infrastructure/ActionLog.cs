using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using TestSupport;
using TombEditor.Modes;
using TombEditor.Tests.RoomStructureUndo;
using TombLib.LevelData;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The golden of a test that runs actions, each on a level of its own (<see cref="RoomStructureScenario"/>), and writes down what each one did (<see cref="ActionTrace"/>).
/// </summary>
/// <param name="folder">The folder of the tests; its goldens are in the folder <c>Goldens</c> there.</param>
/// <param name="name">The name of the golden, which is the name of the test.</param>
internal sealed class ActionLog(string folder, [CallerMemberName] string name = "")
{
    private readonly StringBuilder _text = new();

    /// <summary>Runs an action that returns nothing.</summary>
    /// <param name="title">What the action does.</param>
    /// <param name="prepare">What is done to the level and the editor before.</param>
    /// <param name="action">The action.</param>
    /// <param name="game">The game version of the level.</param>
    public void Write(string title, Action<RoomStructureScenario> prepare, Action<RoomStructureScenario> action, TRVersion.Game game = TRVersion.Game.TRNG)
        => Write(title, prepare, s =>
        {
            action(s);
            return null;
        }, game);

    /// <inheritdoc cref="Write(string, Action{RoomStructureScenario}, Action{RoomStructureScenario}, TRVersion.Game)"/>
    /// <param name="action">The action; what it returns is written too, unless it is <see langword="null"/>.</param>
    public void Write(string title, Action<RoomStructureScenario> prepare, Func<RoomStructureScenario, object?> action, TRVersion.Game game = TRVersion.Game.TRNG)
    {
        using var scenario = new RoomStructureScenario(game);
        Workspace workspace = scenario.Workspace;

        prepare(scenario);

        foreach (Room room in scenario.Level.ExistingRooms)
            room.Rebuild(!workspace.Modes.ShouldRelight());

        _text.Append("== ").AppendLine(title);
        _text.Append(ActionTrace.Of(workspace, () => action(scenario)));
    }

    /// <summary>Compares what was written with the golden.</summary>
    public void Verify()
        => Golden.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "TombEditor.Tests", folder, "Goldens"), name, _text.ToString());
}

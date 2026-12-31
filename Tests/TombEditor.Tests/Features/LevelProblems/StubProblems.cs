using CommunityToolkit.Mvvm.Messaging;
using TombEditor.LevelProblems;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Tests.Features.LevelProblems;

/// <summary>A list of level problems whose findings the test gives. It has two checks, "many" and "few".</summary>
internal sealed class StubProblems(Workspace workspace, IReadOnlyList<LevelFinding>? findings) : ILevelProblemList, ICurrent<ILevelProblemList>
{
    public IReadOnlyList<LevelCheckEntry> Checks { get; } = [Entry("many"), Entry("few")];

    public IReadOnlyList<LevelFinding>? Findings { get; set; } = findings;

    public bool IsOutdated { get; set; }

    public LevelCheckState? Running { get; set; }

    public LevelCheckEnd? LastEnd { get; set; }

    /// <summary>Gets how often a stop was asked for.</summary>
    public int Stops { get; private set; }

    public ILevelProblemList Value => this;

    /// <summary>Makes a problem of the whole level.</summary>
    public static LevelFinding Finding(string check, LevelFindingSeverity severity)
        => new(check, severity, null, null, "Something is wrong.", "Do it again.");

    /// <summary>Makes a warning with an id, by which it can be ignored.</summary>
    public static LevelFinding WithId(string check, string id, Room? room = null)
        => Finding(check, LevelFindingSeverity.Warning) with { Room = room, Message = new FindingFormat(id, "Something is wrong with " + id + ".") };

    /// <summary>Makes a warning of a room that has several places.</summary>
    public static LevelFinding AtPlaces(string check, Room room, params (int X, int Z)[] sectors)
        => Finding(check, LevelFindingSeverity.Warning) with
        {
            Room = room,
            Sector = new VectorInt2(sectors[0].X, sectors[0].Z),
            Places = [.. sectors.Select(static sector => new LevelFindingPlace(new VectorInt2(sector.X, sector.Z), "part of " + sector.X))]
        };

    public Task<LevelCheckEnd> CheckAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(LevelCheckEnd.Done);

    public void Stop()
        => Stops++;

    // The level keeps what is ignored, so the list of the editor has it as well.
    public IgnoredFinding? FindIgnored(LevelFinding finding)
        => workspace.Get<ILevelProblemList>().FindIgnored(finding);

    public void SetIgnored(IgnoredFindingsState state)
        => workspace.Get<ILevelProblemList>().SetIgnored(state);

    public void Announce()
        => workspace.Get<IMessenger>().Send(new LevelProblemsChangedMessage());

    private static LevelCheckEntry Entry(string id)
        => new(id, "Name of " + id, "Looks for " + id);
}

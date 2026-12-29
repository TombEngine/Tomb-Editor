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
    public IReadOnlyList<ILevelCheck> Checks { get; } = [new StubCheck("many"), new StubCheck("few")];

    public IReadOnlyList<LevelFinding>? Findings { get; set; } = findings;

    public bool IsOutdated { get; set; }

    public ILevelProblemList Value => this;

    /// <summary>Makes a problem of the whole level.</summary>
    public static LevelFinding Finding(string check, LevelFindingSeverity severity)
        => new(check, severity, null, null, "Something is wrong.", "Do it again.");

    /// <summary>Makes a warning of a room that has several places.</summary>
    public static LevelFinding AtPlaces(string check, Room room, params (int X, int Z)[] sectors)
        => Finding(check, LevelFindingSeverity.Warning) with
        {
            Room = room,
            Sector = new VectorInt2(sectors[0].X, sectors[0].Z),
            Places = [.. sectors.Select(static sector => new LevelFindingPlace(new VectorInt2(sector.X, sector.Z), "part of " + sector.X))]
        };

    public void Check(Action<ILevelCheck>? starting = null, CancellationToken cancellation = default)
    { }

    public void Announce()
        => workspace.Get<IMessenger>().Send(new LevelProblemsChangedMessage());

    private sealed class StubCheck(string id) : ILevelCheck
    {
        public string Id => id;

        public FindingText Name => "Name of " + id;

        public FindingText Description => "Looks for " + id;

        public IEnumerable<LevelFinding> Run(Level level)
            => [];
    }
}

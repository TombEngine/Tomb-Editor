using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Pathfinding;
using TombEditor.Sessions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.Wad;
using TombLib.Workbench.Threading;
using EnemyMovement = TombEditor.Extensions.EnemyMovement;
using EnemyReachOutcome = TombEditor.Extensions.EnemyReachOutcome;
using EnemySearch = TombEditor.Extensions.EnemySearch;
using Search = TombLib.LevelData.Compilers.Pathfinding.Preview.EnemyReach;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the pathfinding boxes to the extensions, and searches the ways of enemies over them. The boxes are made in the background, and a search reads the level on the UI thread.
/// </summary>
/// <param name="sessions">Gives the current session.</param>
/// <param name="boxes">Makes the boxes of the open level.</param>
/// <param name="openLevel">Knows the revision of the open level.</param>
/// <param name="ids">Knows the rooms and the objects.</param>
/// <param name="describe">Gets the words for a reason to refuse a search, in the language of the user.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class EnemyWays(ILevelSessionHost sessions, ICurrent<PathfindingBoxes> boxes, IOpenLevel openLevel, LevelIds ids, Func<string, string> describe, IUiDispatcher? dispatcher = null) : IEnemyWays
{
    private const string NoLevel = "NoLevel";

    private readonly EnemyBoxReader _reader = new(ids);

    // Finds something for an enemy at a place, or says why that is not possible.
    private delegate (T? Found, string? Problem) Find<T>(Level level, PathfindingPreview preview, EnemyLimits limits, EnemyPlace start);

    /// <inheritdoc/>
    public async Task<EnemyBoxes?> ReadBoxesAsync(CancellationToken cancellationToken = default)
        => (await AskAsync<string>(static (_, _) => (string.Empty, null), cancellationToken).ConfigureAwait(false)).Boxes;

    /// <inheritdoc/>
    public Task<EnemyMovement?> ReadMovementAsync(ObjectId enemy, CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session && FindEnemy(session.Level, enemy) is { } moveable ? Read(session.Level, moveable) : null, cancellationToken);

    /// <inheritdoc/>
    public Task<EnemyMovement?> ReadMovementAsync(WadSlot enemy, CancellationToken cancellationToken = default)
        => dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session && CreateEnemy(enemy) is { } moveable ? Read(session.Level, moveable) : null, cancellationToken);

    /// <inheritdoc/>
    public async Task<EnemyWayOutcome> FindWayAsync(EnemySearch search, LevelPlace goal, CancellationToken cancellationToken = default)
    {
        (EnemyWay? way, EnemyBoxes? read, string? problem) = await SearchAsync(search, FindWay, cancellationToken).ConfigureAwait(false);

        return problem is null
            ? new EnemyWayOutcome(OutcomeKind.Done) { Way = way, Boxes = read }
            : new EnemyWayOutcome(OutcomeKind.Refused) { Refusal = GetRefusal(problem), Reason = describe(problem) };

        (EnemyWay?, string?) FindWay(Level level, PathfindingPreview preview, EnemyLimits limits, EnemyPlace start)
            => FindPlace(level, goal, search.IsFlipped) is { } end ? (EnemyWayValues.Read(Search.Find(preview, limits, search.IsFlipped, start, end)), null) : (null, "NoPlace");
    }

    /// <inheritdoc/>
    public async Task<EnemyReachOutcome> FindReachAsync(EnemySearch search, CancellationToken cancellationToken = default)
    {
        (EnemyReachArea? area, EnemyBoxes? read, string? problem) = await SearchAsync(search, FindArea, cancellationToken).ConfigureAwait(false);

        return problem is null
            ? new EnemyReachOutcome(OutcomeKind.Done) { Reach = EnemyWayValues.Read(area!, read!) }
            : new EnemyReachOutcome(OutcomeKind.Refused) { Refusal = GetRefusal(problem), Reason = describe(problem) };

        (EnemyReachArea?, string?) FindArea(Level level, PathfindingPreview preview, EnemyLimits limits, EnemyPlace start)
        {
            EnemyReachArea found = Search.FindAll(preview, limits, search.IsFlipped, start);

            return found.From.Box == PathfindingData.NoBox ? (null, "StartOutside") : (found, null);
        }
    }

    private Task<(T? Found, EnemyBoxes? Boxes, string? Problem)> SearchAsync<T>(EnemySearch search, Find<T> find, CancellationToken cancellationToken)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(search);

        return AskAsync<T>((level, preview) =>
        {
            MoveableInstance? enemy = search.Enemy is { } id ? FindEnemy(level, id) : search.Slot is { } slot ? CreateEnemy(slot) : null;

            if (enemy is null)
                return (null, "NoObject");

            EnemyLimits? limits = search.Movement is { } movement ? EnemyWayValues.ToLimits(movement) : enemy.GetEnemyMovement(level).Movement?.Limits;

            if (limits is null)
                return (null, "UnknownEnemy");

            if (!EnemyWayValues.IsPossible(limits, preview.GameVersion))
                return (null, "OtherMovement");

            if (preview.BoxLimitReached)
                return (null, "TooManyBoxes");

            EnemyPlace? start = search.Start is { } place ? FindPlace(level, place, search.IsFlipped) : FindPlace(enemy, limits, search.IsFlipped);

            return start is null ? (null, "NoPlace") : find(level, preview, limits, start);
        }, cancellationToken);
    }

    // Asks for the boxes until the level stays as it is while they are made. Then nothing comes between them and what is read from the level.
    private async Task<(T? Found, EnemyBoxes? Boxes, string? Problem)> AskAsync<T>(Func<Level, PathfindingPreview, (T? Found, string? Problem)> find, CancellationToken cancellationToken)
        where T : class
    {
        LevelSession? session = await dispatcher.RunOnUiThreadAsync(() => sessions.Current, cancellationToken).ConfigureAwait(false);

        while (true)
        {
            PathfindingBoxesAnswer? asked = await dispatcher.RunOnUiThreadAsync(() => session is not null && sessions.Current == session ? boxes.Value.Ask(cancellationToken) : null, cancellationToken)
                .ConfigureAwait(false);

            if (asked is null)
                return (null, null, NoLevel);

            PathfindingPreview preview;

            try
            {
                preview = await asked.Boxes.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The level was closed.
                continue;
            }

            ((T? Found, string? Problem) answer, Func<EnemyBoxes>? read) = await dispatcher.RunOnUiThreadAsync(() =>
            {
                if (sessions.Current != session || !boxes.Value.IsCurrent(asked))
                    return default;

                return (find(session!.Level, preview), _reader.Prepare(preview, openLevel.Revision));
            }, cancellationToken).ConfigureAwait(false);

            if (read is not null)
                return answer.Problem is null ? (answer.Found, await Task.Run(read, cancellationToken).ConfigureAwait(false), null) : (null, null, answer.Problem);
        }
    }

    private MoveableInstance? FindEnemy(Level level, ObjectId id)
        => level.ExistingRooms.SelectMany(static room => room.Objects).OfType<MoveableInstance>().FirstOrDefault(moveable => ids.GetId(moveable) == id);

    private static MoveableInstance? CreateEnemy(WadSlot slot)
        => slot.Kind is WadObjectKind.Moveable ? new MoveableInstance { WadObjectId = new WadMoveableId(slot.Number) } : null;

    private static EnemyMovement? Read(Level level, MoveableInstance enemy)
        => enemy.GetEnemyMovement(level).Movement is { Limits: { } limits } movement ? EnemyWayValues.Read(limits) with { Varies = movement.Varies } : null;

    private EnemyPlace? FindPlace(Level level, LevelPlace place, bool isFlipped)
    {
        if (level.ExistingRooms.FirstOrDefault(room => ids.GetId(room) == place.Room) is not { } room || place.X < 0 || place.Z < 0 || place.X >= room.NumXSectors || place.Z >= room.NumZSectors)
            return null;

        SectorPlace floor = new SectorPlace(PathfindingPreview.RoomIn(room, isFlipped), new VectorInt2(place.X, place.Z)).OnFloor(isFlipped);

        return new EnemyPlace(floor.Room, floor.Sector.X, floor.Sector.Y);
    }

    private static EnemyPlace FindPlace(MoveableInstance enemy, EnemyLimits limits, bool isFlipped)
    {
        SectorPlace start = EnemyStart.Of(PathfindingPreview.RoomIn(enemy.Room, isFlipped), enemy.Position, limits, isFlipped);

        return new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y);
    }

    private static RefusalKind GetRefusal(string problem)
        => problem == NoLevel ? RefusalKind.NothingOpen : RefusalKind.NotPossible;
}

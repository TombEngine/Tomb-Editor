using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.Workbench.Settings;

namespace TombEditor.Pathfinding;

/// <summary>
/// Makes the picture of where the selected enemy of one level session can get to. After an edit it waits until the user pauses and asks <see cref="PathfindingBoxes"/> for the boxes, which are built on a thread of the
/// pool. The search for the enemy and the shapes of the floor are made on the UI thread.
/// </summary>
/// <remarks>
/// A copy of 35 rooms of 20 by 20 sectors takes about 2 ms and its boxes 0.2 s, one of 250 such rooms 14 ms and 1.5 s. An edit during a build ends the build. The search and the shapes take 20 to 35 ms
/// for the 35 rooms, and 0.1 to 0.2 s for the 250 when the enemy gets to nearly every sector. While the switch is off, the service only follows the selection.
/// </remarks>
public sealed class EnemyReachService : IEnemyReachService, IDisposable
{
    /// <summary>How long nothing may have changed before the boxes are built again.</summary>
    internal static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(300);

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly LevelSession _session;
    private readonly ISelectionService _selection;
    private readonly IViewportService _viewport;
    private readonly PathfindingBoxes _boxes;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly bool _isStarted;

    private EnemyReachPicture _current = EnemyReachPicture.Off;
    private MoveableInstance? _enemy;
    private bool _isOn;
    private bool _isDisposed;

    // The boxes that were built last, and whether the level has changed since they were asked for.
    private PathfindingPreview? _preview;
    private bool _isStale;
    private CancellationTokenSource? _build;
    private IDisposable? _pause;

    /// <summary>Initializes a new instance of the <see cref="EnemyReachService"/> class.</summary>
    /// <param name="session">The level session, whose level is shown.</param>
    /// <param name="selection">The selection of the session.</param>
    /// <param name="viewport">Tells whether something is being dragged in the 3D view.</param>
    /// <param name="boxes">Makes the boxes of the level.</param>
    /// <param name="settings">The settings, with the switch.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, which counts the pause after an edit; without one, there is no pause.</param>
    public EnemyReachService(LevelSession session, ISelectionService selection, IViewportService viewport, PathfindingBoxes boxes, ISettings settings, IMessenger messenger,
        IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _selection = selection;
        _viewport = viewport;
        _boxes = boxes;
        _settings = settings;
        _messenger = messenger;
        _dispatcher = dispatcher;

        Listen();
        FollowSelection();
        FollowSwitch();

        // Whoever hears of a picture asks for the service, so nothing is announced before it is there.
        _isStarted = true;
    }

    /// <inheritdoc/>
    public EnemyReachPicture Current => Volatile.Read(ref _current);

    private bool IsFlipped => _selection.Room?.IsAlternate == true;

    // Whether the picture shows the selected enemy over the boxes that were built last.
    private bool IsUpToDate
        => _current is { State: EnemyReachState.Shown, IsOutdated: false } && _current.Enemy == _enemy && _current.IsFlipped == IsFlipped && _current.Preview == _preview;

    /// <summary>Ends the service with its session: a build that is still running is dropped.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
        StopWork();
    }

    private void Listen()
    {
        _messenger.RegisterInSession<EnemyReachService, SettingsAppliedMessage>(this, _session, static (service, _) => service.FollowSwitch());
        _messenger.RegisterInSession<EnemyReachService, ObjectSelectionChangedMessage>(this, _session, static (service, _) => service.OnObjectSelected());
        _messenger.RegisterInSession<EnemyReachService, RoomSelectionChangedMessage>(this, _session, static (service, _) => service.OnRoomSelected());

        // What the boxes are built from.
        _messenger.RegisterInSession<EnemyReachService, RoomGeometryChangedMessage>(this, _session, static (service, _) => service.OnLevelChanged());
        _messenger.RegisterInSession<EnemyReachService, RoomPositionChangedMessage>(this, _session, static (service, _) => service.OnLevelChanged());
        _messenger.RegisterInSession<EnemyReachService, RoomPropertiesChangedMessage>(this, _session, static (service, _) => service.OnPropertiesChanged());
        _messenger.RegisterInSession<EnemyReachService, RoomSectorPropertiesChangedMessage>(this, _session, static (service, _) => service.OnPropertiesChanged());
        _messenger.RegisterInSession<EnemyReachService, RoomListChangedMessage>(this, _session, static (service, _) => service.OnLevelChanged());
        _messenger.RegisterInSession<EnemyReachService, GameVersionChangedMessage>(this, _session, static (service, _) => service.OnLevelChanged());
        _messenger.RegisterInSession<EnemyReachService, LevelSettingsAppliedMessage>(this, _session, static (service, _) => service.OnLevelChanged());
        _messenger.RegisterInSession<EnemyReachService, ObjectChangedMessage>(this, _session, static (service, message) => service.OnObjectChanged(message.Object));
    }

    private void FollowSwitch()
    {
        bool isOn = _settings.Get(ViewportSettings.ShowEnemyReach);

        if (isOn == _isOn)
            return;

        _isOn = isOn;

        if (isOn)
        {
            // Nothing followed the level while the switch was off.
            _isStale = true;
            Refresh();
        }
        else
        {
            StopWork();
            _preview = null;
            Show(EnemyReachPicture.Off);
        }
    }

    private void OnObjectSelected()
    {
        if (!FollowSelection() || !_isOn)
            return;

        // The boxes of a changed level are already on their way.
        if (_pause is null && _build is null)
            Refresh();
        else
            Show(Describe(GetStateWithoutBoxes()));
    }

    // Takes the selected object when it is a single enemy, and none otherwise. Returns whether that changed anything.
    private bool FollowSelection()
    {
        var enemy = _selection.Object as MoveableInstance;

        if (enemy?.GetEnemyMovement(_session.Level).Knowledge == EnemyKnowledge.NoEnemy)
            enemy = null;

        if (enemy == _enemy)
            return false;

        _enemy = enemy;
        return true;
    }

    // A room and its flip room are two states of the level, and the picture shows the state of the selected room.
    private void OnRoomSelected()
    {
        if (_isOn && _current.IsFlipped != IsFlipped && _pause is null && _build is null)
            Refresh();
    }

    private void OnObjectChanged(ObjectInstance instance)
    {
        if (instance is PortalInstance or GhostBlockInstance)
            OnLevelChanged();
        else if (instance is MoveableInstance moveable
            && (moveable == _enemy || moveable == _selection.Object || Bridges.IsBridge(_session.Level.Settings.GameVersion, moveable)))
        {
            // A bridge under the enemy decides where the enemy starts, and it is not always the selected object: a new one is announced before it is selected, a deleted one after.
            MarkOutdated();
            WaitForPause();
        }
    }

    private void OnLevelChanged()
    {
        MarkOutdated();
        OnPropertiesChanged();
    }

    // Most of these changes, a trigger or the name of a room, leave the boxes as they are, so the picture is only marked when the build finds a change.
    private void OnPropertiesChanged()
    {
        _isStale = true;
        _build?.Cancel();
        _build = null;
        WaitForPause();
    }

    // Keeps the floor that is shown, marked as outdated, until there is a new one. A text without a floor stays as it is.
    private void MarkOutdated()
    {
        if (_current is { State: EnemyReachState.Shown, IsOutdated: false })
            Show(_current with { IsOutdated = true });
    }

    // Goes on when nothing has changed for a while.
    private void WaitForPause()
    {
        if (!_isOn || _isDisposed)
            return;

        _pause?.Dispose();
        _pause = null;

        if (_dispatcher is null)
            Refresh();
        else
            _pause = _dispatcher.Schedule(Pause, OnPauseOver);
    }

    private void OnPauseOver()
    {
        _pause = null;

        if (_isDisposed || !_isOn)
            return;

        if (_viewport.IsGestureRunning)
            _pause = _dispatcher?.Schedule(Pause, OnPauseOver);
        else if (_build is null)
            Refresh();
    }

    // Makes a new picture from the level as it is now, and builds the boxes first when it needs them and they are old.
    private void Refresh()
    {
        try
        {
            // The selected object can have become an enemy with another slot or another game version.
            FollowSelection();
            EnemyReachState state = GetStateWithoutBoxes();

            if (state != EnemyReachState.Building)
                Show(Describe(state));
            else if (_isStale || _preview is null)
                _ = BuildAsync();
            else
                Show(Search(_preview));
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    // The state that needs no boxes, or that they are being built.
    private EnemyReachState GetStateWithoutBoxes()
    {
        if (_enemy?.Room is not { } room || Array.IndexOf(_session.Level.Rooms, room) == -1)
            return EnemyReachState.NoEnemy;

        return _enemy.GetEnemyMovement(_session.Level) switch
        {
            (EnemyKnowledge.NoEnemy, _) => EnemyReachState.NoEnemy,
            (EnemyKnowledge.NotKnown, _) => EnemyReachState.NotKnown,
            (_, { Limits: null }) => EnemyReachState.DoesNotUseBoxes,
            _ => EnemyReachState.Building
        };
    }

    private async Task BuildAsync()
    {
        using var build = new CancellationTokenSource();

        try
        {
            _build = build;
            _isStale = false;

            // The old picture stays while its enemy does, when it was made from boxes.
            if (_current.Enemy != _enemy || _current.State is not (EnemyReachState.Shown or EnemyReachState.StartsInNoBox or EnemyReachState.BoxLimitReached))
                Show(Describe(EnemyReachState.Building));

            PathfindingBoxesAnswer answer = _boxes.Ask(build.Token);
            PathfindingPreview? known = await answer.Unchanged;

            if (build.IsCancellationRequested || _isDisposed)
                return;

            bool hasSameBoxes = known is not null && known == _preview;

            if (!hasSameBoxes)
            {
                MarkOutdated();
                PathfindingPreview preview = known ?? await answer.Boxes;

                if (build.IsCancellationRequested || _isDisposed)
                    return;

                _preview = preview;
            }

            _build = null;

            // An enemy that was moved during the build is searched for after its own pause.
            if (_pause is null && !(hasSameBoxes && IsUpToDate))
                Refresh();
        }
        catch (OperationCanceledException) when (build.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            if (_build == build)
                Fail(exception);
        }
    }

    private EnemyReachPicture Search(PathfindingPreview preview)
    {
        EnemyReachPicture picture = Describe(EnemyReachState.Shown) with { Preview = preview, MissesLinks = preview.OverlapLimitReached };

        if (preview.BoxLimitReached)
            return picture with { State = EnemyReachState.BoxLimitReached };

        EnemyLimits limits = picture.Movement!.Limits!;
        SectorPlace start = EnemyStart.Of(PathfindingPreview.RoomIn(_enemy!.Room, picture.IsFlipped), _enemy.Position, limits, picture.IsFlipped);
        EnemyReachArea area = EnemyReach.FindAll(preview, limits, picture.IsFlipped, new EnemyPlace(start.Room, start.Sector.X, start.Sector.Y));

        if (area.From.Box == PathfindingData.NoBox)
            return picture with { State = EnemyReachState.StartsInNoBox };

        return picture with { Area = area, Floor = EnemyReachFloorBuilder.Build(preview, area, picture.IsFlipped) };
    }

    private EnemyReachPicture Describe(EnemyReachState state)
    {
        Level level = _session.Level;
        MoveableInstance? enemy = state == EnemyReachState.NoEnemy ? null : _enemy;

        return new EnemyReachPicture
        {
            State = state,
            Enemy = enemy,
            Movement = enemy?.GetEnemyMovement(level).Movement,
            GameVersion = level.Settings.GameVersion,
            IsFlipped = IsFlipped
        };
    }

    // The next change of the level, or another enemy, tries again.
    private void Fail(Exception exception)
    {
        s_logger.Error(exception, "The floor that the selected enemy can get to could not be found.");
        _build = null;
        _preview = null;
        Show(Describe(EnemyReachState.Failed));
    }

    private void Show(EnemyReachPicture picture)
    {
        if (_isDisposed || picture == _current)
            return;

        Volatile.Write(ref _current, picture);

        if (_isStarted)
            _messenger.Send(new EnemyReachChangedMessage());
    }

    private void StopWork()
    {
        _build?.Cancel();
        _build = null;
        _pause?.Dispose();
        _pause = null;
    }
}

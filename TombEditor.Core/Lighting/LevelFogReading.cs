#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Shell;
using TombLib.LevelData.Lighting.Fog;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Threading;

namespace TombEditor.Lighting;

/// <summary>Reads the fog of the level of one level session from the script of the game (<see cref="LevelFogReader"/>).</summary>
/// <remarks>
/// Nothing is read while both fogs of the 3D view are off. The members run on the UI thread, only the files are read on another one. A script is small, so it is read again at each occasion
/// instead of being watched.
/// </remarks>
public sealed class LevelFogReading : ILevelFogReading, IDisposable
{
    private readonly LevelSession _session;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly IDisposable _bulbSubscription;
    private readonly IDisposable _distanceSubscription;

    private int _request;
    private bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="LevelFogReading"/> class, which reads the script at once when the 3D view shows fog.</summary>
    /// <param name="session">The level session, whose level settings name the game.</param>
    /// <param name="settings">The settings, which tell whether the 3D view shows fog.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to take the fog on the thread that read it.</param>
    public LevelFogReading(LevelSession session, ISettings settings, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _session = session;
        _settings = settings;
        _messenger = messenger;
        _dispatcher = dispatcher;

        _messenger.RegisterInSession<LevelFogReading, LevelSettingsAppliedMessage>(this, session, static (reading, _) => reading.Read());
        _messenger.RegisterInSession<LevelFogReading, GameVersionChangedMessage>(this, session, static (reading, _) => reading.Read());
        _messenger.RegisterInSession<LevelFogReading, LevelFileNameChangedMessage>(this, session, static (reading, _) => reading.Read());
        _messenger.RegisterInSession<LevelFogReading, ShellActivatedMessage>(this, session, static (reading, _) => reading.Read());
        _bulbSubscription = settings.Subscribe(ViewportSettings.ShowFogBulbs, _ => Read());
        _distanceSubscription = settings.Subscribe(ViewportSettings.ShowDistanceFog, _ => Read());
        Read();
    }

    /// <inheritdoc/>
    public LevelFog? Fog { get; private set; }

    /// <summary>Ends the reading with the session: what is still being read is dropped.</summary>
    public void Dispose()
    {
        _isDisposed = true;
        _bulbSubscription.Dispose();
        _distanceSubscription.Dispose();
        _messenger.UnregisterAll(this);
    }

    private void Read()
    {
        if (_isDisposed || !(_settings.Get(ViewportSettings.ShowFogBulbs) || _settings.Get(ViewportSettings.ShowDistanceFog)))
            return;

        int request = ++_request;
        LevelFogQuery query = LevelFogQuery.Create(_session.Level.Settings);

        _ = Task.Run(() =>
        {
            LevelFog fog = LevelFogReader.Read(query);
            _dispatcher.RunOnUiThread(() => Take(fog, request));
        });
    }

    private void Take(LevelFog fog, int request)
    {
        // A later request can have ended first.
        if (_isDisposed || request != _request || fog == Fog)
            return;

        Fog = fog;
        _messenger.Send(new LevelFogReadMessage());
    }
}

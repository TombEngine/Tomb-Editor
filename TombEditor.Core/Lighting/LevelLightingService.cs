using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TombEditor.Modes;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Lighting;

/// <summary>
/// The lighting of the rooms of one level session (<see cref="ILevelLighting"/>). The mode service tells whether a change is lit at once (the lighting mode), and the
/// settings give the quality of the light preview. A switch to the lighting mode, heard on the channel of the session, lights the rooms that wait for it, so the views that hear
/// the switch draw their light. Several rooms are lit in parallel, then announced together.
/// </summary>
public sealed class LevelLightingService : ILevelLighting, IDisposable
{
    private readonly LevelSession _session;
    private readonly IModeService _modes;
    private readonly ISettings _settings;
    private readonly IMessenger _messenger;

    // The quality of the light preview that the rooms of the level were last lit at, as far as the settings were followed.
    private bool _highQualityPreview;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelLightingService"/> class for the level of a session, at the quality of the light preview of the settings.
    /// </summary>
    /// <param name="session">The level session, whose rooms are lit.</param>
    /// <param name="modes">The mode service, which tells whether a change is lit at once.</param>
    /// <param name="settings">The settings, which give the quality of the light preview.</param>
    /// <param name="messenger">The messenger of the program, on which the lit rooms are announced and a switch of the mode is heard.</param>
    public LevelLightingService(LevelSession session, IModeService modes, ISettings settings, IMessenger messenger)
    {
        _session = session;
        _modes = modes;
        _settings = settings;
        _messenger = messenger;
        _highQualityPreview = settings.Get(ViewportSettings.HighQualityLightPreview);

        _messenger.RegisterInSession<LevelLightingService, ModeChangedMessage>(this, session, static (lighting, message) =>
        {
            if (message.Current == EditorMode.Lighting)
                lighting.RelightPending();
        });
    }

    /// <inheritdoc/>
    public void UpdateRoom(Room room)
    {
        if (_isDisposed)
            return;

        if (!_modes.ShouldRelight())
        {
            room.InvalidateLighting();
            return;
        }

        room.RebuildLighting(_settings.Get(ViewportSettings.HighQualityLightPreview));
        _messenger.Send(new RoomsRelitMessage([room]));
    }

    /// <inheritdoc/>
    public void UpdateRooms(IEnumerable<Room> rooms)
    {
        if (_isDisposed)
            return;

        List<Room> distinct = [.. rooms.Distinct()];

        if (_modes.ShouldRelight())
        {
            Light(distinct);
            return;
        }

        foreach (Room room in distinct)
            room.InvalidateLighting();
    }

    /// <inheritdoc/>
    public void LightRooms(IEnumerable<Room> rooms, bool inBestQuality)
    {
        if (!_isDisposed)
            Light([.. rooms.Distinct()], inBestQuality);
    }

    /// <inheritdoc/>
    public IReadOnlyList<Vector3> GetLight(Room room)
        => room.PendingRelight ? room.RoomLight.GetWaitingColors(room, _settings.Get(ViewportSettings.HighQualityLightPreview)) : room.Drawn.Colors;

    /// <inheritdoc/>
    public IReadOnlyList<Vector3> GetAddedLight(Room room)
    {
        if (room.Added is not { } added)
            return [];

        return room.PendingRelight ? room.RoomLight.GetWaitingAddedColors(room, added, _settings.Get(ViewportSettings.HighQualityLightPreview)) : added.Colors;
    }

    /// <inheritdoc/>
    public void FollowPreviewQuality()
    {
        if (_isDisposed)
            return;

        bool highQualityPreview = _settings.Get(ViewportSettings.HighQualityLightPreview);

        if (highQualityPreview == _highQualityPreview)
            return;

        _highQualityPreview = highQualityPreview;
        UpdateRooms(_session.Level.ExistingRooms);
    }

    /// <summary>
    /// Ends the lighting with its session: it changes no room and announces nothing more.
    /// </summary>
    public void Dispose()
    {
        _isDisposed = true;
        _messenger.UnregisterAll(this);
    }

    private void RelightPending()
        => Light([.. _session.Level.ExistingRooms.Where(static room => room.PendingRelight)]);

    private void Light(IReadOnlyList<Room> rooms, bool inBestQuality = false)
    {
        if (rooms.Count == 0)
            return;

        bool isHighQuality = inBestQuality || _settings.Get(ViewportSettings.HighQualityLightPreview);

        Parallel.ForEach(rooms, room => room.RebuildLighting(isHighQuality));
        _messenger.Send(new RoomsRelitMessage(rooms));
    }
}

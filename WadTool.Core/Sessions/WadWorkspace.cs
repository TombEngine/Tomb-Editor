using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.Wad;
using TombLib.Workbench.DependencyInjection;

namespace WadTool.Sessions;

/// <summary>
/// The workspace of the program: it makes a service scope per open wad, keeps the session of each role, and ends the session of a wad that another one replaces.
/// </summary>
public sealed class WadWorkspace : IWadWorkspace, IDisposable
{
    private readonly IServiceScopeFactory _scopes;
    private readonly IMessenger _messenger;

    private WadSession? _destination;
    private WadSession? _source;
    private MainSelection? _mainSelection;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadWorkspace"/> class.
    /// </summary>
    /// <param name="scopes">Makes the service scope of each session.</param>
    /// <param name="messenger">The messenger of WadTool, on which the changes of the roles and of the main selection are announced.</param>
    public WadWorkspace(IServiceScopeFactory scopes, IMessenger messenger)
    {
        _scopes = scopes;
        _messenger = messenger;
    }

    /// <inheritdoc/>
    public WadSession? Destination => _destination;

    /// <inheritdoc/>
    public WadSession? Source => _source;

    /// <inheritdoc/>
    public MainSelection? MainSelection
    {
        get => _mainSelection;
        set
        {
            MainSelection? previous = _mainSelection;

            if (Nullable.Equals(previous, value))
                return;

            _mainSelection = value;
            _messenger.Send(new MainSelectionChangedMessage(previous, value));
        }
    }

    /// <inheritdoc/>
    public WadSession? Get(WadArea area)
        => area switch
        {
            WadArea.Destination => _destination,
            WadArea.Source => _source,
            _ => throw new ArgumentOutOfRangeException(nameof(area), area, "A wad has the role of the destination or of the source.")
        };

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">The workspace was disposed.</exception>
    public WadSession Open(WadArea area, Wad2 wad)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        WadSession session = _scopes.CreateSession(scope => new WadSession(wad, scope));

        Replace(area, session);

        return session;
    }

    /// <inheritdoc/>
    /// <exception cref="ObjectDisposedException">The workspace was disposed.</exception>
    public void Close(WadArea area)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (Get(area) is not null)
            Replace(area, null);
    }

    /// <summary>
    /// Ends the sessions of both roles, if there are any, and announces nothing.
    /// </summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;

        WadSession? destination = _destination;
        WadSession? source = _source;

        _destination = null;
        _source = null;
        destination?.Close();
        source?.Close();
    }

    private void Replace(WadArea area, WadSession? session)
    {
        WadSession? previous = Get(area);

        if (area == WadArea.Destination)
            _destination = session;
        else
            _source = session;

        MainSelection? selection = _mainSelection;
        bool selectionLeft = selection is { } named && named.WadArea == area && session?.Wad.Contains(named.Id) != true;

        if (selectionLeft)
            _mainSelection = null;

        try
        {
            _messenger.Send(new WadSessionChangedMessage(area, previous, session));

            if (selectionLeft)
                _messenger.Send(new MainSelectionChangedMessage(selection, null));
        }
        finally
        {
            previous?.Close();
        }
    }
}

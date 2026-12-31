using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;

namespace TombEditor.Pathfinding;

/// <summary>
/// What Lara can walk, climb and jump on in the level of one session, by the movement limits of its settings. It is made anew after each change of the level.
/// </summary>
/// <remarks>
/// A long search reads the open level itself on another thread. That does no harm to the level, but it can find nonsense or throw while an edit is made, so a change ends it and nobody hears what it found.
/// </remarks>
public sealed class LevelGround : IDisposable
{
    private readonly LevelSession _session;
    private readonly IMessenger _messenger;
    private readonly List<CancellationTokenSource> _searches = [];

    private MovementRules? _rules;
    private int _changes;

    /// <summary>Initializes a new instance of the <see cref="LevelGround"/> class.</summary>
    /// <param name="session">The level session.</param>
    /// <param name="messenger">The messenger of the program, on which the changes of the level are heard.</param>
    public LevelGround(LevelSession session, IMessenger messenger)
    {
        _session = session;
        _messenger = messenger;

        messenger.RegisterInSession<LevelGround, LevelChangedMessage>(this, session, static (ground, change) => ground.Follow(change));
    }

    /// <summary>Gets the movement rules over the level as it is now, for a short question on the UI thread.</summary>
    /// <param name="flipMapsOn">The flip groups whose flip map is on.</param>
    /// <returns>The rules, which are good until the level changes.</returns>
    public MovementRules GetRules(IReadOnlySet<int> flipMapsOn)
    {
        if (_rules is null || !_rules.Space.FlipMapsOn.SetEquals(flipMapsOn))
            _rules = CreateRules(flipMapsOn);

        return _rules;
    }

    /// <summary>Searches something in the background, asked for on the UI thread, where the answer comes too.</summary>
    /// <typeparam name="T">What is searched.</typeparam>
    /// <param name="flipMapsOn">The flip groups whose flip map is on.</param>
    /// <param name="search">Searches it.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>What was found, or <see langword="null"/> when the level was changed or closed meanwhile.</returns>
    /// <exception cref="OperationCanceledException">The search was canceled.</exception>
    public Task<T?> SearchAsync<T>(IReadOnlySet<int> flipMapsOn, Func<MovementRules, CancellationToken, T> search, CancellationToken cancellationToken)
        where T : class
        => SearchAsync((_, stop) => search(CreateRules(flipMapsOn), stop), cancellationToken); // The rules keep what they read, so the search has its own.

    /// <summary>Searches something in the level in the background, asked for on the UI thread, where the answer comes too.</summary>
    /// <typeparam name="T">What is searched.</typeparam>
    /// <param name="search">Searches it, and only reads the level.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>What was found, or <see langword="null"/> when the level was changed or closed meanwhile.</returns>
    /// <exception cref="OperationCanceledException">The search was canceled.</exception>
    public async Task<T?> SearchAsync<T>(Func<Level, CancellationToken, T> search, CancellationToken cancellationToken)
        where T : class
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        CancellationToken token = stop.Token;
        int changes = _changes;
        _searches.Add(stop);

        try
        {
            T found = await Task.Run(() => search(_session.Level, token), token);

            return changes == _changes ? found : null;
        }
        catch (Exception) when (changes != _changes && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            _searches.Remove(stop);
        }
    }

    /// <summary>Ends all searches with the session.</summary>
    public void Dispose()
    {
        _messenger.UnregisterAll(this);
        Forget();
    }

    private void Follow(LevelChangedMessage change)
    {
        if (!change.IsChoice)
            Forget();
    }

    private void Forget()
    {
        _changes++;
        _rules = null;

        foreach (CancellationTokenSource search in _searches.ToArray())
            search.Cancel();
    }

    private MovementRules CreateRules(IReadOnlySet<int> flipMapsOn)
        => new(BridgedSpace.Create(_session.Level, flipMapsOn), MovementProfile.Of(_session.Level.Settings));
}

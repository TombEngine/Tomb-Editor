using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Gives the extensions the texture and the items that the user has picked.
/// </summary>
public sealed class LevelPicks : ILevelPicks, IDisposable
{
    private readonly ILevelSessionHost _sessions;
    private readonly ICurrent<IPickService> _picks;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly NoticeQueue<Pick> _queue;

    /// <summary>
    /// Initializes a new instance of the <see cref="LevelPicks"/> class and starts listening.
    /// </summary>
    /// <param name="sessions">Gives the open level.</param>
    /// <param name="picks">The picks in the open level.</param>
    /// <param name="messenger">The messenger of the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelPicks(ILevelSessionHost sessions, ICurrent<IPickService> picks, IMessenger messenger, ExtensionNotices notices, IUiDispatcher? dispatcher = null)
    {
        _sessions = sessions;
        _picks = picks;
        _messenger = messenger;
        _dispatcher = dispatcher;
        _queue = new NoticeQueue<Pick>(dispatcher, (pick, _) => notices.Raise(pick is Pick.Texture ? TextureChanged : ItemsChanged, new LevelPicksNotice()));

        messenger.Register<LevelPicks, SelectedTextureChangedMessage>(this, static (levelPicks, _) => levelPicks._queue.Add(Pick.Texture));
        messenger.Register<LevelPicks, ChosenItemsChangedMessage>(this, static (levelPicks, _) => levelPicks._queue.Add(Pick.Items));
        messenger.Register<LevelPicks, LevelOpenedMessage>(this, static (levelPicks, _) =>
        {
            levelPicks._queue.Add(Pick.Texture);
            levelPicks._queue.Add(Pick.Items);
        });
    }

    /// <inheritdoc />
    public event Func<LevelPicksNotice, Task>? TextureChanged;

    /// <inheritdoc />
    public event Func<LevelPicksNotice, Task>? ItemsChanged;

    private enum Pick
    {
        Texture,
        Items
    }

    /// <inheritdoc />
    public PickedTexture? Texture
        => Read(static (settings, picks) => new LevelTextures(settings).Create(picks.Texture), null);

    /// <inheritdoc />
    public IReadOnlyList<PickedItem> Items
        => Read<IReadOnlyList<PickedItem>>(static (settings, picks) => [.. picks.ChosenItems.Select(item => CreateItem(settings, item)).OfType<PickedItem>()], []);

    /// <inheritdoc />
    public void PickTexture(PickedTexture? texture)
        => Change((settings, picks) => picks.SelectTexture(new LevelTextures(settings).Find(texture)));

    /// <inheritdoc />
    public void PickItems(IReadOnlyList<PickedItem> items)
        => Change((settings, picks) => picks.ChooseItems([.. items.Select(item => FindItem(settings, item))]));

    /// <summary>
    /// Stops listening.
    /// </summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private static PickedItem? CreateItem(LevelSettings settings, IWadObject item) => item switch
    {
        ImportedGeometry geometry => new PickedItem { GeometryFile = settings.MakeAbsolute(geometry.Info.Path), Name = geometry.Info.Name },
        { Id: { } id } => new PickedItem { Slot = WadSlots.GetSlot(id), Name = id.ToString(settings.GameVersion) },
        _ => null
    };

    private static IWadObject FindItem(LevelSettings settings, PickedItem item)
    {
        IWadObject? found = item switch
        {
            { GeometryFile: { } file } => settings.ImportedGeometries
                .Where(geometry => LevelTextures.IsFile(settings, geometry.Info.Path, file))
                .OrderByDescending(geometry => geometry.Info.Name == item.Name)
                .FirstOrDefault(),
            { Slot: { Kind: WadObjectKind.Moveable, Number: var number } } => settings.WadTryGetMoveable(new WadMoveableId(number)),
            { Slot: { Kind: WadObjectKind.Static, Number: var number } } => settings.WadTryGetStatic(new WadStaticId(number)),
            _ => null
        };

        return found ?? throw new ArgumentException($"The level has no item \"{item.GeometryFile ?? item.Slot?.ToString() ?? item.Name}\" to place.", nameof(item));
    }

    private T Read<T>(Func<LevelSettings, IPickService, T> read, T fallback)
    {
        T value = fallback;

        _dispatcher.RunOnUiThread(() =>
        {
            if (_sessions.Current is { } session)
                value = read(session.Level.Settings, _picks.Value);
        });

        return value;
    }

    private void Change(Action<LevelSettings, IPickService> change)
        => _dispatcher.RunOnUiThread(() =>
        {
            if (_sessions.Current is not { } session)
                throw new InvalidOperationException("No level is open.");

            change(session.Level.Settings, _picks.Value);
        });
}

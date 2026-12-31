using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Picks;

/// <summary>
/// The picks of a level session (the texture, the chosen items, the bookmark, the palette color and the flyby sequence): one message per change and none for an equal value, the bookmark of a removed
/// object, a clean start for every level, and nothing sent once the session ended.
/// </summary>
[TestClass]
public sealed class PickServiceTests
{
    private static readonly TextureArea s_texture = new() { Texture = TextureInvisible.Instance, BlendMode = BlendMode.Additive };
    private static readonly ColorC s_red = new(200, 0, 0);

    [TestMethod]
    public void EveryChangeIsAnnouncedOnce_AndAnEqualValueSendsNothing()
    {
        using var rig = new Rig();
        List<object> messages = rig.RecordAll();
        SinkInstance sink = rig.AddSink();
        IWadObject[] items = [new WadMoveable(new WadMoveableId(1)), new WadStatic(new WadStaticId(2))];

        rig.Picks.SelectTexture(s_texture);
        rig.Picks.SelectTexture(s_texture);
        rig.Picks.ChooseItems(items);
        rig.Picks.ChooseItems([.. items]);
        rig.Picks.SetBookmark(sink);
        rig.Picks.SetBookmark(sink);
        rig.Picks.UsePaletteColor(s_red);
        rig.Picks.UsePaletteColor(new ColorC(200, 0, 0));
        rig.Picks.SelectFlybySequence(3);
        rig.Picks.SelectFlybySequence(3);

        Assert.AreEqual(5, messages.Count);
        Assert.AreEqual(new SelectedTextureChangedMessage(TextureArea.None, s_texture), messages[0]);
        CollectionAssert.AreEqual(items, ((ChosenItemsChangedMessage)messages[1]).Current.ToArray());
        Assert.AreEqual(new BookmarkChangedMessage(null, sink), messages[2]);
        Assert.AreEqual(new PaletteColorChangedMessage(PickService.DefaultPaletteColor, s_red), messages[3]);
        Assert.AreEqual(new FlybySequenceChangedMessage(null, 3), messages[4]);
        Assert.AreEqual(s_texture, rig.Picks.Texture);
        CollectionAssert.AreEqual(items, rig.Picks.ChosenItems.ToArray());
        Assert.AreSame(sink, rig.Picks.Bookmark);
        Assert.AreEqual(s_red, rig.Picks.PaletteColor);
        Assert.AreEqual((ushort)3, rig.Picks.FlybySequence);
    }

    [TestMethod]
    public void NoItemsAndAnEmptyListAreTheSameChoice()
    {
        using var rig = new Rig();
        List<ChosenItemsChangedMessage> changes = rig.Record<ChosenItemsChangedMessage>();

        rig.Picks.ChooseItems(null);
        rig.Picks.ChooseItems([]);

        Assert.AreEqual(0, changes.Count);
        Assert.AreEqual(0, rig.Picks.ChosenItems.Count);
    }

    [TestMethod]
    public void ABookmarkedObjectThatIsRemovedLosesItsBookmark_AndOtherRemovalsKeepIt()
    {
        using var rig = new Rig();
        SinkInstance bookmarked = rig.AddSink();
        List<BookmarkChangedMessage> changes = rig.Record<BookmarkChangedMessage>();

        rig.Picks.SetBookmark(bookmarked);
        rig.Picks.Forget(new SinkInstance());

        Assert.AreSame(bookmarked, rig.Picks.Bookmark);

        rig.Picks.Forget(bookmarked);

        Assert.IsNull(rig.Picks.Bookmark);
        CollectionAssert.AreEqual(new[] { new BookmarkChangedMessage(null, bookmarked), new BookmarkChangedMessage(bookmarked, null) }, changes);
    }

    [TestMethod]
    public void ABookmarkedObjectThatLeftTheLevelWithoutANoticeReadsAsNone()
    {
        using var rig = new Rig();
        SinkInstance removed = rig.AddSink();
        SinkInstance inRemovedRoom = rig.AddSink();
        Level level = rig.Host.Current!.Level;

        rig.Picks.SetBookmark(removed);
        removed.Room.RemoveObject(level, removed);

        Assert.IsNull(rig.Picks.Bookmark);

        rig.Picks.SetBookmark(inRemovedRoom);

        Assert.AreSame(inRemovedRoom, rig.Picks.Bookmark);

        level.Rooms[0] = null;

        Assert.IsNull(rig.Picks.Bookmark);
    }

    [TestMethod]
    public void TheFirstWadObjectIsTheFirstMoveableOrStaticOfTheChosenItems()
    {
        using var rig = new Rig();
        var mesh = new WadStatic(new WadStaticId(4));

        Assert.IsNull(rig.Picks.GetFirstWadObject());

        rig.Picks.ChooseItems([new ImportedGeometry()]);

        Assert.IsNull(rig.Picks.GetFirstWadObject());

        rig.Picks.ChooseItems([new ImportedGeometry(), mesh, new WadMoveable(new WadMoveableId(3))]);

        Assert.AreSame(mesh, rig.Picks.GetFirstWadObject());
    }

    [TestMethod]
    public void TheTextureThatThePanelShowsIsAnnouncedOnly_AndNotAfterTheSessionEnded()
    {
        using var rig = new Rig();
        var texture = new LevelTexture();
        List<LevelTextureShownMessage> shown = rig.Record<LevelTextureShownMessage>();
        IPickService ended = rig.Picks;

        ended.AnnounceShownTexture(texture);
        ended.AnnounceShownTexture(null);

        CollectionAssert.AreEqual(new[] { new LevelTextureShownMessage(texture), new LevelTextureShownMessage(null) }, shown);
        Assert.AreEqual(TextureArea.None, ended.Texture);

        _ = rig.Host.Open(Level.CreateSimpleLevel());
        ended.AnnounceShownTexture(texture);

        Assert.AreEqual(2, shown.Count);
    }

    [TestMethod]
    public void EveryLevelStartsWithNothingPicked_AndThePicksOfAnEndedSessionSendNothing()
    {
        using var rig = new Rig();
        IPickService ended = rig.Picks;

        ended.SelectTexture(s_texture);
        ended.UsePaletteColor(s_red);
        ended.SelectFlybySequence(2);

        IPickService current = rig.Host.Open(Level.CreateSimpleLevel()).Services.GetRequiredService<IPickService>();
        List<object> messages = rig.RecordAll();

        ended.SelectTexture(TextureArea.None);
        ended.ChooseItems([new WadMoveable(new WadMoveableId(1))]);
        ended.SetBookmark(new SinkInstance());
        ended.UsePaletteColor(PickService.DefaultPaletteColor);
        ended.SelectFlybySequence(null);

        Assert.AreNotSame(ended, current);
        Assert.AreEqual(TextureArea.None, current.Texture);
        Assert.AreEqual(0, current.ChosenItems.Count);
        Assert.IsNull(current.Bookmark);
        Assert.AreEqual(PickService.DefaultPaletteColor, current.PaletteColor);
        Assert.IsNull(current.FlybySequence, "The flyby sequence picked belongs to the level that ended.");
        Assert.AreEqual(0, messages.Count);
        Assert.AreEqual(s_texture, ended.Texture, "A service whose session ended keeps its last values.");
    }

    // A level opened in a session of the registrations of the editor (scope validation on).
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;

        public Rig()
        {
            _services = new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Picks = Host.Open(Level.CreateSimpleLevel()).Services.GetRequiredService<IPickService>();
        }

        public ILevelSessionHost Host { get; }

        public IPickService Picks { get; }

        // Adds an object to the only room of the level.
        public SinkInstance AddSink()
        {
            var sink = new SinkInstance();
            Level level = Host.Current!.Level;

            level.Rooms[0]!.AddObject(level, sink);

            return sink;
        }

        public List<TMessage> Record<TMessage>() where TMessage : class
        {
            var messages = new List<TMessage>();

            _services.GetRequiredService<IMessenger>().Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        // Records the messages of every pick, in the order in which they are sent.
        public List<object> RecordAll()
        {
            var messages = new List<object>();
            var messenger = _services.GetRequiredService<IMessenger>();

            messenger.Register<List<object>, SelectedTextureChangedMessage>(messages, static (log, message) => log.Add(message));
            messenger.Register<List<object>, ChosenItemsChangedMessage>(messages, static (log, message) => log.Add(message));
            messenger.Register<List<object>, BookmarkChangedMessage>(messages, static (log, message) => log.Add(message));
            messenger.Register<List<object>, PaletteColorChangedMessage>(messages, static (log, message) => log.Add(message));
            messenger.Register<List<object>, FlybySequenceChangedMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        public void Dispose()
            => _services.Dispose();
    }
}

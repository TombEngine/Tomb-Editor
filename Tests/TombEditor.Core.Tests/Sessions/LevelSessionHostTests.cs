using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Sessions;

/// <summary>
/// The level session host over the registrations of the editor: one session per open level, the state of a level held by its session, what is no longer selected or picked announced
/// while the previous session still works, and the end of a session when another level replaces it.
/// </summary>
[TestClass]
public sealed class LevelSessionHostTests
{
    private static readonly SectorSelection s_area = new() { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) };

    [TestMethod]
    public void OpeningALevelMakesItsSessionCurrent()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        Level level = Level.CreateSimpleLevel();

        LevelSession session = host.Open(level);

        Assert.AreSame(session, host.Current);
        Assert.AreSame(level, session.Level);
    }

    [TestMethod]
    public void TheStateOfALevelBelongsToItsSession_AndEachSessionStartsWithNoSectorsSelected()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();

        var first = host.Open(Level.CreateSimpleLevel()).Services.GetRequiredService<ISelectionService>();

        first.SelectSectors(s_area);

        var second = host.Open(Level.CreateSimpleLevel()).Services.GetRequiredService<ISelectionService>();

        Assert.AreNotSame(first, second);
        Assert.AreEqual(SectorSelection.None, second.Sectors);
        Assert.AreEqual(LastSelectionType.None, second.LastKind);
        Assert.ThrowsException<InvalidOperationException>(() => services.GetService<ISelectionService>(), "The selection of a level cannot be taken from the root of the container.");
    }

    [TestMethod]
    public void ThePreviousSessionWorksWhileItsStateIsAnnouncedAsGone_AndEndsAfterIt()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        var messenger = services.GetRequiredService<IMessenger>();
        LevelSession previous = host.Open(Level.CreateSimpleLevel());
        var previousSelection = previous.Services.GetRequiredService<ISelectionService>();
        var seen = new List<(bool PreviousClosed, bool CurrentIsNew, SectorSelection PreviousSelected)>();
        var recipient = new object();

        previousSelection.SelectSectors(s_area);
        previous.Services.GetRequiredService<IPickService>().SelectTexture(new TextureArea { Texture = TextureInvisible.Instance });
        messenger.Register<object, SelectedTextureChangedMessage>(recipient, (_, _) =>
            seen.Add((previous.IsClosed, host.Current != previous, previous.Services.GetRequiredService<ISelectionService>().Sectors)));

        LevelSession current = host.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(1, seen.Count);
        Assert.AreEqual((false, true, s_area), seen[0]);
        Assert.IsTrue(previous.IsClosed);
        Assert.IsFalse(current.IsClosed);
        Assert.ThrowsException<ObjectDisposedException>(() => previous.Services.GetRequiredService<ISelectionService>());
    }

    [TestMethod]
    public void WhatWasSelectedAndPickedInThePreviousLevel_IsAnnouncedAsGone_BeforeThePreviousSessionEnds()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        var messenger = services.GetRequiredService<IMessenger>();
        LevelSession previous = host.Open(Level.CreateSimpleLevel());
        var picks = previous.Services.GetRequiredService<IPickService>();
        var sink = new SinkInstance();
        var texture = new TextureArea { Texture = TextureInvisible.Instance };
        IWadObject[] items = [new WadMoveable(new WadMoveableId(3))];
        var heard = new List<object>();
        var stateWhenHeard = new List<(bool PreviousClosed, ObjectInstance? Selected)>();

        previous.Level.Rooms[0].AddObject(previous.Level, sink);
        previous.Services.GetRequiredService<ISelectionService>().SelectObject(sink);
        picks.ChooseItems(items);
        picks.SelectTexture(texture);
        picks.SetBookmark(sink);

        Hear<ObjectSelectionChangedMessage>();
        Hear<ChosenItemsChangedMessage>();
        Hear<SelectedTextureChangedMessage>();
        Hear<BookmarkChangedMessage>();

        host.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(4, heard.Count);
        Assert.AreEqual(new ObjectSelectionChangedMessage(sink, null), heard[0]);
        Assert.AreSame(items[0], ((ChosenItemsChangedMessage)heard[1]).Previous.Single());
        Assert.AreEqual(0, ((ChosenItemsChangedMessage)heard[1]).Current.Count);
        Assert.AreEqual(new SelectedTextureChangedMessage(texture, TextureArea.None), heard[2]);
        Assert.AreEqual(new BookmarkChangedMessage(sink, null), heard[3]);
        Assert.IsTrue(stateWhenHeard.TrueForAll(static state => state is { PreviousClosed: false, Selected: null }), "The new state is read while the previous session still works.");

        heard.Clear();
        host.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(0, heard.Count, "Nothing was selected or picked, so nothing is announced as gone.");

        void Hear<TMessage>() where TMessage : class
        {
            messenger.Register<List<object>, TMessage>(heard, (log, message) =>
            {
                log.Add(message);
                stateWhenHeard.Add((previous.IsClosed, host.Current!.Services.GetRequiredService<ISelectionService>().Object));
            });
        }
    }

    [TestMethod]
    public void TheSelectionOfAnEndedSessionSendsNothing()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        List<SectorSelectionChangedMessage> selections = Record<SectorSelectionChangedMessage>(services.GetRequiredService<IMessenger>());
        var oldSelection = host.Open(Level.CreateSimpleLevel()).Services.GetRequiredService<ISelectionService>();

        host.Open(Level.CreateSimpleLevel());
        oldSelection.SelectSectors(s_area);

        Assert.AreEqual(0, selections.Count);
    }

    [TestMethod]
    public void AServiceOfASessionTakesItsSession_AndWithItItsLevel()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();

        LevelSession first = host.Open(Level.CreateSimpleLevel());
        LevelSession second = host.Open(Level.CreateSimpleLevel());

        Assert.AreSame(second, second.Services.GetRequiredService<LevelSession>());
        Assert.IsTrue(first.IsClosed);
        Assert.ThrowsException<InvalidOperationException>(() => services.GetService<LevelSession>(), "The root of the container holds no session.");
    }

    [TestMethod]
    public void AHandleOfTheProgramGivesTheServiceOfTheLevelThatIsOpenNow_AndNoneBeforeTheFirstLevel()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        var selection = services.GetRequiredService<ICurrent<ISelectionService>>();

        _ = Assert.ThrowsException<InvalidOperationException>(() => selection.Value);

        LevelSession first = host.Open(Level.CreateSimpleLevel());

        Assert.AreSame(first.Services.GetRequiredService<ISelectionService>(), selection.Value);

        LevelSession second = host.Open(Level.CreateSimpleLevel());

        Assert.AreSame(second.Services.GetRequiredService<ISelectionService>(), selection.Value);
        Assert.AreSame(selection, second.Services.GetRequiredService<ICurrent<ISelectionService>>(), "The program has one handle on a service.");
    }

    [TestMethod]
    public void DisposingTheContainerEndsTheCurrentSession()
    {
        LevelSession session;

        using (ServiceProvider services = CreateServices())
            session = services.GetRequiredService<ILevelSessionHost>().Open(Level.CreateSimpleLevel());

        Assert.IsTrue(session.IsClosed);
    }

    private static ServiceProvider CreateServices()
        => new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices().BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

    private static List<TMessage> Record<TMessage>(IMessenger messenger) where TMessage : class
    {
        var messages = new List<TMessage>();

        messenger.Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }
}

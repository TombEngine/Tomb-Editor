using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Sessions;

/// <summary>
/// The level session host over the registrations of the editor: one session per open level, the state of a level held by its session, and the end of a session when another
/// level replaces it.
/// </summary>
[TestClass]
public sealed class LevelSessionHostTests
{
    private static readonly SectorSelection s_area = new() { Start = new VectorInt2(1, 1), End = new VectorInt2(2, 3) };

    [TestMethod]
    public void OpeningALevelMakesItsSessionCurrent_AndAnnouncesIt()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        List<LevelSessionChangedMessage> changes = Record<LevelSessionChangedMessage>(services.GetRequiredService<IMessenger>());
        Level level = Level.CreateSimpleLevel();

        LevelSession session = host.Open(level);

        Assert.AreSame(session, host.Current);
        Assert.AreSame(level, session.Level);
        CollectionAssert.AreEqual(new[] { new LevelSessionChangedMessage(null, session) }, changes);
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
    public void ThePreviousSessionWorksWhileTheChangeIsAnnounced_AndEndsAfterIt()
    {
        using ServiceProvider services = CreateServices();
        var host = services.GetRequiredService<ILevelSessionHost>();
        var messenger = services.GetRequiredService<IMessenger>();
        LevelSession previous = host.Open(Level.CreateSimpleLevel());
        var previousSelection = previous.Services.GetRequiredService<ISelectionService>();
        var seen = new List<(bool PreviousClosed, bool CurrentIsNew, SectorSelection PreviousSelected)>();
        var recipient = new object();

        previousSelection.SelectSectors(s_area);
        messenger.Register<object, LevelSessionChangedMessage>(recipient, (_, message) =>
            seen.Add((message.Previous!.IsClosed, host.Current == message.Current, message.Previous.Services.GetRequiredService<ISelectionService>().Sectors)));

        LevelSession current = host.Open(Level.CreateSimpleLevel());

        Assert.AreEqual(1, seen.Count);
        Assert.AreEqual((false, true, s_area), seen[0]);
        Assert.IsTrue(previous.IsClosed);
        Assert.IsFalse(current.IsClosed);
        Assert.ThrowsException<ObjectDisposedException>(() => previous.Services.GetRequiredService<ISelectionService>());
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

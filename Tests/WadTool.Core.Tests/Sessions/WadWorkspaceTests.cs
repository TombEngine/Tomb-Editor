using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombLib.Wad;
using WadTool.Composition;
using WadTool.Sessions;

namespace WadTool.Tests.Sessions;

/// <summary>
/// The workspace over the registrations of WadTool: one session per open wad in each of the two roles, the state of a wad held by its session, the end of a session when another wad
/// takes its role, and the main selection, which follows the wad that it names.
/// </summary>
[TestClass]
public sealed class WadWorkspaceTests
{
    private static readonly WadStaticId s_static = new(5);
    private static readonly WadMoveableId s_moveable = new(39);

    [TestMethod]
    public void OpeningAWadMakesItsSessionTheOneOfTheRole_AndAnnouncesIt()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        List<WadSessionChangedMessage> changes = Record<WadSessionChangedMessage>(services);
        var wad = new Wad2();

        WadSession session = workspace.Open(WadArea.Destination, wad);

        Assert.AreSame(session, workspace.Destination);
        Assert.AreSame(session, workspace.Get(WadArea.Destination));
        Assert.AreSame(wad, session.Wad);
        Assert.IsNull(workspace.Source);
        CollectionAssert.AreEqual(new[] { new WadSessionChangedMessage(WadArea.Destination, null, session) }, changes);
    }

    [TestMethod]
    public void AReplaceEndsTheServicesOfTheOldSession_AndTheyHearNothingMore()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession old = workspace.Open(WadArea.Destination, new Wad2());
        var oldPart = old.Services.GetRequiredService<WadPart>();

        WadSession current = workspace.Open(WadArea.Destination, new Wad2());
        var currentPart = current.Services.GetRequiredService<WadPart>();

        workspace.Open(WadArea.Source, new Wad2());

        Assert.IsTrue(old.IsClosed);
        Assert.IsTrue(oldPart.IsDisposed);
        Assert.AreNotSame(oldPart, currentPart);
        Assert.AreSame(current, currentPart.Session);
        Assert.AreEqual(1, oldPart.Heard.Count, "The old part heard the replace of its own wad and nothing after it.");
        Assert.AreEqual(1, currentPart.Heard.Count, "The part of the current wad hears the source being opened.");
        Assert.ThrowsException<ObjectDisposedException>(() => old.Services.GetRequiredService<WadPart>());
    }

    [TestMethod]
    public void TheOtherRoleKeepsItsSession_WhenOneRoleIsReplacedOrClosed()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession source = workspace.Open(WadArea.Source, new Wad2());
        var sourcePart = source.Services.GetRequiredService<WadPart>();

        workspace.Open(WadArea.Destination, new Wad2());
        workspace.Open(WadArea.Destination, new Wad2());
        workspace.Close(WadArea.Destination);

        Assert.AreSame(source, workspace.Source);
        Assert.IsFalse(source.IsClosed);
        Assert.IsFalse(sourcePart.IsDisposed);
        Assert.IsNull(workspace.Destination);
    }

    [TestMethod]
    public void TheSameFileInBothRolesIsTwoSessions_AndEndingOneLeavesTheOther()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();

        WadSession destination = workspace.Open(WadArea.Destination, new Wad2 { FileName = "same.wad2" });
        WadSession source = workspace.Open(WadArea.Source, new Wad2 { FileName = "same.wad2" });

        Assert.AreNotSame(destination.Services.GetRequiredService<WadPart>(), source.Services.GetRequiredService<WadPart>());

        workspace.Close(WadArea.Source);

        Assert.IsTrue(source.IsClosed);
        Assert.IsFalse(destination.IsClosed);
    }

    [TestMethod]
    public void ThePreviousSessionWorksWhileTheChangeIsAnnounced_AndEndsAfterIt()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        var messenger = services.GetRequiredService<IMessenger>();
        WadSession previous = workspace.Open(WadArea.Destination, new Wad2());
        var seen = new List<(bool PreviousClosed, bool CurrentHasTheRole, bool PreviousResolves)>();
        var recipient = new object();

        messenger.Register<object, WadSessionChangedMessage>(recipient, (_, message) =>
            seen.Add((message.Previous!.IsClosed, workspace.Destination == message.Current, message.Previous.Services.GetService<WadPart>() is not null)));

        WadSession current = workspace.Open(WadArea.Destination, new Wad2());

        Assert.AreEqual(1, seen.Count);
        Assert.AreEqual((false, true, true), seen[0]);
        Assert.IsTrue(previous.IsClosed);
        Assert.IsFalse(current.IsClosed);
    }

    [TestMethod]
    public void TheMainSelectionStaysWhenTheNewWadHoldsItsObject_AndIsClearedWhenItDoesNot()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        List<MainSelectionChangedMessage> selections = Record<MainSelectionChangedMessage>(services);
        var selected = new MainSelection { WadArea = WadArea.Destination, Id = s_static };

        workspace.Open(WadArea.Destination, WadWith(s_static));
        workspace.MainSelection = selected;
        workspace.Open(WadArea.Destination, WadWith(s_static));

        Assert.AreEqual(selected, workspace.MainSelection, "The new wad holds the object.");

        workspace.Open(WadArea.Destination, WadWith(s_moveable));

        Assert.IsNull(workspace.MainSelection, "The new wad does not hold the object.");
        CollectionAssert.AreEqual(new[] { new MainSelectionChangedMessage(null, selected), new MainSelectionChangedMessage(selected, null) }, selections);
    }

    [TestMethod]
    public void TheMainSelectionFollowsOnlyItsOwnRole_AndClosingTheRoleClearsIt()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        var inSource = new MainSelection { WadArea = WadArea.Source, Id = s_moveable };

        workspace.Open(WadArea.Source, WadWith(s_moveable));
        workspace.Open(WadArea.Destination, WadWith(s_static));
        workspace.MainSelection = inSource;
        workspace.Open(WadArea.Destination, new Wad2());
        workspace.Close(WadArea.Destination);

        Assert.AreEqual(inSource, workspace.MainSelection, "A change of the destination leaves a selection in the source.");

        workspace.Close(WadArea.Source);

        Assert.IsNull(workspace.MainSelection);
    }

    [TestMethod]
    public void SettingTheSameSelectionAgainSendsNothing_AndClosingAnEmptyRoleSendsNothing()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        List<MainSelectionChangedMessage> selections = Record<MainSelectionChangedMessage>(services);
        List<WadSessionChangedMessage> changes = Record<WadSessionChangedMessage>(services);

        workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = s_static };
        workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };
        workspace.Close(WadArea.Source);

        Assert.AreEqual(1, selections.Count);
        Assert.AreEqual(0, changes.Count);
    }

    [TestMethod]
    public void AWadServiceResolvedOutsideAWadScopeThrows()
    {
        using ServiceProvider services = CreateServices();
        using IServiceScope plain = services.CreateScope();

        Assert.ThrowsException<InvalidOperationException>(() => plain.ServiceProvider.GetRequiredService<WadPart>(), "A scope that belongs to no wad has no wad to give.");
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<WadPart>(), "The root of the container holds no wad.");
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<WadSession>());
    }

    [TestMethod]
    public void DisposingTheContainerEndsTheSessionsOfBothRoles()
    {
        WadSession destination;
        WadSession source;

        using (ServiceProvider services = CreateServices())
        {
            var workspace = services.GetRequiredService<IWadWorkspace>();

            destination = workspace.Open(WadArea.Destination, new Wad2());
            source = workspace.Open(WadArea.Source, new Wad2());
        }

        Assert.IsTrue(destination.IsClosed);
        Assert.IsTrue(source.IsClosed);
    }

    private static ServiceProvider CreateServices()
        => new ServiceCollection()
            .AddWadToolMessenger()
            .AddWadSessionServices()
            .AddScoped<WadPart>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    private static Wad2 WadWith(WadStaticId id)
    {
        var wad = new Wad2();

        wad.Statics.Add(id, new WadStatic(id));

        return wad;
    }

    private static Wad2 WadWith(WadMoveableId id)
    {
        var wad = new Wad2();

        wad.Moveables.Add(id, new WadMoveable(id));

        return wad;
    }

    private static List<TMessage> Record<TMessage>(IServiceProvider services) where TMessage : class
    {
        var messages = new List<TMessage>();

        services.GetRequiredService<IMessenger>().Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }

    // A service of a wad session as the state services of WadTool are: it takes its session, hears the messenger from its construction and stops when its session ends.
    internal sealed class WadPart : IRecipient<WadSessionChangedMessage>, IDisposable
    {
        private readonly IMessenger _messenger;

        public WadPart(WadSession session, IMessenger messenger)
        {
            Session = session;
            _messenger = messenger;
            _messenger.Register(this);
        }

        public WadSession Session { get; }

        public List<WadSessionChangedMessage> Heard { get; } = [];

        public bool IsDisposed { get; private set; }

        public void Receive(WadSessionChangedMessage message)
            => Heard.Add(message);

        public void Dispose()
        {
            IsDisposed = true;
            _messenger.UnregisterAll(this);
        }
    }
}

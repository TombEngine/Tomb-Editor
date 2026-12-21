using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Sessions;

/// <summary>
/// The editor sessions over the registrations of WadTool: one scope per open editor with its own messenger and its own state, the end of an editor with its window, with its parent
/// editor and with the wad that it edits, and the scope kinds, so a service of a wad never becomes a second copy inside an editor and the other way round.
/// </summary>
[TestClass]
public sealed class EditorSessionTests
{
    private static readonly WadStaticId s_static = new(5);

    [TestMethod]
    public void TwoEditorsOnOneWadHaveTheirOwnState_AndAMessageOfOneReachesNothingOfTheOther()
    {
        using ServiceProvider services = CreateServices();
        WadSession wad = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, CoreServices.WadWith(s_static));
        var editors = WadEditorSessions.Of(wad);

        using EditorSession first = editors.Open(new WadObjectTarget(wad, s_static));
        using EditorSession second = editors.Open(new WadTarget(wad));
        var firstPart = first.Services.GetRequiredService<EditorPart>();
        var secondPart = second.Services.GetRequiredService<EditorPart>();

        first.Messenger.Send(new EditorSignal("first"));

        Assert.AreNotSame(first.Messenger, second.Messenger);
        Assert.AreNotSame(firstPart, secondPart);
        Assert.AreSame(first.Messenger, first.Messenger, "The messenger is one per editor session.");
        CollectionAssert.AreEqual(new[] { "first" }, firstPart.Heard);
        Assert.AreEqual(0, secondPart.Heard.Count);
        CollectionAssert.AreEqual(new[] { first, second }, editors.Sessions.ToList());
    }

    [TestMethod]
    public void NoEditorSignalReachesTheMessengerOfTheProgram()
    {
        using ServiceProvider services = CreateServices();
        WadSession wad = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, new Wad2());
        List<EditorSignal> program = CoreServices.Record<EditorSignal>(services);

        using EditorSession editor = WadEditorSessions.Of(wad).Open(new WadTarget(wad));

        editor.Messenger.Send(new EditorSignal("editor"));

        Assert.AreNotSame(services.GetRequiredService<IMessenger>(), editor.Messenger);
        Assert.AreEqual(0, program.Count);
    }

    [TestMethod]
    public void EndingOneEditorEndsItsServices_AndLeavesTheOther()
    {
        using ServiceProvider services = CreateServices();
        WadSession wad = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, new Wad2());
        var editors = WadEditorSessions.Of(wad);
        EditorSession first = editors.Open(new WadTarget(wad));
        using EditorSession second = editors.Open(new WadTarget(wad));
        var firstPart = first.Services.GetRequiredService<EditorPart>();
        var secondPart = second.Services.GetRequiredService<EditorPart>();

        first.Dispose();
        second.Messenger.Send(new EditorSignal("second"));

        Assert.IsTrue(first.IsClosed);
        Assert.IsTrue(firstPart.IsDisposed);
        Assert.AreEqual(0, firstPart.Heard.Count);
        Assert.ThrowsException<ObjectDisposedException>(() => first.Messenger);
        Assert.IsFalse(second.IsClosed);
        Assert.IsFalse(secondPart.IsDisposed);
        CollectionAssert.AreEqual(new[] { "second" }, secondPart.Heard);
        CollectionAssert.AreEqual(new[] { second }, editors.Sessions.ToList());
    }

    [TestMethod]
    public void ReplacingTheWadEndsItsEditors_AndTheEditorsOfTheOtherRoleStay()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession destination = workspace.Open(WadArea.Destination, new Wad2());
        WadSession source = workspace.Open(WadArea.Source, new Wad2());
        EditorSession parent = WadEditorSessions.Of(destination).Open(new WadTarget(destination));
        EditorSession nested = WadEditorSessions.Of(destination).Open(new ParentEditorTarget(parent));
        var part = parent.Services.GetRequiredService<EditorPart>();
        using EditorSession other = WadEditorSessions.Of(source).Open(new WadTarget(source));

        workspace.Open(WadArea.Destination, new Wad2());

        Assert.IsTrue(parent.IsClosed);
        Assert.IsTrue(nested.IsClosed);
        Assert.IsTrue(part.IsDisposed);
        Assert.IsFalse(other.IsClosed);
    }

    [TestMethod]
    public void ANestedEditorWorksOnTheWadOfItsParent_AndEndsBeforeIt()
    {
        using ServiceProvider services = CreateServices();
        WadSession wad = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, CoreServices.WadWith(s_static));
        var editors = WadEditorSessions.Of(wad);
        EditorSession parent = editors.Open(new WadObjectTarget(wad, s_static));
        EditorSession nested = editors.Open(new ParentEditorTarget(parent));
        var nestedPart = nested.Services.GetRequiredService<EditorPart>();
        bool nestedEndedFirst = false;

        parent.Services.GetRequiredService<EditorPart>().Disposing = () => nestedEndedFirst = nested.IsClosed && nestedPart.IsDisposed;
        parent.Dispose();

        Assert.AreSame(wad, nested.Target.Session);
        Assert.AreSame(parent.Target.Document, nested.Target.Document);
        Assert.IsTrue(nestedEndedFirst, "The nested editor ended before the services of its parent.");
        Assert.AreEqual(0, editors.Sessions.Count);
        Assert.ThrowsException<ArgumentException>(() => editors.Open(new ParentEditorTarget(parent)));
    }

    [TestMethod]
    public void TheTargetCarriesTheDocumentStateOfItsWad()
    {
        using ServiceProvider services = CreateServices();
        WadSession wad = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, CoreServices.WadWith(s_static));
        using EditorSession editor = WadEditorSessions.Of(wad).Open(new WadObjectTarget(wad, s_static));

        editor.Target.Document.MarkUnsaved();

        Assert.AreSame(WadDocumentState.Of(wad), editor.Target.Document);
        Assert.AreSame(wad.Wad, editor.Target.Wad);
        Assert.IsTrue(WadDocumentState.Of(wad).HasUnsavedChanges);
    }

    [TestMethod]
    public void AnEditorIsOpenedByTheWadThatItEdits()
    {
        using ServiceProvider services = CreateServices();
        var workspace = services.GetRequiredService<IWadWorkspace>();
        WadSession destination = workspace.Open(WadArea.Destination, new Wad2());
        WadSession source = workspace.Open(WadArea.Source, new Wad2());
        var editors = WadEditorSessions.Of(destination);

        Assert.ThrowsException<ArgumentException>(() => editors.Open(new WadTarget(source)));

        workspace.Close(WadArea.Destination);

        Assert.ThrowsException<ObjectDisposedException>(() => editors.Open(new WadTarget(destination)));
        Assert.ThrowsException<ObjectDisposedException>(() => new WadTarget(destination));
    }

    [TestMethod]
    public void EachKindOfService_ResolvesOnlyInTheScopeOfItsKind()
    {
        using ServiceProvider services = CreateServices();
        WadSession wad = services.GetRequiredService<IWadWorkspace>().Open(WadArea.Destination, new Wad2());
        using EditorSession editor = WadEditorSessions.Of(wad).Open(new WadTarget(wad));
        using IServiceScope plain = services.CreateScope();

        Assert.IsNotNull(editor.Services.GetRequiredService<EditorPart>());
        Assert.IsNotNull(editor.Services.GetRequiredKeyedService<IMessenger>(EditorSession.MessengerKey));
        Assert.AreSame(editor, editor.Services.GetRequiredService<EditorSession>());

        // A service of the wad in the scope of an editor, and the other way round.
        Assert.ThrowsException<InvalidOperationException>(() => editor.Services.GetRequiredService<WadDocumentState>());
        Assert.ThrowsException<InvalidOperationException>(() => editor.Services.GetRequiredService<WadEditorSessions>());
        Assert.ThrowsException<InvalidOperationException>(() => wad.Services.GetRequiredService<EditorPart>());
        Assert.ThrowsException<InvalidOperationException>(() => wad.Services.GetRequiredKeyedService<IMessenger>(EditorSession.MessengerKey));

        // A scope of no session, and the root.
        Assert.ThrowsException<InvalidOperationException>(() => plain.ServiceProvider.GetRequiredKeyedService<IMessenger>(EditorSession.MessengerKey));
        Assert.ThrowsException<InvalidOperationException>(() => plain.ServiceProvider.GetRequiredService<EditorPart>());
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredKeyedService<IMessenger>(EditorSession.MessengerKey));
        Assert.ThrowsException<InvalidOperationException>(() => services.GetRequiredService<EditorPart>());
    }

    private static ServiceProvider CreateServices()
        => CoreServices.Create(static services => services.TryAddScoped<EditorPart>());

    internal sealed record EditorSignal(string Text);

    // A service of an editor session: it takes its session and the editor messenger, and records what it hears on it.
    internal sealed class EditorPart : IDisposable
    {
        private readonly IMessenger _messenger;

        public EditorPart(EditorSession session, [FromKeyedServices(EditorSession.MessengerKey)] IMessenger messenger)
        {
            Session = session;
            _messenger = messenger;
            _messenger.Register<EditorPart, EditorSignal>(this, static (part, signal) => part.Heard.Add(signal.Text));
        }

        public EditorSession Session { get; }

        public List<string> Heard { get; } = [];

        public bool IsDisposed { get; private set; }

        public Action? Disposing { get; set; }

        public void Dispose()
        {
            Disposing?.Invoke();
            IsDisposed = true;
            _messenger.UnregisterAll(this);
        }
    }
}

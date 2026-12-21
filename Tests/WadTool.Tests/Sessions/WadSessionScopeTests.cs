using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
using TombLib.Workbench.DependencyInjection;
using WadTool.History;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Sessions;

/// <summary>
/// The scope kinds over the registrations of the program (wadtool-architecture.md section 4.2): every scoped service resolves in exactly one kind of session, the session of a
/// wad or the session of an editor, and throws in the other kind, in a scope that belongs to no session and in the root, so a scoped service that does not take its session cannot
/// become a second, empty copy of the state of a wad or of an editor.
/// </summary>
[TestClass]
public sealed class WadSessionScopeTests
{
    [TestMethod]
    public void EveryScopedServiceResolvesInExactlyOneKindOfSession_AndThrowsInAPlainScopeAndInTheRoot()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        WadSession destination = scope.Services.GetRequiredService<IWadWorkspace>().Destination!;
        using EditorSession editor = scope.OpenEditor();
        List<ServiceDescriptor> scoped = [.. scope.Registrations.Where(static registration => registration.Lifetime == ServiceLifetime.Scoped && !IsSlot(registration.ServiceType))];
        List<string> wadKind = [];
        List<string> editorKind = [];

        using IServiceScope plain = scope.Services.CreateScope();

        foreach (ServiceDescriptor registration in scoped)
        {
            string name = Name(registration);
            bool inWad = TryResolve(destination.Services, registration);
            bool inEditor = TryResolve(editor.Services, registration);

            Assert.AreNotEqual(inWad, inEditor, $"{name} resolves in {(inWad ? "both kinds of session" : "neither kind of session")}.");
            (inWad ? wadKind : editorKind).Add(name);
            Assert.ThrowsException<InvalidOperationException>(() => Resolve(plain.ServiceProvider, registration), $"{name} resolved in a scope of no session.");
            Assert.ThrowsException<InvalidOperationException>(() => Resolve(scope.Services, registration), $"{name} resolved in the root.");
        }

        CollectionAssert.IsSubsetOf(new[] { nameof(WadSession), nameof(WadHistory), nameof(WadEditorSessions) }, wadKind);
        CollectionAssert.IsSubsetOf(new[] { nameof(EditorSession), nameof(WadToolUndoManager), nameof(IMessenger) + " " + EditorSession.MessengerKey }, editorKind);
    }

    [TestMethod]
    public void AnEditorSessionTakesItsUndoStackAndItsMessengerFromItsOwnScope()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        using EditorSession first = scope.OpenEditor();
        using EditorSession second = scope.OpenEditor();

        Assert.AreSame(WadToolUndoManager.Of(first), WadToolUndoManager.Of(first));
        Assert.AreNotSame(WadToolUndoManager.Of(first), WadToolUndoManager.Of(second));
        Assert.AreNotSame(first.Messenger, second.Messenger);
        Assert.AreNotSame(scope.Messenger, first.Messenger, "The messenger of an editor is not the messenger of the program.");
    }

    [TestMethod]
    public void TheSessionOfTheSourceHasNoHistory()
    {
        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        var workspace = scope.Services.GetRequiredService<IWadWorkspace>();
        var tracker = scope.Services.GetRequiredService<UndoTracker>();
        UndoHistory history = WadHistory.Of(workspace.Destination!).History;

        scope.Wads.Source = WadFixture.CreateSource();

        Assert.ThrowsException<InvalidOperationException>(() => WadHistory.Of(workspace.Source!));
        Assert.AreSame(history, tracker.ActiveHistory, "The history of the destination stays the active one.");
    }

    // The slot is the plumbing of the check itself: it resolves in every scope and stays empty outside the sessions of its kind.
    private static bool IsSlot(Type serviceType)
        => serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == typeof(SessionSlot<>);

    private static string Name(ServiceDescriptor registration)
        => registration.IsKeyedService ? registration.ServiceType.Name + " " + registration.ServiceKey : registration.ServiceType.Name;

    private static bool TryResolve(IServiceProvider services, ServiceDescriptor registration)
    {
        try
        {
            return Resolve(services, registration) is not null;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static object Resolve(IServiceProvider services, ServiceDescriptor registration)
        => registration.IsKeyedService
            ? services.GetRequiredKeyedService(registration.ServiceType, registration.ServiceKey)
            : services.GetRequiredService(registration.ServiceType);
}

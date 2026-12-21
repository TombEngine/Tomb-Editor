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
/// The scope kinds over the registrations of the program (wadtool-architecture.md section 4.2): every scoped service resolves in the session of the destination wad and throws in a
/// scope that belongs to no wad session and in the root, so a scoped service that does not take its session cannot become a second, empty copy of the state of a wad.
/// </summary>
[TestClass]
public sealed class WadSessionScopeTests
{
    [TestMethod]
    public void EveryScopedServiceResolvesInTheSessionOfTheDestination_AndThrowsInAPlainScopeAndInTheRoot()
    {
        using var scope = new ToolScope { Destination = WadFixture.Create() };
        WadSession destination = scope.Services.GetRequiredService<IWadWorkspace>().Destination!;
        List<ServiceDescriptor> scoped = [.. scope.Registrations.Where(static registration => registration.Lifetime == ServiceLifetime.Scoped && !IsSlot(registration.ServiceType))];

        CollectionAssert.IsSubsetOf(new[] { typeof(WadSession), typeof(WadHistory) }, scoped.Select(static registration => registration.ServiceType).ToList());

        using IServiceScope plain = scope.Services.CreateScope();

        foreach (ServiceDescriptor registration in scoped)
        {
            string name = registration.ServiceType.Name;

            Assert.IsNotNull(Resolve(destination.Services, registration), name);
            Assert.ThrowsException<InvalidOperationException>(() => Resolve(plain.ServiceProvider, registration), $"{name} resolved in a scope of no wad session.");
            Assert.ThrowsException<InvalidOperationException>(() => Resolve(scope.Services, registration), $"{name} resolved in the root.");
        }
    }

    [TestMethod]
    public void TheSessionOfTheSourceHasNoHistory()
    {
        using var scope = new ToolScope { Destination = WadFixture.Create() };
        var workspace = scope.Services.GetRequiredService<IWadWorkspace>();
        var tracker = scope.Services.GetRequiredService<UndoTracker>();
        UndoHistory history = WadHistory.Of(workspace.Destination!).History;

        scope.Source = WadFixture.CreateSource();

        Assert.ThrowsException<InvalidOperationException>(() => WadHistory.Of(workspace.Source!));
        Assert.AreSame(history, tracker.ActiveHistory, "The history of the destination stays the active one.");
    }

    // The slot is the plumbing of the check itself: it resolves in every scope and stays empty outside the sessions of its kind.
    private static bool IsSlot(Type serviceType)
        => serviceType.IsGenericType && serviceType.GetGenericTypeDefinition() == typeof(SessionSlot<>);

    private static object Resolve(IServiceProvider services, ServiceDescriptor registration)
        => registration.IsKeyedService
            ? services.GetRequiredKeyedService(registration.ServiceType, registration.ServiceKey)
            : services.GetRequiredService(registration.ServiceType);
}
